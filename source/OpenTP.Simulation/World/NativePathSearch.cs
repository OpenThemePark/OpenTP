using System;
using System.Collections.Generic;

namespace OpenTP.Simulation.World;

/// <summary>A tile as the native code packs it: two bytes.</summary>
public readonly record struct NativeCell( byte X, byte Y )
{
	public NativeCell Step( int direction )
		=> new( (byte)(X + NativeTileEdges.DeltaX( direction )), (byte)(Y + NativeTileEdges.DeltaY( direction )) );
}

/// <summary>
/// Game.exe:00640c50. Walks straight at the target, sends one walker along each side of an
/// obstacle (0063fb80) until one is clear of it, then shortens the result (00640320).
/// </summary>
public sealed class NativePathSearch
{
	private const int Budget = 60000;
	private const int Failed = 0x70000000;
	private const int Found = 0x32;
	private const int Lost = 0x33;

	private readonly Func<NativeCell, int, bool> _closed;

	// 00aa0f64 .. 00aa0f7c: the line being followed (0063fa50).
	private int _error, _spanX, _spanY, _directionX, _directionY;
	private int _used;

	/// <param name="closed">005d7b60 for the mode of the mover.</param>
	public NativePathSearch( Func<NativeCell, int, bool> closed ) => _closed = closed;

	/// <summary>Waypoints after the start, ending on the target, or null when there is no way.</summary>
	public IReadOnlyList<NativeCell>? Find( NativeCell start, NativeCell target )
	{
		var path = new Route( start, target );
		_used = 0;
		if ( Search( path, start ) == Failed )
			return null;
		Straighten( path );
		var result = new NativeCell[path.Count];
		Array.Copy( path.Points, result, result.Length );
		return result;
	}

	// The native buffer: byte count, start, target, then the points.
	private sealed class Route( NativeCell start, NativeCell target )
	{
		public readonly NativeCell Start = start;
		public readonly NativeCell Target = target;
		public readonly NativeCell[] Points = new NativeCell[512];
		public byte Count;

		public void Add( NativeCell point ) => Points[Count++] = point;

		/// <summary>The point before index, the start for index 0.</summary>
		public NativeCell Before( int index ) => index == 0 ? Start : Points[index - 1];
	}

	private sealed class Walker( NativeCell start, NativeCell target, int direction, int hand )
	{
		public readonly Route Path = new( start, target );
		public NativeCell Position = start;
		public readonly NativeCell Hit = start;
		public int Direction = direction;
		public readonly int Hand = hand;
	}

	// 0063fa50
	private void StartLine( NativeCell from, NativeCell to )
	{
		int dx = to.X - from.X, dy = to.Y - from.Y;
		_spanX = Math.Abs( dx );
		_spanY = Math.Abs( dy );
		_directionY = dy > 0 ? 2 : 0;
		_directionX = dx > 0 ? 1 : 3;
		if ( dx == 0 )
			_directionX = _directionY;
		if ( dy == 0 )
			_directionY = _directionX;
		_error = _spanY / 2 + _spanX / 2;
	}

	private int NextLineDirection()
	{
		if ( _spanX <= _error )
		{
			_error -= _spanX;
			return _directionY;
		}
		_error += _spanY;
		return _directionX;
	}

