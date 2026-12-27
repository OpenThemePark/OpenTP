using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldLandEffectsTests
{
	// Native cases run by tools/native_world_clear.py, stopping after the balance write.
	[Theory]
	[InlineData(0,0,0,150,50,150)]
	[InlineData(29,0,0,150,50,150)]
	[InlineData(30,0,0,150,50,75)]
	[InlineData(0,1,0,150,50,75)]
	[InlineData(364,0,0,151,50,75)]
	[InlineData(365,0,0,150,50,45)]
	[InlineData(730,0,0,150,50,30)]
	[InlineData(1095,0,0,150,50,15)]
	[InlineData(1460,0,0,150,50,15)]
	[InlineData(0,0,1,150,50,150)]
	[InlineData(0,0,1,150,0,90)]
	[InlineData(30,0,2,150,50,97)]
	public void Refund_uses_base_cost_and_current_upgrade( int days, int count, int level, int cost, int initial, int expected )
	{
		int[][] rates = [[initial,30,20,10],[60,40,30,15],[65,45,35,20]];
		Assert.Equal( expected, WorldLandEffects.Refund( cost, days * 864_000_000_000L, count, rates[level], initial ) );
	}

	[Theory]
	[InlineData(0,0,true)]
	[InlineData(0x10,0,true)]
	[InlineData(0x20,0,true)]
	[InlineData(0x20,4,false)]
	[InlineData(0,4,true)]
	public void Path_lock_needs_a_link( int flags, int links, bool expected )
		=> Assert.Equal( expected, WorldLandEffects.CanRemovePath( (ushort)flags, (byte)links ) );
}
