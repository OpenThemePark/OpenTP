using System;
using System.Collections.Generic;

namespace OpenTP.Simulation.World;

/// <summary>A 16.16 fixed point pair of the original steering code. One tile is 0x10000.</summary>
public readonly record struct NativeVector( int X, int Y )
{
	public static NativeVector operator +( NativeVector a, NativeVector b ) => new( a.X + b.X, a.Y + b.Y );
	public static NativeVector operator -( NativeVector a, NativeVector b ) => new( a.X - b.X, a.Y - b.Y );
	public static NativeVector operator -( NativeVector a ) => new( -a.X, -a.Y );

	public static NativeVector TileCentre( int x, int y ) => new( (x << 16) + 0x8000, (y << 16) + 0x8000 );

	internal static int Multiply( int a, int b ) => (int)((long)a * b >> 16);

	internal static int Divide( int a, int b ) => (int)(((long)a << 16) / b);

	/// <summary>Game.exe:0063bf80.</summary>
	internal NativeVector Scale( int factor ) => new( Multiply( X, factor ), Multiply( Y, factor ) );

	/// <summary>Game.exe:0063c0d0.</summary>
	internal NativeVector Over( int divisor ) => new( Divide( X, divisor ), Divide( Y, divisor ) );

	/// <summary>Game.exe:0063d630, the longer side plus half the shorter one.</summary>
	internal int Approximate()
	{
		var x = X < 0 ? -X : X;
		var y = Y < 0 ? -Y : Y;
		return x - ((y < x ? y : x) >> 1) + y;
	}

	/// <summary>The length as 0063e010 computes it, losing low bits on long vectors.</summary>
	internal int Length()
	{
		var x = X < 0 ? (uint)-X : (uint)X;
		var y = Y < 0 ? (uint)-Y : (uint)Y;
		if ( ((x | y) & 0xfffff000) == 0 )
			return (int)Root( x * x + y * y );
		var shift = ((x | y) & 0xffc00000) == 0 ? 8 : 18;
		return (int)Root( (x >> shift) * (x >> shift) + (y >> shift) * (y >> shift) ) << shift;
	}

	/// <summary>Game.exe:005d2060, a truncated FSQRT of an unsigned dword.</summary>
	internal static uint Root( uint value ) => (uint)Math.Sqrt( value );

	/// <summary>Game.exe:0063e010.</summary>
	internal NativeVector Limit( int maximum )
	{
		var length = Length();
		return length < maximum ? this : Scale( Divide( maximum, length ) );
	}
}

/// <summary>What a walking person reads of the park.</summary>
public interface INativeWalkMap
{
	/// <summary>005d7b60: whether the step from a tile to its neighbour is closed.</summary>
	bool Closed( int x, int y, int direction, int mode );

	/// <summary>005d8320: the stamp of the last ground change in a 16 tile block.</summary>
	uint GroundStamp( int blockX, int blockY );

	/// <summary>005d81f0: a new stamp, taken by each new route.</summary>
	uint NextStamp();
}

/// <summary>
/// The persons standing on each tile, the most recent arrival first (005d8b40, 005d8bb0,
/// 00637b70).
/// </summary>
public sealed class NativeCrowd
{
	private readonly Dictionary<(int X, int Y), List<NativeWalker>> _tiles = [];

	internal void Add( NativeWalker walker )
	{
		if ( !_tiles.TryGetValue( walker.Cell, out var chain ) )
			_tiles[walker.Cell] = chain = [];
		chain.Insert( 0, walker );
	}

	internal void Remove( NativeWalker walker, (int, int) cell )
	{
		if ( _tiles.TryGetValue( cell, out var chain ) )
			chain.Remove( walker );
	}

	internal IReadOnlyList<NativeWalker> At( int x, int y )
		=> _tiles.TryGetValue( (x, y), out var chain ) ? chain : [];
}

/// <summary>
/// The walking of a person, the object at person+0xec: route (0063e3a0), movement step
/// (0063dd20) and its forces avoid_walls (0063c630), follow_path (0063d060) and separation
/// (0063c150), weighted as 0063eaa0 registers them.
/// </summary>
public sealed class NativeWalker
{
	// 0063ed10.
	public const int Radius = 0x3333, MaximumForce = 0x6666, MaximumSpeed = 0x3333;
	private const int Window = 5;

