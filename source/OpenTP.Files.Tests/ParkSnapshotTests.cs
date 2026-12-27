namespace OpenTP.Files.Tests;

public sealed class ParkSnapshotTests
{
	[Theory]
	[InlineData( "jungle", 1150 )]
	[InlineData( "Jungle", 1150 )]
	[InlineData( "science", 1160 )]
	[InlineData( "arabian", 3150 )]
	public void CircuitKeepsItsOrderedSectionOrigins( string level, int typeId )
	{
		var station = new SavedObject { TypeId = typeId, TopLeft = new( 20, 33 ), Angle = 90,
			Circuit = [ new( 21, 28 ), new( 23, 28 ), new( 23, 30 ), new( 23, 32 ), new( 23, 34 ), new( 21, 34 ) ] };
		var park = new ParkSnapshot { Level = level, Objects = [ station ] };
		var copy = Assert.Single( ParkSnapshot.FromJson( park.ToJson() ).Objects );
		Assert.Equal( typeId, copy.TypeId );
		Assert.Equal( station.TopLeft, copy.TopLeft );
		Assert.Equal( station.Angle, copy.Angle );
		Assert.Equal( station.Circuit, copy.Circuit );
	}

	[Theory]
	[InlineData( "space" )]
	[InlineData( "fantasy" )]
	[InlineData( "science" )]
	[InlineData( "hallow" )]
	[InlineData( "lobby" )]
	public void JungleKartCircuitCannotMoveToAnotherLevel( string level )
	{
		var park = new ParkSnapshot { Level = level, Objects = [
			new() { TypeId = 1150, Circuit = [ new( 10, 4 ), new( 12, 4 ), new( 14, 4 ) ] } ] };
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( park.ToJson() ) );
	}

	[Fact]
	public void JungleCircuitRejectsTruncationOutOfMapRootsAndCompetingPylons()
	{
		var station = new SavedObject { TypeId = 1150, Circuit = [ new( 10, 4 ), new( 12, 4 ) ] };
		var park = new ParkSnapshot { Level = "jungle", Objects = [ station ] };
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( park.ToJson() ) );
		station.Circuit.Add( new( 127, 4 ) );
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( park.ToJson() ) );
		station.Circuit[2] = new( 14, 4 );
		station.Track = new SavedTrack();
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( park.ToJson() ) );
	}

	[Fact]
	public void PhotoBoothKeepsItsRideAnchorWithoutChangingOlderObjects()
	{
		var park = new ParkSnapshot { Level = "water", Objects = [ new() { TypeId = 2102 } ] };
		Assert.DoesNotContain( "PhotoParent", park.ToJson() );
		park.Objects.Add( new() { TypeId = 2500, PhotoParent = new SavedTile( 22, 76 ) } );
		var copy = ParkSnapshot.FromJson( park.ToJson() );
		Assert.Null( copy.Objects[0].PhotoParent );
		Assert.Equal( new SavedTile( 22, 76 ), copy.Objects[1].PhotoParent );
	}

	[Fact]
	public void FailedReplacementLeavesTheLastCompletePark()
	{
		string dir = Directory.CreateTempSubdirectory().FullName;
		try
		{
			string path = Path.Combine( dir, "park.otpsave" );
			var park = new ParkSnapshot { Level = "science", Turn = 17 };
			park.WriteTo( path );
			byte[] original = File.ReadAllBytes( path );
			Assert.Throws<IOException>( () => AtomicSave.Write( path, stream =>
			{
				stream.Write( "{\"Level\":\"water\""u8 );
				stream.Flush();
				Assert.Equal( original, File.ReadAllBytes( path ) );
				throw new IOException( "Interrupted during serialization" );
			} ) );
			Assert.Equal( original, File.ReadAllBytes( path ) );
			Assert.Single( Directory.GetFiles( dir ) );
			park.Turn++;
			park.WriteTo( path );
			Assert.Equal( 18u, ParkSnapshot.FromJson( File.ReadAllText( path ) ).Turn );
		}
		finally { Directory.Delete( dir, recursive: true ); }
	}

	[Fact]
	public void ReadsLegacyParkWithoutInventingCampaignData()
	{
		var old = ParkSnapshot.FromJson( """{"Version":1,"Level":"science","Turn":345}""" );
		Assert.Null( old.Campaign );
		Assert.Equal( 345u, old.Turn );
	}

	[Fact]
	public void NamedSaveHoldsItsOwnFlagsAndCounters()
	{
		var park = new ParkSnapshot { Level = "science", Campaign = [
			new( "campaign", "mission", 2, false ), new( "challenges", "14", 1, true ),
			new( "arrivals", "science", 1, true ), new( "campaign", "shares", 222, false ) ] };
		string saved = park.ToJson();
		park.Campaign.Clear();
		var copy = ParkSnapshot.FromJson( saved );
		Assert.Equal( 4, copy.Campaign!.Count );
		Assert.Equal( new SavedMissionValue( "challenges", "14", 1, true ), copy.Campaign[1] );
		Assert.Equal( saved, copy.ToJson() );
	}

	[Theory]
	[InlineData( """{"Version":99,"Level":"science"}""" )]
	[InlineData( """{"Version":2,"Account":null,"Level":"science"}""" )]
	[InlineData( """{"Version":2,"Objects":[null],"Level":"science"}""" )]
	[InlineData( """{"Version":2,"Level":"science","Campaign":[null]}""" )]
	[InlineData( """{"Level":"science"}""" )]
	[InlineData( """{"Version":2,"Level":"science","Objects":[{"Track":{"Pylons":[null]}}]}""" )]
	[InlineData( "{}" )]
	public void RejectsUnsupportedOrIncompleteParksBeforeReload( string json )
		=> Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( json ) );
}
