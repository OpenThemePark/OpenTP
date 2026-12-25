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

	/// <summary>Whether an obstacle's shot is still running.</summary>
	internal bool ObstaclePresenting( int objectId ) => ObstacleScript( objectId )?.HoldingObstacleCamera == true;

	/// <summary>The catalogue entry of an object id (Info.Id), or empty.</summary>
	public string CatalogIdOf( int objectId )
		=> GetNodeOrNull( "_placement_templates" )?.GetChildren()
			.Select( template => template.GetMeta( "dbg_catalog_id", "" ).AsString() )
			.FirstOrDefault( id => _objectCatalog.Get( id )?.Metadata?.Id == objectId ) ?? "";

	/// <summary>Whether visitors can ride a placed attraction: its script seats them, or it has a train.</summary>
	public bool TakesVisitors( Node3D root )
		=> TrainOf( root ) != null || root.GetChildren().OfType<GodotRideVM>().Any( vm => vm.TakesPassengers );

	/// <summary>"solved", "site", "setting up" or "standing"; empty without such an obstacle.</summary>
	public string ObstacleState( int objectId )
		=> ObstacleScript( objectId ) is not { } vm ? ""
			: vm.Solved ? "solved" : vm.SettingUp ? "setting up" : vm.SiteReady ? "site" : "standing";
}
