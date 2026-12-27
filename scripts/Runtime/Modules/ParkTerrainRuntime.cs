using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public sealed partial class ParkTerrainRuntime : IParkTerrainRuntime
{
	private const float PathTileLiftY = 0.08f;
	private const byte ObjectFootprintTileValue = 0x02;
	private const float LockedHoardingTileBrightness = 0.33f;
	private const float UnlockedHoardingTileBrightness = 1.0f;

	private readonly Node3D _sceneRoot;
	private readonly Dictionary<Vector2I, TerrainFloorTileInfo> _floorTilesByMapCoord = new();
	private readonly Dictionary<Vector2I, MeshInstance3D> _pathTilesByMapCoord = new();
	private readonly Dictionary<Vector2I, PlacedObjectInstance> _placedObjectsByAnchor = new();
	private readonly Dictionary<Vector2I, Vector2I> _placedObjectAnchorByMapCoord = new();
	private readonly Dictionary<Vector2I, PathTileState> _pathTileStatesByMapCoord = new();
	private readonly HashSet<Vector2I> _obstaclePaths = new();
	private readonly HashSet<Vector2I> _lockedHoardingTiles = new();
	private readonly Dictionary<string, HashSet<Vector2I>> _obstacleTiles = new();

	private TileGrid? _tileGrid;
	private Node3D? _pathTilesNode;
	private PathTextureTable? _pathTextureTable;
	private string _currentLevel = "";
	private float _floorMinY, _floorMaxY;
	private int _bbMinTx;
	private int _bbMaxTx;
	private int _bbMinTy;
	private int _bbMaxTy;

	private sealed record PlacedObjectInstance(
		Node3D Root,
		TpiObjectInfo Object,
		Vector2I Anchor,
		List<Vector2I> Footprint,
		TerrainPathPlacement[] BuildingLinks,
		Vector2I? PhotoParent = null );

	internal Node3D? PlacedAt( Vector2I tile )
		=> _placedObjectAnchorByMapCoord.TryGetValue( tile, out var anchor ) &&
			_placedObjectsByAnchor.TryGetValue( anchor, out var placed ) ? placed.Root : null;

	internal Vector2I? PlacedAnchor( Node3D root )
		=> _placedObjectsByAnchor.Values.FirstOrDefault( placed => placed.Root == root )?.Anchor;

	internal Node3D? PhotoParentOf( Node3D booth )
		=> _placedObjectsByAnchor.Values.FirstOrDefault( p => p.Root == booth )?.PhotoParent is { } anchor &&
			_placedObjectsByAnchor.TryGetValue( anchor, out var ride ) ? ride.Root : null;

	internal Node3D? RideForBooth( Vector2I anchor, TpiObjectInfo booth )
	{
		if ( !_placedObjectsByAnchor.TryGetValue( anchor, out var ride ) ||
			!ride.Object.Category.Equals( "rides", StringComparison.OrdinalIgnoreCase ) ||
			!GodotObject.IsInstanceValid( ride.Root ) || ride.Root.IsQueuedForDeletion() ||
			booth is not { IsPhotoBooth: true, Addon: { UpgradeType: 2 } addon } ||
			!addon.UpgradesAnyRide && addon.UpgradesId != ride.Object.Id ||
			_placedObjectsByAnchor.Values.Any( p => p.PhotoParent == anchor ) ) return null;
		return ride.Root;
	}

	internal bool CanAddBooth( Node3D ride, TpiObjectInfo booth )
		=> PlacedAnchor( ride ) is { } anchor && RideForBooth( anchor, booth ) == ride;

	// Inc 00669cc2..00669cff writes +3a on the ride and +38 on the booth.
	// Keep a single link, so demolishing the booth also releases its parent.
	internal void LinkPhotoBooth( Vector2I booth, Node3D ride )
		=> _placedObjectsByAnchor[booth] = _placedObjectsByAnchor[booth] with { PhotoParent = PlacedAnchor( ride ) };

	internal Vector2I? DemolitionTile( Node3D root )
		=> _placedObjectsByAnchor.Values.FirstOrDefault( placed => placed.Root == root && placed.Footprint.Count > 0 )?.Footprint[0];

	public int? PlacedTurns( Node3D root )
		=> _placedObjectsByAnchor.Values.FirstOrDefault( placed => placed.Root == root )?.Object.PlacementTurns;

	private readonly record struct PathTileState(
		TerrainPathTileKind Kind,
		TerrainPathConnectionFlags ExtraConnections );

	public readonly record struct TerrainFloorTileInfo(
		int RelativeTx,
		int RelativeTy,
		float CenterY,
		float Y00,
		float Y10,
		float Y01,
		float Y11,
		long CellFlags,
		bool NearBoundary,
		bool LockedHoarding );

	public ParkTerrainRuntime( Node3D sceneRoot )
	{
		_sceneRoot = sceneRoot;
	}

	public Node3D SceneRoot => _sceneRoot;

	/// <summary>A path the player or the map laid, not a queue: what visitors stroll on.</summary>
	public bool IsVisitorPath( int tx, int ty )
		=> _tileGrid != null && (_tileGrid.IsPath( tx, ty ) || _obstaclePaths.Contains( new Vector2I( tx, ty ) )) &&
			!_queuesByCell.ContainsKey( new Vector2I( tx, ty ) );

	// 0041aeb6..0041aef8. The tunnel supplies its own surface. These links
	// are neither billable nor removable and are not saved as user paths.
	internal void OpenObstaclePaths( IEnumerable<Vector2I> tiles )
	{
		var dirty = new HashSet<Vector2I>();
		foreach ( var tile in tiles )
			if ( _obstaclePaths.Add( tile ) )
				AddDirtyPathTileSet( dirty, tile );
		RefreshPathTiles( dirty.Where( _pathTilesByMapCoord.ContainsKey ) );
	}

	// Only the wall underneath an explicit AfterShape dot is removed.
	// Keep other obstacles, land ownership, existing paths and queues intact.
	private readonly HashSet<Vector2I> _clearedWalls = new();

	internal void ClearObstacleGround( Vector2I cell )
	{
		if ( _tileGrid == null || _tileGrid.GetRaw( cell.X, cell.Y ) != 0x01 ) return;
		_tileGrid.SetRaw( cell.X, cell.Y, 0 );
		_clearedWalls.Add( cell );
		if ( _obstacleTiles.TryGetValue( "terrain", out var terrain ) ) terrain.Remove( cell );
	}

	public void ClearLoadedTerrain( string currentLevel = "" )
	{
		_currentLevel = currentLevel;
		_tileGrid = null;
		_floorTilesByMapCoord.Clear();
		_floorMinY = _floorMaxY = 0;
		_pathTilesByMapCoord.Clear();
		_placedObjectsByAnchor.Clear();
		_placedObjectAnchorByMapCoord.Clear();
		_pathTileStatesByMapCoord.Clear();
		_queuesByRide.Clear();
		_queuesByCell.Clear();
		_queueNodesByMapCoord.Clear();
		_lockedHoardingTiles.Clear();
		_obstacleTiles.Clear();
		_obstaclePaths.Clear();
		_restoredTiles.Clear();
		_clearedWalls.Clear();
		_pathTextureTable = null;

		if ( _pathTilesNode != null && GodotObject.IsInstanceValid( _pathTilesNode ) )
			_pathTilesNode.QueueFree();

		_pathTilesNode = null;
		_bbMinTx = 0;
		_bbMaxTx = 0;
		_bbMinTy = 0;
		_bbMaxTy = 0;
	}

	public void BeginLoad( string currentLevel, TileGrid tileGrid, int bbMinTx, int bbMaxTx, int bbMinTy, int bbMaxTy )
	{
		ClearLoadedTerrain( currentLevel );
		_tileGrid = tileGrid;
		_bbMinTx = bbMinTx;
		_bbMaxTx = bbMaxTx;
		_bbMinTy = bbMinTy;
		_bbMaxTy = bbMaxTy;
	}

	public void RegisterFloorTile( int tx, int ty, TerrainFloorTileInfo tile )
	{
		var coord = new Vector2I( tx, ty );
		_floorTilesByMapCoord[coord] = tile;
		_floorMinY = Math.Min( _floorMinY, Math.Min( Math.Min( tile.Y00, tile.Y10 ), Math.Min( tile.Y01, tile.Y11 ) ) );
		_floorMaxY = Math.Max( _floorMaxY, Math.Max( Math.Max( tile.Y00, tile.Y10 ), Math.Max( tile.Y01, tile.Y11 ) ) );
		ApplyHoardingTileVisual( coord );
	}

	public void SetLockedHoardingTiles( IEnumerable<Vector2I> coords )
	{
		_lockedHoardingTiles.Clear();
		foreach ( var coord in coords )
			_lockedHoardingTiles.Add( coord );

		foreach ( var coord in _floorTilesByMapCoord.Keys )
			ApplyHoardingTileVisual( coord );
	}

	public void SetObstacleTiles( string obstacle, IEnumerable<Vector2I> tiles )
		=> _obstacleTiles[obstacle] = tiles.ToHashSet();

	internal void SetPreviewLocks( IEnumerable<Vector2I> cells, bool locked )
	{
		foreach ( var cell in cells )
		{
			if ( locked ) _lockedHoardingTiles.Add( cell );
			else _lockedHoardingTiles.Remove( cell );
			ApplyHoardingTileVisual( cell );
		}
	}

	public void InitializePathTiles( Node3D parent )
	{
		_pathTilesByMapCoord.Clear();
		_pathTextureTable = PathTextureTable.Load( _currentLevel );

		_pathTilesNode = new Node3D { Name = "paths" };
		parent.AddChild( _pathTilesNode );

		if ( _tileGrid == null || _pathTextureTable == null )
			return;

		for ( int ty = _bbMinTy; ty <= _bbMaxTy; ty++ )
		for ( int tx = _bbMinTx; tx <= _bbMaxTx; tx++ )
		{
			if ( _tileGrid.IsPath( tx, ty ) || _tileGrid.IsEntrance( tx, ty ) )
				RefreshPathTileVisual( tx, ty );
		}
	}

	public bool CanPlaceObject( TpiObjectInfo obj, int tileX, int tileY )
	{
		if ( _tileGrid == null )
			return false;

		foreach ( var coord in BuildObjectFootprint( obj, tileX, tileY ) )
		{
			if ( !_tileGrid.InBounds( coord.X, coord.Y ) )
				return false;
			if ( !IsTileOwnedForConstruction( coord ) || _queuesByCell.ContainsKey( coord ) )
				return false;

			if ( !_tileGrid.IsWalkable( coord.X, coord.Y ) )
				return false;
		}

		return true;
	}

	public bool PlaceObjectFootprint( TpiObjectInfo obj, int tileX, int tileY )
	{
		if ( _tileGrid == null || !CanPlaceObject( obj, tileX, tileY ) )
			return false;

		var footprint = BuildObjectFootprint( obj, tileX, tileY );
		var dirty = new HashSet<Vector2I>();
		foreach ( var coord in footprint )
		{
			if ( _tileGrid.IsPath( coord.X, coord.Y ) )
				AddDirtyPathTileSet( dirty, coord );

			_pathTileStatesByMapCoord.Remove( coord );
			_tileGrid.SetRaw( coord.X, coord.Y, ObjectFootprintTileValue );
		}

		RefreshPathTiles( dirty );
		return true;
	}

	/// <summary>
	/// Whether a track's pylons can stand on these cells: owned ground or a path, which they
	/// break. Never an attraction, a queue or the gate's own path.
	/// </summary>
	public bool CanReserve( IReadOnlyList<Vector2I> cells )
		=> _tileGrid != null && cells.All( cell => _tileGrid.InBounds( cell.X, cell.Y ) && IsTileOwnedForConstruction( cell ) &&
			!_queuesByCell.ContainsKey( cell ) && !_placedObjectAnchorByMapCoord.ContainsKey( cell ) &&
			_tileGrid.IsWalkable( cell.X, cell.Y ) && !_tileGrid.IsEntrance( cell.X, cell.Y ) );

	/// <summary>Adds cells to a placed object's ground, freed with it.</summary>
	public void Reserve( Vector2I anchor, IReadOnlyList<Vector2I> cells )
	{
		if ( _tileGrid == null || !_placedObjectsByAnchor.TryGetValue( anchor, out var instance ) )
			return;
		var dirty = new HashSet<Vector2I>();
		foreach ( var cell in cells )
		{
			if ( _tileGrid.IsPath( cell.X, cell.Y ) )
				AddDirtyPathTileSet( dirty, cell );
			_pathTileStatesByMapCoord.Remove( cell );
			_tileGrid.SetRaw( cell.X, cell.Y, ObjectFootprintTileValue );
			_placedObjectAnchorByMapCoord[cell] = anchor;
		}
		RefreshPathTiles( dirty );
		// The object's "footprint" meta keeps the building alone: the ground is shaped from it.
		_placedObjectsByAnchor[anchor] = instance with { Footprint = instance.Footprint.Concat( cells ).ToList() };
	}

	public void RegisterPlacedObject( Node3D root, TpiObjectInfo obj, int tileX, int tileY )
	{
		var anchor = new Vector2I( tileX, tileY );
		var footprint = BuildObjectFootprint( obj, tileX, tileY );
		var instance = new PlacedObjectInstance( root, obj, anchor, footprint,
			ParkCursorController.BuildingPathLinks( obj, anchor ) );
		if ( _sceneRoot is LevelLoader level )
			root.SetMeta( BuiltAtMeta, level.ParkTimeTicks );
		var cells = new Godot.Collections.Array<Vector2I>();
		foreach ( var coord in footprint ) cells.Add( coord );
		root.SetMeta( "footprint", cells );
		_placedObjectsByAnchor[anchor] = instance;
		foreach ( var coord in footprint )
			_placedObjectAnchorByMapCoord[coord] = anchor;
		foreach ( var link in instance.BuildingLinks )
			if ( _pathTilesByMapCoord.ContainsKey( link.Coord ) )
				RefreshPathTileVisual( link.Coord.X, link.Coord.Y );
	}

	public int PlacePathTiles( IReadOnlyList<Vector2I> coords )
	{
		if ( coords.Count == 0 )
			return 0;

		var placements = new List<TerrainPathPlacement>( coords.Count );
		foreach ( var coord in coords )
			placements.Add( new TerrainPathPlacement( coord ) );

		return PlacePathTiles( placements );
	}

	/// <summary>
	/// Free ground, paths and queues take an employee (FUN_004d4eb0 accepts tile types 0, 1, 3
	/// and 9). The original also drops staff into some buildings; that is not implemented.
	/// </summary>
	public bool CanStandStaff( Vector2I coord )
		=> _tileGrid != null && !_placedObjectAnchorByMapCoord.ContainsKey( coord ) &&
		   ( _tileGrid.IsBuildable( coord.X, coord.Y ) || _tileGrid.IsPath( coord.X, coord.Y ) );

	public int CountNewPathTiles( IReadOnlyList<Vector2I> coords )
	{
		if ( _tileGrid == null )
			return 0;
		var fresh = new HashSet<Vector2I>();
		foreach ( var coord in coords )
			if ( !_tileGrid.IsEntrance( coord.X, coord.Y ) && !_tileGrid.IsPath( coord.X, coord.Y ) )
				fresh.Add( coord );
		return fresh.Count;
	}

	public bool CanPlacePathTiles( IReadOnlyList<Vector2I> coords )
	{
		if ( _tileGrid == null || coords.Count == 0 )
			return false;

		foreach ( var coord in coords )
		{
			if ( !_tileGrid.InBounds( coord.X, coord.Y ) )
				return false;
			// The fixed path in front of the park gate: new paths run from it and onto it.
			if ( _tileGrid.IsEntrance( coord.X, coord.Y ) )
				continue;
			if ( !IsTileOwnedForConstruction( coord ) || _queuesByCell.ContainsKey( coord ) )
				return false;

			if ( !_tileGrid.IsWalkable( coord.X, coord.Y ) )
				return false;
		}

		return true;
	}

	public int PlacePathTiles( IReadOnlyList<TerrainPathPlacement> placements )
	{
		if ( _tileGrid == null || placements.Count == 0 )
			return 0;

		int placed = 0;
		var dirty = new HashSet<Vector2I>();
		foreach ( var placement in placements )
		{
			var coord = placement.Coord;
			bool gatePath = _tileGrid.IsEntrance( coord.X, coord.Y );
			if ( !gatePath && !IsTileOwnedForConstruction( coord ) || _queuesByCell.ContainsKey( coord ) )
				continue;
			bool alreadyPath = gatePath || _tileGrid.IsPath( coord.X, coord.Y );
			if ( _tileGrid.PlacePath( coord.X, coord.Y ) || alreadyPath )
			{
				if ( !alreadyPath )
					placed++;

				// Drawing over an existing path keeps its link to a ride exit.
				if ( placement.Kind != TerrainPathTileKind.Normal ||
					 placement.ExtraConnections != TerrainPathConnectionFlags.None )
				{
					_pathTileStatesByMapCoord[coord] = new PathTileState( placement.Kind, placement.ExtraConnections );
				}
				else if ( _sceneRoot is LevelLoader { IsWorldPark: true } )
					ReconnectWorldRideExit( coord );

				AddDirtyPathTileSet( dirty, coord );
			}
		}

		RefreshPathTiles( dirty );
		return placed;
	}

	// Older World saves could lose the exit when its path was absent.
	// Only a real path placed against the oriented SAM door can restore it
	// (tp.exe 00529239..0052928c, 00501570..005015ef).
	private void ReconnectWorldRideExit( Vector2I path )
	{
		foreach ( var direction in new[] { TerrainPathConnectionFlags.North, TerrainPathConnectionFlags.West,
			TerrainPathConnectionFlags.South, TerrainPathConnectionFlags.East } )
		{
			var door = NeighbourTile( path, direction );
			if ( !_placedObjectAnchorByMapCoord.TryGetValue( door, out var anchor ) ||
				!_queuesByRide.TryGetValue( anchor, out var chain ) ||
				chain.Exit.HasValue && chain.Exit != path ||
				!_placedObjectsByAnchor.TryGetValue( anchor, out var ride ) ) continue;
			foreach ( var cell in PlacementValidator.GetPlacedShapeCells( ride.Object, anchor.X, anchor.Y ) )
			{
				if ( !cell.IsExit || cell.TileX != door.X || cell.TileY != door.Y ) continue;
				var (dx, dy) = cell.DoorStep( ride.Object.PlacementTurns );
				if ( door + new Vector2I( dx, dy ) != path ) continue;
				chain.Exit = path;
				var state = GetPathTileState( path );
				_pathTileStatesByMapCoord[path] = state with { ExtraConnections = state.ExtraConnections | direction };
				break;
			}
		}
	}

	public DestroyPlacedContentResult DestroyPlacedContentInRect( Vector2I a, Vector2I b )
	{
		if ( _tileGrid == null )
			return default;

		int minX = Mathf.Min( a.X, b.X );
		int maxX = Mathf.Max( a.X, b.X );
		int minY = Mathf.Min( a.Y, b.Y );
		int maxY = Mathf.Max( a.Y, b.Y );
		int pathsRemoved = 0;
		int objectsRemoved = 0;
		int objectTilesCleared = 0;
		var dirty = new HashSet<Vector2I>();
		var objectsToRemove = new HashSet<Vector2I>();
		var removedObjectDetails = new List<DestroyedPlacedObject>();
		var demolished = new List<DemolishedAttraction>();

		for ( int y = minY; y <= maxY; y++ )
		for ( int x = minX; x <= maxX; x++ )
		{
			var coord = new Vector2I( x, y );
			if ( _placedObjectAnchorByMapCoord.TryGetValue( coord, out var anchor ) )
			{
				if ( !_placedObjectsByAnchor.TryGetValue( anchor, out var item ) || !item.Object.IsSpecial )
					objectsToRemove.Add( anchor );
				continue;
			}

			if ( _queuesByCell.TryGetValue( coord, out var queue ) )
			{
				var ride = queue.Ride;
				int cut = TruncateQueue( coord );
				pathsRemoved += cut;
				if ( cut > 0 && _placedObjectsByAnchor.TryGetValue( ride, out var owner ) )
					demolished.Add( DescribeDemolition( owner, cut, objectRemoved: false ) );
				continue;
			}

			if ( !_tileGrid.RemovePath( x, y ) )
				continue;

			_pathTileStatesByMapCoord.Remove( coord );
			pathsRemoved++;
			AddDirtyPathTileSet( dirty, coord );
			ForgetQueuePath( coord );
		}

		// Inc 005dea89..005deb40 also takes down a demolished ride's booth.
		foreach ( var booth in _placedObjectsByAnchor.Values )
			if ( booth.PhotoParent is { } parent && objectsToRemove.Contains( parent ) )
				objectsToRemove.Add( booth.Anchor );
		foreach ( var anchor in objectsToRemove )
		{
			// The queue goes with the ride: count it before removal.
			DemolishedAttraction? description = _placedObjectsByAnchor.TryGetValue( anchor, out var placed )
				? DescribeDemolition( placed,
					_queuesByRide.TryGetValue( anchor, out var chain ) ? chain.Cells.Count : 0, objectRemoved: true )
				: null;
			if ( !TryRemovePlacedObject( anchor, dirty, out int clearedTiles, out var removedObject ) )
				continue;
			if ( description is { } value )
				demolished.Add( value );

			objectsRemoved++;
			objectTilesCleared += clearedTiles;
			removedObjectDetails.Add( removedObject );
		}

		RefreshPathTiles( dirty );
		return new DestroyPlacedContentResult( pathsRemoved, objectsRemoved, objectTilesCleared,
			removedObjectDetails, demolished );
	}

	private const string BuiltAtMeta = "built_at_ticks";

	/// <summary>Every attraction the player placed: its settings, anchor and build time.</summary>
	internal IEnumerable<(Node3D Root, TpiObjectInfo Object, Vector2I Anchor, long Built)> PlacedAttractions()
	{
		foreach ( var placed in _placedObjectsByAnchor.Values )
			if ( GodotObject.IsInstanceValid( placed.Root ) && !placed.Root.IsQueuedForDeletion() )
				yield return (placed.Root, placed.Object, placed.Anchor,
					placed.Root.HasMeta( BuiltAtMeta ) ? placed.Root.GetMeta( BuiltAtMeta ).AsInt64() : 0);
	}

	private DemolishedAttraction DescribeDemolition( PlacedObjectInstance placed, int queueCells, bool objectRemoved )
	{
		var root = placed.Root;
		bool alive = GodotObject.IsInstanceValid( root );
		return new DemolishedAttraction(
			placed.Object,
			alive && root.HasMeta( BuiltAtMeta ) ? root.GetMeta( BuiltAtMeta ).AsInt64() : null,
			alive && _sceneRoot is LevelLoader loader && loader.GetRideStatus( root ) == RideStatus.Condemned,
			queueCells,
			objectRemoved );
	}

	/// <summary>Tiles a demolition of this rectangle also takes: whole attractions and their queues.</summary>
	public IReadOnlyList<Vector2I> DemolitionExtras( Vector2I a, Vector2I b )
	{
		var extras = new List<Vector2I>();
		var rides = new HashSet<Vector2I>();
		for ( int y = Mathf.Min( a.Y, b.Y ); y <= Mathf.Max( a.Y, b.Y ); y++ )
		for ( int x = Mathf.Min( a.X, b.X ); x <= Mathf.Max( a.X, b.X ); x++ )
		{
			var coord = new Vector2I( x, y );
			if ( _placedObjectAnchorByMapCoord.TryGetValue( coord, out var anchor ) )
			{
				if ( !rides.Add( anchor ) || !_placedObjectsByAnchor.TryGetValue( anchor, out var placed ) )
					continue;
				extras.AddRange( placed.Footprint );
				if ( _queuesByRide.TryGetValue( anchor, out var chain ) )
					extras.AddRange( chain.Cells );
			}
			else if ( _queuesByCell.TryGetValue( coord, out var queue ) )
			{
				int from = Mathf.Max( 1, queue.Cells.IndexOf( coord ) ); // As TruncateQueue cuts it.
				extras.AddRange( queue.Cells.GetRange( from, queue.Cells.Count - from ) );
			}
		}

		foreach ( var booth in _placedObjectsByAnchor.Values )
			if ( booth.PhotoParent is { } parent && rides.Contains( parent ) &&
				_placedObjectsByAnchor.TryGetValue( parent, out var ride ) && !ride.Object.IsSpecial )
				extras.AddRange( booth.Footprint );
		return extras;
	}

	public bool IsWaterOrWall( Vector2I coord )
		=> _tileGrid != null && ( !_tileGrid.InBounds( coord.X, coord.Y ) || _tileGrid.IsRiver( coord.X, coord.Y ) ||
			_tileGrid.GetRaw( coord.X, coord.Y ) is 0x01 or 0x10 );

	/// <summary>Height of the top of the attraction standing on a tile.</summary>
	public bool TryGetObjectTop( Vector2I tile, out float worldY )
	{
		worldY = float.MinValue;
		if ( !_placedObjectAnchorByMapCoord.TryGetValue( tile, out var anchor ) ||
			!_placedObjectsByAnchor.TryGetValue( anchor, out var placed ) ||
			!GodotObject.IsInstanceValid( placed.Root ) )
			return false;

		foreach ( var node in placed.Root.FindChildren( "*", nameof( MeshInstance3D ), true, false ) )
			if ( node is MeshInstance3D { Mesh: not null } mesh && mesh.IsVisibleInTree() )
				worldY = Mathf.Max( worldY, ( mesh.GlobalTransform * mesh.Mesh.GetAabb() ).End.Y );

		return worldY > float.MinValue;
	}

	public bool TryProjectMouseToTerrainTileWorld( Camera3D? camera, Vector2 mousePosition, out Vector2I mapCoord, out Vector3 worldCenter )
	{
		mapCoord = default;
		worldCenter = default;

		if ( camera == null || !TryMouseToTerrainTileLocal( camera, mousePosition, out mapCoord, out var localCenter ) )
			return false;

		if ( _floorTilesByMapCoord.TryGetValue( mapCoord, out var floorTile ) )
			localCenter.Y = floorTile.CenterY;

		worldCenter = _sceneRoot.GlobalTransform * localCenter;
		return true;
	}

	public bool TryGetTerrainTileWorldCenter( int tx, int ty, out Vector3 worldCenter )
	{
		worldCenter = default;
		if ( !_floorTilesByMapCoord.TryGetValue( new Vector2I( tx, ty ), out var floorTile ) &&
			!TryGetRestoredFloor( new Vector2I( tx, ty ), out floorTile ) )
			return false;

		const float tileSize = TileGrid.TileWorldSize;
		var tileCenter = OpenTP.Simulation.World.ParkMapTransform.TileCenter(
			tx, ty, _bbMinTx, _bbMinTy, tileSize );
		var localCenter = new Vector3( tileCenter.X, floorTile.CenterY, tileCenter.Z );

		worldCenter = _sceneRoot.GlobalTransform * localCenter;
		return true;
	}

	private void RefreshPathTiles( IEnumerable<Vector2I> dirtyCoords )
	{
		foreach ( var coord in dirtyCoords )
			RefreshPathTileVisual( coord.X, coord.Y );
	}

	private bool TryRemovePlacedObject(
		Vector2I anchor,
		HashSet<Vector2I> dirty,
		out int clearedTiles,
		out DestroyedPlacedObject removedObject )
	{
		clearedTiles = 0;
		removedObject = default;
		if ( _tileGrid == null || !_placedObjectsByAnchor.TryGetValue( anchor, out var instance ) )
			return false;

		removedObject = new DestroyedPlacedObject( instance.Root.GetInstanceId().ToString(), instance.Object );

		foreach ( var coord in instance.Footprint )
		{
			if ( _tileGrid.InBounds( coord.X, coord.Y ) && _tileGrid.GetRaw( coord.X, coord.Y ) == ObjectFootprintTileValue )
				_tileGrid.SetRaw( coord.X, coord.Y, 0x00 );

			_placedObjectAnchorByMapCoord.Remove( coord );
			AddDirtyPathTileSet( dirty, coord );
			clearedTiles++;
		}

		_placedObjectsByAnchor.Remove( anchor );
		RemoveQueue( anchor );
		if ( GodotObject.IsInstanceValid( instance.Root ) )
		{
			if ( _sceneRoot is LevelLoader loader && instance.Root.IsInsideTree() )
				loader.DemolishPlacedObject( instance.Root, instance.Object.DestroyParticleEffect, instance.Footprint.Count );
			else instance.Root.QueueFree();
		}

		return true;
	}

	private static List<Vector2I> BuildObjectFootprint( TpiObjectInfo obj, int tileX, int tileY )
	{
		var footprint = new List<Vector2I>();
		foreach ( var cell in PlacementValidator.GetPlacedShapeCells( obj, tileX, tileY ) )
			footprint.Add( new Vector2I( cell.TileX, cell.TileY ) );

		return footprint;
	}

	private bool IsTileOwnedForConstruction( Vector2I coord )
	{
		return _restoredTiles.Contains( coord ) ||
			!_lockedHoardingTiles.Contains( coord ) && !_obstacleTiles.Values.Any( tiles => tiles.Contains( coord ) );
	}

	private void ApplyHoardingTileVisual( Vector2I coord )
	{
		if ( !_floorTilesByMapCoord.TryGetValue( coord, out var tile ) )
			return;

		bool lockedHoarding = _lockedHoardingTiles.Contains( coord );
		if ( tile.LockedHoarding != lockedHoarding )
			_floorTilesByMapCoord[coord] = tile with { LockedHoarding = lockedHoarding };
	}

	private void RefreshPathTileVisual( int tx, int ty )
	{
		var coord = new Vector2I( tx, ty );
		if ( _pathTilesNode == null || _tileGrid == null || _pathTextureTable == null )
			return;

		RefreshQueueTile( coord );
		if ( _queuesByCell.ContainsKey( coord ) || !_tileGrid.IsPath( tx, ty ) && !_tileGrid.IsEntrance( tx, ty ) )
		{
			if ( _pathTilesByMapCoord.TryGetValue( coord, out var oldTile ) && GodotObject.IsInstanceValid( oldTile ) )
				oldTile.QueueFree();
			_pathTilesByMapCoord.Remove( coord );
			return;
		}

		if ( !_floorTilesByMapCoord.TryGetValue( coord, out var floorTile ) && !TryGetRestoredFloor( coord, out floorTile ) )
			return;

		int relativeTx = tx - _bbMinTx;
		int relativeTy = ty - _bbMinTy;
		const float tileSize = TileGrid.TileWorldSize;
		float x0 = relativeTy * tileSize;
		float x1 = x0 + tileSize;
		float z0 = -( relativeTx * tileSize );
		float z1 = z0 - tileSize;
		float y00 = floorTile.Y00 + PathTileLiftY;
		float y10 = floorTile.Y10 + PathTileLiftY;
		float y01 = floorTile.Y01 + PathTileLiftY;
		float y11 = floorTile.Y11 + PathTileLiftY;

		var mesh = BuildFloorTileMesh( x0, x1, z0, z1, y00, y10, y01, y11 );
		if ( mesh == null )
			return;

		var resolvedTexture = _pathTextureTable.ResolveTexture(
			ResolvePathVisualSelection( tx, ty, GetPathTileState( coord ) ),
			tx,
			ty );
		if ( resolvedTexture.Material == null )
			return;

		if ( !_pathTilesByMapCoord.TryGetValue( coord, out var pathTile ) || !GodotObject.IsInstanceValid( pathTile ) )
		{
			pathTile = new MeshInstance3D
			{
				Name = $"path_{tx}_{ty}",
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			};
			_pathTilesNode.AddChild( pathTile );
			_pathTilesByMapCoord[coord] = pathTile;
		}

		pathTile.Name = $"path_{tx}_{ty}_{resolvedTexture.TextureSuffix}_turn{resolvedTexture.RotationTurns}";
		pathTile.Mesh = mesh;
		pathTile.SetSurfaceOverrideMaterial( 0, resolvedTexture.Material );
		pathTile.SetMeta( "dbg_path_map_x", tx );
		pathTile.SetMeta( "dbg_path_map_y", ty );
		pathTile.SetMeta( "dbg_path_tile_value", _tileGrid.GetRaw( tx, ty ) );
		pathTile.SetMeta( "dbg_path_texture_suffix", resolvedTexture.TextureSuffix );
		pathTile.SetMeta( "dbg_path_rotation_turns", resolvedTexture.RotationTurns );
	}

	private PathVisualSelection ResolvePathVisualSelection( int tx, int ty, PathTileState pathState )
	{
		bool north = HasPathConnection( tx, ty, TerrainPathConnectionFlags.North, pathState.ExtraConnections );
		bool west = HasPathConnection( tx, ty, TerrainPathConnectionFlags.West, pathState.ExtraConnections );
		bool south = HasPathConnection( tx, ty, TerrainPathConnectionFlags.South, pathState.ExtraConnections );
		bool east = HasPathConnection( tx, ty, TerrainPathConnectionFlags.East, pathState.ExtraConnections );

		bool nWest = IsPathConnectionTile( tx + 1, ty - 1 );
		bool nEast = IsPathConnectionTile( tx - 1, ty - 1 );
		bool sEast = IsPathConnectionTile( tx - 1, ty + 1 );
		bool sWest = IsPathConnectionTile( tx + 1, ty + 1 );

		int countEdges =
			( north ? 1 : 0 ) +
			( east ? 1 : 0 ) +
			( south ? 1 : 0 ) +
			( west ? 1 : 0 );

		int countCorners =
			( nWest ? 1 : 0 ) +
			( nEast ? 1 : 0 ) +
			( sEast ? 1 : 0 ) +
			( sWest ? 1 : 0 );

		if ( countEdges == 0 )
			return new PathVisualSelection( PathTextureFamily.Isolated);

		if ( countEdges == 1 )
		{
			if ( east ) return new PathVisualSelection( PathTextureFamily.DeadEnd, 0 );
			if ( south ) return new PathVisualSelection( PathTextureFamily.DeadEnd, 1 );
			if ( west ) return new PathVisualSelection( PathTextureFamily.DeadEnd, 2 );
			return new PathVisualSelection( PathTextureFamily.DeadEnd, 3 );
		}

		if ( countEdges == 2 )
		{
			if ( north && south ) return new PathVisualSelection( PathTextureFamily.Straight, 1 );

			if ( east && west ) return new PathVisualSelection( PathTextureFamily.Straight, 0 );

			if ( east && south ) return new PathVisualSelection( PathTextureFamily.CornerRound, 0 );
			if ( south && west ) return new PathVisualSelection( PathTextureFamily.CornerRound, 1 );
			if ( north && east ) return new PathVisualSelection( PathTextureFamily.CornerRound, 3 );
			return new PathVisualSelection( PathTextureFamily.CornerRound, 2 );
		}

		if ( countEdges == 3 )
		{
			if(countCorners == 1)
			{
				// if(nWest) return new PathVisualSelection( PathTextureFamily.TJunctionOneCornerL, 3 );
				// if(nEast) return new PathVisualSelection( PathTextureFamily.TJunctionOneCornerR, 0 );
				// if(sWest) return new PathVisualSelection( PathTextureFamily.TJunctionOneCornerL, 1 );
				// return new PathVisualSelection( PathTextureFamily.TJunctionOneCornerR, 2 );
			}
			if(countCorners > 1)
			{
				if (!east) return new PathVisualSelection( PathTextureFamily.EdgeFilled, 1 );
				if (!south) return new PathVisualSelection( PathTextureFamily.EdgeFilled, 2 );
				if (!west) return new PathVisualSelection( PathTextureFamily.EdgeFilled, 3 );
				if (!north) return new PathVisualSelection( PathTextureFamily.EdgeFilled, 0 );
			}
			
			if ( !north ) return new PathVisualSelection( PathTextureFamily.TJunctionPlain, 0 );
			if ( !east ) return new PathVisualSelection( PathTextureFamily.TJunctionPlain, 1 );
			if ( !west ) return new PathVisualSelection( PathTextureFamily.TJunctionPlain, 3 );
			return new PathVisualSelection( PathTextureFamily.TJunctionPlain, 2 );
		}

		if( countEdges == 4)
		{
			if(countCorners == 2)
			{
				if (nWest && sWest) return new PathVisualSelection( PathTextureFamily.TJunctionFilled, 2 );
				if (nWest && nEast) return new PathVisualSelection( PathTextureFamily.TJunctionFilled, 3 );
				if (nEast && sEast) return new PathVisualSelection( PathTextureFamily.TJunctionFilled, 0 );
				return new PathVisualSelection( PathTextureFamily.TJunctionFilled, 1 );
			}
			if(countCorners == 3)
			{
				if (!nWest) return new PathVisualSelection( PathTextureFamily.Center3CFilled, 0 );
				if (!nEast) return new PathVisualSelection( PathTextureFamily.Center3CFilled, 1 );
				if (!sEast) return new PathVisualSelection( PathTextureFamily.Center3CFilled, 2 );
				if (!sWest) return new PathVisualSelection( PathTextureFamily.Center3CFilled, 3 );
			}
			if (countCorners == 4) return new PathVisualSelection( PathTextureFamily.Center);

			return new PathVisualSelection( PathTextureFamily.CrossPlain);
		}

		//fallback to dark for highdark it
		return new PathVisualSelection( PathTextureFamily.Dark, 0 );
	}

	private bool IsPathConnectionTile( int tx, int ty )
	{
		return IsNormalPath( new Vector2I( tx, ty ) ) || _obstaclePaths.Contains( new Vector2I( tx, ty ) );
	}

	private bool HasPathConnection( int tx, int ty, TerrainPathConnectionFlags direction, TerrainPathConnectionFlags extraConnections )
	{
		if ( ( extraConnections & direction ) != 0 )
			return true;

		var neighbor = GetNeighborCoord( tx, ty, direction );
		// A queue only opens onto the path at its far end.
		if ( _queuesByCell.TryGetValue( neighbor, out var queue ) )
			return queue.Path == new Vector2I( tx, ty ) && queue.Cells[^1] == neighbor;
		// 0067ee90 selects the path graphic from the cell's connection mask.
		// A save stores the path positions, not their transient texture links.
		// Only the side facing an actual door joins, never the whole footprint.
		if ( _placedObjectAnchorByMapCoord.TryGetValue( neighbor, out var anchor ) &&
			_placedObjectsByAnchor.TryGetValue( anchor, out var placed ) )
			foreach ( var link in placed.BuildingLinks )
				if ( link.Coord.X == tx && link.Coord.Y == ty && link.ExtraConnections == direction )
					return true;
		return IsPathConnectionTile( neighbor.X, neighbor.Y );
	}

	private PathTileState GetPathTileState( Vector2I coord )
	{
		if ( _pathTileStatesByMapCoord.TryGetValue( coord, out var state ) )
			return state;

		return new PathTileState( TerrainPathTileKind.Normal, TerrainPathConnectionFlags.None );
	}

	private static Vector2I GetNeighborCoord( int tx, int ty, TerrainPathConnectionFlags direction )
	{
		return direction switch
		{
			TerrainPathConnectionFlags.North => new Vector2I( tx, ty - 1 ),
			TerrainPathConnectionFlags.West => new Vector2I( tx + 1, ty ),
			TerrainPathConnectionFlags.South => new Vector2I( tx, ty + 1 ),
			TerrainPathConnectionFlags.East => new Vector2I( tx - 1, ty ),
			_ => new Vector2I( tx, ty ),
		};
	}

	// Raycast the same four triangles as BuildFloorTileMesh. On hills the
	// intersection with y=0 can be several tiles behind the visible cursor.
	// Only inspect tiles between the highest and lowest registered corners.
	private bool PickFloor( Vector3 origin, Vector3 direction, out Vector2I tile, out Vector3 centre )
	{
		tile = default;
		centre = default;
		const float size = TileGrid.TileWorldSize;
		float t0 = (_floorMinY - origin.Y) / direction.Y;
		float t1 = (_floorMaxY - origin.Y) / direction.Y;
		if ( Math.Max( t0, t1 ) < 0 ) return false;
		var a = origin + direction * Math.Max( 0, Math.Min( t0, t1 ) );
		var b = origin + direction * Math.Max( t0, t1 );
		int firstX = Math.Max( 0, _bbMinTx + Mathf.FloorToInt( -Math.Max( a.Z, b.Z ) / size ) );
		int lastX = Math.Min( TileGrid.Width - 1, _bbMinTx + Mathf.FloorToInt( -Math.Min( a.Z, b.Z ) / size ) );
		int firstY = Math.Max( 0, _bbMinTy + Mathf.FloorToInt( Math.Min( a.X, b.X ) / size ) );
		int lastY = Math.Min( TileGrid.Height - 1, _bbMinTy + Mathf.FloorToInt( Math.Max( a.X, b.X ) / size ) );
		float closest = float.PositiveInfinity;
		for ( int tx = firstX; tx <= lastX; ++tx )
		for ( int ty = firstY; ty <= lastY; ++ty )
		{
			var cell = new Vector2I( tx, ty );
			if ( !_floorTilesByMapCoord.TryGetValue( cell, out var f ) && !TryGetRestoredFloor( cell, out f ) )
				continue;
			float x = (ty - _bbMinTy) * size, z = -(tx - _bbMinTx) * size;
			var nw = new Vector3( x, f.Y00, z );
			var ne = new Vector3( x + size, f.Y10, z );
			var sw = new Vector3( x, f.Y01, z - size );
			var se = new Vector3( x + size, f.Y11, z - size );
			var mid = (nw + ne + sw + se) * 0.25f;
			float previous = closest;
			Test( nw, ne, mid );
			Test( ne, se, mid );
			Test( se, sw, mid );
			Test( sw, nw, mid );
			if ( closest >= previous ) continue;
			tile = cell;
			centre = mid;
		}
		return float.IsFinite( closest );

		void Test( Vector3 p, Vector3 q, Vector3 r )
		{
			var hit = Geometry3D.RayIntersectsTriangle( origin, direction, p, q, r );
			if ( hit.VariantType == Variant.Type.Vector3 )
				closest = Math.Min( closest, origin.DistanceSquaredTo( hit.AsVector3() ) );
		}
	}

	private bool TryMouseToTerrainTileLocal( Camera3D camera, Vector2 mousePosition, out Vector2I mapCoord, out Vector3 localCenter )
	{
		mapCoord = default;
		localCenter = default;
		if ( _floorTilesByMapCoord.Count == 0 )
			return false;

		var rayOrigin = camera.ProjectRayOrigin( mousePosition );
		var rayDirection = camera.ProjectRayNormal( mousePosition ).Normalized();
		var inverse = _sceneRoot.GlobalTransform.AffineInverse();
		var localOrigin = inverse * rayOrigin;
		var localTarget = inverse * ( rayOrigin + rayDirection * 1000f );
		var localDirection = ( localTarget - localOrigin ).Normalized();

		if ( Mathf.Abs( localDirection.Y ) < 0.0001f )
			return false;

		if ( PickFloor( localOrigin, localDirection, out mapCoord, out localCenter ) ) return true;

		// Retain the plane for gaps where the map supplies no floor mesh.
		float t = -localOrigin.Y / localDirection.Y;
		if ( t < 0f )
			return false;

		var hit = localOrigin + localDirection * t;
		const float tileSize = TileGrid.TileWorldSize;
		int relativeTy = Mathf.FloorToInt( hit.X / tileSize );
		int relativeTx = Mathf.FloorToInt( -hit.Z / tileSize );
		int tx = _bbMinTx + relativeTx;
		int ty = _bbMinTy + relativeTy;

		if ( (uint)tx >= TileGrid.Width || (uint)ty >= TileGrid.Height )
			return false;

		mapCoord = new Vector2I( tx, ty );
		localCenter = new Vector3(
			( relativeTy + 0.5f ) * tileSize,
			0f,
			-( relativeTx + 0.5f ) * tileSize );
		return true;
	}


	private static void AddDirtyPathTileSet( HashSet<Vector2I> dirty, Vector2I coord )
	{
		dirty.Add( coord );
		dirty.Add( new Vector2I( coord.X, coord.Y - 1 ) );
		dirty.Add( new Vector2I( coord.X + 1, coord.Y - 1 ) );
		dirty.Add( new Vector2I( coord.X + 1, coord.Y ) );
		dirty.Add( new Vector2I( coord.X + 1, coord.Y + 1 ) );
		dirty.Add( new Vector2I( coord.X, coord.Y + 1 ) );
		dirty.Add( new Vector2I( coord.X - 1, coord.Y + 1 ) );
		dirty.Add( new Vector2I( coord.X - 1, coord.Y ) );
		dirty.Add( new Vector2I( coord.X - 1, coord.Y - 1 ) );
	}

	private static ArrayMesh BuildFloorTileMesh( float x0, float x1, float z0, float z1, float y00, float y10, float y01, float y11 )
	{
		float yc = ( y00 + y10 + y01 + y11 ) * 0.25f;
		var vertices = new[]
		{
			new Vector3( x0, y00, z0 ),
			new Vector3( x1, y10, z0 ),
			new Vector3( x0, y01, z1 ),
			new Vector3( x1, y11, z1 ),
			new Vector3( ( x0 + x1 ) * 0.5f, yc, ( z0 + z1 ) * 0.5f ),
		};
		var uvs = new[]
		{
			new Vector2( 0f, 0f ),
			new Vector2( 1f, 0f ),
			new Vector2( 0f, 1f ),
			new Vector2( 1f, 1f ),
			new Vector2( 0.5f, 0.5f ),
		};
		var indices = new[] { 0, 1, 4, 1, 3, 4, 3, 2, 4, 2, 0, 4 };

		var arrays = new Godot.Collections.Array();
		arrays.Resize( (int)Mesh.ArrayType.Max );
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.TexUV] = uvs;
		arrays[(int)Mesh.ArrayType.Normal] = RecalculateQuadNormals( vertices, indices );
		arrays[(int)Mesh.ArrayType.Color] = BuildWhiteVertexColors( vertices.Length );
		arrays[(int)Mesh.ArrayType.Index] = indices;

		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, arrays );
		return mesh;
	}

	private static Vector3[] RecalculateQuadNormals( IReadOnlyList<Vector3> vertices, IReadOnlyList<int> indices )
	{
		var normals = new Vector3[vertices.Count];
		for ( int i = 0; i + 2 < indices.Count; i += 3 )
		{
			int ia = indices[i];
			int ib = indices[i + 1];
			int ic = indices[i + 2];
			var normal = ( vertices[ib] - vertices[ia] ).Cross( vertices[ic] - vertices[ia] ).Normalized();
			normals[ia] += normal;
			normals[ib] += normal;
			normals[ic] += normal;
		}

		for ( int i = 0; i < normals.Length; i++ )
		{
			if ( normals[i].LengthSquared() <= 0.000001f )
				normals[i] = Vector3.Up;
			else
				normals[i] = normals[i].Normalized();
		}

		return normals;
	}

	private static Color[] BuildWhiteVertexColors( int count )
	{
		var colors = new Color[count];
		for ( int i = 0; i < colors.Length; i++ )
			colors[i] = Colors.White;
		return colors;
	}

	private enum PathTextureFamily
	{
		Isolated,
		DeadEnd,
		Straight,
		CornerRound,
		TJunctionOneCornerL,
		TJunctionOneCornerR,
		TJunctionPlain,
		TJunctionFilled,
		EdgeFilled,
		CrossPlain,
		Center,
		Center3CFilled,
		Dark,
		QueueStub,
		QueuePathEnd,
		QueueStraight,
		QueueCorner,
	}

	private readonly record struct PathVisualSelection( PathTextureFamily Family, int RotationTurns = 0);
	private readonly record struct ResolvedPathTexture( ShaderMaterial? Material, string TextureSuffix, int RotationTurns );

	private sealed class PathTextureTable
	{
		private readonly string _levelName;
		private readonly ImageTexture?[] _textures = new ImageTexture?[22];
		private readonly string?[] _textureNames = new string?[22];
		private readonly ImageTexture?[] _queueTextures = new ImageTexture?[4];
		private readonly string?[] _queueTextureNames = new string?[4];
		private readonly Dictionary<long, ShaderMaterial> _materialCache = new();

		private PathTextureTable( string levelName )
		{
			_levelName = levelName;
		}

		public ResolvedPathTexture ResolveTexture( PathVisualSelection selection, int tx, int ty )
		{
			if ( TryResolveQueueTextureIndex( selection.Family, out int queueIndex ) )
			{
				if ( queueIndex < 0 || queueIndex >= _queueTextures.Length )
					return new ResolvedPathTexture( null, "missing_queue", selection.RotationTurns );

				var queueTexture = _queueTextures[queueIndex];
				if ( queueTexture == null )
					return new ResolvedPathTexture( null, GetTextureSuffix( _queueTextureNames, queueIndex ), selection.RotationTurns );

				return new ResolvedPathTexture(
					GetOrCreateMaterial( queueIndex + 100, queueTexture, selection.RotationTurns ),
					GetTextureSuffix( _queueTextureNames, queueIndex ),
					selection.RotationTurns );
			}

			int index = ResolveTextureIndex( selection.Family, tx, ty );
			if ( index < 0 || index >= _textures.Length )
				return new ResolvedPathTexture( null, "missing", selection.RotationTurns );

			var texture = _textures[index];
			if ( texture == null )
				return new ResolvedPathTexture( null, GetTextureSuffix( _textureNames, index ), selection.RotationTurns );

			return new ResolvedPathTexture(
				GetOrCreateMaterial( index, texture, selection.RotationTurns ),
				GetTextureSuffix( _textureNames, index ),
				selection.RotationTurns );
		}

		public static PathTextureTable? Load( string levelName )
		{
			if ( string.IsNullOrWhiteSpace( levelName ) )
				return null;

			string? tctPath = ResolveTctPath( levelName );
			if ( tctPath == null )
			{
				GD.PrintErr( $"[LevelLoader] Missing .tct path table for level '{levelName}'" );
				return null;
			}

			var bytes = OpenTP.Common.GlobalNamespace.FileSystem.ReadAllBytes( tctPath );
			var text = Encoding.ASCII.GetString( bytes );
			var entries = ParseSectionEntries( text, "PathTex" );
			var queueEntries = ParseSectionEntries( text, "QueueTex" );
			if ( entries.Count == 0 )
			{
				GD.PrintErr( $"[LevelLoader] No PathTex section found in {tctPath}" );
				return null;
			}

			var table = new PathTextureTable( levelName );
			for ( int index = 0; index < table._textures.Length; index++ )
			{
				if ( !entries.TryGetValue( index, out var fileName ) )
					continue;

				var texture = TryLoadPathTexture( levelName, fileName );
				if ( texture == null )
					continue;

				table._textures[index] = texture;
				table._textureNames[index] = fileName;
			}

			foreach ( var (index, fileName) in queueEntries )
			{
				if ( index < 0 || index >= table._queueTextures.Length )
					continue;

				var texture = TryLoadPathTexture( levelName, fileName );
				if ( texture == null )
					continue;

				table._queueTextures[index] = texture;
				table._queueTextureNames[index] = fileName;
			}

			return table;
		}

		private static string? ResolveTctPath( string levelName )
		{
			var fs = OpenTP.Common.GlobalNamespace.FileSystem;
			var capitalized = levelName.Length > 0
				? char.ToUpperInvariant( levelName[0] ) + levelName[1..]
				: levelName;
			foreach ( var candidate in new[]
			{
				$"levels/{levelName}/terrain/{levelName}.tct",
				$"levels/{levelName}/terrain/{capitalized}.tct",
				$"terrain/{levelName}.tct",
			} )
			{
				if ( fs.FileExists( candidate ) )
					return candidate;
			}

			return null;
		}

		private static Dictionary<int, string> ParseSectionEntries( string text, string sectionName )
		{
			var result = new Dictionary<int, string>();
			string? activeSection = null;
			foreach ( var rawLine in text.Split( '\n' ) )
			{
				var line = rawLine.Trim();
				if ( line.Length == 0 || line.StartsWith( "#" ) )
					continue;

				if ( !char.IsDigit( line[0] ) )
				{
					activeSection = line;
					continue;
				}

				if ( !string.Equals( activeSection, sectionName, StringComparison.OrdinalIgnoreCase ) )
					continue;

				var parts = line.Split( '\t', StringSplitOptions.RemoveEmptyEntries );
				if ( parts.Length < 2 )
					parts = line.Split( ' ', StringSplitOptions.RemoveEmptyEntries );

				if ( parts.Length < 2 || !int.TryParse( parts[0], out int index ) )
					continue;

				result[index] = parts[1].Trim();
			}

			return result;
		}

		private static ImageTexture? TryLoadPathTexture( string levelName, string fileName )
		{
			foreach ( var candidate in new[]
			{
				$"levels/{levelName}/terrain.wad/pathtex/{fileName}",
				$"levels/{levelName}/terrain/pathtex/{fileName}",
			} )
			{
				if ( !TpiLoader.TextureExists( candidate ) )
					continue;

				var texture = TpiLoader.LoadTexture( candidate );
				if ( texture != null )
					return texture;
			}

			return null;
		}


		private ShaderMaterial CreatePathTileMaterial( ImageTexture texture )
		{
			var material = SurfaceMaterials.Create( texture );
			material.SetShaderParameter( "RotateTexture180", false );
			material.SetShaderParameter( "RotateQuarterTurns", 0 );
			material.SetShaderParameter( "HoverBrightness", 1.0f );
			material.SetShaderParameter( "TileBrightness", 1.0f );
			return material;
		}

		private int ResolveTextureIndex( PathTextureFamily family, int tx, int ty )
		{
			return family switch
			{
				PathTextureFamily.Isolated => 0,       // jpa_squ1
				PathTextureFamily.DeadEnd => 1,        // jpa_end1
				PathTextureFamily.Straight => 2,       // jpa_str1
				PathTextureFamily.TJunctionPlain => 4, // jpa_tju1
				PathTextureFamily.CrossPlain => 5,     // jpa_xrd1
				PathTextureFamily.TJunctionFilled => 6,// jpa_tju2
				PathTextureFamily.TJunctionOneCornerL => 7, // jpa_tju3
				PathTextureFamily.CornerRound => 9,    // jpa_cnr1
				PathTextureFamily.EdgeFilled => 10,	   // jpa_edg1
				PathTextureFamily.Center3CFilled => 11,	   // jpa_icn1
				PathTextureFamily.Center => 13,     // jpa_ctr1
				PathTextureFamily.TJunctionOneCornerR => 15, // jpa_tju4
				PathTextureFamily.Dark => 21, // dark
				_ => 0,
			};
		}

		private bool TryResolveQueueTextureIndex( PathTextureFamily family, out int index )
		{
			string? suffix = family switch
			{
				PathTextureFamily.QueueStub => "que4",
				PathTextureFamily.QueuePathEnd => "que3",
				PathTextureFamily.QueueStraight => "que1",
				PathTextureFamily.QueueCorner => "que2",
				_ => null,
			};

			if ( suffix == null )
			{
				index = -1;
				return false;
			}

			index = FindTextureIndexBySuffix( _queueTextureNames, suffix );
			if ( index >= 0 )
				return true;

			index = family switch
			{
				PathTextureFamily.QueueStub => 0,
				PathTextureFamily.QueuePathEnd => 1,
				PathTextureFamily.QueueStraight => 2,
				PathTextureFamily.QueueCorner => 3,
				_ => -1,
			};
			return index >= 0;
		}

		private ShaderMaterial GetOrCreateMaterial( int index, ImageTexture texture, int rotationTurns )
		{
			long key = ( (long)index << 32 ) | (uint)rotationTurns;
			if ( _materialCache.TryGetValue( key, out var cached ) )
				return cached;

			var material = CreatePathTileMaterial( texture );
			material.SetShaderParameter( "RotateTexture180", false );
			material.SetShaderParameter( "RotateQuarterTurns", rotationTurns );
			_materialCache[key] = material;
			return material;
		}

		private static int FindTextureIndexBySuffix( IReadOnlyList<string?> names, string suffix )
		{
			for ( int index = 0; index < names.Count; index++ )
			{
				string? fileName = names[index];
				if ( string.IsNullOrWhiteSpace( fileName ) )
					continue;

				string stem = System.IO.Path.GetFileNameWithoutExtension( fileName );
				if ( stem.EndsWith( suffix, StringComparison.OrdinalIgnoreCase ) )
					return index;
			}

			return -1;
		}

		private static string GetTextureSuffix( IReadOnlyList<string?> names, int index )
		{
			string? fileName = index >= 0 && index < names.Count ? names[index] : null;
			if ( string.IsNullOrWhiteSpace( fileName ) )
				return $"idx{index}";

			return System.IO.Path.GetFileNameWithoutExtension( fileName );
		}
	}
}
