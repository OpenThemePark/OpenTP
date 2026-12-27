namespace OpenTP.Simulation.Missions;

/// <summary>Inputs to the Inc type-51 statistic. The owner supplies each
/// type-3 ride's track type (005e80d0) and readiness (00485b70) in map order.</summary>
public readonly record struct ChallengeCoaster( int ObjectId, int TrackType, bool Ready, int Loops, byte UpgradeLevel )
{
	// 00480a72..00480aa1 counts the head of a loop, not both pylons.
	public static int CountLoops( IEnumerable<int> flags )
		=> flags.Count( value => (value & 0xC0) == 0xC0 );

	/// <summary>005b70e0..005b71bf selects a single attraction using the
	/// fourth output of 00480c00. 005c52a3 checks that same ride's +64h.</summary>
	public static (int Loops, int Upgraded) Measure( int target, IEnumerable<ChallengeCoaster> rides )
	{
		ChallengeCoaster? best = null;
		foreach ( var ride in rides )
		{
			if ( ride.TrackType != 3 || !ride.Ready || target != 0 && target != ride.ObjectId ) continue;
			if ( best == null || ride.Loops > best.Value.Loops ) best = ride;
		}
		return (best?.Loops ?? 0, best is { UpgradeLevel: >= 2 } ? 1 : 0);
	}
}
