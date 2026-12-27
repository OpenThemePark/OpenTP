using OpenTP.Simulation.Visitors;

namespace OpenTP.Simulation.Advisor;

/// <summary>Inc 00649457..00649479, 00650890 and 005b1fe0. The elapsed counter
/// belongs to the game. The last hiring date belongs to each park.</summary>
public sealed class IncAdvisorClock
{
	private uint _previousGroup; // process-local 00ad42d4, absent from the save
	public uint? FirstHourTime { get; private set; } = 0;
	public long? LastStaffHireTicks { get; private set; } = 0;

	// 0074e124 / 0074eb6f and 005add2f / 005ae4cc. An old save has no
	// cross-park clock. Never infer one from the destination's turn counter.
	public void Enter( bool travel, uint? elapsed, long? lastHire )
	{
		if ( !travel ) FirstHourTime = elapsed;
		LastStaffHireTicks = lastHire;
	}

	public void Advance( uint turn )
	{
		uint group = turn >> 2;
		if ( group == _previousGroup ) return;
		_previousGroup = group;
		FirstHourTime = unchecked(FirstHourTime + 1u);
	}

	public bool Ready( uint? minutes ) => FirstHourTime / 60u >= minutes;

	// 006264e4 -> 005af1b0 resets stats+22860 for every profession.
	public void Hired( long now ) => LastStaffHireTicks = now;
	public int? DaysSinceHire( long now ) => unchecked((int?)((now - LastStaffHireTicks) / TimeSpan.TicksPerDay));
}

public readonly record struct AdvisorRideCondition( float? Condition, bool Broken );

public interface IIncMechanicAdvicePark : IIncStaffingPark
{
	bool MechanicAdviceReady { get; }
	bool HasMechanicCandidate { get; }
	int? DaysSinceHire { get; }
	IEnumerable<AdvisorRideCondition> RideConditions { get; }
}

public readonly record struct IncMechanicAdviceSettings( int PerWorn, int WornBelow, int PerBroken,
	int RidesPerMechanic, int PerExtra, int WaitingDays )
{
	// 0071c6b0 / 0071c780 / 0071c820. Only 6 bypasses the selection guard.
	// 00630ce0 accepts an active candidate, including a held one.
	public int Score( int id, bool selectionMessages, IIncMechanicAdvicePark park )
	{
		if ( !park.MechanicAdviceReady || (id != 6 && !selectionMessages) ) return 0;
		int staff = park.EmployeeCount( NativeStaffJob.Mechanic );
		if ( id == 7 )
		{
			if ( !(park.DaysSinceHire >= WaitingDays) ) return 0;
			int extra = park.RideCount - staff * RidesPerMechanic;
			return extra > 0 && park.HasMechanicCandidate ? PerExtra * extra : 0;
		}
		if ( staff > 0 || !park.HasMechanicCandidate ) return 0;
		// 005b4390 / 005b42f0. Worn and broken is counted only once.
		int count = 0;
		foreach ( var ride in park.RideConditions )
			if ( ride.Broken || (id == 5 && ride.Condition is float value && unchecked((byte)(int)value) < WornBelow) )
				count++;
		return count * (id == 5 ? PerWorn : PerBroken);
	}
}
