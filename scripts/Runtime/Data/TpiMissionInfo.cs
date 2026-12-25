/// <summary>
/// Data model for a mission file (missions/miss{NN}.sam).
/// Missions chain the 18 scenarios together, each specifying an obstacle to
/// clear and one or more win conditions to satisfy before the park boundary
/// expands.
/// </summary>
public class TpiMissionInfo
{
	// ── Identity ──────────────────────────────────────────────────────────────
	public int  Number     { get; set; }
	public bool NoResearch { get; set; }

	// ── Tech level unlock ─────────────────────────────────────────────────────
	public int TechLevelNewMaxGroup { get; set; }
	public int TechLevelTheme       { get; set; }  // 0=arabian, 1=science, 2=water

	// ── Completion config ─────────────────────────────────────────────────────
	public int  ObstacleOpenedId     { get; set; }  // obstacle ID cleared on completion
	public bool LoadNewHoardings     { get; set; }
	public int  EndingTheme          { get; set; }  // theme for cutscene
	public bool EndOfGame            { get; set; }

	/// <summary>Promotion.Number: the promotion level the player must have.</summary>
	public int  RequiredPromotion    { get; set; }
	/// <summary>RequiredChallenges: challenges to have won in a theme's park.</summary>
	public int  RequiredChallengeTheme { get; set; }
	public int  RequiredChallengeCount { get; set; }
	/// <summary>Obstacle.GoldenTickets, which missions without an obstacle set too.</summary>
	public int  RequiredGoldenTickets { get; set; }

	// ── Win conditions ────────────────────────────────────────────────────────
	public TpiExitStatistic[] ExitStatistics { get; set; } = System.Array.Empty<TpiExitStatistic>();

	// ── Blocking obstacle ─────────────────────────────────────────────────────
	public TpiMissionObstacle? BlockingObstacle { get; set; }

	// ── Park boundary polygon (expands on completion) ─────────────────────────
	/// <summary>
	/// List of tile XY vertices forming the new park boundary polygon.
	/// The sentinel (512, 512) marks the end of the list in the SAM file but is
	/// excluded from this list.
	/// </summary>
	public System.Collections.Generic.List<(int X, int Y)> BoundaryClicks { get; set; } = new();
}

public class TpiExitStatistic
{
	/// <summary>
	/// Win condition type:
	/// 0 = none/auto, 2 = bank balance >= target, 6 = park awards >= target,
	/// 7 = shares >= target (%), 8 = visitors in park >= target
	/// </summary>
	public int Type        { get; set; }
	public int InTheme     { get; set; }  // 0=arabian, 1=science, 2=water, 4=global
	public int TargetValue { get; set; }
	public int TargetTime  { get; set; }  // time limit in ticks (0=unlimited)
}

public class TpiMissionObstacle
{
	public int  Type           { get; set; }  // obstacle object ID
	public int  InTheme        { get; set; }
	public int  ResearchEffort { get; set; }  // effort units to clear
	public int  GoldenTickets  { get; set; }
	public TpiObstacleStaff[] Staff { get; set; } = System.Array.Empty<TpiObstacleStaff>();
}

public class TpiObstacleStaff
{
	public int Ability   { get; set; }  // staff skill index
	public int StaffType { get; set; }
	public int Number    { get; set; }
}
