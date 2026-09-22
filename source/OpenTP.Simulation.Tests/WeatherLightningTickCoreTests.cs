using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherLightningTickCoreTests
{
	[Fact]
	public void InactiveLightningClearsStrikeCountAndStillDecrementsThunderDelay()
	{
		var state = new WeatherMonthlyState
		{
			LightningStrikeCountAt0054 = 8,
			ThunderDelayAt0058 = 2,
		};
		var environment = new CapturedEnvironment();

		WeatherLightningTickCore.Tick( state, environment );

		Assert.Equal( 0, state.LightningStrikeCountAt0054 );
		Assert.Equal( 1, state.ThunderDelayAt0058 );
		Assert.Empty( environment.Calls );
	}

	[Fact]
	public void ThunderDelayReachingZeroPlaysAtSavedPosition()
	{
		var position = new WeatherVector3( 1, 2, 3 );
		var state = new WeatherMonthlyState
		{
			LightningActiveAt004c = 1,
			LightningCountdownAt0050 = 5,
			ThunderDelayAt0058 = 1,
			ThunderPositionAt005c = position,
		};
		var environment = new CapturedEnvironment();
		environment.Values[0x00a0252c] = 2;

		WeatherLightningTickCore.Tick( state, environment );

		Assert.Equal( 3, state.LightningCountdownAt0050 );
		Assert.Equal( 0, state.ThunderDelayAt0058 );
		Assert.Equal(
			new[] { "read:a0252c", "category:ae0118", "thunder:0:0:32:1:2:3", "log-thunder" },
			environment.Calls );
	}

	[Fact]
	public void StrikeWithExpiredThunderSchedulesFromFirstRandomAndCountdownFromSecond()
	{
		var state = new WeatherMonthlyState
		{
			LightningActiveAt004c = 1,
			LightningCountdownAt0050 = 0,
			LightningStrikeCountAt0054 = 2,
			ThunderDelayAt0058 = 0,
		};
		var environment = new CapturedEnvironment( 0, 0, 0, 0, 7, 23 );
		environment.Values[0x00a0252c] = 1;
		environment.Values[0x00a02534] = 99;
		environment.Values[0x00a02538] = 5;
		environment.Values[0x00a0253c] = 4;
		environment.Values[0x00a02530] = 10;
		environment.Dimensions[0x00a2abe4] = 10;
		environment.Dimensions[0x00a2ac44] = 20;

		WeatherLightningTickCore.Tick( state, environment );

		Assert.Equal( 3, state.LightningStrikeCountAt0054 );
		Assert.Equal( 3, state.LightningCountdownAt0050 );
		Assert.Equal( 5, state.ThunderDelayAt0058 );
		Assert.Equal( new WeatherVector3( -50, 300, -50 ), state.ThunderPositionAt005c );
		Assert.Equal(
			new[]
			{
				"read:a0252c", "dimension:a2abe4", "dimension:a2ac44",
				"random:0", "random:0", "random:0", "random:0",
				"read:a02534", "render:99:1", "read:a02538",
				"random:7", "read:a0253c", "log-lightning", "random:23", "read:a02530",
			},
			environment.Calls );
	}

	[Fact]
	public void StrikeWithPendingThunderDoesNotConsumeSchedulingRandom()
	{
		var oldPosition = new WeatherVector3( 9, 8, 7 );
		var state = new WeatherMonthlyState
		{
			LightningActiveAt004c = 1,
			LightningCountdownAt0050 = -1,
			ThunderDelayAt0058 = 1,
			ThunderPositionAt005c = oldPosition,
		};
		var environment = new CapturedEnvironment( 0, 0, 0, 0, 13 );
		environment.Values[0x00a0252c] = 1;
		environment.Values[0x00a02534] = 4;
		environment.Values[0x00a02530] = 10;
		environment.Dimensions[0x00a2abe4] = 10;
		environment.Dimensions[0x00a2ac44] = 20;

		WeatherLightningTickCore.Tick( state, environment );

		Assert.Equal( 3, state.LightningCountdownAt0050 );
		Assert.Equal( 0, state.ThunderDelayAt0058 );
		Assert.Equal( oldPosition, state.ThunderPositionAt005c );
		Assert.Equal( 5, environment.RandomCallCount );
		Assert.Contains( "thunder:0:0:32:9:8:7", environment.Calls );
	}

	private sealed class CapturedEnvironment : IWeatherLightningTickEnvironment
	{
		private readonly Queue<uint> _randomValues;

		public CapturedEnvironment( params uint[] randomValues ) =>
			_randomValues = new Queue<uint>( randomValues );

		public Dictionary<int, int> Values { get; } = [];
		public Dictionary<int, uint> Dimensions { get; } = [];
		public List<string> Calls { get; } = [];
		public int RandomCallCount { get; private set; }

		public int ReadConfigDword( int absoluteAddress )
		{
			Calls.Add( $"read:{absoluteAddress:x}" );
			return Values.GetValueOrDefault( absoluteAddress );
		}

		public uint ReadMapDimensionDword( int absoluteAddress )
		{
			Calls.Add( $"dimension:{absoluteAddress:x}" );
			return Dimensions.GetValueOrDefault( absoluteAddress );
		}

		public void QueueLightningBolt006edc50( WeatherLightningGeometry geometry, int renderParameter, int enabled ) =>
			Calls.Add( $"render:{renderParameter}:{enabled}" );

		public uint NextParkMapRandom006493e0()
		{
			RandomCallCount++;
			uint value = _randomValues.Dequeue();
			Calls.Add( $"random:{value}" );
			return value;
		}

		public void LogLightning004d15a0() => Calls.Add( "log-lightning" );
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
	}
}