	// 00640cc0. The walkers start from a copy of the position; their segment start is unused.
	private int Search( Route path, NativeCell position )
	{
		var target = path.Target;
		StartLine( position, target );
		bool first = true;
		int direction = 0;

		while ( _used < Budget && position != target )
		{
			int previous = direction;
			direction = NextLineDirection();

			if ( !_closed( position, direction ) )
			{
				var last = position;
				position = position.Step( direction );
				if ( first )
					first = false;
				else if ( direction != previous && CutsCorner( last, position, previous, direction ) )
				{
					path.Add( position );
					if ( path.Count > 0xfa )
						return Fail( path, position );
				}
			}
			else
			{
				path.Add( position );
				var left = new Walker( position, target, (direction + 1) & 3, -1 );
				var right = new Walker( position, target, (direction - 1) & 3, 1 );

				while ( _used < Budget )
				{
					Follow( left );
					if ( Meet( left, right ) )
						return Fail( path, position );
					Follow( right );
					if ( Meet( left, right ) )
						return Fail( path, position );

					var winner = left.Direction == Found ? left : right.Direction == Found ? right : null;
					if ( winner != null )
					{
						if ( path.Count + winner.Path.Count + 2 > 0xfc )
							return Fail( path, position );
						for ( int i = 0; i < winner.Path.Count; i++ )
							path.Add( winner.Path.Points[i] );
						path.Add( winner.Position );
						break;
					}
					if ( left.Direction == Lost && right.Direction == Lost )
						return Fail( path, position );
					_used++;
				}

				if ( _used == Budget )
					return Fail( path, position );

				Shorten( path, 0 );
				position = path.Before( path.Count );
				StartLine( position, target );
				first = true;
			}
			_used++;
		}

		if ( path.Count >= 0xfa || position != target )
			return Failed;
		path.Add( position );
		return _used;
	}

	private static int Fail( Route path, NativeCell position )
	{
		path.Add( position );
		return Failed;
	}

	private bool CutsCorner( NativeCell last, NativeCell position, int previous, int direction )
	{
		if ( !_closed( position, previous ) )
			return _closed( position.Step( previous ), direction );
		return !_closed( last, direction ) && _closed( last.Step( direction ), previous );
	}

	// 0063fb80: one step with a hand on the wall.
	private void Follow( Walker walker )
	{
		if ( walker.Direction == Lost )
			return;

		if ( !_closed( walker.Position, walker.Direction ) )
		{
			walker.Position = walker.Position.Step( walker.Direction );
			int turned = (walker.Direction + walker.Hand) & 3;
			if ( !_closed( walker.Position, turned ) )
			{
				walker.Direction = turned;
				if ( !Record( walker ) )
					return;
			}
		}
		else
		{
			walker.Direction = (walker.Direction - walker.Hand) & 3;
			if ( !Record( walker ) )
				return;
		}

		var at = walker.Position;
		var target = walker.Path.Target;
		bool short1 = ((walker.Direction + walker.Hand) & 3) switch
		{
			0 => target.Y < at.Y,
			1 => at.X < target.X,
			2 => at.Y < target.Y,
			_ => target.X < at.X,
		};
		bool short2 = walker.Direction switch
		{
			0 => at.Y < target.Y,
			1 => target.X < at.X,
			2 => target.Y < at.Y,
			3 => at.X < target.X,
			_ => false,
		};
		if ( short1 || short2 )
			return;

		var hit = walker.Hit;
		if ( at.X < Math.Min( hit.X, target.X ) || at.X > Math.Max( hit.X, target.X ) ||
			 at.Y < Math.Min( hit.Y, target.Y ) || at.Y > Math.Max( hit.Y, target.Y ) )
			return;
		if ( at != hit )
			walker.Direction = Found;
	}

	private static bool Record( Walker walker )
	{
		walker.Path.Add( walker.Position );
		if ( walker.Path.Count <= 0xfb )
			return true;
		walker.Direction = Lost;
		return false;
	}

	// 006400a0: the walkers are about to cross each other.
	private static bool Meet( Walker left, Walker right )
		=> left.Direction is not (Lost or Found) &&
		   left.Position.Step( left.Direction ) == right.Position &&
		   ((left.Direction - 2) & 3) == right.Direction;

	// 0063fe80
	private bool LineClear( NativeCell from, NativeCell to )
	{
		StartLine( from, to );
		var position = from;
		var last = from;
		int previous = -1;
		bool first = true;
		while ( position != to )
		{
			int direction = NextLineDirection();
			if ( _closed( position, direction ) )
				return false;
			if ( first )
				first = false;
			else if ( direction != previous )
			{
				if ( !_closed( position, previous ) && _closed( position.Step( previous ), direction ) )
					return false;
				if ( !_closed( last, direction ) && _closed( last.Step( direction ), previous ) )
					return false;
			}
			previous = direction;
			last = position;
			position = position.Step( direction );
		}
		return true;
	}

