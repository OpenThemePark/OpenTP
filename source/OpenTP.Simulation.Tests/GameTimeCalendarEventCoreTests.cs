using OpenTP.Simulation.Finance;
using OpenTP.Simulation.Timing;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class GameTimeCalendarEventCoreTests
{
	[Fact]
	public void FunnyClockPreservesDivideBeforeFileTimeMultiply()
	{
		Assert.Equal( 0, GameTimeFunnyClockCore.ComputeElapsedFunnySeconds( 1, 3 ) );
		Assert.Equal(
			GameTimeFunnyClockCore.JanuaryFirst2000FileTime,
			GameTimeFunnyClockCore.ComputeFileTime( 1, 3 ) );
	}

	[Fact]
	public void DefaultScaleReachesFirstFebruaryOnParkTurn715()
	{
		Assert.Equal( 3_750, GameTimeFunnyClockCore.ComputeElapsedFunnySeconds( 1 ) );

		ulong fileTime = GameTimeFunnyClockCore.ComputeFileTime( 715 );
		Assert.Equal(
			new DateTime( 2000, 2, 1, 0, 47, 30, DateTimeKind.Utc ),
			DateTime.FromFileTimeUtc( checked((long)fileTime) ) );
	}

	[Fact]
	public void FunnyClockReinterpretsTheZeroExtendedProductAsSignedForDivision()
	{
		Assert.Equal(
			-2_147_483_647,
			GameTimeFunnyClockCore.ComputeElapsedFunnySeconds( uint.MaxValue, uint.MaxValue ) );
	}

	[Fact]
	public void OriginalInitialStatePublishesDayThenYearButNotMonthForJanuary2000()
	{
		var state = new GameTimeCalendarState();
		var environment = new CapturedCalendarEnvironment();

		GameTimeCalendarEventCore.ApplyConvertedCalendar(
			state,
			new GameTimeCalendarFields( 2000, 0, 1 ),
			environment );

		Assert.Equal(
			new[]
			{
				"message:11", "004f82c0", "00622f80",
				"message:13", "0042a340:12", "00621300:0:77", "006231d0",
			},
			environment.Calls );
		Assert.Equal( 0, state.MonthAtLastUpdate );
		Assert.Equal( 1, state.DayAtLastUpdate );
		Assert.Equal( 2000, state.YearAtLastUpdate );
		Assert.Equal( 15_000, state.FunnySecondsPerRealSecond );
	}

	[Fact]
	public void MonthBoundaryPublishesDayBeforeAccountingPeriodAndUsesOneBasedMonth()
	{
		var state = new GameTimeCalendarState
		{
			DayAtLastUpdate = 31,
			MonthAtLastUpdate = 0,
			YearAtLastUpdate = 2000,
		};
		var environment = new CapturedCalendarEnvironment();

		GameTimeCalendarEventCore.ApplyConvertedCalendar(
			state,
			new GameTimeCalendarFields( 2000, 1, 1 ),
			environment );

		Assert.Equal(
			new[]
			{
				"message:11", "004f82c0", "00622f80",
				"message:12", "00563ad0", "0053ec60:2", "0054a730:2", "00582780",
			},
			environment.Calls );
	}

	[Fact]
	public void YearBoundaryClosesAccountingPeriodBeforeResettingYearlyProfit()
	{
		var loans = Enumerable.Range( 0, BankAccountCore.LoanCount )
			.Select( _ => new LoanState() )
			.ToArray();
		var bank = new BankAccountCore( 100, 25, loans ) { BatchBalance = 40 };
		bank.AddIncome( 60 );
		var state = new GameTimeCalendarState
		{
			DayAtLastUpdate = 31,
			MonthAtLastUpdate = 11,
			YearAtLastUpdate = 2000,
		};
		var environment = new FinanceCalendarEnvironment( bank );

		GameTimeCalendarEventCore.ApplyConvertedCalendar(
			state,
			new GameTimeCalendarFields( 2001, 0, 1 ),
			environment );

		Assert.Equal( new[] { 0x0b, 0x0c, 0x0d }, environment.Messages );
		Assert.Equal( 200, bank.Balance );
		Assert.Equal( 0, bank.BatchBalance );
		Assert.Equal( 0, bank.ProfitThisYear );
		Assert.Equal( 2001, state.YearAtLastUpdate );
	}

	[Fact]
	public void UnchangedCalendarMakesNoCalls()
	{
		var state = new GameTimeCalendarState
		{
			DayAtLastUpdate = 12,
			MonthAtLastUpdate = 6,
			YearAtLastUpdate = 2004,
		};
		var environment = new CapturedCalendarEnvironment();

		GameTimeCalendarEventCore.ApplyConvertedCalendar(
			state,
			new GameTimeCalendarFields( 2004, 6, 12 ),
			environment );

		Assert.Empty( environment.Calls );
	}

	private class CapturedCalendarEnvironment : IGameTimeCalendarEnvironment
	{
		public List<string> Calls { get; } = [];

		public virtual void BroadcastMessage( int messageCode ) => Calls.Add( $"message:{messageCode}" );
		public void Call004f82c0() => Calls.Add( "004f82c0" );
		public void Call00622f80() => Calls.Add( "00622f80" );
		public void Call00563ad0() => Calls.Add( "00563ad0" );
		public void Call0053ec60( int oneBasedMonth ) => Calls.Add( $"0053ec60:{oneBasedMonth}" );
		public void Call0054a730( int oneBasedMonth ) => Calls.Add( $"0054a730:{oneBasedMonth}" );
		public void Call00582780() => Calls.Add( "00582780" );
		public int Call0042a340( int value )
		{
			Calls.Add( $"0042a340:{value}" );
			return 77;
		}
		public void Call00621300( int previousAbsoluteYear, int valueFrom0042a340 ) =>
			Calls.Add( $"00621300:{previousAbsoluteYear}:{valueFrom0042a340}" );
		public void Call006231d0() => Calls.Add( "006231d0" );
	}

	private sealed class FinanceCalendarEnvironment : CapturedCalendarEnvironment
	{
		private readonly BankAccountCore _bank;

		public FinanceCalendarEnvironment( BankAccountCore bank ) => _bank = bank;

		public List<int> Messages { get; } = [];

		public override void BroadcastMessage( int messageCode )
		{
			Messages.Add( messageCode );
			if ( messageCode == GameTimeCalendarEventCore.MonthChangedMessage )
				_bank.CloseAccountingPeriod( currentParkTurn: 0 );
			else if ( messageCode == GameTimeCalendarEventCore.YearChangedMessage )
				_bank.ResetYearlyProfit();
		}
	}
}
