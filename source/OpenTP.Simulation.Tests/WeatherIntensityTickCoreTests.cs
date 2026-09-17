using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherIntensityTickCoreTests
{
	[Theory]
	[InlineData( 20, 80, 30, 30 )]
	[InlineData( 80, 20, 70, 70 )]
	[InlineData( -5, 20, 5, 5 )]
	public void MovesByOneConfiguredStepAndPublishesSignedPercentage(
		int current,
		int target,
		int expectedCurrent,
		int expectedPublished )
	{
		var state = new WeatherMonthlyState
		{
			CurrentIntensityAt0044 = current,
			TargetIntensityAt0048 = target,
			WeatherTypeAt0070 = 3,
		};
		var environment = new CapturedEnvironment( step: 10, maximum: 100 );

		WeatherIntensityTickCore.Tick( state, environment );

		Assert.Equal( expectedCurrent, state.CurrentIntensityAt0044 );
		Assert.Equal(
			new[] { "read:10495216", "read:10495296", $"intensity:{expectedPublished}", $"wind:{expectedCurrent}", "render:3" },
			environment.Calls );
	}

	[Fact]
	public void CloseToZeroCallsEffectModeThenStopsWind()
	{
		var state = new WeatherMonthlyState
		{
			CurrentIntensityAt0044 = 4,
			TargetIntensityAt0048 = 0,
			WeatherTypeAt0070 = 1,
		};
		var environment = new CapturedEnvironment( step: 10, maximum: 100 );

		WeatherIntensityTickCore.Tick( state, environment );

		Assert.Equal( 0, state.CurrentIntensityAt0044 );
		Assert.Equal( new[] { "read:10495216", "mode:2", "wind:0", "render:1" }, environment.Calls );
	}

	[Fact]
	public void CloseToNonzeroTargetOnlyRenders()
	{
		var state = new WeatherMonthlyState
		{
			CurrentIntensityAt0044 = 54,
			TargetIntensityAt0048 = 50,
			WeatherTypeAt0070 = 4,
		};
		var environment = new CapturedEnvironment( step: 10, maximum: 100 );

		WeatherIntensityTickCore.Tick( state, environment );

		Assert.Equal( new[] { "read:10495216", "render:4" }, environment.Calls );
	}

	[Fact]
	public void NegativeTargetSkipsIntensityAndRenderingPrefixEntirely()
	{
		var state = new WeatherMonthlyState
		{
			CurrentIntensityAt0044 = 20,
			TargetIntensityAt0048 = -1,
		};
		var environment = new CapturedEnvironment( step: 10, maximum: 100 );

		WeatherIntensityTickCore.Tick( state, environment );

		Assert.Empty( environment.Calls );
	}

	private sealed class CapturedEnvironment : IWeatherIntensityTickEnvironment
	{
		private readonly int _step;
		private readonly int _maximum;

		public CapturedEnvironment( int step, int maximum )
		{
			_step = step;
			_maximum = maximum;
		}

		public List<string> Calls { get; } = [];

		public int ReadConfigDword( int absoluteAddress )
		{
			Calls.Add( $"read:{absoluteAddress}" );
			return absoluteAddress == WeatherIntensityTickCore.StepAddress ? _step : _maximum;
		}

		public void Call00642ed0( WeatherMonthlyState state, int mode )
		{
			Calls.Add( $"mode:{mode}" );
			if ( mode == 2 )
				state.CurrentIntensityAt0044 = 0;
		}
		public void Call006ea910( int intensity ) => Calls.Add( $"intensity:{intensity}" );
		public void Call00657200( int percentage ) => Calls.Add( $"wind:{percentage}" );
		public void RenderWeatherType( int weatherType ) => Calls.Add( $"render:{weatherType}" );
	}
}
