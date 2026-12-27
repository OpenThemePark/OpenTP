using Godot;
using System;
using System.Collections.Generic;

public enum GameLanguage
{
	English,
	French,
	Dutch,
	German,
	Swedish,
}

public enum CameraRotationMode
{
	Smooth,
	Step90Degrees,
}

public enum CameraScrollingMode
{
	RightMouseButton,
	BorderScrolls,
	Both,
}

public enum ScreenModeSetting { Windowed, Borderless, Exclusive }

public enum VSyncSetting { Off, On, Adaptive, Mailbox }

public enum UpscaleFilter { Bilinear, Fsr1, Fsr2 }

public enum ScreenSmoothing { Off, Fxaa, Smaa }

/// <summary>Button pictures of the pad: Type 1, 2 and 3 in the settings.</summary>
public enum PadType { PlayStation, Xbox, Nintendo }

public enum TextureSampling { Pixel, Smooth, Aniso2, Aniso4, Aniso8, Aniso16 }

public static class GameOptions
{
	private const string ConfigPath = "user://opentp_options.cfg";

	private static bool _loaded;

	public static event Action? Changed;

	public static ScreenModeSetting ScreenMode { get; set; } = ScreenModeSetting.Windowed;
	/// <summary>Monitor to use, or -1 to stay on the current one.</summary>
	public static int Screen { get; set; } = -1;
	/// <summary>Window size when windowed; 0 keeps the size the game was launched with.</summary>
	public static int WindowWidth { get; set; }
	public static int WindowHeight { get; set; }
	public static VSyncSetting VSync { get; set; } = VSyncSetting.On;
	/// <summary>Frame rate cap, 0 for none.</summary>
	public static int MaxFps { get; set; }
	public static bool ShowFps { get; set; }
	/// <summary>What a dual screen handheld does with its lower screen.</summary>
	public static SecondScreenMode SecondScreen { get; set; } = SecondScreenMode.Auto;
	public static int RenderScalePercent { get; set; } = 100;
	public static UpscaleFilter Upscaler { get; set; } = UpscaleFilter.Bilinear;
	public static int MsaaSamples { get; set; } = 4;
	public static ScreenSmoothing Smoothing { get; set; } = ScreenSmoothing.Off;
	public static TextureSampling Sampling { get; set; } = TextureSampling.Smooth;

	private static FpsCounter? _fpsCounter;

	public static int MasterVolumePercent { get; set; } = 100;
	public static int MusicVolumePercent { get; set; } = 85;
	public static int UiVolumePercent { get; set; } = 85;
	public static int EffectsVolumePercent { get; set; } = 85;

	public static bool EnableAdvisor { get; set; } = true;
	public static bool Tooltips { get; set; } = true;
	public static bool Confirmations { get; set; } = true;
	public static bool AnimateMenus { get; set; } = true;
	public static bool RadialMouseMenu { get; set; }
	public static PadType PadType { get; set; } = PadType.PlayStation;
	// Some handhelds report their face buttons by the letter printed on them.
	public static bool PadSwapXY { get; set; }
	public static bool PadSwapAB { get; set; }

	/// <summary>The button the game reads for the one the pad reports.</summary>
	public static JoyButton PadRemap( JoyButton button ) => button switch
	{
		JoyButton.X when PadSwapXY => JoyButton.Y,
		JoyButton.Y when PadSwapXY => JoyButton.X,
		JoyButton.A when PadSwapAB => JoyButton.B,
		JoyButton.B when PadSwapAB => JoyButton.A,
		_ => button,
	};

	// The game names its actions after the PlayStation shapes; the other types write the
	// letter of the button to press.
	private static string? PadLetter( string prompt )
	{
		JoyButton? button = prompt switch
		{
			"cross" => JoyButton.A, "circle" => JoyButton.B, "square" => JoyButton.X, "triangle" => JoyButton.Y, _ => null,
		};
		if ( PadType == PadType.PlayStation || button is not { } read )
			return null;
		var pressed = PadRemap( read );
		// Android reports a button by the letter printed on it. Elsewhere it is reported by
		// its place, where Nintendo prints the other letter of each pair.
		if ( PadType == PadType.Nintendo && !OS.HasFeature( "android" ) )
			return pressed switch { JoyButton.A => "b", JoyButton.B => "a", JoyButton.X => "y", _ => "x" };
		return pressed switch { JoyButton.A => "a", JoyButton.B => "b", JoyButton.X => "x", _ => "y" };
	}

