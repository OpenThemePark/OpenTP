using System.Text;

namespace OpenTP;

public sealed class GmsFile : BaseFormat
{
	private const int RecordSize = 16;
	private const int DtotPlayerNumberOwnedIndex = 27;
	private const int DtotPlayerSharePercentageIndex = 28;
	private const int DtotCompanyNameOffset = 29 * sizeof( uint );
	private const int DtotCompanyNameCharacterCount = 31;
	private const int DtotCurrentValueIndex = 44;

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
	public IReadOnlyList<GmsSection> Sections { get; private set; } = Array.Empty<GmsSection>();
	public IReadOnlyList<GmsAsciiString> AsciiStrings { get; private set; } = Array.Empty<GmsAsciiString>();
	public GmsCompanyShares CompanyShares { get; private set; } = GmsCompanyShares.Empty;
	public GmsRahsData Rahs { get; private set; } = GmsRahsData.Empty;

	public GmsFile( string path ) => ReadFromFile( path );

	public GmsFile( Stream stream ) => ReadFromStream( stream );

	public int FirstMarkerOffset => Markers.Count > 0 ? Markers[0].Offset : -1;

	protected override void ReadFromStream( Stream stream )
	{
		using var ms = new MemoryStream();
		stream.CopyTo( ms );
		RawData = ms.ToArray();

		Markers = FindMarkers( RawData );
		Sections = BuildSections( RawData, Markers );
		HeaderRecords = ParseHeaderRecords( RawData, FirstMarkerOffset );
		AsciiStrings = ExtractAsciiStrings( RawData );
		CompanyShares = ParseCompanyShares( Sections );
		Rahs = ParseRahs( Sections );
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
			int offset = IndexOfAscii( data, marker, 0 );
			if ( offset >= 0 )
				markers.Add( new GmsMarker( marker, offset ) );
		}

		return markers.OrderBy( marker => marker.Offset ).ToArray();
	}

	private static IReadOnlyList<GmsSection> BuildSections( byte[] data, IReadOnlyList<GmsMarker> markers )
	{
		if ( markers.Count == 0 )
			return Array.Empty<GmsSection>();

		var sections = new List<GmsSection>( markers.Count );
		for ( int i = 0; i < markers.Count; i++ )
		{
			int start = markers[i].Offset;
			int end = i + 1 < markers.Count ? markers[i + 1].Offset : data.Length;
			int length = Math.Max( 0, end - start );
			var payload = new byte[length];
			Array.Copy( data, start, payload, 0, length );
			sections.Add( new GmsSection( markers[i].Name, start, length, payload ) );
		}

		return sections;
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

	private static bool IsPrintableAscii( byte value )
	{
		return value is >= 32 and <= 126;
	}

	private static GmsCompanyShares ParseCompanyShares( IReadOnlyList<GmsSection> sections )
	{
		var section = sections.FirstOrDefault( entry => string.Equals( entry.Name, "DTOT", StringComparison.Ordinal ) );
		if ( section.RawData.Length <= 4 )
			return GmsCompanyShares.Empty;

		var payload = section.RawData.AsSpan( 4 );
		var dwords = new uint[payload.Length / sizeof( uint )];
		for ( int i = 0; i < dwords.Length; i++ )
			dwords[i] = BitConverter.ToUInt32( payload.Slice( i * sizeof( uint ), sizeof( uint ) ) );

		int? numberOwned = dwords.Length > DtotPlayerNumberOwnedIndex ? unchecked( (int)dwords[DtotPlayerNumberOwnedIndex] ) : null;
		int? sharePercentage = dwords.Length > DtotPlayerSharePercentageIndex ? unchecked( (int)dwords[DtotPlayerSharePercentageIndex] ) : null;
		uint? currentValueRaw = dwords.Length > DtotCurrentValueIndex ? dwords[DtotCurrentValueIndex] : null;
		string companyName = string.Empty;
		if ( payload.Length >= DtotCompanyNameOffset + DtotCompanyNameCharacterCount * sizeof( char ) )
		{
			companyName = Encoding.Unicode.GetString(
				payload.Slice( DtotCompanyNameOffset, DtotCompanyNameCharacterCount * sizeof( char ) ) );
			int terminatorIndex = companyName.IndexOf( '\0' );
			if ( terminatorIndex >= 0 )
				companyName = companyName[..terminatorIndex];
		}

		return new GmsCompanyShares(
			section.Offset,
			section.Length,
			numberOwned,
			sharePercentage,
			string.IsNullOrWhiteSpace( companyName ) ? null : companyName,
			currentValueRaw,
			dwords );
	}

	private static GmsRahsData ParseRahs( IReadOnlyList<GmsSection> sections )
	{
		var section = sections.FirstOrDefault( entry => string.Equals( entry.Name, "RAHS", StringComparison.Ordinal ) );
		if ( section.RawData.Length <= 4 )
			return GmsRahsData.Empty;

		var payload = section.RawData.AsSpan( 4 );
		var words = new ushort[payload.Length / sizeof( ushort )];
		for ( int i = 0; i < words.Length; i++ )
			words[i] = BitConverter.ToUInt16( payload.Slice( i * sizeof( ushort ), sizeof( ushort ) ) );

		var dwords = new uint[payload.Length / sizeof( uint )];
		for ( int i = 0; i < dwords.Length; i++ )
			dwords[i] = BitConverter.ToUInt32( payload.Slice( i * sizeof( uint ), sizeof( uint ) ) );

		int? entryCount = dwords.Length > 0 ? unchecked( (int)dwords[0] ) : null;
		return new GmsRahsData(
			section.Offset,
			section.Length,
			entryCount,
			words,
			dwords );
	}
}

public readonly record struct GmsRecord16( int Offset, uint Value0, uint Value1, uint Value2, uint Value3 )
{
	public bool IsAllZero => Value0 == 0 && Value1 == 0 && Value2 == 0 && Value3 == 0;
}

public readonly record struct GmsMarker( string Name, int Offset );

public readonly record struct GmsSection( string Name, int Offset, int Length, byte[] RawData );

public readonly record struct GmsAsciiString( int Offset, string Text );

public readonly record struct GmsCompanyShares(
	int SectionOffset,
	int SectionLength,
	int? NumberOwned,
	int? SharePercentage,
	string? CompanyName,
	uint? CurrentValueRaw,
	IReadOnlyList<uint> RawDwords )
{
	public static GmsCompanyShares Empty { get; } = new( -1, 0, null, null, null, null, Array.Empty<uint>() );
	public bool HasConfirmedPlayerShareData =>
		NumberOwned.HasValue &&
		SharePercentage.HasValue &&
		!string.IsNullOrWhiteSpace( CompanyName ) &&
		CurrentValueRaw.HasValue;
	public decimal? CurrentValue => CurrentValueRaw.HasValue ? CurrentValueRaw.Value / 65536m : null;
	public decimal? PortfolioValue => NumberOwned.HasValue && CurrentValue.HasValue ? NumberOwned.Value * CurrentValue.Value : null;
}

public readonly record struct GmsRahsData(
	int SectionOffset,
	int SectionLength,
	int? EntryCount,
	IReadOnlyList<ushort> RawWords,
	IReadOnlyList<uint> RawDwords )
{
	public static GmsRahsData Empty { get; } = new( -1, 0, null, Array.Empty<ushort>(), Array.Empty<uint>() );
}
