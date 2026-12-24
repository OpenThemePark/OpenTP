using Xunit;
using OpenTP.Simulation.Missions;
using OpenTP.Simulation.Staff;

namespace OpenTP.Simulation.Tests;

public sealed class MissionRulesTests
{
	// miss00.sam: open obstacle 1700 and reach 40 visitors.
	private static readonly MissionGoals Gates = new( 0, null, 1700,
		new[] { new MissionStatistic( MissionStatisticType.VisitorsInPark, 40 ) } );

	// miss01.sam: drain the lake with one trained gardener, after research.
	private static readonly MissionGoals Lake = new( 1,
		new MissionObstacle( 1703, 100, 0, new[] { new MissionStaffNeed( SimulationStaffRole.Gardener, 10, 1 ) } ), 0,
		new[] { new MissionStatistic( MissionStatisticType.None, 0 ) } );

	[Fact]
	public void A_mission_is_complete_when_every_condition_is_met()
	{
		Assert.False( MissionRules.Complete( MissionRules.Evaluate( Gates, new( VisitorsInPark: 40 ) ) ) );
		Assert.False( MissionRules.Complete( MissionRules.Evaluate( Gates, new( VisitorsInPark: 39, ObstacleOpened: true ) ) ) );
		Assert.True( MissionRules.Complete( MissionRules.Evaluate( Gates, new( VisitorsInPark: 40, ObstacleOpened: true ) ) ) );
	}

	[Fact]
	public void An_obstacle_lists_its_prerequisites_in_order()
	{
		var requirements = MissionRules.Evaluate( Lake, new( HiredStaff: _ => 0 ) );

		Assert.Equal( new[] { MissionRequirementKind.ResearchLab, MissionRequirementKind.Research,
			MissionRequirementKind.Staff, MissionRequirementKind.Open }, requirements.Select( r => r.Kind ) );
		Assert.Equal( 0, requirements[2].Current );
		Assert.Null( requirements[0].Current );
	}

	[Fact]
	public void Hired_staff_do_not_count_as_trained()
	{
		var hired = MissionRules.Evaluate( Lake, new( HiredStaff: _ => 3 ) )[2];
		var trained = MissionRules.Evaluate( Lake, new( TrainedStaff: ( _, ability ) => ability == 10 ? 1 : 0 ) )[2];

		Assert.False( hired.Met );
		Assert.Null( hired.Current );
		Assert.True( trained.Met );
	}

	[Fact]
	public void Staff_types_follow_the_string_table()
	{
		Assert.Equal( SimulationStaffRole.Handyman, MissionRules.RoleOfStaffType( 0 ) );
		Assert.Equal( SimulationStaffRole.Mechanic, MissionRules.RoleOfStaffType( 1 ) );
		Assert.Equal( SimulationStaffRole.Gardener, MissionRules.RoleOfStaffType( 5 ) );
	}
}
