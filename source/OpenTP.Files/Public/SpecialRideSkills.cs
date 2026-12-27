namespace OpenTP;

/// <summary>Staff needed to build a fixed attraction (00623dc0).</summary>
public static class SpecialRideSkills
{
	// 009a5aec has fourteen SkillSet slots. 0041a1d5..0041a214 writes a
	// nonnegative Num to base + 4*index on each occurrence, including repeats.
	// Keep category defaults separate from the object's own sequence of writes.
	public static int[] Read( string objectText, SettingsFile merged )
	{
		var counts = new int[14];
		var entries = new SAMParser( objectText ).Parse();
		for ( int i = 0; i < counts.Length; ++i )
		{
			string key = $"SkillSet[{i}].Num";
			if ( int.TryParse( merged[key], out int fallback ) && fallback >= 0 )
				counts[i] = fallback;
			foreach ( var pair in entries )
				if ( pair.Key.Equals( key, StringComparison.OrdinalIgnoreCase ) &&
					int.TryParse( pair.Value, out int number ) && number >= 0 )
					counts[i] = number;
		}
		return counts;
	}
}
