using OpenTP.Simulation.Statistics;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkStatisticsMonthlyCoreTests
{
	[Fact]
	public void MonthEventRollsFieldsAndCallsProducersInExecutableOrder()
	{
		var statistics = CreatePopulatedState();
		var environment = new CapturedEnvironment( statistics );

		ParkStatisticsMonthlyCore.ProcessMonthChanged( statistics, environment );

		Assert.Equal(
			new[]
			{
				"00622490", "balance", "005b0210:0", "005b02e0:0",
				"005af940:0", "005affb0:301:302:999", "ftol:20:0:0:0", "005b81f0",
			},
			environment.Calls );

		AssertLatest( statistics.HistoryAt1f5b8, 11 );
		AssertLatest( statistics.HistoryAt1f118, 22 );
		AssertRolledAndCleared( statistics.HistoryAt1f808, 101 );
		AssertRolledAndCleared( statistics.HistoryAt1fa58, 102 );
		AssertRolledAndCleared( statistics.HistoryAt20f28, 111 );
		AssertRolledAndCleared( statistics.HistoryAt21868, 112 );
		AssertLatest( statistics.HistoryAt21178, 33 );
		AssertLatest( statistics.HistoryAt213c8, 303 );
		AssertLatest( statistics.HistoryAt21618, 44 );
		Assert.Equal( 55.5f, statistics.HistoryAt21ab8.Data[0] );
		AssertLatest( statistics.HistoryAt1f368, 66 );
		AssertLatest( statistics.HistoryAt21d08, 20 );
		AssertLatest( statistics.HistoryAt21f58, 77 );
		Assert.Equal( 0, statistics.CounterAt22824 );
		Assert.Equal( 0, statistics.CounterAt22828 );
		Assert.Equal( 0, statistics.CounterAt22834 );
	}

	[Fact]
	public void EmptySourceHistoryAppendsZeroWithoutCallingFtol()
	{
		var statistics = new ParkMonthlyStatisticsState();
		var environment = new CapturedEnvironment( statistics );

		ParkStatisticsMonthlyCore.ProcessMonthChanged( statistics, environment );

		Assert.DoesNotContain( environment.Calls, call => call.StartsWith( "ftol:" ) );
		AssertLatest( statistics.HistoryAt21d08, 0 );
	}

	[Fact]
	public void RecentSumClampsToAvailableEntriesAndUsesNewestFirstWrapOrder()
	{
		var history = new IntegerStatHistoryCore( 3 );
		history.Append( int.MaxValue );
		history.Append( int.MaxValue );
		history.Append( 5 );
		history.Append( 7 );

		int count = history.SumRecent( 50, out double sum );

		Assert.Equal( 3, count );
		Assert.Equal( (double)int.MaxValue + 12.0, sum );
	}

	private static ParkMonthlyStatisticsState CreatePopulatedState()
	{
		var state = new ParkMonthlyStatisticsState
		{
			CounterAt22824 = 301,
			CounterAt22828 = 302,
			CounterAt22834 = 303,
		};
		StatHistory144Core[] rolled =
		[
			state.HistoryAt1f808, state.HistoryAt1fa58, state.HistoryAt1fca8,
			state.HistoryAt1fef8, state.HistoryAt20148, state.HistoryAt20398,
			state.HistoryAt205e8, state.HistoryAt20838, state.HistoryAt20a88,
			state.HistoryAt20cd8, state.HistoryAt20f28, state.HistoryAt21868,
		];
		for ( int index = 0; index < rolled.Length; index++ )
			rolled[index].CurrentValue = 101 + index;

		state.HistoryAt221a8.Append( 10 );
		state.HistoryAt221a8.Append( 20 );
		state.HistoryAt221a8.Append( 30 );
		return state;
	}

	private static void AssertLatest( IntegerStatHistoryCore history, int expected )
	{
		Assert.True( history.TryGetRelative( 0, out int actual ) );
		Assert.Equal( expected, actual );
	}

	private static void AssertRolledAndCleared( IntegerStatHistoryCore history, int expected )
	{
		AssertLatest( history, expected );
		Assert.Equal( 0, history.CurrentValue );
	}

	private sealed class CapturedEnvironment : IParkStatisticsMonthlyEnvironment
	{
		private readonly ParkMonthlyStatisticsState _statistics;

		public CapturedEnvironment( ParkMonthlyStatisticsState statistics ) =>
			_statistics = statistics;

		public List<string> Calls { get; } = [];

		public int ReadScalarValueAtAa012c() { Calls.Add( "00622490" ); return 11; }
		public int FinanceGetBalance() { Calls.Add( "balance" ); return 22; }
		public int Call005b0210( int argument ) { Calls.Add( $"005b0210:{argument}" ); return 33; }
		public int Call005b02e0( int argument )
		{
			Calls.Add( $"005b02e0:{argument}" );
			_statistics.CounterAt22834 = 999;
			return 44;
		}
		public float Call005af940( int argument ) { Calls.Add( $"005af940:{argument}" ); return 55.5f; }
		public int Call005affb0( int argument )
		{
			Calls.Add(
				$"005affb0:{_statistics.CounterAt22824}:{_statistics.CounterAt22828}:{_statistics.CounterAt22834}" );
			return 66;
		}
		public int DivideWithX87AndConvertToInt32( double dividend, int divisor )
		{
			double value = dividend / divisor;
			Calls.Add(
				$"ftol:{value}:{_statistics.CounterAt22824}:{_statistics.CounterAt22828}:{_statistics.CounterAt22834}" );
			return (int)value;
		}
		public int Call005b81f0() { Calls.Add( "005b81f0" ); return 77; }
	}
}
