using Godot;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using OpenTP;

/// <summary>
/// Loads and plays music tracks from a level's MusicHD.sdt file.
/// Plays tracks sequentially by name order.
/// MP2 tracks are converted to OGG using ffmpeg for Godot playback.
/// Uses two AudioStreamPlayers for gap-reduced track switching.
/// </summary>
public partial class MusicPlayer : Node
{
	private AudioStreamPlayer _playerA = null!;
	private AudioStreamPlayer _playerB = null!;
	private AudioStreamPlayer _activePlayer = null!;
	private AudioStreamPlayer _idlePlayer = null!;

	private List<string> _trackNames = new();
	private int _currentTrackIndex = 0;
	private SdtArchive? _musicArchive;
	private readonly string _tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opentpi_music");
	private bool _ffmpegAvailable = false;

	private Tween? _crossfadeTween;
	private SceneTreeTimer? _crossfadeTimer;
	private float _volumeScale = 0.85f;

	private AudioStream? _preparedNextStream;
	private int _preparedNextIndex = -1;

	// Set this to 0 for an instant handoff at the exact end of the track.
	// You can raise it later if you want overlap.
	private const float CrossfadeDurationSeconds = 0.0f;
	private const float SilentDb = -40.0f;
	private const float NormalDb = -5.0f;

	public IReadOnlyList<string> TrackNames => _trackNames;
	public int TrackCount => _trackNames.Count;
	public int CurrentTrackIndex => _currentTrackIndex;
	public string CurrentTrackName => _currentTrackIndex >= 0 && _currentTrackIndex < _trackNames.Count
		? _trackNames[_currentTrackIndex]
		: "";
	public bool IsPaused => _activePlayer != null && _activePlayer.StreamPaused;
	public bool IsPlaying => (_playerA != null && _playerA.Playing) || (_playerB != null && _playerB.Playing);
	public float PlaybackPositionSeconds => _activePlayer?.GetPlaybackPosition() ?? 0f;
	public bool FfmpegAvailable => _ffmpegAvailable;

	public void SetVolumeScale( float scale )
	{
		_volumeScale = Mathf.Clamp( scale, 0f, 1f );
		ApplyVolumeScale();
	}

	public override void _Ready()
	{
		_playerA = new AudioStreamPlayer
		{
			Bus = "Master",
			VolumeDb = ResolveScaledDb( NormalDb )
		};
		_playerB = new AudioStreamPlayer
		{
			Bus = "Master",
			VolumeDb = ResolveScaledDb( SilentDb )
		};

		AddChild(_playerA);
		AddChild(_playerB);

		_playerA.Finished += OnAnyTrackFinished;
		_playerB.Finished += OnAnyTrackFinished;

		_activePlayer = _playerA;
		_idlePlayer = _playerB;

		_ffmpegAvailable = CheckFfmpegAvailability();
		if ( !_ffmpegAvailable )
		{
			GD.PrintErr("[MusicPlayer] WARNING: ffmpeg not found. MP2 music conversion will fail.");
			GD.PrintErr("[MusicPlayer] Install ffmpeg to enable music playback.");
		}

		if ( !System.IO.Directory.Exists(_tempDir) )
			System.IO.Directory.CreateDirectory(_tempDir);
	}

	private bool CheckFfmpegAvailability()
	{
		try
		{
			var psi = new ProcessStartInfo
			{
				FileName = "ffmpeg",
				Arguments = "-version",
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true
			};

			using var process = Process.Start(psi);
			if ( process == null )
				return false;

			process.WaitForExit(2000);
			return process.ExitCode == 0;
		}
		catch
		{
			return false;
		}
	}

