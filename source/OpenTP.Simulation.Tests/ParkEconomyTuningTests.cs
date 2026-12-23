using OpenTP.Simulation.Finance;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkEconomyTuningTests
{
	// The eight LoanInfo entries shipped in Data/levels/Standard.sam.
	private static readonly LoanOffer[] ShippedLoans =
	[
		new( 100000, 20, 36, 0 ), new( 50000, 20, 36, 1 ), new( 25000, 20, 36, 2 ), new( 10000, 20, 36, 3 ),
		new( 18000, 23, 24, 4 ), new( 30000, 22, 30, 5 ), new( 80000, 18, 48, 6 ), new( 65000, 21, 30, 7 ),
	];

	private static ParkEconomyTuning Standard => new( 50000, 25, ShippedLoans, new( 10, 25, 75, 40, 50 ) );

	[Fact]
	public void New_account_copies_the_sam_values()
	{
		var account = Standard.CreateAccount();

		Assert.Equal( 50000, account.Balance );
		Assert.Equal( 25, account.AdmissionFee );
		Assert.Equal( 1, account.WithdrawalsEnabled );
		Assert.Equal( 0, account.ProfitThisYear );
		Assert.All( account.Loans, loan => Assert.Equal( 0, loan.Bought ) );
	}

	[Fact]
	public void Only_loans_below_10001_start_available()
	{
		var available = Standard.CreateAccount().Loans.Select( loan => loan.Available );

		Assert.Equal( [0, 0, 0, 1, 0, 0, 0, 0], available );
		Assert.Equal( 1, ParkEconomyTuning.CreateLoan( new( 0x2710, 1, 1, 0 ) ).Available );
		Assert.Equal( 0, ParkEconomyTuning.CreateLoan( new( 0x2711, 1, 1, 0 ) ).Available );
		Assert.Equal( 0, ParkEconomyTuning.CreateLoan( new( -1, 1, 1, 0 ) ).Available );
	}

	[Fact]
	public void Monthly_repayments_match_the_truncated_native_formula()
	{
		var repayments = Standard.CreateAccount().Loans.Select( loan => loan.MonthlyRepayment );

		Assert.Equal( [3651, 1825, 912, 365, 922, 1282, 2320, 2749], repayments );
	}

	/// <summary>
	/// The original computes in x87 extended precision. No shipped value is close enough to an
	/// integer for the truncation to differ in double precision.
	/// </summary>
	[Fact]
	public void Shipped_repayments_are_away_from_truncation_boundaries()
	{
		foreach ( var offer in ShippedLoans )
		{
			double value = offer.Amount *
				Math.Pow( 1.0 + offer.AprPercent * 0.01, offer.RepaymentPeriod * (1.0 / 12.0) * 0.5 ) /
				offer.RepaymentPeriod;
			Assert.InRange( value - Math.Floor( value ), 1e-6, 1 - 1e-6 );
		}
	}

	[Theory]
	[InlineData( 50000, "$ 50000", 0xffffffu )]
	[InlineData( 4001, "$ 4001", 0xffffffu )]
	[InlineData( 4000, "$ 4000", 0xffff96u )]
	[InlineData( 2001, "$ 2001", 0xffc800u )]
	[InlineData( 1001, "$ 1001", 0xffaf00u )]
	[InlineData( 1, "$ 1", 0xfa5a00u )]
	[InlineData( 0, "$ 0", 0xff0000u )]
	[InlineData( -999, "-$ 999", 0xff0000u )]
	[InlineData( -36187, "-$ 36187", 0xff0000u )]
	public void Balance_label_matches_0054af60( int balance, string text, uint colour )
	{
		Assert.Equal( text, MoneyDisplayCore.Format( balance ) );
		Assert.Equal( colour, MoneyDisplayCore.Colour( balance ) );
	}
}
