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

public static class GameOptions
{
	private const string ConfigPath = "user://opentp_options.cfg";

	private static bool _loaded;

	public static event Action? Changed;

	public static bool Fullscreen { get; set; } = false;
	public static bool VSync { get; set; } = true;
	public static int GraphicsQualityPercent { get; set; } = 100;

	public static int MasterVolumePercent { get; set; } = 100;
	public static int MusicVolumePercent { get; set; } = 85;
	public static int UiVolumePercent { get; set; } = 85;
	public static int EffectsVolumePercent { get; set; } = 85;

	public static bool EnableAdvisor { get; set; } = true;
	public static bool Tooltips { get; set; } = true;
	public static bool Confirmations { get; set; } = true;
	public static bool AnimateMenus { get; set; } = true;
	public static bool ShowTipOfTheDay { get; set; } = true;
	public static int GameSpeedPercent { get; set; } = 100;
	public static CameraRotationMode RotationMode { get; set; } = CameraRotationMode.Smooth;
	public static CameraScrollingMode ScrollingMode { get; set; } = CameraScrollingMode.Both;

	public static GameLanguage Language { get; set; } = GameLanguage.English;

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

		Fullscreen = GetBool( config, "graphics", "fullscreen", Fullscreen );
		VSync = GetBool( config, "graphics", "vsync", VSync );
		GraphicsQualityPercent = GetInt( config, "graphics", "quality_percent", GraphicsQualityPercent, 50, 150 );

		MasterVolumePercent = GetInt( config, "sound", "master_percent", MasterVolumePercent, 0, 100 );
		MusicVolumePercent = GetInt( config, "sound", "music_percent", MusicVolumePercent, 0, 100 );
		UiVolumePercent = GetInt( config, "sound", "ui_percent", UiVolumePercent, 0, 100 );
		EffectsVolumePercent = GetInt( config, "sound", "effects_percent", EffectsVolumePercent, 0, 100 );

		EnableAdvisor = GetBool( config, "game", "enable_advisor", EnableAdvisor );
		Tooltips = GetBool( config, "game", "tooltips", Tooltips );
		Confirmations = GetBool( config, "game", "confirmations", Confirmations );
		AnimateMenus = GetBool( config, "game", "animate_menus", AnimateMenus );
		ShowTipOfTheDay = GetBool( config, "game", "show_tip_of_the_day", ShowTipOfTheDay );
		GameSpeedPercent = GetInt( config, "game", "game_speed_percent", GameSpeedPercent, 20, 200 );
		RotationMode = GetEnum( config, "game", "rotation_mode", RotationMode );
		ScrollingMode = GetEnum( config, "game", "scrolling_mode", ScrollingMode );
		Language = GetEnum( config, "game", "language", Language );
	}

	public static void Save()
	{
		var config = new ConfigFile();

		config.SetValue( "graphics", "fullscreen", Fullscreen );
		config.SetValue( "graphics", "vsync", VSync );
		config.SetValue( "graphics", "quality_percent", GraphicsQualityPercent );

		config.SetValue( "sound", "master_percent", MasterVolumePercent );
		config.SetValue( "sound", "music_percent", MusicVolumePercent );
		config.SetValue( "sound", "ui_percent", UiVolumePercent );
		config.SetValue( "sound", "effects_percent", EffectsVolumePercent );

		config.SetValue( "game", "enable_advisor", EnableAdvisor );
		config.SetValue( "game", "tooltips", Tooltips );
		config.SetValue( "game", "confirmations", Confirmations );
		config.SetValue( "game", "animate_menus", AnimateMenus );
		config.SetValue( "game", "show_tip_of_the_day", ShowTipOfTheDay );
		config.SetValue( "game", "game_speed_percent", GameSpeedPercent );
		config.SetValue( "game", "rotation_mode", RotationMode.ToString() );
		config.SetValue( "game", "scrolling_mode", ScrollingMode.ToString() );
		config.SetValue( "game", "language", Language.ToString() );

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

		DisplayServer.WindowSetMode( Fullscreen
			? DisplayServer.WindowMode.ExclusiveFullscreen
			: DisplayServer.WindowMode.Windowed );
		DisplayServer.WindowSetVsyncMode( VSync
			? DisplayServer.VSyncMode.Enabled
			: DisplayServer.VSyncMode.Disabled );

		if ( AudioServer.GetBusCount() > 0 )
			AudioServer.SetBusVolumeDb( 0, PercentToDb( MasterVolumePercent ) );

		if ( root == null )
			return;

		ApplyToChildren( root );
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
		GraphicsQualityPercent = Mathf.Clamp( GraphicsQualityPercent, 50, 150 );
		MasterVolumePercent = Mathf.Clamp( MasterVolumePercent, 0, 100 );
		MusicVolumePercent = Mathf.Clamp( MusicVolumePercent, 0, 100 );
		UiVolumePercent = Mathf.Clamp( UiVolumePercent, 0, 100 );
		EffectsVolumePercent = Mathf.Clamp( EffectsVolumePercent, 0, 100 );
		GameSpeedPercent = Mathf.Clamp( GameSpeedPercent, 20, 200 );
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
