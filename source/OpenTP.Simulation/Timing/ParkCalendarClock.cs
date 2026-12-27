namespace OpenTP.Simulation.Timing;

/// <summary>
/// The park turn counter and calendar, driven by the fixed step of GameLoop_Update
/// (Game.exe:006a4fd0). Each eighth 31 ms step runs Person_SimulationTick (00649450), which
/// advances the turn and ends with GameTime_UpdateCalendar (006083d0) through 005d65e0.
/// </summary>
public sealed class ParkCalendarClock : IGameLoopFixedStepEnvironment, IGameTimeCalendarEnvironment
{
	private readonly GameLoopFixedStepState _steps = new();
	private int _rideScriptCounter;
	private GameTimeCalendarState _calendar = new();
	private double _elapsedMilliseconds;
	private GameTimeCalendarFields _date = DateAt( 0 );

	/// <summary>ParkMap turn counter, +0x1eab40.</summary>
	public uint Turn { get; private set; }

	/// <summary>Calendar date of the last processed turn.</summary>
	public GameTimeCalendarFields Date => _date;

	public ParkMessageBus Messages { get; } = new();

	/// <summary>Runs once per turn, before the calendar, like the entity and staff pool updates.</summary>
	public event Action? TurnAdvanced;

	// GameLoop_Update, 006a5050..006a50fb. Both callbacks obey the existing
	// frame budget. The second runs on even simulation ticks, before visitors.
	public event Action<int>? RideScriptTick;
	public event Action? FlyingRideTick;

	/// <summary>Funny time elapsed since the park opened, in FILETIME units (100 ns).</summary>
	public long ElapsedTicks => unchecked(
		GameTimeFunnyClockCore.ComputeElapsedFunnySeconds( Turn, FunnySecondsPerRealSecond ) *
		GameTimeFunnyClockCore.FileTimeTicksPerSecond);

	private uint FunnySecondsPerRealSecond => unchecked((uint)_calendar.FunnySecondsPerRealSecond);

	public void Reset()
	{
		_calendar = new GameTimeCalendarState();
		_elapsedMilliseconds = 0;
		_steps.CurrentTime = 0;
		_steps.LastProcessedTime = 0;
		_steps.SimulationTickCount = 0;
		_rideScriptCounter = 0;
		_steps.LastTwoTickTime = 0;
		_steps.LastEightTickTime = 0;
		_steps.FrameWorkBudget = 0;
		Turn = 0;
		_date = DateAt( 0 );
	}

	/// <summary>One frame: <paramref name="scaledMilliseconds"/> is the game clock time since the last one.</summary>
	public void Advance( double scaledMilliseconds )
	{
		if ( scaledMilliseconds > 0 )
			_elapsedMilliseconds += scaledMilliseconds;
		GameLoopFixedStepCore.ResetFrameWorkBudget( _steps );
		GameLoopFixedStepCore.RunCatchUp( _steps, unchecked((int)(long)_elapsedMilliseconds), this );
	}

	// OpenTP keeps the fractional millisecond in addition to the native
	// relative timestamps (006a2160 and 006a2390). No native stack padding is read.
	public sealed record Phase( double Milliseconds, GameLoopTimingSaveState Timing )
	{
		// 00b8c5bc advances only on dispatched script ticks, unlike SimulationTickCount.
		// Old saves predate any active TOUR scheduler and start it at zero.
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		public int RideScriptCounter { get; init; }
	}
	public int CurrentMilliseconds => unchecked((int)(long)_elapsedMilliseconds);
	// 006a528c..006a52ac. Elapsed time since the last even movement tick.
	public int FlightElapsedMilliseconds => unchecked(CurrentMilliseconds - _steps.LastTwoTickTime);
	public Phase CapturePhase() => new( _elapsedMilliseconds, GameLoopFixedStepCore.CaptureTimingSaveState( _steps, 0 ) )
		{ RideScriptCounter = _rideScriptCounter };

	public void RestorePhase( Phase phase )
	{
		_elapsedMilliseconds = phase.Milliseconds;
		_rideScriptCounter = phase.RideScriptCounter;
		_steps.CurrentTime = CurrentMilliseconds;
		GameLoopFixedStepCore.RestoreCompletedTimingSaveState( _steps, phase.Timing );
	}

	/// <summary>Moves the turn counter directly, then publishes the calendar changes.</summary>
	public void JumpToTurn( uint turn )
	{
		Turn = turn;
		UpdateCalendar();
	}

	/// <summary>Moves to a saved turn without replaying the calendar messages the park already had.</summary>
	public void Restore( uint turn )
	{
		_restoring = true;
		JumpToTurn( turn );
		_restoring = false;
	}

	private bool _restoring;

	private void UpdateCalendar()
	{
		_date = DateAt( Turn, FunnySecondsPerRealSecond );
		GameTimeCalendarEventCore.ApplyConvertedCalendar( _calendar, _date, this );
	}

	private static GameTimeCalendarFields DateAt( uint turn,
		uint funnySecondsPerRealSecond = GameTimeFunnyClockCore.DefaultFunnySecondsPerRealSecond )
	{
		var date = DateTime.FromFileTimeUtc( checked((long)GameTimeFunnyClockCore.ComputeFileTime( turn, funnySecondsPerRealSecond )) );
		return new GameTimeCalendarFields( date.Year, date.Month - 1, date.Day );
	}

	byte IGameLoopFixedStepEnvironment.GameStateFlags => 0;
	byte IGameLoopFixedStepEnvironment.SimulationControlFlags => 0;

	void IGameLoopFixedStepEnvironment.PersonSimulationTick00649450()
	{
		Turn = unchecked(Turn + 1);
		TurnAdvanced?.Invoke();
		UpdateCalendar();
	}

	// The other step callbacks belong to animation, ride and peep systems that keep their own timing.
	void IGameLoopFixedStepEnvironment.SfxAnimationTick006598b0() { }
	void IGameLoopFixedStepEnvironment.PeepCollisionTick00696770() { }
	void IGameLoopFixedStepEnvironment.RideSimulationTick006a6cf0()
	{
		// 006a6cf0..006a6d16. No active script registry means no increment.
		if ( RideScriptTick is not { } dispatch ) return;
		_rideScriptCounter = unchecked(_rideScriptCounter + 1);
		dispatch( _rideScriptCounter );
	}
	void IGameLoopFixedStepEnvironment.PeepGroupMovementTick006b25f0() => FlyingRideTick?.Invoke();
	void IGameLoopFixedStepEnvironment.AnimationSchedulerTick004e3a70() { }
	void IGameLoopFixedStepEnvironment.EveryEightTicks006b0d50() { }

	void IGameTimeCalendarEnvironment.BroadcastMessage( int messageCode )
	{
		if ( !_restoring )
			Messages.Broadcast( messageCode, _date );
	}

	// Spam mail, the open loan panel and the shares game are not implemented.
	void IGameTimeCalendarEnvironment.Call004f82c0() { }
	void IGameTimeCalendarEnvironment.Call00622f80() { }
	void IGameTimeCalendarEnvironment.Call00563ad0() { }
	void IGameTimeCalendarEnvironment.Call0053ec60( int oneBasedMonth ) { }
	void IGameTimeCalendarEnvironment.Call0054a730( int oneBasedMonth ) { }
	void IGameTimeCalendarEnvironment.Call00582780() { }
	int IGameTimeCalendarEnvironment.Call0042a340( int value ) => 0;
	void IGameTimeCalendarEnvironment.Call00621300( int previousAbsoluteYear, int valueFrom0042a340 ) { }
	void IGameTimeCalendarEnvironment.Call006231d0() { }
}
