using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Rides;

/// <summary>Science 1160 (wateride.sam, -5) and Arabian 3150 (gokarts.sam, -4).
/// Flat, non-crossing sections only. Coordinates are native tiles, never scene columns.
/// The map owner must still validate land, height, obstructions and purchase.</summary>
public sealed class NativeKartTrack
{
	private const int Unit = NativeBumperWorld.UnitsPerTile;

	// Each input tile is the low corner of one 2x2 track section. The edge mask
	// at cell +0xc uses 1,4,16,64 for -Y,+X,+Y,-X. The two station cells are included.
	public readonly record struct Cell( NativeCell Tile, byte Connections );
	public readonly record struct Point( int X, int Y );
	public readonly record struct Buoy( int Flags, Point Position );
	public readonly record struct Collider( int Flags, Point Position, int RadiusX, int RadiusY );
	public sealed record Section( NativeCell Tile, int Type, int Direction, IReadOnlyList<Collider> Colliders );
	public sealed record Station( NativeCell Forward, NativeCell Return, int Direction, Point Spawn, int Rotation )
	{
		public int Reverse => Opposite( Direction );
		// 006955ba..00695650 and 0069568d..00695736. The kart grid
		// precedes this start node. The water circuit begins at it.
		public Buoy Start => new( 5, new( Spawn.X - Dx( Direction ) * Unit, Spawn.Y - Dy( Direction ) * Unit ) );
		public NativeCell First => Offset( Forward, Direction, -4 );
		public NativeCell Second => Offset( Forward, Direction, -2 );
	}

	public Station Platform { get; }
	public int Type { get; }
	// 006954ba stores Spawn for karts. 00695738..00695764 moves
	// the water point back one third of the way to the start node.
	public Point Point90 => Type == -4 ? Platform.Spawn :
		new( Platform.Spawn.X - Dx( Platform.Direction ) * (Unit / 3),
			Platform.Spawn.Y - Dy( Platform.Direction ) * (Unit / 3) );
	public IReadOnlyList<Section> Sections { get; }
	/// <summary>Section targets in chain order, excluding the station and starting grid.</summary>
	public IReadOnlyList<Buoy> Buoys { get; }
	// 00693885 and 006938fd open -4 in state 1 and -5 in state 2, selecting the first
	// non-intermediate buoy following the one with bit 4 set.
	public Buoy FirstTarget => Buoys[0];

	private NativeKartTrack( Station platform, int type, List<Section> sections, List<Buoy> buoys )
		=> (Platform, Type, Sections, Buoys) = (platform, type, sections.AsReadOnly(), buoys.AsReadOnly());

	private static int Opposite( int direction ) => direction < 16 ? direction << 4 : direction >> 4;
	private static int Dx( int direction ) => direction switch { 4 => 1, 64 => -1, _ => 0 };
	private static int Dy( int direction ) => direction switch { 16 => 1, 1 => -1, _ => 0 };
	private static NativeCell Offset( NativeCell tile, int direction, int distance )
		=> new( (byte)(tile.X + Dx( direction ) * distance), (byte)(tile.Y + Dy( direction ) * distance) );

	/// <summary>0066a210 and 0066a2b0 locate the two editor arrows from the ride anchor.
	/// 00669b09..00669c04 adds the two SAMs’ identical Bumper adjustments to the forward arrow.
	/// 0069568d..00695764 writes the first buoy and the point at +90/+94.</summary>
	public static Station? Locate( NativeCell anchor, int degrees )
	{
		if ( degrees is not (0 or 90 or 180 or 270) ) return null;
		var (dx, dy, direction, adjustX, adjustY) = degrees switch
		{
			0 => (4, 1, 4, -2, 1),
			90 => (1, -5, 1, 1, 4),
			180 => (-5, -2, 64, 4, 1),
			_ => (-2, 4, 16, 1, -2)
		};
		int x = anchor.X + dx, y = anchor.Y + dy;
		if ( x is < 0 or >= 127 || y is < 0 or >= 127 ) return null;
		var forward = new NativeCell( (byte)x, (byte)y );
		var back = Offset( forward, direction, -6 );
		if ( back.X >= 127 || back.Y >= 127 ) return null;
		var spawn = new Point( (x + adjustX) * Unit, (y + adjustY) * Unit );
		return new( forward, back, direction, spawn, degrees );
	}