	/// <summary>Picture of a prompt for the chosen pad type.</summary>
	public static string PadIcon( string prompt ) => PadLetter( prompt ) is { } letter
		? $"res://content/input/{(PadType == PadType.Xbox ? "xb" : "nt")}_{letter}.png"
		: $"res://content/input/ps_{prompt}.png";

	/// <summary>The same prompt written in a line of text.</summary>
	public static string PadName( string prompt ) => PadLetter( prompt )?.ToUpperInvariant() ?? prompt switch
	{
		"cross" => "✕", "circle" => "○", "square" => "□", "triangle" => "△", _ => prompt,
	};
	public static bool ShowTipOfTheDay { get; set; } = true;
	/// <summary>The current objective in the top right corner, and whether it is folded.</summary>
	public static bool ShowObjectiveTracker { get; set; } = true;
	public static bool ObjectiveTrackerFolded { get; set; }
	public static int GameSpeedPercent { get; set; } = 100;
	public static CameraRotationMode RotationMode { get; set; } = CameraRotationMode.Step90Degrees;
	/// <summary>View turn once a ride's queue is connected, to link its exit. 0 keeps the view.</summary>
	public static int ExitViewTurnDegrees { get; set; } = 0;
	public static CameraScrollingMode ScrollingMode { get; set; } = CameraScrollingMode.Both;

	public static GameLanguage Language { get; set; } = GameLanguage.English;

	/// <summary>Install folders of the original games, empty when not chosen. See <see cref="GameData"/>.</summary>
	public static string IncPath { get; set; } = "";
	public static string WorldPath { get; set; } = "";

	/// <summary>Folders of mods/ left unmounted, from the next start on.</summary>
	public static HashSet<string> DisabledMods { get; } = new( StringComparer.OrdinalIgnoreCase );

	public static Dictionary<string, string> KeyboardBindings { get; } = new()
	{
		["Move Forward"] = "Z / Up",
		["Move Backward"] = "S / Down",
		["Move Left"] = "Q",
		["Move Right"] = "D",
		["Rotate Left"] = "A / Left",
		["Rotate Right"] = "E / Right",
		["Zoom In"] = "Wheel Up / Up",
		["Zoom Out"] = "Wheel Down / Down",
		["Pause / Menu"] = "P / Escape",
	};

	public static void EnsureLoaded()
	{
		if ( _loaded )
			return;

		_loaded = true;
		Load();
	}

