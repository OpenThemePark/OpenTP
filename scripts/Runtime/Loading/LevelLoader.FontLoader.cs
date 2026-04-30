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
	/// Key: font filename (e.g., "Arial"), Value: path to temp file containing font
	/// </summary>
	private readonly Dictionary<string, string> _fontCache = new();

	/// <summary>
	/// Load all TTF fonts from the extracted/fonts/ directory.
	/// Fonts are pre-extracted from fonts.wad and available as TTF files.
	/// Called once at project startup.
	/// </summary>
	public void LoadGlobalFonts()
	{
		try
		{
			// Fonts are pre-extracted to extracted/fonts/ directory
			var fontsDir = "res://extracted/fonts";
			var fontDirInfo = DirAccess.Open(fontsDir);
			
			if (fontDirInfo == null)
			{
				GD.PrintErr($"[LevelLoader] Could not open fonts directory: {fontsDir}");
				return;
			}

			int fontCount = 0;
			fontDirInfo.ListDirBegin();
			string? filename = fontDirInfo.GetNext();
			
			while (!string.IsNullOrEmpty(filename))
			{
				// Only load TTF files (skip .import files)
				if (filename.EndsWith(".ttf", System.StringComparison.OrdinalIgnoreCase))
				{
					try
					{
						var fontName = Path.GetFileNameWithoutExtension(filename);
						var fontPath = fontsDir + "/" + filename;
						
						_fontCache[fontName] = fontPath;
						fontCount++;
					}
					catch (System.Exception ex)
					{
						GD.PrintErr($"[LevelLoader] Failed to load font {filename}: {ex.Message}");
					}
				}
				
				filename = fontDirInfo.GetNext();
			}

			GD.Print($"[LevelLoader] Loaded {fontCount} TTF fonts");
		}
		catch (System.Exception ex)
		{
			GD.PrintErr($"[LevelLoader] Error loading fonts: {ex.Message}");
		}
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
	/// Returns the names of all TTF fonts loaded from extracted/fonts.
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
