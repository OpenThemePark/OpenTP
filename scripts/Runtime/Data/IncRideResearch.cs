using OpenTP.Simulation.Research;

/// <summary>Shared by the Inc project chooser and the placed ride's upgrade command.</summary>
internal static class IncRideResearch
{
	// 0061c9fe..0061ca26 skips missing resources and hidden definitions (WhichUIType 4).
	// Restrict this adapter to the ride shelf. Category 4 add-ons have their own route,
	// and 0061fe7a..0061fe8b excludes both these and Research.LinkedWith definitions.
	internal static ResearchLab.UpgradePath? RideResearchPath( this TpiObjectInfo info )
	{
		if ( info.WhichUiType != 0 || info.ResearchCategory != 0 || info.ResearchLinkedWith != 0 ||
			info.IsObstacle || info.Upgrades.Length < 2 )
			return null;
		return new ResearchLab.UpgradePath( info.Id, info.Upgrades[0].CostOfResearch,
			info.Upgrades[1].CostOfResearch, info.Upgrades.Length > 2 ? info.Upgrades[2].CostOfResearch : null );
	}

	internal static int AvailableLevel( this ResearchLab lab, TpiObjectInfo info )
		=> info.RideResearchPath() is { } path
			? lab.AvailableLevel( path.ObjectId, path.BaseCost, path.FirstCost, path.SecondCost )
			: 0;
}