	public static void Load()
	{
		var config = new ConfigFile();
		if ( config.Load( ConfigPath ) != Error.Ok )
			return;

		// "fullscreen" and "vsync" are what older files hold.
		ScreenMode = GetEnum( config, "graphics", "screen_mode",
			GetBool( config, "graphics", "fullscreen", false ) ? ScreenModeSetting.Exclusive : ScreenMode );
		VSync = GetEnum( config, "graphics", "vsync_mode",
			GetBool( config, "graphics", "vsync", true ) ? VSync : VSyncSetting.Off );
		Screen = GetInt( config, "graphics", "screen", Screen, -1, 16 );
		WindowWidth = GetInt( config, "graphics", "window_width", WindowWidth, 0, 16384 );
		WindowHeight = GetInt( config, "graphics", "window_height", WindowHeight, 0, 16384 );
		MaxFps = GetInt( config, "graphics", "max_fps", MaxFps, 0, 1000 );
		ShowFps = GetBool( config, "graphics", "show_fps", ShowFps );
		SecondScreen = GetEnum( config, "graphics", "second_screen", SecondScreen );
		RenderScalePercent = GetInt( config, "graphics", "render_scale_percent", RenderScalePercent, 50, 200 );
		Upscaler = GetEnum( config, "graphics", "upscaler", Upscaler );
		MsaaSamples = GetInt( config, "graphics", "msaa", MsaaSamples, 0, 8 );
		Smoothing = GetEnum( config, "graphics", "screen_smoothing", Smoothing );
		Sampling = GetEnum( config, "graphics", "texture_sampling", Sampling );

		MasterVolumePercent = GetInt( config, "sound", "master_percent", MasterVolumePercent, 0, 100 );
		MusicVolumePercent = GetInt( config, "sound", "music_percent", MusicVolumePercent, 0, 100 );
		UiVolumePercent = GetInt( config, "sound", "ui_percent", UiVolumePercent, 0, 100 );
		EffectsVolumePercent = GetInt( config, "sound", "effects_percent", EffectsVolumePercent, 0, 100 );

		EnableAdvisor = GetBool( config, "game", "enable_advisor", EnableAdvisor );
		Tooltips = GetBool( config, "game", "tooltips", Tooltips );
		Confirmations = GetBool( config, "game", "confirmations", Confirmations );
		AnimateMenus = GetBool( config, "game", "animate_menus", AnimateMenus );
		RadialMouseMenu = GetBool( config, "game", "radial_mouse_menu", false );
		PadType = GetEnum( config, "pad", "type", PadType );
		PadSwapXY = GetBool( config, "pad", "swap_xy", false );
		PadSwapAB = GetBool( config, "pad", "swap_ab", false );
		ShowTipOfTheDay = GetBool( config, "game", "show_tip_of_the_day", ShowTipOfTheDay );
		ShowObjectiveTracker = GetBool( config, "game", "show_objective_tracker", ShowObjectiveTracker );
		ObjectiveTrackerFolded = GetBool( config, "game", "objective_tracker_folded", ObjectiveTrackerFolded );
		GameSpeedPercent = GetInt( config, "game", "game_speed_percent", GameSpeedPercent, 20, 200 );
		RotationMode = GetEnum( config, "game", "rotation_mode", RotationMode );
		ExitViewTurnDegrees = GetInt( config, "game", "exit_view_turn_degrees", ExitViewTurnDegrees, 0, 180 );
		ScrollingMode = GetEnum( config, "game", "scrolling_mode", ScrollingMode );
		Language = GetEnum( config, "game", "language", Language );
		IncPath = config.GetValue( "data", "inc_path", "" ).AsString();
		WorldPath = config.GetValue( "data", "world_path", "" ).AsString();
		DisabledMods.Clear();
		DisabledMods.UnionWith( config.GetValue( "mods", "disabled", "" ).AsString()
			.Split( '|', StringSplitOptions.RemoveEmptyEntries ) );
	}

	public static void Save()
	{
		var config = new ConfigFile();

		config.SetValue( "graphics", "screen_mode", ScreenMode.ToString() );
		config.SetValue( "graphics", "vsync_mode", VSync.ToString() );
		config.SetValue( "graphics", "screen", Screen );
		config.SetValue( "graphics", "window_width", WindowWidth );
		config.SetValue( "graphics", "window_height", WindowHeight );
		config.SetValue( "graphics", "max_fps", MaxFps );
		config.SetValue( "graphics", "show_fps", ShowFps );
		config.SetValue( "graphics", "second_screen", SecondScreen.ToString() );
		config.SetValue( "graphics", "render_scale_percent", RenderScalePercent );
		config.SetValue( "graphics", "upscaler", Upscaler.ToString() );
		config.SetValue( "graphics", "msaa", MsaaSamples );
		config.SetValue( "graphics", "screen_smoothing", Smoothing.ToString() );
		config.SetValue( "graphics", "texture_sampling", Sampling.ToString() );

		config.SetValue( "sound", "master_percent", MasterVolumePercent );
		config.SetValue( "sound", "music_percent", MusicVolumePercent );
		config.SetValue( "sound", "ui_percent", UiVolumePercent );
		config.SetValue( "sound", "effects_percent", EffectsVolumePercent );

		config.SetValue( "game", "enable_advisor", EnableAdvisor );
		config.SetValue( "game", "tooltips", Tooltips );
		config.SetValue( "game", "confirmations", Confirmations );
		config.SetValue( "game", "animate_menus", AnimateMenus );
		config.SetValue( "game", "radial_mouse_menu", RadialMouseMenu );
		config.SetValue( "game", "show_tip_of_the_day", ShowTipOfTheDay );
		config.SetValue( "game", "show_objective_tracker", ShowObjectiveTracker );
		config.SetValue( "game", "objective_tracker_folded", ObjectiveTrackerFolded );
		config.SetValue( "pad", "type", PadType.ToString() );
		config.SetValue( "pad", "swap_xy", PadSwapXY );
		config.SetValue( "pad", "swap_ab", PadSwapAB );
		config.SetValue( "game", "game_speed_percent", GameSpeedPercent );
		config.SetValue( "game", "rotation_mode", RotationMode.ToString() );
		config.SetValue( "game", "exit_view_turn_degrees", ExitViewTurnDegrees );
		config.SetValue( "game", "scrolling_mode", ScrollingMode.ToString() );
		config.SetValue( "game", "language", Language.ToString() );
		config.SetValue( "data", "inc_path", IncPath );
		config.SetValue( "data", "world_path", WorldPath );
		config.SetValue( "mods", "disabled", string.Join( '|', DisabledMods ) );

		config.Save( ConfigPath );
	}

