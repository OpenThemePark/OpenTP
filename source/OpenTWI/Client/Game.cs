namespace OpenTWI;

/// <summary>
/// Handles the creation and management of various systems, including the game window.
/// Game data path is read from OPENTPI_DATA env var, defaulting to OGData/Data relative to the binary.
/// </summary>
internal static class Game
{
	private static string GameDataPath =>
		Environment.GetEnvironmentVariable( "OPENTPI_DATA" )
		?? Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "../../../../../OGData/Data" ) );

	public static void Run( string[] args )
	{
		Log = new();
		Log.Info( "[Game] OpenTWI starting up" );

		var dataPath = GameDataPath;
		Log.Info( $"[Game] Data path: {dataPath}" );

		if ( !Path.Exists( dataPath ) )
			throw new DirectoryNotFoundException( $"TPI data directory not found: {dataPath}" );

		Log.Info( "[Game] Mounting filesystem" );
		FileSystem = new BaseFileSystem( dataPath );
		FileSystem.RegisterArchiveHandler<WadArchive>( ".wad" );
		FileSystem.RegisterArchiveHandler<SdtArchive>( ".sdt" );

		var saveDir = Path.Combine( AppContext.BaseDirectory, "save" );
		if ( !Path.Exists( saveDir ) )
			Directory.CreateDirectory( saveDir );
		SaveFileSystem = new BaseFileSystem( saveDir );
		CacheFileSystem = new BaseFileSystem( Path.Combine( AppContext.BaseDirectory, ".opentpi" ) );

		Log.Info( "[Game] Creating renderer" );
		Render = new();
		Log.Info( "[Game] Renderer ready" );

		Log.Info( "[Game] Loading level: science" );
		var level = new Level( "science" );
		Log.Info( "[Game] Level ready — entering main loop" );

		Render.OnUpdate += level.Update;
		Render.OnRender += level.Render;
		Render.Run();

		Log.Info( "[Game] Main loop exited" );
	}
}
