using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherApplyCoreTests
{
	[Theory]
	[InlineData( 2, 0x41, 0, 5.0f, 0 )]
	[InlineData( 3, 0x47, 0, 4.5f, 1 )]
	public void RainAndStormUseRainRangeWithExactCallOrder(
		int weatherType,
		int soundId,
		int mode,
		float presentationValue,
		byte lightning )
	{
		var state = new WeatherMonthlyState { AngleAt0074 = 20.0f };
		var descriptor = Descriptor( weatherType, value: 10 );
		var environment = new CapturedEnvironment { ParkMapRandomValue = 52 };
		environment.Values[0x00a02520] = 40;
		environment.Values[0x00a0251c] = 0;
		environment.Values[0x00a02540] = 600;

		WeatherApplyCore.Call00642a80( state, descriptor, environment );

		Assert.Equal( 450, state.TargetIntensityAt0048 );
		Assert.Equal( lightning, state.LightningActiveAt004c );
		Assert.Equal( 0.9f, state.FactorAt0078 );
		Assert.Equal( 27.0f, state.AngleAt0074 );
		Assert.Equal(
			new[]
			{
				$"audio:{soundId}", "read:10495264", "read:10495260", $"mode:{mode}",
				"read:10495296", FormattableString.Invariant( $"presentation:{presentationValue}" ), "random", "vector:27:0.9",
				$"render:{weatherType}",
			},
			environment.Calls );
	}

	[Fact]
	public void SnowUsesSnowRangeAndCopiesDescriptorBeforeCallbacks()
	{
		var state = new WeatherMonthlyState();
		var descriptor = Descriptor( weatherType: 4, value: 15 );
		var environment = new CapturedEnvironment();
		environment.Values[0x00a02518] = 20;
		environment.Values[0x00a02514] = 10;
		environment.Values[0x00a02540] = 600;
		environment.OnMode = captured =>
		{
			Assert.Equal( 8, captured.CurrentMonthIndexAt0028 );
			Assert.Equal( 4, captured.CurrentWeatherTypeAt002c );
			Assert.Equal( 15, captured.CurrentValueAt0030 );
			Assert.Equal( 3, captured.CurrentDurationAt0034 );
			Assert.Equal( 1, captured.CurrentIsActiveAt0038 );
			Assert.Equal( 15, captured.CurrentValueCopyAt003c );
			Assert.Equal( 4, captured.WeatherTypeAt0070 );
		};

		WeatherApplyCore.Call00642a80( state, descriptor, environment );

		Assert.Equal( 300, state.TargetIntensityAt0048 );
		Assert.Equal( 0, state.LightningActiveAt004c );
		Assert.Contains( "presentation:0.8", environment.Calls );
	}

	[Theory]
	[InlineData( 1, 0x3e )]
	[InlineData( 0, -1 )]
	[InlineData( 9, -1 )]
	public void HeatwaveAndUnknownTypesTakeNormalEffectBranch( int weatherType, int soundId )
	{
		var state = new WeatherMonthlyState
		{
			TargetIntensityAt0048 = 99,
			LightningActiveAt004c = 1,
		};
		var environment = new CapturedEnvironment();

		WeatherApplyCore.Call00642a80( state, Descriptor( weatherType, value: 120 ), environment );

		Assert.Equal( 0, state.TargetIntensityAt0048 );
		Assert.Equal( 0, state.LightningActiveAt004c );
		Assert.Equal( 0.0f, state.FactorAt0078 );
		Assert.Equal( "mode:2", environment.Calls[soundId >= 0 ? 1 : 0] );
		if ( soundId >= 0 )
			Assert.Equal( $"audio:{soundId}", environment.Calls[0] );
	}

	[Fact]
	public void ZeroQualityRangeUsesHundredPercentAndZeroTarget()
	{
		var state = new WeatherMonthlyState();
		var environment = new CapturedEnvironment();
		environment.Values[0x00a02520] = 7;
		environment.Values[0x00a0251c] = 7;
		environment.Values[0x00a02540] = 600;

		WeatherApplyCore.Call00642a80( state, Descriptor( weatherType: 2, value: 7 ), environment );

		Assert.Equal( 0, state.TargetIntensityAt0048 );
	}

	private static WeatherMonthlyDescriptorState Descriptor( int weatherType, int value ) => new()
	{
		MonthIndexAt0014 = 8,
		WeatherTypeAt0018 = weatherType,
		ValueAt001c = value,
		DurationAt0020 = 3,
		IsPendingAt0024 = 1,
	};

	private sealed class CapturedEnvironment : IWeatherApplyEnvironment
	{
		public Dictionary<int, int> Values { get; } = [];
		public List<string> Calls { get; } = [];
		public uint ParkMapRandomValue { get; set; }
		public Action<WeatherMonthlyState>? OnMode { get; set; }

		public int ReadConfigDword( int absoluteAddress )
		{
			Calls.Add( $"read:{absoluteAddress}" );
			return Values.GetValueOrDefault( absoluteAddress );
		}

		public void PlayWeatherAudio( int soundId ) => Calls.Add( $"audio:{soundId}" );

		public void Call00642ed0( WeatherMonthlyState state, int mode )
		{
			Calls.Add( $"mode:{mode}" );
			OnMode?.Invoke( state );
		}

		public void Call006ead60( float value ) => Calls.Add( FormattableString.Invariant( $"presentation:{value}" ) );

		public uint NextParkMapRandom006493e0()
		{
			Calls.Add( "random" );
			return ParkMapRandomValue;
		}

		public void Call006ea9a0( float angle, float factor ) => Calls.Add( FormattableString.Invariant( $"vector:{angle}:{factor}" ) );
		public void RenderWeatherType( int weatherType ) => Calls.Add( $"render:{weatherType}" );
	}
}
