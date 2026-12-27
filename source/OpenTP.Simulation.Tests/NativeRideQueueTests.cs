using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

/// <summary>The places of Game.exe:005e0cb0, worked from its four direction cases.</summary>
public class NativeRideQueueTests
{
	// A queue going south from an entrance at (10,10): every tile looks north.
	private static NativeRideQueue South() => new(
		[new( 10, 11 ), new( 10, 12 )], new NativeCell( 10, 10 ), new NativeCell( 10, 13 ) );

	// 005e05c5 counts the entrance path itself. 005dfc90 rejects a full line.
	[Fact]
	public void SideshowFrontIsAQueueOfOneTile()
	{
		var front = new NativeCell( 46, 26 );
		var queue = new NativeRideQueue( [front], new NativeCell( 46, 27 ), front );
		Assert.Equal( 1, queue.Length );
		for ( int i = 1; i <= 4; ++i )
		{
			Assert.True( queue.HasRoom );
			queue.Add( i );
		}
		Assert.False( queue.HasRoom );
		queue.Remove( 1 );
		Assert.True( queue.HasRoom );
	}

	[Fact]
	public void FourPeopleStandOnATile()
	{
		var queue = South();
		for ( var person = 1; person <= 8; person++ )
		{
			Assert.True( queue.HasRoom );
			queue.Add( person );
		}

		Assert.False( queue.HasRoom );
		queue.Remove( 1 );
		Assert.Equal( 2, queue.People[0] );
		Assert.Equal( new NativeCell( 10, 12 ), queue.Back );
	}

	[Theory]
	[InlineData( 0, 10, 0x72, 11, 0 )]
	[InlineData( 1, 10, 0x72, 11, 63 )]
	[InlineData( 2, 10, 0x72, 11, 127 )]
	[InlineData( 3, 10, 0x72, 11, 191 )]
	[InlineData( 4, 10, 0x72, 12, 0 )]
	public void PlacesRunFromTheEntranceBackwards( int index, int tileX, int fineX, int tileY, int fineY )
	{
		var place = South().Place( index, 0 );

		Assert.Equal( (tileX << 8 | fineX) << 8, place.X );
		Assert.Equal( (tileY << 8 | fineY) << 8, place.Y );
	}

	[Fact]
	public void TheFourthPlaceTurnsWithTheTileBehind()
	{
		// North of the entrance is a tile going south, then the queue turns east.
		var queue = new NativeRideQueue( [new( 10, 11 ), new( 11, 11 )], new NativeCell( 10, 10 ), new NativeCell( 12, 11 ) );
		var place = queue.Place( 3, 0 );

		// The tile behind lies east, so it looks west: x is the distance, y the middle.
		Assert.Equal( (10 << 8 | 191) << 8, place.X );
		Assert.Equal( (11 << 8 | 0x72) << 8, place.Y );
	}
}
