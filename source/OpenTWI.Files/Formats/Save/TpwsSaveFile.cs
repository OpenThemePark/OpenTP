using System.IO.Compression;
using System.Text;

namespace OpenTPW;

public sealed class TpwsSaveFile : BaseFormat
{
	private const string HeaderMagic = "F4010000";
	private const string BilzMagic   = "BILZ";
	private const int    FileInfoOffset = 0x0604;
	private const int    PathGraphStart = 0x0380;
	private const byte   CmdOut = 0x0F;
	private const byte   CmdIn  = 0x14;
	private const byte   CmdSep0 = 0x3A;
	private const byte   CmdSep1 = 0x00;

	private static readonly Encoding SaveTextEncoding = Encoding.GetEncoding( 1252 );

	public byte[] RawData { get; private set; } = Array.Empty<byte>();
	public byte[] DecompressedData { get; private set; } = Array.Empty<byte>();
	public string CopyrightNotice { get; private set; } = string.Empty;
	public uint FileType { get; private set; }
	public byte FileVersion { get; private set; }
	public bool IsOnlineSave { get; private set; }
	public int BilzOffset { get; private set; }
	public uint BilzUnknown { get; private set; }
	public byte[] BilzMetadata { get; private set; } = Array.Empty<byte>();
	public int CompressedLength { get; private set; }
	public int ObjectPoolOffset { get; private set; }
	public uint TotalObjectCount { get; private set; }
	public uint SecondaryObjectCount { get; private set; }
	public IReadOnlyList<(int x, int y)> PathTiles { get; private set; } = Array.Empty<(int x, int y)>();
	public TpwsGameState GameState { get; private set; } = new();

	public TpwsSaveFile( string path ) => ReadFromFile( path );

	public TpwsSaveFile( Stream stream ) => ReadFromStream( stream );

	public byte[] BuildFileBytes()
	{
		if ( RawData.Length == 0 )
			throw new InvalidOperationException( "No save data loaded." );

		var compressed = CompressPayload( DecompressedData );
		var prefixLength = BilzOffset + 28;
		var output = new byte[prefixLength + compressed.Length];
		Array.Copy( RawData, 0, output, 0, Math.Min( prefixLength, RawData.Length ) );
		WriteUInt32( output, BilzOffset + 8, (uint)compressed.Length );
		Array.Copy( compressed, 0, output, prefixLength, compressed.Length );
		return output;
	}

	public void Save( string path )
	{
		File.WriteAllBytes( path, BuildFileBytes() );
	}

	public void SetCurrentOperationCandidate( int value )
	{
		EnsurePrimaryStateOffset();
		WriteUInt32( DecompressedData, GameState.PrimaryStateOffset + 0x08, (uint)value );
		RefreshDerivedState();
	}

	public void SetSharePercentageCandidate( int value )
	{
		EnsurePrimaryStateOffset();
		value = Math.Clamp( value, 0, 100 );
		uint packed = ReadUInt32( DecompressedData, GameState.PrimaryStateOffset + 0x0C );
		uint updated = (packed & 0xFFFF0000u) | (ushort)value;
		WriteUInt32( DecompressedData, GameState.PrimaryStateOffset + 0x0C, updated );
		RefreshDerivedState();
	}

	public void SetScenarioPhaseCandidate( int value )
	{
		EnsurePrimaryStateOffset();
		value = Math.Clamp( value, 0, ushort.MaxValue );
		uint packed = ReadUInt32( DecompressedData, GameState.PrimaryStateOffset + 0x0C );
		uint updated = (packed & 0x0000FFFFu) | ((uint)(ushort)value << 16);
		WriteUInt32( DecompressedData, GameState.PrimaryStateOffset + 0x0C, updated );
		RefreshDerivedState();
	}

	protected override void ReadFromStream( Stream stream )
	{
		using var ms = new MemoryStream();
		stream.CopyTo( ms );
		RawData = ms.ToArray();

		if ( RawData.Length < FileInfoOffset + 6 )
			throw new InvalidDataException( $"Save file too short: {RawData.Length} bytes" );

		var magicNumber = Convert.ToHexString( RawData, 0, 4 );
		if ( !string.Equals( magicNumber, HeaderMagic, StringComparison.OrdinalIgnoreCase ) )
			throw new InvalidDataException( $"Save magic mismatch: {magicNumber}" );

		CopyrightNotice = DecodeNotice( RawData.AsSpan( 0x0004, Math.Min( 0x0338, RawData.Length - 0x0004 ) ) );

		FileType = ReadUInt32( RawData, FileInfoOffset );
		FileVersion = RawData[FileInfoOffset + 4];
		IsOnlineSave = RawData[FileInfoOffset + 5] != 0;

		BilzOffset = FindBilzOffset( RawData );
		BilzUnknown = ReadUInt32( RawData, BilzOffset + 4 );
		CompressedLength = checked( (int)ReadUInt32( RawData, BilzOffset + 8 ) );
		BilzMetadata = RawData.Skip( BilzOffset + 12 ).Take( 16 ).ToArray();
		DecompressedData = DecompressPayload( RawData, BilzOffset + 28 );

		TotalObjectCount = DecompressedData.Length >= 8 ? ReadUInt32( DecompressedData, 4 ) : 0;
		SecondaryObjectCount = DecompressedData.Length >= 12 ? ReadUInt32( DecompressedData, 8 ) : 0;
		ObjectPoolOffset = LocateObjectPoolOffset( DecompressedData );
		PathTiles = ExtractPathTiles( DecompressedData, ObjectPoolOffset ).ToArray();
		RefreshDerivedState();
	}

	private void RefreshDerivedState()
	{
		GameState = TpwsGameState.FromSave( this );
	}

