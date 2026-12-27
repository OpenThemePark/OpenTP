using OpenTP.Simulation.Advisor;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class IncManagementAdvisorTests : IIncManagementPark
{
	private static readonly IncManagementSettings Rules = new( 3, 3, 25, 3, 26, 400, 2, 300, 200000, 40 );
	private static readonly IncAdvisorSettings Settings = new( 10, true, new( 120, 300, 600, 1800, 0, 0 ),
		20, 20, 20, 99, 80, 1, 80, 1 ) { Management = Rules };
	private readonly List<int> _spoken = [];

	public bool Closed { get; set; }
	public bool HasRideOrSideshow => true;
	public int WaitingAtGate => 0;
	public int CountOnFootAbove( bool thirst, byte threshold ) => 0;
	public bool HasHandymanCandidate { get; set; } = true;
	public int Handymen { get; set; }
	public int LitterPercent { get; set; }
	public int DevelopedCells { get; set; }
	public int Balance { get; set; }
	public int BoughtLoans { get; set; }

	private void Scan( IncParkAdvisor advisor, uint start, uint end, bool busy = false, bool enabled = true )
	{
		for ( uint turn = start; turn <= end; turn++ )
			advisor.Advance( turn, turn * 248, enabled, busy, speech => { _spoken.Add( speech ); return 4000; } );
	}

	[Theory]
	[InlineData( 0, -3, 0 )]
	[InlineData( 4, 9, 0 )]
	[InlineData( 5, 12, 0 )]
	[InlineData( 25, 72, 0 )]
	[InlineData( 26, 0, 52 )]
	[InlineData( 100, 0, 274 )]
	public void LitterBandsSubtractCutoffAfterMultiplication( int dirty, int ordinary, int heavy )
	{
		LitterPercent = dirty;
		Assert.Equal( ordinary, Rules.Score( 8, true, this ) );
		Assert.Equal( heavy, Rules.Score( 9, true, this ) );
		Assert.Equal( 0, Rules.Score( 8, false, this ) );
		Assert.Equal( heavy, Rules.Score( 9, false, this ) );
		Handymen = 1;
		Assert.Equal( 0, Rules.Score( 8, true, this ) );
		Assert.Equal( 0, Rules.Score( 9, true, this ) );
	}

	[Theory]
	[InlineData( 0, 1000, 0 )]
	[InlineData( 1, 400, 0 )]
	[InlineData( 1, 405, 10 )]
	[InlineData( 1, 406, 12 )]
	[InlineData( 2, 805, 10 )]
	[InlineData( 2, 806, 12 )]
	public void EachExcessDevelopedCellScoresIndividually( int cleaners, int cells, int score )
	{
		Handymen = cleaners;
		DevelopedCells = cells;
		Assert.Equal( score, Rules.Score( 10, true, this ) );
		Assert.Equal( 0, Rules.Score( 10, false, this ) );
		HasHandymanCandidate = false;
		Assert.Equal( 0, Rules.Score( 10, true, this ) );
	}

	[Theory]
	[InlineData( 8, 46, 23 )]
	[InlineData( 9, 47, 26 )]
	[InlineData( 10, 48, 29 )]
	[InlineData( 96, 120, 296 )]
	public void AutomaticSlotsAndExactGlobalSamples( int response, int at, int speech )
	{
		var advisor = new IncParkAdvisor( Settings, this );
		switch ( response )
		{
			case 8: LitterPercent = 5; break;
			case 9: LitterPercent = 26; break;
			case 10: Handymen = 1; DevelopedCells = 406; break;
			case 96: Balance = 200001; break;
		}
		Scan( advisor, 1, (uint)at - 1 );
		Assert.Empty( _spoken );
		Scan( advisor, (uint)at, (uint)at + 1450 );
		Assert.Equal( [speech, speech + 1], _spoken );
	}

	[Fact]
	public void ResolvingLitterDuringAChallengeDropsQueuedAdvice()
	{
		var advisor = new IncParkAdvisor( Settings, this );
		LitterPercent = 26;
		Scan( advisor, 1, 120, busy: true );
		Assert.Empty( _spoken );
		Handymen = 1;
		Scan( advisor, 121, 500 );
		Assert.Empty( _spoken );
	}

	[Fact]
	public void ClosedParkOrMissingCandidateSuppressesHiring()
	{
		Closed = true;
		LitterPercent = 25;
		Assert.Equal( 0, Rules.Score( 8, true, this ) );
		LitterPercent = 26;
		Assert.Equal( 0, Rules.Score( 9, true, this ) );
		Closed = false;
		HasHandymanCandidate = false;
		var advisor = new IncParkAdvisor( Settings, this );
		Scan( advisor, 1, 290 );
		Assert.Empty( _spoken );
	}

	[Fact]
	public void CashAdviceRequiresStrictlyMoreThanThresholdAndNoLoanWhenSpoken()
	{
		Closed = true;
		Balance = 200000;
		Assert.Equal( 0, Rules.Score( 96, true, this ) );
		Balance++;
		Assert.Equal( 40, Rules.Score( 96, true, this ) );
		Assert.Equal( 0, Rules.Score( 96, false, this ) );
		var advisor = new IncParkAdvisor( Settings, this );
		Scan( advisor, 1, 120, busy: true );
		BoughtLoans = 1;
		Scan( advisor, 121, 410 );
		Assert.Empty( _spoken );
		BoughtLoans = 0;
		Scan( advisor, 411, 700, busy: true );
		Scan( advisor, 701, 701, enabled: false );
		Scan( advisor, 702, 989 );
		Assert.Empty( _spoken );
		Scan( advisor, 990, 990 );
		Assert.Equal( [296], _spoken );
	}
}
