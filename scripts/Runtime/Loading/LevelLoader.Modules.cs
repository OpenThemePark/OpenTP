using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private sealed class GameClockModule : IGameClock
	{
		private const float SecondsPerGameDay = 5.0f;
		private float _currentGameTime;
		public int? RawSaveClockValue { get; private set; }

		public float GameSpeedMultiplier { get; set; } = 1.0f;
		public int CurrentGameDay => (int)_currentGameTime;
		public float CurrentDayFraction => _currentGameTime % 1.0f;
		public float TotalGameTime => _currentGameTime;
		public string CurrentTimeString => $"Day {CurrentGameDay + 1}";
		public string CurrentDateString
		{
			get
			{
				var startDate = new System.DateTime( 2026, 4, 10 );
				var currentDate = startDate.AddDays( CurrentGameDay );
				return currentDate.ToString( "dd MMM. yy", System.Globalization.CultureInfo.GetCultureInfo( "fr-FR" ) );
			}
		}

		public void Advance( double realDeltaSeconds )
		{
			float gameDaysDelta = (float)( realDeltaSeconds / SecondsPerGameDay ) * GameSpeedMultiplier;
			_currentGameTime += gameDaysDelta;
		}

		public void SetRawSaveClockValue( int? rawValue ) => RawSaveClockValue = rawValue;
		public void SetGameDay( int day ) => _currentGameTime = day;
		public void ResetGameTime() => _currentGameTime = 0.0f;
	}

	private sealed class AnimationRuntimeModule : ILevelAnimationService
	{
		private const double RebuildIntervalMs = 1000.0 / 30.0;

		private readonly LevelLoader _owner;
		private string _deferredMusicLevel = "";
		private bool _musicLoaded;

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
		}

		public void Process( double delta )
		{
			if ( !string.IsNullOrEmpty( _deferredMusicLevel ) && !_musicLoaded )
			{
				_musicLoaded = true;
				var levelName = _deferredMusicLevel;
				_deferredMusicLevel = "";

				var musicPlayer = new MusicPlayer();
				_owner.AddChild( musicPlayer );
				musicPlayer.LoadLevelMusic( levelName );
				GD.Print( $"[LevelLoader] Music initialized for {levelName}" );
			}

			SyncAnimationSpeedMultiplier();
			SyncTextureAnimationToggle();
			AdvanceCompactTerrainAnimations( delta );
		}

		public void TriggerObstacleAnimation( Node3D obstacleNode )
		{
			if ( !_owner.EnableAnimations )
			{
				GD.Print( $"[LevelLoader] TriggerObstacleAnimation '{obstacleNode.Name}': skipped because EnableAnimations=false" );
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

			double scaledDeltaMs = delta * 1000.0 * System.Math.Max( 0.01f, _owner.AnimationSpeedMultiplier );

			PruneDisposedAnimationState();

			foreach ( var anim in _owner._compactTerrainAnimations )
			{
				if ( anim.HasCompleted || !anim.IsPlaying )
					continue;

				anim.ElapsedMs += scaledDeltaMs;
				anim.RebuildElapsedMs += scaledDeltaMs;
				bool shouldRebuild = anim.RebuildElapsedMs >= RebuildIntervalMs;

				int frame0 = anim.TransformPlayback != null
					? _owner.AdvanceTransformAnimationFrame( anim, shouldRebuild )
					: _owner.AdvanceMorphAnimationFrame( anim );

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
