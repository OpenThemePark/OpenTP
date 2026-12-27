using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Runtime;

/// <summary>Relocated terrain view used by 006b4df0 and 004a8760. Only
/// registered HMP cells override the ten-unit base.MD2 corner samples.
/// Addresses in private ranges are relative handles, never native pointers.</summary>
public sealed class ScienceTourTerrain : IFlyingRideTerrainMemory, IFlyingRideTerrainServices
{
	private const uint MapAddress = 0x02000000;
	private const uint Cells = MapAddress + 0x120438;
	private const uint Islands = 0x03000000;
	private const uint Images = 0x10000000;
	private const uint ImageStride = 0x10000;
	private const int CellCount = 128 * 128 + 1;
	private const int Object = 0x100, Definition = 0x140, Wrapper = 0x200;
	private const int Descriptor = 0x300, Record = 0x400, Grid = 0x500, Pixels = 0x600;
	private readonly ushort[] _objects = new ushort[CellCount];
	private readonly ushort[] _surfaces = new ushort[CellCount];
	private readonly Dictionary<int, byte[]> _images = [];
	private readonly FlyingRideIslandTable _table;
	private readonly FlyingRideBaseGround _ground;
	private const int Inset = 0x2904;
	public static FlyingRideNavigationMap Bounds => new( Inset, 96 * 3000 - Inset, Inset, 85 * 3000 - Inset, 96, 85 );
	public FlyingRideNavigationMap Map { get; private set; }

	public ScienceTourTerrain( FlyingRideIslandTable table, TerrainHeightField field )
	{
		ArgumentNullException.ThrowIfNull( table );
		ArgumentNullException.ThrowIfNull( field );
		if ( field.Width != 96 || field.Depth != 85 )
			throw new InvalidDataException( "Expected the Inc Science terrain." );
		_table = table;
		_ground = new FlyingRideBaseGround( field );
		// 004b053b..004b058c copies Science Standard.sam MapInfo (0,0,96,85).
		// 006a5179 calls 006b2550 to inset the navigable rectangle by 3.5 tiles.
		Map = Bounds;
	}

	// World uses the same terrain memory interface, with live bounds
	// supplied by the fence walk instead of Science's fixed site.
	internal ScienceTourTerrain( FlyingRideIslandTable table, TerrainHeightField field, FlyingRideNavigationMap bounds )
	{
		_table = table;
		_ground = new FlyingRideBaseGround( field );
		Map = bounds;
	}

	internal void SetWorldBounds( FlyingRideNavigationMap bounds ) => Map = bounds;

	internal void BindWorldStation( FlyingRideTerrainSource source, int x, int z, float elevation )
	{
		// All nine samples of Jungle tourride.hmp are 0x6b. Quarter
		// turns of this square preserve both the grid and its samples.
		if ( source.Width != 3 || source.Depth != 3 || source.Samples.Span.IndexOfAnyExcept( (byte)0x6b ) >= 0 )
			throw new InvalidDataException( "Unexpected Jurassic Tours height map." );
		Bind( source, x, z, elevation, _objects );
	}

	// 00666d20 and 004a87f6. This is the resolved object layer and not a
	// direct surface. The shipped station's lower corner is (78,23) on the
	// native map, independently of its 0x800/99 construction marker.
	public void BindStation( FlyingRideTerrainSource source, int x, int z, float elevation )
	{
		ArgumentNullException.ThrowIfNull( source );
		if ( source.Width != 5 || source.Depth != 7 )
			throw new InvalidDataException( "Unexpected Science TourRide height map." );
		Bind( source, x, z, elevation, _objects );
	}

	/// <summary>Register an axis-aligned direct HMP owner. Direct ownership
	/// wins over the object layer. Supply the actual lowest occupied cell.</summary>
	public void BindSurface( FlyingRideTerrainSource source, int x, int z, float elevation )
		=> Bind( source, x, z, elevation, _surfaces );

