namespace OpenTP.Simulation.Missions;

/// <summary>Game.exe 005b0830. Survey the last thought even when its bubble has expired.</summary>
public static class ChallengeThoughts
{
	// 005b08d1..005b099b. Slots initially hold 0,1,2. A larger bucket
	// displaces the first weakest slot. Equal numbers leave it in place.
	public static int[] Commonest( IEnumerable<int> eligible )
	{
		Span<int> counts = stackalloc int[31];
		counts.Clear();
		foreach ( int thought in eligible )
			if ( thought is > 0 and < 31 ) counts[thought]++;
		int[] slots = [0, 1, 2];
		for ( int id = 3; id < counts.Length; id++ )
		{
			int low = 0;
			for ( int i = 1; i < slots.Length; i++ )
				if ( counts[slots[i]] < counts[slots[low]] ) low = i;
			if ( counts[id] > counts[slots[low]] ) slots[low] = id;
		}
		for ( int i = 0; i < slots.Length; i++ )
			if ( counts[slots[i]] == 0 ) slots[i] = 31;
		return slots;
	}
}
