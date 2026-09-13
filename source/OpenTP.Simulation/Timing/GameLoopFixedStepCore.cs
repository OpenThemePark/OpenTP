namespace OpenTP.Simulation.Timing;

/// <summary>
/// Mutable globals consumed by the fixed-step block of GameLoop_Update
/// (Game.exe:006a501c-006a50fb). Values intentionally remain signed 32-bit
/// integers because the original uses signed comparisons and wrapping adds.
/// </summary>
public sealed class GameLoopFixedStepState
{
	public int CurrentTime { get; set; }
	public int LastProcessedTime { get; set; }
	public int SimulationTickCount { get; set; }
	public int LastTwoTickTime { get; set; }
	public int LastEightTickTime { get; set; }
	public int ValueB8b4a0 { get; set; }
	public int FrameWorkBudget { get; set; }
}

/// <summary>
/// Nine consecutive 32-bit records written by Game.exe:006a2160. The sixth
/// record comes from an uninitialized stack slot in the original executable;
/// callers must provide it explicitly rather than having OpenTPI invent data.
/// </summary>
public readonly record struct GameLoopTimingSaveState(
	int AbsoluteLastProcessedTime,
	int AbsoluteLastTwoTickTime,
	int AbsoluteLastEightTickTime,
	int SimulationTickCount,
	int ValueB8b4a0,
	int ReservedUninitializedValue,
	int RelativeLastProcessedTime,
	int RelativeLastTwoTickTime,
	int RelativeLastEightTickTime );

/// <summary>
/// External globals and calls used by the fixed-step block. The two flag
/// properties are read again for every caught-up step, matching Game.exe.
/// </summary>
public interface IGameLoopFixedStepEnvironment
{
	byte GameStateFlags { get; }
	byte SimulationControlFlags { get; }

	void SfxAnimationTick006598b0();
	void PeepCollisionTick00696770();
	void RideSimulationTick006a6cf0();
	void PeepGroupMovementTick006b25f0();
	void AnimationSchedulerTick004e3a70();
	void PersonSimulationTick00649450();
	void EveryEightTicks006b0d50();
}

/// <summary>
/// Exact scheduling/control-flow port of the fixed-step section in
/// GameLoop_Update. Gameplay callbacks are deliberately external until their
/// bodies and shared state have independently proven ports.
/// </summary>
public static class GameLoopFixedStepCore
{
	public const int StepMilliseconds = 0x1f;
	public const int MaximumCatchUpMilliseconds = 0x7d0;
	public const int MaximumEightTickUpdatesPerFrame = 3;

	/// <summary>
	/// Exact time-base initialization used at 006a37cf-006a3804 and
	/// 006a43f3-006a442d. The original reads the clock three separate times.
	/// </summary>
	public static void InitializeTimeBases(
		GameLoopFixedStepState state,
		Func<int> readCurrentTime )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( readCurrentTime );

		state.LastProcessedTime = readCurrentTime();
		state.LastTwoTickTime = readCurrentTime();
		state.LastEightTickTime = readCurrentTime();
		state.SimulationTickCount = 0;
		state.ValueB8b4a0 = 0;
	}

	/// <summary>
	/// Runs Game.exe:006a501c-006a50fb. This does not clear FrameWorkBudget:
	/// the original reset happens later in the frame at 006a574e.
	/// </summary>
	public static void RunCatchUp(
		GameLoopFixedStepState state,
		int currentTime,
		IGameLoopFixedStepEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		state.CurrentTime = currentTime;
		int elapsed = unchecked(state.CurrentTime - state.LastProcessedTime);
		if ( elapsed > MaximumCatchUpMilliseconds )
			state.LastProcessedTime = unchecked(state.CurrentTime - MaximumCatchUpMilliseconds);

		if ( state.LastProcessedTime >= state.CurrentTime )
			return;

		do
		{
			state.LastProcessedTime = unchecked(state.LastProcessedTime + StepMilliseconds);
			state.SimulationTickCount = unchecked(state.SimulationTickCount + 1);

			bool simulationEnabled = (environment.GameStateFlags & 8) != 0 ||
				(environment.SimulationControlFlags & 1) == 0;
			if ( simulationEnabled )
			{
				if ( unchecked((uint)state.FrameWorkBudget) < MaximumEightTickUpdatesPerFrame )
				{
					environment.SfxAnimationTick006598b0();
					environment.PeepCollisionTick00696770();
					environment.RideSimulationTick006a6cf0();
				}

				if ( (state.SimulationTickCount & 1) == 0 )
				{
					state.LastTwoTickTime = state.LastProcessedTime;
					if ( unchecked((uint)state.FrameWorkBudget) < MaximumEightTickUpdatesPerFrame )
					{
						environment.PeepGroupMovementTick006b25f0();
						environment.AnimationSchedulerTick004e3a70();
					}
				}

				if ( (state.SimulationTickCount & 7) == 0 )
				{
					state.LastEightTickTime = state.LastProcessedTime;
					if ( unchecked((uint)state.FrameWorkBudget) < MaximumEightTickUpdatesPerFrame )
					{
						state.FrameWorkBudget = unchecked(state.FrameWorkBudget + 1);
						environment.PersonSimulationTick00649450();
					}
					environment.EveryEightTicks006b0d50();
				}
			}
		} while ( state.LastProcessedTime < state.CurrentTime );
	}

	/// <summary>Port of the later per-frame reset at Game.exe:006a574e.</summary>
	public static void ResetFrameWorkBudget( GameLoopFixedStepState state )
	{
		ArgumentNullException.ThrowIfNull( state );
		state.FrameWorkBudget = 0;
	}

	/// <summary>
	/// Captures the value order written by 006a2160. Both absolute timestamps
	/// and current-time-relative copies are present in the original stream.
	/// </summary>
	public static GameLoopTimingSaveState CaptureTimingSaveState(
		GameLoopFixedStepState state,
		int reservedUninitializedValue )
	{
		ArgumentNullException.ThrowIfNull( state );
		int currentTime = state.CurrentTime;

		return new GameLoopTimingSaveState(
			state.LastProcessedTime,
			state.LastTwoTickTime,
			state.LastEightTickTime,
			state.SimulationTickCount,
			state.ValueB8b4a0,
			reservedUninitializedValue,
			unchecked(state.LastProcessedTime - currentTime),
			unchecked(state.LastTwoTickTime - currentTime),
			unchecked(state.LastEightTickTime - currentTime) );
	}

	/// <summary>
	/// Applies a completely read nine-record block as 006a2390 does. The final
	/// three records rebase the timestamps on the current process clock and
	/// therefore replace the absolute values read earlier in the function.
	/// </summary>
	public static void RestoreCompletedTimingSaveState(
		GameLoopFixedStepState state,
		GameLoopTimingSaveState saved )
	{
		ArgumentNullException.ThrowIfNull( state );
		int currentTime = state.CurrentTime;

		state.LastProcessedTime = saved.AbsoluteLastProcessedTime;
		state.LastTwoTickTime = saved.AbsoluteLastTwoTickTime;
		state.LastEightTickTime = saved.AbsoluteLastEightTickTime;
		state.SimulationTickCount = saved.SimulationTickCount;
		state.ValueB8b4a0 = saved.ValueB8b4a0;
		_ = saved.ReservedUninitializedValue;
		state.LastProcessedTime = unchecked(currentTime + saved.RelativeLastProcessedTime);
		state.LastTwoTickTime = unchecked(currentTime + saved.RelativeLastTwoTickTime);
		state.LastEightTickTime = unchecked(currentTime + saved.RelativeLastEightTickTime);
	}
}
