using Godot;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using OpenTPW;

/// <summary>
/// Loads and plays music tracks from a level's musichd.sdt file.
/// Plays tracks sequentially by name order.
/// MP2 tracks are converted to WAV using ffmpeg for Godot playback.
/// </summary>
public partial class MusicPlayer : Node
{
	private AudioStreamPlayer _streamPlayer = null!;
	private List<string> _trackNames = new();
	private int _currentTrackIndex = 0;
	private SdtArchive _musicArchive = null!;
	private string _tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opentpi_music");
	private bool _ffmpegAvailable = false;

	public IReadOnlyList<string> TrackNames => _trackNames;
	public int TrackCount => _trackNames.Count;
	public int CurrentTrackIndex => _currentTrackIndex;
	public string CurrentTrackName => _currentTrackIndex >= 0 && _currentTrackIndex < _trackNames.Count
		? _trackNames[_currentTrackIndex]
		: "";
	public bool IsPaused => _streamPlayer != null && _streamPlayer.StreamPaused;
	public bool IsPlaying => _streamPlayer != null && _streamPlayer.Playing;
	public float PlaybackPositionSeconds => _streamPlayer?.GetPlaybackPosition() ?? 0f;
	public bool FfmpegAvailable => _ffmpegAvailable;

	public override void _Ready()
	{
		_streamPlayer = new AudioStreamPlayer
		{
			Bus = "Master"
		};
		AddChild(_streamPlayer);
		_streamPlayer.Finished += OnTrackFinished;

		// Check if ffmpeg is available for audio conversion
		_ffmpegAvailable = CheckFfmpegAvailability();
		if (!_ffmpegAvailable)
		{
			GD.PrintErr("[MusicPlayer] WARNING: ffmpeg not found. MP2 music conversion will fail.");
			GD.PrintErr("[MusicPlayer] Install ffmpeg to enable music playback.");
		}

		// Create temp directory if needed
		if (!System.IO.Directory.Exists(_tempDir))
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
			process?.WaitForExit(2000);
			return process?.ExitCode == 0;
		}
		catch
		{
			return false;
		}
	}

	/// <summary>
	/// Loads music from the specified level directory.
	/// </summary>
	public void LoadLevelMusic(string levelName)
	{
		try
		{
			var musicPath = $"levels/{levelName}/Music/musichd.sdt";
			var fs = (BaseFileSystem)OpenTPW.Common.GlobalNamespace.FileSystem;
			
			if (!fs.FileExists(musicPath))
			{
				GD.Print($"[MusicPlayer] No music found at {musicPath}");
				return;
			}

			using var stream = fs.OpenRead(musicPath);
			_musicArchive = new SdtArchive(stream);

			// Extract track names and sort them
			_trackNames = _musicArchive.GetFiles("")
				.Where(f => !string.IsNullOrEmpty(f))
				.OrderBy(f => f)
				.ToList();

			GD.Print($"[MusicPlayer] Loaded {_trackNames.Count} tracks from {levelName}");
			
			// Start playing first track
			_currentTrackIndex = 0;
			PlayNextTrack();
		}
		catch (System.Exception ex)
		{
			GD.PrintErr($"[MusicPlayer] Error loading music: {ex.Message}");
		}
	}

	private void PlayNextTrack()
	{
		if (_trackNames.Count == 0 || _currentTrackIndex >= _trackNames.Count)
		{
			GD.Print("[MusicPlayer] All tracks finished");
			return;
		}

		var trackName = _trackNames[_currentTrackIndex];
		GD.Print($"[MusicPlayer] Playing track {_currentTrackIndex + 1}/{_trackNames.Count}: {trackName}");

		try
		{
			var mp2File = (MP2File)_musicArchive.GetFile(trackName);
			var audioData = mp2File.GetData();

			// Save MP2 to temporary file
			var tempMp2Path = System.IO.Path.Combine(_tempDir, $"music_{_currentTrackIndex}.mp2");
			var tempWavPath = System.IO.Path.Combine(_tempDir, $"music_{_currentTrackIndex}.wav");

			System.IO.File.WriteAllBytes(tempMp2Path, audioData);

			// Convert MP2 to WAV using ffmpeg
			if (!_ffmpegAvailable)
			{
				GD.PrintErr($"[MusicPlayer] Cannot play {trackName} - ffmpeg not available");
				_currentTrackIndex++;
				PlayNextTrack();
				return;
			}

			// Run ffmpeg conversion (blocking, but fast for single tracks)
			var psi = new ProcessStartInfo
			{
				FileName = "ffmpeg",
				Arguments = $"-i \"{tempMp2Path}\" -y \"{tempWavPath}\"",
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true
			};

			using var process = Process.Start(psi);
			process?.WaitForExit(10000); // 10 second timeout

			if (!System.IO.File.Exists(tempWavPath))
			{
				GD.PrintErr($"[MusicPlayer] ffmpeg failed to convert {trackName}");
				_currentTrackIndex++;
				PlayNextTrack();
				return;
			}

			// Load WAV file using ResourceLoader
			// We need to use Godot's internal path system
			var wavUrl = $"file://{tempWavPath}";
			var audioStream = ResourceLoader.Load<AudioStream>(wavUrl);
			
			if (audioStream == null)
			{
				GD.PrintErr($"[MusicPlayer] Failed to load WAV as AudioStream: {wavUrl}");
				_currentTrackIndex++;
				PlayNextTrack();
				return;
			}

			_streamPlayer.Stream = audioStream;
			_streamPlayer.Play();

			// Cleanup temp MP2 file
			try { System.IO.File.Delete(tempMp2Path); }
			catch { }
		}
		catch (System.Exception ex)
		{
			GD.PrintErr($"[MusicPlayer] Error playing track {trackName}: {ex.Message}");
			_currentTrackIndex++;
			PlayNextTrack();
		}
	}

	private void OnTrackFinished()
	{
		GD.Print("[MusicPlayer] Track finished, playing next");
		_currentTrackIndex++;
		PlayNextTrack();
	}

	/// <summary>
	/// Stops music playback.
	/// </summary>
	public void Stop()
	{
		_streamPlayer.Stop();
		_streamPlayer.StreamPaused = false;
	}

	/// <summary>
	/// Pauses music playback.
	/// </summary>
	public void Pause()
	{
		_streamPlayer.StreamPaused = true;
	}

	/// <summary>
	/// Resumes music playback.
	/// </summary>
	public void Resume()
	{
		_streamPlayer.StreamPaused = false;
	}

	public void NextTrack()
	{
		if ( _trackNames.Count == 0 )
			return;

		Stop();
		_currentTrackIndex++;
		PlayNextTrack();
	}

	public void PlayTrack( int index )
	{
		if ( index < 0 || index >= _trackNames.Count )
			return;

		Stop();
		_currentTrackIndex = index;
		PlayNextTrack();
	}

	public override void _Notification(int what)
	{
		if (what == NotificationPredelete)
		{
			_musicArchive?.Dispose();
			
			// Cleanup temp files
			try
			{
				if (System.IO.Directory.Exists(_tempDir))
					System.IO.Directory.Delete(_tempDir, true);
			}
			catch { }
		}
	}
}
