namespace OpenTP.Files.Tests;

public sealed class SaveFileTests
{
	[Fact]
	public void TpwsSaveFile_parses_chunk_table_and_clock_marker()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string path = Path.Combine( root, "OGData", "save", "users", "2OpenTP", "science", "EmptyScienceClosed.TPWS" );

		Assert.True( File.Exists( path ), $"Missing test asset: {path}" );

		var save = new TpwsSaveFile( path );

		Assert.Equal( 18, save.Chunks.Count );
		Assert.Equal( 17, save.Markers.Count );
		Assert.Equal( "World", save.Chunks[0].Name );
		Assert.True( save.World.IncludesLeadingGActionRecData );
		Assert.Equal( "TPCS", save.ParkScriptVm.InnerMagic );
		Assert.True( save.ParkScriptVm.HeaderDwords.Count >= 3 );
		Assert.Equal( "ParStatus", save.Chunks[2].Name );
		Assert.Equal( "LCTP", save.ParStatus.InnerMagic );
		Assert.Equal( 76252, save.ParStatus.DataLength );
		Assert.True( save.ParStatus.ProbeDwords.Count >= 12 );
		Assert.True( save.MessageCentre.HeaderDwords.Count >= 8 );
		Assert.Equal( "Clock", save.Chunks[4].Name );
		Assert.Equal( "KOLC", save.Markers[4].Name );
		Assert.Equal( 0x003A7762, save.Clock.RawValue );
		Assert.True( save.GameSystem.Dwords.Count >= 9 );
		Assert.Equal( "science", save.InferredLevelKey );
		Assert.Contains( save.Sound.AsciiPaths, path => path.Contains( "data\\levels\\science\\music\\cat_music", StringComparison.OrdinalIgnoreCase ) );
		Assert.NotEmpty( save.PathTiles );
	}

	[Fact]
	public void TpwsSaveFile_no_longer_exposes_guessed_game_state_fields()
	{
		var tpwsType = typeof( TpwsSaveFile );
		var gameStateType = Type.GetType( "OpenTP.TpwsGameState, OpenTP.Files" );

		Assert.Null( tpwsType.GetProperty( "GameState" ) );
		Assert.Null( gameStateType );
	}

	[Fact]
	public void GmsFile_parses_fixed_section_order()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string path = Path.Combine( root, "OGData", "save", "users", "2OpenTP", "EmptyScienceClosed.GMS" );

		Assert.True( File.Exists( path ), $"Missing test asset: {path}" );

		var gms = new GmsFile( path );
		string[] names = gms.Sections.Select( section => section.Name ).ToArray();

		Assert.Equal( new[] { "TATS", "AMTA", "MEHT", "DTOT", "RAHS", "MAPS" }, names );
		Assert.Equal( 6, gms.Markers.Count );
		Assert.Equal( 6, gms.Sections.Count );
	}

	[Theory]
	[InlineData( "OGData/save/users/2OpenTP/EmptyScienceClosed.GMS", 1000, 3, "Theme Park Inc.", 100.0 )]
	[InlineData( "OGData/save/users/1Antonin/autosave.GMS", 4900, 16, "Theme Park Inc.", 117.34375 )]
	[InlineData( "OGData/save/users/1Antonin/test.GMS", 2900, 9, "Theme Park Inc.", 105.34375 )]
	public void GmsFile_decodes_confirmed_player_share_data_from_dtot( string relativePath, int expectedNumberOwned, int expectedPercentage, string expectedCompanyName, double expectedCurrentValue )
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string path = Path.Combine( root, relativePath.Replace( '/', Path.DirectorySeparatorChar ) );

		Assert.True( File.Exists( path ), $"Missing test asset: {path}" );

		var gms = new GmsFile( path );

		Assert.True( gms.CompanyShares.HasConfirmedPlayerShareData );
		Assert.Equal( expectedNumberOwned, gms.CompanyShares.NumberOwned );
		Assert.Equal( expectedPercentage, gms.CompanyShares.SharePercentage );
		Assert.Equal( expectedCompanyName, gms.CompanyShares.CompanyName );
		Assert.NotNull( gms.CompanyShares.CurrentValue );
		Assert.Equal( (decimal)expectedCurrentValue, gms.CompanyShares.CurrentValue!.Value );
		Assert.True( gms.CompanyShares.RawDwords.Count > 44 );
	}

	[Fact]
	public void GmsFile_keeps_rahs_as_raw_data_only()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string path = Path.Combine( root, "OGData", "save", "users", "2OpenTP", "EmptyScienceClosed.GMS" );

		Assert.True( File.Exists( path ), $"Missing test asset: {path}" );

		var gms = new GmsFile( path );

		Assert.True( gms.Rahs.SectionOffset >= 0 );
		Assert.True( gms.Rahs.RawWords.Count > 0 );
		Assert.True( gms.Rahs.RawDwords.Count > 0 );
	}
}
