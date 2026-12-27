using OpenTP.Simulation.Finance;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ConstructionCostCoreTests
{
	private static readonly int[] Scrap = [50, 40, 30, 20];

	[Fact]
	public void Track_billing_matches_native_root_reuse_and_auxiliary_tiles()
	{
		// tools/native_kart_construction_x86_oracle.py, 00682ee0 and 00684099.
		var costs = new ConstructionCosts( 10, 25, 75, 40, 50 );
		foreach ( var (root, link, station, unit) in new[] { (11, 12, 13, 40), (16, 17, 18, 50) } )
		{
			foreach ( int old in new[] { 0, 7, 25 } )
				Assert.Equal( unit, ConstructionCostCore.TrackCellCharge( costs, old, root ) );
			Assert.Equal( 0, ConstructionCostCore.TrackCellCharge( costs, root, root ) );
			Assert.Equal( 0, ConstructionCostCore.TrackCellCharge( costs, 0, root, suppressCharge: true ) );
			Assert.Equal( 0, ConstructionCostCore.TrackCellCharge( costs, 0, link ) );
			Assert.Equal( 0, ConstructionCostCore.TrackCellCharge( costs, 0, station ) );
			Assert.True( ConstructionCostCore.CanAfford( unit, unit ) );
			Assert.False( ConstructionCostCore.CanAfford( unit - 1, unit ) );
		}
		Assert.Equal( 13, ConstructionCostCore.Refund( 33, costs.KartTrackCell ) );
		Assert.Equal( 16, ConstructionCostCore.Refund( 33, costs.WaterTrackCell ) );
		Assert.Equal( 100, ConstructionCostCore.TrackCellCharge( costs with { KartTrackCell = 100 }, 0, 11 ) );
		Assert.Equal( 125, ConstructionCostCore.TrackCellCharge( costs with { WaterTrackCell = 125 }, 0, 16 ) );
	}

	[Fact]
	public void Tick_constants_are_thirty_and_365_days()
	{
		Assert.Equal( TimeSpan.TicksPerDay * 365, ConstructionCostCore.YearTicks );
		Assert.Equal( TimeSpan.TicksPerDay * 30, ConstructionCostCore.ThirtyDaysTicks );
	}

	[Theory]
	[InlineData( false, false, 5000 )]
	[InlineData( true, false, 0 )]
	[InlineData( false, true, 0 )]
	public void Special_objects_and_obstacles_are_free( bool special, bool obstacle, int charge )
		=> Assert.Equal( charge, ConstructionCostCore.ObjectCharge( special, obstacle, 5000 ) );

	[Theory]
	[InlineData( 100, 100, true )]
	[InlineData( 99, 100, false )]
	[InlineData( 0, 0, true )]
	[InlineData( -1, 0, false )]
	public void Spending_the_whole_balance_is_allowed( int balance, int cost, bool allowed )
		=> Assert.Equal( allowed, ConstructionCostCore.CanAfford( balance, cost ) );

	[Theory]
	[InlineData( 0, 100 )]
	[InlineData( 29, 100 )]
	[InlineData( 30, 50 )]
	[InlineData( 364, 50 )]
	[InlineData( 365, 40 )]
	[InlineData( 730, 30 )]
	[InlineData( 1095, 20 )]
	[InlineData( 4000, 20 )]
	public void Unused_object_refund_follows_its_age( int days, int rate )
		=> Assert.Equal( rate, ConstructionCostCore.RefundRate( false, days * TimeSpan.TicksPerDay, 0, Scrap, 50 ) );

	[Fact]
	public void New_object_refund_falls_back_to_the_first_year_once_used_or_without_one()
	{
		Assert.Equal( 50, ConstructionCostCore.RefundRate( false, 0, 1, Scrap, 50 ) );
		Assert.Equal( 0, ConstructionCostCore.RefundRate( false, 0, 0, [0, 0, 0, 0], 0 ) );
		Assert.Equal( 0, ConstructionCostCore.RefundRate( true, 0, 0, Scrap, 50 ) );
	}

	[Theory]
	[InlineData( 100, 5000, 5000 )]
	[InlineData( 50, 25, 12 )]
	[InlineData( 0, 5000, 0 )]
	public void Refund_truncates_the_percentage( int rate, int cost, int refund )
		=> Assert.Equal( refund, ConstructionCostCore.Refund( rate, cost ) );
}
