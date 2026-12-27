using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldPathLinkTests
{
	// Native rows in native_world_path_links.py. The path pass walks the smaller
	// column first, even for a reverse selection. No second chance in the same pass.
	[Theory]
	[InlineData(65,65,66,true)]
	[InlineData(65,66,65,true)]
	[InlineData(66,65,66,false)]
	public void The_last_neighbour_can_disappear_during_the_clear( int marked, int from, int to, bool leftSurvives )
	{
		var paths = new HashSet<int> { 65, 66 };
		WorldLandClearing.Cell Read( int x, int y ) =>
			y == 35 && paths.Contains(x) ? new(1,0,(ushort)(x == marked ? 32 : 0)) : default;
		void Cut( int x, int y )
		{
			byte links = (byte)(paths.Contains(x+1) ? 4 : paths.Contains(x-1) ? 64 : 0);
			if ( WorldLandEffects.CanRemovePath( Read(x,y).Flags, links ) ) paths.Remove(x);
		}
		void Clear() => WorldLandClearing.Dispatch( new(new(from,35),new(to,35)), Read,
			(_,_) => Assert.Fail("path-only fixture"), Cut );
		Clear();
		Assert.Equal( leftSurvives, paths.Contains(65) );
		Assert.DoesNotContain( 66, paths );
		Clear();
		Assert.Empty( paths );
	}
}
