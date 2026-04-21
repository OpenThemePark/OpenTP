using System.Buffers.Binary;

namespace OpenTP;

public sealed class TerrainHeightField
{
	public const uint ExpectedMagic = 0x1cd15d46;
	private const int TerrainPointerOffset = 0x6c;
	private const int TerrainMinimumSize = 0x30;
	private const uint MinimumSupportedVersion = 0xdd;

	private readonly float[] _cornerHeights;
	private readonly uint[] _cellFlags;

	private TerrainHeightField(
		uint version,
		int terrainOffset,
		int heightDataOffset,
		int cellFlagsOffset,
		ushort totalCellCount,
		float originX,
		float originZ,
		float scaleX,
		float scaleZ,
		int width,
		int depth,
		float[] cornerHeights,
		uint[] cellFlags )
	{
		Version = version;
		TerrainOffset = terrainOffset;
		HeightDataOffset = heightDataOffset;
		CellFlagsOffset = cellFlagsOffset;
		TotalCellCount = totalCellCount;
		OriginX = originX;
		OriginZ = originZ;
		ScaleX = scaleX;
		ScaleZ = scaleZ;
		Width = width;
		Depth = depth;
		_cornerHeights = cornerHeights;
		_cellFlags = cellFlags;
	}

	public uint Version { get; }
	public int TerrainOffset { get; }
	public int HeightDataOffset { get; }
	public int CellFlagsOffset { get; }
	public ushort TotalCellCount { get; }
	public float OriginX { get; }
	public float OriginZ { get; }
	public float ScaleX { get; }
	public float ScaleZ { get; }
	public int Width { get; }
	public int Depth { get; }
	public int CornerWidth => Width + 1;
	public int CornerDepth => Depth + 1;
	public IReadOnlyList<float> CornerHeights => _cornerHeights;
	public IReadOnlyList<uint> CellFlags => _cellFlags;

	public static TerrainHeightField FromBytes( byte[] data )
	{
		ArgumentNullException.ThrowIfNull( data );
		return FromBytes( data.AsSpan() );
	}

	public static TerrainHeightField FromBytes( ReadOnlySpan<byte> data )
	{
		if ( data.Length < TerrainPointerOffset + sizeof( uint ) )
			throw new InvalidDataException( $"Terrain MD2 is truncated: {data.Length} byte(s)." );

		uint magic = ReadUInt32( data, 0 );
		if ( magic != ExpectedMagic )
			throw new InvalidDataException( $"Terrain MD2 magic mismatch: 0x{magic:X8}." );

		uint version = ReadUInt32( data, sizeof( uint ) );
		if ( version < MinimumSupportedVersion )
			throw new InvalidDataException( $"Terrain MD2 version 0x{version:X} is not supported." );

		int terrainOffset = checked( (int)ReadUInt32( data, TerrainPointerOffset ) );
		if ( terrainOffset <= 0 || terrainOffset + TerrainMinimumSize > data.Length )
			throw new InvalidDataException( $"Terrain object offset 0x{terrainOffset:X} is outside the file." );

		ushort totalCellCount = ReadUInt16( data, terrainOffset + 0x06 );
		float originX = ReadSingle( data, terrainOffset + 0x08 );
		float originZ = ReadSingle( data, terrainOffset + 0x0c );
		float scaleX = ReadSingle( data, terrainOffset + 0x10 );
		float scaleZ = ReadSingle( data, terrainOffset + 0x14 );
		int width = checked( (int)ReadUInt32( data, terrainOffset + 0x18 ) );
		int depth = checked( (int)ReadUInt32( data, terrainOffset + 0x1c ) );
		int heightDataOffset = checked( (int)ReadUInt32( data, terrainOffset + 0x28 ) );
		int cellFlagsOffset = checked( (int)ReadUInt32( data, terrainOffset + 0x2c ) );

		if ( width <= 0 || depth <= 0 )
			throw new InvalidDataException( $"Terrain grid has invalid dimensions {width}x{depth}." );
		if ( totalCellCount != width * depth )
			throw new InvalidDataException( $"Terrain cell count mismatch: header={totalCellCount}, grid={width * depth}." );

		long cornerCountLong = (long)( width + 1 ) * ( depth + 1 );
		long cellCountLong = (long)width * depth;
		long heightByteCount = cornerCountLong * sizeof( float );
		long flagByteCount = cellCountLong * sizeof( uint );
		if ( heightByteCount > int.MaxValue || flagByteCount > int.MaxValue )
			throw new InvalidDataException( "Terrain arrays are too large to allocate." );

		if ( heightDataOffset < 0 || heightDataOffset + heightByteCount > data.Length )
			throw new InvalidDataException( $"Height data at 0x{heightDataOffset:X} overruns the file." );
		if ( cellFlagsOffset < 0 || cellFlagsOffset + flagByteCount > data.Length )
			throw new InvalidDataException( $"Cell flags at 0x{cellFlagsOffset:X} overruns the file." );
		if ( cellFlagsOffset - heightDataOffset != heightByteCount )
			throw new InvalidDataException(
				$"Height/flag layout mismatch: delta=0x{cellFlagsOffset - heightDataOffset:X}, expected=0x{heightByteCount:X}." );

		var cornerHeights = new float[cornerCountLong];
		for ( int i = 0; i < cornerHeights.Length; i++ )
			cornerHeights[i] = ReadSingle( data, heightDataOffset + ( i * sizeof( float ) ) );

		var cellFlags = new uint[cellCountLong];
		for ( int i = 0; i < cellFlags.Length; i++ )
			cellFlags[i] = ReadUInt32( data, cellFlagsOffset + ( i * sizeof( uint ) ) );

		return new TerrainHeightField(
			version,
			terrainOffset,
			heightDataOffset,
			cellFlagsOffset,
			totalCellCount,
			originX,
			originZ,
			scaleX,
			scaleZ,
			width,
			depth,
			cornerHeights,
			cellFlags );
	}

