using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherResetTickCoreTests
{
	[Fact]
	public void OnlyExactFlagOneRunsResetSequence()
	{
		var environment = new CapturedEnvironment { Flag = 2 };

		WeatherResetTickCore.Tick( new WeatherMonthlyState(), environment );

		Assert.Equal( new[] { "read" }, environment.Calls );
	}

	[Fact]
	public void AppliesNormalThenClearsFlagThenReappliesSavedDescriptorAndRestoresTarget()
	{
		var state = new WeatherMonthlyState
		{
			CurrentMonthIndexAt0028 = 17,
			CurrentWeatherTypeAt002c = 3,
			CurrentValueAt0030 = 12,
			CurrentDurationAt0034 = 3,
			CurrentIntensityAt0044 = 99,
			TargetIntensityAt0048 = 456,
		};
		var environment = new CapturedEnvironment { Flag = 1 };

		WeatherResetTickCore.Tick( state, environment );

		Assert.Equal( 456, state.TargetIntensityAt0048 );
		Assert.Equal( 0, environment.Flag );
		Assert.Equal(
			new[] { "read", "apply:0:0:80:2:1:intensity=0", "write:0", "apply:17:3:12:3:1:intensity=0" },
			environment.Calls );
	}

	private sealed class CapturedEnvironment : IWeatherResetTickEnvironment
	{
		public byte Flag { get; set; }
		public List<string> Calls { get; } = [];

		public byte ReadResetFlagAt009d5278()
		{
			Calls.Add( "read" );
			return Flag;
		}

		public void WriteResetFlagAt009d5278( byte value )
		{
			Calls.Add( $"write:{value}" );
			Flag = value;
		}

		public void Call00642a80( WeatherMonthlyState state, WeatherMonthlyDescriptorState descriptor )
		{
			Calls.Add(
				$"apply:{descriptor.MonthIndexAt0014}:{descriptor.WeatherTypeAt0018}:" +
				$"{descriptor.ValueAt001c}:{descriptor.DurationAt0020}:{descriptor.IsPendingAt0024}:" +
				$"intensity={state.CurrentIntensityAt0044}" );
			state.TargetIntensityAt0048 = -99;
		}
	}
}
