using OpenTP.Simulation.World;
using Xunit;
using static OpenTP.Simulation.World.WorldLandClearing;

namespace OpenTP.Simulation.Tests;

public sealed class WorldLandClearingTests
{
	// tp.exe 0052bdd0, calls intercepted in native_world_land.py.
	[Theory]
	[InlineData(0,0,"")]
	[InlineData(1,0,"path")]
	[InlineData(1,16,"path")]
	[InlineData(2,0,"")]
	[InlineData(3,0,"")]
	[InlineData(4,0,"object")]
	[InlineData(4,16,"")]
	[InlineData(4,64,"object")]
	[InlineData(5,0,"")]
	[InlineData(7,0,"")]
	[InlineData(9,0,"object")]
	[InlineData(10,0,"object")]
	[InlineData(25,0,"")]
	public void Dispatch_by_type( int type, int flags, string expected )
	{
		string result="";
		Dispatch(new(new(65,35),new(65,35)),
			(x,y)=>x==65 && y==35 ? new Cell(type,9,(ushort)flags) : default,
			(x,y)=>result+="object", (x,y)=>result+="path");
		Assert.Equal(expected,result);
	}

	[Theory]
	[InlineData(66,35,4,9,0,false)]
	[InlineData(66,35,4,10,0,true)]
	[InlineData(66,35,1,10,16,false)]
	[InlineData(66,36,1,10,16,true)]
	[InlineData(64,35,4,9,0,false)]
	[InlineData(65,36,4,9,0,false)]
	[InlineData(65,34,4,9,0,false)]
	public void Cardinal_neighbours( int col, int row, int type, int id, int flags, bool expected )
	{
		Cell Read(int x,int y) => (x,y)==(65,35) ? new(4,9)
			: (x,y)==(col,row) ? new(type,(ushort)id,(ushort)flags) : default;
		bool called=false;
		Dispatch(new(new(65,35),new(65,35)),Read,(x,y)=>called=true,(x,y)=>Assert.Fail("outside path"));
		Assert.Equal(expected,called);
	}

	[Fact]
	public void Demolition_is_live_and_precedes_path_removal()
	{
		var map=new Dictionary<(int,int),Cell> { [(65,35)]=new(1),[(66,35)]=new(4,9),[(67,35)]=new(9,9) };
		var calls=new List<string>();
		Dispatch(new(new(67,35),new(65,35)),(x,y)=>map.GetValueOrDefault((x,y)),
			(x,y)=>{calls.Add($"object {x}");map.Remove((66,35));map.Remove((67,35));},
			(x,y)=>calls.Add($"path {x}"));
		Assert.Equal(new[]{"object 66","path 65"},calls);
	}
}
