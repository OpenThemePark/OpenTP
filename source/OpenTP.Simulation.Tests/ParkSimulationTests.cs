using OpenTP.Simulation.Advisor;
using OpenTP.Simulation.Finance;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkSimulationTests
{
	[Fact]
	public void BankIncomeAndWithdrawalMatch005c0760And005c07b0()
	{
		var statistics = new CapturedBankStatistics();
		var bank = Bank( initialCash: 100, statistics );

		bank.AddIncome( 25 );
		bank.CollectAdmission();
		bank.Withdraw( 150, currentParkTurn: 77 );
		bank.Withdraw( 1, currentParkTurn: 78 );

		Assert.Equal( -1, bank.Balance );
		Assert.Equal( -1, bank.LastBalance );
		Assert.Equal( 78, bank.TurnEnteredRed );
		Assert.Equal( -101, bank.ProfitThisYear );
		Assert.Equal( 50, statistics.Income );
		Assert.Equal( 151, statistics.Expenditure );
		Assert.Equal( 25, statistics.AdmissionTakings );
		Assert.Equal( 25, statistics.AdmissionPayments );
	}

	[Fact]
	public void LoanAndPeriodTransitionsMatch005c0fc0And005c0b10()
	{
		var loans = EmptyLoans();
		loans[0] = new LoanState
		{
			Available = 1,
			Amount = 10_000,
			AprPercent = 18,
			RepaymentPeriod = 24,
			MonthlyRepayment = 500,
			LenderNameIndex = 3,
		};
		var bank = new BankAccountCore( 1_000, 25, loans );

		Assert.True( bank.TakeLoan( 0 ) );
		Assert.False( bank.TakeLoan( 0 ) );
		Assert.Equal( 11_000, bank.Balance );
		Assert.Equal( 0, bank.ProfitThisYear );
		Assert.Equal( 12_000, bank.GetRemainingPayoff( 0 ) );

		bank.BatchBalance = 200;
		bank.CloseAccountingPeriod( currentParkTurn: 10 );

		Assert.Equal( 10_700, bank.Balance );
		Assert.Equal( 0, bank.BatchBalance );
		Assert.Equal( 1, bank.Loans[0].MonthsRepaid );
		Assert.Equal( 11_500, bank.GetRemainingPayoff( 0 ) );
		Assert.Equal( 117, bank.ProfitThisYear );
		Assert.Equal( 0, bank.FindSmallestPayoffLoan() );
		Assert.Equal( 11_500, bank.GetTotalRemainingPayoff() );
	}

	[Fact]
	public void LoanPayoffMatches005c10f0UnsignedArithmetic()
	{
		var loans = EmptyLoans();
		loans[2] = new LoanState
		{
			Amount = 10_000,
			RepaymentPeriod = 24,
			MonthlyRepayment = 500,
			Bought = 1,
			MonthsRepaid = 6,
		};
		var statistics = new CapturedBankStatistics();
		var bank = new BankAccountCore( 20_000, 25, loans, statistics );

		Assert.True( bank.PayOffLoan( 2, currentParkTurn: 99 ) );

		Assert.Equal( 11_000, bank.Balance );
		Assert.Equal( -1_992, bank.ProfitThisYear );
		Assert.Equal( 9_000, statistics.Expenditure );
		Assert.Equal( 0, bank.Loans[2].Bought );
		Assert.Equal( 0, bank.Loans[2].MonthsRepaid );
		Assert.Equal( 0, bank.GetRemainingPayoff( 2 ) );
	}

	[Fact]
	public void AdvisorQueueUsesStrictLegacyReplacementAndProtectedResponses()
	{
		var queue = new AdvisorQueueCore(
			passesResponseFilter: (_, _) => true,
			resolveResponse: responseId => responseId == 7
				? new AdvisorResponseDescriptor( Type: 8 )
				: new AdvisorResponseDescriptor( Type: 0 ) );
		for ( int i = 0; i < AdvisorQueueCore.Capacity; i++ )
			Assert.True( queue.TryQueue( Message( i, i == 0 ? 1 : 10 + i, i == 0 ? 7 : i ) ) );

		Assert.True( queue.TryQueue( Message( 99, 11 ) ) );
		Assert.Contains( queue.Slots, message => message?.SubjectId == 1 );
		Assert.True( queue.TryQueue( Message( 100, 100 ) ) );
		Assert.Equal( AdvisorQueueCore.Capacity, queue.Count );
		Assert.Contains( queue.Slots, message => message?.ResponseId == 7 );
		Assert.DoesNotContain( queue.Slots, message => message?.SubjectId == 1 );
	}

	[Fact]
	public void AdvisorCopiesSpecialMessageBeforeApplyingResponseFilter()
	{
		var queue = new AdvisorQueueCore(
			passesResponseFilter: (_, _) => false,
			resolveResponse: responseId => new AdvisorResponseDescriptor( Type: responseId == 5 ? 1 : 0 ) );
		var message = Message( 12, 40, responseId: 5 );

		Assert.False( queue.TryQueue( message ) );
		Assert.Same( message, queue.LastSpecialMessage );
		Assert.DoesNotContain( queue.Slots, slot => slot is { Active: not 0 } );
	}

	[Fact]
	public void AdvisorFilterMatches00718b40TimingAndTypeOneGates()
	{
		var input = FilterInput(
			descriptor: new AdvisorResponseDescriptor( Type: 1, MaxQueuedCount: 2 ),
			group: new AdvisorMessageGroup( 10, 20, 30, 40, 0, 0 ),
			history: new AdvisorResponseHistory( 0, 0, 0, 1 ),
			allowResponseTypeOne: false,
			timingGateEnabled: true,
			currentTimingValue: 20 );

		Assert.False( AdvisorQueueFilterCore.Passes( input ) );
		Assert.False( AdvisorQueueFilterCore.Passes( input with
		{
			AllowResponseTypeOne = true,
			CurrentTimingValue = 19,
		} ) );
		Assert.True( AdvisorQueueFilterCore.Passes( input with
		{
			AllowResponseTypeOne = true,
		} ) );
	}

	[Fact]
	public void AdvisorFilterMatches00718b40HistoryAndDuplicateLimits()
	{
		var descriptor = new AdvisorResponseDescriptor( Type: 0, MaxQueuedCount: 1 );
		var group = new AdvisorMessageGroup( 0, 0, 0, 0, SayOnlyOnce: 1, DiscardAfterSlaps: 2 );
		var alreadyPresented = FilterInput(
			descriptor,
			group,
			new AdvisorResponseHistory( 0, WasAlreadyPresented08: 1, SlapCount0C: 0, 0 ) );

		Assert.False( AdvisorQueueFilterCore.Passes( alreadyPresented ) );
		Assert.False( AdvisorQueueFilterCore.Passes( alreadyPresented with
		{
			History = new AdvisorResponseHistory( 0, 0, SlapCount0C: 2, 0 ),
		} ) );
		Assert.True( AdvisorQueueFilterCore.Passes( alreadyPresented with
		{
			FilterFlag = 1,
		} ) );
		Assert.False( AdvisorQueueFilterCore.Passes( alreadyPresented with
		{
			FilterFlag = 1,
			QueueSlots = new AdvisorMessage?[]
			{
				Message( 4, 20, responseId: 5 ), null, null, null,
				null, null, null, null,
			},
		} ) );
		Assert.False( AdvisorQueueFilterCore.Passes( alreadyPresented with
		{
			FilterFlag = 1,
			Descriptor = null,
		} ) );
	}

	[Fact]
	public void AdvisorFilterMatches00718b40FinalDescriptorGuard()
	{
		var input = FilterInput(
			new AdvisorResponseDescriptor( Type: 0, MaxQueuedCount: 2, Value28: 12, Value2C: 0 ),
			new AdvisorMessageGroup(),
			new AdvisorResponseHistory( Value04: 11, 0, 0, 0 ) );

		Assert.False( AdvisorQueueFilterCore.Passes( input ) );
		Assert.True( AdvisorQueueFilterCore.Passes( input with { PresentationActive = true } ) );
		Assert.True( AdvisorQueueFilterCore.Passes( input with
		{
			Descriptor = new AdvisorResponseDescriptor( Type: 0, MaxQueuedCount: 2, Value28: 12, Value2C: 1 ),
		} ) );
	}

	[Fact]
	public void PersonCosCoreUsesTheExtractedBinaryTablesAndIntegerOrder()
	{
		var input = new PersonCosCoreInput(
			PersonTileX: 0, PersonTileY: 0,
			AttractionTileX: 3, AttractionTileY: 0,
			NearbyEffectDivisor: 0,
			QueueCount: 20, Capacity: 10, IsWithinQueueRange: true,
			ExcitementPreference: 75, AttractionExcitement: 50, UsesExcitement: true,
			Thirst: 90, ThirstEffect: 100,
			Hunger: 20, HungerEffect: 50,
			Toilet: 100, Illness: 50, AppliesToiletAndIllness: true );
		var weights = new PersonCosWeights( 1, 1, 1, 1, 1, 1, 1 );

		var result = PersonCosScore.ScoreCore( input, weights );

		Assert.Equal( 54u, result.Score );
		Assert.Equal( new PersonCosComponents( 98, 50, 50, 81, 2, 100, 2 ), result.Components );
		Assert.Equal( 121, PersonCosScore.ExtractedNeedEffectTable.Length );
		Assert.Equal( 21, PersonCosScore.ExtractedFacilityNeedTable.Length );
	}

	[Theory]
	[InlineData( 0, 250, 10 )]
	[InlineData( 50_000, 250, 120 )]
	[InlineData( 100_000, 250, 240 )]
	[InlineData( 100_001, 250, 240 )]
	public void StaffWageHelperMatches0062cd30( int experience, int maximumWage, int expected )
		=> Assert.Equal( expected, StaffCandidateGenerator.ComputeMonthlyWage( experience, maximumWage, 100_000 ) );

	[Fact]
	public void StaffCandidateCoreConsumesRandomValuesFromTheirExactCallSites()
	{
		var generator = new StaffCandidateGenerator(
			StaffCandidateTuning.OriginalStandard );

		var candidate = generator.Generate(
			SimulationStaffRole.Handyman,
			promotionLevel: 3,
			spriteVariantCount: 4,
			new StaffInitRandomValues(
				AgencyRoll: 3,
				SpriteRoll: 0x12345678,
				ExperienceRoll: 12_345,
				TimeoutRoll: 123 ) );

		Assert.Equal( 3, candidate.AgencyTier );
		Assert.Equal( 9, candidate.SpriteId );
		Assert.Equal( 2, candidate.SpriteVariant );
		Assert.Equal( 37_267, candidate.Experience );
		Assert.Equal( 30, candidate.MonthlyWage );
		Assert.Equal( 123, candidate.Timeout );
	}

	[Fact]
	public void OriginalUsesIndependentCrtAndParkMapRandomStreams()
	{
		var crt = new MsvcRandom( 1 );
		Assert.Equal( new[] { 41, 18_467, 6_334 }, new[] { crt.Next(), crt.Next(), crt.Next() } );

		var park = new ParkMapRandom( 1 );
		Assert.Equal( 882_777_022u, park.Next() );
		Assert.Equal( 3_412_190_274u, park.State );
		Assert.Equal( 1_244_733_858u, park.Next() );
		Assert.Equal( 3_050_233_438u, park.State );
		Assert.Equal( 1_859_330_627u, park.Next() );
		Assert.Equal( 2_435_636_669u, park.State );
	}

	private static AdvisorMessage Message( int subjectId, int priority, int responseId = 1 )
		=> new( (ushort)subjectId, 0, 0, responseId, priority );

	private static AdvisorQueueFilterInput FilterInput(
		AdvisorResponseDescriptor? descriptor,
		AdvisorMessageGroup group,
		AdvisorResponseHistory history,
		bool allowResponseTypeOne = true,
		bool timingGateEnabled = false,
		uint currentTimingValue = 0 )
		=> new(
			ResponseId: 5,
			FilterFlag: 0,
			AllowResponseTypeOne: allowResponseTypeOne,
			TimingGateEnabled: timingGateEnabled,
			CurrentTimingValue: currentTimingValue,
			PresentationActive: false,
			Descriptor: descriptor,
			History: history,
			MessageGroup: group,
			QueueSlots: new AdvisorMessage?[AdvisorQueueCore.Capacity] );

	private static BankAccountCore Bank( int initialCash, IBankAccountStatistics? statistics = null )
		=> new( initialCash, 25, EmptyLoans(), statistics );

	private static LoanState[] EmptyLoans()
		=> Enumerable.Range( 0, BankAccountCore.LoanCount ).Select( _ => new LoanState() ).ToArray();

	private sealed class CapturedBankStatistics : IBankAccountStatistics
	{
		public int Income { get; private set; }
		public int Expenditure { get; private set; }
		public int AdmissionTakings { get; private set; }
		public int AdmissionPayments { get; private set; }

		public void AddIncome( int amount ) => Income = unchecked(Income + amount);
		public void AddExpenditure( int amount ) => Expenditure = unchecked(Expenditure + amount);
		public void AddAdmissionTakings( int amount ) => AdmissionTakings = unchecked(AdmissionTakings + amount);
		public void RecordAdmissionPayment( int amount ) => AdmissionPayments = unchecked(AdmissionPayments + amount);
	}
}
