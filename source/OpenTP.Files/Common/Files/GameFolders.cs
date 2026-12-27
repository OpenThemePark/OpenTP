namespace OpenTP;

public enum GameTitle
{
	Inc,
	World,
}

/// <summary>Where the two installed games keep their data, and which game a level belongs to.</summary>
public static class GameFolders
{
	private static readonly string[] WorldLevels = { "lobby", "jungle", "hallow", "fantasy", "space" };
	private static readonly Dictionary<string, (DateTime Modified, string[] Entries)> Listings = new();

	/// <summary>For directory scans: the installs hold names such as bus.WAD.</summary>
	public static readonly EnumerationOptions AnyCase = new() { MatchCasing = MatchCasing.CaseInsensitive };

	public static GameTitle TitleOfLevel( string level )
		=> WorldLevels.Contains( level, StringComparer.OrdinalIgnoreCase ) ? GameTitle.World : GameTitle.Inc;

	/// <summary>Accepts an install folder or its Data folder. Null when it is not that game.</summary>
	public static string? FindDataDirectory( string? folder, GameTitle title )
		=> Inspect( folder, title ).DirectoryPath;

	/// <summary>Show only known relative markers. Never merge partial installations
	/// or expose the player's absolute directory in a shareable diagnostic.</summary>
	public static (string? DirectoryPath, string[] Missing) Inspect( string? folder, GameTitle title )
	{
		string[] markers = title == GameTitle.Inc
			? new[] { "ui.wad", "levels/science", "Language", "global/sound" }
			: new[] { "ui.wad", "lobby.wad", "levels/jungle", "Language", "global/sound" };
		if ( string.IsNullOrWhiteSpace( folder ) || !Directory.Exists( folder ) )
			return (null, markers);

		var full = Path.TrimEndingDirectorySeparator( Path.GetFullPath( folder ) );
		var closest = markers;
		foreach ( var data in new[] { Resolve( full, "Data" ), full } )
		{
			if ( !Directory.Exists( data ) ) continue;
			var missing = markers.Where( marker =>
			{
				string path = Resolve( data, marker );
				return marker.EndsWith( ".wad", StringComparison.Ordinal )
					? !File.Exists( path ) : !Directory.Exists( path );
			} ).ToArray();
			if ( missing.Length == 0 ) return (data, missing);
			if ( missing.Length < closest.Length ) closest = missing;
		}
		return (null, closest);
	}

	/// <summary>
	/// Joins a relative path to a folder, matching each name without regard to case, as the
	/// Windows games did. Names that do not exist are kept as written.
	/// </summary>
	public static string Resolve( string root, string relativePath )
	{
		var current = root;
		foreach ( var part in relativePath.Split( '/', '\\' ) )
			if ( part.Length > 0 )
				current = Child( current, part );
		return current;
	}

	/// <summary>One step of <see cref="Resolve"/>.</summary>
	public static string Child( string folder, string name )
	{
		var exact = Path.Combine( folder, name );
		if ( File.Exists( exact ) || Directory.Exists( exact ) || !Directory.Exists( folder ) )
			return exact;

		lock ( Listings )
		{
			// A player can finish copying an installation while the wizard is open.
			var modified = Directory.GetLastWriteTimeUtc( folder );
			if ( !Listings.TryGetValue( folder, out var listing ) || listing.Modified != modified )
			{
				// Android forbids listing the folders above shared storage.
				try { Listings[folder] = listing = (modified, Directory.GetFileSystemEntries( folder )); }
				catch ( Exception ex ) when ( ex is UnauthorizedAccessException or IOException ) { return exact; }
			}
			return listing.Entries.FirstOrDefault( entry => Path.GetFileName( entry ).Equals( name, StringComparison.OrdinalIgnoreCase ) )
				?? exact;
		}
	}

	/// <summary>
	/// Data folder for the desktop tools: OPENTPI_INC / OPENTPI_WORLD, else what the game's
	/// setup wizard saved.
	/// </summary>
	public static string? DefaultDataDirectory( GameTitle title )
	{
		var key = title == GameTitle.Inc ? "inc" : "world";
		var fromEnvironment = FindDataDirectory( Environment.GetEnvironmentVariable( $"OPENTPI_{key.ToUpperInvariant()}" ), title );
		if ( fromEnvironment != null )
			return fromEnvironment;

		// Godot's user:// for this project.
		var config = Path.Combine( Environment.GetFolderPath( Environment.SpecialFolder.ApplicationData ),
			OperatingSystem.IsWindows() ? "Godot" : "godot", "app_userdata", "OpenPark", "opentp_options.cfg" );
		if ( !File.Exists( config ) )
			return null;

		var line = File.ReadLines( config ).FirstOrDefault( l => l.StartsWith( $"{key}_path=", StringComparison.Ordinal ) );
		return line == null ? null : FindDataDirectory( line[(line.IndexOf( '=' ) + 1)..].Trim().Trim( '"' ), title );
	}
}
