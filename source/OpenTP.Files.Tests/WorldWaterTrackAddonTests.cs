using Xunit;

namespace OpenTP.Files.Tests;

public sealed class WorldWaterTrackAddonTests
{
	[Fact]
	public void CryptKartsOwnsBothExtrasWithoutAcceptingOgre()
	{
		var park = Save( "hallow", 2150 );
		var site = park.Objects.Single();
		site.TrackAddons = [new( 2500, 5 ), new( 2501, 12 )];
		Assert.Equal( site.TrackAddons, ParkSnapshot.FromJson( park.ToJson() ).Objects.Single().TrackAddons );
		site.TypeId = 2160;
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( park.ToJson() ) );
		site.TypeId = 2150;
		site.TrackAddons = [new( 2502, 5 )];
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( park.ToJson() ) );
	}

	[Fact]
	public void BeeJumpAndTunnelStayWithTheirKartAndSpaceTeleportStaysInSpace()
	{
		var p = Save( "fantasy", 4150 );
		var site = p.Objects.Single();
		site.TrackAddons = [new( 4500, 5 ), new( 4501, 12 )];
		Assert.Equal( site.TrackAddons, ParkSnapshot.FromJson( p.ToJson() ).Objects.Single().TrackAddons );
		site.TypeId = 4160;
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( p.ToJson() ) );
		p.Level = "space";
		site.TypeId = 3150;
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( p.ToJson() ) );
		site.TrackAddons = [new( 3500, 5 )];
		p.Level = "arabian";
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( p.ToJson() ) );
		site.TrackAddons = null;
		Assert.NotNull( ParkSnapshot.FromJson( p.ToJson() ).Objects.Single().Circuit );
	}

	private static ParkSnapshot Save( string level, int parent ) => new()
	{
		Level = level,
		Objects = [new SavedObject { TypeId = parent, Circuit = [
			new( 24, 18 ), new( 24, 16 ), new( 24, 14 ), new( 26, 14 ),
			new( 26, 16 ), new( 28, 16 ), new( 30, 16 ), new( 32, 16 ),
			new( 34, 16 ), new( 34, 18 ), new( 34, 20 ), new( 32, 20 ),
			new( 30, 20 ), new( 28, 20 ), new( 26, 20 ), new( 24, 20 )
		] }]
	};

	[Theory]
	[InlineData( "hallow", 2150, 2500 )]
	[InlineData( "hallow", 2150, 2501 )]
	[InlineData( "hallow", 2160, 2502 )]
	[InlineData( "space", 3150, 3500 )]
	[InlineData( "fantasy", 4150, 4500 )]
	[InlineData( "fantasy", 4150, 4501 )]
	[InlineData( "space", 3160, 3501 )]
	[InlineData( "jungle", 1160, 1502 )]
	public void AttachmentSurvivesOnlyOnItsOwnIslandAndParent( string level, int parent, int addon )
	{
		var p = Save( level, parent );
		p.Objects[0].TrackAddons = [new( addon, 5 ), new( addon, 12 )];
		var copy = ParkSnapshot.FromJson( p.ToJson() ).Objects.Single();
		Assert.Equal( p.Objects[0].TrackAddons, copy.TrackAddons );
		p.Objects[0].TrackAddons!.Add( new( addon, 6 ) );
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( p.ToJson() ) );
		p.Objects[0].TrackAddons = [new( addon, 7 )];
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( p.ToJson() ) );
		p.Objects[0].TrackAddons = [new( addon, 5 )];
		p.Level = level == "fantasy" ? "space" : "fantasy";
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( p.ToJson() ) );
		p.Level = level;
		p.Objects[0].TrackAddons = [new( 3502, 5 )];
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( p.ToJson() ) );
	}

	[Theory]
	[InlineData( "hallow", 2150 )]
	[InlineData( "hallow", 2160 )]
	[InlineData( "space", 3150 )]
	[InlineData( "fantasy", 4150 )]
	[InlineData( "space", 3160 )]
	[InlineData( "fantasy", 4160 )]
	[InlineData( "jungle", 1160 )]
	[InlineData( "science", 1160 )]
	[InlineData( "arabian", 3150 )]
	public void CircuitsNeedNoAttachment( string level, int parent )
	{
		var save = Save( level, parent );
		Assert.Null( ParkSnapshot.FromJson( save.ToJson() ).Objects.Single().TrackAddons );
		save.Objects[0].Circuit = null;
		Assert.Null( ParkSnapshot.FromJson( save.ToJson() ).Objects.Single().Circuit );
	}

	[Theory]
	[InlineData( "space", 2160 )]
	[InlineData( "science", 3160 )]
	[InlineData( "water", 4160 )]
	[InlineData( "space", 4150 )]
	[InlineData( "jungle", 2150 )]
	public void RejectUnsupportedPair( string level, int parent ) =>
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( Save( level, parent ).ToJson() ) );

	[Theory]
	[InlineData( 2500, 1, 6 )]
	[InlineData( 2500, 4, 7 )]
	[InlineData( 2500, 16, 7 )]
	[InlineData( 2500, 64, 7 )]
	[InlineData( 2501, 1, 6 )]
	[InlineData( 2501, 4, 7 )]
	[InlineData( 2501, 16, 7 )]
	[InlineData( 2501, 64, 7 )]
	[InlineData( 2502, 1, 6 )]
	[InlineData( 2502, 4, 7 )]
	[InlineData( 2502, 16, 7 )]
	[InlineData( 2502, 64, 7 )]
	[InlineData( 3500, 1, 6 )]
	[InlineData( 3500, 4, 7 )]
	[InlineData( 3500, 16, 7 )]
	[InlineData( 3500, 64, 6 )]
	[InlineData( 4500, 1, 6 )]
	[InlineData( 4500, 4, 7 )]
	[InlineData( 4500, 16, 7 )]
	[InlineData( 4500, 64, 6 )]
	[InlineData( 4501, 1, 6 )]
	[InlineData( 4501, 4, 7 )]
	[InlineData( 4501, 16, 7 )]
	[InlineData( 4501, 64, 6 )]
	[InlineData( 3501, 1, 6 )]
	[InlineData( 3501, 4, 7 )]
	[InlineData( 3501, 16, 7 )]
	[InlineData( 3501, 64, 6 )]
	public void FirstSectionMatchesNativeFootprint( int id, int direction, int first ) =>
		Assert.Equal( new SavedTrackAddon( id, first ), SavedTrackAddon.AtCursor( id, 7, direction ) );
}
