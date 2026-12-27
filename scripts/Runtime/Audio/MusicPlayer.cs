using Godot;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using OpenTP;

/// <summary>
/// Loads and plays music tracks from a level's MusicHD.sdt file.
/// Plays tracks sequentially by name order, except in a park: see MusicPlayer.Park.cs.
/// MPEG tracks are decoded to PCM (Mp2Audio).
/// Uses two AudioStreamPlayers for gap-reduced track switching.
/// </summary>
public sealed partial class MusicPlayer : Node
{
	private AudioStreamPlayer _playerA = null!;
	private AudioStreamPlayer _playerB = null!;
	private AudioStreamPlayer _activePlayer = null!;
	private AudioStreamPlayer _idlePlayer = null!;

	private List<string> _trackNames = new();
	private int _currentTrackIndex = 0;
	private SdtArchive? _musicArchive;

	private Tween? _crossfadeTween;
	private SceneTreeTimer? _crossfadeTimer;
	private float _volumeScale = 0.6f;
	private bool _paused;

	private bool _startWhenReady;
	private Task<(byte[] Pcm, int Rate, int Channels)?>? _preparedNext;
	private int _preparedNextIndex = -1;

	private const float CrossfadeDurationSeconds = 2.5f;
	private const float SilentDb = -40.0f;
	private const float NormalDb = -5.0f;

	public IReadOnlyList<string> TrackNames => _trackNames;
	public int TrackCount => _trackNames.Count;
	public int CurrentTrackIndex => _currentTrackIndex;
	public string CurrentTrackName => _currentTrackIndex >= 0 && _currentTrackIndex < _trackNames.Count
		? _trackNames[_currentTrackIndex]
		: "";
	public bool IsPaused => _paused;
	public bool IsPlaying => (_playerA != null && _playerA.Playing) || (_playerB != null && _playerB.Playing)
		|| _previewMusic?.IsPlaying == true;
	public float PlaybackPositionSeconds => _clip is { } clip
		? (float)_clipFrame / clip.Rate
		: _activePlayer?.GetPlaybackPosition() ?? 0f;

	public void SetVolumeScale( float scale )
	{
		_volumeScale = Mathf.Clamp( scale, 0f, 1f );
		ApplyVolumeScale();
		_previewMusic?.SetVolumeScale( scale );
	}

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;

		_playerA = new AudioStreamPlayer
		{
			Bus = "Master",
			VolumeDb = ResolveScaledDb( NormalDb ),
			ProcessMode = ProcessModeEnum.Always,
		};
		_playerB = new AudioStreamPlayer
		{
			Bus = "Master",
			VolumeDb = ResolveScaledDb( SilentDb ),
			ProcessMode = ProcessModeEnum.Always,
		};

		AddChild(_playerA);
		AddChild(_playerB);

		_playerA.Finished += OnAnyTrackFinished;
		_playerB.Finished += OnAnyTrackFinished;

