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

	public bool IsTrackRide( int objectId )
		=> _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == objectId ) is { WadPath.Length: > 0 } ride &&
		   new[] { "stdpylon.MD2", "pylon.MD2", "pole.MD2" }.Any( file => _fs.FileExists( $"{ride.WadPath}/{file}" ) );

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
	public void ShowTrackDraft( int objectId, Vector2I anchor, IReadOnlyList<(Vector2I Tile, int Level, float Yaw, int Loop)> pylons, bool closed )
	{
		ClearTrackDraft();
		_draft = DrawCoaster( objectId, Pylons( anchor, pylons ), anchor, closed );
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
