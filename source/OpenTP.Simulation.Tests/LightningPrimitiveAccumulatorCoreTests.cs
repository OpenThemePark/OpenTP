using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class LightningPrimitiveAccumulatorCoreTests
{
	[Fact]
	public void EqualNonNullInputsReturnWithoutIncrementingThePerDepthCount()
	{
		var state = new LightningPrimitiveAccumulatorState { CurrentDepthAtA188 = 3 };
		state.PrimitiveCountsAt9da4[3] = 41;
		var point = new WeatherVector3( 1.0f, 2.0f, 3.0f );

		int result = LightningPrimitiveAccumulatorCore.Emit( state, point, point, new CapturedEnvironment() );

		Assert.Equal( 1, result );
		Assert.Equal( 41, state.PrimitiveCountsAt9da4[3] );
	}

	private sealed class CapturedEnvironment : ILightningPrimitiveAccumulatorEnvironment
	{
		public WeatherVector4 TransformPoint006e0ba0( WeatherVector3 value ) => new( value.X, value.Y, value.Z, 1.0f );
		public int Submit006c24d0( LightningRibbonVertex[] vertices, int parameter2, int stride, int parameter4, byte parameter5 ) => 1;
	}
}