	private void Bind( FlyingRideTerrainSource source, int x, int z, float elevation, ushort[] layer )
	{
		ArgumentNullException.ThrowIfNull( source );
		if ( source.Width <= 0 || source.Depth <= 0 || x < 0 || z < 0 ||
			x > Map.CellCountX - source.Width || z > Map.CellCountZ - source.Depth ||
			!float.IsFinite( elevation ) || source.Samples.Length != source.Width * source.Depth )
			throw new InvalidDataException( "Invalid Science HMP bounds." );

		// 128-wide object and surface maps have a separate slot zero.
		for ( int i = z; i < z + source.Depth; i++ )
		for ( int j = x; j < x + source.Width; j++ )
			if ( layer[1 + i * 128 + j] != 0 ) throw new InvalidDataException( "Overlapping Science HMP owners." );

		ushort slot = checked((ushort)(_images.Count + 1));
		uint owner = Images + ImageStride * slot;
		byte[] image = new byte[Pixels + source.Samples.Length];
		void Word( int at, uint n ) => BinaryPrimitives.WriteUInt32LittleEndian( image.AsSpan( at ), n );
		// Compact local slot IDs preserve pointer equality across the object,
		// owner and descriptor lookups. The object has its own origin in tiles.
		image[Object + 2] = 3;
		image[Object + 5] = (byte)x;
		image[Object + 7] = (byte)z;
		Word( Object + 0x28, slot );
		Word( 8, owner + Wrapper );
		Word( 0xcc, owner + Grid );
		Word( Wrapper + 4, owner + Descriptor );
		Word( Descriptor + 0x78, owner + Record );
		Word( Record + 0x40, BitConverter.SingleToUInt32Bits( x * 10 ) );
		Word( Record + 0x44, BitConverter.SingleToUInt32Bits( elevation ) );
		Word( Record + 0x48, BitConverter.SingleToUInt32Bits( z * 10 ) );
		Word( Grid + 8, (uint)source.Width | ((uint)source.Depth << 16) );
		Word( Grid + 0x10, owner + Pixels );
		source.Samples.Span.CopyTo( image.AsSpan( Pixels ) );
		_images.Add( slot, image );
		for ( int i = z; i < z + source.Depth; i++ )
		for ( int j = x; j < x + source.Width; j++ )
			layer[1 + i * 128 + j] = slot;
	}

	public void ClearOwners()
	{
		Array.Clear( _objects );
		Array.Clear( _surfaces );
		_images.Clear();
	}

	public ushort ReadCellObjectId( int cellX, int cellZ )
		=> (uint)cellX < 128 && (uint)cellZ < 128 ? _objects[1 + 128 * cellZ + cellX] : (ushort)0;

	// Only the special station is bound through the object layer. Its SAM
	// MapOffsetX and MapOffsetY are both zero. The definition fields at
	// +34 and +38 therefore select the same origin as the instance matrix.
	public bool HasOriginOverride( uint objectAddress ) => true;
	public uint ReadObjectDefinition( uint objectAddress ) => objectAddress - Object + Definition;
	public int ReadFallbackHeightTruncated( float x, float z ) => _ground.ReadFallbackHeightTruncated( x, z );
	public void MissingTrackMesh() => throw new InvalidDataException( "Unbound Science track surface." );

	public byte ReadByte( uint address )
	{
		if ( address >= Images )
		{
			uint relative = address - Images;
			if ( _images.TryGetValue( (int)(relative / ImageStride), out var image ) &&
				relative % ImageStride < image.Length ) return image[relative % ImageStride];
			throw new InvalidDataException( "Unbound Science HMP read." );
		}
		if ( address >= Islands && address < Islands + 100 * 0x1000 )
		{
			uint relative = address - Islands;
			var island = _table[(int)(relative / 0x1000)] ?? throw new InvalidDataException( "Missing flight." );
			return island.Image[(int)(relative % 0x1000)];
		}
		uint word = address & ~3u;
		uint value;
		if ( word >= 0xb8ec28 && word < 0xb8edb4 )
		{
			int id = (int)((word - 0xb8ec24) / 4);
			value = _table[id] == null ? 0 : Islands + (uint)id * 0x1000;
		}
		else if ( word >= Cells && word < Cells + CellCount * 40 )
		{
			uint entry = word - Cells;
			value = entry % 40 == 4 ? _surfaces[entry / 40] : 0u;
		}
		else value = word switch
		{
			0x9d94b4 => (uint)Map.MaxX, 0x9d94bc => (uint)Map.MaxZ,
			0x9d94b8 => (uint)Map.MinX, 0x9d94c0 => (uint)Map.MinZ,
			0xa2abe4 => (uint)Map.CellCountX, 0xa2ac44 => (uint)Map.CellCountZ,
			0xaa1484 => MapAddress,
			// Binary32 constants read by the original Science terrain code.
			0x93a238 => 0x41200000, 0x93afc8 => 0xbdcccccd,
			0x93aa74 => 0x3dcccccd, 0x93afc4 => 0x3ec8c8c9,
			>= 0xa327a8 and < 0xa327a4 + CellCount * 8 => Images + (word - 0xa327a4) / 4 * ImageStride,
			>= 0xaa18c4 and < 0xaa18b0 + CellCount * 40 when (word - 0xaa18b0) % 20 == 0 =>
				Images + (word - 0xaa18b0) / 20 * ImageStride + Object,
			_ => throw new InvalidDataException( $"Unmapped Science terrain address {address:x8}." )
		};
		return unchecked((byte)(value >> (int)(8 * (address & 3))));
	}
}
