using System.IO.Compression;
using System.Text;

namespace OpenTP;

public sealed class TpwsSaveFile : BaseFormat
{
	private const string HeaderMagic = "F4010000";
	private const string BilzMagic = "BILZ";
	private const int FileInfoOffset = 0x0604;
	private const int PathGraphStart = 0x0380;
	private const byte CmdOut = 0x0F;
	private const byte CmdIn = 0x14;
	private const byte CmdSep0 = 0x3A;
	private const byte CmdSep1 = 0x00;

	private static readonly Encoding SaveTextEncoding = Encoding.Latin1;

	private static readonly TpwsChunkDescriptor[] ChunkDescriptors =
	{
		new( "World", "DLRW", IncludesLeadingUnmarkedData: true ),
		new( "ParkScriptVM", "CSPS" ),
		new( "ParStatus", "TRAP" ),
		new( "MessageCentre", "SSEM" ),
		new( "Clock", "KOLC" ),
		new( "VanillaTime", "TNAV" ),
		new( "GameSystem", "SYSG" ),
		new( "RidePhysics", "SYSR" ),
		new( "KartRides", "KART" ),
		new( "FlyingRides", "RYLF" ),
		new( "Rsse", "ESSR" ),
		new( "Camera", "EMAK" ),
		new( "Coasters", "SAOC" ),
		new( "Advisor", "SVDA" ),
		new( "Sound", "NUOS" ),
		new( "Cheat", "STHC" ),
		new( "AdvisorScoring", "CSDA" ),
		new( "Ui", null ),
	};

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
	public IReadOnlyList<TpwsChunk> Chunks { get; private set; } = Array.Empty<TpwsChunk>();
	public IReadOnlyList<TpwsMarker> Markers { get; private set; } = Array.Empty<TpwsMarker>();
	public TpwsWorldChunk World { get; private set; } = new();
	public TpwsParkScriptVmChunk ParkScriptVm { get; private set; } = new();
	public TpwsParStatusChunk ParStatus { get; private set; } = new();
	public TpwsMessageCentreChunk MessageCentre { get; private set; } = new();
	public TpwsClockChunk Clock { get; private set; } = new();
	public TpwsGameSystemChunk GameSystem { get; private set; } = new();
	public TpwsCameraChunk Camera { get; private set; } = new();
	public TpwsSoundChunk Sound { get; private set; } = new();
	public string? InferredLevelKey { get; private set; }

	public TpwsSaveFile( string path ) => ReadFromFile( path );

	public TpwsSaveFile( Stream stream ) => ReadFromStream( stream );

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

