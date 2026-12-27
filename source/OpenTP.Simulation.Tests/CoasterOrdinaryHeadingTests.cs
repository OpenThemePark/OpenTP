using Xunit;
using Point = Godot.Vector3;

namespace OpenTP.Simulation.Tests;

public sealed class CoasterOrdinaryHeadingTests
{
	// tools/native_pylon_bisector.py. Reflect native Z for Godot.
	[Theory]
	[InlineData( -30, 0, 0, 0, 60, .70710680, 0, .70710677 )]
	[InlineData( -30, -40, 30, 0, 0, .89442721, .44721356, 0 )]
	[InlineData( -10, -40, 0, 0, 60, .17149858, .68599434, .70710679 )]
	[InlineData( -30, 0, 60, 0, 0, 1, 0, 0 )]
	[InlineData( -30, 0, 30, 0, 30, .92387953, 0, .38268343 )]
	[InlineData( -10, 0, 30, 1, 0, .99944491, .03331483, 0 )]
	[InlineData( -10, 0, -30, 1, 0, -.99944491, .03331483, 0 )]
	public void UnlockedOrdinaryHeadUsesNativeYawAndPitch( int px, int py, int qx, int qy, int qz,
		double x, double y, double z )
	{
		var actual = CoasterLoopPlacement.OrdinaryHeading( new( px, py, 0 ), Point.Zero, new( qx, qy, -qz ) );
		Assert.True( actual.DistanceTo( new Point( (float)x, (float)y, (float)-z ) ) < .00001f );
	}

	[Fact]
	public void EndsOfTheDraftUseTheOnlyAvailableLeg()
	{
		Assert.Equal( Point.Right, CoasterLoopPlacement.OrdinaryHeading( Point.Left, Point.Zero, Point.Zero ) );
		Assert.Equal( Point.Up, CoasterLoopPlacement.OrdinaryHeading( Point.Zero, Point.Zero, Point.Up ) );
	}
}
