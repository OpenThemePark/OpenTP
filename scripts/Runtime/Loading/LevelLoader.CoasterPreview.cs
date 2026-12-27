using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Shared track geometry for catalogue designs, saved rides and the live editor.
/// </summary>
public partial class LevelLoader
{
	/// <summary>A design the player can take: its file, sign name and listed price.</summary>
	public sealed record CoasterDesign( string File, string Name, int Cost );

	private sealed record PylonSkin( string File, OpenTP.ModelFile Model, OpenTP.CoasterPylonSurface Surface, float? SingleAxis );

	private sealed record CoasterModels( MeshInstance3D[] Cap, MeshInstance3D[] Stack, MeshInstance3D[] Car,
		MeshInstance3D[] Loop, float RailAxis, OpenTP.CoasterPylonMotion? StandardMotion, OpenTP.CoasterPylonMotion? LoopMotion,
		OpenTP.ModelFile.CompactTransformTrack? Incline, PylonSkin? StandardSkin, PylonSkin? LoopSkin, OpenTP.CoasterLoopMarker? LoopAxes, WorldTrain? Formation, WorldBendModel? Bend )
	{
		public OpenTP.CoasterPylonMotion? Motion( OpenTP.CosPylon p )
			=> LoopOf( p.Flags ) != 0 ? LoopMotion : float.IsNaN( p.ValueE8 ) ? null : StandardMotion;
	}

	// A loop's pylons carry bit 6 of their flags, the one it starts from bit 7 too.
	internal const int LoopStart = 0xC0, LoopEnd = 0x40;

	internal static int LoopOf( int flags ) => (flags & 0xC0) switch { LoopStart => 1, LoopEnd => 2, _ => 0 };

	/// <summary>The design the next placed coaster is built with, chosen in the build window.</summary>
	public string? ChosenCoasterDesign
	{
		get => _chosenCoaster;
		set
		{
			_chosenCoaster = value;
			_chosenDesign = value == null ? null : ReadCoaster( value );
		}
	}

	private string? _chosenCoaster;
	private OpenTP.CosFile? _chosenDesign;

	/// <summary>
	/// The ground the chosen design takes beside a ride's own, under its pylons, and its price.
	/// Nothing when no design is chosen for this ride.
	/// </summary>
	public (IReadOnlyList<Vector2I> Cells, int Cost) CoasterPlan( TpiObjectInfo info, Vector2I anchor )
	{
		var design = _chosenDesign?.ObjectId == info.Id ? _chosenDesign : null;
		if ( design == null && (!BuildOwnTrack || IsWorldPark && !HasWorldSupport( info.Id ) || !info.Shape.Contains( '<' )) )
			return ([], 0);
		var cells = new HashSet<Vector2I>();
		if ( design != null )
		{
			int angle = AngleOfTurns( info.PlacementTurns );
			foreach ( var p in design.Pylons )
			{
				var cell = OpenTP.CoasterPlacement.ToMap( p.Cell, angle );
				cells.Add( anchor + new Vector2I( cell.X, cell.Y ) );
			}
		}
		// The arrows occupy the two external supports. Keep them visible and
		// reserve those tiles too, without reserving the queue or exit markers.
		if ( (!IsWorldPark || HasWorldSupport( info.Id )) && StationPylons( info, anchor ) is [var approach, var left, var right] )
		{
			var away = (left - right).Sign();
			cells.Add( left + away );
			cells.Add( right - away );
			if ( design == null ) cells.Add( approach );
		}
		cells.ExceptWith( PlacementValidator.GetPlacedShapeCells( info, anchor.X, anchor.Y )
			.Select( c => new Vector2I( c.TileX, c.TileY ) ) );
		return (cells.ToList(), design == null ? 0 : Math.Max( 0, design.Cost - ParkFinance.CataloguePrice( info ) ));
	}

	// The player's designs, by the Info.Id of the ride each is built from.
	private static IEnumerable<(string File, OpenTP.CosFile Design)> InstalledCoasterDesigns()
	{
		if ( GameData.DataDirectory( OpenTP.GameTitle.Inc ) is not { } data )
			yield break;
		foreach ( var file in new[] { "my coasters", "My Coasters" }.Select( folder => Path.Combine( data, folder ) )
			.Where( Directory.Exists ).SelectMany( folder => Directory.GetFiles( folder, "*.cos" ) )
			.Distinct( StringComparer.Ordinal ).Order( StringComparer.Ordinal ) )
			if ( ReadCoaster( file ) is { } design )
				yield return (file, design);
	}

	public IReadOnlyList<CoasterDesign> CoasterDesignsFor( int objectId )
		=> InstalledCoasterDesigns().Where( d => d.Design.ObjectId == objectId )
			.Select( d => new CoasterDesign( d.File, $"{d.Design.NameFirst} {d.Design.NameSecond}".Trim(), d.Design.Cost ) )
			.ToList();

	/// <summary>The designs for this park's rides.</summary>
	public string[] CoasterDesigns()
	{
		// Inc also ships 4xxx rides in all three parks. Match the available
		// station definitions, exactly as CoasterDesignsFor does for a purchase.
		if ( IsWorldPark ) return [];
		var ids = _objectCatalog.GetBySubDir( "rides" ).Select( o => o.Metadata?.Id ).ToHashSet();
		return InstalledCoasterDesigns().Where( d => ids.Contains( d.Design.ObjectId ) ).Select( d => d.File ).ToArray();
	}

	private static OpenTP.CosFile? ReadCoaster( string file )
	{
		try
		{
			return OpenTP.CosFile.Parse( File.ReadAllBytes( file ) );
		}
		catch ( Exception e ) when ( e is IOException or InvalidDataException )
		{
			GD.PushWarning( $"[coaster] {file}: {e.Message}" );
			return null;
		}
	}

	/// <summary>The park's money, for the headless test.</summary>
	public int ParkBalance => Finance?.Balance ?? 0;

