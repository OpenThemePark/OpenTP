using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

/// <summary>
/// A track built by hand, pylon by pylon, from the station and back to it. Levels and costs
/// per pylon are those of the ride's coaster.sam; how the game measures length and height for
/// them is not traced, so the price is an estimate.
/// </summary>
public partial class LevelLoader
{
	/// <summary>The rates of asPylonControls[0].</summary>
	public sealed record PylonRules( int MaxStacked, float PerPylon, float PerLength, float PerHeight );

	/// <summary>The next track ride placed is built by hand.</summary>
	public bool BuildOwnTrack { get; set; }

	private Node3D? _draft;

	private static readonly string[] CoasterSupportFiles = ["stdpylon.MD2", "pylon.MD2", "pole.MD2"];
	private static readonly string[] CoasterLoopFiles = ["looppylon.MD2", "loopylon.MD2", "loopyl.MD2", "lppylon.MD2", "lrkpyl.MD2"];

	private bool HasIncSupport( int id ) => !IsWorldPark && id is
		1180 or 1185 or 1190 or 2123 or 2180 or 2190 or 3180 or 3185 or 3190 or
		4105 or 4110 or 4112 or 4150 or 4160 or 4170 or 4185 or 4201 or 4208 or 4300 or 4500;

	private bool HasWorldSupport( int id ) => IsWorldPark && id is
		1180 or 1185 or 1190 or 2180 or 2185 or 2190 or 3180 or 3185 or 3190 or 4180 or 4185 or 4190;

	// Baba ships both stdpylon and pole, but only pole belongs to this track.
	// Use a known name from the appropriate control before legacy fallbacks.
	private static string[] SupportFiles( string? preferred, string[] known )
		=> known.FirstOrDefault( name => name.Equals( $"{preferred}.MD2", StringComparison.OrdinalIgnoreCase ) ) is { } first
			? [first, .. known.Where( name => name != first )] : known;