		_activePlayer = _playerA;
		_idlePlayer = _playerB;
	}

	public override void _Process( double delta )
	{
		ProcessPark();
		if ( !_startWhenReady || _preparedNext is not { IsCompleted: true } )
			return;
		_startWhenReady = false;
		StartTrack( 0, useCrossfade: false );
	}

	public void LoadLevelMusic( string levelName )
		=> LoadMusic( $"levels/{levelName}/Music/MusicHD.sdt", levelName );

	/// <summary>Plays the tracks of one archive, replacing what is playing.</summary>
	public void LoadMusic( string musicPath, string levelName, bool inBackground = false )
	{
		Stop();
		CleanupArchive();

		_trackNames.Clear();
		_currentTrackIndex = 0;
		_preparedNext = null;
		_preparedNextIndex = -1;
		_startWhenReady = false;

		try
		{
			var fs = (BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem;

			if ( !fs.FileExists(musicPath) )
			{
				GD.Print($"[MusicPlayer] No music found at {musicPath}");
				return;
			}

			using var stream = fs.OpenRead(musicPath);
			_musicArchive = new SdtArchive(stream);

			_trackNames = _musicArchive.GetFiles("")
				.Where(f => !string.IsNullOrEmpty(f))
				.OrderBy(f => f, new NaturalStringComparer())
				.ToList();

			GD.Print($"[MusicPlayer] Loaded {_trackNames.Count} tracks from {levelName}");

			if ( _trackNames.Count == 0 )
				return;

			if ( inBackground )
			{
				var first = ReadTrack( 0 );
				_preparedNext = Task.Run( () => first == null ? null : Mp2Audio.Decode( first ) );
				_preparedNextIndex = 0;
				_startWhenReady = true;
			}
			else
				StartTrack(_currentTrackIndex, useCrossfade: false);
		}
		catch (System.Exception ex)
		{
			GD.PrintErr($"[MusicPlayer] Error loading music: {ex}");
			CleanupArchive();
		}
	}

	private void StartTrack( int index, bool useCrossfade )
	{
		if ( _musicArchive == null || index < 0 || index >= _trackNames.Count )
			return;

		CancelScheduledCrossfade();

		AudioStream? streamToPlay = null;

		if ( _preparedNext != null && _preparedNextIndex == index )
		{
			// Decoded since the previous track started; this waits only on an early skip.
			streamToPlay = Mp2Audio.FromDecoded( _preparedNext.GetAwaiter().GetResult() );
			_preparedNext = null;
			_preparedNextIndex = -1;
		}
		else
		{
			streamToPlay = Mp2Audio.Stream( ReadTrack( index ) );
		}

		if ( streamToPlay == null )
		{
			GD.PrintErr($"[MusicPlayer] Failed to prepare track at index {index}");
			_currentTrackIndex = index + 1;
			if ( _currentTrackIndex < _trackNames.Count )
				StartTrack(_currentTrackIndex, useCrossfade: false);
			return;
		}

		if ( !useCrossfade || !_activePlayer.Playing )
		{
			_activePlayer.Stop();
			_activePlayer.Stream = streamToPlay;
			_activePlayer.VolumeDb = ResolveScaledDb( NormalDb );
			_activePlayer.Play();
		}
		else
		{
			_idlePlayer.Stop();
			_idlePlayer.Stream = streamToPlay;
			_idlePlayer.VolumeDb = ResolveScaledDb( SilentDb );
			_idlePlayer.Play();

			_crossfadeTween?.Kill();
			_crossfadeTween = CreateTween();
			_crossfadeTween.SetParallel(true);
			_crossfadeTween.SetTrans(Tween.TransitionType.Sine);
			_crossfadeTween.SetEase(Tween.EaseType.InOut);
			_crossfadeTween.TweenProperty(_activePlayer, "volume_db", ResolveScaledDb( SilentDb ), CrossfadeDurationSeconds);
			_crossfadeTween.TweenProperty(_idlePlayer, "volume_db", ResolveScaledDb( NormalDb ), CrossfadeDurationSeconds);
			_crossfadeTween.Finished += OnCrossfadeFinished;
		}

		_currentTrackIndex = index;
		ScheduleUpcomingCrossfade();
		PrepareFollowingTrack();
	}

	private void OnCrossfadeFinished()
	{
		_crossfadeTween = null;

		_activePlayer.Stop();
		_activePlayer.Stream = null;
		_activePlayer.VolumeDb = ResolveScaledDb( SilentDb );

		var previousActive = _activePlayer;
		_activePlayer = _idlePlayer;
		_idlePlayer = previousActive;
	}

	private void ApplyVolumeScale()
	{
		if ( _playerA == null || _playerB == null )
			return;

		_playerA.VolumeDb = ResolveScaledDb( _activePlayer == _playerA ? NormalDb : SilentDb );
		_playerB.VolumeDb = ResolveScaledDb( _activePlayer == _playerB ? NormalDb : SilentDb );
	}

	private float ResolveScaledDb( float baseDb )
	{
		return _volumeScale <= 0.0001f ? -80f : baseDb + Mathf.LinearToDb( _volumeScale );
	}

	private void ScheduleUpcomingCrossfade()
	{
		CancelScheduledCrossfade();

		if ( _activePlayer.Stream == null )
			return;

		int nextIndex = _currentTrackIndex + 1;
		if ( nextIndex >= _trackNames.Count )
			return;

		double length = _activePlayer.Stream.GetLength();
		if ( length <= 0.0 )
			return;

		float triggerDelay = (float)(length - CrossfadeDurationSeconds);

		// If overlap is disabled, switch exactly at track end.
		if ( triggerDelay < 0.0f )
			triggerDelay = 0.0f;

		_crossfadeTimer = GetTree().CreateTimer(triggerDelay);
		_crossfadeTimer.Timeout += OnCrossfadeTimerTimeout;
	}

	private void OnCrossfadeTimerTimeout()
	{
		_crossfadeTimer = null;

		int nextIndex = _currentTrackIndex + 1;
		if ( nextIndex >= _trackNames.Count )
			return;

		StartTrack(nextIndex, useCrossfade: true);
	}

	// A whole track takes a while to decode: do it off the main thread.
	private void PrepareFollowingTrack()
	{
		int nextIndex = _currentTrackIndex + 1;
		if ( nextIndex >= _trackNames.Count )
		{
			_preparedNext = null;
			_preparedNextIndex = -1;
			return;
		}

		if ( _preparedNextIndex == nextIndex && _preparedNext != null )
			return;

		var data = ReadTrack( nextIndex );
		_preparedNext = Task.Run( () => data == null ? null : Mp2Audio.Decode( data ) );
		_preparedNextIndex = nextIndex;
	}

	private byte[]? ReadTrack( int index )
	{
		if ( _musicArchive == null || index < 0 || index >= _trackNames.Count )
			return null;

		var trackName = _trackNames[index];
		try
		{
			if ( _musicArchive.GetFile( trackName ) is MP2File mp2File && mp2File.GetData() is { Length: > 0 } data )
				return data;
			GD.PrintErr($"[MusicPlayer] Track has no MP2 data: {trackName}");
		}
		catch (System.Exception ex)
		{
			GD.PrintErr($"[MusicPlayer] Error reading track {trackName}: {ex}");
		}
		return null;
	}



	private void OnAnyTrackFinished()
	{
		// Fallback only.
		if ( !IsPlaying )
		{
			int nextIndex = _currentTrackIndex + 1;
			if ( nextIndex < _trackNames.Count )
				StartTrack(nextIndex, useCrossfade: false);
		}
	}

	public void Stop()
	{
		PreviewParkMusic( null );
		_paused = false;
		StopPark();
		CancelScheduledCrossfade();
		_crossfadeTween?.Kill();
		_crossfadeTween = null;

		_playerA?.Stop();
		_playerB?.Stop();

		if ( _playerA != null )
		{
			_playerA.StreamPaused = false;
			_playerA.Stream = null;
			_playerA.VolumeDb = NormalDb;
		}

		if ( _playerB != null )
		{
			_playerB.StreamPaused = false;
			_playerB.Stream = null;
			_playerB.VolumeDb = SilentDb;
		}

		_activePlayer = _playerA;
		_idlePlayer = _playerB;
		_preparedNext = null;
		_preparedNextIndex = -1;
	}

	public void Pause() => SetPaused( true );

	public void Resume() => SetPaused( false );

	private void SetPaused( bool paused )
	{
		_paused = paused;
		_previewMusic?.SetPaused( paused );
		UpdateStreamPause();
	}

	private void UpdateStreamPause()
	{
		_playerA.StreamPaused = _playerB.StreamPaused = _paused || _previewMusic != null;
	}

	public void NextTrack()
	{
		if ( SkipParkTrack() )
			return;

		if ( _trackNames.Count == 0 )
			return;

		int nextIndex = _currentTrackIndex + 1;
		if ( nextIndex >= _trackNames.Count )
			return;

		StartTrack(nextIndex, useCrossfade: true);
	}

	public void PlayTrack( int index )
	{
		if ( PlayParkTrack( index ) )
			return;

		if ( index < 0 || index >= _trackNames.Count )
			return;

		StartTrack(index, useCrossfade: _activePlayer.Playing);
	}

	public override void _Notification( int what )
	{
		if ( what == NotificationPredelete )
		{
			Stop();
			CleanupArchive();
		}
	}

	private void CleanupArchive()
	{
		try
		{
			_musicArchive?.Dispose();
		}
		catch
		{
		}
		finally
		{
			_musicArchive = null;
		}
	}


	private void CancelScheduledCrossfade()
	{
		if ( _crossfadeTimer != null )
		{
			try
			{
				_crossfadeTimer.Timeout -= OnCrossfadeTimerTimeout;
			}
			catch
			{
			}
			_crossfadeTimer = null;
		}
	}

}