	public static void SaveAndApply( Node? root )
	{
		ClampValues();
		Save();
		Apply( root );
		Changed?.Invoke();
	}

	public static void Apply( Node? root )
	{
		Engine.TimeScale = Mathf.Clamp( GameSpeedPercent, 20, 200 ) / 100f;

		ApplyGraphics();

		if ( AudioServer.GetBusCount() > 0 )
			AudioServer.SetBusVolumeDb( 0, PercentToDb( MasterVolumePercent ) );

		if ( root == null )
			return;

		ApplyToChildren( root );
	}

	private static void ApplyGraphics()
	{
		ApplyWindow();
		DisplayServer.WindowSetVsyncMode( VSync switch
		{
			VSyncSetting.Off => DisplayServer.VSyncMode.Disabled,
			VSyncSetting.Adaptive => DisplayServer.VSyncMode.Adaptive,
			VSyncSetting.Mailbox => DisplayServer.VSyncMode.Mailbox,
			_ => DisplayServer.VSyncMode.Enabled,
		} );
		Engine.MaxFps = MaxFps;
		SurfaceMaterials.SetSampling( Sampling );

		if ( Engine.GetMainLoop() is not SceneTree tree )
			return;
		var view = tree.Root;
		view.Msaa3D = MsaaSamples switch
		{
			>= 8 => Viewport.Msaa.Msaa8X,
			>= 4 => Viewport.Msaa.Msaa4X,
			>= 2 => Viewport.Msaa.Msaa2X,
			_ => Viewport.Msaa.Disabled,
		};
		view.ScreenSpaceAA = Smoothing switch
		{
			ScreenSmoothing.Fxaa => Viewport.ScreenSpaceAAEnum.Fxaa,
			ScreenSmoothing.Smaa => Viewport.ScreenSpaceAAEnum.Smaa,
			_ => Viewport.ScreenSpaceAAEnum.Disabled,
		};
		// FSR only upscales: above 100 % the extra pixels are averaged down.
		view.Scaling3DMode = RenderScalePercent > 100 ? Viewport.Scaling3DModeEnum.Bilinear : Upscaler switch
		{
			UpscaleFilter.Fsr1 => Viewport.Scaling3DModeEnum.Fsr,
			UpscaleFilter.Fsr2 => Viewport.Scaling3DModeEnum.Fsr2,
			_ => Viewport.Scaling3DModeEnum.Bilinear,
		};
		view.Scaling3DScale = RenderScalePercent / 100f;
		view.AnisotropicFilteringLevel = Sampling switch
		{
			TextureSampling.Aniso2 => Viewport.AnisotropicFiltering.Anisotropy2X,
			TextureSampling.Aniso4 => Viewport.AnisotropicFiltering.Anisotropy4X,
			TextureSampling.Aniso8 => Viewport.AnisotropicFiltering.Anisotropy8X,
			TextureSampling.Aniso16 => Viewport.AnisotropicFiltering.Anisotropy16X,
			_ => Viewport.AnisotropicFiltering.Anisotropy4X, // signs are always anisotropic
		};

		if ( _fpsCounter == null || !GodotObject.IsInstanceValid( _fpsCounter ) )
		{
			if ( !ShowFps )
				return;
			_fpsCounter = new FpsCounter();
			view.CallDeferred( Node.MethodName.AddChild, _fpsCounter );
		}
		_fpsCounter.Visible = ShowFps;
	}

