using System.Buffers.Binary;
using System.Text;

namespace OpenTP;

/// <summary>
/// Reads the park held in the World chunk of an original TPWS / TPWI save.
/// Layout from World_Load (Game.exe:0064bc00) and checked against real saves:
/// park header, 128x128 map cells, then one record per entity
/// (next index, model, "LDMT", type tag, fields).
/// Visitors, track rides, research and script states are not read.
/// Tiles come out with the axes of base.map as the runtime reads them: X is the save's
/// row and Y its column (the obstacles' authored ShapeOffset values match them).
/// </summary>
public static class TpwsParkReader
{
	private const int MapSize = 128;
	private const int CellCount = MapSize * MapSize;
	private const int PrimaryLayer = 56, SegmentLayer = 31, EffectLayer = 10;
	private const int CellTypeOffset = 24;
	private const uint PathType = 1, QueueType = 3;
	private const int RecordHeader = 16;
	private const int ObjectLength = 312, BankLength = 8 + 7 * 4 + 8 * 32;

	private static readonly Dictionary<string, string> StaffRoles = new()
	{
		["HAND"] = "Handyman", ["MECH"] = "Mechanic", ["ENTR"] = "Entertainer",
		["GUAR"] = "Guard", ["RESE"] = "Researcher", ["GARD"] = "Gardener",
	};

	private readonly record struct Record( int Offset, int Next, string Tag, int Length );

	public static ParkSnapshot Read( TpwsSaveFile save )
	{
		if ( save.Chunks.Count == 0 )
			throw new InvalidDataException( "The save has no World chunk." );
		var world = save.Chunks[0].Data;
		var records = FindRecords( world );
		if ( records.Count == 0 )
			throw new InvalidDataException( "The save has no entity records." );

		// "Used Thing Head" and its "EATC" tag sit between the map and the first record.
		int cellsEnd = records[0].Offset - 8;
		var types = new uint[CellCount];
		ReadCells( world, cellsEnd, types );

		var snapshot = new ParkSnapshot { Level = save.InferredLevelKey ?? "" };
		for ( int i = 0; i < CellCount; i++ )
			if ( types[i] == PathType )
				snapshot.Paths.Add( TileAt( i ) );

		foreach ( var record in records )
		{
			var data = world.AsSpan( record.Offset + RecordHeader, record.Length );
			if ( record.Tag == "OBJE" && data.Length >= ObjectLength )
				ReadObject( data, types, snapshot );
			else if ( record.Tag == "BANK" && data.Length >= BankLength )
				snapshot.Account = ReadAccount( data );
			else if ( StaffRoles.TryGetValue( record.Tag, out var role ) && data.Length >= 579 )
				snapshot.Staff.Add( ReadStaff( data, role ) );
		}

		snapshot.Turn = ReadTurn( world, cellsEnd, records );
		return snapshot;
	}

	private static List<Record> FindRecords( byte[] world )
	{
		var marks = new List<int>();
		ReadOnlySpan<byte> marker = "LDMT"u8;
		for ( int from = 0; ; )
		{
			int at = world.AsSpan( from ).IndexOf( marker );
			if ( at < 0 ) break;
			at += from;
			// next index and model precede the marker, the type tag follows it.
			if ( at >= 8 && at + 8 <= world.Length )
				marks.Add( at - 8 );
			from = at + 4;
		}

		var records = new List<Record>( marks.Count );
		for ( int i = 0; i < marks.Count; i++ )
		{
			int start = marks[i];
			var tag = world.AsSpan( start + 12, 4 ).ToArray();
			Array.Reverse( tag );
			int end = i + 1 < marks.Count ? marks[i + 1] : world.Length;
			records.Add( new Record( start, I32( world.AsSpan( start ), 0 ), Encoding.ASCII.GetString( tag ),
				end - start - RecordHeader ) );
		}
		return records;
	}

	// Cells have a status byte and one block per status bit, so their start is found from the end.
	private static void ReadCells( byte[] world, int end, uint[] types )
	{
		int lowest = Math.Max( 0, end - CellCount * (1 + PrimaryLayer + SegmentLayer + EffectLayer) );
		var count = new int[end - lowest + 1];
		Array.Fill( count, -1 );
		count[end - lowest] = 0;
		int start = -1;
		for ( int p = end - 1; p >= lowest; p-- )
		{
			int status = world[p];
			if ( status > 7 ) continue;
			int next = p + 1 + ((status & 1) != 0 ? PrimaryLayer : 0) + ((status & 2) != 0 ? SegmentLayer : 0)
				+ ((status & 4) != 0 ? EffectLayer : 0);
			if ( next > end || count[next - lowest] < 0 ) continue;
			count[p - lowest] = count[next - lowest] + 1;
			if ( count[p - lowest] == CellCount )
				start = p;
		}

		if ( start < 0 )
			throw new InvalidDataException( "Map cells not found." );

		for ( int i = 0, p = start; i < CellCount; i++ )
		{
			int status = world[p++];
			if ( (status & 1) != 0 )
			{
				types[i] = BinaryPrimitives.ReadUInt32LittleEndian( world.AsSpan( p + CellTypeOffset ) );
				p += PrimaryLayer;
			}
			p += ((status & 2) != 0 ? SegmentLayer : 0) + ((status & 4) != 0 ? EffectLayer : 0);
		}
	}