	private readonly INativeWalkMap _map;
	private readonly NativeCrowd _crowd;
	private readonly NativePathSearch _search;
	private readonly NativeVector[] _points = new NativeVector[Window];
	private readonly int[] _segments = new int[Window - 1];
	private NativeVector _destination;
	private int _count, _window, _index;
	private int _total, _withinWindow, _beyondWindow, _progress;
	private uint _stamp;

	public NativeVector Position { get; private set; }
	public NativeVector Velocity { get; private set; }

	/// <summary>+0xb4: 0 inside the park, 1 outside it.</summary>
	public int Mode { get; set; }

	/// <summary>+0x60: there is no further point to walk to.</summary>
	public bool Arrived { get; private set; } = true;

	/// <summary>+0xb8: the last route could not be found.</summary>
	public bool Failed { get; private set; }

	/// <summary>+0xb0: one bit per recent step that was refused or made no progress.</summary>
	public uint StuckHistory { get; private set; }

	public int PointCount => _count;
	public int PointIndex => _index;
	public int ProgressMade => _progress;

	internal (int X, int Y) Cell => (Position.X >> 16, Position.Y >> 16);

	public NativeWalker( INativeWalkMap map, NativeCrowd crowd, NativeVector position, int mode )
	{
		_map = map;
		_crowd = crowd;
		Mode = mode;
		Position = position;
		_search = new NativePathSearch( ( cell, direction ) => map.Closed( cell.X, cell.Y, direction, Mode ) );
		crowd.Add( this );
	}

	// Continuation of 0063dd20 and 0063e3a0. A new search would discard the
	// five-point window and the progress used by the stuck test.
	public sealed record Snapshot( NativeVector Position, NativeVector Velocity, int Mode, bool Arrived, bool Failed,
		uint StuckHistory, NativeVector Destination, NativeVector[] Points, int[] Segments, int Count, int WindowSize,
		int Index, int Total, int Within, int Beyond, int Progress, uint Stamp );

	internal Snapshot Capture() => new( Position, Velocity, Mode, Arrived, Failed, StuckHistory, _destination,
		[.. _points], [.. _segments], _count, _window, _index, _total, _withinWindow, _beyondWindow, _progress, _stamp );

	internal void Restore( Snapshot s )
	{
		Velocity = s.Velocity;
		Arrived = s.Arrived;
		Failed = s.Failed;
		StuckHistory = s.StuckHistory;
		_destination = s.Destination;
		s.Points.CopyTo( _points, 0 );
		s.Segments.CopyTo( _segments, 0 );
		(_count, _window, _index) = (s.Count, s.WindowSize, s.Index);
		(_total, _withinWindow, _beyondWindow, _progress, _stamp) = (s.Total, s.Within, s.Beyond, s.Progress, s.Stamp);
	}

	public void Leave() => _crowd.Remove( this, Cell );

	/// <summary>Game.exe:0060bd80: put down somewhere else, standing still with no route.</summary>
	public void Teleport( NativeVector position )
	{
		_crowd.Remove( this, Cell );
		Position = position;
		Velocity = default;
		_count = _window = _index = _total = _withinWindow = _beyondWindow = _progress = 0;
		StuckHistory = 0;
		Arrived = true;
		Failed = false;
		_crowd.Add( this );
	}

	/// <summary>One straight step towards a point, for the way onto an attraction.</summary>
	/// <returns>Whether the point is reached.</returns>
	public bool StepTowards( NativeVector target )
	{
		var left = Cell;
		var way = target - Position;
		Position = way.Approximate() <= MaximumSpeed ? target : Position + way.Limit( MaximumSpeed );
		if ( Cell != left )
		{
			_crowd.Remove( this, left );
			_crowd.Add( this );
		}

		return Position == target;
	}

	/// <summary>Game.exe:0063ee80.</summary>
	public bool SetDestination( NativeVector destination ) => Route( destination, false );

