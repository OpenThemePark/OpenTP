using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Rides;

public sealed partial class NativeBumperWorld
{
	// Derive the canonical station again from the inverse of 0066a210.
	// This also rejects a changed spawn, a different heading and byte wrap.
	private static bool ValidStation( NativeKartTrack.Station? station )
	{
		if ( station == null ) return false;
		var (dx, dy) = station.Rotation switch
		{
			0 => (4, 1), 90 => (1, -5), 180 => (-5, -2), 270 => (-2, 4), _ => (0, 0)
		};
		var anchor = new NativeCell( (byte)(station.Forward.X - dx), (byte)(station.Forward.Y - dy) );
		return NativeKartTrack.Locate( anchor, station.Rotation ) == station;
	}

	// The stored path is the ordered list of section tiles. Rebuild all flags
	// and links from it. Pool IDs and the position in each list are preserved
	// even when a different attraction occupied earlier slots before demolition.
	private static void CheckTrack( RideSnapshot r, AreaSnapshot[] areas, Ride? restore = null )
	{
		if ( r.Track is not { Path.Length: > 0 and <= 1025 } s || !ValidStation( s.Station ) ||
			(r.X, r.Y) != (s.Station.Spawn.X, s.Station.Spawn.Y) )
			throw new InvalidDataException( "Invalid track station." );
		var scarab = r.Type == -4 ? NativeScarabTrack.TraceOrdered( s.Station, s.Path ) : null;
		var track = r.Type == -5 ? NativeKartTrack.TraceOrdered( s.Station, -5, s.Path ) : scarab?.Track;
		if ( track == null ) throw new InvalidDataException( "Incomplete saved track." );
		IReadOnlyList<NativeKartTrack.Buoy> targets = scarab?.Buoys ?? [track.Platform.Start, .. track.Buoys];
		if ( r.Path.Length != targets.Count ) throw new InvalidDataException( "Invalid track targets." );
		for ( int i = 0; i < targets.Count; ++i )
		{
			if ( (r.Path[i].X, r.Path[i].Y) != (targets[i].Position.X, targets[i].Position.Y) )
				throw new InvalidDataException( "Moved track target." );
			if ( restore != null ) restore.Path[i].Flags = targets[i].Flags;
		}

		var chain = areas.Where( a => a.Ride == r.Index ).ToArray();
		int j = 0;
		var area = restore?.Arena;
		// Global allocation prepends every area. The last section therefore
		// comes first in the saved chain, with its inner arc before the outer.
		for ( int i = track.Sections.Count - 1; i >= 0; --i )
		{
			foreach ( var wall in track.Sections[i].Colliders )
			{
				if ( j == chain.Length || (chain[j].X, chain[j].Y, chain[j].Radius) !=
					(wall.Position.X, wall.Position.Y, wall.RadiusX) )
					throw new InvalidDataException( "Invalid track boundary." );
				j++;
				if ( area == null ) continue;
				area.RadiusY = wall.RadiusY;
				area.Flags = wall.Flags;
				if ( i >= 2 && (wall.Flags & 0x40) == 0 )
				{
					var target = restore!.Path[targets.Count - track.Sections.Count + i];
					area.Buoy = target;
					target.Area = area;
				}
				area = area.Previous;
			}
		}
		if ( j != chain.Length ) throw new InvalidDataException( "Unexpected track boundary." );
		if ( restore != null ) restore.Track = track;
	}
}
