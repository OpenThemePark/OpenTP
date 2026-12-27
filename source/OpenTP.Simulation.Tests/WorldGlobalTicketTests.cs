using OpenTP.Simulation.Missions;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldGlobalTicketTests
{
	private static readonly WorldGlobalTargets Targets = new( 105, 90, 50, 2000 );

	[Fact]
	public void StrictWorldBoundariesAndIndependentFilters()
	{
		Assert.Equal( 0, Targets.TrackFlags( 0, 3, 105.99f ) );
		Assert.Equal( 1, Targets.TrackFlags( 1, 3, 106 ) );
		Assert.Equal( 0, Targets.TrackFlags( 0, 1, excitement: 90 ) );
		Assert.Equal( 2, Targets.TrackFlags( 0, 1, excitement: 91 ) );
		Assert.Equal( 0, Targets.TrackFlags( 1, 1, excitement: 91 ) );
		Assert.Equal( 0, Targets.TrackFlags( 0, 2, sections: 50 ) );
		Assert.Equal( 4, Targets.TrackFlags( 0, 2, sections: 51 ) );
		Assert.Equal( 0, Targets.TrackFlags( 1, 2, sections: 51 ) );
		Assert.Equal( 0, Targets.TrackFlags( 0, 0, 106, 91, 51 ) );
		Assert.Equal( 0, Targets.TrackFlags( 0, 2 ) );
		Assert.Equal( 0, Targets.AreaFlag( 2000 ) );
		Assert.Equal( 8, Targets.AreaFlag( 2001 ) );
	}

	[Theory]
	[InlineData( 3, 10 )]
	[InlineData( 5, 20 )]
	public void WorldRegionEdgesAndProtectionDenominator( int radius, int strength )
	{
		var field = new ParkSecurity();
		var tiles = Enumerable.Repeat( new ParkAwardTile( 7 ), 128 * 128 ).ToArray();
		new WorldSecurityEffect( (byte)radius, (short)strength ).Apply( field, new( 0, 0 ) );
		Assert.Equal( 0, field.Measure( tiles ).EffectPercent );
		tiles[0] = tiles[129 * radius] = tiles[radius + 1] = new( 0 );
		tiles[1] = new( 30 );
		Assert.Equal( 66, field.Measure( tiles ).EffectPercent );
		tiles[radius + 1] = new( 2 );
		Assert.Equal( 100, field.Measure( tiles ).EffectPercent );
	}

	[Fact]
	public void WorldCoverageIncludesLinkedPiecesOnce()
	{
		ParkAwardTile[] cells = [new( 9 ), new( 10 ), new( 4 ), new( 21 ), new( 4, ObjectType: 11 ),
			new( 0, ObjectType: 12, LinkedObjectType: 25 ), new( 0, ObjectType: 17, LinkedObjectType: 13 ),
			new( 0, ObjectType: 18 ), new( 3 ), new( 0, ObjectType: 17 ), new( 1 )];
		Assert.Equal( 8, ParkAwardRules.Measure( cells, 0 ).CoveredCells );
	}

	[Fact]
	public void ThreeAndFiveKeysCountEarnedTicketsAcrossThemesIncludingSpentOnes()
	{
		var scan = new WorldTicketScan( 15, 100 );
		var book = scan.Award( new(), "jungle", 1 ).Spend( 2 );
		Assert.Equal( 3, book.Keys() );
		Assert.Equal( 4, book.Balance() );
		Assert.Equal( 1, book.Secret );
		Assert.Same( book, scan.Award( book, "hallow", 0 ) );
		book = new WorldTicketScan( 0, 66 ).Award( book, "hallow", 55 );
		Assert.Equal( 4, book.Keys() );
		book = scan.Award( book, "fantasy", 1 );
		Assert.Equal( 5, book.Keys() );
		Assert.Equal( 10, book.Balance() );
		Assert.True( book.Valid() );
	}

	[Fact]
	public void ExistingSecretsCannotBeLostOrSynthesizedByAnotherTheme()
	{
		var book = new WorldTicketBook( Secret: 2 );
		Assert.Same( book, new WorldTicketScan( 0, 99 ).Award( book, "jungle", 0 ) );
		Assert.Same( book, new WorldTicketScan( 15, 100 ).Award( book, "lobby", 0 ) );
		Assert.Equal( 3, new WorldTicketScan( 0, 100 ).Award( book, "hallow", 0 ).Secret );
	}
}