	/// <summary>Game.exe:0063e8d0, how much of the route is behind, 0x10000 when arrived.</summary>
	public int Progress()
	{
		if ( Arrived )
			return 0x10000;
		var remaining = _beyondWindow + _withinWindow + (_points[_index] - Position).Approximate();
		return _total == 0 ? 0x10000 : 0x10000 - NativeVector.Divide( remaining, _total );
	}

	/// <summary>Game.exe:0063dd20, then the tile chain update of 0060b460.</summary>
	public void Step()
	{
		var force = AvoidWalls().Limit( MaximumForce ).Scale( 0xe666 );
		force += FollowPath().Limit( MaximumForce ).Scale( 0x8000 );
		force += Separation().Limit( MaximumForce ).Scale( 0x1999 );
		// The mass is 1.0.
		Velocity = (Velocity + force.Limit( MaximumForce )).Limit( MaximumSpeed );

		var next = Position + Velocity;
		var left = Cell;
		if ( CanMove( Position, next ) )
			Position = next;
		else
			StuckHistory = StuckHistory << 1 | 1;

		var progress = Progress();
		StuckHistory <<= 1;
		if ( progress <= _progress )
			StuckHistory |= 1;
		_progress = progress;

		if ( Cell != left )
		{
			_crowd.Remove( this, left );
			_crowd.Add( this );
		}
	}

	/// <summary>Game.exe:0063e3a0. A renewed route starts at the centre of the current tile.</summary>
	private bool Route( NativeVector destination, bool fromHere )
	{
		var start = new NativeCell( (byte)(Position.X >> 16), (byte)(Position.Y >> 16) );
		var target = new NativeCell( (byte)(destination.X >> 16), (byte)(destination.Y >> 16) );
		var found = _search.Find( start, target );
		_destination = destination;
		if ( found == null )
		{
			_count = _window = _index = _total = _withinWindow = _beyondWindow = _progress = 0;
			StuckHistory = 0;
			Arrived = Failed = true;
			return false;
		}

		var route = new List<NativeCell>( found );
		if ( fromHere )
		{
			route.Insert( 0, start );
			if ( found.Count >= 0xfc )
				route.RemoveAt( route.Count - 1 );
		}

		_count = route.Count;
		_window = Math.Min( _count, Window );
		_total = _count == 0 ? 0 : (Centre( route[0] ) - Position).Approximate();
		_withinWindow = _beyondWindow = 0;
		for ( var i = 0; i < _count - 1; i++ )
		{
			var length = (Centre( route[i] ) - Centre( route[i + 1] )).Approximate();
			_total += length;
			if ( i < _window - 1 )
				_withinWindow += _segments[i] = length;
			else
				_beyondWindow += length;
		}

		for ( var i = 0; i < _window; i++ )
			_points[i] = Centre( route[i] );

		_progress = _index = 0;
		StuckHistory = 0;
		Arrived = Failed = false;
		_stamp = _map.NextStamp();
		return true;
	}

	private static NativeVector Centre( NativeCell cell ) => NativeVector.TileCentre( cell.X, cell.Y );

	private void Reroute()
	{
		if ( !Route( _destination, true ) )
			Failed = true;
	}

	private NativeVector FollowPath()
	{
		if ( _map.GroundStamp( Position.X >> 20, Position.Y >> 20 ) > _stamp )
			Reroute();

		if ( !Arrived )
		{
			var remaining = (_points[_index] - Position).Approximate() + _beyondWindow + _withinWindow;
			if ( _total != 0 && NativeVector.Divide( remaining, _total ) != 0 && Progress() != 0x10000 )
			{
				var stuck = 0;
				for ( var bit = 0; bit < 15; bit++ )
					stuck += (int)(StuckHistory >> bit) & 1;
				if ( NativeVector.Divide( stuck << 16, 0xf0000 ) >= 0x6666 )
					Reroute();
			}
		}

		if ( _count == 0 || Arrived )
			return -Velocity;

		NativeVector point;
		if ( _index == _count - 1 )
		{
			point = _destination;
			if ( (point - Position).Approximate() < NativeVector.Multiply( 0x19999, Radius ) )
				Arrived = true;
		}
		else
		{
			if ( (_points[_index] - Position).Approximate() < NativeVector.Multiply( 0x20000, Radius ) )
			{
				// The fifth point has no segment in the window; the original reads an unused
				// field there and recomputes the total on the next line but one.
				if ( _index < _segments.Length )
					_withinWindow -= _segments[_index];
				_index++;
				// The window of five points is used up: search again from here.
				if ( _index == _window )
					Route( _destination, false );
			}

			point = _points[_index];
		}

		var towards = point - Position;
		if ( _index < _count - 1 )
			return towards - Velocity;

		// Slow down on the last point.
		var length = towards.Length();
		if ( length == 0 )
			return default;
		var speed = Math.Min( MaximumSpeed, NativeVector.Divide( length, 0x20000 ) );
		return towards.Scale( NativeVector.Divide( speed, length ) ) - Velocity;
	}

