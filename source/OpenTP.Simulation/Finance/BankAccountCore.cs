namespace OpenTP.Simulation.Finance;

/// <summary>
/// One 0x20-byte loan entry from the finance object initialized at
/// Game.exe:005bfb70 and serialized by 005bfd50.
/// </summary>
public sealed class LoanState
{
	public int Available { get; set; }
	public int Amount { get; set; }
	public int AprPercent { get; set; }
	public int RepaymentPeriod { get; set; }
	public int MonthlyRepayment { get; set; }
	public int Bought { get; set; }
	public int MonthsRepaid { get; set; }
	public int LenderNameIndex { get; set; }

	public LoanState Clone() => (LoanState)MemberwiseClone();
}

/// <summary>
/// External ParkMap statistics touched by the original finance functions.
/// Implementations must preserve 32-bit overflow behavior themselves.
/// </summary>
public interface IBankAccountStatistics
{
	void AddIncome( int amount );
	void AddExpenditure( int amount );
	void AddAdmissionTakings( int amount );
	void RecordAdmissionPayment( int amount );
}

/// <summary>
/// Exact object-local state transitions from the original finance object.
/// Field names and offsets come from its save/load function at 005bfd50.
/// No transaction categories or append-only ledger are invented here.
/// </summary>
public sealed class BankAccountCore
{
	public const int LoanCount = 8;

	private readonly IBankAccountStatistics? _statistics;

	public BankAccountCore(
		int initialCash,
		int initialAdmissionFee,
		IEnumerable<LoanState> loans,
		IBankAccountStatistics? statistics = null )
	{
		var copiedLoans = loans.Select( loan => loan.Clone() ).ToArray();
		if ( copiedLoans.Length != LoanCount )
			throw new ArgumentException( "The original finance object contains exactly eight loan slots.", nameof(loans) );

		Balance = initialCash;
		BatchBalance = 0;
		WithdrawalsEnabled = 1;
		AdmissionFee = initialAdmissionFee;
		LastBalance = 0;
		TurnEnteredRed = 0;
		ProfitThisYear = 0;
		Loans = copiedLoans;
		_statistics = statistics;
	}

	public int Balance { get; private set; }
	public int BatchBalance { get; set; }
	public int WithdrawalsEnabled { get; set; }
	public int AdmissionFee { get; private set; }
	public int LastBalance { get; private set; }
	public int TurnEnteredRed { get; private set; }
	public int ProfitThisYear { get; private set; }
	public IReadOnlyList<LoanState> Loans { get; }

	/// <summary>Puts back the fields BankAccount_Serialize (005bfd50) reads from a save.</summary>
	public void Restore( int balance, int admissionFee, int lastBalance, int turnEnteredRed, int profitThisYear )
	{
		Balance = balance;
		AdmissionFee = admissionFee;
		LastBalance = lastBalance;
		TurnEnteredRed = turnEnteredRed;
		ProfitThisYear = profitThisYear;
	}

	/// <summary>AdmissionFee_Set (005c0dd0), excluding diagnostic logging.</summary>
	public void SetAdmissionFee( int amount ) => AdmissionFee = amount;

	/// <summary>AdmissionFee_Collect (005c0e10), including external side-effect order.</summary>
	public void CollectAdmission()
	{
		int amount = AdmissionFee;
		Balance = unchecked(Balance + amount);
		_statistics?.AddIncome( amount );
		ProfitThisYear = unchecked(ProfitThisYear + amount);
		_statistics?.AddAdmissionTakings( amount );
		_statistics?.RecordAdmissionPayment( amount );
	}

	/// <summary>Finance income mutation at 005c0760.</summary>
	public void AddIncome( int amount )
	{
		Balance = unchecked(Balance + amount);
		_statistics?.AddIncome( amount );
		ProfitThisYear = unchecked(ProfitThisYear + amount);
	}

	/// <summary>
	/// Finance withdrawal mutation at 005c07b0. The original does not perform an
	/// affordability test here and ignores the request when withdrawals are disabled.
	/// </summary>
	public void Withdraw( int amount, int currentParkTurn )
	{
		if ( WithdrawalsEnabled == 0 )
			return;

		int newBalance = unchecked(Balance - amount);
		Balance = newBalance;
		if ( newBalance < 0 && LastBalance >= 0 )
			TurnEnteredRed = currentParkTurn;
		LastBalance = newBalance;
		_statistics?.AddExpenditure( amount );
		ProfitThisYear = unchecked(ProfitThisYear - amount);
	}

	/// <summary>Loan application transition at 005c0fc0.</summary>
	public bool TakeLoan( int index )
	{
		var loan = GetLoan( index );
		if ( loan.Bought != 0 )
			return false;

		Balance = unchecked(Balance + loan.Amount);
		_statistics?.AddIncome( loan.Amount );
		ProfitThisYear = unchecked(ProfitThisYear + loan.Amount);
		ProfitThisYear = unchecked(ProfitThisYear - loan.Amount);
		loan.Bought = 1;
		return true;
	}

