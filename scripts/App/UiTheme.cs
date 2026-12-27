using Godot;
using System.Collections.Generic;

/// <summary>
/// The interface's colours, from content/theme: common.cfg, then inc.cfg or world.cfg over it,
/// for the game being played. Names are "section/key", as the files write them.
/// </summary>
internal static class UiTheme
{
	private static readonly Dictionary<OpenTP.GameTitle, Dictionary<string, Color>> Loaded = new();

	private static readonly Dictionary<string, int> Sizes = new();

	/// <summary>A width in the files' [size] section, in pixels of a 1080-line screen.</summary>
	public static int Size( string name )
	{
		if ( Sizes.Count == 0 )
		{
			var config = new ConfigFile();
			if ( config.Load( "res://content/theme/common.cfg" ) == Error.Ok && config.HasSection( "size" ) )
				foreach ( var key in config.GetSectionKeys( "size" ) )
					Sizes[key] = config.GetValue( "size", key ).AsInt32();
		}
		return Sizes.TryGetValue( name, out var width ) ? width : 4;
	}

	public static Color Color( string name )
	{
		if ( !Loaded.TryGetValue( GameData.Active, out var colours ) )
		{
			colours = new Dictionary<string, Color>();
			Read( "common", colours );
			Read( GameData.Active == OpenTP.GameTitle.World ? "world" : "inc", colours );
			Loaded[GameData.Active] = colours;
		}
		if ( colours.TryGetValue( name, out var colour ) )
			return colour;
		GD.PushWarning( $"[UiTheme] No colour '{name}'" );
		return Colors.Magenta; // Hard to miss.
	}

	/// <summary>
	/// Paints a node now and again whenever the game being played changes: the interface is
	/// built once, and serves the parks of both games.
	/// </summary>
	public static void Follow( Node node, System.Action paint )
	{
		paint();
		void Listen()
		{
			GameData.Changed -= paint;
			GameData.Changed += paint;
			paint();
		}
		node.TreeEntered += Listen;
		node.TreeExiting += () => GameData.Changed -= paint;
		if ( node.IsInsideTree() )
			Listen();
	}

	private static void Read( string file, Dictionary<string, Color> into )
	{
		var config = new ConfigFile();
		if ( config.Load( $"res://content/theme/{file}.cfg" ) != Error.Ok )
		{
			GD.PushWarning( $"[UiTheme] content/theme/{file}.cfg could not be read" );
			return;
		}
		foreach ( var section in config.GetSections() )
			foreach ( var key in section == "size" ? [] : config.GetSectionKeys( section ) )
				into[$"{section}/{key}"] = new Color( config.GetValue( section, key ).AsString() );
	}
}
