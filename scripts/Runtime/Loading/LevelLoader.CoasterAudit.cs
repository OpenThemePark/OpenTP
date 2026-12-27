#if DEBUG
using Godot;
using System.Linq;

public partial class LevelLoader
{
	// On a disposable park, exercise the regular station, released footprint and rail renderer.
	// Keep the game cursor and campaign progression out of this geometry measurement.
	public Node3D? DebugCatalogueTrack( string file, int turns, Vector2I seed )
	{
		if ( !CoasterDesigns().Contains( file ) || ReadCoaster( file ) is not { } design ) return null;
		var definition = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == design.ObjectId );
		if ( definition?.Metadata == null ) return null;
		var info = definition.Metadata.Turned( turns );
		var rotated = new TpiGameObject( definition.SubDir, definition.WadName, definition.WadPath, info );
		var previous = ChosenCoasterDesign;
		try
		{
			ChosenCoasterDesign = file;
			for ( int i = 0; i < 128 * 128; i++ )
			{
				int x = (seed.X + i / 128) % 128, y = (seed.Y + i % 128) % 128;
				var anchor = new Vector2I( x, y );
				if ( !_terrainModule.CanPlaceObject( info, x, y ) ||
					!_terrainModule.CanReserve( CoasterPlan( info, anchor ).Cells ) ) continue;
				var site = SpawnPlacedCatalogObject( rotated, anchor );
				if ( site == null || !BuildChosenCoaster( site, info.Id, anchor, turns ) )
					throw new System.InvalidOperationException( $"Cannot build {info.Id} on valid tile {anchor}" );
				GD.Print( $"CATALOGUE {design.NameFirst} {design.NameSecond} type {info.Id} turns {turns} anchor {anchor}" );
				var track = TrainOf( site )?.GetParent<Node3D>();
				if ( track == null ) throw new System.InvalidOperationException( $"No train on {info.Id}" );
				track.SetMeta( "audit_station", site );
				return track;
			}
			return null;
		}
		finally { ChosenCoasterDesign = previous; }
	}
	// Exercise the exact first four points from the hand-built editor, on an
	// unreserved station footprint. The placement is disposable, no park writes.
	public Node3D? DebugInitialCoaster( int type, int turns, Vector2I seed )
	{
		var definition = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == type );
		if ( definition?.Metadata == null ) return null;
		var info = definition.Metadata.Turned( turns );
		var rotated = new TpiGameObject( definition.SubDir, definition.WadName, definition.WadPath, info );
		var previous = ChosenCoasterDesign;
		bool own = BuildOwnTrack;
		try
		{
			ChosenCoasterDesign = null;
			BuildOwnTrack = true;
			for ( int i = 0; i < 128 * 128; i++ )
			{
				int x = (seed.X + i / 128) % 128, y = (seed.Y + i % 128) % 128;
				var anchor = new Vector2I( x, y );
				if ( !_terrainModule.CanPlaceObject( info, x, y ) ||
					!_terrainModule.CanReserve( CoasterPlan( info, anchor ).Cells ) ) continue;
				if ( StationPylons( info, anchor ) is not [var approach, var left, var right] ) return null;
				var site = SpawnPlacedCatalogObject( rotated, anchor );
				if ( site == null ) return null;
				var points = CatalogueStation( site, type );
				if ( points.Length != 3 ) throw new System.InvalidOperationException( $"Missing station markers for {type}" );
				var tiles = points.Select( MapTileAt ).Prepend( approach ).ToArray();
				var away = (left - right).Sign();
				GD.Print( $"DRAFT {type} turn {turns} at {anchor} support tiles {tiles[1]} and {tiles[3]}, expected {left + away} and {right - away}" );
				ShowTrackDraft( type, anchor, tiles.Select( t => (t, 0, float.NaN, 0) ).ToList(), false, points );
				_draft!.SetMeta( "audit_station", site );
				_draft.SetMeta( "audit_fit", tiles[1] == left + away && tiles[3] == right - away );
				return _draft;
			}
			return null;
		}
		finally { ChosenCoasterDesign = previous; BuildOwnTrack = own; }
	}

	// Rotate the same legal 3-8-3 dip with the station. No reservation or purchase.
	public Node3D? DebugRotatedDip( int type, int turns, Vector2I seed )
	{
		var info = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == type )?.Metadata?.Turned( turns );
		if ( info == null ) return null;
		bool own = BuildOwnTrack;
		string? previous = ChosenCoasterDesign;
		try
		{
			BuildOwnTrack = true;
			ChosenCoasterDesign = null;
			for ( int i = 0; i < 128 * 128; i++ )
			{
				var anchor = new Vector2I( (seed.X + i / 128) % 128, (seed.Y + i % 128) % 128 );
				if ( !_terrainModule.CanPlaceObject( info, anchor.X, anchor.Y ) ||
					!_terrainModule.CanReserve( CoasterPlan( info, anchor ).Cells ) ||
					StationPylons( info, anchor ) is not [var approach, var left, var right] ) continue;
				var direction = (right - left).Sign();
				var first = right + direction * (type == 1185 ? 4 : 7);
				var tiles = new[] { 0, 3, 11, 14 }.Select( d => first + direction * d ).ToArray();
				if ( !_terrainModule.CanReserve( tiles ) ) continue;
				if ( DebugInitialCoaster( type, turns, anchor ) is not { } initial ||
					initial.GetMeta( "audit_station" ).AsGodotObject() is not Node3D site ) return null;
				var points = CatalogueStation( site, type );
				if ( MapTileAt( points[2] ) != right + direction ) return null;
				var track = points.Select( MapTileAt ).Prepend( approach ).Select( tile => (tile, 0, float.NaN, 0) ).ToList();
				int high = System.Math.Min( 3, PylonRulesOf( type ).MaxStacked - 1 );
				track.AddRange( tiles.Select( (tile, k) => (tile, k is 0 or 3 ? high : 0, float.NaN, 0) ) );
				ShowTrackDraft( type, anchor, track, false, points );
				_draft!.SetMeta( "audit_station", site );
				_draft.SetMeta( "audit_high", high );
				return _draft;
			}
			return null;
		}
		finally { BuildOwnTrack = own; ChosenCoasterDesign = previous; }
	}

	// Disposable four-point stress case. Keep the editor in charge of reach,
	// free tiles, angle limits, loft and preview just as for real clicks.
	public CoasterBuilder? DebugManualCoaster( int type, Vector2I seed )
	{
		var info = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == type )?.Metadata;
		if ( info == null ) return null;
		int reach = type == 1185 ? 3 : 6;
		Vector2I? found = null;
		bool own = BuildOwnTrack;
		try
		{
			BuildOwnTrack = true;
			for ( int i = 0; i < 128 * 128; i++ )
			{
				var candidate = new Vector2I( (seed.X + i / 128) % 128, (seed.Y + i % 128) % 128 );
				if ( !_terrainModule.CanPlaceObject( info, candidate.X, candidate.Y ) ||
					!_terrainModule.CanReserve( CoasterPlan( info, candidate ).Cells ) ) continue;
				var first = candidate + new Vector2I( 2, 4 + reach );
				if ( !_terrainModule.CanReserve( new[] { 0, 3, 11, 14 }.Select( d => first + new Vector2I( 0, d ) ).ToArray() ) ) continue;
				found = candidate;
				break;
			}
		}
		finally { BuildOwnTrack = own; }
		if ( found == null || DebugInitialCoaster( type, 0, found.Value ) is not { } initial ) return null;
		seed = found.Value;
		var station = initial.GetMeta( "audit_station" ).AsGodotObject() as Node3D;
		if ( station == null ) return null;
		var editor = new CoasterBuilder();
		AddChild( editor );
		editor.Start( this, _terrainModule, station, info, seed, () => { } );
		return editor;
	}

	// Geometry-only World probe. Replay the return spans of the Jungle U
	// circuit in the current station frame without buying or saving a ride.
	public Node3D? DebugWorldSuspendedDraft( int type, int turns, Vector2I seed )
	{
		if ( !IsWorldPark ||
			DebugInitialCoaster( type, turns, seed ) is not { } initial ||
			initial.GetMeta( "audit_station" ).AsGodotObject() is not Node3D site ) return null;
		var points = CatalogueStation( site, type );
		var first = initial.GetMeta( "audit_knots" ).AsVector3Array();
		var centre = MapTileAt( points[1] );
		var along = (MapTileAt( points[2] ) - MapTileAt( points[0] )).Sign();
		var across = new Vector2I( along.Y, -along.X );
		var track = first.Select( v => (MapTileAt( v ), 0, float.NaN, 0) ).ToList();
		foreach ( var (a, b, level) in new[] { (7, 1, 0), (8, 6, 1), (6, 11, 1), (0, 12, 1), (-6, 10, 1), (-7, 5, 0) } )
			track.Add( (centre + along * a + across * b, level, float.NaN, 0) );
		ShowTrackDraft( type, centre, track, true, points );
		_draft?.SetMeta( "audit_station", site );
		return _draft;
	}

	public float DebugCoasterFootY( Vector2I tile ) => ToLocal( CoasterFoot( tile ) ).Y;

	public Node3D? DebugCurrentCoasterDraft() => _draft;

	public int[] DebugCoasterTypes() => CoasterDesigns().Select( file => ReadCoaster( file )!.ObjectId ).Distinct().ToArray();
}
#endif
