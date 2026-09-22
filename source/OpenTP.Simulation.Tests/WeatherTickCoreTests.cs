using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherTickCoreTests
{
	[Fact]
	public void ComposesIntensityLightningAndResetKernelsInExecutableOrder()
	{
		var state = new WeatherMonthlyState
		{
			CurrentIntensityAt0044 = 0,
			TargetIntensityAt0048 = 0,
			WeatherTypeAt0070 = 2,
			LightningStrikeCountAt0054 = 3,
			ThunderDelayAt0058 = 1,
			ThunderPositionAt005c = new WeatherVector3( 4, 5, 6 ),
			CurrentMonthIndexAt0028 = 7,
			CurrentWeatherTypeAt002c = 3,
			CurrentValueAt0030 = 42,
			CurrentDurationAt0034 = 2,
		};
		var environment = new CapturedEnvironment { ResetFlag = 1 };
		environment.Config[WeatherIntensityTickCore.StepAddress] = 2;

		WeatherTickCore.Tick( state, environment );

		Assert.Equal(
			new[]
			{
				"config:a024f0", "effect:2", "wind:0", "render:2",
				"category:ae0118", "thunder:0:0:32:4:5:6", "log-thunder",
				"read-reset", "apply:0:0:80:2:1", "write-reset:0", "apply:7:3:42:2:1",
			},
			environment.Calls );
		Assert.Equal( 0, state.LightningStrikeCountAt0054 );
	}

	[Fact]
	public void NegativeIntensityTargetSkipsOnlyThePrefixAndStillRunsLaterKernels()
	{
		var state = new WeatherMonthlyState
		{
			TargetIntensityAt0048 = -1,
			LightningActiveAt004c = 0,
			LightningStrikeCountAt0054 = 9,
			ThunderDelayAt0058 = 5,
		};
		var environment = new CapturedEnvironment();

		WeatherTickCore.Tick( state, environment );

		Assert.Equal( 0, state.LightningStrikeCountAt0054 );
		Assert.Equal( 4, state.ThunderDelayAt0058 );
		Assert.Equal( new[] { "read-reset" }, environment.Calls );
	}

	private sealed class CapturedEnvironment : IWeatherTickEnvironment
	{
		public Dictionary<int, int> Config { get; } = [];
		public List<string> Calls { get; } = [];
		public byte ResetFlag { get; set; }

		public int ReadConfigDword( int absoluteAddress )
		{
			Calls.Add( $"config:{absoluteAddress:x}" );
			return Config.GetValueOrDefault( absoluteAddress );
		}

		public void Call00642ed0( WeatherMonthlyState state, int mode ) => Calls.Add( $"effect:{mode}" );
		public void Call006ea910( int intensity ) => Calls.Add( $"presentation:{intensity}" );
		public void Call00657200( int percentage ) => Calls.Add( $"wind:{percentage}" );
		public void RenderWeatherType( int weatherType ) => Calls.Add( $"render:{weatherType}" );
		public uint ReadMapDimensionDword( int absoluteAddress ) => throw new InvalidOperationException();
		public uint NextParkMapRandom006493e0() => throw new InvalidOperationException();
		public void QueueLightningBolt006edc50( WeatherLightningGeometry geometry, int renderParameter, int enabled ) =>
			throw new InvalidOperationException();
		public void LogLightning004d15a0() => throw new InvalidOperationException();
		public int ReadSoundCategoryHandle( int absoluteAddress )
		{
			Calls.Add( $"category:{absoluteAddress:x}" );
			return 0;
		}

		public void PlaySoundAtPosition00652860(
			int dispatchParameter,
			int categoryHandle,
			int soundId,
			int x,
			int y,
			int z ) =>
			Calls.Add( $"thunder:{dispatchParameter}:{categoryHandle}:{soundId}:{x}:{y}:{z}" );
		public void LogThunder004d15a0() => Calls.Add( "log-thunder" );

		public byte ReadResetFlagAt009d5278()
		{
			Calls.Add( "read-reset" );
			return ResetFlag;
		}

		public void WriteResetFlagAt009d5278( byte value )
		{
			ResetFlag = value;
			Calls.Add( $"write-reset:{value}" );
		}

		public void Call00642a80( WeatherMonthlyState state, WeatherMonthlyDescriptorState descriptor ) =>
			Calls.Add(
				$"apply:{descriptor.MonthIndexAt0014}:{descriptor.WeatherTypeAt0018}:" +
				$"{descriptor.ValueAt001c}:{descriptor.DurationAt0020}:{descriptor.IsPendingAt0024}" );
	}
}
