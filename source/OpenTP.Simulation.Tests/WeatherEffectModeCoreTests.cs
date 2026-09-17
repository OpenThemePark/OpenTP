using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherEffectModeCoreTests
{
	[Fact]
	public void ModeZeroStartsAmbientSoundOnlyWhenNoHandleExists()
	{
		var state = new WeatherMonthlyState();
		var environment = new CapturedEnvironment { StartedHandle = 77 };

		WeatherEffectModeCore.Call00642ed0( state, 0, environment );
		WeatherEffectModeCore.Call00642ed0( state, 0, environment );

		Assert.Equal( 0, state.EffectModeAt006c );
		Assert.Equal( 77, state.AmbientSoundHandleAt0068 );
		Assert.Equal( new[] { "effect:1", "start", "effect:1" }, environment.Calls );
	}

	[Fact]
	public void ModeOneSelectsEffectThenStopsAndClearsActiveSound()
	{
		var state = new WeatherMonthlyState { AmbientSoundHandleAt0068 = 41 };
		var environment = new CapturedEnvironment();

		WeatherEffectModeCore.Call00642ed0( state, 1, environment );

		Assert.Equal( 1, state.EffectModeAt006c );
		Assert.Equal( 0, state.AmbientSoundHandleAt0068 );
		Assert.Equal( new[] { "effect:2", "stop:41" }, environment.Calls );
	}

	[Fact]
	public void ModeTwoClearsIntensityBeforePresentationAndSoundStop()
	{
		var state = new WeatherMonthlyState
		{
			CurrentIntensityAt0044 = 123,
			AmbientSoundHandleAt0068 = 52,
		};
		var environment = new CapturedEnvironment();
		environment.OnPresentationReset = () => Assert.Equal( 0, state.CurrentIntensityAt0044 );

		WeatherEffectModeCore.Call00642ed0( state, 2, environment );

		Assert.Equal( 2, state.EffectModeAt006c );
		Assert.Equal( 0, state.CurrentIntensityAt0044 );
		Assert.Equal( 0, state.AmbientSoundHandleAt0068 );
		Assert.Equal( new[] { "reset:0", "stop:52" }, environment.Calls );
	}

	[Fact]
	public void UnknownModeOnlyStoresMode()
	{
		var state = new WeatherMonthlyState
		{
			CurrentIntensityAt0044 = 8,
			AmbientSoundHandleAt0068 = 9,
		};
		var environment = new CapturedEnvironment();

		WeatherEffectModeCore.Call00642ed0( state, 7, environment );

		Assert.Equal( 7, state.EffectModeAt006c );
		Assert.Equal( 8, state.CurrentIntensityAt0044 );
		Assert.Equal( 9, state.AmbientSoundHandleAt0068 );
		Assert.Empty( environment.Calls );
	}

	private sealed class CapturedEnvironment : IWeatherEffectModeEnvironment
	{
		public List<string> Calls { get; } = [];
		public int StartedHandle { get; set; }
		public Action? OnPresentationReset { get; set; }

		public void Call006ea8b0( int mode ) => Calls.Add( $"effect:{mode}" );

		public int StartAmbientWeatherSound00652860()
		{
			Calls.Add( "start" );
			return StartedHandle;
		}

		public void StopSound00652d00( int handle ) => Calls.Add( $"stop:{handle}" );

		public void Call006ea910( int value )
		{
			Calls.Add( $"reset:{value}" );
			OnPresentationReset?.Invoke();
		}
	}
}
