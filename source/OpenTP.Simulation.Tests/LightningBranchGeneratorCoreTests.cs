using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class LightningBranchGeneratorCoreTests
{
	[Fact]
	public void DepthCapStillGeneratesPointThenEmitsTwoFinalSegmentsInOrder()
	{
		var state = new LightningBranchGeneratorState
		{
			CurrentDepthAtA188 = 2,
			MaximumDepthAtA1a0 = 2,
			BaseThresholdAtA180 = 10_000.0f,
			RandomAmplitudeAtA184 = 0.0f,
			PointScaleAt3310 = 0.0f,
			VisualSeedAtA198 = 0x12345678,
		};
		var environment = new CapturedEnvironment();
		var first = new WeatherVector3( 2.0f, 4.0f, 6.0f );
		var second = new WeatherVector3( 10.0f, 20.0f, 30.0f );

		int result = LightningBranchGeneratorCore.Generate( state, first, second, environment );

		Assert.Equal( 1, result );
		Assert.Equal( 2, state.CurrentDepthAtA188 );
		Assert.Equal( [
			(new WeatherVector3( 6.0f, 12.0f, 18.0f ), second),
			(first, new WeatherVector3( 6.0f, 12.0f, 18.0f )),
		], environment.EmittedSegments );
	}

	private sealed class CapturedEnvironment : ILightningBranchGeneratorEnvironment
	{
		public List<(WeatherVector3 Start, WeatherVector3 End)> EmittedSegments { get; } = [];

		public bool EmitPrimitive006eaf60( WeatherVector3? start, WeatherVector3 end )
		{
			Assert.NotNull( start );
			EmittedSegments.Add( (start!.Value, end) );
			return true;
		}
	}
}
