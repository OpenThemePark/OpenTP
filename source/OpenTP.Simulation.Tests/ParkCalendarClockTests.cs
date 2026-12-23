using OpenTP.Simulation.Timing;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkCalendarClockTests
{
	private sealed class Recorder( ushort id, List<(ushort Id, int Message, GameTimeCalendarFields Date)> log ) : IParkMessageReceiver
	{
		public ushort EntityId => id;
		public void ReceiveParkMessage( int messageCode, GameTimeCalendarFields date ) => log.Add( (id, messageCode, date) );
	}

	/// <summary>Runs whole turns: eight 31 ms steps each, one frame per turn.</summary>
	private static void RunTurns( ParkCalendarClock clock, int turns )
	{
		for ( int i = 0; i < turns; i++ )
			clock.Advance( 8 * GameLoopFixedStepCore.StepMilliseconds );
	}

	[Fact]
	public void ParkOpensOnJanuaryFirst2000AndOneTurnIsEightSteps()
	{
		var clock = new ParkCalendarClock();
		Assert.Equal( new GameTimeCalendarFields( 2000, 0, 1 ), clock.Date );
		clock.Advance( 8 * 31 - 31 );
		Assert.Equal( 0u, clock.Turn );
		clock.Advance( 31 );
		Assert.Equal( 1u, clock.Turn );
		Assert.Equal( 3750L * GameTimeFunnyClockCore.FileTimeTicksPerSecond, clock.ElapsedTicks );
	}

	[Fact]
	public void SecondDayStartsAtTurnTwentyFour()
	{
		var clock = new ParkCalendarClock();
		RunTurns( clock, 23 );
		Assert.Equal( 1, clock.Date.Day );
		RunTurns( clock, 1 );
		Assert.Equal( 2, clock.Date.Day );
	}

	[Fact]
	public void MonthEndReachesReceiversInEntityOrderAfterTheDayChange()
	{
		var clock = new ParkCalendarClock();
		var log = new List<(ushort Id, int Message, GameTimeCalendarFields Date)>();
		clock.Messages.Register( new Recorder( 40, log ) );
		clock.Messages.Register( new Recorder( 7, log ) );

		// 31 days * 86400 / 3750 = 714.24, so February starts at turn 715.
		RunTurns( clock, 714 );
		Assert.DoesNotContain( log, entry => entry.Message == GameTimeCalendarEventCore.MonthChangedMessage );
		log.Clear();
		RunTurns( clock, 1 );

		var february = new GameTimeCalendarFields( 2000, 1, 1 );
		Assert.Equal( new[]
		{
			((ushort)7, 0x0b, february), ((ushort)40, 0x0b, february),
			((ushort)7, 0x0c, february), ((ushort)40, 0x0c, february),
		}, log );
	}

	[Fact]
	public void CatchUpIsLimitedToThreeTurnsAFrame()
	{
		var clock = new ParkCalendarClock();
		clock.Advance( 60_000 );
		Assert.Equal( 3u, clock.Turn );
	}

	[Fact]
	public void ResetReturnsToTheOpeningDate()
	{
		var clock = new ParkCalendarClock();
		clock.JumpToTurn( 1000 );
		clock.Reset();
		Assert.Equal( 0u, clock.Turn );
		Assert.Equal( new GameTimeCalendarFields( 2000, 0, 1 ), clock.Date );
		RunTurns( clock, 1 );
		Assert.Equal( 1u, clock.Turn );
	}
}