	// Offsets follow Ride_SerializeObject (005dc430).
	private static void ReadObject( ReadOnlySpan<byte> data, uint[] types, ParkSnapshot snapshot )
	{
		// Script-only objects stand on tile 0.
		if ( Tile( U16( data, 196 ) ) is not { } topLeft )
			return;

		var entrance = Tile( U16( data, 198 ) );
		var saved = new SavedObject
		{
			TypeId = U16( data, 12 ),
			Angle = I32( data, 8 ),
			TopLeft = topLeft,
			Entrance = entrance,
			Exit = Tile( U16( data, 210 ) ),
		};

		int queueCells = I32( data, 261 );
		if ( entrance is { } door && queueCells > 0 )
		{
			var current = door;
			var seen = new HashSet<SavedTile>();
			while ( saved.Queue.Count < queueCells )
			{
				SavedTile? next = null;
				foreach ( var (dx, dy) in new[] { (0, -1), (1, 0), (0, 1), (-1, 0) } )
				{
					var side = new SavedTile( current.X + dx, current.Y + dy );
					if ( (uint)side.X < MapSize && (uint)side.Y < MapSize &&
						types[side.X * MapSize + side.Y] == QueueType && !seen.Contains( side ) )
					{
						next = side;
						break;
					}
				}
				if ( next is not { } cell ) break;
				seen.Add( cell );
				saved.Queue.Add( cell );
				current = cell;
			}
		}
		snapshot.Objects.Add( saved );
	}

	// Offsets follow BankAccount_Serialize (005bfd50), after the 8-byte entity base.
	private static SavedAccount ReadAccount( ReadOnlySpan<byte> data )
	{
		var account = new SavedAccount
		{
			AdmissionFee = I32( data, 8 ),
			Balance = I32( data, 12 ),
			LastBalance = I32( data, 24 ),
			TurnEnteredRed = I32( data, 28 ),
			ProfitThisYear = I32( data, 32 ),
		};
		for ( int i = 0; i < 8; i++ )
		{
			int at = 36 + i * 32;
			account.Loans.Add( new SavedLoan( I32( data, at ), I32( data, at + 4 ), I32( data, at + 8 ), I32( data, at + 12 ),
				I32( data, at + 16 ), I32( data, at + 20 ), I32( data, at + 24 ), I32( data, at + 28 ) ) );
		}
		return account;
	}

	// Offsets follow Staff_TransferState; positions are in 1/256 tile.
	private static SavedStaff ReadStaff( ReadOnlySpan<byte> data, string role )
	{
		string name = Encoding.Unicode.GetString( data.Slice( 412, 66 ) );
		int end = name.IndexOf( '\0' );
		return new SavedStaff
		{
			Role = role,
			Name = end < 0 ? name : name[..end],
			Tile = new SavedTile( U16( data, 2 ) >> 8, U16( data, 0 ) >> 8 ),
			MonthlyWage = I32( data, 396 ),
			// 00626843 / 006268b0 / 0062691d write wage, happiness, motivation in consecutive dwords.
			Happiness = BinaryPrimitives.ReadSingleLittleEndian( data[400..] ),
			Motivation = BinaryPrimitives.ReadSingleLittleEndian( data[404..] ),
			Experience = I32( data, 504 ),
			// 00626c24 / 00626c91. Energy immediately follows experience.
			Energy = BinaryPrimitives.ReadSingleLittleEndian( data[508..] ),
			AgencyTier = I32( data, 575 ),
		};
	}

	// mGameTick has a variable offset. The five u16 singleton indices from mResearchLab to
	// mWeather are a unique anchor 28 bytes after it.
	private static uint ReadTurn( byte[] world, int cellsEnd, List<Record> records )
	{
		var index = new Dictionary<string, int>();
		int current = I32( world.AsSpan( cellsEnd ), 0 );
		foreach ( var record in records )
		{
			index[record.Tag] = current;
			current = record.Next;
		}

		var anchor = new byte[10];
		string[] tags = { "RLAB", "STAF", "TAGS", "UIMS", "WEAT" };
		for ( int i = 0; i < tags.Length; i++ )
		{
			if ( !index.TryGetValue( tags[i], out int slot ) )
				throw new InvalidDataException( $"Missing '{tags[i]}' record." );
			BinaryPrimitives.WriteUInt16LittleEndian( anchor.AsSpan( i * 2 ), (ushort)slot );
		}

		int at = world.AsSpan( 0, cellsEnd ).IndexOf( anchor );
		if ( at < 28 )
			throw new InvalidDataException( "Game tick not found." );
		return BinaryPrimitives.ReadUInt32LittleEndian( world.AsSpan( at - 28 ) );
	}

	// Tile indices are y * 128 + x + 1; 0 means none and 1 is the parking tile of unplaced objects.
	private static SavedTile? Tile( int index )
		=> index <= 1 || index > CellCount ? null : TileAt( index - 1 );

	private static SavedTile TileAt( int cell ) => new( cell / MapSize, cell % MapSize );

	private static int U16( ReadOnlySpan<byte> data, int offset ) => BinaryPrimitives.ReadUInt16LittleEndian( data[offset..] );

	private static int I32( ReadOnlySpan<byte> data, int offset ) => BinaryPrimitives.ReadInt32LittleEndian( data[offset..] );
}
