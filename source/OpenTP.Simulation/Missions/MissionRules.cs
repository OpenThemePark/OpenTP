using OpenTP.Simulation.Staff;

namespace OpenTP.Simulation.Missions;

/// <summary>ExitStatistic[n].Type of a mission file (missions/missNN.sam).</summary>
public enum MissionStatisticType
{
	None = 0,
	BankBalance = 2,
	ParkAwards = 6,
	SharePercent = 7,
	VisitorsInPark = 8,
}

public sealed record MissionStatistic( MissionStatisticType Type, int Target );

/// <summary>ObstacleStaff[n]: trained staff an obstacle needs before it can be opened.</summary>
public sealed record MissionStaffNeed( SimulationStaffRole Role, int Ability, int Number );

/// <summary>The obstacle of a mission: researched, paid in golden tickets, then worked on by staff.</summary>
public sealed record MissionObstacle( int ObjectId, int ResearchEffort, int GoldenTickets, IReadOnlyList<MissionStaffNeed> Staff );

public sealed record MissionGoals( int Number, MissionObstacle? Obstacle, int ObjectToOpen,
	IReadOnlyList<MissionStatistic> Statistics )
{
	public int Promotion { get; init; }
	public int ChallengesToWin { get; init; }
	/// <summary>Golden tickets a mission without an obstacle asks for.</summary>
	public int GoldenTickets { get; init; }
}

/// <summary>What the park can tell. A null value or function is not simulated yet.</summary>
public sealed record MissionFacts(
	int? BankBalance = null,
	int? VisitorsInPark = null,
	int? ParkAwards = null,
	int? SharePercent = null,
	bool? HasResearchLab = null,
	bool? ObstacleResearched = null,
	int? GoldenTickets = null,
	bool? ObstacleOpened = null,
	Func<SimulationStaffRole, int>? HiredStaff = null,
	Func<SimulationStaffRole, int, int>? TrainedStaff = null )
{
	public int? PromotionLevel { get; init; }
	public int? ChallengesWon { get; init; }
}

public enum MissionRequirementKind
{
	Statistic,
	ResearchLab,
	Research,
	GoldenTickets,
	Staff,
	Open,
	Promotion,
	Challenges,
}

/// <param name="Current">Progress towards <paramref name="Target"/>, null when the game cannot tell.</param>
public sealed record MissionRequirement( MissionRequirementKind Kind, int? Current, int Target,
	MissionStatisticType Statistic = MissionStatisticType.None, SimulationStaffRole Role = default, int Ability = 0 )
{
	public bool Met => Current >= Target;
}

public static class MissionRules
{
	/// <summary>The ids of ObstacleStaff[n].StaffType, in the order of STAFF_TYPES.str.</summary>
	public static SimulationStaffRole RoleOfStaffType( int staffType ) => staffType switch
	{
		0 => SimulationStaffRole.Handyman,
		1 => SimulationStaffRole.Mechanic,
		2 => SimulationStaffRole.Entertainer,
		3 => SimulationStaffRole.Guard,
		4 => SimulationStaffRole.Researcher,
		5 => SimulationStaffRole.Gardener,
		_ => throw new ArgumentOutOfRangeException( nameof( staffType ), staffType, "Unknown staff type." ),
	};

	/// <summary>Every condition of a mission, the obstacle's prerequisites in the order they are met.</summary>
	public static IReadOnlyList<MissionRequirement> Evaluate( MissionGoals goals, MissionFacts facts )
	{
		var list = new List<MissionRequirement>();
		static int? Flag( bool? value ) => value is { } known ? (known ? 1 : 0) : null;

		if ( goals.Obstacle is { } obstacle )
		{
			if ( obstacle.ResearchEffort > 0 )
			{
				list.Add( new( MissionRequirementKind.ResearchLab, Flag( facts.HasResearchLab ), 1 ) );
				list.Add( new( MissionRequirementKind.Research, Flag( facts.ObstacleResearched ), 1 ) );
			}
			if ( obstacle.GoldenTickets > 0 )
				list.Add( new( MissionRequirementKind.GoldenTickets, facts.GoldenTickets, obstacle.GoldenTickets ) );
			foreach ( var need in obstacle.Staff )
			{
				// Without training, hiring alone only shows how many could be trained.
				int? current = facts.TrainedStaff?.Invoke( need.Role, need.Ability );
				if ( current == null && facts.HiredStaff?.Invoke( need.Role ) is { } hired && hired < need.Number )
					current = 0;
				list.Add( new( MissionRequirementKind.Staff, current, need.Number, Role: need.Role, Ability: need.Ability ) );
			}
		}

		if ( goals.Obstacle == null && goals.GoldenTickets > 0 )
			list.Add( new( MissionRequirementKind.GoldenTickets, facts.GoldenTickets, goals.GoldenTickets ) );
		if ( goals.Promotion > 0 )
			list.Add( new( MissionRequirementKind.Promotion, facts.PromotionLevel, goals.Promotion ) );
		if ( goals.ChallengesToWin > 0 )
			list.Add( new( MissionRequirementKind.Challenges, facts.ChallengesWon, goals.ChallengesToWin ) );

		// A gate that only waits for the player's standing opens with the mission.
		bool earned = goals.Promotion > 0 || goals.ChallengesToWin > 0 || goals.GoldenTickets > 0;
		if ( goals.Obstacle != null || goals.ObjectToOpen > 0 && !earned )
			list.Add( new( MissionRequirementKind.Open, Flag( facts.ObstacleOpened ), 1 ) );

		foreach ( var statistic in goals.Statistics.Where( s => s.Type != MissionStatisticType.None ) )
		{
			int? current = statistic.Type switch
			{
				MissionStatisticType.BankBalance => facts.BankBalance,
				MissionStatisticType.VisitorsInPark => facts.VisitorsInPark,
				MissionStatisticType.ParkAwards => facts.ParkAwards,
				MissionStatisticType.SharePercent => facts.SharePercent,
				_ => null,
			};
			list.Add( new( MissionRequirementKind.Statistic, current, statistic.Target, statistic.Type ) );
		}

		return list;
	}

	public static bool Complete( IReadOnlyList<MissionRequirement> requirements )
		=> requirements.Count > 0 && requirements.All( requirement => requirement.Met );
}
