using Godot;
using System.Linq;

public partial class LevelLoader
{
	private GodotRideVM? ObstacleScript( int objectId )
		=> GetNodeOrNull( "obstacles" )?.GetChildren()
			.Where( item => item.HasMeta( "dbg_sam_id" ) && TryGetMetadataInt( item, "dbg_sam_id", out int id ) && id == objectId )
			.Select( item => item.GetNodeOrNull<GodotRideVM>( $"{item.Name}_rse" ) )
			.FirstOrDefault( vm => vm != null );

	/// <summary>Erects the works site of an obstacle, filmed or at once; false when nothing was to do.</summary>
	internal bool SetUpObstacle( int objectId, bool watch )
	{
		if ( ObstacleScript( objectId ) is not { } vm || !vm.RequestSetup() )
			return false;
		if ( !watch )
			vm.SkipPresentation();
		return true;
	}

	/// <summary>Clears an obstacle, filmed or at once; false when nothing was to do.</summary>
	internal bool SolveObstacle( int objectId, bool watch )
	{
		if ( ObstacleScript( objectId ) is not { Solved: false, SettingUp: false } vm )
			return false;
		// A replaced model swaps only once its clearing has played.
		vm.ObstaclePresentationActive += active => { if ( !active ) Callable.From( ShowObstacleStates ).CallDeferred(); };
		if ( !vm.RequestOpen() )
			return false;
		if ( !watch )
			vm.SkipPresentation();
		ShowObstacleStates();
		return true;
	}

	/// <summary>"solved", "site", "setting up" or "standing"; empty without such an obstacle.</summary>
	public string ObstacleState( int objectId )
		=> ObstacleScript( objectId ) is not { } vm ? ""
			: vm.Solved ? "solved" : vm.SettingUp ? "setting up" : vm.SiteReady ? "site" : "standing";
}