	/// <summary>Draws one of the park's designs on a map tile, replacing the last preview.</summary>
	public string ShowCoasterDesign( int index, Vector2I origin )
	{
		HideCoasterDesign();
		var files = CoasterDesigns();
		if ( files.Length == 0 || ReadCoaster( files[Mathf.PosMod( index, files.Length )] ) is not { } design ||
			 DrawCoaster( design.ObjectId, CataloguePylons( design, origin, 0, [] ), origin, catalogue: true ) is not { } holder )
			return "";
		holder.Name = "coaster_preview";
		return $"{design.NameFirst} {design.NameSecond}".Trim() + $" ({design.Pylons.Count} pylons)";
	}

	public void HideCoasterDesign()
	{
		if ( GetNodeOrNull( "coaster_preview" ) is not { } old )
			return;
		RemoveChild( old );
		old.QueueFree();
	}

	private List<OpenTP.CosPylon> CataloguePylons( OpenTP.CosFile design, Vector2I anchor, int turns, Vector3[] points )
	{
		var pylons = Pylons( anchor, points.Select( point => (MapTileAt( point ), 0, float.NaN, 0) ) );
		int angle = AngleOfTurns( turns );
		pylons.AddRange( design.Pylons.Select( p => OpenTP.CoasterPlacement.ToMap( p, angle ) ) );
		return pylons;
	}

	/// <summary>Builds the design around the placed station with the same rotation as its preview.</summary>
	public bool BuildChosenCoaster( Node3D ride, int objectId, Vector2I anchor, int turns = 0 )
	{
		if ( _chosenDesign is not { } design || design.ObjectId != objectId )
			return false;
		var points = CatalogueStation( ride, objectId );
		var pylons = CataloguePylons( design, anchor, turns, points );
		if ( DrawCoaster( objectId, pylons, anchor, stationPoints: points, catalogue: true ) is not { } holder )
			return false;
		TieToRide( holder, ride, anchor );
		return true;
	}

	internal bool DraftHasTrain => _draft?.GetNodeOrNull<CoasterTrain>( "train" ) != null;

	private readonly Dictionary<ulong, CoasterTrain> _trains = new();

	/// <summary>The train of a placed ride's track, if it has one.</summary>
	public CoasterTrain? TrainOf( Node3D ride ) => _trains.GetValueOrDefault( ride.GetInstanceId() );

	private void TieToRide( Node3D track, Node3D ride, Vector2I anchor )
	{
		var id = ride.GetInstanceId();
		ride.SetMeta( TrackMeta, track.GetMeta( TrackMeta ) );
		if ( track.GetNodeOrNull<CoasterTrain>( "train" ) is { } train )
		{
			var station = track.HasMeta( "coaster_station" ) ? track.GetMeta( "coaster_station" ).AsVector3Array() : [];
			train.Park( track.ToLocal( station.Length == 3 ? station[1] : MapTileCentre( anchor ) ) );
			_trains[id] = train;
		}
		ride.TreeExiting += () =>
		{
			_trains.Remove( id );
			if ( IsInstanceValid( track ) )
				track.QueueFree();
		};
	}

	private readonly record struct RailKnot( Vector3 Top, Vector3 In, Vector3 Out, bool Loop, Vector3 Guide );

	private Vector3 CoasterFoot( Vector2I tile )
	{
		// Inc 00474bed -> 004717f2 calls 004c9b60 for a 1x1 footprint.
		// World 00432d12 -> 00466d70 takes the same midpoint of the extreme corners.
		if ( _terrainHeightField == null ||
			!TryGetTerrainTileHeights( _terrainHeightField, _bbMinTx, _bbMinTy, tile.X, tile.Y, out var h ) )
			return MapTileCentre( tile );
		float low = Mathf.Min( Mathf.Min( h.Y00, h.Y01 ), Mathf.Min( h.Y10, h.Y11 ) );
		float high = Mathf.Max( Mathf.Max( h.Y00, h.Y01 ), Mathf.Max( h.Y10, h.Y11 ) );
		var centre = OpenTP.Simulation.World.ParkMapTransform.TileCenter(
			tile.X, tile.Y, _bbMinTx, _bbMinTy, TileGrid.TileWorldSize );
		return ToGlobal( new Vector3( centre.X, (low + high) * .5f, centre.Z ) );
	}

