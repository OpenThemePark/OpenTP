/// <summary>
/// Parsed representation of a TPI level's base.map tile attribute file.
///
/// Format (confirmed from binary analysis):
///   [0x00] "TP2M" magic
///   [0x04] "Theme Park 2 Attribute Map File\0" (32 bytes)
///   [0x24] "MAP " chunk tag
///   [0x28] uint32  chunk_size
///   [0x2C] uint32  width  = 128
///   [0x30] uint32  height = 128
///   [0x34-0x43] 5 × uint32 = 8  (repeated header values; not yet proven to be the final runtime world scale)
///   [0x44] width×height bytes — one byte per tile
///   [trailing] "END \0\0\0\0" marker
///
/// The release executable also uses literal 10.0f spacing when operating on the runtime
/// terrain height grid, so do not treat the repeated 8s as a settled world-scale answer.
///
/// Confirmed tile attribute values:
///   0x00 = Empty     — buildable space inside the park
///   0x01 = Boundary  — park perimeter wall
///   0x03 = Path      — player-placed footpath
///   0x08 = Entrance  — the park entrance gate tile
///   0x10 = Water     — lake / pond surface
///   0x11 = WaterEdge — shoreline tile
///   0x90-0x95       — obstacle sub-tiles (bit 7 = obstacle, bit 4 = water-type)
/// </summary>
public class TileGrid
{
	// ── Constants ──────────────────────────────────────────────────────────────

	public const int Width         = 128;
	public const int Height        = 128;
	public const int TileWorldSize = 10;    // world units per tile side
	public const int HeaderSize    = 0x44; // bytes before tile data

	private static readonly byte[] Magic = { (byte)'T',(byte)'P',(byte)'2',(byte)'M' };

	// ── State ──────────────────────────────────────────────────────────────────

	private readonly byte[] _tiles = new byte[Width * Height];
	// The map as shipped: placing paths rewrites _tiles.
	private readonly byte[] _baseMap = new byte[Width * Height];

	// ── Construction ───────────────────────────────────────────────────────────

	private TileGrid() { }

	/// <summary>Parse a base.map byte array into a TileGrid.</summary>
	public static TileGrid FromBytes( byte[] data )
	{
		if ( data.Length < HeaderSize + Width * Height )
			throw new System.Exception( $"base.map too short: {data.Length} bytes" );

		// Validate magic
		for ( int i = 0; i < 4; i++ )
			if ( data[i] != Magic[i] )
				throw new System.Exception( "base.map bad magic" );

		var grid = new TileGrid();
		System.Array.Copy( data, HeaderSize, grid._tiles, 0, Width * Height );
		System.Array.Copy( data, HeaderSize, grid._baseMap, 0, Width * Height );
		return grid;
	}

	// ── Tile accessors ─────────────────────────────────────────────────────────

	public bool InBounds( int x, int y ) => (uint)x < Width && (uint)y < Height;

	public byte GetRaw( int x, int y )
	{
		if ( !InBounds( x, y ) ) return 0xFF;
		return _tiles[y * Width + x];
	}

	public void SetRaw( int x, int y, byte value )
	{
		if ( InBounds( x, y ) ) _tiles[y * Width + x] = value;
	}

	// ── Semantic queries ───────────────────────────────────────────────────────

	/// <summary>Tile is empty and inside the park — objects and paths can be placed here.</summary>
	public bool IsBuildable( int x, int y ) => InBounds( x, y ) && _tiles[y * Width + x] == 0x00;

	/// <summary>Tile can be walked on (empty or already a path).</summary>
	public bool IsWalkable( int x, int y )
	{
		if ( !InBounds( x, y ) ) return false;
		var t = _tiles[y * Width + x];
		return t == 0x00 || IsPath( x, y );
	}

	/// <summary>Tile is a player-placed path.</summary>
	public bool IsPath( int x, int y ) => InBounds( x, y ) && _tiles[y * Width + x] == 0x03 && !IsRiver( x, y );

	/// <summary>Tile is part of an obstacle zone (bit 7 set in the attribute byte).</summary>
	public bool IsObstacle( int x, int y ) => InBounds( x, y ) && ( _tiles[y * Width + x] & 0x80 ) != 0;

	/// <summary>Tile is water or water-adjacent.</summary>
	public bool IsWater( int x, int y )
	{
		if ( !InBounds( x, y ) ) return false;
		var t = _tiles[y * Width + x];
		return t == 0x10 || t == 0x11;
	}

	/// <summary>Tile is the entrance gate.</summary>
	public bool IsEntrance( int x, int y ) => InBounds( x, y ) && _tiles[y * Width + x] == 0x08;

	/// <summary>A river of the shipped map: base.map stores it as 0x03, under science and jungle's bridges.</summary>
	public bool IsRiver( int x, int y ) => InBounds( x, y ) && _baseMap[y * Width + x] == 0x03;

	// ── Mutation helpers ───────────────────────────────────────────────────────

	/// <summary>
	/// Readies a tile a save had built on. The shipped map still draws the first fence
	/// (0x01, 0x08) where the park has since built. A building may also stand on the
	/// shore marks (0x10 up) round the forecourt; a path there is the level's own paving.
	/// Rivers stay as they are.
	/// </summary>
	public bool Claim( int x, int y, bool building )
	{
		if ( !InBounds( x, y ) || !building && _baseMap[y * Width + x] >= 0x10 || IsRiver( x, y ) )
			return false;
		byte tile = _tiles[y * Width + x];
		if ( (tile is 0x01 or 0x08 || building && tile >= 0x10) && tile == _baseMap[y * Width + x] )
			SetRaw( x, y, 0x00 );
		return true;
	}

	/// <summary>Place a path tile. Only succeeds on buildable tiles.</summary>
	public bool PlacePath( int x, int y )
	{
		if ( !IsBuildable( x, y ) ) return false;
		SetRaw( x, y, 0x03 );
		return true;
	}

	/// <summary>Remove a path tile, returning it to empty.</summary>
	public bool RemovePath( int x, int y )
	{
		if ( !IsPath( x, y ) ) return false;
		SetRaw( x, y, 0x00 );
		return true;
	}

	// ── Coordinate conversion ──────────────────────────────────────────────────

	/// <summary>Convert world-space position to tile coordinates (floor).</summary>
	public (int x, int y) WorldToTile( float wx, float wz )
		=> ( (int)System.Math.Floor( wx / TileWorldSize ),
		     (int)System.Math.Floor( wz / TileWorldSize ) );

	/// <summary>Convert tile coordinates to the world-space centre of that tile.</summary>
	public (float x, float z) TileToWorld( int tx, int ty )
		=> ( tx * TileWorldSize + TileWorldSize * 0.5f,
		     ty * TileWorldSize + TileWorldSize * 0.5f );

	// ── Serialisation ─────────────────────────────────────────────────────────

	/// <summary>Serialise back to base.map bytes (preserves original header).</summary>
	public byte[] ToBytes( byte[] originalHeader )
	{
		var result = new byte[originalHeader.Length];
		System.Array.Copy( originalHeader, result, originalHeader.Length );
		System.Array.Copy( _tiles, 0, result, HeaderSize, Width * Height );
		return result;
	}
}
