using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTP;

/// <summary>
/// Loads, caches, and plays UI sound effects from the global sound banks.
/// Access via <see cref="UiSoundPlayer.Play"/> from any UI component.
/// </summary>
public partial class UiSoundPlayer : Node
{
	public enum UiSound
	{
		Error,       // blnl_error1 — no money
		Error3,       // error3 — invalid action
		Bomb,        // bomb1 — destroy with delete tool
		Button,      // BUTTON01 — click button (not tabs)
		Camera,      // camera1 — screenshot
		CameraStatic,
		ParkEnter,
		ConnectPath, // connectPath — finish queue-to-path connection
		GoldKey,     // goldkey — earn gold key
		GoldTicket,  // goldticket — earn gold ticket
		LayRide,     // layride — place ride / shop / showcase
		LaySmall,    // laysmall — place 1×1 item
		TearUp,      // tearup — delete path only
		MenuText,    // menutext — unknown
		MpArrow,     // mp_arrow — unknown
		Alert,     // rj_alert — messaging alert
		LayPath,  // rj_laypath_2 — place path
		Select,      // Select3 — switch tabs
		Toggle,      // selme2 — toggle something
		TextClick,   // textclick — main menu
	}

	private static readonly Dictionary<UiSound, string> SoundStems = new()
	{
		[UiSound.Error]       = "blnl_error1",
		[UiSound.Error3]       = "error3",
		[UiSound.Bomb]        = "bomb1",
		[UiSound.Button]      = "BUTTON01",
		[UiSound.Camera]      = "camera1",
		[UiSound.ConnectPath] = "connectPath",
		[UiSound.GoldKey]     = "goldkey",
		[UiSound.GoldTicket]  = "goldticket",
		[UiSound.LayRide]     = "layride",
		[UiSound.LaySmall]    = "laysmall",
		[UiSound.TearUp]      = "tearup",
		[UiSound.MenuText]    = "menutext",
		[UiSound.TextClick]   = "textclick",
		[UiSound.MpArrow]     = "mp_arrow",
		[UiSound.Alert]     = "rj_alert",
		[UiSound.LayPath]  = "rj_laypath_2",
		[UiSound.Select]      = "Select3",
		[UiSound.Toggle]      = "Select3",
	};

	public static UiSoundPlayer? Instance { get; private set; }

	/// <summary>Plays a UI sound. Safe to call before init completes (silently ignored).</summary>
	public static void Play( UiSound sound ) => Instance?.PlaySound( sound );

	private readonly Dictionary<UiSound, AudioStream> _streams = new();
	private readonly AudioStreamPlayer[] _pool = new AudioStreamPlayer[8];
	private int _poolNext;
	private float _volumeScale = 0.85f;

	public override void _Ready()
	{
		Instance = this;
		Name = "UiSoundPlayer";
		ProcessMode = ProcessModeEnum.Always;

		for ( int i = 0; i < _pool.Length; i++ )
		{
			_pool[i] = new AudioStreamPlayer { Bus = "Master", VolumeDb = ResolveVolumeDb() };
			AddChild( _pool[i] );
		}

		LoadSounds( "global/sound/sfUiHD.sdt", SoundStems );
		LoadSounds( "global/sound/SfxHD.sdt", new() { [UiSound.ParkEnter] = "keyexplode" } );
		LoadSounds( "global/sound/RideHD.sdt", new() { [UiSound.CameraStatic] = "statik1" } );
	}

	private void LoadSounds( string sdtPath, Dictionary<UiSound, string> stems )
	{
		try
		{
			var fs = (BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem;
			if ( !fs.FileExists( sdtPath ) )
			{
				GD.PrintErr( $"[UiSoundPlayer] {sdtPath} not found." );
				return;
			}

			using var stream = fs.OpenRead( sdtPath );
			using var archive = new SdtArchive( stream );

			foreach ( var (sound, stem) in stems )
			{
				var mp2 = archive.soundFiles.FirstOrDefault( f =>
					f.Name.StartsWith( stem, StringComparison.OrdinalIgnoreCase ) );
				if ( mp2 == null )
				{
					GD.PrintErr( $"[UiSoundPlayer] '{stem}' not found in {sdtPath}." );
					continue;
				}

				// Game.exe 0x006a5381 starts a 300 ms timer for event 309 (0x006a53b8).
				var audioStream = Mp2Audio.Stream( mp2.SoundData, sound == UiSound.CameraStatic ? 0.3 : 0 );
				if ( audioStream != null )
					_streams[sound] = audioStream;
			}
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[UiSoundPlayer] Failed to load {sdtPath}: {ex.Message}" );
		}
	}


	private void PlaySound( UiSound sound )
	{
		if ( !_streams.TryGetValue( sound, out var stream ) )
			return;

		// Round-robin pool to allow polyphonic playback
		var player = _pool[_poolNext % _pool.Length];
		_poolNext++;
		player.Stream = stream;
		player.VolumeDb = ResolveVolumeDb();
		player.Play();
	}

	public void SetVolumeScale( float scale )
	{
		_volumeScale = Mathf.Clamp( scale, 0f, 1f );
		float volumeDb = ResolveVolumeDb();
		foreach ( var player in _pool )
			player.VolumeDb = volumeDb;
	}

	public override void _Notification( int what )
	{
		if ( what == NotificationPredelete )
			Instance = null;
	}



	private float ResolveVolumeDb()
	{
		return _volumeScale <= 0.0001f ? -80f : -8f + Mathf.LinearToDb( _volumeScale );
	}
}
