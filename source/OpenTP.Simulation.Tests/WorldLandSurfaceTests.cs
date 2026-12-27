using OpenTP.Simulation.World;
using OpenTP.Simulation.Missions;
using Xunit;
using static OpenTP.Simulation.World.WorldLand;

namespace OpenTP.Simulation.Tests;

public sealed class WorldLandSurfaceTests
{
	private static byte[] Map()
	{
		byte[] map = new byte[0x48 + 128 * 128];
		"MAP "u8.CopyTo( map.AsSpan( 0x24 ) );
		map[0x2c] = map[0x30] = 128;
		return map;
	}

	[Fact]
	public void WorldSecurityExcludesBlockedGroundEvenWhenMapBitOneIsSet()
	{
		// 00536490 -> 004cd720. Attributes 1, 17 and 3 occur on the
		// inaccessible Jungle forecourt and walls. An open 1 still counts.
		var map = Map();
		map[0x48] = 8;
		map[0x48 + 128] = 1;
		map[0x48 + 256] = 1;
		map[0x48 + 384] = 17;
		map[0x48 + 512] = 3;
		map[0x48 + 640] = 144;
		uint[] flags = [0, 0, 1, 1, 1, 1, 0];
		var ground = new WorldLandSurface( map, 0, 0, 7, 1, flags );
		var security = new ParkSecurity();
		var camera = new WorldSecurityEffect( 5, 20 );
		camera.Apply( security, new( 0, 0 ) );
		Assert.Equal( new SecurityCoverage( 3, 0, 2 ), ground.MeasureSecurity( security ) );
		Assert.Equal( 66, ground.MeasureSecurity( security ).EffectPercent );
		camera.Apply( security, new( 6, 0 ) );
		Assert.Equal( 100, ground.MeasureSecurity( security ).EffectPercent );
	}

	// All input classes found in the four original WADs, from native_world_land_surface.py.
	[Theory]
	[InlineData(0,0,0)]
	[InlineData(1,0,0)]
	[InlineData(8,0,1)]
	[InlineData(16,0,0)]
	[InlineData(1,1,7)]
	[InlineData(17,1,7)]
	[InlineData(3,1,2)]
	[InlineData(128,1,30)]
	[InlineData(144,1,30)]
	[InlineData(148,1,30)]
	public void Map_is_transposed_and_height_flags_are_row_major( int attr, int bit, int expected )
	{
		var map = Map();
		map[0x48 + 59 * 128 + 35] = (byte)attr;
		uint[] flags = new uint[96 * 85];
		flags[35 * 96 + 59] = (uint)bit;
		var surface = new WorldLandSurface( map, 0, 0, 96, 85, flags );
		Assert.Equal( expected, surface.GroundType( 59, 35 ) );
		Assert.Equal( 0, surface.GroundType( 35, 59 ) );
		Assert.Equal( 7, surface.GroundType( 96, 0 ) );
		Assert.Equal( 7, surface.GroundType( 0, 85 ) );
	}

	[Theory]
	[InlineData(59,33,65,41,false,0)]
	[InlineData(59,39,67,47,false,0)]
	[InlineData(61,39,67,47,true,2400)]
	[InlineData(63,39,71,47,true,3600)]
	public void Jungle_wall_rejects_a_run_of_blocked_posts( int x, int y, int endX, int endY, bool ok, int price )
	{
		var map = Map();
		uint[] flags = new uint[96 * 85];
		for ( int row = 35; row <= 47; row++ )
		{
			map[0x48 + 59 * 128 + row] = 1;
			flags[row * 96 + 59] = 1;
		}
		var ground = new WorldLandSurface( map, 0, 0, 96, 85, flags );
		Cell Read( int col, int row ) => new( row >= 39,
			row == 39 && col is >= 51 and <= 79 && (col & 1) == 1 ? 0x44 : 0, ground.GroundType( col, row ) );
		var quote = Evaluate( new( new(x,y), new(endX,endY) ), new(51,17), new(43,17), Read, 50000, 100 );
		Assert.Equal( ok, quote.Accepted );
		Assert.Equal( price, quote.Cost );
	}
}
