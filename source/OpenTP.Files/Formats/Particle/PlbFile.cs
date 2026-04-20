using System.Text;

namespace OpenTP;

/// <summary>
/// Parser for TPI particle libraries (.plb).
///
/// Current verified layout from <c>Data/Particle/Tp2.plb</c>:
/// - file header: <c>uint32 entry_count</c> + <c>uint32 record_size</c>
/// - primary record table: fixed-width particle definitions
/// - trailing chunk: a second fixed-width auxiliary effect table with its own header
/// - a small footer remains after the auxiliary table
///
/// The exact meaning of many scalar words is still being reverse-engineered, so
/// this type preserves the raw record bytes and exposes stable substructures:
/// control words, a 16-color ARGB ramp, and ASCII names.
/// </summary>
public sealed class PlbFile : BaseFormat
{
	public const int HeaderSize = 8;
	public const int PrimaryExpectedRecordSize = 320;
	public const int PrimaryPaletteOffset = 216;
	public const int PrimaryPaletteCount = 16;
	public const int PrimaryPaletteSize = PrimaryPaletteCount * 4;
	public const int PrimaryNameOffset = 280;
	public const int PrimaryNameSize = 32;
	public const int AuxiliaryExpectedRecordSize = 104;
	public const int AuxiliaryNameOffset = 80;
	public const int AuxiliaryNameSize = 24;

	public readonly record struct ColorKey( byte A, byte R, byte G, byte B )
	{
		public uint PackedArgb => (uint)( A << 24 | R << 16 | G << 8 | B );
		public string Hex => $"#{A:X2}{R:X2}{G:X2}{B:X2}";
	}

	public sealed class Entry
	{
		public required int Index { get; init; }
		public required string Name { get; init; }
		public required byte[] RawData { get; init; }
		public required uint[] Words { get; init; }
		public required uint[] ControlWords { get; init; }
		public required ColorKey[] Palette { get; init; }
		public required byte[] PaddingBytes { get; init; }

		public int NonZeroControlWordCount => ControlWords.Count( value => value != 0 );

		public uint GetWord( int index )
			=> index >= 0 && index < Words.Length ? Words[index] : 0;
	}

	public sealed class AuxiliaryEntry
	{
		public required int Index { get; init; }
		public required string Name { get; init; }
		public required byte[] RawData { get; init; }
		public required uint[] Words { get; init; }
		public required uint[] ControlWords { get; init; }
		public required byte[] PaddingBytes { get; init; }
	}

	public int EntryCount { get; private set; }
	public int RecordSize { get; private set; }
	public IReadOnlyList<Entry> Entries { get; private set; } = Array.Empty<Entry>();
	public int AuxiliaryEntryCount { get; private set; }
	public int AuxiliaryRecordSize { get; private set; }
	public IReadOnlyList<AuxiliaryEntry> AuxiliaryEntries { get; private set; } = Array.Empty<AuxiliaryEntry>();
	public byte[] FooterData { get; private set; } = Array.Empty<byte>();
	public uint[] FooterWords { get; private set; } = Array.Empty<uint>();

	public PlbFile( string path ) => ReadFromFile( path );

	public PlbFile( Stream stream ) => ReadFromStream( stream );

	protected override void ReadFromStream( Stream stream )
	{
		using var reader = new BinaryReader( stream, Encoding.ASCII, leaveOpen: true );

		if ( stream.Length < HeaderSize )
			throw new InvalidDataException( $"PLB file too short: {stream.Length} bytes" );

		EntryCount = reader.ReadInt32();
		RecordSize = reader.ReadInt32();

		ValidateRecordTable( EntryCount, RecordSize, stream.Length, PrimaryNameOffset + PrimaryNameSize, "primary" );

		var entries = new List<Entry>( EntryCount );
		for ( int entryIndex = 0; entryIndex < EntryCount; entryIndex++ )
		{
			var rawData = ReadRecord( reader, RecordSize, $"PLB entry {entryIndex}" );
			var words = DecodeWords( rawData );

			entries.Add( new Entry
			{
				Index = entryIndex,
				Name = DecodeName( rawData, PrimaryNameOffset, PrimaryNameSize ),
				RawData = rawData,
				Words = words,
				ControlWords = words.Take( PrimaryPaletteOffset / 4 ).ToArray(),
				Palette = DecodePalette( rawData ),
				PaddingBytes = rawData[( PrimaryNameOffset + PrimaryNameSize )..],
			} );
		}

		Entries = entries;

		if ( TryReadAuxiliaryTable( reader, stream.Length, out var auxiliaryEntries ) )
		{
			AuxiliaryEntries = auxiliaryEntries;
		}
		else
		{
			AuxiliaryEntryCount = 0;
			AuxiliaryRecordSize = 0;
			AuxiliaryEntries = Array.Empty<AuxiliaryEntry>();
		}

		long remaining = stream.Length - stream.Position;
		FooterData = remaining > 0 ? reader.ReadBytes( (int)remaining ) : Array.Empty<byte>();
		FooterWords = DecodeWords( FooterData );
	}

