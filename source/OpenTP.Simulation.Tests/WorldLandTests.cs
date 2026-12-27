using OpenTP.Simulation.World;
using Xunit;
using static OpenTP.Simulation.World.WorldLand;

namespace OpenTP.Simulation.Tests;

public sealed class WorldLandTests
{
	// tp.exe 00531a50 and 00532303. The straight southern run of Jungle
	// at y=39 from native_world_land.py, on a map without other objects.
	private static Cell Read( int x, int y ) =>
		new( y>=39, y==39 && x is >=51 and <=79 && (x&1)==1 ? 0x44 : 0 );

	[Theory]
	[InlineData( 63,39,71,47,3600,true,3600,false )]
	[InlineData( 63,39,71,47,3599,false,3600,true )]
	[InlineData( 71,47,63,39,3600,true,3600,false )]
	[InlineData( 63,39,67,43,400,true,400,false )]
	[InlineData( 63,39,69,45,1600,true,1600,false )]
	[InlineData( 63,37,71,47,4800,true,4800,false )]
	[InlineData( 63,39,65,45,50000,false,0,false )]
	[InlineData( 63,41,71,47,50000,false,0,false )]
	[InlineData( 63,33,69,37,50000,false,0,false )]
	[InlineData( 51,17,55,21,50000,false,0,false )]
	[InlineData( 43,17,49,21,50000,false,0,false )]
	[InlineData( 63,39,91,67,50000,false,67600,true )]
	public void Jungle( int x, int y, int endX, int endY, int cash, bool ok, int price, bool insufficient )
	{
		var q = Evaluate( new(new(x,y),new(endX,endY)), new(51,17), new(43,17), Read, cash, 100 );
		Assert.Equal( new Quote(ok,price/100,price,insufficient), q );
	}

	[Fact]
	public void Two_obstacles_on_one_edge_block_the_transfer()
	{
		Cell Obstacles( int x, int y ) => Read(x,y) with { GroundType = x==63 ? y switch { 43=>7, 45=>30, _=>0 } : 0 };
		Assert.False( Evaluate(new(new(63,39),new(71,47)), new(51,17), new(43,17), Obstacles, 50000, 100).Accepted );
	}

	[Fact]
	public void Snap_takes_the_lower_even_offset_from_the_post()
	{
		Assert.Equal( new Point(49,15), Snap(new(50,16),new(51,17),128,128) );
		Assert.Equal( new Point(63,39), Snap(new(64,40),new(51,17),128,128) );
		Assert.Equal( new Point(1,125), Snap(new(-2,140),new(51,17),128,128) );
	}
}
