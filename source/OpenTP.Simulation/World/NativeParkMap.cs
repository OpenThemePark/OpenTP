using System;
using System.Collections.Generic;

namespace OpenTP.Simulation.World;

/// <summary>
/// The 128 by 128 tile records of a park as the original holds them: native x is the file row
/// of base.map and native y its column. Built by 0067f970, then changed by the paths laid.
/// </summary>
public sealed class NativeParkMap : INativeWalkMap
{
	private const int Size = NativeTileEdges.MapSize;

	/// <summary>The first tile byte of base.map (005d83e0).</summary>
	public const int MapDataOffset = 0x48;

	private readonly NativeTile[] _ground = new NativeTile[Size * Size];
	private readonly NativeTile[] _tiles = new NativeTile[Size * Size];
	private readonly uint[] _blocks = new uint[64];
	// Ground changes invalidate an existing route using these block timestamps.
	internal uint[] BlockStamps => [.. _blocks];
	internal uint CurrentStamp => _stamp;
	internal void RestoreStamps( uint stamp, uint[] blocks )
	{
		_stamp = stamp;
		blocks.CopyTo( _blocks, 0 );
	}

	private uint _stamp;

	/// <param name="baseMap">The whole base.map file.</param>
	/// <param name="inPark">004a4d10: whether the land of a native tile belongs to the park.</param>
	public NativeParkMap( ReadOnlySpan<byte> baseMap, Func<int, int, bool> inPark )
	{
		if ( baseMap.Length < MapDataOffset )
			throw new ArgumentException( "base.map is shorter than its header.", nameof( baseMap ) );

		for ( var y = 0; y < Size; y++ )
		for ( var x = 0; x < Size; x++ )
		{
			var at = MapDataOffset + x * Size + y;
			var attribute = at < baseMap.Length ? baseMap[at] : (byte)0;
			_ground[y * Size + x] = InitialTile( attribute, inPark( x, y ) );
		}

		_ground.CopyTo( _tiles, 0 );
		for ( var y = 0; y < Size; y++ )
		for ( var x = 0; x < Size; x++ )
			Join( x, y );
	}

	/// <summary>
	/// Game.exe:0067f970, the record of a tile from its base.map attribute. Theme 3 ignores
	/// the path bit.
	/// </summary>
	public static NativeTile InitialTile( byte attribute, bool inPark, bool themeThree = false )
	{
		int type;
		byte flagsE = 0x40;
		if ( !inPark )
		{
			type = (attribute & 2) != 0 ? 2 : (attribute & 0x88) != 0 ? 0x1e : 7;
			if ( (attribute & 1) != 0 )
				type = 5;
		}
		else if ( (attribute & 8) != 0 && !themeThree )
		{
			type = 1;
			flagsE = 0x20;
		}
		else
			type = (attribute & 1) != 0 ? 5 : (attribute & 2) != 0 ? 2 : (attribute & 0x80) != 0 ? 0x1e : 0;

		if ( (attribute & 0x10) != 0 )
			flagsE |= 0x80;
		var flagsF = (attribute & 4) != 0 ? (byte)4 : (byte)0;
		return new NativeTile( type, FlagsE: flagsE, FlagsF: flagsF );
	}

	public NativeTile TileAt( int x, int y ) => _tiles[y * Size + x];

	// Game.exe 0041aeb6..0041aef8. Water Building 2702 changes the
	// central H cells to dots (0098df88), not X (0098dfdc) or paths.
	public void ClearObstacleWall( int x, int y )
	{
		if ( x is < 0 or >= Size || y is < 0 or >= Size ) return;
		int index = y * Size + x;
		if ( _ground[index].Type != 5 ) return;
		var ground = _ground[index] with { Type = 0, ExitDirection = 0 };
		if ( _tiles[index].Type == 5 ) _tiles[index] = ground;
		_ground[index] = ground;
		Touch( x, y );
	}

	// Obstacle.AfterShape (009a3e90), ',' in table 0098dfe8:
	// 0041aeb6..0041aef8 selects tile 0x1e, direction zero. Preserve
	// the word read by 0067f6f0. A bridge does not add a player path.
	public void OpenDeck( int x, int y )
	{
		if ( x is < 0 or >= Size || y is < 0 or >= Size )
			throw new ArgumentOutOfRangeException();
		int index = y * Size + x;
		if ( _ground[index].Type == 0x1e ) return;
		var deck = _ground[index] with { Type = 0x1e, ExitDirection = 0 };
		if ( _tiles[index].Type == _ground[index].Type )
			_tiles[index] = deck;
		_ground[index] = deck;
		Touch( x, y );
	}

