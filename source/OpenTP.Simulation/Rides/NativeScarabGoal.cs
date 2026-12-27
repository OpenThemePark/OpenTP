using OpenTP.Simulation.Staff;

namespace OpenTP.Simulation.Rides;

/// <summary>Simulation fields of a type -4 vehicle changed when choosing a goal.
/// Target is a global buoy pool index (+7c), not a position in the local route.
/// The motion, sounds, model and rider list remain with the vehicle owner.</summary>
public readonly record struct NativeScarabGoal( uint Flags, int Target, int Jitter, int Duration, int Counter )
{
	// 0069ac44 clears bits 1..6 and 18, and 0069ae0f/0069ae7f clears the new-vehicle bit.
	private const uint Carry = 0xffebff81;

	/// <summary>0069ada3..0069ae1d. The nth vehicle approaches the nth grid
	/// marker with bit 2 set (one-based ride +5c, after the increment).</summary>
	public NativeScarabGoal WaitAt( int gridBuoyIndex )
		=> this with { Flags = (Flags & Carry) | 0x10048u, Target = gridBuoyIndex, Counter = 0 };

	/// <summary>00694158..0069416d. Called once per active vehicle in pool order
	/// when BUMP 3 changes the ride from waiting to racing. BUMP 14 already
	/// negated the duration. A kart that has reached the grid may be docked.</summary>
	public NativeScarabGoal Start( int signedDuration, int firstTarget, int buoyCount, int acceleration,
		IParkMapRandom random )
		=> (this with { Flags = Flags & 0xfff7ffbf, Duration = signedDuration })
			.Retarget( firstTarget, buoyCount, acceleration, random );

	/// <summary>0069ae1e..0069ae90. Keep a valid goal, even a grid buoy
	/// on an immediate start. Consume one map draw, including at low acceleration.</summary>
	public NativeScarabGoal Retarget( int firstTarget, int buoyCount, int acceleration, IParkMapRandom random )
		=> this with
		{
			Flags = (Flags & Carry) | 0x10008u,
			Target = Target < 0 || Target >= buoyCount ? firstTarget : Target,
			Jitter = (3 - (int)(random.Next() & 7)) * (acceleration / 9),
			Counter = 0
		};
}
