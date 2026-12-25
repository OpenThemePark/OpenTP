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

	public PylonRules PylonRulesOf( int objectId )
	{
		var ride = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == objectId );
		var text = ride != null && _fs.FileExists( $"{ride.WadPath}/coaster.sam" )
			? System.Text.Encoding.Latin1.GetString( _fs.ReadAllBytes( $"{ride.WadPath}/coaster.sam" ) )
			: "";
		float Value( string key, float otherwise )
			=> Regex.Match( text, $@"(?m)^asPylonControls\[0\]\.{key}[ \t]+(\d+(\.\d+)?)" ) is { Success: true } match
				? float.Parse( match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture )
				: otherwise;
		return new( (int)Value( "uiMaxStackedPylons", 4 ), Value( "fCostPerUnit", 40 ),
			Value( "fCostPer2DLength", 10 ), Value( "fCostPerHeight", 10 ) );
	}

	// The station's own point of the loop, then the pylons in the order they were set.
	private static List<OpenTP.CosPylon> Loop( Vector2I anchor, IReadOnlyList<(Vector2I Tile, int Level)> pylons )
		=> pylons.Select( p => (Cell: p.Tile - anchor, p.Level) ).Prepend( (Cell: Vector2I.Zero, Level: -1) )
			.Select( p => new OpenTP.CosPylon( new OpenTP.CosCell( p.Cell.X, p.Cell.Y, false, false ), 0, p.Level,
				float.NaN, 0, 0, 0, [] ) )
			.ToList();

	public int TrackPrice( int objectId, Vector2I anchor, IReadOnlyList<(Vector2I Tile, int Level)> pylons )
	{
		var rules = PylonRulesOf( objectId );
		float price = 0;
		var last = anchor;
		foreach ( var (tile, level) in pylons )
		{
			// World units: ten a tile, and the pylon models' 8.73 plus 18.88 a level.
			price += rules.PerPylon + rules.PerLength * 10 * ((Vector2)(tile - last)).Length() +
				rules.PerHeight * (8.73f + level * 18.88f);
			last = tile;
		}
		if ( pylons.Count > 0 )
			price += rules.PerLength * 10 * ((Vector2)(anchor - last)).Length();
		return Mathf.RoundToInt( price );
	}

	/// <summary>Redraws the track being built.</summary>
	public void ShowTrackDraft( int objectId, Vector2I anchor, IReadOnlyList<(Vector2I Tile, int Level)> pylons )
	{
		ClearTrackDraft();
		if ( pylons.Count > 0 )
			_draft = DrawCoaster( objectId, Loop( anchor, pylons ), anchor );
	}

	public void ClearTrackDraft()
	{
		if ( _draft != null && IsInstanceValid( _draft ) )
			_draft.QueueFree();
		_draft = null;
	}

	/// <summary>Turns the draft into the ride's track: it goes with the ride from then on.</summary>
	public void KeepTrackDraft( Node3D ride )
	{
		if ( _draft == null )
			return;
		TieToRide( _draft, ride );
		_draft = null;
	}
}
