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
	public void Levels_belong_to_their_game()
	{
		Assert.Equal( GameTitle.World, GameFolders.TitleOfLevel( "Jungle" ) );
		Assert.Equal( GameTitle.Inc, GameFolders.TitleOfLevel( "wIntro" ) );
		Assert.Null( GameFolders.FindDataDirectory( _root, GameTitle.Inc ) );
	}
}
