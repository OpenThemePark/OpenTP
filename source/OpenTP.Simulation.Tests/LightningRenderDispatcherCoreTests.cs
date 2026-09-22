using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class LightningRenderDispatcherCoreTests
{
	[Fact]
	public void AllocationFailureReturnsSuccessBeforeRecursionOrFinish()
	{
		var branch = new LightningBranchGeneratorState { CurrentDepthAtA188 = 7 };
		var primitive = new LightningPrimitiveAccumulatorState { CurrentDepthAtA188 = 7 };
		var environment = new CapturedEnvironment { AllocateResult = false };

		int result = LightningRenderDispatcherCore.Render( branch, primitive,
			new WeatherVector3( 1, 2, 3 ), new WeatherVector3( 4, 5, 6 ), environment );

		Assert.Equal( 1, result );
		Assert.Equal( 7, branch.CurrentDepthAtA188 );
		Assert.Equal( 7, primitive.CurrentDepthAtA188 );
		Assert.False( environment.Finished );
	}

	private sealed class CapturedEnvironment : ILightningRenderDispatcherEnvironment
	{
		public bool AllocateResult { get; init; }
		public bool Finished { get; private set; }
		public bool Allocate006c1960( int textureHandleAt330c, int parameter2, int parameter3, int parameter4, int mode ) => AllocateResult;
		public WeatherVector4 TransformPoint006e0ba0( WeatherVector3 value ) => new( value.X, value.Y, value.Z, 1 );
		public int Submit006c24d0( LightningRibbonVertex[] vertices, int parameter2, int stride, int parameter4, byte parameter5 ) => 1;
		public void Flush006c2960( int parameter ) { }
		public int Finish006c2110( int parameter ) { Finished = true; return 1; }
	}
}