	private NativeVector Separation()
	{
		if ( (_index == _count - 1 || Arrived) && (Position - _points[_index]).Approximate() <= Radius + 0x10000 )
			return default;

		const int reach = Radius * 2, near = reach >> 8, tiles = (reach + 0xffff) >> 16;
		var force = default( NativeVector );
		var met = 0;
		var (centreX, centreY) = Cell;
		for ( var y = centreY - tiles; y <= centreY + tiles; y++ )
		for ( var x = centreX - tiles; x <= centreX + tiles; x++ )
		{
			if ( x is < 0 or >= 128 || y is < 0 or >= 128 )
				continue;

			foreach ( var other in _crowd.At( x, y ) )
			{
				if ( other == this )
					continue;

				var dx = (short)(other.Position.X >> 8) - (Position.X >> 8);
				var dy = (short)(other.Position.Y >> 8) - (Position.Y >> 8);
				var squared = dx * dx + dy * dy;
				if ( squared == 0 || squared >= near * near )
					continue;

				var away = Position - other.Position;
				var distance = away.Approximate();
				if ( distance < Radius * 2 + 0x10000 && distance != 0 )
					force += away.Over( distance );
				if ( ++met > 4 )
					return force;
			}
		}

		return force;
	}

	private bool Closed( int x, int y, int direction ) => _map.Closed( (byte)x, (byte)y, direction, Mode );

	private NativeVector AvoidWalls()
	{
		var predicted = Position + Velocity.Scale( 0x10000 );
		var tileX = (int)((uint)Position.X >> 16);
		var tileY = (int)((uint)Position.Y >> 16);
		var heading = predicted - Position;
		var length = heading.Length();
		if ( length != 0 )
			heading = heading.Over( length );
		bool east = heading.X >= 0, south = heading.Y >= 0;

		if ( east && Closed( tileX, tileY, 1 ) )
		{
			var edge = (tileX + 1 << 16) - Radius;
			if ( edge < predicted.X )
				return new NativeVector( (edge - predicted.X) * 2, 0 );
		}
		if ( !east && Closed( tileX, tileY, 3 ) )
		{
			var edge = (tileX << 16) + Radius;
			if ( predicted.X < edge )
				return new NativeVector( (edge - predicted.X) * 2, 0 );
		}
		if ( south && Closed( tileX, tileY, 2 ) )
		{
			var edge = (tileY + 1 << 16) - Radius;
			if ( edge < predicted.Y )
				return new NativeVector( 0, (edge - predicted.Y) * 2 );
		}
		if ( !south && Closed( tileX, tileY, 0 ) )
		{
			var edge = (tileY << 16) + Radius;
			if ( predicted.Y < edge )
				return new NativeVector( 0, (edge - predicted.Y) * 2 );
		}

		// The outer corners of the diagonal neighbours.
		NativeVector force;
		if ( south )
		{
			if ( east && (Closed( tileX + 1, tileY + 1, 0 ) || Closed( tileX + 1, tileY + 1, 3 ))
				&& !Closed( tileX, tileY + 1, 0 ) && !Closed( tileX + 1, tileY, 3 )
				&& Corner( heading, length, tileX + 1, tileY + 1, out force ) )
				return force;
			if ( !east && (Closed( tileX - 1, tileY + 1, 0 ) || Closed( tileX - 1, tileY + 1, 1 ))
				&& !Closed( tileX, tileY + 1, 0 ) && !Closed( tileX - 1, tileY, 1 )
				&& Corner( heading, length, tileX, tileY + 1, out force ) )
				return force;
		}
		else
		{
			if ( !east && (Closed( tileX - 1, tileY - 1, 2 ) || Closed( tileX - 1, tileY - 1, 1 ))
				&& !Closed( tileX - 1, tileY, 1 ) && !Closed( tileX, tileY - 1, 2 )
				&& Corner( heading, length, tileX, tileY, out force ) )
				return force;
			if ( east && (Closed( tileX + 1, tileY - 1, 2 ) || Closed( tileX + 1, tileY - 1, 3 ))
				&& !Closed( tileX + 1, tileY, 3 ) && !Closed( tileX, tileY - 1, 2 )
				&& Corner( heading, length, tileX + 1, tileY, out force ) )
				return force;
		}

		return default;
	}

