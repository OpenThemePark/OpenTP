using System.Linq;
using SamplePoint = System.Numerics.Vector3;
using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public class CoasterHeightTests
{
	// tools/native_coaster_height_x86.py executes the original rail loop, park
	// survey and slot 0 comparison. X and Z dwarf Y to catch axis swaps.
	[Theory]
	[InlineData( 0f, 0, false, 128f, 128f )]
	[InlineData( 0f, 0, false, 128f, -1f, -2f, 128f )]
	[InlineData( 43f, 43, false, 119f, 43f, 42f, 130f )]
	[InlineData( 109.99999f, 109, false, 0f, 109.99999f, 0f )]
	[InlineData( 110f, 110, true, 10f, 110f, 30f )]
	[InlineData( 110.75f, 110, true, 0f, 110.75f, 4f )]
	[InlineData( 110.5f, 110, true, 109f, 110.25f, 110.5f, 110.25f, 109f )]
	[InlineData( 111.125f, 111, true, 0f, 1f, 2f, 111.125f, 0f )]
	[InlineData( 111f, 111, true, 0f, 111f, 111f, 0f )]
	public void InteriorMaximumMatchesNativeRail( float peak, int reading, bool qualifies, params float[] heights )
	{
		var samples = heights.Select( (y, i) => new SamplePoint( 600 + 3 * i, y, 400 ) ).ToArray();
		float actual = CoasterHeight.Measure( samples );
		Assert.Equal( peak, actual );
		Assert.Equal( reading, (int)actual );
		Assert.Equal( qualifies, (int)actual >= 110 );
	}

	[Fact]
	public void MissingOrIncompleteRailHasNoInteriorSamples()
	{
		Assert.Equal( 0f, CoasterHeight.Measure( [] ) );
		Assert.Equal( 0f, CoasterHeight.Measure( [new SamplePoint( 0, 120, 0 )] ) );
	}
}