	// Hover and construction use the same markers, height rules and Bezier handles.
	private (Vector3[] Feet, float[] Heights, Vector3[] Tops, Vector3[] Ways, Vector3 East, Vector3 South,
		string? Station, RailKnot[] Knots) RailLayout( int objectId, TrackShape shape, Node3D holder,
		IReadOnlyList<OpenTP.CosPylon> pylons, Vector2I origin, bool closed, Vector3[]? stationPoints,
		int stationIndex, bool ordinary, bool catalogue, CoasterModels? models = null )
	{
		Vector3 Ground( int x, int y ) => holder.ToLocal( CoasterFoot( origin + new Vector2I( x, y ) ) );
		// The design's cells: its angles are measured from the second axis towards the first.
		var flat = new Vector3( 1, 0, 1 );
		var east = ((Ground( 1, 0 ) - Ground( 0, 0 )) * flat).Normalized();
		var south = ((Ground( 0, 1 ) - Ground( 0, 0 )) * flat).Normalized();
		// Catalogue yaws are measured from the row axis towards the column axis.
		if ( catalogue ) (east, south) = (south, east);
		var feet = pylons.Select( pylon => Ground( pylon.Cell.X, pylon.Cell.Y ) ).ToArray();
		var heights = PylonHeights( shape, pylons, models );
		// 004728ed..0047296a. Even an ordinary (editable) pylon cannot move
		// below its L clip. Miner starts at 20, its lowest marker is at 23.
		// Keep the interval on the draft so hover uses the same rail.
		if ( !IsWorldPark && objectId is 4150 or 4208 or 4500 )
		{
			if ( models?.StandardMotion is { } motion )
				holder.SetMeta( "pylon_range", new Vector2( motion.Height( 0 ), motion.Height( 1 ) ) );
			if ( holder.HasMeta( "pylon_range" ) )
			{
				var range = holder.GetMeta( "pylon_range" ).AsVector2();
				for ( int i = 0; i < heights.Length; ++i )
					if ( float.IsNaN( pylons[i].ValueE8 ) && LoopOf( pylons[i].Flags ) == 0 )
						heights[i] = Mathf.Clamp( heights[i], range.X, range.Y );
			}
		}
		var tops = feet.Select( ( foot, i ) => foot + Vector3.Up * heights[i] ).ToArray();
		string? stationName = objectId == 1180 && CurrentLevel == "science" ? "logmill" : objectId == 3180 && CurrentLevel == "arabian" ? "apcoast" : null;
		bool fixedStation = false;
		if ( ordinary )
		{
			for ( int i = 0; i < 3; i++ )
			{
				int j = stationIndex + i;
				tops[j] = holder.ToLocal( stationPoints![i] );
				feet[j] = tops[j] with { Y = feet[j].Y };
				heights[j] = tops[j].Y - feet[j].Y;
			}
		}
		else if ( stationName != null && tops.Length >= 3 && GetNodeOrNull<Node3D>( $"rides/{stationName}" ) is { } site )
		{
			var points = FixedCoasterStation( site );
			fixedStation = !IsWorldPark && points.Length == 3;
			for ( int i = 0; i < points.Length; i++ ) tops[i] = holder.ToLocal( points[i] );
		}
		// The last non-loop support is the height reference (0047345a..71).
		// A saved .cos already carries the individual lofts at both ends.
		int reference = -1;
		for ( int i = 0; i < pylons.Count; ++i )
		{
			if ( LoopOf( pylons[i].Flags ) == 0 ) { reference = i; continue; }
			if ( reference < 0 || i == 0 || LoopOf( pylons[i - 1].Flags ) != 1 || LoopOf( pylons[i].Flags ) != 2 ||
				!float.IsNaN( pylons[i - 1].ValueE8 ) || !float.IsNaN( pylons[i].ValueE8 ) ) continue;
			float span = ((feet[i] - feet[i - 1]) * flat).Length();
			// The world-space marker supplies the request for BOTH feet. 004720da
			// adds half the span before 00489670 normalizes the model loft.
			float requested = OpenTP.Simulation.Visitors.CoasterHeight.LoopSupport( holder.ToGlobal( tops[reference] ).Y,
				span, shape.MinHeight, shape.MaxHeight );
			for ( int j = i - 1; j <= i; ++j )
			{
				heights[j] = pylons[j].Kind == 0 ? requested : Mathf.Max( requested, heights[j] );
				tops[j] = feet[j] + Vector3.Up * heights[j];
			}
		}
		int Next( int i, int by ) => closed ? Mathf.PosMod( i + by, tops.Length ) : Math.Clamp( i + by, 0, tops.Length - 1 );

		var ways = pylons.Select( ( pylon, i ) =>
		{
			if ( ordinary && i >= stationIndex && i < stationIndex + 3 )
				return (tops[stationIndex + 2] - tops[stationIndex]).Normalized();
			// Inc 0046d890, 00476f5c/68, 00473798..ad, 0046fdd4..f2.
			// Fixed stations start at zero even in an editor draft. Their first
			// and last heads ignore the approach and departure respectively.
			if ( fixedStation && i == 0 ) return (tops[1] - tops[0]).Normalized();
			if ( fixedStation && i == 2 ) return (tops[2] - tops[1]).Normalized();
			if ( float.IsNaN( pylon.ValueE0 ) )
			{
				int before = Next( i, -1 ), after = Next( i, 1 );
				if ( LoopOf( pylon.Flags ) is var loop && loop != 0 )
					return CoasterLoopPlacement.Heading( tops[before], tops[i], after == i ? null : tops[after],
						loop == 1, i > 1 ? tops[i - 2] : null );
				var direction = CoasterLoopPlacement.OrdinaryHeading( tops[before], tops[i], tops[after] );
				// 00470742..00470791. The ordinary neighbour of a loop is level.
				if ( LoopOf( pylons[before].Flags ) != 0 || LoopOf( pylons[after].Flags ) != 0 )
					direction.Y = 0;
				return direction.Normalized();
			}
			var level = east * Mathf.Sin( pylon.ValueE0 ) + south * Mathf.Cos( pylon.ValueE0 );
			if ( LoopOf( pylon.Flags ) != 0 ) return level;
			// 0046f6d4 stores DC in turns. 0046f2c6..0046f306 samples I.
			// 00470b14 reads the resulting marker axis, so the input angle
			// is not necessarily the actual pitch of the track.
			float pitch = pylon.ValueDC;
			if ( !float.IsNaN( pylon.ValueE8 ) && shape.InclineMultiplier != 0 && models?.Incline is { } clip )
			{
				float phase = Mathf.Clamp( .5f + pitch * shape.InclineMultiplier / Mathf.Tau, 0, 1 );
				if ( SampleRotationTrack( clip, phase * clip.RotationKeyframes[^1].TimeMs ) is { } rotation )
				{
					var axis = System.Numerics.Vector3.Transform( System.Numerics.Vector3.UnitZ, rotation );
					pitch = Mathf.Atan2( -axis.Y, axis.Z );
				}
			}
			return level * Mathf.Cos( pitch ) + Vector3.Down * Mathf.Sin( pitch );
		} ).ToArray();

		// 0046f753..0046f7ee takes the animated marker, not the tile
		// centre. Loop R1 rotates its parent. R2 turns the marker in place.
		// Resolve this before 00471270 measures the spans on either side.
		// Reuse the same local offset in DraftExtension, after the temporary
		// meshes have been released. The stored heading still belongs to the tower.
		static Vector3 Offset( OpenTP.CoasterPylonMotion motion, float axis )
			=> new Vector3( motion.Marker.X - TileGrid.TileWorldSize * .5f, 0,
				TileGrid.TileWorldSize * .5f - motion.Marker.Z ).Rotated( Vector3.Up, -axis );
		if ( models?.LoopMotion is { } loopMotion )
			holder.SetMeta( "loop_contact", Offset( loopMotion, models.RailAxis ) );
		var loopOffset = holder.GetMeta( "loop_contact", Vector3.Zero ).AsVector3();
		for ( int i = 0; i < pylons.Count; ++i )
		{
			Vector3 offset;
			if ( LoopOf( pylons[i].Flags ) != 0 ) offset = loopOffset;
			else if ( models?.Motion( pylons[i] ) is { } motion )
				offset = Offset( motion, models.StandardSkin?.SingleAxis ?? models.RailAxis );
			else continue;
			tops[i] += offset.Rotated( Vector3.Up, Mathf.Atan2( -ways[i].Z, ways[i].X ) );
		}

		// Inc 0046f2c6 samples the I clip from the requested incline. The
		// rendered head takes the request once. 0046f7e0 and 00470b33 use the
		// resulting marker axis for the rail, independently of the visible rim.
		// Only the two verified straight-axis, two-key clips are covered here.
		bool manualIncline = !catalogue && !IsWorldPark && ordinary && objectId is 1185 or 4170;
		const string firstKey = "pylon_i_first", lastKey = "pylon_i_last";
		if ( manualIncline && models?.Incline?.RotationKeyframes is [var first, var last] &&
			first.TimeMs == 0 && last.TimeMs > 0 )
		{
			// Retain the same native keys for DraftExtension, after model disposal.
			static Quaternion Key( System.Numerics.Quaternion q ) => new( q.X, q.Y, q.Z, q.W );
			holder.SetMeta( firstKey, Key( first.Rotation ) );
			holder.SetMeta( lastKey, Key( last.Rotation ) );
		}
		bool tilt = manualIncline && shape.InclineMultiplier != 0 && holder.HasMeta( firstKey ) && holder.HasMeta( lastKey );
		var fromTilt = tilt ? holder.GetMeta( firstKey ).AsQuaternion() : Quaternion.Identity;
		var toTilt = tilt ? holder.GetMeta( lastKey ).AsQuaternion() : Quaternion.Identity;
		var knots = new RailKnot[tops.Length];
		for ( int i = 0; i < tops.Length; i++ )
		{
			int here = i, loop = LoopOf( pylons[here].Flags );
			var way = loop switch { 1 => Vector3.Up, 2 => Vector3.Down, _ => ways[here] };
			Vector3 guide = default;
			// Inc 0046f689, 0046f229, 0046f286. Catalogue loop D8 carries
			// phase F8, not the bank of an ordinary pylon. Sample both axes
			// from the actual pair of animations, including authored easing.
			if ( catalogue && loop != 0 && models?.LoopAxes is { } axes && float.IsFinite( pylons[i].ValueE0 ) )
			{
				Vector3 ToLocalAxis( System.Numerics.Vector3 v ) => east * v.X + Vector3.Up * v.Y + south * v.Z;
				var pair = axes.Sample( pylons[i].ValueE0, pylons[i].ValueD8 );
				guide = ToLocalAxis( pair.Guide ) * 2;
				way = ToLocalAxis( pair.Tangent ).Normalized();
			}
			if ( tilt && loop == 0 && float.IsNaN( pylons[i].ValueE0 ) &&
				(i < stationIndex || i >= stationIndex + 3) )
			{
				var flatWay = new Vector3( way.X, 0, way.Z );
				float pitch = -Mathf.Atan2( way.Y, flatWay.Length() );
				float phase = Mathf.Clamp( .5f + pitch * shape.InclineMultiplier / Mathf.Tau, 0, 1 );
				var nativeZ = fromTilt.Slerp( toTilt, phase ) * Vector3.Back;
				float actual = Mathf.Atan2( -nativeZ.Y, nativeZ.Z );
				if ( flatWay.LengthSquared() > 0 )
					way = flatWay.Normalized() * Mathf.Cos( actual ) + Vector3.Down * Mathf.Sin( actual );
			}
			float loopFactor = 2.1f;
			if ( guide != Vector3.Zero )
			{
				// 0046f4c8..f8, 00470da0..bc. Use the paired tile centres,
				// independent of the animated head offsets in tops.
				var foot = pylons[here].Cell;
				var partner = pylons[Next( here, loop == 1 ? 1 : -1 )].Cell;
				loopFactor = OpenTP.CoasterLoopMarker.ReachFactor( pylons[here].ValueE0,
					pylons[here].ValueD8, partner.Y - foot.Y, partner.X - foot.X );
			}
			// 00471270 scales only the vertical component when measuring tangent reach.
			float Reach( int towards ) => ((tops[here] - tops[towards]) * new Vector3( 1, .7f, 1 )).Length() / 3 *
				(loop == 0 ? Curviness : LoopOf( pylons[towards].Flags ) != 0 ? loopFactor : 1.7f);
			knots[i] = new RailKnot( tops[here], -way * Reach( Next( here, -1 ) ), way * Reach( Next( here, 1 ) ), loop != 0, guide );
		}
		return (feet, heights, tops, ways, east, south, stationName, knots);
	}

