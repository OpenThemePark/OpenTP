namespace OpenTP.Files.Tests;

public sealed class GameFoldersTests : IDisposable
{
	private readonly string _root = Directory.CreateTempSubdirectory( "opentpi-folders" ).FullName;

	public void Dispose() => Directory.Delete( _root, recursive: true );

	private string Write( string relativePath, string text )
	{
		var path = Path.Combine( _root, relativePath );
		Directory.CreateDirectory( Path.GetDirectoryName( path )! );
		File.WriteAllText( path, text );
		return path;
	}

	[Fact]
	public void Names_match_without_case_and_a_folder_comes_from_one_game()
	{
		Write( "world/Global/Advisor/head.txt", "world" );
		Write( "inc/global/advisor/head.txt", "inc" );
		Write( "inc/global/advisor/hat.txt", "inc" );
		Write( "mods/pack/global/advisor/mod.txt", "mod" );
		var fs = new BaseFileSystem( new[] { Path.Combine( _root, "world" ), Path.Combine( _root, "inc" ) },
			new[] { Path.Combine( _root, "mods", "pack" ) } );

		Assert.Equal( "world", fs.ReadAllText( "global/advisor/HEAD.txt" ) );
		// A file the first game lacks still comes from the other one when asked by name.
		Assert.Equal( "inc", fs.ReadAllText( "global/advisor/hat.txt" ) );
		Assert.Equal( new[] { "global/advisor/head.txt", "global/advisor/mod.txt" },
			fs.GetFiles( "global/advisor" ).Order( StringComparer.Ordinal ) );
		// A mod holding the folder does not hide the game's own files from a directory scan.
		Assert.Equal( Path.Combine( _root, "world", "Global", "Advisor" ), fs.GetAbsolutePath( "global/advisor" ) );
	}

	[Fact]
	public void A_loose_file_beats_an_archive_named_like_its_folder()
	{
		Write( "game/ui/cursors/a.tga", "loose" );
		Write( "game/ui.wad", "not an archive" );
		var fs = new BaseFileSystem( new[] { Path.Combine( _root, "game" ) }, Array.Empty<string>() );
		fs.RegisterArchiveHandler<WadArchive>( ".wad" );

		// The archive named outright is still opened as one, not handed back as a plain file.
		Assert.ThrowsAny<Exception>( () => fs.GetFiles( "ui.wad" ) );
		Assert.True( fs.FileExists( "ui/cursors/a.tga" ) );
		Assert.Equal( "loose", fs.ReadAllText( "ui/cursors/a.tga" ) );
	}

	[Fact]
	public void World_needs_its_own_interface_but_no_Inc_park()
	{
		Write( "data/lobby.wad", "" );
		Write( "data/levels/jungle/Standard.sam", "" );
		Write( "data/Language/French/UITEXT.str", "" );
		Write( "data/global/sound/SfxHD.sdt", "" );
		Assert.Null( GameFolders.FindDataDirectory( _root, GameTitle.World ) );
		Write( "data/UI.WAD", "" );
		// Avoid relying on the filesystem's timestamp resolution.
		Directory.SetLastWriteTimeUtc( Path.Combine( _root, "data" ), DateTime.UtcNow.AddMinutes( -1 ) );
		Assert.Equal( Path.Combine( _root, "data" ), GameFolders.FindDataDirectory( _root, GameTitle.World ) );
		Assert.Null( GameFolders.FindDataDirectory( _root, GameTitle.Inc ) );
	}

	[Fact]
	public void Levels_belong_to_their_game()
	{
		Assert.Equal( GameTitle.World, GameFolders.TitleOfLevel( "Jungle" ) );
		Assert.Equal( GameTitle.Inc, GameFolders.TitleOfLevel( "wIntro" ) );
		Assert.Null( GameFolders.FindDataDirectory( _root, GameTitle.Inc ) );
	}

	[Fact]
	public void Setup_reports_missing_relative_markers_from_one_candidate_only()
	{
		Write( "ui.wad", "root" );
		Write( "DATA/levels/JUNGLE/Standard.sam", "" );
		Write( "DATA/Language/French/UITEXT.str", "" );
		Write( "DATA/global/sound/SfxHD.sdt", "" );
		Write( "DATA/lobby.WAD", "lobby" );
		var result = GameFolders.Inspect( _root, GameTitle.World );
		Assert.Null( result.DirectoryPath );
		Assert.Equal( new[] { "ui.wad" }, result.Missing );
		Write( "DATA/ui.wad", "game" );
		Assert.Empty( GameFolders.Inspect( _root, GameTitle.World ).Missing );
	}

	[Fact]
	public void A_directory_cannot_replace_an_archive_nor_a_file_a_park()
	{
		Write( "ui.wad/fake", "" );
		Write( "levels/science", "" );
		Write( "Language/something", "" );
		Write( "global/sound/something", "" );
		var result = GameFolders.Inspect( _root, GameTitle.Inc );
		Assert.Null( result.DirectoryPath );
		Assert.Equal( new[] { "ui.wad", "levels/science" }, result.Missing );
	}
}
