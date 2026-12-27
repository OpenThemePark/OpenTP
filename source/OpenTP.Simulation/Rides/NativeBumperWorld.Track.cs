namespace OpenTP.Simulation.Rides;

public sealed partial class NativeBumperWorld
{
	// Check the shared pools before the park commits the ticket and track cost.
	public bool HasTrackSpace( NativeKartTrack track )
	{
		int extra = track.Type == -4 ? NativeScarabTrack.GridSize : 0;
		return ValidStation( track.Platform ) && Array.IndexOf( _rides, null ) >= 0 &&
			track.Buoys.Count + extra + 1 <= _buoys.Length - _buoyCount &&
			track.Sections.Sum( section => section.Colliders.Count ) <= 0x800 - _areas.Count;
	}

	/// <summary>00694be0, 0069c030. Flat track with the eight starting positions
	/// supplied separately for -4 only. No pool changes on failure.</summary>
	public Ride? CreateTrack( NativeKartTrack track, IReadOnlyList<NativeKartTrack.Buoy>? grid = null )
	{
		int extra = track.Type == -4 ? NativeScarabTrack.GridSize : 0;
		if ( !HasTrackSpace( track ) || (grid?.Count ?? 0) != extra ||
			NewRide( track.Type ) is not { } ride ) return null;
		if ( extra != 0 )
		{
			var path = track.Sections.Select( s => s.Tile ).ToArray();
			var scarab = NativeScarabTrack.TraceOrdered( track.Platform, path );
			if ( scarab == null || !scarab.Buoys.Take( extra ).SequenceEqual( grid! ) ) return null;
		}
		ride.Track = track;
		(ride.X, ride.Y) = (track.Platform.Spawn.X, track.Platform.Spawn.Y);
		void Append( NativeKartTrack.Buoy target, Area? area = null )
		{
			AddBuoy( ride, target.Position.X, target.Position.Y );
			var b = ride.Path[^1];
			b.Flags = target.Flags;
			b.Area = area;
			if ( area != null ) area.Buoy = b;
		}
		if ( grid != null ) foreach ( var item in grid ) Append( item );
		Append( track.Platform.Start );
		for ( int i = 0; i < track.Sections.Count; i++ )
		{
			var walls = track.Sections[i].Colliders;
			// Creation order in the global pool is the reverse of the section's chain.
			Area? outer = null;
			for ( int j = walls.Count - 1; j >= 0; --j )
			{
				var wall = walls[j];
				AddArea( ride, wall.Position.X, wall.Position.Y, wall.RadiusX );
				ride.Arena.RadiusY = wall.RadiusY;
				ride.Arena.Flags = wall.Flags;
				outer ??= ride.Arena;
			}
			if ( i >= 2 ) Append( track.Buoys[i - 2], outer );
		}
		_rides[ride.Index] = ride;
		SetSpeed( ride, 50 );
		return ride;
	}

	// 006977b9..0069787e. +18 of a section buoy points to its outer boundary.
	private void AdvanceTrackBuoy( Vehicle vehicle, Buoy buoy )
	{
		if ( buoy.Area != null )
		{
			if ( !Inside( vehicle.X, vehicle.Y, buoy.Area ) )
			{
				vehicle.OffsetX = vehicle.OffsetY = 0;
				vehicle.Flags |= Retarget;
				return;
			}
			vehicle.Area = buoy.Area;
		}
		NextTrackTarget( vehicle, buoy );
	}

	private void NextTrackTarget( Vehicle vehicle, Buoy buoy )
	{
		var ride = vehicle.Ride;
		int i = ride.Path.IndexOf( buoy );
		do { i = (i + 1) % ride.Path.Count; } while ( (ride.Path[i].Flags & 2) != 0 );
		vehicle.Target = ride.Path[i].Index;
		vehicle.OffsetY = vehicle.OffsetX;
		vehicle.OffsetX = (int)(ride.ArrivalRadius / 2 - random.Next() % (uint)ride.ArrivalRadius);
		vehicle.Flags |= Retarget;
	}

	// 00696b3f..00696bf2. Repeated collisions within 33 ticks skip a blocked target.
	private void CheckTrackProgress( Vehicle vehicle )
	{
		if ( vehicle.Hits <= 0 || vehicle.HitTimer++ < 32 ) return;
		if ( vehicle.Hits > 16 )
			NextTrackTarget( vehicle, vehicle.Area?.Buoy ?? vehicle.Ride.Path.First( b => (b.Flags & 4) != 0 ) );
		vehicle.Hits = vehicle.HitTimer = 0;
	}

