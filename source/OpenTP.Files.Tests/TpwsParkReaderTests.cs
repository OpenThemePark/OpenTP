namespace OpenTP.Files.Tests;

public sealed class TpwsParkReaderTests
{
	private static ParkSnapshot Read( params string[] parts )
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string path = Path.Combine( new[] { root, "OGData", "save", "users" }.Concat( parts ).ToArray() );
		Assert.True( File.Exists( path ), $"Missing test asset: {path}" );
		return TpwsParkReader.Read( new TpwsSaveFile( path ) );
	}

	[Fact]
	public void ReadsTheThreeTestRoadsAsPaths()
	{
		var park = Read( "2OpenTP", "science", "ScienceThreeHorizRoads5wide.TPWS" );

		foreach ( int x in new[] { 44, 46, 48 } )
			for ( int y = 33; y <= 37; y++ )
				Assert.Contains( new SavedTile( x, y ), park.Paths );
		Assert.Equal( 1244u, park.Turn );
		Assert.Equal( 51775, park.Account.Balance );
		Assert.Equal( 8, park.Account.Loans.Count );
	}

	[Fact]
	public void ReadsObjectsQueuesAndStaff()
	{
		var park = Read( "2OpenTP", "science", "autosave.TPWS" );

		var ride = Assert.Single( park.Objects, o => o.TypeId == 1112 );
		Assert.Equal( new SavedTile( 29, 42 ), ride.TopLeft );
		Assert.Equal( new SavedTile( 29, 43 ), ride.Entrance );
		Assert.Equal( new[] { new SavedTile( 28, 43 ), new( 28, 44 ), new( 28, 45 ), new( 28, 46 ) }, ride.Queue );
		Assert.Equal( 270, Assert.Single( park.Objects, o => o.TypeId == 1104 ).Angle );

		var mechanic = Assert.Single( park.Staff, s => s.Role == "Mechanic" );
		Assert.Equal( "Henri Dassier", mechanic.Name );
		Assert.Equal( 44, mechanic.MonthlyWage );
		Assert.Equal( 5, park.Staff.Count );
	}

	// The level's obstacles never move, so their SAMs' Obstacle.ShapeOffsetX/Y say which axis
	// is which: swapping them shows the whole park mirrored.
	[Fact]
	public void ObstaclesStandAtTheirAuthoredShapeOffsets()
	{
		var park = Read( "2OpenTP", "science", "autosave.TPWS" );

		Assert.Equal( new SavedTile( 41, 48 ), Offset( 1700 ) );
		Assert.Equal( new SavedTile( 59, 17 ), Offset( 1702 ) );

		// The runtime swaps the authored pair: ShapeOffsetX is its Y.
		SavedTile Offset( int id )
		{
			var at = Assert.Single( park.Objects, o => o.TypeId == id ).TopLeft;
			return new SavedTile( at.Y, at.X );
		}
	}

	[Theory]
	[InlineData( "1Antonin", "arabian", "autosave.TPWS" )]
	[InlineData( "1Antonin", "water", "autosave.TPWS" )]
	[InlineData( "1Antonin", "science", "autosave.TPWS" )]
	[InlineData( "1Antonin", "science", "restart.TPWI" )]
	public void ReadsEveryParkAndSurvivesTheJsonRoundTrip( string user, string level, string file )
	{
		var park = Read( user, level, file );

		Assert.NotEmpty( park.Objects );
		Assert.NotEmpty( park.Paths );
		Assert.Equal( level, park.Level );
		var copy = ParkSnapshot.FromJson( park.ToJson() );
		Assert.Equal( park.ToJson(), copy.ToJson() );
	}
}
