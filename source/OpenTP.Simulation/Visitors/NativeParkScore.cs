using System.Collections.Generic;

namespace OpenTP.Simulation.Visitors;

/// <summary>One placed attraction, as the park score reads it.</summary>
/// <param name="Category">Config +0x600: 0 ride, 1 shop, 2 sideshow, 3 feature.</param>
/// <param name="TrackType">Config +0x14c, Bumper.WhichTrackType.</param>
/// <param name="DecayDays">Config +0x84, Info.NewAttractionDecayTime.</param>
/// <param name="AgeDays">Days since this instance was built.</param>
/// <param name="TypeAgeDays">Days since the first instance of its type was built.</param>
/// <param name="Instances">Placed attractions of the same type.</param>
/// <param name="Usable">005dfc90: open to visitors, with a queue that takes more.</param>
public readonly record struct ScoredAttraction( int Category, int TrackType, int AttractionValue, int DecayDays,
	IReadOnlyList<int> NewBonus, int AgeDays, int TypeAgeDays, int Instances, bool Usable );

/// <summary>Game.exe:005b05d0, what the park is worth to a visitor.</summary>
public static class NativeParkScore
{
	public static int Compute( IEnumerable<ScoredAttraction> attractions )
	{
		var score = 0;
		foreach ( var attraction in attractions )
		{
			if ( attraction.Category is not (0 or 2) || !attraction.Usable || attraction.Instances <= 0 ||
				 attraction.DecayDays == 0 )
				continue;

			// Track rides are judged one by one, the others by the age of their type.
			var shared = attraction.TrackType == 0;
			var period = (shared ? attraction.TypeAgeDays : attraction.AgeDays) / attraction.DecayDays;
			var bonus = period is >= 0 and < 3 && period < attraction.NewBonus.Count ? attraction.NewBonus[period] : 0;
			score += (attraction.AttractionValue + bonus) / (shared ? attraction.Instances : 1);
		}

		return score;
	}
}
