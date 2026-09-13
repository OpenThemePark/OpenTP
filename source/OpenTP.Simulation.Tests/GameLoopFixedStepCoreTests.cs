using OpenTP.Simulation.Timing;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class GameLoopFixedStepCoreTests
{
	[Fact]
	public void TimeBaseInitializationReadsClockThreeTimesInOriginalOrder()
	{
		var state = new GameLoopFixedStepState
		{
			SimulationTickCount = 99,
			ValueB8b4a0 = 88,
		};
		var clockValues = new Queue<int>( new[] { 100, 101, 102 } );

		GameLoopFixedStepCore.InitializeTimeBases( state, () => clockValues.Dequeue() );

		Assert.Equal( 100, state.LastProcessedTime );
		Assert.Equal( 101, state.LastTwoTickTime );
		Assert.Equal( 102, state.LastEightTickTime );
		Assert.Equal( 0, state.SimulationTickCount );
		Assert.Equal( 0, state.ValueB8b4a0 );
		Assert.Empty( clockValues );
	}

	[Fact]
	public void CatchUpUsesStrictSignedBoundaryAndThirtyOneMillisecondStep()
	{
		var state = new GameLoopFixedStepState();
		var environment = new CapturedEnvironment();

		GameLoopFixedStepCore.RunCatchUp( state, currentTime: 1, environment );

		Assert.Equal( 1, state.CurrentTime );
		Assert.Equal( 31, state.LastProcessedTime );
		Assert.Equal( 1, state.SimulationTickCount );
		Assert.Equal( new[] { "006598b0", "00696770", "006a6cf0" }, environment.Calls );

		environment.Calls.Clear();
		GameLoopFixedStepCore.RunCatchUp( state, currentTime: 31, environment );
		Assert.Empty( environment.Calls );
		Assert.Equal( 1, state.SimulationTickCount );
	}

	[Fact]
	public void EighthTickMatches006a5082Through006a50e5CallOrder()
	{
		var state = new GameLoopFixedStepState { SimulationTickCount = 7 };
		var environment = new CapturedEnvironment();

		GameLoopFixedStepCore.RunCatchUp( state, currentTime: 1, environment );

		Assert.Equal( new[]
		{
			"006598b0", "00696770", "006a6cf0",
			"006b25f0", "004e3a70", "00649450", "006b0d50",
		}, environment.Calls );
		Assert.Equal( 31, state.LastTwoTickTime );
		Assert.Equal( 31, state.LastEightTickTime );
		Assert.Equal( 1, state.FrameWorkBudget );
	}

	[Fact]
	public void ClosedSimulationGateStillAdvancesTimeAndTickCounter()
	{
		var state = new GameLoopFixedStepState
		{
			SimulationTickCount = 7,
			LastTwoTickTime = 100,
			LastEightTickTime = 200,
		};
		var environment = new CapturedEnvironment
		{
			GameStateFlags = 0,
			SimulationControlFlags = 1,
		};

		GameLoopFixedStepCore.RunCatchUp( state, currentTime: 1, environment );

		Assert.Equal( 31, state.LastProcessedTime );
		Assert.Equal( 8, state.SimulationTickCount );
		Assert.Equal( 100, state.LastTwoTickTime );
		Assert.Equal( 200, state.LastEightTickTime );
		Assert.Empty( environment.Calls );
	}

	[Fact]
	public void BacklogClampAndUnsignedFrameBudgetMatchOriginalLoop()
	{
		var state = new GameLoopFixedStepState();
		var environment = new CapturedEnvironment();

		GameLoopFixedStepCore.RunCatchUp( state, currentTime: 5_000, environment );

		Assert.Equal( 5_015, state.LastProcessedTime );
		Assert.Equal( 65, state.SimulationTickCount );
		Assert.Equal( 3, state.FrameWorkBudget );
		Assert.Equal( 4_984, state.LastTwoTickTime );
		Assert.Equal( 4_984, state.LastEightTickTime );
		Assert.Equal( 24, environment.Calls.Count(call => call == "006598b0") );
		Assert.Equal( 24, environment.Calls.Count(call => call == "00696770") );
		Assert.Equal( 24, environment.Calls.Count(call => call == "006a6cf0") );
		Assert.Equal( 12, environment.Calls.Count(call => call == "006b25f0") );
		Assert.Equal( 12, environment.Calls.Count(call => call == "004e3a70") );
		Assert.Equal( 3, environment.Calls.Count(call => call == "00649450") );
		Assert.Equal( 8, environment.Calls.Count(call => call == "006b0d50") );
	}

	[Fact]
	public void NegativeBudgetUsesOriginalUnsignedComparison()
	{
		var state = new GameLoopFixedStepState
		{
			SimulationTickCount = 7,
			FrameWorkBudget = -1,
		};
		var environment = new CapturedEnvironment();

		GameLoopFixedStepCore.RunCatchUp( state, currentTime: 1, environment );

		Assert.Equal( new[] { "006b0d50" }, environment.Calls );
		Assert.Equal( 31, state.LastTwoTickTime );
		Assert.Equal( 31, state.LastEightTickTime );
		Assert.Equal( -1, state.FrameWorkBudget );
	}

	[Fact]
	public void FrameBudgetResetRemainsAtItsOriginalLaterCallSite()
	{
		var state = new GameLoopFixedStepState { FrameWorkBudget = 3 };

		GameLoopFixedStepCore.ResetFrameWorkBudget( state );

		Assert.Equal( 0, state.FrameWorkBudget );
	}

	[Fact]
	public void TimingSaveStateMatches006a2160RecordOrderAndRelativeCopies()
	{
		var state = new GameLoopFixedStepState
		{
			CurrentTime = 1_000,
			LastProcessedTime = 990,
			LastTwoTickTime = 980,
			LastEightTickTime = 970,
			SimulationTickCount = 123,
			ValueB8b4a0 = 456,
		};

		var saved = GameLoopFixedStepCore.CaptureTimingSaveState(
			state, reservedUninitializedValue: unchecked((int)0xdeadbeef) );

		Assert.Equal( new GameLoopTimingSaveState(
			990, 980, 970, 123, 456, unchecked((int)0xdeadbeef), -10, -20, -30 ), saved );
	}

	[Fact]
	public void CompletedTimingLoadRebasesRelativeCopiesLike006a2524Through006a254a()
	{
		var state = new GameLoopFixedStepState { CurrentTime = 50_000 };
		var saved = new GameLoopTimingSaveState(
			AbsoluteLastProcessedTime: 1,
			AbsoluteLastTwoTickTime: 2,
			AbsoluteLastEightTickTime: 3,
			SimulationTickCount: 123,
			ValueB8b4a0: 456,
			ReservedUninitializedValue: 789,
			RelativeLastProcessedTime: -10,
			RelativeLastTwoTickTime: -20,
			RelativeLastEightTickTime: -30 );

		GameLoopFixedStepCore.RestoreCompletedTimingSaveState( state, saved );

		Assert.Equal( 49_990, state.LastProcessedTime );
		Assert.Equal( 49_980, state.LastTwoTickTime );
		Assert.Equal( 49_970, state.LastEightTickTime );
		Assert.Equal( 123, state.SimulationTickCount );
		Assert.Equal( 456, state.ValueB8b4a0 );
	}

	private sealed class CapturedEnvironment : IGameLoopFixedStepEnvironment
	{
		public byte GameStateFlags { get; set; }
		public byte SimulationControlFlags { get; set; }
		public List<string> Calls { get; } = new();

		public void SfxAnimationTick006598b0() => Calls.Add( "006598b0" );
		public void PeepCollisionTick00696770() => Calls.Add( "00696770" );
		public void RideSimulationTick006a6cf0() => Calls.Add( "006a6cf0" );
		public void PeepGroupMovementTick006b25f0() => Calls.Add( "006b25f0" );
		public void AnimationSchedulerTick004e3a70() => Calls.Add( "004e3a70" );
		public void PersonSimulationTick00649450() => Calls.Add( "00649450" );
		public void EveryEightTicks006b0d50() => Calls.Add( "006b0d50" );
	}
}
