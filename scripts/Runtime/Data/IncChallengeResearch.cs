using System.Collections.Generic;
using System.Linq;
using OpenTP.Simulation.Research;

/// <summary>Game.exe 005c3701 calls 0061d670 with category 1, independently of placed counters.</summary>
public static class IncChallengeResearch
{
	// 0061c9fe, 0061fd5b..0061fe02. Only a paid, independent base project
	// uses its own category. Upgrades belong to 4, obstacles to 5.
	public static int CompletedShops( ResearchLab lab, IEnumerable<TpiObjectInfo> definitions )
		=> CompletedBases( lab, definitions, 1 );

	public static int CompletedBases( ResearchLab lab, IEnumerable<TpiObjectInfo> definitions, int category )
		=> definitions.Where( info => info.ResearchCategory == category && info.WhichUiType != 4 &&
				!info.IsObstacle && info.ResearchLinkedWith == 0 &&
				info.Upgrades.Length > 0 && info.Upgrades[0].CostOfResearch > 0 )
			.Select( info => info.Id ).Distinct().Count( lab.IsDone );
}
