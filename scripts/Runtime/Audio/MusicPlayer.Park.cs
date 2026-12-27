using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using OpenTP;

/// <summary>
/// The park music of the original: short tracks played end to end without a fade, each one
/// drawn from the intensity group the park's level leads to. A generator stream joins them
/// to the sample. See docs/decompile/subsystem-music.md.
/// </summary>
public sealed partial class MusicPlayer
{
	// The next track is chosen and decoded this long before the current one ends.
	private const double ParkLookaheadSeconds = 3.0;

	private sealed record Clip( int Sound, byte[] Pcm, int Rate, int Channels, int Level, int Group )
	{
		public int Frames => Pcm.Length / 2 / Channels;
	}

	private MusicPlayer? _previewMusic;
	private MusicTracks? _parkTracks;
	private MusicSequencer? _sequencer;
	private Func<int>? _parkLevel;
	private AudioStreamGeneratorPlayback? _parkPlayback;
	private Clip? _clip;
	private Task<Clip?>? _nextClip;
	private int _clipFrame;

	/// <summary>The intensity group of the track being heard, from 1; 0 outside a park.</summary>
	public int ParkGroup => _clip is { } clip ? clip.Group + 1 : 0;

	/// <summary>One line on what is heard, for the tools.</summary>
	public string DescribeMusic()
		=> $"group {ParkGroup} track {(_clip == null ? "" : CurrentTrackName)} at {PlaybackPositionSeconds:0.0}s " +
			$"of {(_clip is { } clip ? (double)clip.Frames / clip.Rate : 0):0.0}s playing {IsPlaying}";

	/// <summary>Plays a level's park music, following <paramref name="level"/> (0 to 89).</summary>
	public void LoadParkMusic( string levelName, Func<int> level )
	{
		Stop();
		CleanupArchive();
		_trackNames.Clear();
		_currentTrackIndex = 0;
		_startWhenReady = false;

		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		var folder = $"levels/{levelName}/Music";
		try
		{
			using var mapStream = fs.OpenRead( $"{folder}/cat_musicSFX.map" );
			using var soundStream = fs.OpenRead( $"{folder}/MusicHD.sdt" );
			var map = new MusicMapFile( mapStream );
			var tracks = new MusicTracks( soundStream );

			_parkTracks = tracks;
			_parkLevel = level;
			_sequencer = new MusicSequencer( map, () => Random.Shared.Next( 0x10000 ), tracks.Has );
			_trackNames = Enumerable.Range( 1, tracks.Count )
				.Select( i => tracks.Has( i ) ? tracks.Name( i ) : $"track {i} (damaged)" ).ToList();

			int damaged = Enumerable.Range( 1, tracks.Count ).Count( i => !tracks.Has( i ) );
			if ( damaged > 0 )
				GD.PushWarning( $"[MusicPlayer] {folder}/MusicHD.sdt: {damaged} of {tracks.Count} tracks are unreadable" );
			GD.Print( $"[MusicPlayer] Park music of {levelName}: {tracks.Count} tracks in {map.Groups.Length} groups" );
		}
		catch ( Exception ex )
		{
			GD.PushWarning( $"[MusicPlayer] No park music for {levelName}: {ex.Message}" );
			StopPark();
		}
	}

	/// <summary>Temporarily plays another park's opening music while the atlas is on it.</summary>
	internal void PreviewParkMusic( string? levelName )
	{
		if ( _previewMusic is { } previous )
		{
			_previewMusic = null;
			previous.Stop();
			previous.QueueFree();
		}
		else if ( levelName == null )
			return;

		if ( levelName != null )
		{
			var preview = new MusicPlayer { Name = "AtlasMusic" };
			AddChild( preview );
			preview.LoadParkMusic( levelName, () => 0 );
			if ( preview.TrackCount > 0 )
			{
				_previewMusic = preview;
				preview.SetVolumeScale( _volumeScale );
				preview.SetPaused( _paused );
			}
			else
				preview.QueueFree();
		}

		UpdateStreamPause();
	}