	public void LoadLevelMusic( string levelName )
	{
		Stop();
		CleanupArchive();
		CleanupTempFiles();

		_trackNames.Clear();
		_currentTrackIndex = 0;
		_preparedNextStream = null;
		_preparedNextIndex = -1;

		try
		{
			var musicPath = $"levels/{levelName}/Music/MusicHD.sdt";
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

		if ( _preparedNextStream != null && _preparedNextIndex == index )
		{
			streamToPlay = _preparedNextStream;
			_preparedNextStream = null;
			_preparedNextIndex = -1;
		}
		else
		{
			streamToPlay = ConvertTrackToOggStream(index);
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
		else if ( CrossfadeDurationSeconds <= 0.0f )
		{
			// Instant transition: stop current track exactly when the next one starts.
			_activePlayer.Stop();
			_activePlayer.Stream = null;
			_activePlayer.VolumeDb = ResolveScaledDb( SilentDb );

			_idlePlayer.Stop();
			_idlePlayer.Stream = streamToPlay;
			_idlePlayer.VolumeDb = ResolveScaledDb( NormalDb );
			_idlePlayer.Play();

			var previousActive = _activePlayer;
			_activePlayer = _idlePlayer;
			_idlePlayer = previousActive;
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

	private void PrepareFollowingTrack()
	{
		int nextIndex = _currentTrackIndex + 1;
		if ( nextIndex >= _trackNames.Count )
		{
			_preparedNextStream = null;
			_preparedNextIndex = -1;
			return;
		}

		if ( _preparedNextIndex == nextIndex && _preparedNextStream != null )
			return;

		_preparedNextStream = ConvertTrackToOggStream(nextIndex);
		_preparedNextIndex = _preparedNextStream != null ? nextIndex : -1;
	}

	private AudioStream? ConvertTrackToOggStream( int index )
	{
		if ( _musicArchive == null )
			return null;

		if ( !_ffmpegAvailable )
		{
			GD.PrintErr("[MusicPlayer] Cannot convert track - ffmpeg not available");
			return null;
		}

		if ( index < 0 || index >= _trackNames.Count )
			return null;

		var trackName = _trackNames[index];
		string tempMp2Path = System.IO.Path.Combine(_tempDir, $"music_{index}.mp2");
		string tempOggPath = System.IO.Path.Combine(_tempDir, $"music_{index}.ogg");

		try
		{
			var file = _musicArchive.GetFile(trackName);
			if ( file is not MP2File mp2File )
			{
				GD.PrintErr($"[MusicPlayer] Track is not an MP2File: {trackName}");
				return null;
			}

			var audioData = mp2File.GetData();
			if ( audioData == null || audioData.Length == 0 )
			{
				GD.PrintErr($"[MusicPlayer] Track has no audio data: {trackName}");
				return null;
			}

			TryDeleteFile(tempMp2Path);
			TryDeleteFile(tempOggPath);

			System.IO.File.WriteAllBytes(tempMp2Path, audioData);

			var psi = new ProcessStartInfo
			{
				FileName = "ffmpeg",
				Arguments = $"-y -loglevel error -i \"{tempMp2Path}\" -vn -c:a libvorbis \"{tempOggPath}\"",
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true
			};

			using var process = Process.Start(psi);
			if ( process == null )
			{
				GD.PrintErr($"[MusicPlayer] Failed to start ffmpeg for {trackName}");
				return null;
			}

			process.WaitForExit(10000);

			if ( !process.HasExited )
			{
				try { process.Kill(); } catch { }
				GD.PrintErr($"[MusicPlayer] ffmpeg timed out for {trackName}");
				return null;
			}

			if ( process.ExitCode != 0 || !System.IO.File.Exists(tempOggPath) )
			{
				var ffmpegError = process.StandardError.ReadToEnd();
				GD.PrintErr($"[MusicPlayer] ffmpeg failed to convert {trackName}: {ffmpegError}");
				return null;
			}

			var fileInfo = new System.IO.FileInfo(tempOggPath);
			if ( !fileInfo.Exists || fileInfo.Length == 0 )
			{
				GD.PrintErr($"[MusicPlayer] Converted OGG is empty for {trackName}");
				return null;
			}

			var audioStream = AudioStreamOggVorbis.LoadFromFile(tempOggPath);
			if ( audioStream == null )
			{
				GD.PrintErr($"[MusicPlayer] Failed to load OGG stream from file: {tempOggPath}");
				return null;
			}

			TryDeleteFile(tempMp2Path);
			return audioStream;
		}
		catch (System.Exception ex)
		{
			GD.PrintErr($"[MusicPlayer] Error converting track {trackName}: {ex}");
			return null;
		}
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
		_preparedNextStream = null;
		_preparedNextIndex = -1;
	}

	public void Pause()
	{
		_playerA.StreamPaused = true;
		_playerB.StreamPaused = true;
	}

	public void Resume()
	{
		_playerA.StreamPaused = false;
		_playerB.StreamPaused = false;
	}

	public void NextTrack()
	{
		if ( _trackNames.Count == 0 )
			return;

		int nextIndex = _currentTrackIndex + 1;
		if ( nextIndex >= _trackNames.Count )
			return;

		StartTrack(nextIndex, useCrossfade: true);
	}

	public void PlayTrack( int index )
	{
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
			CleanupTempFiles();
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

	private void CleanupTempFiles()
	{
		try
		{
			if ( !System.IO.Directory.Exists(_tempDir) )
				return;

			foreach ( var filePath in System.IO.Directory.EnumerateFiles(_tempDir, "music_*.*") )
				TryDeleteFile(filePath);
		}
		catch
		{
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

	private static void TryDeleteFile( string path )
	{
		try
		{
			if ( System.IO.File.Exists(path) )
				System.IO.File.Delete(path);
		}
		catch
		{
		}
	}
}
