namespace OpenTP.Simulation.Timing;

/// <summary>
/// Persistent fields initialized by GameTime_Construct (Game.exe:00607e90)
/// and serialized by GameTime_SaveLoad (00607f70).
/// </summary>
public sealed class GameTimeCalendarState
{
	public int MonthAtLastUpdate { get; set; }
	public int DayAtLastUpdate { get; set; } = -1;
	public int YearAtLastUpdate { get; set; }
	public int FunnySecondsPerRealSecond { get; set; } =
		unchecked((int)GameTimeFunnyClockCore.DefaultFunnySecondsPerRealSecond);
}

/// <summary>
/// Calendar fields produced by the FILETIME conversion in
/// GameTime_UpdateCalendar (Game.exe:006083d0). Month is deliberately
/// zero-based: the executable decrements SYSTEMTIME.wMonth before comparing
/// and publishing it through its calendar globals.
/// </summary>
public readonly record struct GameTimeCalendarFields(
	int AbsoluteYear,
	int ZeroBasedMonth,
	int Day );

/// <summary>
/// Calls made by the three transition branches of GameTime_UpdateCalendar.
/// Address-bearing names are retained where the callee semantics are not yet
/// fully typed; this prevents the port from assigning invented behavior.
/// </summary>
public interface IGameTimeCalendarEnvironment
{
	void BroadcastMessage( int messageCode );

	void Call004f82c0();
	void Call00622f80();

	void Call00563ad0();
	void Call0053ec60( int oneBasedMonth );
	void Call0054a730( int oneBasedMonth );
	void Call00582780();

	int Call0042a340( int value );
	void Call00621300( int previousAbsoluteYear, int valueFrom0042a340 );
	void Call006231d0();
}

/// <summary>
/// Exact transition comparison, event, side-effect, and state-write order from
/// GameTime_UpdateCalendar (Game.exe:00608490-00608707). The preceding
/// FILETIME arithmetic remains outside this core until its failure behavior is
/// represented without guessing about uninitialized stack values.
/// </summary>
public static class GameTimeCalendarEventCore
{
	public const int DayChangedMessage = 0x0b;
	public const int MonthChangedMessage = 0x0c;
	public const int YearChangedMessage = 0x0d;

	public static void ApplyConvertedCalendar(
		GameTimeCalendarState state,
		GameTimeCalendarFields current,
		IGameTimeCalendarEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		if ( current.Day != state.DayAtLastUpdate )
		{
			environment.BroadcastMessage( DayChangedMessage );
			environment.Call004f82c0();
			environment.Call00622f80();
		}

		if ( current.ZeroBasedMonth != state.MonthAtLastUpdate )
		{
			environment.BroadcastMessage( MonthChangedMessage );
			environment.Call00563ad0();
			int oneBasedMonth = unchecked(current.ZeroBasedMonth + 1);
			environment.Call0053ec60( oneBasedMonth );
			environment.Call0054a730( oneBasedMonth );
			environment.Call00582780();
		}

		if ( current.AbsoluteYear != state.YearAtLastUpdate )
		{
			environment.BroadcastMessage( YearChangedMessage );
			int value = environment.Call0042a340( 0x0c );
			environment.Call00621300( state.YearAtLastUpdate, value );
			environment.Call006231d0();
		}

		state.MonthAtLastUpdate = current.ZeroBasedMonth;
		state.YearAtLastUpdate = current.AbsoluteYear;
		state.DayAtLastUpdate = current.Day;
	}
}