	/// <summary>Encode a saved circuit in travel order, starting with the two
	/// station sections. Each step must join adjacent 2x2 cells including the last edge.</summary>
	public static NativeKartTrack? TraceOrdered( Station station, int type, IReadOnlyList<NativeCell> path )
	{
		if ( path.Count < 3 || path[0] != station.First || path[1] != station.Second ) return null;
		static int Edge( NativeCell a, NativeCell b ) => (b.X - a.X, b.Y - a.Y) switch
		{
			(0, -2) => 1, (2, 0) => 4, (0, 2) => 16, (-2, 0) => 64, _ => 0
		};
		var cells = new Cell[path.Count];
		for ( int i = 0; i < path.Count; ++i )
		{
			int incoming = Edge( path[i], path[i == 0 ? path.Count - 1 : i - 1] );
			int outgoing = Edge( path[i], path[(i + 1) % path.Count] );
			if ( incoming == 0 || outgoing == 0 || incoming == outgoing ) return null;
			cells[i] = new( path[i], (byte)(incoming | outgoing) );
		}
		return Trace( station, type, cells );
	}

	/// <summary>0066a9e0 follows the connections until it returns to the first
	/// station cell. 00664470 stores its result in ride +34, read by BUMP 5
	/// (006a9925). A null result also covers shapes outside this port's scope.</summary>
	public static NativeKartTrack? Trace( Station station, int type, IEnumerable<Cell> cells )
	{
		// Template +0xc minus +8 at 009d7570 (-4) and 009d7640 (-5).
		if ( type is not (-4 or -5) ) return null;
		int clearance = type == -4 ? 0x800 - 0x384 : 0x501 - 0x400;
		var map = new Dictionary<NativeCell, byte>();
		foreach ( var cell in cells )
			if ( cell.Tile.X >= 127 || cell.Tile.Y >= 127 || !map.TryAdd( cell.Tile, cell.Connections ) )
				return null;
		var sections = new List<Section>();
		var buoys = new List<Buoy>();
		var tile = station.First;
		int direction = station.Direction;
		do
		{
			if ( !map.Remove( tile, out byte mask ) || (mask & Opposite( direction )) == 0 ) return null;
			// 0066ab8f, 0066ad79..0066adaf and the two direction bits of 00685810/00685880.
			int kind = mask switch { 0x05 => 5, 0x41 => 6, 0x50 => 7, 0x14 => 8, 0x44 => 9, 0x11 => 10, _ => 0 };
			if ( kind == 0 ) return null;
			direction = mask ^ Opposite( direction );
			if ( sections.Count < 2 )
			{
				if ( kind is not (9 or 10) ) return null; // Only the two straight station sections are supported.
				kind |= 0x10000; // 0066acb7, 0069c7da skips their individual buoys.
			}
			sections.Add( Geometry( tile, kind, direction, clearance, buoys ) );
			tile = Offset( tile, direction, 2 );
		} while ( tile != station.First );

		if ( direction != station.Direction || map.Count != 0 || buoys.Count == 0 ) return null;
		return new( station, type, sections, buoys );
	}

	// 0069c030, table 0069c844. The inner collider is prepended to the outer one.
	private static Section Geometry( NativeCell tile, int type, int direction, int clearance, List<Buoy> buoys )
	{
		int x = tile.X * Unit, y = tile.Y * Unit;
		int kind = type & 0xffff;
		if ( kind is 9 or 10 )
		{
			var center = new Point( x + Unit, y + Unit );
			if ( type == kind ) buoys.Add( new( 1, center ) );
			return new( tile, type, direction, [new( 0x3f, center,
				kind == 9 ? 0xc20 : clearance, kind == 9 ? clearance : 0xc20 )] );
		}

		bool right = kind is 5 or 8, bottom = kind is 7 or 8;
		var corner = new Point( x + (right ? 2 * Unit : 0), y + (bottom ? 2 * Unit : 0) );
		int flags = kind switch { 5 => 0x0b, 6 => 0x0d, 7 => 0x15, _ => 0x13 };
		buoys.Add( new( 1, new( x + (right ? 0xf84 : 0x87c), y + (bottom ? 0xf84 : 0x87c) ) ) );
		int inner = Unit - clearance, outer = Unit + clearance;
		return new( tile, type, direction, [new( flags | 0x40, corner, inner, inner ), new( flags, corner, outer, outer )] );
	}
}