	/// <summary>Lays or removes a path tile; routes across its 16 tile block are searched again.</summary>
	public void SetPath( int x, int y, bool path )
	{
		var index = y * Size + x;
		var ground = _ground[index];
		var tile = path ? ground with { Type = 1, FlagsE = 0x20 } : ground;
		if ( tile.Type == _tiles[index].Type )
			return;

		_tiles[index] = tile;
		for ( var near = -1; near < 4; near++ )
		{
			var nearX = near < 0 ? x : x + NativeTileEdges.DeltaX( near );
			var nearY = near < 0 ? y : y + NativeTileEdges.DeltaY( near );
			if ( nearX is >= 0 and < Size && nearY is >= 0 and < Size )
				Join( nearX, nearY );
		}

		_blocks[(y >> 4) * 8 + (x >> 4)] = ++_stamp;
	}

	/// <summary>
	/// Lays a queue (tile type 3) from the attraction outwards: each tile is joined to the one
	/// before and after it, and the path at its end to the last one.
	/// </summary>
	public void SetQueue( IReadOnlyList<NativeCell> tiles, NativeCell path )
	{
		for ( var index = 0; index < tiles.Count; index++ )
		{
			var tile = tiles[index];
			byte connections = 0;
			if ( index > 0 )
				connections |= Side( tile, tiles[index - 1] );
			connections |= Side( tile, index + 1 < tiles.Count ? tiles[index + 1] : path );
			var at = tile.Y * Size + tile.X;
			_tiles[at] = _ground[at] with { Type = 3, FlagsE = 0x20, Connections = connections };
			Touch( tile.X, tile.Y );
		}

		Rejoin( path.X, path.Y );
	}

	public void ClearQueue( IReadOnlyList<NativeCell> tiles, NativeCell path )
	{
		foreach ( var tile in tiles )
		{
			_tiles[tile.Y * Size + tile.X] = _ground[tile.Y * Size + tile.X];
			Touch( tile.X, tile.Y );
		}

		Rejoin( path.X, path.Y );
	}

	private void Rejoin( int x, int y )
	{
		Join( x, y );
		Touch( x, y );
	}

	private void Touch( int x, int y ) => _blocks[(y >> 4) * 8 + (x >> 4)] = ++_stamp;

	// The connection bit of the side of a tile that faces its neighbour.
	private static byte Side( NativeCell tile, NativeCell neighbour )
	{
		for ( var direction = 0; direction < 4; direction++ )
			if ( tile.X + NativeTileEdges.DeltaX( direction ) == neighbour.X &&
				 tile.Y + NativeTileEdges.DeltaY( direction ) == neighbour.Y )
				return (byte)(1 << direction * 2);
		return 0;
	}

	public bool Closed( int x, int y, int direction, int mode )
		=> NativeTileEdges.IsClosed( TileAt, x, y, direction, mode );

	public uint GroundStamp( int blockX, int blockY ) => _blocks[(blockY & 7) * 8 + (blockX & 7)];

	public uint NextStamp() => ++_stamp;

	// Neighbouring paths are always joined: bit 0x01 north, 0x04 east, 0x10 south, 0x40 west.
	private void Join( int x, int y )
	{
		// A queue keeps the links it was laid with, whatever changes beside it.
		if ( _tiles[y * Size + x].Type == 3 )
			return;

		byte connections = 0;
		if ( _tiles[y * Size + x].Type == 1 )
		{
			for ( var direction = 0; direction < 4; direction++ )
			{
				var nearX = x + NativeTileEdges.DeltaX( direction );
				var nearY = y + NativeTileEdges.DeltaY( direction );
				if ( nearX is < 0 or >= Size || nearY is < 0 or >= Size )
					continue;
				var near = _tiles[nearY * Size + nearX];
				// A queue joins only where one of its ends points at this path.
				if ( near.Type == 1 || near.Type == 3 && (near.Connections & 1 << ((direction + 2) & 3) * 2) != 0 )
					connections |= (byte)(1 << direction * 2);
			}
		}

		_tiles[y * Size + x] = _tiles[y * Size + x] with { Connections = connections };
	}
}