		ParseChunks();
	}

	private void ParseChunks()
	{
		var chunks = new List<TpwsChunk>( ChunkDescriptors.Length );
		var markers = new List<TpwsMarker>( ChunkDescriptors.Length - 1 );
		int cursor = 0;

		foreach ( var descriptor in ChunkDescriptors )
		{
			if ( descriptor.Marker == null )
			{
					int tailLength = Math.Max( 0, DecompressedData.Length - cursor );
					chunks.Add( CreateChunk( descriptor, cursor, tailLength, markerOffset: -1 ) );
				cursor = DecompressedData.Length;
				continue;
			}

			int markerOffset = IndexOfAscii( DecompressedData, descriptor.Marker, cursor );
			if ( markerOffset < 0 )
				throw new InvalidDataException( $"Missing TPWS sync marker '{descriptor.Marker}' for chunk '{descriptor.Name}'." );
			if ( markerOffset < cursor )
				throw new InvalidDataException( $"TPWS marker '{descriptor.Marker}' appears out of order." );

			int dataLength = markerOffset - cursor;
			chunks.Add( CreateChunk( descriptor, cursor, dataLength, markerOffset ) );
			markers.Add( new TpwsMarker( descriptor.Marker, markerOffset ) );
			cursor = markerOffset + descriptor.Marker.Length;
		}

		Chunks = chunks;
		Markers = markers;

		var worldChunk = GetChunkOrDefault( "World" );
		var parkScriptVmChunk = GetChunkOrDefault( "ParkScriptVM" );
		var parStatusChunk = GetChunkOrDefault( "ParStatus" );
		var messageCentreChunk = GetChunkOrDefault( "MessageCentre" );
		var clockChunk = GetChunkOrDefault( "Clock" );
		var gameSystemChunk = GetChunkOrDefault( "GameSystem" );
		var cameraChunk = GetChunkOrDefault( "Camera" );
		var soundChunk = GetChunkOrDefault( "Sound" );

		World = worldChunk != null ? ParseWorldChunk( worldChunk ) : new TpwsWorldChunk();
		ParkScriptVm = parkScriptVmChunk != null ? ParseParkScriptVmChunk( parkScriptVmChunk ) : new TpwsParkScriptVmChunk();
		ParStatus = parStatusChunk != null ? ParseParStatusChunk( parStatusChunk ) : new TpwsParStatusChunk();
		MessageCentre = messageCentreChunk != null ? ParseMessageCentreChunk( messageCentreChunk ) : new TpwsMessageCentreChunk();
		Clock = clockChunk != null ? ParseClockChunk( clockChunk ) : new TpwsClockChunk();
		GameSystem = gameSystemChunk != null ? ParseGameSystemChunk( gameSystemChunk ) : new TpwsGameSystemChunk();
		Camera = cameraChunk != null ? ParseCameraChunk( cameraChunk ) : new TpwsCameraChunk();
		Sound = soundChunk != null ? ParseSoundChunk( soundChunk ) : new TpwsSoundChunk();

		TotalObjectCount = worldChunk != null && worldChunk.Data.Length >= 8 ? ReadUInt32( worldChunk.Data, 4 ) : 0;
		SecondaryObjectCount = worldChunk != null && worldChunk.Data.Length >= 12 ? ReadUInt32( worldChunk.Data, 8 ) : 0;
		ObjectPoolOffset = worldChunk != null ? LocateObjectPoolOffset( worldChunk.Data ) : -1;
		PathTiles = worldChunk != null
			? ExtractPathTiles( worldChunk.Data, ObjectPoolOffset ).ToArray()
			: Array.Empty<(int x, int y)>();
		InferredLevelKey = FirstNonEmpty(
			Sound.InferredLevelKey,
			ExtractLevelKeyFromStrings( ExtractAsciiStrings( GetChunkOrDefault( "Rsse" )?.Data ) ),
			ExtractLevelKeyFromStrings( ExtractAsciiStrings( GetChunkOrDefault( "World" )?.Data ) ) );
	}

	private TpwsChunk? GetChunkOrDefault( string name )
	{
		return Chunks.FirstOrDefault( chunk => string.Equals( chunk.Name, name, StringComparison.Ordinal ) );
	}

	private TpwsChunk CreateChunk( TpwsChunkDescriptor descriptor, int dataOffset, int dataLength, int markerOffset )
	{
		var data = new byte[dataLength];
		Array.Copy( DecompressedData, dataOffset, data, 0, dataLength );
		return new TpwsChunk(
			descriptor.Name,
			descriptor.Marker,
			dataOffset,
			dataLength,
			markerOffset,
			descriptor.IncludesLeadingUnmarkedData,
			data );
	}

	private TpwsWorldChunk ParseWorldChunk( TpwsChunk chunk )
	{
		return new TpwsWorldChunk
		{
			DataLength = chunk.DataLength,
			IncludesLeadingGActionRecData = chunk.IncludesLeadingUnmarkedData,
			TotalObjectCount = chunk.Data.Length >= 8 ? ReadUInt32( chunk.Data, 4 ) : 0,
			SecondaryObjectCount = chunk.Data.Length >= 12 ? ReadUInt32( chunk.Data, 8 ) : 0,
			ObjectPoolOffset = LocateObjectPoolOffset( chunk.Data ),
			PathTiles = ExtractPathTiles( chunk.Data, LocateObjectPoolOffset( chunk.Data ) ).ToArray(),
			RawData = chunk.Data,
		};
	}

	private static TpwsClockChunk ParseClockChunk( TpwsChunk chunk )
	{
		int? rawValue = chunk.Data.Length >= 4 ? unchecked( (int)ReadUInt32( chunk.Data, 0 ) ) : null;
		return new TpwsClockChunk
		{
			RawValue = rawValue,
			RawData = chunk.Data,
		};
	}

	private static TpwsParkScriptVmChunk ParseParkScriptVmChunk( TpwsChunk chunk )
	{
		var dwords = ReadLeadingDwords( chunk.Data, 8 );
		return new TpwsParkScriptVmChunk
		{
			DataLength = chunk.DataLength,
			InnerMagic = ReadPrintableMagic( chunk.Data ),
			HeaderDwords = dwords,
			RawData = chunk.Data,
		};
	}

	private static TpwsParStatusChunk ParseParStatusChunk( TpwsChunk chunk )
	{
		return new TpwsParStatusChunk
		{
			DataLength = chunk.DataLength,
			InnerMagic = ReadPrintableMagic( chunk.Data ),
			ProbeDwords = ReadLeadingDwords( chunk.Data, 16 ),
			LeadingBytes = chunk.Data.Take( Math.Min( 64, chunk.Data.Length ) ).ToArray(),
			RawData = chunk.Data,
		};
	}

	private static TpwsMessageCentreChunk ParseMessageCentreChunk( TpwsChunk chunk )
	{
		return new TpwsMessageCentreChunk
		{
			DataLength = chunk.DataLength,
			HeaderDwords = ReadLeadingDwords( chunk.Data, 16 ),
			RawData = chunk.Data,
		};
	}

	private static TpwsGameSystemChunk ParseGameSystemChunk( TpwsChunk chunk )
	{
		return new TpwsGameSystemChunk
		{
			DataLength = chunk.DataLength,
			Dwords = ReadLeadingDwords( chunk.Data, 16 ),
			RawData = chunk.Data,
		};
	}

	private static TpwsCameraChunk ParseCameraChunk( TpwsChunk chunk )
	{
		var ints = new List<int>();
		var floats = new List<float>();
		int probeWords = Math.Min( 8, chunk.Data.Length / 4 );
		for ( int i = 0; i < probeWords; i++ )
		{
			int offset = i * 4;
			ints.Add( unchecked( (int)ReadUInt32( chunk.Data, offset ) ) );
			floats.Add( BitConverter.ToSingle( chunk.Data, offset ) );
		}

		return new TpwsCameraChunk
		{
			DataLength = chunk.DataLength,
			ProbeInts = ints,
			ProbeFloats = floats,
			RawData = chunk.Data,
		};
	}

	private static TpwsSoundChunk ParseSoundChunk( TpwsChunk chunk )
	{
		var asciiPaths = ExtractAsciiStrings( chunk.Data )
			.Where( value => value.Contains( "\\data\\", StringComparison.OrdinalIgnoreCase ) || value.Contains( "data\\", StringComparison.OrdinalIgnoreCase ) )
			.Distinct( StringComparer.OrdinalIgnoreCase )
			.ToArray();

		return new TpwsSoundChunk
		{
			DataLength = chunk.DataLength,
			AsciiPaths = asciiPaths,
			InferredLevelKey = ExtractLevelKeyFromStrings( asciiPaths ),
			RawData = chunk.Data,
		};
	}

	private static string DecodeNotice( ReadOnlySpan<byte> noticeBytes )
	{
		var text = SaveTextEncoding.GetString( noticeBytes.ToArray() );
		return text.Replace( "\0", string.Empty ).Trim();
	}

	private static IReadOnlyList<uint> ReadLeadingDwords( byte[] data, int maxDwords )
	{
		var dwords = new List<uint>();
		int count = Math.Min( maxDwords, data.Length / sizeof( uint ) );
		for ( int i = 0; i < count; i++ )
			dwords.Add( ReadUInt32( data, i * sizeof( uint ) ) );
		return dwords;
	}

	private static string? ReadPrintableMagic( byte[] data )
	{
		if ( data.Length < 4 )
			return null;

		var magicBytes = data.Take( 4 ).ToArray();
		if ( !magicBytes.All( value => value is >= 32 and <= 126 ) )
			return null;

		return SaveTextEncoding.GetString( magicBytes );
	}

	private static IReadOnlyList<string> ExtractAsciiStrings( byte[]? data )
	{
		if ( data == null || data.Length == 0 )
			return Array.Empty<string>();

		var result = new List<string>();
		int offset = 0;
		while ( offset < data.Length )
		{
			if ( data[offset] is < 32 or > 126 )
			{
				offset++;
				continue;
			}

			int start = offset;
			while ( offset < data.Length && data[offset] is >= 32 and <= 126 )
				offset++;

			if ( offset - start >= 4 )
				result.Add( SaveTextEncoding.GetString( data, start, offset - start ) );
		}

		return result;
	}

	private static string? ExtractLevelKeyFromStrings( IReadOnlyList<string> values )
	{
		foreach ( var value in values )
		{
			int marker = value.IndexOf( "data\\levels\\", StringComparison.OrdinalIgnoreCase );
			if ( marker < 0 )
				continue;

			int start = marker + "data\\levels\\".Length;
			int end = value.IndexOf( '\\', start );
			if ( end <= start )
				continue;

			return value[start..end];
		}

		return null;
	}

	private static string? FirstNonEmpty( params string?[] values )
	{
		return values.FirstOrDefault( value => !string.IsNullOrWhiteSpace( value ) );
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
				result.Add( ( data[i + 1], data[i + 2] ) );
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

	private static int IndexOfAscii( byte[] data, string needle, int startOffset )
	{
		var pattern = Encoding.ASCII.GetBytes( needle );
		for ( int offset = startOffset; offset <= data.Length - pattern.Length; offset++ )
		{
			bool match = true;
			for ( int i = 0; i < pattern.Length; i++ )
			{
				if ( data[offset + i] == pattern[i] )
					continue;

				match = false;
				break;
			}

			if ( match )
				return offset;
		}

		return -1;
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

	private sealed record TpwsChunkDescriptor( string Name, string? Marker, bool IncludesLeadingUnmarkedData = false );
}

public sealed record TpwsChunk(
	string Name,
	string? Marker,
	int DataOffset,
	int DataLength,
	int MarkerOffset,
	bool IncludesLeadingUnmarkedData,
	byte[] Data );

public sealed record TpwsMarker( string Name, int Offset );

public sealed class TpwsWorldChunk
{
	public int DataLength { get; init; }
	public bool IncludesLeadingGActionRecData { get; init; }
	public uint TotalObjectCount { get; init; }
	public uint SecondaryObjectCount { get; init; }
	public int ObjectPoolOffset { get; init; } = -1;
	public IReadOnlyList<(int x, int y)> PathTiles { get; init; } = Array.Empty<(int x, int y)>();
	public byte[] RawData { get; init; } = Array.Empty<byte>();
}

public sealed class TpwsParkScriptVmChunk
{
	public int DataLength { get; init; }
	public string? InnerMagic { get; init; }
	public IReadOnlyList<uint> HeaderDwords { get; init; } = Array.Empty<uint>();
	public byte[] RawData { get; init; } = Array.Empty<byte>();
}

public sealed class TpwsParStatusChunk
{
	public int DataLength { get; init; }
	public string? InnerMagic { get; init; }
	public IReadOnlyList<uint> ProbeDwords { get; init; } = Array.Empty<uint>();
	public byte[] LeadingBytes { get; init; } = Array.Empty<byte>();
	public byte[] RawData { get; init; } = Array.Empty<byte>();
}

public sealed class TpwsMessageCentreChunk
{
	public int DataLength { get; init; }
	public IReadOnlyList<uint> HeaderDwords { get; init; } = Array.Empty<uint>();
	public byte[] RawData { get; init; } = Array.Empty<byte>();
}

public sealed class TpwsClockChunk
{
	public int? RawValue { get; init; }
	public byte[] RawData { get; init; } = Array.Empty<byte>();
}

public sealed class TpwsGameSystemChunk
{
	public int DataLength { get; init; }
	public IReadOnlyList<uint> Dwords { get; init; } = Array.Empty<uint>();
	public byte[] RawData { get; init; } = Array.Empty<byte>();
}

public sealed class TpwsCameraChunk
{
	public int DataLength { get; init; }
	public IReadOnlyList<int> ProbeInts { get; init; } = Array.Empty<int>();
	public IReadOnlyList<float> ProbeFloats { get; init; } = Array.Empty<float>();
	public byte[] RawData { get; init; } = Array.Empty<byte>();
}

public sealed class TpwsSoundChunk
{
	public int DataLength { get; init; }
	public IReadOnlyList<string> AsciiPaths { get; init; } = Array.Empty<string>();
	public string? InferredLevelKey { get; init; }
	public byte[] RawData { get; init; } = Array.Empty<byte>();
}
