using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Rides;

/// <summary>Editor input for the flat 2x2 route supported by NativeKartTrack.
/// A stroke is provisional until the whole ordered circuit can be traced.
/// This does not mutate land, take money or change the station.</summary>
public sealed class KartTrackDraft
{
	private readonly List<NativeCell> _path;
	public int Type { get; }
	public NativeKartTrack.Station Station { get; }
	public IReadOnlyList<NativeCell> Path { get; }
	public NativeKartTrack? Circuit { get; private set; }

	public KartTrackDraft( NativeKartTrack.Station station, int type )
	{
		if ( type is not (-4 or -5) ) throw new ArgumentOutOfRangeException( nameof( type ) );
		Station = station;
		Type = type;
		_path = [station.First, station.Second];
		Path = _path.AsReadOnly();
	}

	// Hit-testing snaps down to the same section lattice on both sides of the station.
	public NativeCell? Snap( int x, int y )
	{
		x -= (x - Station.First.X) & 1;
		y -= (y - Station.First.Y) & 1;
		return x is >= 0 and < 127 && y is >= 0 and < 127 ? new( (byte)x, (byte)y ) : null;
	}

	// 0066a210..0066a2b0: start on the forward arrow and come back on
	// the reverse one. The station itself already owns the first two pieces.
	public NativeCell[] Preview( NativeCell goal, Func<NativeCell, bool> available )
	{
		if ( Circuit != null || Snap( goal.X, goal.Y ) != goal ) return [];
		var last = _path[^1];
		int dx = goal.X - last.X, dy = goal.Y - last.Y;
		if ( (dx == 0) == (dy == 0) ) return [];
		int count = (Math.Abs( dx ) + Math.Abs( dy )) / 2;
		var stroke = new NativeCell[count];
		for ( int i = 0; i < count; i++ )
		{
			var cell = new NativeCell( (byte)(last.X + Math.Sign( dx ) * (i + 1) * 2),
				(byte)(last.Y + Math.Sign( dy ) * (i + 1) * 2) );
			if ( (_path.Count == 2 && i == 0 && cell != Station.Forward) ||
				(cell == Station.Return && i != count - 1) || _path.Contains( cell ) || !available( cell ) ) return [];
			stroke[i] = cell;
		}
		return stroke;
	}

	public bool Extend( NativeCell goal, Func<NativeCell, bool> available )
	{
		var stroke = Preview( goal, available );
		if ( stroke.Length == 0 ) return false;
		if ( goal == Station.Return )
		{
			// Only the ordered native walk (0066a9e0) can accept a closed loop.
			Circuit = NativeKartTrack.TraceOrdered( Station, Type, [.. _path, .. stroke] );
			if ( Circuit == null ) return false;
		}
		_path.AddRange( stroke );
		return true;
	}

	public void Undo()
	{
		if ( _path.Count <= 2 ) return;
		_path.RemoveAt( _path.Count - 1 );
		Circuit = null;
	}
}