	/// <summary>Game.exe:0063a4b0, where the heading meets a circle of the person's radius.</summary>
	private bool Corner( NativeVector heading, int reach, int x, int y, out NativeVector force )
	{
		force = default;
		var corner = new NativeVector( x << 16, y << 16 );
		var from = Position - corner;
		var a = NativeVector.Multiply( heading.Y, heading.Y ) + NativeVector.Multiply( heading.X, heading.X );
		var b = NativeVector.Multiply( heading.X, from.X ) + NativeVector.Multiply( heading.Y, from.Y );
		var c = NativeVector.Multiply( from.Y, from.Y ) - NativeVector.Multiply( Radius, Radius )
			+ NativeVector.Multiply( from.X, from.X );
		var twice = b * 2;
		var discriminant = NativeVector.Multiply( twice, twice ) + NativeVector.Multiply( a, c ) * -4;
		if ( discriminant < 1 )
			return false;

		// The original takes the root of the raw fixed point value.
		var root = (int)NativeVector.Root( (uint)discriminant );
		var far = root - b * 2;
		var behind = -(root + twice);
		var distance = (-far != root + twice && far <= behind ? far : behind) >> 1;
		if ( distance <= 0 || distance > reach )
			return false;

		force = (Position + heading.Scale( distance ) - corner).Over( Radius );
		return true;
	}

	/// <summary>Game.exe:0063f5d0: one tile at a time, and no cutting of closed corners.</summary>
	private bool CanMove( NativeVector from, NativeVector to )
	{
		int fromX = (int)((uint)from.X >> 16), fromY = (int)((uint)from.Y >> 16);
		int toX = (int)((uint)to.X >> 16), toY = (int)((uint)to.Y >> 16);
		if ( fromX >= 128 || fromY >= 128 || toX >= 128 || toY >= 128 )
			return false;
		if ( Math.Abs( fromX - toX ) > 1 || Math.Abs( fromY - toY ) > 1 )
			return false;

		bool north = fromY - toY == 1, east = toX - fromX == 1, south = toY - fromY == 1, west = fromX - toX == 1;
		int x = fromX, y = fromY;
		if ( north && east )
			return !Closed( x, y, 0 ) && !Closed( x, y - 1, 1 ) || !Closed( x, y, 1 ) && !Closed( x + 1, y, 0 );
		if ( south && east )
			return !Closed( x, y, 1 ) && !Closed( x + 1, y, 2 ) || !Closed( x, y, 2 ) && !Closed( x, y + 1, 1 );
		if ( south && west )
			return !Closed( x, y, 2 ) && !Closed( x, y + 1, 3 ) || !Closed( x, y, 3 ) && !Closed( x - 1, y, 2 );
		if ( north && west )
			return !Closed( x, y, 0 ) && !Closed( x, y - 1, 3 ) || !Closed( x, y, 3 ) && !Closed( x - 1, y, 0 );

		return !(north && Closed( x, y, 0 )) && !(east && Closed( x, y, 1 ))
			&& !(south && Closed( x, y, 2 )) && !(west && Closed( x, y, 3 ));
	}
}
