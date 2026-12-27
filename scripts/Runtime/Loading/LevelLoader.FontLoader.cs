using Godot;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Font loading partial for LevelLoader.
/// Loads TTF fonts from fonts.wad at startup.
/// Fonts are then used for rendering text on signs.
/// </summary>
public partial class LevelLoader
{
	/// <summary>
	/// Cache of loaded TTF fonts by font name.
	/// Key: font filename (e.g., "Arial"), Value: resource path
	/// </summary>
	private readonly Dictionary<string, string> _fontCache = new();

	// The portable build contains no fonts from a game installation. Keep
	// mounted fonts alive so existing ResourceLoader callers work without
	// extracting anything to the install folder or the player's profile.
	private readonly List<FontFile> _mountedFonts = new();

	public void LoadGlobalFonts()
	{
		const string dir = "res://extracted/fonts";
		if ( DirAccess.DirExistsAbsolute( dir ) )
			foreach ( string name in ResourceLoader.ListDirectory( dir ) )
				if ( name.EndsWith( ".ttf", System.StringComparison.OrdinalIgnoreCase ) )
					_fontCache[Path.GetFileNameWithoutExtension( name )] = $"{dir}/{name}";

		if ( _fontCache.Count == 0 )
		{
			try
			{
				foreach ( string file in _fs.GetFiles( "fonts.wad" ) )
				{
					if ( !file.EndsWith( ".ttf", System.StringComparison.OrdinalIgnoreCase ) ) continue;
					string name = Path.GetFileNameWithoutExtension( file );
					string path = $"{dir}/{Path.GetFileName( file )}";
					var font = new FontFile { Data = _fs.ReadAllBytes( file ) };
					font.TakeOverPath( path );
					_mountedFonts.Add( font );
					_fontCache[name] = path;
				}
			}
			catch ( System.Exception ex ) when ( ex is IOException or InvalidDataException )
			{
				GD.PushWarning( $"[LevelLoader] Font archive unavailable ({ex.GetType().Name})" );
			}
		}
		GD.Print( $"[LevelLoader] Loaded {_fontCache.Count} TTF fonts" );
	}

	/// <summary>
	/// Get the file path to a loaded font.
	/// Returns path if found, or first available font if name is empty.
	/// Returns null if no fonts are loaded.
	/// </summary>
	public string? GetFontPath(string fontName)
	{
		if (string.IsNullOrEmpty(fontName))
			return _fontCache.Values.FirstOrDefault(); // Return first available
		
		if (_fontCache.TryGetValue(fontName, out var path))
			return path;
		
		// Try with case insensitivity
		var key = _fontCache.Keys.FirstOrDefault(k => k.Equals(fontName, System.StringComparison.OrdinalIgnoreCase));
		if (key != null)
			return _fontCache[key];
		
		return null;
	}

	/// <summary>
	/// Returns the names of all TTF fonts available to the park.
	/// </summary>
	public string[] GetLoadedFontNames()
		=> _fontCache.Keys
			.OrderBy( name => name, System.StringComparer.OrdinalIgnoreCase )
			.ToArray();

	/// <summary>
	/// Check if a font is loaded.
	/// </summary>
	public bool HasFont(string fontName)
	{
		if (string.IsNullOrEmpty(fontName))
			return _fontCache.Count > 0;
		
		return _fontCache.ContainsKey(fontName) || 
			_fontCache.Keys.Any(k => k.Equals(fontName, System.StringComparison.OrdinalIgnoreCase));
	}
}