	private static void ApplyWindow()
	{
		// A handheld is always full screen.
		if ( OS.HasFeature( "mobile" ) )
			return;

		var mode = ScreenMode switch
		{
			ScreenModeSetting.Borderless => DisplayServer.WindowMode.Fullscreen,
			ScreenModeSetting.Exclusive => DisplayServer.WindowMode.ExclusiveFullscreen,
			_ => DisplayServer.WindowMode.Windowed,
		};
		int current = DisplayServer.WindowGetCurrentScreen();
		int screen = Screen >= 0 && Screen < DisplayServer.GetScreenCount() ? Screen : current;
		if ( screen != current )
		{
			DisplayServer.WindowSetMode( DisplayServer.WindowMode.Windowed );
			DisplayServer.WindowSetCurrentScreen( screen );
		}
		if ( DisplayServer.WindowGetMode() != mode )
			DisplayServer.WindowSetMode( mode );

		var size = new Vector2I( WindowWidth, WindowHeight );
		if ( mode != DisplayServer.WindowMode.Windowed || size.X <= 0 || size.Y <= 0 || DisplayServer.WindowGetSize() == size )
			return;
		DisplayServer.WindowSetSize( size );
		DisplayServer.WindowSetPosition( DisplayServer.ScreenGetPosition( screen ) + (DisplayServer.ScreenGetSize( screen ) - size) / 2 );
	}

	public static bool UsesRightMouseScrolling()
		=> ScrollingMode is CameraScrollingMode.RightMouseButton or CameraScrollingMode.Both;

	public static bool UsesBorderScrolling()
		=> ScrollingMode is CameraScrollingMode.BorderScrolls or CameraScrollingMode.Both;

	private static void ApplyToChildren( Node root )
	{
		if ( root is MusicPlayer musicPlayer )
			musicPlayer.SetVolumeScale( MusicVolumePercent / 100f );
		if ( root is UiSoundPlayer uiSoundPlayer )
			uiSoundPlayer.SetVolumeScale( UiVolumePercent / 100f );

		foreach ( var child in root.GetChildren() )
		{
			if ( child is Node childNode )
				ApplyToChildren( childNode );
		}
	}

	private static void ClampValues()
	{
		RenderScalePercent = Mathf.Clamp( RenderScalePercent, 50, 200 );
		MasterVolumePercent = Mathf.Clamp( MasterVolumePercent, 0, 100 );
		MusicVolumePercent = Mathf.Clamp( MusicVolumePercent, 0, 100 );
		UiVolumePercent = Mathf.Clamp( UiVolumePercent, 0, 100 );
		EffectsVolumePercent = Mathf.Clamp( EffectsVolumePercent, 0, 100 );
		GameSpeedPercent = Mathf.Clamp( GameSpeedPercent, 20, 200 );
		ExitViewTurnDegrees = Mathf.Clamp( ExitViewTurnDegrees, 0, 180 );
	}

	private static bool GetBool( ConfigFile config, string section, string key, bool fallback )
		=> config.HasSectionKey( section, key ) ? (bool)config.GetValue( section, key, fallback ) : fallback;

	private static int GetInt( ConfigFile config, string section, string key, int fallback, int min, int max )
		=> config.HasSectionKey( section, key )
			? Mathf.Clamp( config.GetValue( section, key, fallback ).AsInt32(), min, max )
			: fallback;

	private static T GetEnum<T>( ConfigFile config, string section, string key, T fallback ) where T : struct, Enum
	{
		if ( !config.HasSectionKey( section, key ) )
			return fallback;

		string value = config.GetValue( section, key, fallback.ToString() ).ToString();
		return Enum.TryParse<T>( value, ignoreCase: true, out var parsed ) ? parsed : fallback;
	}

	private static float PercentToDb( int percent )
	{
		float linear = Mathf.Clamp( percent / 100f, 0f, 1f );
		return linear <= 0.0001f ? -80f : Mathf.LinearToDb( linear );
	}
}

/// <summary>Frame rate readout, on top of every screen.</summary>
public sealed partial class FpsCounter : CanvasLayer
{
	private readonly Label _label = new() { Position = new Vector2( 900, 8 ) };

	public override void _Ready()
	{
		Name = "FpsCounter";
		Layer = 120;
		ProcessMode = ProcessModeEnum.Always;
		_label.AddThemeFontSizeOverride( "font_size", 30 );
		_label.AddThemeColorOverride( "font_outline_color", Colors.Black );
		_label.AddThemeConstantOverride( "outline_size", 8 );
		AddChild( _label );
	}

	public override void _Process( double delta ) => _label.Text = $"{Engine.GetFramesPerSecond():0} FPS";
}