	private void ProcessPark()
	{
		if ( _sequencer == null || IsPaused || _previewMusic != null )
			return;

		if ( _clip == null )
		{
			_nextClip ??= PrepareClip();
			if ( _nextClip is not { IsCompleted: true } )
				return;
			TakeNextClip();
			if ( _clip == null )
				return;
		}

		var clip = _clip;
		if ( _parkPlayback == null || ((AudioStreamGenerator)_playerA.Stream).MixRate != clip.Rate )
			StartGenerator( clip.Rate );

		if ( _nextClip == null && clip.Frames - _clipFrame <= ParkLookaheadSeconds * clip.Rate )
			_nextClip = PrepareClip();

		FillGenerator();
	}

	private void FillGenerator()
	{
		int room = _parkPlayback!.GetFramesAvailable();
		while ( room > 0 && _clip is { } clip )
		{
			if ( _clipFrame >= clip.Frames )
			{
				// A late decode leaves silence until it is done; another rate waits a frame.
				if ( _nextClip is not { IsCompleted: true } )
					return;
				TakeNextClip();
				if ( _clip != null && _clip.Rate != clip.Rate )
					return;
				continue;
			}

			int count = Math.Min( room, clip.Frames - _clipFrame );
			var frames = new Godot.Vector2[count];
			for ( int i = 0; i < count; i++ )
			{
				int at = (_clipFrame + i) * clip.Channels * 2;
				float left = BitConverter.ToInt16( clip.Pcm, at ) / 32768f;
				float right = clip.Channels == 2 ? BitConverter.ToInt16( clip.Pcm, at + 2 ) / 32768f : left;
				frames[i] = new Godot.Vector2( left, right );
			}

			_parkPlayback.PushBuffer( frames );
			_clipFrame += count;
			room -= count;
		}
	}

	private void StartGenerator( int rate )
	{
		_playerA.Stop();
		_playerA.Stream = new AudioStreamGenerator { MixRate = rate, BufferLength = 0.5f };
		_playerA.VolumeDb = ResolveScaledDb( NormalDb );
		_playerA.Play();
		_parkPlayback = (AudioStreamGeneratorPlayback)_playerA.GetStreamPlayback();
	}

	private void TakeNextClip()
	{
		_clip = _nextClip!.Result;
		_nextClip = null;
		_clipFrame = 0;
		if ( _clip == null )
			return;

		_currentTrackIndex = _clip.Sound - 1;
		GD.Print( $"[MusicPlayer] level {_clip.Level}: group {_clip.Group + 1}, {CurrentTrackName}" );
	}

	// The level is read when the track is chosen, so a change is heard from the next one.
	private Task<Clip?>? PrepareClip()
	{
		int level = _parkLevel!();
		return _sequencer!.Next( level ) is { } sample ? DecodeClip( sample.Sound, level, sample.DurationMs ) : null;
	}

	// MPEG frames pad a track with silence; the map's duration is its true length, so the
	// next one follows without a gap.
	private Task<Clip?> DecodeClip( int sound, int level, int durationMs = 0 )
	{
		var data = _parkTracks!.Data( sound );
		int group = _sequencer!.Group;
		return Task.Run( () =>
		{
			if ( Mp2Audio.Decode( data ) is not var (pcm, rate, channels) )
				return null;
			long length = (long)durationMs * rate / 1000 * channels * 2;
			if ( length > 0 && length < pcm.Length )
				Array.Resize( ref pcm, (int)length );
			return new Clip( sound, pcm, rate, channels, level, group );
		} );
	}

	private bool SkipParkTrack()
	{
		if ( _sequencer == null )
			return false;
		_nextClip ??= PrepareClip();
		if ( _clip != null )
			_clipFrame = _clip.Frames;
		return true;
	}

	private bool PlayParkTrack( int index )
	{
		if ( _sequencer == null )
			return false;
		if ( _parkTracks!.Has( index + 1 ) )
		{
			_nextClip = DecodeClip( index + 1, _parkLevel!() );
			if ( _clip != null )
				_clipFrame = _clip.Frames;
		}

		return true;
	}

	private void StopPark()
	{
		_parkTracks = null;
		_sequencer = null;
		_parkLevel = null;
		_parkPlayback = null;
		_clip = null;
		_nextClip = null;
		_clipFrame = 0;
	}
}