	/// <summary>A NaN turn faces the pylon along the rail. An open track has no train yet.</summary>
	private Node3D? DrawCoaster( int objectId, IReadOnlyList<OpenTP.CosPylon> pylons, Vector2I origin, bool closed = true,
		Vector3[]? stationPoints = null, int stationIndex = 0, bool catalogue = false )
	{
		if ( pylons.Count < 2 ) return null;
		var shape = ShapeOfTrack( objectId );
		if ( ModelsOfCoaster( objectId, shape, catalogue ) is not var (models, textures) ) return null;
		var holder = new Node3D { Name = "coaster" };
		AddChild( holder, forceReadableName: true );
		bool ordinary = stationPoints?.Length == 3 && stationIndex >= 0 && stationIndex + 3 <= pylons.Count;
		Remember( holder, pylons, closed, ordinary ? stationIndex : null );

		bool mill = objectId == 1180 && CurrentLevel == "science";
		if ( ordinary ) holder.SetMeta( "coaster_station", stationPoints! );
		var (feet, heights, tops, ways, east, south, stationName, knots) = RailLayout(
			objectId, shape, holder, pylons, origin, closed, stationPoints, stationIndex, ordinary, catalogue, models );

#if DEBUG
		if ( IsWorldPark && ordinary && !closed )
			holder.SetMeta( "audit_knots", knots.Select( k => holder.ToGlobal( k.Top ) ).ToArray() );
#endif
		var banks = AutoBanks( shape, pylons, tops, east, south, closed );
		if ( ordinary ) Array.Clear( banks, stationIndex, 3 );
		var capBox = Bounds( models.Cap );
		var capCentre = capBox.GetCenter() with { Y = 0 };
		var stack = models.Stack.Length > 0 ? models.Stack : models.Cap;
		var stackBox = Bounds( stack );
		// 00471a72..00471b11. Each level has its own model, orientation,
		// incline and loft. Only the bottom model starts at terrain height.
		bool PlaceLevel( PylonSkin part, int j, Vector3 foot, float height, bool bottom, bool top )
		{
			var direction = ways[j];
			float angle = Mathf.Atan2( -direction.Z, direction.X ) - (part.SingleAxis ?? models.RailAxis);
			float pitch = float.IsNaN( pylons[j].ValueE0 )
				? -Mathf.Atan2( direction.Y, new Vector2( direction.X, direction.Z ).Length() ) : pylons[j].ValueDC;
			part.Surface.Sample( height, pitch, banks[j], shape.InclineMultiplier, shape.BankMultiplier, bottom, top );
			if ( !SpawnModel( part.Model, part.File, textures, holder, out var support ) || support == null ) return false;
			var placement = new Transform3D( new Basis( Vector3.Up, angle ), foot );
			support.Instance.Transform = placement.TranslatedLocal( -GameToGodot( part.Surface.Pivot ) );
			if ( bottom && !IsWorldPark ) CoasterBasePlate( part, support.Instance, origin + new Vector2I( pylons[j].Cell.X, pylons[j].Cell.Y ), textures );
			return true;
		}

		foreach ( var cell in Enumerable.Range( 0, pylons.Count ).GroupBy( i => (pylons[i].Cell.X, pylons[i].Cell.Y) ) )
		{
			int i = cell.MaxBy( j => heights[j] );
			if ( stationName != null && i < 3 ) continue; // Fixed rides include their supports.
			if ( ordinary && i == stationIndex + 1 ) continue; // Only the two external supports are visible.
			var skin = LoopOf( pylons[i].Flags ) == 0 ? models.StandardSkin : models.LoopSkin;
			if ( skin != null && cell.Count() == 1 && PlaceLevel( skin, i, feet[i], heights[i], true, true ) )
				continue;
			if ( cell.Count() > 1 && models.StandardSkin is { } regular && models.StandardMotion is { CanStack: true } motion &&
				cell.All( j => LoopOf( pylons[j].Flags ) == 0 && float.IsFinite( pylons[j].ValueE8 ) ) )
			{
				var floors = cell.OrderBy( j => pylons[j].Kind ).ToArray();
				if ( floors.Select( j => pylons[j].Kind ).SequenceEqual( Enumerable.Range( 0, floors.Length ) ) )
				{
					foreach ( int j in floors )
					{
						var p = pylons[j];
						float height = motion.Height( p.ValueE8 );
						var foot = feet[j] + Vector3.Up * (heights[j] - height);
						PlaceLevel( regular, j, foot, height, p.Kind == 0, p.Kind == floors.Length - 1 );
					}
					continue;
				}
			}

			// Legacy or unbound models retain the static fallback.
			var along = ways[i];
			float yaw = Mathf.Atan2( -along.Z, along.X ) - (skin?.SingleAxis ?? models.RailAxis);
			var turn = new Transform3D( new Basis( Vector3.Up, yaw ), feet[i] ) *
				new Transform3D( Basis.Identity, -capCentre );
			var head = LoopOf( pylons[i].Flags ) != 0 && models.Loop.Length > 0 ? models.Loop : models.Cap;
			// The top of the mesh may be above the track attachment point.
			float headTop = models.Motion( pylons[i] )?.Marker.Y ?? Bounds( head ).End.Y;
			float gap = heights[i] - headTop;
			if ( gap <= 0 )
			{
				Stamp( holder, head, turn * new Transform3D( Basis.FromScale( new Vector3( 1, heights[i] / headTop, 1 ) ), Vector3.Zero ) );
				continue;
			}
			int count = Mathf.CeilToInt( gap / stackBox.Size.Y );
			float squeeze = gap / (count * stackBox.Size.Y);
			for ( int piece = 0; piece < count; piece++ )
				Stamp( holder, stack, turn * new Transform3D( Basis.FromScale( new Vector3( 1, squeeze, 1 ) ),
					Vector3.Up * ((piece * stackBox.Size.Y - stackBox.Position.Y) * squeeze) ) );
			Stamp( holder, head, turn.Translated( Vector3.Up * gap ) );
		}

		// The rail is a Bezier whose control points stand a third of a tangent from each pylon:
		// fCurviness times the gap, and on a loop's pylons straight up, then straight down
		// (GetTangentsFromZVector), 2.1 gaps towards the other loop pylon and 1.7 away.
		var curve = new Curve3D();
		float[]? railEnds = closed && catalogue && models.LoopAxes != null && knots.Any( k => k.Guide != Vector3.Zero )
			? new float[knots.Length + 1] : null;
		var (ups, rings, length) = BakeRailProfile( holder, shape, curve, knots, banks, east, south, closed, catalogue, railEnds );
		Vector3 Up( float at ) => ups[Mathf.Clamp( Mathf.RoundToInt( at / length * (ups.Length - 1) ), 0, ups.Length - 1 )];

#if DEBUG
		if ( !closed ) holder.SetMeta( "debug_open_rail", curve );
#endif
		foreach ( var part in Sweep( shape, curve, rings, textures ) )
			holder.AddChild( part );

		if ( closed && (models.Formation != null || models.Car.Length > 0) )
		{
			// sTrainType.uiMaxCars of them, on the floor of the track.
			var carBox = models.Formation == null ? Bounds( models.Car ) : default;
			// Inc 0046d046 and 0047fa20..0047fab7 use the model root at
			// the track point plus rotated fYOffset. On suspended cars the
			// wheels straddle Y=0 and the cabin is below the rail.
			var seat = shape.SuspendedCarOffset is { } offset ? Vector3.Up * offset
				: new Vector3( -carBox.GetCenter().X, -carBox.Position.Y, -carBox.GetCenter().Z );
			var cars = Enumerable.Range( 0, shape.Cars ).Select( i =>
			{
				var car = new Node3D();
				var world = models.Formation?.Cars[i];
				Stamp( car, world?.Parts ?? models.Car, new Transform3D( Basis.Identity,
					world != null ? Vector3.Up * world.Lift : seat ) );
				return car;
			} ).ToArray();
			var train = new CoasterTrain();
			if ( railEnds != null )
				train.GuidedFrame = (at, point) => GuidedCarFrame( knots, railEnds, at, point );
#if DEBUG
			train.SetMeta( "debug_rail_markers", tops.Select( holder.ToGlobal ).ToArray() );
			train.SetMeta( "debug_rail_curve", curve );
#endif
			// A loop spans two supports. Count its head once, also on restore.
			train.SetMeta( "track_loops", OpenTP.Simulation.Missions.ChallengeCoaster.CountLoops(
				pylons.Select( p => p.Flags ) ) );
			holder.AddChild( train );
			if ( models.Bend is { } bend && cars is [var body] && body.GetChildCount() == 1 &&
				body.GetChild( 0 ) is MeshInstance3D shell )
				train.BendBody = BindWorldBend( curve, shell, bend );
			if ( models.Formation is { } formation )
				train.InitAtDistances( curve, cars, formation.Distances, Up, shape.Train );
			else
				train.Init( curve, cars, carBox.Size.Z + 0.5f, Up, shape.Train );
			// 00476ca4: three world units between rail samples. The rendered
			// rail is still the port's Bezier approximation.
			var samples = new List<System.Numerics.Vector3>();
			for ( float at = 0; at < length; at += 3 )
			{
				var point = curve.SampleBaked( at, true );
				samples.Add( new( point.X, point.Y, -point.Z ) );
			}
			train.SetMeta( "track_height", OpenTP.Simulation.Visitors.CoasterHeight.Measure( samples ) );
			if ( !IsWorldPark )
			{
				var rules = shape.Train;
				train.SetRecordProfile( samples, new( rules.PerHeight, rules.Uphill, rules.Downhill, shape.WinchSpeed,
					rules.MaxSpeedAtMinSetting, rules.MaxSpeedAtMaxSetting, shape.Trough, shape.Friction ) );
			}
			if ( mill )
				train.SetMeta( "track_excitement", OpenTP.Simulation.Visitors.LogMillRating.Excitement( samples ) );
		}

		if ( models.Formation != null )
			foreach ( var part in models.Formation.Cars.Distinct().SelectMany( c => c.Parts ) ) part.Free();
		foreach ( var part in models.Cap.Concat( models.Stack ).Concat( models.Car ).Concat( models.Loop ) )
			part.Free();
		return holder;
	}