	public float GetCornerHeight( int col, int row )
	{
		if ( (uint)col >= CornerWidth || (uint)row >= CornerDepth )
			throw new ArgumentOutOfRangeException( $"Corner ({col}, {row}) is outside the {CornerWidth}x{CornerDepth} grid." );

		return _cornerHeights[( row * CornerWidth ) + col];
	}

	public uint GetCellFlags( int col, int row )
	{
		if ( (uint)col >= Width || (uint)row >= Depth )
			throw new ArgumentOutOfRangeException( $"Cell ({col}, {row}) is outside the {Width}x{Depth} grid." );

		return _cellFlags[( row * Width ) + col];
	}

	public void GetTileCornerHeights( int col, int row, out float y00, out float y10, out float y01, out float y11 )
	{
		if ( (uint)col >= Width || (uint)row >= Depth )
			throw new ArgumentOutOfRangeException( $"Cell ({col}, {row}) is outside the {Width}x{Depth} grid." );

		int index = ( row * CornerWidth ) + col;
		y00 = _cornerHeights[index];
		y10 = _cornerHeights[index + 1];
		y01 = _cornerHeights[index + CornerWidth];
		y11 = _cornerHeights[index + CornerWidth + 1];
	}

	public float GetTileCenterHeight( int col, int row )
	{
		GetTileCornerHeights( col, row, out float y00, out float y10, out float y01, out float y11 );
		return ( y00 + y10 + y01 + y11 ) * 0.25f;
	}

	private static ushort ReadUInt16( ReadOnlySpan<byte> data, int offset )
	{
		EnsureReadable( data, offset, sizeof( ushort ) );
		return BinaryPrimitives.ReadUInt16LittleEndian( data.Slice( offset, sizeof( ushort ) ) );
	}

	private static uint ReadUInt32( ReadOnlySpan<byte> data, int offset )
	{
		EnsureReadable( data, offset, sizeof( uint ) );
		return BinaryPrimitives.ReadUInt32LittleEndian( data.Slice( offset, sizeof( uint ) ) );
	}

	private static float ReadSingle( ReadOnlySpan<byte> data, int offset )
	{
		EnsureReadable( data, offset, sizeof( float ) );
		return BitConverter.Int32BitsToSingle( BinaryPrimitives.ReadInt32LittleEndian( data.Slice( offset, sizeof( float ) ) ) );
	}

	private static void EnsureReadable( ReadOnlySpan<byte> data, int offset, int size )
	{
		if ( offset < 0 || size < 0 || offset + size > data.Length )
			throw new InvalidDataException( $"Attempted to read {size} byte(s) at 0x{offset:X}, beyond the end of the file." );
	}
}
