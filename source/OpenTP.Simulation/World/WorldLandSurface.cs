using System.Buffers.Binary;
using OpenTP.Simulation.Missions;

namespace OpenTP.Simulation.World;

/// <summary>Initial ground under a World fence, tp.exe 004d8cf0, 00536490 and 00450420.</summary>
public sealed class WorldLandSurface
{
	private readonly ParkAwardTile[] _ground = new ParkAwardTile[128 * 128];

	/// <summary>004d8d6f reads the MAP payload at 0x2c + 0x1c, transposed.
	/// Use the original map so later construction and restored paths cannot change its attributes.</summary>
	public WorldLandSurface( ReadOnlySpan<byte> map, int xStart, int yStart,
		int width, int depth, IReadOnlyList<uint> flags )
	{
		if ( map.Length < 0x48 + 128 * 128 || !map.Slice( 0x24, 4 ).SequenceEqual( "MAP "u8 ) ||
			BinaryPrimitives.ReadInt32LittleEndian( map[0x2c..] ) != 128 ||
			BinaryPrimitives.ReadInt32LittleEndian( map[0x30..] ) != 128 )
			throw new InvalidDataException( "World requires a 128 x 128 MAP chunk." );
		if ( width is < 1 or > 128 || depth is < 1 or > 128 || flags.Count != width * depth )
			throw new InvalidDataException( "Invalid World terrain dimensions." );

		for ( int y = 0; y < 128; y++ )
		for ( int x = 0; x < 128; x++ )
		{
			int col = x + xStart, row = y + yStart;
			int attribute = (uint)col < 128 && (uint)row < 128 ? map[0x48 + col * 128 + row] : 0;
			bool blocked = x >= width || y >= depth || (flags[y * width + x] & 1) != 0;
			// 0053658a: map bit 2 wins over 0x80 on blocked terrain. At
			// 00536548 an ordinary open cell ends up empty, even with map bit 1.
			_ground[y * 128 + x] = new( (byte)(blocked
				? (attribute & 2) != 0 ? 2 : (attribute & 0x80) != 0 ? 30 : 7
				: (attribute & 8) != 0 ? 1 : 0) );
		}
	}

	public int GroundType( int x, int y )
		=> (uint)x < 128 && (uint)y < 128 ? _ground[y * 128 + x].Type : 7;

	// tp.exe 004cd768..004cd7ae skips only 2, 7 and 30. The location
	// of the park fence does not limit the survey. Paths and buildings
	// on buildable ground retain that ground's eligibility.
	public SecurityCoverage MeasureSecurity( ParkSecurity field ) => field.Measure( _ground );
}