	// Inc 0046f7e0..0046f84e / World 00431266. A second spline passes
	// through P + 2 * marker.Y on loops and P + world up elsewhere. Both
	// use the same tangent axis, but 00471270 measures their own spans.
	// 004814c0 evaluates them at the SAME parameter. Godot samples by
	// distance, so recover t on this cubic by projecting the baked point.
	private static Vector3 RailGuide( RailKnot a, RailKnot b, Vector3 point, float t, out Vector3 tangent )
	{
		var p = a.Top;
		var q = b.Top;
		var u = p + a.Out;
		var v = q + b.In;
		for ( int i = 0; i < 6; ++i )
		{
			var slope = p.BezierDerivative( u, v, q, t );
			if ( slope.LengthSquared() < 1e-8f ) break;
			float step = (p.BezierInterpolate( u, v, q, t ) - point).Dot( slope ) / slope.LengthSquared();
			t = Mathf.Clamp( t - step, 0, 1 );
			if ( Mathf.Abs( step ) < 1e-6f ) break;
		}
		tangent = p.BezierDerivative( u, v, q, t );
		Vector3 left = a.Loop ? a.Guide : Vector3.Up;
		Vector3 right = b.Loop ? b.Guide : Vector3.Up;
		static float Reach( Vector3 span ) => (span * new Vector3( 1, .7f, 1 )).Length();
		float span = Reach( q - p );
		if ( span == 0 ) return default;
		float delta = Reach( q - p + right - left ) / span - 1;
		// Subtract the cubics by control point to avoid cancelling world coordinates.
		return left.BezierInterpolate( left + delta * a.Out, right + delta * b.In, right, t );
	}

