using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class StaffCandidatePoolTests
{
	private sealed class Park : IStaffPoolPark
	{
		public Dictionary<SimulationStaffRole, int> Hired { get; } = new();
		public int HiredCount( SimulationStaffRole role ) => Hired.GetValueOrDefault( role );
		public int SpriteVariantCount( SimulationStaffRole role ) => role == SimulationStaffRole.Entertainer ? 2 : 1;
		public string Name( SimulationStaffRole role, int index ) => $"{role} {index}";
		public bool IsHiredName( string name ) => false;
	}

	private static Dictionary<SimulationStaffRole, int> Counts( int handyman, int mechanic, int entertainer,
		int guard, int researcher, int gardener ) => new()
	{
		[SimulationStaffRole.Handyman] = handyman,
		[SimulationStaffRole.Mechanic] = mechanic,
		[SimulationStaffRole.Entertainer] = entertainer,
		[SimulationStaffRole.Guard] = guard,
		[SimulationStaffRole.Researcher] = researcher,
		[SimulationStaffRole.Gardener] = gardener,
	};

	// The values of Data/levels/Standard.sam.
	private static readonly StaffPoolTuning Standard = new(
		Counts( 5, 5, 5, 5, 4, 0 ),
		Counts( 6, 5, 6, 4, 6, 6 ),
		Counts( 1, 1, 1, 1, 3, 1 ),
		Counts( 30, 15, 30, 15, 10, 30 ),
		TimeBetweenStaffUpdates: 90,
		MaximumNewPerUpdate: 10 );

	private static StaffCandidatePool Pool( Park park, uint seed = 1234 ) => new(
		StaffCandidateTuning.OriginalStandard, Standard, park, new MsvcRandom( seed ), new ParkMapRandom( seed ) );

	private static int Count( StaffCandidatePool pool, SimulationStaffRole role )
		=> pool.Slots.Count( slot => slot.Active && slot.Candidate.Role == role );

	[Fact]
	public void WorldNeverBorrowsGardenersFromTheHandymanPool()
	{
		var rules = Standard with { MaximumInPark = Counts( 30, 15, 30, 15, 10, 0 ) };
		var pool = new StaffCandidatePool( StaffCandidateTuning.OriginalStandard, rules,
			new Park(), new MsvcRandom( 1 ), new ParkMapRandom( 1 ) );
		pool.GenerateOpeningPool( 0 );
		Assert.Equal( 5, Count( pool, SimulationStaffRole.Handyman ) );
		Assert.Equal( 0, Count( pool, SimulationStaffRole.Gardener ) );
		for ( uint turn = 1; turn <= 2000; turn++ ) pool.Update( turn, -1 );
		Assert.Equal( 0, Count( pool, SimulationStaffRole.Gardener ) );
	}

	[Fact]
	public void OpeningPoolHasTwentyNineCandidatesWithGardenersCountedAsHandymen()
	{
		var pool = Pool( new Park() );
		pool.GenerateOpeningPool( 0 );

		Assert.Equal( 29, pool.Slots.Count( slot => slot.Active ) );
		Assert.Equal( 5, Count( pool, SimulationStaffRole.Gardener ) );
		Assert.Equal( 4, Count( pool, SimulationStaffRole.Researcher ) );
		Assert.All( pool.Slots.Where( slot => slot.Active ), slot =>
		{
			Assert.Equal( 0, slot.Candidate.AgencyTier );
			Assert.InRange( slot.NameIndex, 0, StaffCandidatePool.NameCount - 1 );
			Assert.InRange( slot.Candidate.Timeout, 120, 179 );
		} );
	}

	[Fact]
	public void CandidatesExpireAfterFourTimesTheirTimeoutUnlessHeldOrShown()
	{
		var pool = Pool( new Park() );
		pool.GenerateOpeningPool( 0 );
		var expiring = pool.Slots[0];
		var held = pool.Slots[1];
		var shown = pool.Slots[2];
		string expiringName = pool.NameOf( expiring );
		Assert.True( pool.Select( 1 ) );

		uint last = (uint)(expiring.Candidate.Timeout * 4);
		pool.Update( last, highlightedSlot: 2 );
		Assert.True( expiring.Active && expiringName == pool.NameOf( expiring ) );
		pool.Update( 800, highlightedSlot: 2 );

		Assert.True( held.Active && held.Held && held.CreatedTurn == 0 );
		Assert.True( shown.Active && shown.CreatedTurn == 0 );
		Assert.True( !expiring.Active || expiring.CreatedTurn == 800 );
	}

	[Fact]
	public void RefillWaitsForTheDelayAndRestoresTheMinimums()
	{
		var park = new Park();
		var pool = Pool( park );
		pool.GenerateOpeningPool( 0 );
		for ( int i = 0; i < StaffCandidatePool.SlotCount; i++ )
			if ( pool.Select( i ) )
				pool.ClearSelection( placed: true );
		Assert.DoesNotContain( pool.Slots, slot => slot.Active );

		pool.Update( 360 );
		Assert.DoesNotContain( pool.Slots, slot => slot.Active );
		pool.Update( 361 );

		// Ten draws, then the researcher minimum of three is completed.
		Assert.InRange( pool.Slots.Count( slot => slot.Active ), 10, 18 );
		Assert.True( Count( pool, SimulationStaffRole.Researcher ) >= 3 );
		foreach ( var role in Enum.GetValues<SimulationStaffRole>() )
			Assert.True( Count( pool, role ) >= 1, role.ToString() );
	}

	[Fact]
	public void CancellingKeepsTheCandidateAndAFullRoleIsNotRefilled()
	{
		var park = new Park();
		var pool = Pool( park );
		pool.GenerateOpeningPool( 0 );
		Assert.True( pool.Select( 0 ) );
		pool.ClearSelection( placed: false );
		Assert.True( pool.Slots[0].Active && !pool.Slots[0].Held );

		// Everyone expires, then a refill finds the research staff complete.
		park.Hired[SimulationStaffRole.Researcher] = 10;
		pool.Update( 2000 );
		Assert.True( pool.IsBlocked( SimulationStaffRole.Researcher ) );
		Assert.Equal( 0, Count( pool, SimulationStaffRole.Researcher ) );
		Assert.True( Count( pool, SimulationStaffRole.Mechanic ) >= 1 );
	}
}
