using Godot;
using OpenTP;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private readonly List<IGameObject> _worldTrackAddons = [];

	internal IEnumerable<IGameObject> WorldTrackAddons( Node3D root )
	{
		if ( !IsWorldPark || Visitors?.Research.World == null || !IsInstanceValid( root ) ||
			root.IsQueuedForDeletion() || CapturedCircuit( root ) == null ) yield break;
		var parent = Placed().FirstOrDefault( p => p.Root == root ).Object;
		if ( parent == null || !IsWorldKart( parent ) ) yield break;
		foreach ( var extra in _worldTrackAddons )
			if ( extra.Metadata is { } info && info.Addon?.UpgradesId == parent.Id && Visitors.IsAvailable( info ) )
				yield return extra;
	}

	private IEnumerable<int> WorldConstructionIds()
	{
		foreach ( var p in Placed() )
		{
			yield return p.Object.Id;
			if ( p.Root.GetNodeOrNull<CircuitLayout>( "Circuit" ) is { } route )
				foreach ( var item in route.Addons ) yield return item.TypeId;
		}
	}

	internal sealed record TrackOffer( IGameObject Definition, Vector2I Anchor, Vector2I ParentAnchor,
		Vector2I[] Sides, CircuitLayout Route, SavedTrackAddon Item );

	internal TrackOffer? PlanTrackAddon( Node3D? root, IGameObject definition, Vector2I cursor )
	{
		if ( root == null || !WorldTrackAddons( root ).Contains( definition ) || Finance == null ||
			!Finance.CanAfford( ParkFinance.CataloguePrice( definition.Metadata! ) ) ) return null;
		var sections = CapturedCircuit( root )!.Sections;
		var tile = cursor - ParkShadeOrigin;
		for ( int i = 2; i < sections.Count; i++ )
		{
			var s = sections[i];
			if ( tile.Y - s.Tile.X is < 0 or > 1 || tile.X - s.Tile.Y is < 0 or > 1 ) continue;
			if ( s.Type is not (9 or 10) ) return null;
			var item = SavedTrackAddon.AtCursor( definition.Metadata!.Id, i, s.Direction );
			return FitTrackAddon( root, definition, item, false );
		}
		return null;
	}

	// 005237b8..005238db and 00528af7..00528ce1. Align every '+' with
	// the selected parent's straight sections. The remaining '*' are
	// the two tunnel walls, reserved and released with the station.
	private TrackOffer? FitTrackAddon( Node3D root, IGameObject def, SavedTrackAddon item, bool restoring )
	{
		var parent = Placed().FirstOrDefault( p => p.Root == root );
		if ( parent.Object == null || !IsWorldKart( parent.Object ) || def.Metadata is not { } info ||
			info.Addon?.UpgradesId != parent.Object.Id || info.Id != item.TypeId ||
			root.GetNodeOrNull<CircuitLayout>( "Circuit" ) is not { } route ) return null;
		var sections = route.Track.Sections;
		var path = sections.Select( s => new SavedTile( s.Tile.X, s.Tile.Y ) ).ToArray();
		if ( !item.Fits( parent.Object.Id, path, route.Addons ) ) return null;
		int turns = sections[item.Section].Direction switch { 1 => 0, 4 => 1, 16 => 2, 64 => 3, _ => -1 };
		if ( turns < 0 ) return null;
		var shape = info.Turned( turns );
		var footprint = PlacementValidator.GetPlacedShapeCells( shape, 0, 0 );
		var plus = footprint.Where( c => c.Type == '+' ).ToArray();
		if ( plus.Length != 4 * item.Length || footprint.Any( c => c.Type is not ('+' or '*') ) ) return null;
		var ground = new HashSet<Vector2I>();
		for ( int i = item.Section; i < item.Section + item.Length; i++ )
		{
			var section = sections[i];
			if ( section.Type is not (9 or 10) ) return null;
			for ( int j = 0; j < 4; j++ )
				ground.Add( ParkShadeOrigin + new Vector2I( section.Tile.Y + (j >> 1), section.Tile.X + (j & 1) ) );
		}
		var anchor = new Vector2I( ground.Min( t => t.X ) - plus.Min( c => c.TileX ),
			ground.Min( t => t.Y ) - plus.Min( c => c.TileY ) );
		if ( !ground.SetEquals( plus.Select( c => anchor + new Vector2I( c.TileX, c.TileY ) ) ) ) return null;
		var sides = footprint.Where( c => c.Type == '*' ).Select( c => anchor + new Vector2I( c.TileX, c.TileY ) ).ToArray();
		if ( restoring ) _terrainModule.UnlockRestoredTiles( sides, building: true );
		if ( !_terrainModule.CanReserveTrackWalls( sides ) || sides.Any( t => ParkShadeAt( t ) < 1 ) )
			return null;
		return new( new TpiGameObject( def.SubDir, def.WadName, def.WadPath, shape ), anchor, parent.Anchor, sides, route, item );
	}

	private bool InstallTrackAddon( Node3D root, TrackOffer offer )
	{
		if ( SpawnPlacedCatalogObject( offer.Definition, offer.Anchor ) is not { } model ) return false;
		model.SetMeta( "world_track_addon", offer.Item.TypeId );
		RegisterWorldRoad( root, model, offer );
		model.Reparent( root, true );
		// 0052950d marks the occupied straights. 0053b077/cc and
		// 0053b1e1/21a omit the normal mesh on placement and on reload.
		// DrawCircuit adds one child per section after the two in the station.
		// Keep the section and its collision for the vehicles.
		for ( int i = 0; i < offer.Item.Length; i++ )
			offer.Route.GetChild<Node3D>( offer.Item.Section + i - 2 ).Hide();
		root.GetChildren().OfType<ObjectInteractor>().FirstOrDefault()?.IncludeTrackAddon( model );
		_terrainModule.Reserve( offer.ParentAnchor, offer.Sides );
		offer.Route.Addons.Add( offer.Item );
		if ( offer.Item.TypeId == 3500 && _bumpers != null && IsInstanceValid( _bumpers ) && !_bumpers.IsQueuedForDeletion() )
			_bumpers.SyncTeleports( root );
		return true;
	}

	internal bool BuyTrackAddon( Node3D? root, IGameObject definition, Vector2I cursor )
	{
		if ( root == null || PlanTrackAddon( root, definition, cursor ) is not { } offer ||
			!InstallTrackAddon( root, offer ) ) return false;
		Finance!.PayObject( definition.Metadata! );
		return true;
	}

	private bool RestoreTrackAddon( Node3D root, SavedTrackAddon item ) =>
		_worldTrackAddons.FirstOrDefault( d => d.Metadata?.Id == item.TypeId ) is { } definition &&
		FitTrackAddon( root, definition, item, true ) is { } offer && InstallTrackAddon( root, offer );
}