	// 004814c0 samples the centre, its derivative and the second curve at
	// one parameter. Rounding the train to a mesh ring makes the turn at
	// the exit of Centrale électrac jump by almost 90 degrees in one step.
	// This is the base guide only, before the suspended acceleration term.
	private static Basis? GuidedCarFrame( RailKnot[] knots, float[] ends, float at, Vector3 point )
	{
		int i = Array.BinarySearch( ends, at );
		i = Math.Clamp( i < 0 ? ~i : i, 1, knots.Length );
		var a = knots[i - 1];
		var b = knots[i % knots.Length];
		if ( a.Guide == Vector3.Zero && b.Guide == Vector3.Zero ) return null;
		float length = ends[i] - ends[i - 1];
		if ( length <= .0001f ) return null;
		var guide = RailGuide( a, b, point, (at - ends[i - 1]) / length, out var tangent );
		if ( tangent.LengthSquared() < 1e-8f ) return null;
		var forward = tangent.Normalized();
		var up = guide - forward * forward.Dot( guide );
		return up.LengthSquared() > 1e-8f ? Basis.LookingAt( forward, up ) : null;
	}

	// The draft colour alone must not change the path. Fit descending handles
	// against the full cross-section, with the same bank and sampling interval.
	private (Vector3[] Ups, Vector3[][] Rings, float Length) BakeRailProfile( Node3D holder, TrackShape shape,
		Curve3D curve, RailKnot[] knots, float[] banks, Vector3 east, Vector3 south, bool closed, bool catalogue, float[]? railEnds = null )
	{
		Vector3[] ups;
		Vector3[][] rings;
		float length;
		for ( int pass = 0; ; ++pass )
		{
			curve.ClearPoints();
			var marks = new List<(float At, float Bank, bool Loop)>();
			for ( int i = 0; i < (closed ? knots.Length + 1 : knots.Length); i++ )
			{
				var knot = knots[i % knots.Length];
				curve.AddPoint( knot.Top, knot.In, knot.Out );
				marks.Add( (curve.GetBakedLength(), banks[i % knots.Length], knot.Loop) );
				if ( railEnds != null ) railEnds[i] = marks[^1].At;
			}

			// The floor's own up is carried along the rail, so a loop turns it over, and is brought
			// back level, leaning as the pylons bank, outside the loops.
			length = curve.GetBakedLength();
			ups = new Vector3[Mathf.Max( 2, Mathf.CeilToInt( length / 1.5f ) ) + 1];
			var up = Vector3.Up;
			int mark = 1;
			for ( int i = 0; i < ups.Length; i++ )
			{
				float at = length * i / (ups.Length - 1);
				while ( mark < marks.Count - 1 && marks[mark].At < at )
					mark++;
				var forward = (curve.SampleBaked( Mathf.Min( at + 0.5f, length ), true ) -
					curve.SampleBaked( Mathf.Max( at - 0.5f, 0 ), true )).Normalized();
				up -= forward * forward.Dot( up );
				up = up.LengthSquared() < 0.0001f ? Vector3.Up : up.Normalized();
				var (from, to) = (marks[mark - 1], marks[mark]);
				RailKnot a = knots[mark - 1], b = knots[mark % knots.Length];
				if ( a.Guide != Vector3.Zero || b.Guide != Vector3.Zero )
				{
					float t = Mathf.Clamp( (at - from.At) / Mathf.Max( .0001f, to.At - from.At ), 0, 1 );
					var reference = RailGuide( a, b, curve.SampleBaked( at, true ), t, out _ );
					reference -= forward * forward.Dot( reference );
					if ( reference.LengthSquared() > 1e-8f ) up = reference.Normalized();
				}
				else if ( !from.Loop || !to.Loop )
				{
					float bank = Mathf.Lerp( from.Bank, to.Bank, (at - from.At) / Mathf.Max( 0.01f, to.At - from.At ) );
					// A quarter turn from the way ahead, the side a positive turn goes to.
					var side = east * -forward.Dot( south ) + south * forward.Dot( east );
					var level = Vector3.Up * Mathf.Cos( bank ) + side * Mathf.Sin( bank );
					level -= forward * forward.Dot( level );
					if ( level.LengthSquared() > 0.05f && level.Normalized().Dot( up ) > -0.9f )
						up = up.Lerp( level.Normalized(), 0.15f ).Normalized();
					else if ( level.LengthSquared() > 0.05f )
						up = up.Rotated( forward, 0.2f );
				}
				ups[i] = up;
			}
			rings = RailSections( shape, curve, ups );
			if ( pass == 4 || !ClearRailDips( holder, rings, knots, marks, length, catalogue ) ) break;
		}
		return (ups, rings, length);
	}

