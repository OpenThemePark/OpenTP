using System;

namespace OpenTP.Simulation.World;

/// <summary>
/// The fields of a native 0x48 byte tile record that the edge test reads. Type is +0x08,
/// Connections +0x0c, ExitDirection +0x0d, FlagsE +0x0e, FlagsF +0x0f, Word24 +0x24.
/// BlockingObject stands for 0067f890 and 006855e0: the object standing on the tile is of
/// type 0x0b, 0x0d, 0x10, 0x12 or 0x19 and has no bit set in the low half of its +0x0e.
/// </summary>
public readonly record struct NativeTile(
	int Type,
	byte Connections = 0,
	byte ExitDirection = 0,
	byte FlagsE = 0,
	byte FlagsF = 0,
	int Word24 = 0,
	bool BlockingObject = false );

/// <summary>
/// Game.exe:005d7b60. Tells whether the step from a tile to its neighbour is closed.
/// Directions: 0 = y-1, 1 = x+1, 2 = y+1, 3 = x-1.
/// Mode is the mover field +0xb4: visitors use 0 inside the park and 1 outside it.
/// </summary>
public static class NativeTileEdges
{
	public const int MapSize = 128;

	// 0093ebc4
	public static int DeltaX( int direction ) => direction switch { 1 => 1, 3 => -1, _ => 0 };
	public static int DeltaY( int direction ) => direction switch { 0 => -1, 2 => 1, _ => 0 };

	private static bool IsQueue( in NativeTile tile ) => tile.Type is 3 or 9;

	public static bool IsClosed( Func<int, int, NativeTile> tileAt, int x, int y, int direction, int mode )
	{
		if ( x == 0 && direction == 3 || y == 0 && direction == 0 ||
			 x == MapSize - 1 && direction == 1 || y == MapSize - 1 && direction == 2 )
			return true;

		var from = tileAt( x, y );
		var to = tileAt( x + DeltaX( direction ), y + DeltaY( direction ) );

		if ( to.Type == 1 && !IsQueue( from ) )
			return false;
		if ( from.Type == 4 && to.Type == 4 )
			return false;
		if ( to.Type == 4 )
			return true;
		if ( to.Type == 0x1e && to.Word24 == 0 && mode != 2 )
			return false;
		if ( mode == 3 )
		{
			if ( to.Type is 0x1e or 0x20 )
				return false;
		}
		else if ( mode == 2 )
		{
			if ( (to.FlagsF & 4) != 0 && to.Word24 == 0 )
				return false;
			// Staff only: walks the object chain of the tile. Not ported.
			if ( to.Type == 9 )
				throw new NotSupportedException( "005d7b60 mode 2 onto tile type 9 is not ported." );
		}

		if ( (to.FlagsE & 0x40) != 0 || to.Type is 2 or 5 or 7 or 8 )
			return true;

		if ( IsQueue( to ) )
			return from.Type != 1 && !IsQueue( from ) || !IsConnected( to, direction );
		if ( IsQueue( from ) && to.Type == 1 )
			return !IsConnected( to, direction );

		if ( to.BlockingObject )
			return true;

		if ( from.Type != 1 && !IsQueue( from ) )
			return false;
		if ( mode == 1 && from.Type == 1 && to.Type != 1 && !IsQueue( to ) && to.Type != 4 )
			return false;
		if ( from.Type != 10 && from.Type != 9 || to.Type != 0 )
			return true;

		return from.ExitDirection != direction switch { 0 => 0x10, 1 => 0x40, 2 => 0x01, _ => 0x04 };
	}

	// The neighbour needs the connection bit that points back.
	private static bool IsConnected( in NativeTile to, int direction )
		=> (to.Connections & direction switch { 0 => 0x10, 1 => 0x40, 2 => 0x01, _ => 0x04 }) != 0;
}