	public bool IsTrackRide( int objectId )
		=> _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == objectId ) is { WadPath.Length: > 0 } ride &&
		   CoasterSupportFiles.Any( file => _fs.FileExists( $"{ride.WadPath}/{file}" ) );

	public PylonRules PylonRulesOf( int objectId, int control = 0 )
	{
		var ride = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == objectId );
		var text = ride != null && _fs.FileExists( $"{ride.WadPath}/coaster.sam" )
			? System.Text.Encoding.Latin1.GetString( _fs.ReadAllBytes( $"{ride.WadPath}/coaster.sam" ) )
			: "";
		float Value( string key, float otherwise )
			=> Regex.Match( text, $@"(?m)^asPylonControls\[{control}\]\.{key}[ \t]+(\d+(\.\d+)?)" ) is { Success: true } match
				? float.Parse( match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture )
				: otherwise;
		return new( (int)Value( "uiMaxStackedPylons", 4 ), Value( "fCostPerUnit", 40 ),
			Value( "fCostPer2DLength", 10 ), Value( "fCostPerHeight", 10 ) );
	}

	// DefaultCoaster.OffsetX of the track rides.
	private const int StartPylonDistance = 4;

	/// <summary>
	/// The pylons a station comes with: the shape's '&lt;' and '&gt;' cells, and the start pylon
	/// ('I' of CoasterPlacementShape) beyond the '&lt;' side. Empty when the shape has neither.
	/// </summary>
	public static Vector2I[] StationPylons( TpiObjectInfo info, Vector2I anchor )
	{
		var cells = PlacementValidator.GetPlacedShapeCells( info, anchor.X, anchor.Y );
		var left = cells.Where( c => c.Type == '<' ).Select( c => new Vector2I( c.TileX, c.TileY ) ).ToArray();
		var right = cells.Where( c => c.Type == '>' ).Select( c => new Vector2I( c.TileX, c.TileY ) ).ToArray();
		if ( left.Length == 0 || right.Length == 0 )
			return [];
		var away = (left[0] - right[0]).Sign();
		return [left[0] + away * StartPylonDistance, left[0], right[0]];
	}

	// Resolve once per placed station. Its three contacts are then shared by
	// construction, hover, train parking and saved track reconstruction.
	private OpenTP.CoasterPylonMotion? StationSupport( string folder, string? standard )
	{
		var file = SupportFiles( standard, CoasterSupportFiles ).FirstOrDefault( name => _fs.FileExists( $"{folder}/{name}" ) );
		if ( file == null ) return null;
		string lift = $"{folder}/{System.IO.Path.GetFileNameWithoutExtension( file )}l.MD2";
		if ( !_fs.FileExists( lift ) ) return null;
		var bytes = _fs.ReadAllBytes( $"{folder}/{file}" );
		return OpenTP.CoasterPylonMotion.Read( new OpenTP.ModelFile( new System.IO.MemoryStream( bytes ) ), bytes,
			new OpenTP.ModelFile( new System.IO.MemoryStream( _fs.ReadAllBytes( lift ) ) ) );
	}

	// The '<' and '>' glyphs are inside the building. Inc 00476e10 uses three
	// markers of kind 0x400000, with the two end supports outside the walls.
	internal Vector3[] CatalogueStation( Node3D root, int objectId )
	{
		// World tp.exe 00436B10..00436C85 uses the same three station markers.
		// 1180 and 3180 are fixed scenery only in Inc.
		if ( IsWorldPark ? !HasWorldSupport( objectId ) : objectId is 1180 or 3180 ) return [];
		if ( root.HasMeta( "coaster_station" ) ) return root.GetMeta( "coaster_station" ).AsVector3Array();
		var ride = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == objectId );
		if ( ride == null ) return [];
		var path = $"{ride.WadPath}/{ride.WadName}.md2";
		if ( !_fs.FileExists( path ) ) return [];
		var bytes = _fs.ReadAllBytes( path );
		var model = new OpenTP.ModelFile( new System.IO.MemoryStream( bytes ) );
		var offset = OpenTP.ModelTransformComposer.FootprintRecentering( model.Meshes );
		var support = HasIncSupport( objectId ) || HasWorldSupport( objectId ) ? StationSupport( ride.WadPath, ShapeOfTrack( objectId ).PylonMesh ) : null;
		var points = new Vector3[3];
		for ( int i = 0; i < points.Length; i++ )
		{
			if ( support != null && support.TryStationContact( model, bytes, i + 1, out var contact ) )
			{
				points[i] = root.ToGlobal( GameToGodot( contact + offset ) );
				if ( i != 1 )
				{
					// World 00436BBD..00436BDD creates the outer supports on
					// trunc(X/10), trunc(Z/10). Only the centre keeps exact XZ.
					var foot = CoasterFoot( MapTileAt( points[i] ) );
					if ( IsWorldPark ) points[i] = foot;
					points[i].Y = foot.Y + contact.Y;
				}
			}
			else
			{
				if ( !model.TryGetMarker( bytes, 0x400000, i + 1, out var point ) ) return [];
				points[i] = root.ToGlobal( GameToGodot( point + offset ) );
			}
		}
		root.SetMeta( "coaster_station", points );
		return points;
	}

	private static List<OpenTP.CosPylon> Pylons( Vector2I anchor, IEnumerable<(Vector2I Tile, int Level, float Yaw, int Loop)> pylons )
		=> pylons.Select( p => (Cell: p.Tile - anchor, p.Level, p.Yaw, p.Loop) )
			.Select( p => new OpenTP.CosPylon( new OpenTP.CosCell( p.Cell.X, p.Cell.Y, false, false ), LoopFlags( p.Loop ), p.Level,
				p.Yaw, float.NaN, 0, 0, [] ) )
			.ToList();

	/// <summary>
	/// The price of the pylons the player set, per pylon: fCostPerUnit, fCostPer2DLength for each
	/// cell to the next one and fCostPerHeight for each ten of height. A shipped design's price
	/// is its ride's plus this, within a few percent.
	/// </summary>
	public int TrackPrice( int objectId, Vector2I start, IReadOnlyList<(Vector2I Tile, int Level, float Yaw, int Loop)> pylons )
	{
		var rules = PylonRulesOf( objectId );
		var looping = PylonRulesOf( objectId, 1 );
		var shape = ShapeOfTrack( objectId );
		float price = 0;
		for ( int i = 0; i < pylons.Count; i++ )
		{
			var (tile, level, _, loop) = pylons[i];
			var next = i + 1 < pylons.Count ? pylons[i + 1].Tile : start;
			var rate = loop == 0 ? rules : looping;
			price += rate.PerPylon + rate.PerLength * ((Vector2)(next - tile)).Length() +
				rate.PerHeight * LevelHeight( shape, level ) / 10;
		}
		return Mathf.RoundToInt( price );
	}

	/// <summary>Redraws the track being built.</summary>
	public void ShowTrackDraft( int objectId, Vector2I anchor, IReadOnlyList<(Vector2I Tile, int Level, float Yaw, int Loop)> pylons, bool closed, Vector3[]? stationPoints = null )
	{
		ClearTrackDraft();
		_draft = DrawCoaster( objectId, Pylons( anchor, pylons ), anchor, closed, stationPoints, stationIndex: 1 );
	}

	internal Vector3[] DraftExtension( int objectId, Vector2I anchor,
		IReadOnlyList<(Vector2I Tile, int Level, float Yaw, int Loop)> track, Vector3[] stationPoints,
		int from, bool closed )
	{
		if ( _draft == null || from < 0 || from >= track.Count ) return [];
		var shape = ShapeOfTrack( objectId );
		var pylons = Pylons( anchor, track );
		bool ordinary = stationPoints.Length == 3 && track.Count >= 4;
		var (_, _, tops, _, east, south, _, knots) = RailLayout( objectId, shape, _draft, pylons, anchor,
			closed, stationPoints, 1, ordinary, false );
		using var curve = new Curve3D();
		// If neither handle descends, no profile correction can affect this span.
		if ( !IsWorldPark && _terrainHeightField != null )
			for ( int i = from; i < knots.Length - (closed ? 0 : 1); ++i )
			{
				if ( knots[i].Out.Y >= 0 && knots[(i + 1) % knots.Length].In.Y >= 0 ) continue;
				var banks = AutoBanks( shape, pylons, tops, east, south, closed );
				if ( ordinary ) Array.Clear( banks, 1, 3 );
				BakeRailProfile( _draft, shape, curve, knots, banks, east, south, closed, false );
				curve.ClearPoints();
				break;
			}
		for ( int i = from; i < knots.Length + (closed ? 1 : 0); ++i )
		{
			var knot = knots[i % knots.Length];
			curve.AddPoint( knot.Top, knot.In, knot.Out );
		}
		return curve.TessellateEvenLength( 6, 3f ).Select( _draft.ToGlobal ).ToArray();
	}

	public void ClearTrackDraft()
	{
		if ( _draft != null && IsInstanceValid( _draft ) )
			_draft.QueueFree();
		_draft = null;
	}

	/// <summary>Turns the draft into the ride's track: it goes with the ride from then on.</summary>
	public void KeepTrackDraft( Node3D ride, Vector2I anchor )
	{
		if ( _draft == null )
			return;
		TieToRide( _draft, ride, anchor );
		_draft = null;
	}
}