	// The port approximates the original spline. Only intervene if the actual
	// cross-section reaches the terrain. Shortening a descending handle keeps
	// the marker and its heading fixed. Re-bake for the train and mesh together.
	private bool ClearRailDips( Node3D holder, Vector3[][] rings, RailKnot[] knots,
		List<(float At, float Bank, bool Loop)> marks, float length, bool catalogue )
	{
		if ( IsWorldPark || _terrainHeightField == null ) return false;
		bool changed = false;
		var transform = holder.GlobalTransform;
		int mark = 1, lastChanged = -1;
		for ( int i = 1; i < rings.Length - 1; ++i )
		{
			float at = length * i / (rings.Length - 1);
			while ( mark < marks.Count - 1 && marks[mark].At < at ) ++mark;
			if ( mark == lastChanged ) continue;
			int left = mark - 1, right = mark % knots.Length;
			var a = knots[left];
			var b = knots[right];
			if ( a.Out.Y >= 0 && b.In.Y >= 0 ) continue;
			foreach ( var local in rings[i] )
			{
				Vector3 point = transform * local;
				if ( !TryGetTerrainHeightAtWorldXZ( point.X, point.Z, out float floor ) ||
					point.Y > floor + PlacedObjectLiftY ) continue;
				// A hand-built 3-8-3 span at levels 3,0,0,3 can put even the
				// centreline below ground. Halve the descending reach and
				// test the newly swept rail again. Keep the smaller catalogue
				// adjustment and never change either endpoint or its axis.
				float scale = catalogue ? .94f : .5f;
				if ( a.Out.Y < 0 ) knots[left] = a with { Out = a.Out * scale };
				if ( b.In.Y < 0 ) knots[right] = b with { In = b.In * scale };
				lastChanged = mark;
				changed = true;
#if DEBUG
				GD.Print( $"[coaster] low section {left}->{right} clearance {point.Y - floor}" );
#endif
				break;
			}
		}
		return changed;
	}

	/// <summary>The pieces in a ride's own archive; they are named differently from ride to ride.</summary>
	private (CoasterModels Parts, Dictionary<string, ImageTexture> Textures)? ModelsOfCoaster( int objectId, TrackShape shape, bool catalogue )
	{
		var ride = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == objectId );
		if ( ride == null || string.IsNullOrEmpty( ride.WadPath ) )
			return null;

		var textures = new Dictionary<string, ImageTexture>( GetOrBuildTerrainTextureCache(), StringComparer.OrdinalIgnoreCase );
		foreach ( var entry in GetOrLoadWadTextureCache( ride.WadPath ) )
			textures[entry.Key] = entry.Value;

