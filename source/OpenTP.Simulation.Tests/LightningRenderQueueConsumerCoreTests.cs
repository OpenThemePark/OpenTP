using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class LightningRenderQueueConsumerCoreTests
{
	[Fact]
	public void ExpiredEntrySwapsLastActiveEntryAndDoesNotProcessReplacementTwice()
	{
		var state = new LightningRenderQueueState { CountAt3308 = 3, FrameDeltaMillisecondsAt9d9c = 3 };
		state.Entries[0].LifetimeMillisecondsAt0024 = 1;
		state.Entries[1].LifetimeMillisecondsAt0024 = 10;
		state.Entries[1].VisualSeedAt002c = 17;
		state.Entries[2].LifetimeMillisecondsAt0024 = 10;
		state.Entries[2].VisualSeedAt002c = 23;
		var environment = new CapturedEnvironment();

		int result = LightningRenderQueueConsumerCore.Tick( state, environment );

		Assert.Equal( 1, result );
		Assert.Equal( 2, state.CountAt3308 );
		Assert.Equal( 7, state.Entries[0].LifetimeMillisecondsAt0024 );
		Assert.Equal( 23u, state.Entries[0].VisualSeedAt002c );
		Assert.Equal( 2, environment.RenderedSegments.Count );
	}

	[Fact]
	public void ActiveSeededEntryWritesVisualTemporariesBeforeCallingRendererBoundary()
	{
		var state = new LightningRenderQueueState { CountAt3308 = 1, FrameDeltaMillisecondsAt9d9c = 1 };
		state.Entries[0].StartAt0000 = new WeatherVector3( 1, 2, 3 );
		state.Entries[0].EndAt000c = new WeatherVector3( 4, 5, 6 );
		state.Entries[0].LifetimeMillisecondsAt0024 = 451;
		state.Entries[0].VisualSeedAt002c = 0x1234;
		var environment = new CapturedEnvironment { CtrRand = 7 };

		int result = LightningRenderQueueConsumerCore.Tick( state, environment );

		Assert.Equal( 1, result );
		Assert.Equal( 0, state.CurrentQueueIndexAt9da0 );
		Assert.Equal( 0x1234u, state.VisualSeedAtA198 );
		Assert.Equal( 4, state.VisualModeAtA1a0 );
		Assert.Equal( unchecked((int)0xff070706u), state.VisualColorAtA19c );
		Assert.Equal( [
			(new WeatherVector3( 4, 5, 6 ), new WeatherVector3( 1, 2, 3 )),
		], environment.RenderedSegments );
	}

	[Fact]
	public void RendererPreparationFailureReturnsWithoutMutatingQueue()
	{
		var state = new LightningRenderQueueState
		{
			CountAt3308 = 1,
			FrameDeltaMillisecondsAt9d9c = 3,
			RendererInitializationFlagAt0004 = 1,
		};
		state.Entries[0].LifetimeMillisecondsAt0024 = 10;
		var environment = new CapturedEnvironment { PrepareResult = false };

		int result = LightningRenderQueueConsumerCore.Tick( state, environment );

		Assert.Equal( 0, result );
		Assert.Equal( 10, state.Entries[0].LifetimeMillisecondsAt0024 );
		Assert.Empty( environment.RenderedSegments );
	}

	[Fact]
	public void RendererBoundaryFailureKeepsEarlierMutationsAndReturnsZero()
	{
		var state = new LightningRenderQueueState { CountAt3308 = 1, FrameDeltaMillisecondsAt9d9c = 3 };
		state.Entries[0].LifetimeMillisecondsAt0024 = 10;
		var environment = new CapturedEnvironment { Timestamp = 0x55u, RenderResult = false };

		int result = LightningRenderQueueConsumerCore.Tick( state, environment );

		Assert.Equal( 0, result );
		Assert.Equal( 7, state.Entries[0].LifetimeMillisecondsAt0024 );
		Assert.Equal( 0x55u, state.VisualSeedAtA198 );
		Assert.Equal( -1, state.VisualColorAtA19c );
		Assert.Equal( 0, state.VisualModeAtA1a0 );
		Assert.Single( environment.RenderedSegments );
	}

	private sealed class CapturedEnvironment : ILightningRenderQueueConsumerEnvironment
	{
		public uint CtrRand { get; init; }
		public uint Timestamp { get; init; }
		public bool PrepareResult { get; init; } = true;
		public bool RenderResult { get; init; } = true;
		public List<(WeatherVector3 End, WeatherVector3 Start)> RenderedSegments { get; } = [];

		public bool PrepareRenderer006ec3a0() => PrepareResult;
		public uint ReadTimestampCounterLow007070a0() => Timestamp;
		public uint NextCrtRand00870d38() => CtrRand;
		public int ConvertVisualBrightnessAdjustmentWithX87( int signedLifetimeRemainder, bool highRange ) => 0;
		public bool RenderLightningSegment006ec260( WeatherVector3 end, WeatherVector3 start )
		{
			RenderedSegments.Add( (end, start) );
			return RenderResult;
		}
	}
}
