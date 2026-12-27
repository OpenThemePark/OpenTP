using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTP.Simulation.Missions;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public partial class NativeVisitorsTests
{
	// Water 2204, original costshop.sam. Settle is reached through the passenger dispatcher.
	[Theory]
	[InlineData( 2, false, 1, true )]
	[InlineData( 2, true, 1, false )]
	[InlineData( 0, false, 0, false )]
	public void CostumeSaleChangesOnlyOnSettlementAndSurvivesReload( int effect, bool already, int count, bool wearing )
	{
		var (seed, _, _) = Build();
		seed.Spawn();
		var first = seed.Capture();
		first.People[0] = first.People[0] with { WearingCostume = already, SpriteVariant = 0, Generation = 0 };
		var (visitors, park, _) = Build();
		visitors.Restore( first with { CostumesIssued = already ? 1 : 0 } );
		var path = new NativeCell( 12, 25 );
		var script = new Bellows();
		var shop = new NativeRide( 1, new RideSettings( 2204, 0, 130, true, 100, 0, 0, 20,
				Stall: new StallSettings( StallKind.Shop, 40, 24, 0, 0, 0, 0, 15 ), Price: 40 )
				{ IncAppearanceEffect = effect },
			new NativeRideQueue( [path], path, path ), script ) { Open = true, Exit = path, ExitDoor = path };
		park.Attractions.Add( shop );
		for ( uint turn = 1; turn < 6000 && shop.Customers == 0; turn++ )
		{
			Assert.Equal( already, Assert.Single( visitors.All ).WearingCostume );
			visitors.Tick( turn );
			script.Tick();
		}
		Assert.Equal( 1, shop.Customers );
		Assert.Equal( 40, shop.Takings );
		Assert.Equal( 16, park.Sales );
		var guest = Assert.Single( visitors.All );
		Assert.Equal( wearing, guest.WearingCostume );
		Assert.Equal( 1, guest.Purchases );
		Assert.Equal( count, visitors.CostumesIssued );
		if ( wearing ) Assert.Equal( 0, guest.SpriteVariant );
		var json = JsonSerializer.Serialize( visitors.Capture() );
		var (copy, _, _) = Build();
		copy.Restore( JsonSerializer.Deserialize<NativeVisitors.Snapshot>( json )! );
		Assert.Equal( count, copy.CostumesIssued );
		Assert.Equal( wearing, Assert.Single( copy.All ).WearingCostume );
		Assert.Equal( guest.SpriteVariant, copy.All[0].SpriteVariant );
		Assert.Equal( visitors.Capture().Random, copy.Capture().Random );
	}

	[Fact]
	public void OldPurchasesDoNotCreateCostumesOrSales()
	{
		var (seed, _, _) = Build();
		seed.Spawn();
		var old = seed.Capture();
		old.People[0] = old.People[0] with { Purchases = 7, Spent = 280 };
		var json = JsonSerializer.Serialize( old );
		Assert.DoesNotContain( "Costume", json );
		var (copy, _, _) = Build();
		copy.Restore( JsonSerializer.Deserialize<NativeVisitors.Snapshot>( json )! );
		Assert.Equal( 0, copy.CostumesIssued );
		Assert.False( Assert.Single( copy.All ).WearingCostume );
		Assert.Throws<InvalidDataException>( () => NativeVisitors.Validate( old with { CostumesIssued = -1 } ) );
	}

	// 005b0210(0), 005b2710, 005c502a. Synthetic survey with real tile lookup.
	[Theory]
	[InlineData( 0, 0, 0 )]
	[InlineData( 3, 21, 14 )]
	[InlineData( 3, 20, 15 )]
	[InlineData( 2, 3, 66 )]
	public void CostumeSurveyTruncatesOnlyAfterCountingAllGenerations( int wearing, int total, int expected )
	{
		var (seed, _, _) = Build();
		for ( int i = 0; i < total; i++ )
			seed.Admit( seed.Spawn(), new NativeCell( 10, 25 ) );
		var s = seed.Capture();
		for ( int i = 0; i < total; i++ )
			s.People[i] = s.People[i] with { Generation = i % 3, SpriteVariant = 0, WearingCostume = i < wearing };
		var (copy, _, _) = Build();
		copy.Restore( s with { CostumesIssued = 27 } );
		Assert.Equal( expected, copy.CostumePercent() );
	}
}

public sealed class ChallengeCostumeTests
{
	private static readonly ChallengeRule Rule = new( 10, 60, 31, 15, 0, 5000, 3, 0, 9030, 0, true, 2 );

	[Theory]
	[InlineData( 0, 2, 6, false )]
	[InlineData( 1, 1, 6, false )]
	[InlineData( 1, 2, 5, false )]
	[InlineData( 1, 2, 6, true )]
	[InlineData( 9030, 2, 0, false )]
	[InlineData( 9031, 2, 0, true )]
	[InlineData( 9031, 1, 0, false )]
	public void CostumeTrigger( int day, int mission, int sold, bool offered )
	{
		var run = new ChallengeRun( Rule );
		run.CheckTrigger( day, mission, sold > 5 );
		Assert.Equal( offered, new ChallengeBoard( [run], 20 ).Offer( day ) != null );
	}

	[Theory]
	[InlineData( 14, 0, ChallengeState.Offered )]
	[InlineData( 15, 0, ChallengeState.Running )]
	[InlineData( 66, 0, ChallengeState.Running )]
	[InlineData( 14, 1, ChallengeState.Offered )]
	[InlineData( 15, 1, ChallengeState.Won )]
	public void CostumeThresholdDuringRunAndAtExpiry( int percent, int extraTick, ChallengeState expected )
	{
		var run = new ChallengeRun( Rule );
		run.CheckTrigger( 1, 2, true );
		Assert.Same( run, new ChallengeBoard( [run], 20 ).Offer( 1 ) );
		run.Accept( 1, 290 );
		long ticks = 31 * TimeSpan.TicksPerDay + 290 * TimeSpan.TicksPerSecond;
		run.UpdateTimed( ticks );
		Assert.Equal( ChallengeState.Preparing, run.State );
		run.UpdateTimed( ticks + TimeSpan.TicksPerSecond );
		Assert.Equal( ChallengeState.Running, run.State );
		var copy = new ChallengeRun( Rule );
		copy.Restore( run.Capture(), run.DeadlineSecond );
		copy.Value = percent;
		copy.UpdateTimed( 90 * TimeSpan.TicksPerDay + 291 * TimeSpan.TicksPerSecond + extraTick );
		Assert.Equal( expected, copy.State );
		Assert.Equal( expected == ChallengeState.Offered ? 1 : 0, copy.Losses );
	}
}