		// The loader merges a model into one instance: one part at a time is spawned by leaving
		// the others without faces, which keeps the transform hierarchy whole.
		float railAxis = 0; // Loop offsets retain their own X reference on King Tut.
		OpenTP.CoasterPylonMotion? standardMotion = null, loopMotion = null;
		OpenTP.ModelFile.CompactTransformTrack? incline = null;
		PylonSkin? standardSkin = null, loopSkin = null;
		OpenTP.CoasterLoopMarker? loopAxes = null;
		WorldBendModel? bend = null;
		MeshInstance3D[] Part( Func<string, bool> wanted, string[] files, bool standard = false, bool loop = false, byte[]? carData = null )
		{
			var file = files.FirstOrDefault( name => _fs.FileExists( $"{ride.WadPath}/{name}" ) );
			if ( file == null )
				return [];
			var bytes = carData ?? _fs.ReadAllBytes( $"{ride.WadPath}/{file}" );
			var model = new OpenTP.ModelFile( new MemoryStream( bytes ) );
			// Inc 0046f689 / 0046f229 rotate the pylon model. The markers must
			// include their parent transforms (0049a3d0). For apcoast, In -> Out
			// is +Z, while the station's three own markers run along X.
			if ( standard && model.TryGetMarker( bytes, 0x400000, 1, out var from ) &&
				model.TryGetMarker( bytes, 0x400000, 3, out var to ) )
				railAxis = Mathf.Atan2( to.Z - from.Z, to.X - from.X );
			bool world = HasWorldSupport( objectId );
			bool deform = HasIncSupport( objectId ) || world;
			int worldBody = -1;
			if ( (standard && (catalogue || deform)) || loop )
			{
				OpenTP.ModelFile? Clip( string suffix )
				{
					string path = $"{ride.WadPath}/{Path.GetFileNameWithoutExtension( file )}{suffix}.MD2";
					return _fs.FileExists( path ) ? new OpenTP.ModelFile( new MemoryStream( _fs.ReadAllBytes( path ) ) ) : null;
				}
				if ( loop && !IsWorldPark && objectId is 3185 or 4208 or 4500 )
				{
					string path = $"{ride.WadPath}/{Path.GetFileNameWithoutExtension( file )}";
					if ( _fs.FileExists( path + "r1.MD2" ) && _fs.FileExists( path + "r2.MD2" ) )
						loopAxes = OpenTP.CoasterLoopMarker.Read( bytes, _fs.ReadAllBytes( path + "r1.MD2" ),
							_fs.ReadAllBytes( path + "r2.MD2" ) );
				}
				var tilt = standard ? Clip( "i" ) : null;
				if ( standard && (catalogue || !IsWorldPark && objectId is 1185 or 4170) )
					incline = tilt?.CompactAnimation?.TransformPlayback?.Tracks.FirstOrDefault( t => t.RotationKeyframes.Length >= 2 );
				if ( Clip( "l" ) is { } lift && OpenTP.CoasterPylonMotion.Read( model, bytes, lift ) is { } motion )
				{
					if ( world ) worldBody = OpenTP.CoasterPylonSurface.WorldBody( model, lift );
					if ( standard ) standardMotion = motion;
					else loopMotion = motion;
					// Keep the legs of King Tut and the coal on Miner on the sampled model
					// without adding them to the static cap used for stacked cells.
					var body = world || deform && objectId is 3185 or 4208 ? new OpenTP.ModelFile( new MemoryStream( bytes ) ) : model;
					if ( body != model ) body.Meshes[0].Indices = [];
					if ( deform && OpenTP.CoasterPylonSurface.Bind( body, motion, lift, tilt, standard ? Clip( "b" ) : null, world ) is { } surface )
					{
						// 00470b33..41 reads the marker frame's Z row (+20/+24/+28).
						// A regular single marker still has a forward axis. Loops
						// use their own vertical marker and lateral offset.
						float? singleAxis = standard && !model.TryGetMarker( bytes, 0x400000, 3, out _ ) &&
							model.TryGetMarkerTransform( bytes, 0x400000, 1, out var marker, out _ )
							? Mathf.Atan2( marker.M33, marker.M31 ) : null;
						var skin = new PylonSkin( file, body, surface, singleAxis );
						if ( standard ) standardSkin = skin;
						else loopSkin = skin;
					}
				}
			}
			bool any = false;
			foreach ( var mesh in model.Meshes )
				if ( world && (standard || loop) ? worldBody >= 0 && model.Meshes[worldBody] == mesh
					: wanted( mesh.Name.TrimEnd( '\0' ).ToLowerInvariant() ) )
					any = true;
				else
					mesh.Indices = [];
			if ( !any )
				return [];
			// Kept off the tree: the stamps copy the mesh and its transform.
			var template = new Node3D();
			SpawnModel( model, file, textures, template, out var drawn );
			if ( carData != null && shape.WorldCars is [{ Bend: { } heights }] &&
				drawn is { SourceMeshes.Length: 1 } )
				bend = new WorldBendModel( drawn.Surfaces, drawn.SourceMeshTransforms, heights );
			var parts = template.GetChildren().OfType<MeshInstance3D>().ToArray();
			foreach ( var part in parts )
				template.RemoveChild( part );
			template.Free();
			return parts;
		}

		var carMesh = shape.CarMesh;
		var pylons = SupportFiles( shape.PylonMesh, CoasterSupportFiles );
		var cap = Part( name => name.Contains( "pylon" ), pylons, standard: true );
		if ( cap.Length == 0 )
			return null;
		var formation = shape.WorldCars is { } types
			? LoadWorldTrain( ride.WadPath, types, (file, data) => Part( _ => true, [file], carData: data ) )
			: null;
		return (new CoasterModels( cap, Part( name => name is "cc_stack" or "stack", pylons ),
			formation != null ? [] : Part( _ => true, !string.IsNullOrEmpty( carMesh ) && carMesh.IndexOfAny( ['/', '\\', ':'] ) < 0
				? [$"{carMesh}.MD2", "car.MD2", "cart.MD2"] : ["car.MD2", "cart.MD2"] ),
			Part( name => name.Contains( "pylon" ), SupportFiles( shape.LoopMesh, CoasterLoopFiles ), loop: true ),
			railAxis, standardMotion, loopMotion, incline, standardSkin, loopSkin, loopAxes, formation, bend ), textures);
	}

	// sCoasterType's default tangent factor (fCurviness).
	private const float Curviness = 1.25f;

	internal static Basis Facing( Vector3 forward, Vector3 up )
		=> Basis.LookingAt( forward, Math.Abs( forward.Dot( up.Normalized() ) ) > 0.99f ? Vector3.Right : up );

	private static Aabb Bounds( MeshInstance3D[] parts )
		=> parts.Select( part => part.Transform * part.Mesh.GetAabb() ).Aggregate( (a, b) => a.Merge( b ) );

	private static void Stamp( Node3D holder, MeshInstance3D[] parts, Transform3D at )
	{
		foreach ( var part in parts )
		{
			var copy = (MeshInstance3D)part.Duplicate( 0 );
			holder.AddChild( copy );
			copy.Transform = at * part.Transform;
		}
	}
}
