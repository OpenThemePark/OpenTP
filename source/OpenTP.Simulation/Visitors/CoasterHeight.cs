using System.Collections.Generic;
using System.Numerics;

namespace OpenTP.Simulation.Visitors;

/// <summary>Height limits for construction and the record of a finished coaster.</summary>
public static class CoasterHeight
{
	/// <summary>004722d0 for an empty cell. The initial loft (+a4) may be below
	/// the support minimum, e.g. Log Mill requests 8 but its minimum is 15.</summary>
	public static float Pylon( float requested, float minimum, float maximum )
		// 0046c8f7..0046c92c fills +68/+6c. 004722de checks the upper bound,
		// then 00472576..00472656 chooses a height for the first support.
		=> System.Math.Clamp( requested, minimum, maximum );

	/// <summary>0047202c..0047210e. Both ends of a loop rise by half their
	/// horizontal separation above the preceding non-loop marker. The reference already includes the terrain translation.</summary>
	public static float LoopSupport( float referenceHeight, float span, float minimum, float maximum )
		=> Pylon( referenceHeight + 0.5f * span, minimum, maximum );

	/// <summary>Inc coaster +0x110. Rail samples are absolute world positions,
	/// Y up, in track order. The park survey truncates the resulting float.</summary>
	public static float Measure( IReadOnlyList<Vector3> samples )
	{
		// 0047e5fe..0047e625 starts at zero and skips both endpoints.
		// 0047e649..0047e64f and 0047e82b..0047e83b compare sample +8.
		// 0047ebe8..0047ebef and 00480ab7 publish the maximum unchanged.
		float peak = 0;
		for ( int i = 1; i < samples.Count - 1; ++i )
			if ( samples[i].Y > peak ) peak = samples[i].Y;
		return peak;
	}
}