	// 006997a0. The centre belongs to every quadrant, even on a bend.
	private static bool Inside( int x, int y, Area? area )
	{
		if ( area == null ) return false;
		int dx = area.X - x, dy = area.Y - y;
		if ( dx == 0 && dy == 0 ) return true;
		int quadrant = (dx < 0 ? 4 : 2) | (dy < 0 ? 8 : 16);
		if ( (area.Flags & quadrant) != quadrant ) return false;
		return (area.Flags & 0x20) != 0
			? Math.Abs( dx ) <= area.Radius && Math.Abs( dy ) <= area.RadiusY
			: Length( dx, dy ) <= area.Radius;
	}

	// 006994f0. Rectangles and complete circles span all four quadrants.
	private static bool Joined( Area? a, Area? b )
	{
		if ( a == b ) return true;
		if ( a == null || b == null ) return false;
		if ( ((a.Flags | b.Flags) & 0x1e) != 0x1e ) return a.X == b.X && a.Y == b.Y;
		if ( (a.Flags & 0x1e) == 0x1e ) (a, b) = (b, a);
		int dx = b.X - a.X, dy = b.Y - a.Y;
		if ( (a.Flags & 0x1e) != 0x1e )
		{
			if ( !((a.Flags & 2) != 0 && dx < 0 || (a.Flags & 4) != 0 && dx > 0 ||
				(a.Flags & 8) != 0 && dy > 0 || (a.Flags & 16) != 0 && dy < 0) ) return false;
			if ( (b.Flags & 0x1e) != 0x1e ) return Math.Abs( dx ) + Math.Abs( dy ) == 0x1800;
		}
		return Length( dx, dy ) < Math.Max( a.Radius, a.RadiusY ) + Math.Max( b.Radius, b.RadiusY );
	}

	// 00699355 and 00697baf. Steer to a point on the bend, not its centre.
	private static (int X, int Y) WaypointOf( Area area ) =>
		(area.X + ((area.Flags & 2) == 0 ? 0x87c : (area.Flags & 4) == 0 ? -0x87c : 0),
		 area.Y + ((area.Flags & 8) == 0 ? -0x87c : (area.Flags & 16) == 0 ? 0x87c : 0));

	// 00699d42..00699e05.
	private static void ReflectRectangle( Vehicle v, Area a, int dx, int dy, int travel )
	{
		int depth = 0;
		if ( Math.Abs( dx ) > a.Radius )
		{
			v.Vx = -v.Ride.Bounce * v.Vx / 1024;
			v.X = a.X + Math.Sign( dx ) * a.Radius;
			depth = Math.Abs( dx ) - a.Radius;
		}
		if ( Math.Abs( dy ) > a.RadiusY )
		{
			v.Vy = -v.Ride.Bounce * v.Vy / 1024;
			v.Y = a.Y + Math.Sign( dy ) * a.RadiusY;
			depth = Math.Abs( dy ) - a.RadiusY;
		}
		if ( v.Ride.Type == -5 ) WaterSpin( v, travel, Angle( v.Vx, -v.Vy ), depth );
	}

	// 006998c0. Inner arcs are obstacles, never navigable areas.
	private void KeepOutsideBends( Vehicle v )
	{
		foreach ( var a in _areas )
		{
			if ( (a.Flags & 0x40) == 0 || !Inside( v.X, v.Y, a ) ) continue;
			int dx = v.X - a.X, dy = v.Y - a.Y;
			int travel = Angle( -v.SavedVx, v.SavedVy );
			int outward = Angle( dx, -dy );
			int delta = travel - outward & 511;
			if ( delta is >= 128 and <= 384 ) continue;
			int speed = Root( v.SavedVx * v.SavedVx + v.SavedVy * v.SavedVy );
			int push = speed * Sine[delta + 128 & 511] * 4 / 1024 * (v.Ride.Bounce + 1024) / 1024;
			v.Vx += Sine[outward & 511] * push * 4 / 1024;
			v.Vy += Sine[outward + 128 & 511] * push * 4 / 1024;
			v.Flags |= 0x50000;
			int distance = Length( dx, dy );
			if ( distance == 0 ) continue;
			v.X = a.X + a.Radius * dx / distance;
			v.Y = a.Y + a.Radius * dy / distance;
			if ( v.Ride.Type == -5 )
				WaterSpin( v, travel, Angle( -v.Vx, v.Vy ), Math.Abs( distance - a.Radius ) );
		}
	}
}