	// 006401c0: drops points that a straight line can skip, up to four ahead.
	private void Shorten( Route path, int from )
	{
		bool changed;
		do
		{
			changed = false;
			var anchor = path.Before( from );
			int read = from, write = from;
			while ( read < path.Count )
			{
				int skip = 4;
				while ( skip > 0 && !(read + skip < path.Count && LineClear( anchor, path.Points[read + skip] )) )
					skip--;
				if ( skip > 0 )
				{
					read += skip;
					changed = true;
					continue;
				}
				anchor = path.Points[read];
				path.Points[write++] = anchor;
				read++;
			}
			path.Count = (byte)write;
		}
		while ( changed );
	}

	// 00640320
	private void Straighten( Route path )
	{
		Shorten( path, 0 );

		// Replaces two legs at a time by a fresh search between their ends.
		for ( int rounds = 9; ; )
		{
			bool replaced = false;
			for ( int at = 0; at + 1 < path.Count; at++ )
			{
				var from = path.Before( at );
				var to = path.Points[at + 1];
				var detour = new Route( from, to );
				_used = 0;
				if ( Search( detour, from ) == Failed )
					continue;

				int count = detour.Count;
				bool same = false;
				for ( int i = 0; i + 1 < count && !same; i++ )
					same = detour.Points[i] == path.Points[at];
				if ( same || path.Count - 2 + count > 0xfc )
					continue;

				Array.Copy( path.Points, at + 2, path.Points, at + count, path.Count - at - 2 );
				Array.Copy( detour.Points, 0, path.Points, at, count );
				path.Count = (byte)(path.Count + count - 2);
				Shorten( path, Math.Max( at - 4, 0 ) );
				replaced = true;
				break;
			}

			if ( !replaced )
				break;
			if ( --rounds == 0 )
				return;
		}

		CutDiagonals( path );
	}

	// End of 00640320: adds the corner of a diagonal that only one side allows.
	private void CutDiagonals( Route path )
	{
		for ( int i = 0; i < path.Count; i++ )
		{
			var from = path.Before( i );
			var to = path.Points[i];
			int dx = to.X - from.X, dy = to.Y - from.Y;
			if ( dx == 0 || dy == 0 )
				continue;

			int ax = Math.Abs( dx ), ay = Math.Abs( dy );
			int a = ax, b = ay;
			while ( a != 0 && b != 0 )
			{
				if ( b < a )
					a %= b;
				else
					b %= a;
			}
			int divisor = a + b;
			if ( (ax / divisor & 1) == 0 || (ay / divisor & 1) == 0 )
				continue;

			int hx = Math.Sign( dx ), hy = Math.Sign( dy );
			var corner = new NativeCell( (byte)(from.X + hx), (byte)(from.Y + hy) );
			int back = hy > 0 ? 0 : 2, side = hx > 0 ? 3 : 1;
			int offsetX = 0, offsetY = 0;

			if ( _closed( corner, back ) && !_closed( corner, side ) )
				offsetX = -hx;
			else if ( _closed( corner, side ) && !_closed( corner, back ) )
				offsetY = -hy;
			else if ( _closed( from, back ^ 2 ) && !_closed( from, side ^ 2 ) )
				offsetY = -hy;
			else if ( _closed( from, side ^ 2 ) && !_closed( from, back ^ 2 ) )
				offsetX = -hx;
			else
				continue;

			if ( ax != 1 || ay != 1 || path.Count + 1 >= 0xfc )
				continue;

			Array.Copy( path.Points, i, path.Points, i + 1, path.Count - i );
			path.Points[i] = new NativeCell( (byte)(to.X + offsetX), (byte)(to.Y + offsetY) );
			path.Count++;
			i++;
		}
	}
}
