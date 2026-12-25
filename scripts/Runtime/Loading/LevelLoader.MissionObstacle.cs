using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	// The movement whose raised shapes a later clip of the same model leaves standing.
	private readonly System.Collections.Generic.Dictionary<CompactTerrainAnimationState, CompactTerrainAnimationState> _raised = new();

	private CompactTerrainAnimationState? HeldPose( CompactTerrainAnimationState anim ) => _raised.GetValueOrDefault( anim );

	/// <summary>
	/// An obstacle's raising deforms many pieces (the lake's barriers); its waiting loop and
	/// its clearing name only a few, and the others would fall back flat.
	/// </summary>
	internal void HoldRaised( Node current, Node? previous )
	{
		var next = _compactTerrainAnimations.FirstOrDefault( a => a.MetadataNode == current );
		if ( next == null )
			return;
		_raised.Remove( next );
		var prior = _compactTerrainAnimations.FirstOrDefault( a => a.MetadataNode == previous && a.Instance == next.Instance );
		if ( prior != null && prior != next && prior.Deformations != null )
			_raised[next] = prior;
	}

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

	/// <summary>The training room's archive: train_rm, but trn_rm in the water park.</summary>
	internal static bool IsTrainingRoom( string? wadName )
		=> wadName != null && (wadName.StartsWith( "train_rm", System.StringComparison.OrdinalIgnoreCase ) ||
			wadName.StartsWith( "trn_rm", System.StringComparison.OrdinalIgnoreCase ));

	/// <summary>Whether the park has a training room built.</summary>
	public bool HasTrainingRoom() => PlacedAttractions().Any( root =>
		IsTrainingRoom( ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.WadName ) );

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
