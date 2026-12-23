using OpenTP.Simulation.Finance;
using Xunit;

namespace OpenTP.Simulation.Tests;

public class BankruptcyCoreTests
{
	// 15000 funny seconds per real second: 3750 per turn, so 4147.2 turns make 180 days.
	[Theory]
	[InlineData( 4147u, false )]
	[InlineData( 4148u, true )]
	public void SixWholePeriodsOfThirtyDaysEndThePark( uint turn, bool expected )
		=> Assert.Equal( expected, BankruptcyCore.IsBankrupt( -1, -1, 0, turn, 15000 ) );

	[Fact]
	public void CountsFromTheTurnTheBalanceWentNegative()
	{
		Assert.False( BankruptcyCore.IsBankrupt( -1, -1, 1000, 1000 + 4147, 15000 ) );
		Assert.True( BankruptcyCore.IsBankrupt( -1, -1, 1000, 1000 + 4148, 15000 ) );
	}

	[Theory]
	[InlineData( 0, -1 )]
	[InlineData( -1, 0 )]
	public void APositiveBalanceOrLastWithdrawalCountsNoTime( int balance, int lastBalance )
		=> Assert.False( BankruptcyCore.IsBankrupt( balance, lastBalance, 0, 100_000, 15000 ) );
}