	/// <summary>Remaining payoff helper at 005c1230.</summary>
	public int GetRemainingPayoff( int index )
	{
		var loan = GetLoan( index );
		return loan.Bought == 0
			? 0
			: unchecked((loan.RepaymentPeriod - loan.MonthsRepaid) * loan.MonthlyRepayment);
	}

	/// <summary>Loan_PayOff (005c10f0), including its unsigned affordability comparison.</summary>
	public bool PayOffLoan( int index, int currentParkTurn )
	{
		var loan = GetLoan( index );
		if ( loan.Bought == 0 )
			return false;

		uint payoff = unchecked((uint)((loan.RepaymentPeriod - loan.MonthsRepaid) * loan.MonthlyRepayment));
		if ( (uint)Balance < payoff )
			return false;

		if ( WithdrawalsEnabled != 0 )
		{
			int newBalance = unchecked((int)((uint)Balance - payoff));
			Balance = newBalance;
			if ( newBalance < 0 && LastBalance >= 0 )
				TurnEnteredRed = currentParkTurn;
			LastBalance = newBalance;
			_statistics?.AddExpenditure( unchecked((int)payoff) );
			ProfitThisYear = unchecked((int)((uint)ProfitThisYear - payoff));
		}

		loan.Bought = 0;
		loan.MonthsRepaid = 0;
		uint period = unchecked((uint)loan.RepaymentPeriod);
		if ( period != 0 )
		{
			uint roundedTotalInterest = unchecked(
				((unchecked(period * (uint)loan.MonthlyRepayment) - (uint)loan.Amount) / period) * period);
			ProfitThisYear = unchecked(ProfitThisYear + (int)unchecked(payoff - roundedTotalInterest));
		}
		return true;
	}

	/// <summary>
	/// Object-local portion of the accounting-period handler at 005c0b10. The
	/// later bankruptcy notification/time conversion is intentionally outside this core.
	/// </summary>
	public void CloseAccountingPeriod( int currentParkTurn )
	{
		AddIncome( BatchBalance );
		BatchBalance = 0;

		foreach ( var loan in Loans )
		{
			if ( loan.Bought == 0 )
				continue;

			Withdraw( loan.MonthlyRepayment, currentParkTurn );
			loan.MonthsRepaid = unchecked(loan.MonthsRepaid + 1);

			uint period = unchecked((uint)loan.RepaymentPeriod);
			if ( period != 0 )
			{
				uint interestPerPeriod = unchecked(
					(unchecked(period * (uint)loan.MonthlyRepayment) - (uint)loan.Amount) / period);
				ProfitThisYear = unchecked(ProfitThisYear + loan.MonthlyRepayment - (int)interestPerPeriod);
			}

			if ( loan.MonthsRepaid == loan.RepaymentPeriod )
			{
				loan.Bought = 0;
				loan.MonthsRepaid = 0;
			}
		}
	}

	/// <summary>Active-loan count helper at 005c0eb0.</summary>
	public int CountBoughtLoans() => Loans.Count( loan => loan.Bought != 0 );

	/// <summary>Smallest non-zero remaining payoff helper at 005c1270.</summary>
	public int FindSmallestPayoffLoan()
	{
		uint smallest = 0;
		int result = -1;
		for ( int i = 0; i < LoanCount; i++ )
		{
			var loan = Loans[i];
			if ( loan.Bought == 0 )
				continue;
			uint payoff = unchecked((uint)((loan.RepaymentPeriod - loan.MonthsRepaid) * loan.MonthlyRepayment));
			if ( payoff != 0 && (result < 0 || payoff < smallest) )
			{
				result = i;
				smallest = payoff;
			}
		}
		return result;
	}

	/// <summary>Total remaining payoff helper at 005c1300.</summary>
	public int GetTotalRemainingPayoff()
	{
		int result = 0;
		foreach ( var loan in Loans )
			if ( loan.Bought != 0 )
				result = unchecked(result +
					(loan.RepaymentPeriod - loan.MonthsRepaid) * loan.MonthlyRepayment);
		return result;
	}

	/// <summary>
	/// Finance_ReceiveMessage event 0x0d branch at Game.exe:005c0a36.
	/// GameTime_UpdateCalendar broadcasts 0x0c before 0x0d at a year boundary,
	/// so the final monthly close precedes this reset.
	/// </summary>
	public void ResetYearlyProfit() => ProfitThisYear = 0;

	private LoanState GetLoan( int index )
	{
		if ( (uint)index >= LoanCount )
			throw new ArgumentOutOfRangeException( nameof(index) );
		return Loans[index];
	}
}
