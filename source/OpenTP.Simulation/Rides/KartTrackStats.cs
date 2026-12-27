using OpenTP.Simulation.Visitors;

namespace OpenTP.Simulation.Rides;

/// <summary>Three outputs of Game.exe 00694530 read by 005e3df0 for a kart circuit.</summary>
public readonly record struct KartTrackStats( int Bends, int LongestStraight, int Crossings )
{
	/// <summary>
	/// Section types in travel order, one node (+4) per link of the ride's +0xbc chain.
	/// A stale nonzero handle leaves the three outputs at zero. With no handle (+0x30 == 0)
	/// the caller skips the track calculation entirely.
	/// </summary>
	public static KartTrackStats Measure( IReadOnlyList<int>? sectionTypes )
	{
		if ( sectionTypes == null ) return default;

		int bends = 0, longest = 0, crossings = 0, run = 0, prefix = 0;
		for ( int i = 0; i < sectionTypes.Count; ++i )
		{
			// 0066ab9e..0066ade3 emits bends 5..8, straights 9/10, crossings 11
			// and raised sections 12/13. 006945b0 masks off the high flags.
			int type = sectionTypes[i] & 0xffff;
			if ( type is >= 9 and <= 13 )
			{
				if ( type == 11 ) crossings++;
				run++;
				continue;
			}

			if ( bends == 0 ) prefix = run;
			bends++;
			longest = Math.Max( longest, run );
			run = 0;
		}

		// 006945a0..006945f4 walks the list twice, carrying the run across the join.
		// Only a bend records its length. An all-straight list leaves the maximum at zero.
		if ( bends != 0 ) longest = Math.Max( longest, prefix + run );
		return new( bends, longest, crossings );
	}

	/// <summary>005e3f81..005e3fd9, before the speed and duration multipliers.</summary>
	public int BaseExcitement( int level )
	{
		if ( level == 0 ) return 0; // 005e41fe, before even looking at the track.
		int bonus = Math.Clamp( 2 * Bends + LongestStraight + 3 * Crossings, 0, 40 );
		return Math.Clamp( 60 * level / 100 + bonus, 0, 100 );
	}

	/// <summary>005e41d0(0), including the current settings. Used by challenge type 53.</summary>
	public int Excitement( int level, int speed, int initSpeed, int duration, int initDuration )
		=> NativeRide.Rate( BaseExcitement( level ), speed, initSpeed, duration, initDuration );
}
