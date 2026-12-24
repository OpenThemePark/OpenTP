using Godot;
using OpenTP;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// The installed games the player pointed at. A level mounts its own game first; the other
/// one, when present, only fills what the first does not have.
/// </summary>
public static class GameData
{
	/// <summary>Raised after another game's folder took priority.</summary>
	public static event Action? Changed;

	public static GameTitle Active { get; private set; }
	private static bool _mounted;

	public static string? DataDirectory( GameTitle title )
	{
		GameOptions.EnsureLoaded();
		var variable = System.Environment.GetEnvironmentVariable( title == GameTitle.Inc ? "OPENTPI_INC" : "OPENTPI_WORLD" );
		return GameFolders.FindDataDirectory( !string.IsNullOrEmpty( variable ) ? variable
			: title == GameTitle.Inc ? GameOptions.IncPath : GameOptions.WorldPath, title );
	}

	public static bool Has( GameTitle title ) => DataDirectory( title ) != null;
	public static bool HasLevel( string level ) => Has( GameFolders.TitleOfLevel( level ) );
	/// <summary>Theme Park Inc is required, its interface serves every park. World is optional.</summary>
	public static bool IsConfigured => Has( GameTitle.Inc );

	/// <summary>Mods live beside the game, never inside an original install.</summary>
	public static string ModsDirectory
	{
		get
		{
			var variable = System.Environment.GetEnvironmentVariable( "OPENTPI_MODS" );
			if ( !string.IsNullOrEmpty( variable ) )
				return Path.GetFullPath( variable );
			if ( OS.HasFeature( "android" ) )
				// Shared storage: the app's private folder cannot be filled from a file manager.
				return "/storage/emulated/0/OpenTPI/mods";
			return OS.HasFeature( "editor" )
				? ProjectSettings.GlobalizePath( "res://mods" )
				: Path.Combine( Path.GetDirectoryName( OS.GetExecutablePath() )!, "mods" );
		}
	}

	/// <summary>Mounts the game a level needs. True when the priority changed.</summary>
	public static bool Activate( string level )
	{
		// The title screen shows both games: Theme Park Inc's texts and interface lead there.
		var wanted = level == "menu" ? GameTitle.Inc : GameFolders.TitleOfLevel( level );
		var other = wanted == GameTitle.Inc ? GameTitle.World : GameTitle.Inc;
		if ( !Has( wanted ) )
			(wanted, other) = (other, wanted);

		if ( _mounted && wanted == Active )
			return false;

		var data = new[] { DataDirectory( wanted ), DataDirectory( other ) }.OfType<string>().ToList();
		if ( data.Count == 0 )
			throw new InvalidOperationException( "No game folder is configured." );

		var mods = Directory.Exists( ModsDirectory )
			? Directory.GetDirectories( ModsDirectory )
				.Where( dir => !GameOptions.DisabledMods.Contains( Path.GetFileName( dir ) ) )
				.OrderByDescending( Path.GetFileName, StringComparer.OrdinalIgnoreCase ).ToList()
			: new List<string>();

		Active = wanted;
		_mounted = true;
		TpiLoader.Mount( data, mods );

		// The interface is rebuilt from Theme Park Inc's windows, in every park.
		var fs = (BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem;
		// So are its bitmap fonts: the parser cannot read World's French ones.
		if ( DataDirectory( GameTitle.Inc ) is { } inc )
			fs.Pinned["ui.wad"] = fs.Pinned["Language"] = Path.GetFullPath( inc );

		Changed?.Invoke();
		return true;
	}
}
