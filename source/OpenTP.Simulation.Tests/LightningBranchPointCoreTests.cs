using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class LightningBranchPointCoreTests
{
	[Fact]
	public void ZeroScaleReturnsMidpointAfterExactlyFiveVisualRandomAdvances()
	{
		uint visualSeed = 0x12345678;

		WeatherVector3 result = LightningBranchPointCore.Generate(
			new WeatherVector3( 2.0f, 4.0f, 6.0f ),
			new WeatherVector3( 10.0f, 20.0f, 30.0f ),
			0.0f,
			ref visualSeed );

		Assert.Equal( new WeatherVector3( 6.0f, 12.0f, 18.0f ), result );
		Assert.Equal( 0x39e7ecfeu, visualSeed );
	}
}
