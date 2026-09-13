using OpenTP.Simulation.Finance;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Statistics;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class RideMonthlyAccountingCoreTests
{
	[Fact]
	public void MonthEventUsesPrior0938EntryAndRollsCurrentStatisticsBeforeWithdrawal()
	{
		var bank = CreateBank( 2_000 );
		var statistics = new RideMonthlyStatisticsState();
		statistics.StatAt00938.Append( 70 );
		statistics.StatAt006e8.CurrentValue = 900;
		statistics.StatAt00938.CurrentValue = 120;
		statistics.StatAt01278.CurrentValue = 33;
		var ride = new RideMonthlyAccountingState
		{
			RunningCostAt0084 = 250,
			OperationalStateAt00a0 = 0,
			StatisticsAt0130 = statistics,
		};
		var parkStatistics = new RideMonthlyParkStatisticsState { TotalRideCostsAt20f28 = 10 };
		var environment = new CapturedEnvironment( bank, ride, statistics, currentParkTurn: 40 );

		RideMonthlyAccountingCore.ProcessMonthChanged( ride, parkStatistics, environment );

		Assert.Equal( new[] { "0064ebe0:320:1:0", "withdraw:320" }, environment.Calls );
		Assert.Equal( 1_680, bank.Balance );
		Assert.Equal( -320, bank.ProfitThisYear );
		Assert.Equal( 330, parkStatistics.TotalRideCostsAt20f28 );
		Assert.Equal( 1, ride.BeenAroundAtLeastAMonthAt0040 );

		AssertHistoryLatestAndCleared( statistics.StatAt006e8, 900 );
		AssertHistoryLatestAndCleared( statistics.StatAt00938, 120 );
		AssertHistoryLatestAndCleared( statistics.StatAt00dd8, 250 );
		AssertHistoryLatestAndCleared( statistics.StatAt01278, 33 );
		AssertHistoryLatestAndCleared( statistics.StatAt00b88, 370 );
		AssertHistoryLatestAndCleared( statistics.StatAt01028, 530 );
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 4 )]
	public void ClosedOperationalStatesSuppressOnlyTheEntityRunningCost( int operationalState )
	{
		var statistics = new RideMonthlyStatisticsState();
		statistics.StatAt00938.Append( 40 );
		statistics.StatAt00938.CurrentValue = 25;
		var ride = new RideMonthlyAccountingState
		{
			RunningCostAt0084 = 300,
			OperationalStateAt00a0 = operationalState,
			StatisticsAt0130 = statistics,
		};
		var parkStatistics = new RideMonthlyParkStatisticsState();
		var environment = new AmountCaptureEnvironment();

		RideMonthlyAccountingCore.ProcessMonthChanged( ride, parkStatistics, environment );

		Assert.Equal( 40, environment.ClassifiedAmount );
		Assert.Equal( 40, environment.WithdrawnAmount );
		Assert.Equal( 0, statistics.StatAt00dd8.Data[0] );
		Assert.Equal( 25, statistics.StatAt00b88.Data[0] );
	}

	[Fact]
	public void MissingStatisticsStillChargesRunningCostAndSetsMonthFlag()
	{
		var ride = new RideMonthlyAccountingState
		{
			RunningCostAt0084 = 75,
			StatisticsAt0130 = null,
		};
		var parkStatistics = new RideMonthlyParkStatisticsState { TotalRideCostsAt20f28 = int.MaxValue };
		var environment = new AmountCaptureEnvironment();

		RideMonthlyAccountingCore.ProcessMonthChanged( ride, parkStatistics, environment );

		Assert.Equal( 75, environment.WithdrawnAmount );
		Assert.Equal( 1, ride.BeenAroundAtLeastAMonthAt0040 );
		Assert.Equal( unchecked(int.MaxValue + 75), parkStatistics.TotalRideCostsAt20f28 );
	}

	[Fact]
	public void HistoryConstructorLookupAndWrapMatchTheOriginal144EntryRing()
	{
		var history = new StatHistory144Core();

		Assert.Equal( -1, history.CurrentEntry );
		Assert.Equal( 0, history.WrappedAround );
		Assert.False( history.TryGetRelative( 0, out _ ) );

		for ( int value = 0; value <= StatHistory144Core.Capacity; value++ )
			history.Append( value );

		Assert.Equal( 0, history.CurrentEntry );
		Assert.Equal( 1, history.WrappedAround );
		Assert.True( history.TryGetRelative( 0, out int latest ) );
		Assert.True( history.TryGetRelative( 1, out int previous ) );
		Assert.Equal( StatHistory144Core.Capacity, latest );
		Assert.Equal( StatHistory144Core.Capacity - 1, previous );
	}

	private static void AssertHistoryLatestAndCleared( StatHistory144Core history, int expected )
	{
		Assert.True( history.TryGetRelative( 0, out int actual ) );
		Assert.Equal( expected, actual );
		Assert.Equal( 0, history.CurrentValue );
	}

	private static BankAccountCore CreateBank( int initialCash ) => new(
		initialCash,
		initialAdmissionFee: 25,
		Enumerable.Range( 0, BankAccountCore.LoanCount ).Select( _ => new LoanState() ) );

	private sealed class CapturedEnvironment : IRideMonthlyAccountingEnvironment
	{
		private readonly BankAccountCore _bank;
		private readonly RideMonthlyAccountingState _ride;
		private readonly RideMonthlyStatisticsState _statistics;
		private readonly int _currentParkTurn;

		public CapturedEnvironment(
			BankAccountCore bank,
			RideMonthlyAccountingState ride,
			RideMonthlyStatisticsState statistics,
			int currentParkTurn )
		{
			_bank = bank;
			_ride = ride;
			_statistics = statistics;
			_currentParkTurn = currentParkTurn;
		}

		public List<string> Calls { get; } = [];

		public void Call0064ebe0( int amount ) => Calls.Add(
			$"0064ebe0:{amount}:{_ride.BeenAroundAtLeastAMonthAt0040}:{_statistics.StatAt006e8.CurrentValue}" );

		public void FinanceWithdraw( int amount )
		{
			Calls.Add( $"withdraw:{amount}" );
			_bank.Withdraw( amount, _currentParkTurn );
		}
	}

	private sealed class AmountCaptureEnvironment : IRideMonthlyAccountingEnvironment
	{
		public int ClassifiedAmount { get; private set; }
		public int WithdrawnAmount { get; private set; }

		public void Call0064ebe0( int amount ) => ClassifiedAmount = amount;
		public void FinanceWithdraw( int amount ) => WithdrawnAmount = amount;
	}
}
