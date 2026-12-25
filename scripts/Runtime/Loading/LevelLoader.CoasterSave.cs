using Godot;
using OpenTP;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// A ride's track travels with it in an OpenTP save. Original saves keep their coasters in
// chunks that are not read yet.
public partial class LevelLoader
{
	internal const string TrackMeta = "track";

	private static void Remember( Node3D holder, IReadOnlyList<CosPylon> pylons, bool closed )
		=> holder.SetMeta( TrackMeta, JsonSerializer.Serialize( new SavedTrack
		{
			Closed = closed,
			Pylons = pylons.Select( p => new SavedPylon( p.Cell.X, p.Cell.Y, p.Kind,
				float.IsNaN( p.ValueE0 ) ? null : p.ValueE0, LoopOf( p.Flags ) )
			{
				Loft = float.IsNaN( p.ValueE8 ) ? null : p.ValueE8, Pitch = p.ValueDC, Bank = p.ValueD8,
			} ).ToList(),
		} ) );

	private static int LoopFlags( int loop ) => loop switch { 1 => LoopStart, 2 => LoopEnd, _ => 0 };

	/// <summary>The track of a placed ride, or null when it has none.</summary>
	internal static SavedTrack? TrackOf( Node3D ride )
		=> ride.HasMeta( TrackMeta ) ? JsonSerializer.Deserialize<SavedTrack>( ride.GetMeta( TrackMeta ).AsString() ) : null;

	/// <summary>Stands a saved track with the ride just put back, and takes its ground.</summary>
	private void RestoreTrack( Node3D ride, int objectId, Vector2I anchor, SavedTrack? track )
	{
		if ( track == null )
			return;
		var pylons = track.Pylons.Select( p => new CosPylon( new CosCell( p.X, p.Y, false, false ), LoopFlags( p.Loop ), p.Level,
			p.Yaw ?? float.NaN, p.Loft ?? float.NaN, p.Bank, p.Pitch, [] ) ).ToList();
		if ( DrawCoaster( objectId, pylons, anchor, track.Closed ) is not { } holder )
			return;
		var cells = pylons.Select( p => anchor + new Vector2I( p.Cell.X, p.Cell.Y ) ).Distinct().ToList();
		_terrainModule.UnlockRestoredTiles( cells, building: true );
		_terrainModule.Reserve( anchor, cells.Where( cell => _terrainModule.CanReserve( [cell] ) ).ToList() );
		TieToRide( holder, ride, anchor );
	}

	/// <summary>The running park as a save's text, for the headless test.</summary>
	public string CapturePark() => CaptureSave()?.ToJson() ?? "";

	/// <summary>Reloads the park from such a text, for the headless test.</summary>
	public void LoadPark( string json )
		=> EnterFromFiles( PlayerName ?? "OpenTP", CurrentLevel, null, ParkSnapshot.FromJson( json ) );
}