	private bool TryReadAuxiliaryTable( BinaryReader reader, long streamLength, out IReadOnlyList<AuxiliaryEntry> entries )
	{
		entries = Array.Empty<AuxiliaryEntry>();
		long start = reader.BaseStream.Position;
		if ( streamLength - start < HeaderSize )
			return false;

		int entryCount = reader.ReadInt32();
		int recordSize = reader.ReadInt32();
		if ( !LooksLikeAuxiliaryTable( entryCount, recordSize, streamLength - start ) )
		{
			reader.BaseStream.Position = start;
			return false;
		}

		AuxiliaryEntryCount = entryCount;
		AuxiliaryRecordSize = recordSize;

		var parsed = new List<AuxiliaryEntry>( entryCount );
		for ( int entryIndex = 0; entryIndex < entryCount; entryIndex++ )
		{
			var rawData = ReadRecord( reader, recordSize, $"PLB auxiliary entry {entryIndex}" );
			var words = DecodeWords( rawData );
			parsed.Add( new AuxiliaryEntry
			{
				Index = entryIndex,
				Name = DecodeName( rawData, AuxiliaryNameOffset, AuxiliaryNameSize ),
				RawData = rawData,
				Words = words,
				ControlWords = words.Take( AuxiliaryNameOffset / 4 ).ToArray(),
				PaddingBytes = rawData[( AuxiliaryNameOffset + AuxiliaryNameSize )..],
			} );
		}

		entries = parsed;
		return true;
	}

	private static bool LooksLikeAuxiliaryTable( int entryCount, int recordSize, long remainingBytes )
	{
		if ( entryCount <= 0 || recordSize <= 0 )
			return false;
		if ( recordSize != AuxiliaryExpectedRecordSize )
			return false;
		if ( recordSize < AuxiliaryNameOffset + AuxiliaryNameSize )
			return false;

		long requiredLength = HeaderSize + (long)entryCount * recordSize;
		return requiredLength <= remainingBytes;
	}

	private static void ValidateRecordTable( int entryCount, int recordSize, long streamLength, int minimumRecordSize, string label )
	{
		if ( entryCount < 0 )
			throw new InvalidDataException( $"PLB {label} entry count is negative: {entryCount}" );
		if ( recordSize <= 0 )
			throw new InvalidDataException( $"PLB {label} record size is invalid: {recordSize}" );
		if ( recordSize < minimumRecordSize )
			throw new InvalidDataException( $"PLB {label} record size {recordSize} is too small for the fixed name field" );

		long recordTableBytes = (long)entryCount * recordSize;
		long requiredLength = HeaderSize + recordTableBytes;
		if ( requiredLength > streamLength )
		{
			throw new InvalidDataException(
				$"PLB {label} record table exceeds file size (count={entryCount}, recordSize={recordSize}, file={streamLength})" );
		}
	}

	private static byte[] ReadRecord( BinaryReader reader, int recordSize, string label )
	{
		var rawData = reader.ReadBytes( recordSize );
		if ( rawData.Length != recordSize )
			throw new EndOfStreamException( $"Unexpected EOF while reading {label}" );
		return rawData;
	}

	private static uint[] DecodeWords( byte[] rawData )
	{
		var words = new uint[rawData.Length / 4];
		for ( int i = 0; i < words.Length; i++ )
			words[i] = BitConverter.ToUInt32( rawData, i * 4 );
		return words;
	}

	private static ColorKey[] DecodePalette( byte[] rawData )
	{
		var palette = new ColorKey[PrimaryPaletteCount];
		for ( int i = 0; i < PrimaryPaletteCount; i++ )
		{
			int offset = PrimaryPaletteOffset + ( i * 4 );
			palette[i] = new ColorKey(
				A: rawData[offset + 3],
				R: rawData[offset + 2],
				G: rawData[offset + 1],
				B: rawData[offset] );
		}

		return palette;
	}

	private static string DecodeName( byte[] rawData, int nameOffset, int nameSize )
	{
		int available = Math.Min( nameSize, rawData.Length - nameOffset );
		if ( available <= 0 )
			return string.Empty;

		int end = Array.IndexOf( rawData, (byte)0, nameOffset, available );
		if ( end < 0 )
			end = nameOffset + available;

		return Encoding.ASCII.GetString( rawData, nameOffset, end - nameOffset ).Trim();
	}

	public IEnumerable<string> GetNamedEntries()
		=> Entries.Select( entry => entry.Name ).Where( name => !string.IsNullOrWhiteSpace( name ) );

	public IEnumerable<string> GetNamedAuxiliaryEntries()
		=> AuxiliaryEntries.Select( entry => entry.Name ).Where( name => !string.IsNullOrWhiteSpace( name ) );

	public bool LooksLikeTp2Layout()
		=> RecordSize == PrimaryExpectedRecordSize
		   && Entries.Count == EntryCount
		   && ( AuxiliaryEntries.Count == 0
		        || ( AuxiliaryRecordSize == AuxiliaryExpectedRecordSize && AuxiliaryEntries.Count == AuxiliaryEntryCount ) );
}
