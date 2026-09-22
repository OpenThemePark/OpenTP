using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class LightningRenderQueueCoreTests
{
	[Fact]
	public void EnqueuesRawEndpointsLifetimeOddTimestampSeedAndNormalizedStartMinusEnd()
	{
		var state = new LightningRenderQueueState();
		var environment = new CapturedEnvironment( 0x12345678u );
		var geometry = new WeatherLightningGeometry(
			new WeatherVector3( 3.0f, 4.0f, 0.0f ),
			new WeatherVector3( 0.0f, 0.0f, 0.0f ) );

		int result = LightningRenderQueueCore.Enqueue( state, geometry, 500, 1, environment );

		Assert.Equal( 1, result );
		Assert.Equal( 1, state.CountAt3308 );
		LightningRenderQueueEntry entry = state.Entries[0];
		Assert.Equal( geometry.First, entry.StartAt0000 );
		Assert.Equal( geometry.Second, entry.EndAt000c );
		Assert.Equal( new WeatherVector3( 0.6f, 0.8f, 0.0f ), entry.DirectionAt0018 );
		Assert.Equal( 500, entry.LifetimeMillisecondsAt0024 );
		Assert.Equal( 0x12345679u, entry.VisualSeedAt002c );
		Assert.Equal( 1, environment.CallCount );
	}

	[Fact]
	public void ZeroSeedFlagStoresZeroWithoutReadingTimestampCounter()
	{
		var state = new LightningRenderQueueState();
		var environment = new CapturedEnvironment( uint.MaxValue );
		var geometry = new WeatherLightningGeometry(
			new WeatherVector3( 1.0f, 2.0f, 3.0f ),
			new WeatherVector3( 1.0f, 2.0f, 3.0f ) );

		LightningRenderQueueCore.Enqueue( state, geometry, -7, 0, environment );

		LightningRenderQueueEntry entry = state.Entries[0];
		Assert.Equal( new WeatherVector3( 0.0f, 0.0f, 0.0f ), entry.DirectionAt0018 );
		Assert.Equal( -7, entry.LifetimeMillisecondsAt0024 );
		Assert.Equal( 0u, entry.VisualSeedAt002c );
		Assert.Equal( 0, environment.CallCount );
	}

	[Fact]
	public void AnyNonzeroSeedFlagCallsTimestampAndOnlyForcesLowBit()
	{
		var state = new LightningRenderQueueState();
		var environment = new CapturedEnvironment( 0xfffffffeu );

		LightningRenderQueueCore.Enqueue( state, default, 1, -1, environment );

		Assert.Equal( uint.MaxValue, state.Entries[0].VisualSeedAt002c );
		Assert.Equal( 1, environment.CallCount );
	}

	[Fact]
	public void FullQueueReturnsSuccessWithoutReadingTimestampOrMutatingEntries()
	{
		var state = new LightningRenderQueueState
		{
			CountAt3308 = LightningRenderQueueState.Capacity,
		};
		state.Entries[15].LifetimeMillisecondsAt0024 = 77;
		var environment = new CapturedEnvironment( 3u );

		int result = LightningRenderQueueCore.Enqueue(
			state,
			new WeatherLightningGeometry(
				new WeatherVector3( 1, 2, 3 ),
				new WeatherVector3( 4, 5, 6 ) ),
			99,
			1,
			environment );

		Assert.Equal( 1, result );
		Assert.Equal( LightningRenderQueueState.Capacity, state.CountAt3308 );
		Assert.Equal( 77, state.Entries[15].LifetimeMillisecondsAt0024 );
		Assert.Equal( 0, environment.CallCount );
	}

	[Fact]
	public void AppendsAtCountAndLeavesUnwrittenDwordUntouched()
	{
		var state = new LightningRenderQueueState { CountAt3308 = 1 };
		state.Entries[1].UnwrittenAt0028 = unchecked((int)0xdeadbeefu);
		var environment = new CapturedEnvironment( 2u );

		LightningRenderQueueCore.Enqueue( state, default, 10, 1, environment );

		Assert.Equal( 2, state.CountAt3308 );
		Assert.Equal( unchecked((int)0xdeadbeefu), state.Entries[1].UnwrittenAt0028 );
		Assert.Equal( 3u, state.Entries[1].VisualSeedAt002c );
	}

	private sealed class CapturedEnvironment : ILightningRenderQueueEnvironment
	{
		private readonly uint _timestamp;

		public CapturedEnvironment( uint timestamp ) => _timestamp = timestamp;

		public int CallCount { get; private set; }

		public uint ReadTimestampCounterLow007070a0()
		{
			CallCount++;
			return _timestamp;
		}
	}
}
