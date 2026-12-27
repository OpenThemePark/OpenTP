using Godot;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.World;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public partial class LevelLoader
{
	internal bool IsCircuitSite( Node3D root ) => IsFixedQueueRide( root ) && FixedRideId( root.Name ) is 1160 or 3150;

	// World stations share the same position adjustments (005251bb..00525256).
	// Match the exact SAM for the current island before selecting a controller.
	internal bool IsWorldKart( TpiObjectInfo info ) => IsWorldPark && !info.IsSpecial && info.HasQueue &&
		info.SupplementalMeshes.Length > 0 && (CurrentLevel, info.Id, info.Bumper?.WhichTrackType, info.Bumper?.BumperType) switch
		{
			("jungle", 1150, 1, -4) or ("hallow", 2150, 1, -7) => info.SupplementalMeshes.Length >= 4,
			("space", 3150, 1, -9) => info.SupplementalMeshes.Length >= 5,
			("fantasy", 4150, 1, -10) => info.SupplementalMeshes.Length >= 2,
			("jungle", 1160, 2, -5) or ("hallow", 2160, 2, -8) or
				("space", 3160, 2, -12) or ("fantasy", 4160, 2, -13) => true,
			_ => false
		};

	// tp.exe 005458fd..0054591b copies four water templates identical
	// except for their IDs. 00549701, 00549abf and 0054b986 dispatch them
	// together. Keep the island's real type in the SAM and station binding.
	internal int BumperController( TpiObjectInfo info ) =>
		// Kart templates -4, -7, -9 and -10 share all physics and controller
		// words. The model ranges (+14/+18) are resolved at Attach, not saved.
		IsWorldKart( info ) ? (info.Bumper!.WhichTrackType == 2 ? -5 : -4) : info.Bumper!.BumperType;

	// tp.exe 0052783c..005278d7 and 005251bb..00525256 use the ride's
	// stored origin and angle. The minimum corner moves after a quarter turn.
	private NativeKartTrack.Station? WorldKartStation( TpiObjectInfo info, Vector2I anchor )
	{
		var origin = PlacementValidator.ShapeOrigin( info );
		var tile = anchor + new Vector2I( origin.X, origin.Y ) - ParkShadeOrigin;
		if ( tile.X is < 0 or >= 127 || tile.Y is < 0 or >= 127 ) return null;
		return NativeKartTrack.Locate( new NativeCell( (byte)tile.Y, (byte)tile.X ), AngleOfTurns( info.PlacementTurns ) );
	}

	private static HashSet<Vector2I> WorldKartExclusions( TpiObjectInfo info, Vector2I anchor )
	{
		var blocked = PlacementValidator.GetPlacedShapeCells( info, anchor.X, anchor.Y )
			.Select( c => new Vector2I( c.TileX, c.TileY ) ).ToHashSet();
		blocked.UnionWith( ParkCursorController.CircuitDoorTiles( info, anchor ) );
		return blocked;
	}

	internal bool CanDraftWorldKart( TpiObjectInfo info, Vector2I anchor )
	{
		if ( WorldKartStation( info, anchor ) is not { } station ) return false;
		var blocked = WorldKartExclusions( info, anchor );
		return CanAddCircuitSection( station.Forward, blocked ) && CanAddCircuitSection( station.Return, blocked );
	}

	internal bool CanAddCircuitSection( NativeCell cell, HashSet<Vector2I> blocked )
	{
		var corner = ParkShadeOrigin + new Vector2I( cell.Y, cell.X );
		Vector2I[] tiles = [corner, corner + Vector2I.Right, corner + Vector2I.Down, corner + Vector2I.One];
		return !blocked.Overlaps( tiles ) && _terrainModule.CanReserve( tiles ) &&
			tiles.All( t => !_terrainModule.IsNormalPath( t ) && ParkShadeAt( t ) >= 1 );
	}

	// Preview only. Registering a ride here would let its script, finance and
	// automatic saves see a station before a circuit has been confirmed.
	internal bool DraftWorldKart( ParkCursorController cursor, IGameObject definition, Vector2I anchor )
	{
		if ( cursor.HasNode( "KartBuilder" ) || definition.Metadata is not { } info || !IsWorldKart( info ) ||
			WorldKartStation( info, anchor ) is not { } station || Finance == null ) return false;
		var footprint = PlacementValidator.GetPlacedShapeCells( info, anchor.X, anchor.Y );
		var placement = ResolvePlacementAnchor( footprint, anchor );
		if ( !_terrainModule.TryGetTerrainTileWorldCenter( placement.AnchorTile.X, placement.AnchorTile.Y, out var centre ) )
			return false;
		if ( !_placementTemplateByObjectId.TryGetValue( definition.Id, out var template ) || !IsInstanceValid( template ) )
			template = BuildPlacementTemplate( definition, GetOrBuildTerrainTextureCache() );
		if ( template == null || TrackPieces( info.Id ) is not { } pieces ) return false;
		var preview = (Node3D)template.Duplicate( 0 );
		preview.Name = "KartStationDraft";
		preview.ProcessMode = ProcessModeEnum.Disabled;
		AddChild( preview );
		preview.Rotate( Vector3.Up, info.PlacementTurns * Mathf.Pi / 2 );
		preview.GlobalPosition = AlignModelOrigin( preview, ResolvePlacedObjectWorldPosition( footprint, centre, placement ),
			footprint, info.PlacementTurns );
		var editor = new KartBuilder { Name = "KartBuilder" };
		cursor.AddChild( editor );
		editor.Start( this, _terrainModule, preview, new KartTrackDraft( station, BumperController( info ) ), pieces,
			track =>
			{
				if ( !Bumpers.HasTrackSpace( track ) || !_terrainModule.CanPlaceObject( info, anchor.X, anchor.Y ) ||
					!cursor.CanStartStationQueue( info, anchor ) || PlaceCatalogueBuilding( definition, anchor ) is not { } root )
					return false;
				// Each reserved 2x2 section belongs to the placed instance, not its
				// catalogue id (0053886b..005388fb, 0052aa11..0052aaa8).
				InstallCircuit( root, anchor, track, pieces );
				Finance.PayObject( info );
				cursor.StartSpecialQueue( info, anchor );
				cursor.BeginQueue( anchor );
				UiSoundPlayer.Play( UiSoundPlayer.UiSound.LayRide );
				return true;
			}, WorldKartExclusions( info, anchor ), ParkFinance.CataloguePrice( info ) );
		return true;
	}

	// Both fixed stations are unrotated. Their SAM stencils include the
	// decorative building, so take the low corner, not its visual centre.
	private NativeKartTrack.Station? CircuitStation( Node3D root )
	{
		var cells = root.GetMeta( SpecialFootprintMeta ).AsGodotArray<Vector2I>();
		int x = cells.Min( c => c.Y ) - _bbMinTy;
		int y = cells.Min( c => c.X ) - _bbMinTx;
		if ( x is < 0 or >= 127 || y is < 0 or >= 127 || !Mathf.IsZeroApprox( root.Rotation.Y ) ) return null;
		return NativeKartTrack.Locate( new NativeCell( (byte)x, (byte)y ), 0 );
	}

	private bool BeginCircuit( ParkCursorController cursor, Node3D root, TpiObjectInfo info, Vector2I anchor, Func<bool> buy )
	{
		if ( cursor.GetNodeOrNull( "KartBuilder" ) != null || CircuitStation( root ) is not { } station ||
			TrackPieces( info.Id ) is not { } pieces ) return false;
		var editor = new KartBuilder { Name = "KartBuilder" };
		cursor.AddChild( editor );
		editor.Start( this, _terrainModule, root, new KartTrackDraft( station, info.Bumper!.BumperType ), pieces,
			track =>
			{
				if ( !Bumpers.HasTrackSpace( track ) || !buy() ) return false;
				InstallCircuit( root, anchor, track, pieces );
				cursor.BeginQueue( anchor );
				return true;
			} );
		return true;
	}

	// Track sections are separate from the station model. Do not copy the
	// kart end caps that would put a barrier across every interior seam.
	private Node3D? TrackPieces( int id )
	{
		var ride = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == id );
		if ( ride == null || string.IsNullOrEmpty( ride.WadPath ) ) return null;
		var textures = new Dictionary<string, ImageTexture>( GetOrBuildTerrainTextureCache(), StringComparer.OrdinalIgnoreCase );
		foreach ( var entry in GetOrLoadWadTextureCache( ride.WadPath ) ) textures[entry.Key] = entry.Value;
		var templates = new Node3D { Name = "TrackTemplates", Visible = false };
		foreach ( string suffix in new[] { "s", "b", "b2" } )
		{
			var file = (ride.Metadata?.Bumper?.WhichTrackType == 1 ? "gk_" : "wr_") + $"trck{suffix}.MD2";
			string path = ResolveVfsPath( $"{ride.WadPath}/{file}" );
			if ( !_fs.FileExists( path ) ) { templates.Free(); return null; }
			var model = new OpenTP.ModelFile( new MemoryStream( _fs.ReadAllBytes( path ) ) );
			foreach ( var mesh in model.Meshes )
				if ( mesh.Name.StartsWith( "gk_trkend", StringComparison.OrdinalIgnoreCase ) ||
					IsWorldPark && id == 2150 && mesh.Name is "hk_end01" or "hk_end02" ||
					IsWorldPark && id is 3150 or 4150 && mesh.Name is "end01" or "end02" or "END01" or "END02" ) mesh.Indices = [];
			if ( !SpawnModel( model, suffix, textures, templates, out _ ) )
			{
				templates.Free();
				return null;
			}
		}
		return templates;
	}

	// The shipped B and B2 curves both connect +X and +Y. Use the order
	// through the bend to choose the water surface's direction.
	internal void DrawCircuit( Node3D holder, Node3D templates, IReadOnlyList<NativeCell> path, bool closed, float height )
	{
		for ( int i = 2; i < path.Count; ++i )
		{
			var here = path[i];
			var previous = path[i-1];
			var next = i+1 < path.Count ? path[i+1] : closed ? path[0] : here;
			var back = new Vector2I( previous.X - here.X, previous.Y - here.Y );
			var ahead = i+1 == path.Count && !closed ? -back : new Vector2I( next.X - here.X, next.Y - here.Y );
			var bend = back + ahead;
			int quarter = bend == Vector2I.Zero ? (back.X == 0 ? 0 : 1)
				: bend.Y > 0 ? (bend.X > 0 ? 0 : 1) : (bend.X > 0 ? 3 : 2);
			int index = bend == Vector2I.Zero ? 0 : back.X * ahead.Y > back.Y * ahead.X ? 1 : 2;
			var copy = (Node3D)templates.GetChild( index ).Duplicate( 0 );
			var turn = new Basis( Vector3.Up, quarter * Mathf.Pi / 2 );
			var centre = new Vector3( (here.X + 1) * 10, SectionHeight( here, height ), -(here.Y + 1) * 10 );
			copy.Transform = new Transform3D( turn, centre - turn * new Vector3( 10, 0, -10 ) ) * copy.Transform;
			holder.AddChild( copy );
		}
	}

	// 00685b70 -> 0065d0d0 -> 004c3710. The horizontal piece stands
	// at the midrange of the nine corner heights, as for any 2x2 object.
	private float SectionHeight( NativeCell cell, float fallback )
	{
		Span<float> corners = stackalloc float[9];
		for ( int i = 0; i < 9; i++ )
		{
			var point = ToGlobal( new Vector3( (cell.X + i % 3) * TileGrid.TileWorldSize, 0,
				-(cell.Y + i / 3) * TileGrid.TileWorldSize ) );
			if ( !TryGetTerrainHeightAtWorldXZ( point.X, point.Z, out corners[i] ) ) return fallback;
		}
		return NativeKartLand.ModelHeight( corners ) + PlacedObjectLiftY;
	}

	// An unopened special has no reservation in the placement grid yet.
	// Keep its footprint free, and leave the two first approach cells
	// outside the station's *2N* doors clear for the queue and exit.
	internal HashSet<Vector2I> CircuitExclusions( NativeKartTrack.Station station )
	{
		var blocked = new HashSet<Vector2I>();
		foreach ( var holder in new[] { "rides", "shops" } )
			foreach ( var site in GetNodeOrNull( holder )?.GetChildren().OfType<Node3D>() ?? [] )
				if ( site.HasMeta( SpecialFootprintMeta ) )
					blocked.UnionWith( site.GetMeta( SpecialFootprintMeta ).AsGodotArray<Vector2I>() );
		for ( int x = 1; x <= 2; ++x )
			blocked.Add( ParkShadeOrigin + new Vector2I( station.First.Y - 2, station.First.X + x ) );
		return blocked;
	}

	private IEnumerable<Vector2I> CircuitTiles( NativeKartTrack track )
	{
		foreach ( var section in track.Sections.Skip( 2 ) )
			for ( int i = 0; i < 4; i++ )
				yield return ParkShadeOrigin + new Vector2I( section.Tile.Y + (i >> 1), section.Tile.X + (i & 1) );
	}

	private void InstallCircuit( Node3D root, Vector2I anchor, NativeKartTrack track, Node3D templates )
	{
		var route = new CircuitLayout { Name = "Circuit", Track = track };
		root.AddChild( route );
		route.GlobalTransform = GlobalTransform;
		if ( IsWorldPark && CurrentLevel is "hallow" or "space" && track.Type == -4 )
			RegisterKartStation( root, route );
		DrawCircuit( route, templates, track.Sections.Select( s => s.Tile ).ToArray(), true, root.Position.Y );
		foreach ( var section in track.Sections.Skip( 2 ) )
		{
			float height = SectionHeight( section.Tile, root.Position.Y );
			for ( int i = 0; i < 4; ++i )
				route.Heights[new( section.Tile.X + (i & 1), section.Tile.Y + (i >> 1) )] = height;
		}
		_terrainModule.Reserve( anchor, CircuitTiles( track ).ToArray() );
	}

	private bool RestoreCircuit( Node3D root, TpiObjectInfo info, Vector2I anchor, List<OpenTP.SavedTile>? path, GodotRideVM? vm )
	{
		bool world = IsWorldKart( info );
		if ( path == null || !world && vm == null ||
			(world ? WorldKartStation( info, anchor ) : CircuitStation( root )) is not { } station ||
			NativeKartTrack.TraceOrdered( station, BumperController( info ),
				path.Select( p => new NativeCell( checked((byte)p.X), checked((byte)p.Y) ) ).ToArray() ) is not { } track ||
			TrackPieces( info.Id ) is not { } pieces ) return false;
		try
		{
			var cells = CircuitTiles( track ).ToArray();
			var blocked = world ? WorldKartExclusions( info, anchor ) : CircuitExclusions( station );
			if ( blocked.Overlaps( cells ) || cells.Any( _terrainModule.IsNormalPath ) ) return false;
			_terrainModule.UnlockRestoredTiles( cells, building: true );
			if ( !_terrainModule.CanReserve( cells ) ) return false;
			if ( !world ) RegisterFixedQueueRide( root, info, anchor, vm! );
			InstallCircuit( root, anchor, track, pieces );
			return true;
		}
		finally { pieces.Free(); }
	}

	internal static NativeKartTrack? CapturedCircuit( Node3D root ) => root.GetNodeOrNull<CircuitLayout>( "Circuit" )?.Track;
	internal NativeKartTrack? KartTrackOf( Node3D root ) => CapturedCircuit( root );
	internal float CircuitSurfaceY( Node3D root, Vector3 position )
	{
		var local = ToLocal( position ) / TileGrid.TileWorldSize;
		var tile = new Vector2I( Mathf.FloorToInt( local.X ), Mathf.FloorToInt( -local.Z ) );
		float height = root.GlobalPosition.Y;
		if ( root.GetNodeOrNull<CircuitLayout>( "Circuit" ) is { } route && route.Heights.TryGetValue( tile, out var y ) )
			height = ToGlobal( new Vector3( 0, y, 0 ) ).Y;
		return height + (KartTrackOf( root )?.Type == -5 ? 3.5f : 5f);
	}
	internal void SetCircuitAnimation( Node3D root, bool running )
	{
		if ( root.GetNodeOrNull<CircuitLayout>( "Circuit" ) is { } route )
			route.SetMeta( "running", running );
	}
}

internal sealed partial class CircuitLayout : Node3D
{
	public List<OpenTP.SavedTrackAddon> Addons { get; } = [];
	public Dictionary<Vector2I, float> Heights { get; } = [];
	public NativeKartTrack Track { get; init; } = null!;
}
