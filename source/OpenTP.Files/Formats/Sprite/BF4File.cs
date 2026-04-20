using System.IO;

namespace OpenTP;

/// <summary>
/// Bullfrog bitmap font (.BF4).
///
/// Header:
///   4 bytes  magic
///   1 byte   max width
///   1 byte   max height
///   2 bytes  glyph offset count
///   n * 4    glyph offsets
///
/// Observed glyph entry layout in Theme Park Inc language folders:
///   2 bytes  character code
///   2 bytes  unknown
///   4 bytes  bitmap data size
///   4 bytes  unknown
///   4 bytes  unknown
///   2 bytes  width
///   2 bytes  height
///   1 byte   offset X
///   1 byte   offset Y
///   2 bytes  advance / outer width
///   n bytes  bitmap data
/// </summary>
public sealed class BF4File : BaseFormat
{
	public string Magic { get; private set; } = string.Empty;
	public byte MaxWidth { get; private set; }
	public byte MaxHeight { get; private set; }
	public IReadOnlyList<uint> Offsets { get; private set; } = [];
	public IReadOnlyList<BF4Glyph> Glyphs { get; private set; } = [];

	public BF4File( Stream stream ) => ReadFromStream( stream );
	public BF4File( string path ) => ReadFromFile( path );

	protected override void ReadFromStream( Stream stream )
	{
		using var reader = new BinaryReader( stream, System.Text.Encoding.ASCII, leaveOpen: true );
		long streamLength = stream.Length;

		Magic = new string( reader.ReadChars( 4 ) );
		MaxWidth = reader.ReadByte();
		MaxHeight = reader.ReadByte();
		ushort offsetCount = reader.ReadUInt16();

		var offsets = new uint[offsetCount];
		for ( int i = 0; i < offsetCount; i++ )
			offsets[i] = reader.ReadUInt32();

		var glyphs = new List<BF4Glyph>( offsetCount );
		for ( int i = 0; i < offsets.Length; i++ )
		{
			uint offset = offsets[i];
			if ( offset >= streamLength )
				throw new InvalidDataException( $"BF4 glyph offset {offset} is outside stream length {streamLength}." );

			stream.Seek( offset, SeekOrigin.Begin );

			ushort charCode = reader.ReadUInt16();
			ushort unknown0 = reader.ReadUInt16();
			uint dataSize = reader.ReadUInt32();
			uint unknown1 = reader.ReadUInt32();
			uint unknown2 = reader.ReadUInt32();
			ushort width = reader.ReadUInt16();
			ushort height = reader.ReadUInt16();
			byte offsetX = reader.ReadByte();
			byte offsetY = reader.ReadByte();
			ushort advance = reader.ReadUInt16();

			long dataOffset = stream.Position;
			long nextOffset = i + 1 < offsets.Length ? offsets[i + 1] : streamLength;
			long availableBytes = nextOffset - dataOffset;
			if ( availableBytes < 0 )
				throw new InvalidDataException( $"BF4 glyph {i} has overlapping offsets ({offset} -> {nextOffset})." );
			if ( dataSize > availableBytes )
				throw new InvalidDataException( $"BF4 glyph {i} data size {dataSize} exceeds available bytes {availableBytes}." );

			byte[] bitmapData = reader.ReadBytes( (int)dataSize );
			glyphs.Add( new BF4Glyph(
				offset,
				charCode,
				unknown0,
				unknown1,
				unknown2,
				width,
				height,
				offsetX,
				offsetY,
				advance,
				bitmapData ) );
		}

		Offsets = offsets;
		Glyphs = glyphs;
	}
}

public sealed record BF4Glyph(
	uint Offset,
	ushort CharacterCode,
	ushort Unknown0,
	uint Unknown1,
	uint Unknown2,
	ushort Width,
	ushort Height,
	byte OffsetX,
	byte OffsetY,
	ushort Advance,
	byte[] BitmapData );
