using Godot;
using OpenTP.Simulation.Timing;
using OpenTP.Simulation.Animation;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	/// <summary>The park calendar; one turn is 3750 funny seconds, see <see cref="ParkCalendarClock"/>.</summary>
	private sealed class GameClockModule : IGameClock
	{
		private bool _skipFrame = true;
		public bool LoadingCheckpoint { get; private set; }
		public void RestoreCheckpoint() => LoadingCheckpoint = _skipFrame;

		public ParkCalendarClock Calendar { get; } = new();
		public int? RawSaveClockValue { get; private set; }

		public float GameSpeedMultiplier { get; set; } = 1.0f;
		private double ElapsedDays => Calendar.ElapsedTicks / (double)System.TimeSpan.TicksPerDay;
		public int CurrentGameDay => (int)ElapsedDays;
		public float CurrentDayFraction => (float)( ElapsedDays % 1.0 );
		public float TotalGameTime => (float)ElapsedDays;
		public string CurrentTimeString => $"Day {CurrentGameDay + 1}";
		public GameTimeCalendarFields CurrentDate => Calendar.Date;

		/// <summary>Day, month from MONTHS.str and two-digit year, as UITEXT 956 (Game.exe:0054b410).</summary>
		public string CurrentDateString
			=> $"{Calendar.Date.Day}.{UiText.Month( Calendar.Date.ZeroBasedMonth )}.{Calendar.Date.AbsoluteYear % 100:00}";

		/// <summary><paramref name="realDeltaSeconds"/> already carries Engine.TimeScale, the game speed.</summary>
		public void Advance( double realDeltaSeconds )
		{
			// The native time bases are read again after loading, so the loading frame does not count.
			if ( _skipFrame )
			{
				_skipFrame = false;
				LoadingCheckpoint = false;
				return;
			}
			Calendar.Advance( realDeltaSeconds * 1000.0 * GameSpeedMultiplier );
		}

		public void SetRawSaveClockValue( int? rawValue ) => RawSaveClockValue = rawValue;

		public void SetGameDay( int day ) => Calendar.JumpToTurn( (uint)System.Math.Ceiling(
			System.Math.Max( 0, day ) * 86400.0 * 4 / GameTimeFunnyClockCore.DefaultFunnySecondsPerRealSecond ) );

		public void ResetGameTime()
		{
			Calendar.Reset();
			LoadingCheckpoint = false;
			_skipFrame = true;
		}
	}

	private sealed class AnimationRuntimeModule : ILevelAnimationService, IHmpAnimationTimebaseProvider
	{
		private const double RebuildIntervalMs = 1000.0 / 30.0;

		private readonly LevelLoader _owner;
		private string _deferredMusicLevel = "";
		private bool _musicLoaded;
		private float _lastAnimationSpeedMultiplier = -1f;

		public AnimationRuntimeModule( LevelLoader owner )
		{
			_owner = owner;
		}

		public void QueueMusicLoad( string levelName )
		{
			_deferredMusicLevel = levelName;
			_musicLoaded = false;
		}

		public void ResetForReload()
		{
			_deferredMusicLevel = "";
			_musicLoaded = false;
			_lastAnimationSpeedMultiplier = -1f;
		}

		public void Process( double delta )
		{
			if ( !string.IsNullOrEmpty( _deferredMusicLevel ) && !_musicLoaded )
			{
				_musicLoaded = true;
				var levelName = _deferredMusicLevel;
				_deferredMusicLevel = "";

				var musicPlayer = new MusicPlayer { Name = "ParkMusic" };
				_owner.AddChild( musicPlayer );
				musicPlayer.LoadParkMusic( levelName,
					() => OpenTP.MusicSequencer.LevelFromVisitors( _owner.Visitors?.OnFootCount ?? 0 ) );
				GD.Print( $"[LevelLoader] Music initialized for {levelName}" );
			}

			_owner.CheckClipCamera();
			SyncAnimationSpeedMultiplier();
			SyncTextureAnimationToggle();
			AdvanceCompactTerrainAnimations( delta );
			_owner.AdvanceTerrainFlags( delta );
		}

		public void TriggerObstacleAnimation( Node3D obstacleNode )
		{
			if ( !_owner.EnableAnimations )
			{
				GD.Print( $"[LevelLoader] TriggerObstacleAnimation '{obstacleNode.Name}': skipped because EnableAnimations=false" );
				return;
			}

			var rseVm = obstacleNode.GetNodeOrNull<GodotRideVM>( $"{obstacleNode.Name}_rse" );
			if ( rseVm != null )
			{
				if ( !rseVm.RequestOpen() )
					GD.PushWarning( $"[LevelLoader] RSE object '{obstacleNode.Name}' has no open-command variables." );
				return;
			}

			int triggered = 0;
			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( !anim.IsRseControlled || anim.HasCompleted )
					continue;
				if ( !IsDescendantOf( anim.Instance, obstacleNode ) )
					continue;

				anim.IsPlaying = true;
				anim.ElapsedMs = 0;
				anim.HasCompleted = false;
				triggered++;
			}

			GD.Print( $"[LevelLoader] TriggerObstacleAnimation '{obstacleNode.Name}': started {triggered} animation(s)" );
		}

		public void PlayAnimation( Node metadataNode )
		{
			if ( metadataNode is TextureSwapAnimator tsa )
			{
				if ( !_owner.AnimatingTextures )
					return;
				tsa.IsPlaying = true;
				return;
			}

			if ( !_owner.EnableAnimations )
				return;

			foreach ( var anim in _owner._compactTerrainAnimations )
				anim.IsPlaying = false;

			foreach ( var anim in _owner._unknownConstructAnimations )
				anim.IsPlaying = false;

			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( anim.MetadataNode != metadataNode )
					continue;

				anim.CurrentFrame = 0;
				anim.ElapsedMs = 0;
				anim.HasCompleted = false;
				anim.IsPlaying = true;
				anim.ShouldLoop = false;
				return;
			}

			foreach ( var anim in _owner._unknownConstructAnimations )
			{
				if ( anim.MetadataNode != metadataNode )
					continue;

				anim.ElapsedMs = 0;
				anim.CurrentFrame = 0;
				anim.HasCompleted = false;
				anim.IsPlaying = true;
				anim.ShouldLoop = false;
				_owner.SeekUnknownConstructAnimation( anim, 0f );
				return;
			}
		}

		public bool StartRseCompactAnimation( Node metadataNode )
		{
			if ( !_owner.EnableAnimations )
				return false;

			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( anim.MetadataNode != metadataNode || !anim.IsRseControlled )
					continue;

				anim.CurrentFrame = 0;
				anim.CurrentTimeTicks = 0;
				anim.ElapsedMs = 0;
				anim.RebuildElapsedMs = 0;
				anim.LastSeekFraction = -1f;
				anim.HasCompleted = false;
				anim.IsPlaying = true;
				anim.ShouldLoop = false;
				_owner.SeekAnimationInternal( anim, 0f );
				_owner.StartClipCamera( anim );
				return true;
			}

			return false;
		}

		public bool LoopRseCompactAnimation( Node metadataNode )
		{
			if ( !_owner.EnableAnimations )
				return false;

			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( anim.MetadataNode != metadataNode || !anim.IsRseControlled )
					continue;

				// RSE LOOPANIM may be reissued on every script tick; do not rewind an active loop.
				if ( anim.IsPlaying && anim.ShouldLoop && !anim.HasCompleted )
					return true;

				anim.CurrentFrame = 0;
				anim.CurrentTimeTicks = 0;
				anim.ElapsedMs = 0;
				anim.RebuildElapsedMs = 0;
				anim.LastSeekFraction = -1f;
				anim.HasCompleted = false;
				anim.IsPlaying = true;
				anim.ShouldLoop = true;
				_owner.SeekAnimationInternal( anim, 0f );
				return true;
			}

			return false;
		}

		public void FinishRseCompactAnimationLoop( Node metadataNode )
		{
			foreach ( var anim in _owner._compactTerrainAnimations )
				if ( anim.MetadataNode == metadataNode )
					anim.ShouldLoop = false;
		}

		public void StopAnimation( Node metadataNode )
		{
			if ( metadataNode is TextureSwapAnimator tsa )
			{
				tsa.IsPlaying = false;
				return;
			}

			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( anim.MetadataNode != metadataNode )
					continue;
				anim.IsPlaying = false;
				return;
			}

			foreach ( var anim in _owner._unknownConstructAnimations )
			{
				if ( anim.MetadataNode != metadataNode )
					continue;
				anim.IsPlaying = false;
				return;
			}
		}

		public bool IsAnimationPlaying( Node metadataNode )
		{
			if ( metadataNode is TextureSwapAnimator tsa )
				return _owner.AnimatingTextures && tsa.IsPlaying;

			if ( !_owner.EnableAnimations )
				return false;

			foreach ( var anim in _owner._compactTerrainAnimations )
				if ( anim.MetadataNode == metadataNode )
					return anim.IsPlaying;

			foreach ( var anim in _owner._unknownConstructAnimations )
				if ( anim.MetadataNode == metadataNode )
					return anim.IsPlaying;
			return false;
		}

		public bool CanControlAnimation( Node metadataNode )
		{
			if ( metadataNode is TextureSwapAnimator )
				return _owner.AnimatingTextures;

			if ( !_owner.EnableAnimations )
				return false;

			foreach ( var anim in _owner._compactTerrainAnimations )
				if ( anim.MetadataNode == metadataNode )
					return true;

			foreach ( var anim in _owner._unknownConstructAnimations )
				if ( anim.MetadataNode == metadataNode )
					return true;

			return false;
		}

		public bool HasAnimationsUnder( Node root )
		{
			if ( !IsNodeUsable( root ) )
				return false;
			PruneDisposedAnimationState();

			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( anim.MetadataNode == root || IsDescendantOf( anim.MetadataNode, root ) || IsDescendantOf( anim.Instance, root ) )
					return true;
			}

			foreach ( var anim in _owner._unknownConstructAnimations )
			{
				if ( anim.MetadataNode == root || IsDescendantOf( anim.MetadataNode, root ) || IsDescendantOf( anim.Instance, root ) )
					return true;
			}

			foreach ( var textureAnimator in EnumerateDescendants<TextureSwapAnimator>( root ) )
				return true;

			return false;
		}

		public bool AreAnyAnimationsPlayingUnder( Node root )
		{
			if ( !IsNodeUsable( root ) )
				return false;
			PruneDisposedAnimationState();

			if ( _owner.EnableAnimations )
			{
				foreach ( var anim in _owner._compactTerrainAnimations )
				{
					if ( anim.MetadataNode != root && !IsDescendantOf( anim.MetadataNode, root ) && !IsDescendantOf( anim.Instance, root ) )
						continue;
					if ( anim.IsPlaying )
						return true;
				}

				foreach ( var anim in _owner._unknownConstructAnimations )
				{
					if ( anim.MetadataNode != root && !IsDescendantOf( anim.MetadataNode, root ) && !IsDescendantOf( anim.Instance, root ) )
						continue;
					if ( anim.IsPlaying )
						return true;
				}
			}

			if ( !_owner.AnimatingTextures )
				return false;

			foreach ( var textureAnimator in EnumerateDescendants<TextureSwapAnimator>( root ) )
			{
				if ( textureAnimator.IsPlaying )
					return true;
			}

			return false;
		}

		public void SetAnimationsPlayingUnder( Node root, bool isPlaying )
		{
			if ( !IsNodeUsable( root ) )
				return;
			PruneDisposedAnimationState();

			bool compactIsPlaying = _owner.EnableAnimations && isPlaying;
			bool textureIsPlaying = _owner.AnimatingTextures && isPlaying;

			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( anim.MetadataNode != root && !IsDescendantOf( anim.MetadataNode, root ) && !IsDescendantOf( anim.Instance, root ) )
					continue;

				anim.IsPlaying = compactIsPlaying;
				if ( compactIsPlaying )
					anim.HasCompleted = false;
			}

			foreach ( var anim in _owner._unknownConstructAnimations )
			{
				if ( anim.MetadataNode != root && !IsDescendantOf( anim.MetadataNode, root ) && !IsDescendantOf( anim.Instance, root ) )
					continue;

				anim.IsPlaying = compactIsPlaying;
				if ( compactIsPlaying )
					anim.HasCompleted = false;
			}

			foreach ( var textureAnimator in EnumerateDescendants<TextureSwapAnimator>( root ) )
				textureAnimator.IsPlaying = textureIsPlaying;
		}

		public void SeekAnimation( Node metadataNode, float fraction )
		{
			fraction = System.Math.Clamp( fraction, 0f, 1f );
			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( anim.MetadataNode != metadataNode )
					continue;

				_owner.SeekAnimationInternal( anim, fraction );
				return;
			}

			foreach ( var anim in _owner._unknownConstructAnimations )
			{
				if ( anim.MetadataNode != metadataNode )
					continue;

				_owner.SeekUnknownConstructAnimation( anim, fraction );
				return;
			}
		}

		public float GetHmpActiveDurationScale( Node metadataNode )
		{
			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( anim.MetadataNode != metadataNode || anim.TransformPlayback == null )
					continue;

				float displayDuration = anim.TransformDurationTicks;
				float activeDuration = LevelLoader.GetTransformActiveDurationTicks( anim.TransformPlayback );
				if ( displayDuration <= 0f || activeDuration <= 0f )
					return 1f;

				return Mathf.Clamp( activeDuration / displayDuration, 0f, 1f );
			}

			return 1f;
		}

		public void SeekAnimationBatch( List<(Node MetadataNode, float Fraction)> parts )
		{
			if ( parts.Count == 0 )
				return;

			if ( parts.Count == 1 )
			{
				SeekAnimation( parts[0].MetadataNode, parts[0].Fraction );
				return;
			}

			var resolved = new List<(CompactTerrainAnimationState State, float Fraction)>( parts.Count );
			foreach ( var (node, fraction) in parts )
			{
				float f = System.Math.Clamp( fraction, 0f, 1f );
				foreach ( var anim in _owner._compactTerrainAnimations )
				{
					if ( anim.MetadataNode == node )
					{
						resolved.Add( (anim, f) );
						break;
					}
				}
			}

			if ( resolved.Count == 0 )
				return;
			if ( resolved.Count == 1 )
			{
				_owner.SeekAnimationInternal( resolved[0].State, resolved[0].Fraction );
				return;
			}

			bool allTransform = resolved.All( p => p.State.TransformPlayback != null );
			bool sameMesh = resolved.All( p => ReferenceEquals( p.State.Mesh, resolved[0].State.Mesh ) );

			if ( allTransform && sameMesh )
			{
				if ( resolved.All( p => System.Math.Abs( p.Fraction - p.State.LastSeekFraction ) < 0.0001f ) )
					return;

				var timeParts = resolved
					.Select( p => (p.State, TimeTicks: p.Fraction * p.State.TransformDurationTicks) )
					.ToList();
				_owner.RebuildCombinedTransformAnimatedMesh( timeParts );

				foreach ( var (state, fraction) in resolved )
				{
					state.LastSeekFraction = fraction;
					state.MetadataNode.SetMeta( "dbg_anim_current_frame", state.CurrentFrame );
				}
			}
			else
			{
				foreach ( var (state, fraction) in resolved )
					_owner.SeekAnimationInternal( state, fraction );
			}
		}

		private void SyncTextureAnimationToggle()
		{
			if ( _owner._lastAnimatingTextures == _owner.AnimatingTextures )
				return;

			_owner._lastAnimatingTextures = _owner.AnimatingTextures;
			foreach ( var textureAnimator in EnumerateDescendants<TextureSwapAnimator>( _owner ) )
				textureAnimator.IsPlaying = _owner.AnimatingTextures;
		}

		private void SyncAnimationSpeedMultiplier()
		{
			float speed = System.Math.Max( 0.01f, _owner.AnimationSpeedMultiplier );
			if ( Mathf.IsEqualApprox( _lastAnimationSpeedMultiplier, speed ) )
				return;

			_lastAnimationSpeedMultiplier = speed;

			foreach ( var textureAnimator in EnumerateDescendants<TextureSwapAnimator>( _owner ) )
				textureAnimator.PlaybackSpeedMultiplier = speed;

			foreach ( var hmpAnimator in EnumerateDescendants<HmpAnimator>( _owner ) )
				hmpAnimator.PlaybackSpeedMultiplier = speed;
		}

		private void AdvanceCompactTerrainAnimations( double delta )
		{
			if ( !_owner.EnableAnimations ||
			     ( _owner._compactTerrainAnimations.Count == 0 && _owner._unknownConstructAnimations.Count == 0 ) )
				return;

			double scaledDeltaMs = CompactTransformTimebase.ScaleFrameDeltaMilliseconds(
				delta, _owner.AnimationSpeedMultiplier );
			double compactDeltaMs = CompactTransformTimebase.ScaleFrameDeltaMilliseconds(
				delta, _owner.CompactAnimationSpeedMultiplier );

			PruneDisposedAnimationState();

			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( anim.Tabletop is {} loop )
				{
					loop.Phase = ( loop.Phase + delta * 1000 / System.Math.Max( 0.1, _owner.AnimationTickMs ) ) % ( loop.End - loop.Start );
					loop.Seconds += delta;
					_owner.RebuildTransformAnimatedMesh( anim, loop.Start + (float)loop.Phase, loop );
				}
				if ( anim.RideClock || anim.HasCompleted || !anim.IsPlaying )
					continue;

				anim.ElapsedMs += compactDeltaMs;
				anim.RebuildElapsedMs += compactDeltaMs;
				bool shouldRebuild = anim.RebuildElapsedMs >= RebuildIntervalMs;

				int frame0 = anim.TransformPlayback != null
					? _owner.AdvanceTransformAnimationFrame( anim, shouldRebuild )
					: _owner.AdvanceMorphAnimationFrame( anim );

				_owner.SampleTextures( anim, frame0 );
				_owner.UpdateClipCamera( anim );
				if ( frame0 != anim.CurrentFrame )
				{
					anim.CurrentFrame = frame0;
					anim.MetadataNode.SetMeta( "dbg_anim_current_frame", frame0 );
				}
			}

			foreach ( var anim in _owner._unknownConstructAnimations )
			{
				if ( anim.HasCompleted || !anim.IsPlaying )
					continue;

				anim.ElapsedMs += scaledDeltaMs;
				double totalMs = System.Math.Max( 1, anim.FrameCount * anim.FrameDurationMs );
				double clampedMs = System.Math.Min( anim.ElapsedMs, totalMs );
				float fraction = (float)( clampedMs / totalMs );
				if ( anim.DebugAdvanceLogCount < 6 )
				{
					GD.Print(
						$"[LevelLoader] construct tick '{anim.AnimationFileName}' instance='{anim.Instance.Name}' " +
						$"elapsedMs={anim.ElapsedMs:F1}/{totalMs:F1} fraction={fraction:F3} completed={anim.HasCompleted}" );
					anim.DebugAdvanceLogCount++;
				}
				if ( anim.ElapsedMs >= totalMs )
				{
					anim.HasCompleted = true;
					anim.IsPlaying = false;
					fraction = 1f;
					GD.Print(
						$"[LevelLoader] construct completed '{anim.AnimationFileName}' instance='{anim.Instance.Name}' " +
						$"elapsedMs={anim.ElapsedMs:F1}/{totalMs:F1}" );
				}

				_owner.SeekUnknownConstructAnimation( anim, fraction );
			}
		}

		private static bool IsDescendantOf( Node node, Node ancestor )
		{
			if ( !IsNodeUsable( node ) || !IsNodeUsable( ancestor ) )
				return false;

			try
			{
				var cur = node.GetParent();
				while ( cur != null )
				{
					if ( cur == ancestor )
						return true;
					if ( !IsNodeUsable( cur ) )
						return false;
					cur = cur.GetParent();
				}
				return false;
			}
			catch ( System.ObjectDisposedException )
			{
				return false;
			}
		}

		private static bool IsNodeUsable( Node? node )
			=> node != null && GodotObject.IsInstanceValid( node );

		private void PruneDisposedAnimationState()
		{
			_owner._compactTerrainAnimations.RemoveAll( anim =>
				!IsNodeUsable( anim.Instance ) || !IsNodeUsable( anim.MetadataNode ) );
			_owner._unknownConstructAnimations.RemoveAll( anim =>
				!IsNodeUsable( anim.Instance ) || !IsNodeUsable( anim.MetadataNode ) );
		}
	}
}
