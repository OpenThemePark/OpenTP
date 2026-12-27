using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldArrivalTests
{
	private static readonly ArrivalSettings Settings = new( 1, 150, 20, 6 );

	[Fact]
	public void DryAndRainyLoadsMatchWorld()
	{
		foreach ( int score in new[] { 0, 35, 70, 105, 140, 175, 200, 225, 250, 275, 300, 325, 350, 375, 400 } )
		{
			Assert.Equal( (score + 20) * 6 / 30, NativeArrival.CountWorld( Settings, score, false, 0 ) );
			Assert.Equal( (score + 20) * 4 / 30, NativeArrival.CountWorld( Settings, score, true, 0 ) );
		}
	}

	[Fact]
	public void LimitDependsOnParkModeAndVictory()
	{
		Assert.Equal( 3, NativeArrival.CountWorld( Settings, 400, false, 1497 ) );
		Assert.Equal( 0, NativeArrival.CountWorld( Settings, 400, false, 0, winningSequence: true ) );
		Assert.Equal( 3, NativeArrival.CountWorld( Settings, 400, false, 497, online: true ) );
		Assert.Equal( 84, NativeArrival.CountWorld( Settings, 400, false, 497 ) );
	}
}
