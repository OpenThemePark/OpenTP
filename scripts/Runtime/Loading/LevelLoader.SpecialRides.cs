using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private const string SpecialFootprintMeta = "special_footprint";
	private readonly List<(Node3D Root, GodotRideVM Vm)> _specials = new();

	// The fixed special rides and shops of a layout stand like any placed attraction: at the
	// height of their footprint, on a base shaped to the ground, and walled in until built.
	private void SettleSpecialRides()
	{
		_specials.Clear();
		foreach ( var (folder, holder) in new[] { ("rides", "rides"), ("shops", "shops") } )
			foreach ( var root in GetNodeOrNull( holder )?.GetChildren().OfType<Node3D>().ToArray() ?? [] )
				SettleSpecial( folder, root );
	}

	private void SettleSpecial( string folder, Node3D root )
	{
		string name = root.Name;
		var path = ResolveVfsPath( $"levels/{CurrentLevel}/{folder}/{name}/{name}.sam" );
		if ( !_fs.FileExists( path ) || SamLoader.LoadObject( path ) is not { IsSpecial: true } info || root.Position == Vector3.Zero )
			return;
		var shape = PlacementValidator.ParseShape( info.Shape );
		if ( shape.Count == 0 )
			return;

		// These models are centred on their origin, a tile corner of the layout. An odd number
		// of tiles then needs half a tile to sit on the grid: taken towards the tile the engine
		// offset names (not read from the exe).
		const float size = TileGrid.TileWorldSize;
		var (width, height) = PlacementValidator.GetShapeSize( info.Shape );
		root.Position += new Vector3( width % 2 * size / 2, 0, -(height % 2) * size / 2 );
		int row = Mathf.RoundToInt( -root.Position.Z / size - height / 2f ) + _bbMinTx;
		int column = Mathf.RoundToInt( root.Position.X / size - width / 2f ) + _bbMinTy;
		var cells = shape.Select( cell => new PlacementValidator.PlacedShapeCell(
			row + height - 1 - cell.Dy, column + cell.Dx, cell.Dx, cell.Dy, cell.Type ) ).ToList();

		root.Position = root.Position with { Y = FootprintHeight( cells, root.Position ) + PlacedObjectLiftY };
		ConformBaseToTerrain( root, cells, OpenFloorUnder( root, cells ) );
		var tiles = new Godot.Collections.Array<Vector2I>();
		foreach ( var cell in cells )
			tiles.Add( new Vector2I( cell.TileX, cell.TileY ) );
		root.SetMeta( SpecialFootprintMeta, tiles );
		if ( FixedRideId( name ) == info.Id )
		{
			root.SetMeta( "dbg_catalog_id", $"{folder}/{name}" );
			root.SetMeta( "dbg_catalog_wad", name );
			root.SetMeta( "dbg_catalog_subdir", folder );
		}

		if ( root.GetNodeOrNull<GodotRideVM>( $"{name}_rse" ) is { IsUnbuiltSpecial: true } vm )
		{
			WallIn( root, "Closed", tiles, standing: true );
			_specials.Add( (root, vm) );
		}
	}

	/// <summary>Whether a special ride stands on land that is still closed.</summary>
	internal bool OnClosedLand( Node3D root )
		=> root.HasMeta( SpecialFootprintMeta ) &&
		   root.GetMeta( SpecialFootprintMeta ).AsGodotArray<Vector2I>().Any( tile => ParkShadeAt( tile ) < 1f );

	// Reuse the fixed model. Register the ride only after its queue starts,
	// so it participates in SyncRides, challenges and named saves.
	internal bool IsLakeRide( Node3D root ) => root.HasMeta( SpecialFootprintMeta ) &&
		CurrentLevel == "science" && root.Name == "vict_hs";

	internal bool IsScorpionRide( Node3D root ) => root.HasMeta( SpecialFootprintMeta ) &&
		CurrentLevel == "arabian" && root.Name == "scorps";

	// The shipped RSEs for the Genie and these four Water sites use the
	// WALKON / WALKOFF passenger path and ADDHEAD. The two fixed coasters read their station markers. Leave TOUR and
	// unsupported BUMP programs out. Match both the level and the object SAM.
	private int? FixedRideId( string name ) => (CurrentLevel, name) switch
	{
		("science", "vict_hs") => 1110,
		("science", "logmill") => 1180,
		("science", "wateride") => 1160,
		("science", "tourride") => 1170,
		("arabian", "g-spnr") => 3109,
		("arabian", "scorps") => 3140,
		("arabian", "gokarts") => 3150,
		("arabian", "apcoast") => 3180,
		("water", "husky") => 2102,
		("water", "dbdrop") => 2103,
		("water", "slghswg") => 2194,
		("water", "wspout") => 2195,
		_ => null
	};

	internal bool IsFixedQueueRide( Node3D root )
		=> root.HasMeta( SpecialFootprintMeta ) && FixedRideId( root.Name ) != null;

	internal TpiObjectInfo? FixedQueueInfo( Node3D root )
	{
		if ( IsCircuitSite( root ) )
			return CatalogObject( $"rides/{root.Name}" )?.Metadata is { IsSpecial: true } track &&
				track.Id == FixedRideId( root.Name ) && (track.Id, track.Bumper?.WhichTrackType, track.Bumper?.BumperType)
					is (3150, 1, -4) or (1160, 2, -5) ? track : null;
		if ( IsLakeRide( root ) || IsScorpionRide( root ) ) return ArenaRide( root );
		if ( IsFixedQueueRide( root ) && FixedRideId( root.Name ) is int id && id is 1180 or 3180 )
			return FixedCoasterStation( root ).Length == 3 && IsTrackRide( id ) &&
				CatalogObject( $"rides/{root.Name}" )?.Metadata is { IsSpecial: true, Bumper.WhichTrackType: 3 } station &&
				station.Id == id ? station : null;
		if ( !IsFixedQueueRide( root ) || root.GetNodeOrNull<GodotRideVM>( $"{root.Name}_rse" ) is not { TakesPassengers: true } )
			return null;
		return CatalogObject( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata is
			{ IsSpecial: true } info && info.Id == FixedRideId( root.Name ) ? info : null;
	}

	internal bool CanOpenFixedQueueRide( Node3D root, ParkMissions? missions )
		=> IsFixedQueueRide( root ) && !OnClosedLand( root ) && !root.HasMeta( "footprint" ) &&
			FixedQueueInfo( root ) is { HasQueue: true } info && (!Campaign || missions?.CanOpenFixedRide( info ) == true);

	internal bool OpenFixedQueueRide( Node3D root, ParkMissions? missions, ParkCursorController? cursor )
	{
		if ( cursor == null || !CanOpenFixedQueueRide( root, missions ) || FixedQueueInfo( root ) is not { } info ||
			root.GetNodeOrNull<GodotRideVM>( $"{root.Name}_rse" ) is not { IsUnbuiltSpecial: true } vm ) return false;
		var (anchor, _) = FixedQueueLayout( root, info );
		bool Build()
		{
			if ( !CanOpenFixedQueueRide( root, missions ) || !cursor.StartSpecialQueue( info, anchor ) ) return false;
			missions?.PayFixedRide( info );
			RegisterFixedQueueRide( root, info, anchor, vm );
			return true;
		}

		// 0057f6df opens the flat circuit editor (mode 14).
		if ( IsCircuitSite( root ) )
			return BeginCircuit( cursor, root, info, anchor, Build );

		// 0057f694..0057f6c4 sends track type 3 to 0052f570 (manual editing).
		// Native special sites charge before queue placement (005e82ad).
		// Here defer the irreversible purchase until a complete circuit exists.
		// Escape must leave the fixed site available for another attempt.
		if ( info.Id is 1180 or 3180 )
		{
			if ( cursor.GetNodeOrNull( "CoasterBuilder" ) != null ) return false;
			var builder = new CoasterBuilder();
			cursor.AddChild( builder );
			builder.Start( this, _terrainModule, root, info, anchor, () => cursor.BeginQueue( anchor ), Build );
			return true;
		}
		if ( !Build() ) return false;
		cursor.BeginQueue( anchor );
		return true;
	}

	// 00476e10 reads markers 1..3 of kind 0x400000. The glyphs in the
	// placement stencil are not the actual ends of this station.
	internal Vector3[] FixedCoasterStation( Node3D root )
	{
		if ( FixedRideId( root.Name ) is not (1180 or 3180) ) return [];
		string key = $"{root.Name}_station";
		if ( root.HasMeta( key ) ) return root.GetMeta( key ).AsVector3Array();
		var path = ResolveVfsPath( $"levels/{CurrentLevel}/rides/{root.Name}/{root.Name}.MD2" );
		if ( !_fs.FileExists( path ) ) return [];
		var bytes = _fs.ReadAllBytes( path );
		var model = new OpenTP.ModelFile( new System.IO.MemoryStream( bytes ) );
		var offset = OpenTP.ModelTransformComposer.FootprintRecentering( model.Meshes );
		var points = new Vector3[3];
		for ( int i = 0; i < points.Length; i++ )
		{
			if ( !model.TryGetMarker( bytes, 0x400000, i + 1, out var point ) ) return [];
			points[i] = root.ToGlobal( GameToGodot( point + offset ) );
		}
		root.SetMeta( key, points );
		return points;
	}

	private static (Vector2I Anchor, HashSet<Vector2I> Footprint) FixedQueueLayout( Node3D root, TpiObjectInfo info )
	{
		var cells = root.GetMeta( SpecialFootprintMeta ).AsGodotArray<Vector2I>();
		var origin = PlacementValidator.ShapeOrigin( info );
		return (new Vector2I( cells.Min( c => c.X ) - origin.X, cells.Min( c => c.Y ) - origin.Y ), cells.ToHashSet());
	}

	private void RegisterFixedQueueRide( Node3D root, TpiObjectInfo info, Vector2I anchor, GodotRideVM vm )
	{
		_terrainModule.RegisterPlacedObject( root, info, anchor.X, anchor.Y );
		vm.BuildSpecial();
		SetRideStatus( root, RideStatus.Open );
	}

	// The wall comes down when the ride is built.
	private void LowerBuiltSpecials()
	{
		for ( int i = _specials.Count - 1; i >= 0; i-- )
		{
			var (root, vm) = _specials[i];
			if ( IsInstanceValid( root ) && IsInstanceValid( vm ) && vm.IsUnbuiltSpecial )
				continue;
			if ( IsInstanceValid( root ) )
				root.GetChildren().OfType<RideHoarding>().FirstOrDefault()?.Lower();
			_specials.RemoveAt( i );
		}
	}
}
