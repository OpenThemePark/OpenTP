using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class StaffStrikeMonthlyCoreTests
{
	[Fact]
	public void MonthEventVisitsOnlyPopulatedCategoriesInExecutableOrder()
	{
		var state = new StaffStrikeMonthlyState();
		var environment = new CapturedEnvironment( state );
		var population = new StaffStrikePopulation(
			Handymen: 1,
			Mechanics: 0,
			Entertainers: -1,
			Guards: 2,
			Researchers: 0,
			Gardeners: 3 );

		StaffStrikeMonthlyCore.ProcessMonthChanged( state, population, 900, environment );

		Assert.Equal(
			new[] { "consider:0:900", "consider:2:900", "consider:3:900", "consider:5:900" },
			environment.Calls );
	}

	[Fact]
	public void CategoryAlreadyProcessedOnCurrentTurnIsSkipped()
	{
		var state = new StaffStrikeMonthlyState();
		state.Categories[(int)StaffStrikeCategory.Handyman].LastProcessedTurnAt08 = 77;
		var environment = new CapturedEnvironment( state );

		StaffStrikeMonthlyCore.ProcessMonthChanged(
			state,
			new StaffStrikePopulation( 1, 0, 0, 0, 0, 0 ),
			77,
			environment );

		Assert.Empty( environment.Calls );
	}

	[Fact]
	public void ActiveStrikeIsClearedBeforeItsSubtypeFiveMessageIsBroadcast()
	{
		var state = new StaffStrikeMonthlyState();
		StaffStrikeCategoryState entertainer = state.Categories[(int)StaffStrikeCategory.Entertainer];
		entertainer.StrikeActiveAt04 = 1;
		var environment = new CapturedEnvironment( state );

		StaffStrikeMonthlyCore.ProcessMonthChanged(
			state,
			new StaffStrikePopulation( 0, 0, 1, 0, 0, 0 ),
			120,
			environment );

		Assert.Equal( 0, entertainer.StrikeActiveAt04 );
		Assert.Equal( 120, entertainer.LastProcessedTurnAt08 );
		Assert.Equal( new[] { "ended:2:5:0:120:0" }, environment.Calls );
	}

	[Fact]
	public void EmptyCategoryDoesNotChangeItsStoredTurnOrStrikeState()
	{
		var state = new StaffStrikeMonthlyState();
		StaffStrikeCategoryState gardener = state.Categories[(int)StaffStrikeCategory.Gardener];
		gardener.StrikeActiveAt04 = 1;
		gardener.LastProcessedTurnAt08 = 30;
		var environment = new CapturedEnvironment( state );

		StaffStrikeMonthlyCore.ProcessMonthChanged(
			state,
			new StaffStrikePopulation( 0, 0, 0, 0, 0, 0 ),
			31,
			environment );

		Assert.Equal( 1, gardener.StrikeActiveAt04 );
		Assert.Equal( 30, gardener.LastProcessedTurnAt08 );
		Assert.Empty( environment.Calls );
	}

	private sealed class CapturedEnvironment : IStaffStrikeMonthlyEnvironment
	{
		private readonly StaffStrikeMonthlyState _state;

		public CapturedEnvironment( StaffStrikeMonthlyState state ) => _state = state;

		public List<string> Calls { get; } = [];

		public void ConsiderOrAdvanceStrike006330b0( int categoryIndex ) => Calls.Add(
			$"consider:{categoryIndex}:{_state.Categories[categoryIndex].LastProcessedTurnAt08}" );

		public void BroadcastStrikeEnded( int categoryIndex, int messageSubtype, int value )
		{
			StaffStrikeCategoryState category = _state.Categories[categoryIndex];
			Calls.Add(
				$"ended:{categoryIndex}:{messageSubtype}:{value}:{category.LastProcessedTurnAt08}:{category.StrikeActiveAt04}" );
		}
	}
}
