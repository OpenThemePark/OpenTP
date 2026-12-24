using System.Text;

namespace OpenTP;

/// <summary>A pylon's cell in the layout grid. Flag6 and Flag7 are bits 6 and 7 of its flags.</summary>
public readonly record struct CosCell( int X, int Y, bool Flag6, bool Flag7 );

/// <summary>A cell of the fixed 40 by 40 footprint grid.</summary>
public readonly record struct CosFootprintCell( int Value, byte Flag );

/// <summary>
/// One track element. The four floats are named by their offset in the game's object: the pylon
/// names of Game.exe (Level, Loft, Rotate, Wobble, Pitch) are not yet matched to them.
/// </summary>
public sealed record CosPylon( CosCell Cell, int Flags, int Kind, float ValueE0, float ValueE8, float ValueD8,
	float ValueDC, IReadOnlyList<int> Segments );

/// <summary>
/// A saved coaster design, "my coasters/*.cos", after the writer Game.exe:0048f110 (version 2).
/// </summary>
public sealed class CosFile
{
	public const int GridSide = 40;
	private const int NameChars = 33;

	/// <summary>The two lines of the name, as written on the sign.</summary>
	public string NameFirst { get; private init; } = "";
	public string NameSecond { get; private init; } = "";

	/// <summary>Info.Id of the coaster the design is built from.</summary>
	public int ObjectId { get; private init; }
	/// <summary>Likely the price of the design.</summary>
	public int Cost { get; private init; }
	public int Header0 { get; private init; }
	public int OriginX { get; private init; }
	public int OriginY { get; private init; }
	public int Width { get; private init; }
	public int Depth { get; private init; }
	/// <summary>Row by row, <see cref="GridSide"/> cells each.</summary>
	public IReadOnlyList<CosFootprintCell> Footprint { get; private init; } = [];
	public IReadOnlyList<CosPylon> Pylons { get; private init; } = [];

	public static CosFile Parse( byte[] data )
	{
		using var reader = new BinaryReader( new MemoryStream( data ) );
		try
		{
			int version = reader.ReadInt32();
			if ( version != 2 )
				throw new InvalidDataException( $"Unsupported coaster design version {version}." );

			// The two lines are written one character of each in turn.
			var first = new StringBuilder();
			var second = new StringBuilder();
			for ( int i = 0; i < NameChars; i++ )
			{
				first.Append( (char)reader.ReadUInt16() );
				second.Append( (char)reader.ReadUInt16() );
			}

			int header0 = reader.ReadInt32(), objectId = reader.ReadInt32(), cost = reader.ReadInt32();
			int originX = reader.ReadInt32(), originY = reader.ReadInt32();
			int width = reader.ReadInt32(), depth = reader.ReadInt32();

			var footprint = new CosFootprintCell[GridSide * GridSide];
			for ( int i = 0; i < footprint.Length; i++ )
			{
				footprint[i] = new CosFootprintCell( reader.ReadInt32(), reader.ReadByte() );
				reader.ReadBytes( 3 );
			}

			var cells = new CosCell[Count( reader.ReadInt32(), GridSide * GridSide )];
			for ( int i = 0; i < cells.Length; i++ )
				cells[i] = new CosCell( reader.ReadInt32(), reader.ReadInt32(), reader.ReadByte() != 0, reader.ReadByte() != 0 );

			var pylons = new CosPylon[cells.Length];
			for ( int i = 0; i < pylons.Length; i++ )
			{
				int flags = reader.ReadInt32(), kind = reader.ReadInt32();
				float e0 = reader.ReadSingle(), e8 = reader.ReadSingle(), d8 = reader.ReadSingle(), dc = reader.ReadSingle();
				var segments = new int[Count( reader.ReadInt32(), 255 )];
				for ( int s = 0; s < segments.Length; s++ )
					segments[s] = reader.ReadInt32();
				pylons[i] = new CosPylon( cells[i], flags, kind, e0, e8, d8, dc, segments );
			}

			return new CosFile
			{
				NameFirst = first.ToString().Split( '\0' )[0], NameSecond = second.ToString().Split( '\0' )[0],
				Header0 = header0, ObjectId = objectId, Cost = cost, OriginX = originX, OriginY = originY,
				Width = width, Depth = depth, Footprint = footprint, Pylons = pylons,
			};
		}
		catch ( EndOfStreamException e )
		{
			throw new InvalidDataException( "Truncated coaster design.", e );
		}
	}

	private static int Count( int value, int max ) => value >= 0 && value <= max
		? value
		: throw new InvalidDataException( $"Coaster design count {value} is out of range." );
}
