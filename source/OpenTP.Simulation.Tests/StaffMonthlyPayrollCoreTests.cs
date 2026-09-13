using OpenTP.Simulation.Finance;
using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class StaffMonthlyPayrollCoreTests
{
	[Fact]
	public void MonthEventClassifiesWithdrawsRecordsThenAppliesSalaryEffects()
	{
		var bank = CreateBank( initialCash: 1_000 );
		var state = new StaffMonthlyPayrollState { TotalStaffWages = 400 };
		var environment = new CapturedPayrollEnvironment( bank, state, currentParkTurn: 55 );

		StaffMonthlyPayrollCore.ProcessMonthChanged( state, 250, environment );

		Assert.Equal( new[] { "0064ebe0:250", "withdraw:250", "0062cda0:650" }, environment.Calls );
		Assert.Equal( 750, bank.Balance );
		Assert.Equal( -250, bank.ProfitThisYear );
		Assert.Equal( 650, state.TotalStaffWages );
	}

	[Fact]
	public void DisabledFinanceWithdrawalsDoNotSuppressWageStatisticsOrSalaryEffects()
	{
		var bank = CreateBank( initialCash: 1_000 );
		bank.WithdrawalsEnabled = 0;
		var state = new StaffMonthlyPayrollState();
		var environment = new CapturedPayrollEnvironment( bank, state, currentParkTurn: 3 );

		StaffMonthlyPayrollCore.ProcessMonthChanged( state, 90, environment );

		Assert.Equal( 1_000, bank.Balance );
		Assert.Equal( 0, bank.ProfitThisYear );
		Assert.Equal( 90, state.TotalStaffWages );
		Assert.Equal( new[] { "0064ebe0:90", "withdraw:90", "0062cda0:90" }, environment.Calls );
	}

	[Fact]
	public void WageStatisticUsesWrappingSigned32BitAddition()
	{
		var bank = CreateBank( initialCash: 0 );
		bank.WithdrawalsEnabled = 0;
		var state = new StaffMonthlyPayrollState { TotalStaffWages = int.MaxValue };
		var environment = new CapturedPayrollEnvironment( bank, state, currentParkTurn: 0 );

		StaffMonthlyPayrollCore.ProcessMonthChanged( state, 1, environment );

		Assert.Equal( int.MinValue, state.TotalStaffWages );
	}

	private static BankAccountCore CreateBank( int initialCash ) => new(
		initialCash,
		initialAdmissionFee: 25,
		Enumerable.Range( 0, BankAccountCore.LoanCount ).Select( _ => new LoanState() ) );

	private sealed class CapturedPayrollEnvironment : IStaffMonthlyPayrollEnvironment
	{
		private readonly BankAccountCore _bank;
		private readonly StaffMonthlyPayrollState _state;
		private readonly int _currentParkTurn;

		public CapturedPayrollEnvironment(
			BankAccountCore bank,
			StaffMonthlyPayrollState state,
			int currentParkTurn )
		{
			_bank = bank;
			_state = state;
			_currentParkTurn = currentParkTurn;
		}

		public List<string> Calls { get; } = [];

		public void Call0064ebe0( int monthlyWage ) => Calls.Add( $"0064ebe0:{monthlyWage}" );

		public void FinanceWithdraw( int monthlyWage )
		{
			Calls.Add( $"withdraw:{monthlyWage}" );
			_bank.Withdraw( monthlyWage, _currentParkTurn );
		}

		public void ApplyMonthlySalaryEffects0062cda0() => Calls.Add( $"0062cda0:{_state.TotalStaffWages}" );
	}
}