	private void EnsurePrimaryStateOffset()
	{
		if ( GameState.PrimaryStateOffset < 0 || GameState.PrimaryStateOffset + 0x10 >= DecompressedData.Length )
			throw new InvalidOperationException( "This save does not expose an editable primary state block yet." );
	}

	private static string DecodeNotice( ReadOnlySpan<byte> noticeBytes )
	{
		var text = SaveTextEncoding.GetString( noticeBytes.ToArray() );
		return text.Replace( "\0", string.Empty ).Trim();
	}

	private static int FindBilzOffset( byte[] rawData )
	{
		for ( int i = FileInfoOffset; i + 4 <= rawData.Length; i++ )
		{
			if ( rawData[i] == (byte)'B' &&
			     rawData[i + 1] == (byte)'I' &&
			     rawData[i + 2] == (byte)'L' &&
			     rawData[i + 3] == (byte)'Z' )
				return i;
		}

		throw new InvalidDataException( $"Missing {BilzMagic} block." );
	}

	private static byte[] DecompressPayload( byte[] rawData, int streamOffset )
	{
		if ( streamOffset >= rawData.Length )
			throw new InvalidDataException( "Save has no compressed payload." );

		using var input = new MemoryStream( rawData, streamOffset, rawData.Length - streamOffset, writable: false );
		using var zlib = new ZLibStream( input, CompressionMode.Decompress, leaveOpen: false );
		using var output = new MemoryStream();
		zlib.CopyTo( output );
		return output.ToArray();
	}

	private static byte[] CompressPayload( byte[] decompressedData )
	{
		using var output = new MemoryStream();
		using ( var zlib = new ZLibStream( output, CompressionLevel.SmallestSize, leaveOpen: true ) )
			zlib.Write( decompressedData, 0, decompressedData.Length );
		return output.ToArray();
	}

	private static int LocateObjectPoolOffset( byte[] data )
	{
		int i = PathGraphStart;
		int end = data.Length - 4;

		while ( i < end )
		{
			byte b = data[i];
			if ( b == CmdOut || b == CmdIn )
			{
				i += 3;
				continue;
			}

			if ( b == CmdSep0 && i + 1 < data.Length && data[i + 1] == CmdSep1 )
			{
				i += 2;
				continue;
			}

			if ( b == 0x03 && data[i + 1] == 0x00 && data[i + 2] == 0x00 && data[i + 3] == 0x00 )
				return i;

			i++;
		}

		return -1;
	}

	private static List<(int x, int y)> ExtractPathTiles( byte[] data, int objectPoolOffset )
	{
		var result = new HashSet<(int x, int y)>();
		int i = PathGraphStart;
		int end = objectPoolOffset > 0 ? Math.Min( objectPoolOffset, data.Length ) : data.Length;

		while ( i + 2 < end )
		{
			byte b = data[i];
			if ( b == CmdOut || b == CmdIn )
			{
				result.Add( (data[i + 1], data[i + 2]) );
				i += 3;
				continue;
			}

			if ( b == CmdSep0 && i + 1 < end && data[i + 1] == CmdSep1 )
			{
				i += 2;
				continue;
			}

			i++;
		}

		return result.OrderBy( x => x.y ).ThenBy( x => x.x ).ToList();
	}

	internal static uint ReadUInt32( byte[] data, int offset )
	{
		if ( offset < 0 || offset + 4 > data.Length )
			return 0;
		return BitConverter.ToUInt32( data, offset );
	}

	internal static void WriteUInt32( byte[] data, int offset, uint value )
	{
		if ( offset < 0 || offset + 4 > data.Length )
			throw new ArgumentOutOfRangeException( nameof( offset ) );

		var bytes = BitConverter.GetBytes( value );
		Array.Copy( bytes, 0, data, offset, 4 );
	}
}

public sealed class TpwsGameState
{
	public int PrimaryStateOffset { get; init; } = -1;
	public uint TotalObjectCount { get; init; }
	public uint SecondaryObjectCount { get; init; }
	public int PathTileCount { get; init; }
	public int? CurrentOperationCandidate { get; init; }
	public int? SharePercentageCandidate { get; init; }
	public int? ScenarioPhaseCandidate { get; init; }
	public uint? PrimaryPackedState { get; init; }
	public uint? SecondaryPackedState { get; init; }

	internal static TpwsGameState FromSave( TpwsSaveFile save )
	{
		int primaryStateOffset = save.ObjectPoolOffset;
		uint? packedA = null;
		uint? packedB = null;
		int? currentOperation = null;
		int? sharePercentage = null;
		int? scenarioPhase = null;

		if ( primaryStateOffset >= 0 && primaryStateOffset + 0x10 < save.DecompressedData.Length )
		{
			currentOperation = unchecked( (int)TpwsSaveFile.ReadUInt32( save.DecompressedData, primaryStateOffset + 0x08 ) );
			packedA = TpwsSaveFile.ReadUInt32( save.DecompressedData, primaryStateOffset + 0x0C );
			packedB = TpwsSaveFile.ReadUInt32( save.DecompressedData, primaryStateOffset + 0x10 );
			sharePercentage = (int)(packedA.Value & 0xFFFF);
			scenarioPhase = (int)(packedA.Value >> 16);
		}

		return new TpwsGameState
		{
			PrimaryStateOffset = primaryStateOffset,
			TotalObjectCount = save.TotalObjectCount,
			SecondaryObjectCount = save.SecondaryObjectCount,
			PathTileCount = save.PathTiles.Count,
			CurrentOperationCandidate = currentOperation,
			SharePercentageCandidate = sharePercentage,
			ScenarioPhaseCandidate = scenarioPhase,
			PrimaryPackedState = packedA,
			SecondaryPackedState = packedB,
		};
	}
}
