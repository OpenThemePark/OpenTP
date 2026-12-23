using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public class NativeBounceTests
{
	[Fact]
	public void ABounceRisesAndFallsAboveItsFloor()
	{
		// Speed 40 runs at exactly one bounce a second.
		Assert.Equal( 8f, NativeBounce.Height( 0, 8, 7, 0, 40 ) );
		Assert.Equal( 20f, NativeBounce.Height( 0, 8, 7, 503, 40 ), 0.01f );
		Assert.Equal( 8f, NativeBounce.Height( 0, 8, 7, 1000, 40 ), 0.3f );
		// The node is the lowest a person is drawn.
		Assert.Equal( 30f, NativeBounce.Height( 30, 8, 13, 500, 40 ) );
		Assert.Equal( 3, NativeBounce.Frame( 1700 ) );
	}
}
