using System.Text;

namespace OpenTPW;

public sealed class GmsFile : BaseFormat
{
	private const int RecordSize = 16;

	private static readonly string[] KnownMarkers =
	{
		"TATS",
		"AMTA",
		"MEHT",
		"DTOT",
		"RAHS",
		"MAPS",
	};

	public byte[] RawData { get; private set; } = Array.Empty<byte>();
	public IReadOnlyList<GmsRecord16> HeaderRecords { get; private set; } = Array.Empty<GmsRecord16>();
	public IReadOnlyList<GmsMarker> Markers { get; private set; } = Array.Empty<GmsMarker>();
	public IReadOnlyList<GmsAsciiString> AsciiStrings { get; private set; } = Array.Empty<GmsAsciiString>();

	public GmsFile( string path ) => ReadFromFile( path );

	public GmsFile( Stream stream ) => ReadFromStream( stream );

	public int FirstMarkerOffset => Markers.Count > 0 ? Markers[0].Offset : -1;

	protected override void ReadFromStream( Stream stream )
	{
		using var ms = new MemoryStream();
		stream.CopyTo( ms );
		RawData = ms.ToArray();

		Markers = FindMarkers( RawData );
		HeaderRecords = ParseHeaderRecords( RawData, FirstMarkerOffset );
		AsciiStrings = ExtractAsciiStrings( RawData );
	}

	private static IReadOnlyList<GmsRecord16> ParseHeaderRecords( byte[] data, int firstMarkerOffset )
	{
		int endOffset = firstMarkerOffset > 0 ? firstMarkerOffset : data.Length;
		endOffset -= endOffset % RecordSize;

		var records = new List<GmsRecord16>( endOffset / RecordSize );
		for ( int offset = 0; offset + RecordSize <= endOffset; offset += RecordSize )
		{
			records.Add( new GmsRecord16(
				offset,
				BitConverter.ToUInt32( data, offset + 0 ),
				BitConverter.ToUInt32( data, offset + 4 ),
				BitConverter.ToUInt32( data, offset + 8 ),
				BitConverter.ToUInt32( data, offset + 12 ) ) );
		}

		return records;
	}

	private static IReadOnlyList<GmsMarker> FindMarkers( byte[] data )
	{
		var markers = new List<GmsMarker>( KnownMarkers.Length );
		foreach ( var marker in KnownMarkers )
		{
			var pattern = Encoding.ASCII.GetBytes( marker );
			for ( int offset = 0; offset <= data.Length - pattern.Length; offset++ )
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
				{
					markers.Add( new GmsMarker( marker, offset ) );
					break;
				}
			}
		}

		return markers.OrderBy( marker => marker.Offset ).ToArray();
	}

	private static IReadOnlyList<GmsAsciiString> ExtractAsciiStrings( byte[] data )
	{
		var strings = new List<GmsAsciiString>();
		int offset = 0;
		while ( offset < data.Length )
		{
			if ( !IsPrintableAscii( data[offset] ) )
			{
				offset++;
				continue;
			}

			int start = offset;
			while ( offset < data.Length && IsPrintableAscii( data[offset] ) )
				offset++;

			int length = offset - start;
			if ( length >= 4 )
			{
				var text = Encoding.ASCII.GetString( data, start, length );
				strings.Add( new GmsAsciiString( start, text ) );
			}
		}

		return strings;
	}

	private static bool IsPrintableAscii( byte value )
	{
		return value is >= 32 and <= 126;
	}
}

public readonly record struct GmsRecord16( int Offset, uint Value0, uint Value1, uint Value2, uint Value3 )
{
	public bool IsAllZero => Value0 == 0 && Value1 == 0 && Value2 == 0 && Value3 == 0;
}

public readonly record struct GmsMarker( string Name, int Offset );

public readonly record struct GmsAsciiString( int Offset, string Text );
