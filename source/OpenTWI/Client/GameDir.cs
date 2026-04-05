namespace OpenTWI;

/// <summary>
/// Performs operations that allow the quick, easy access of Theme Park World game files.
/// </summary>
public static class GameDir
{
	/// <summary>
	/// Joins <see cref="Settings.Default.GamePath"/> to <param name="path">path</param>.
	/// </summary>
	/// <param name="path"></param>
	/// <returns></returns>
	public static string GetPath( string path )
	{
		var gamePath = Environment.GetEnvironmentVariable( "OPENTPI_DATA" )
			?? Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "../../../../../OGData/Data" ) );
		return Path.Join( gamePath, path );
	}
}
