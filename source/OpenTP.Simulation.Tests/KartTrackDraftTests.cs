using OpenTP.Simulation.Rides;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class KartTrackDraftTests
{
	[Theory]
	[InlineData( -4, 16, 64 )]
	[InlineData( -5, 35, 59 )]
	public void UncommittedStrokesReproduceTheFlatCircuitAndCanBeReopened( int type, int x, int y )
	{
		var station = NativeKartTrack.Locate( new( (byte)x, (byte)y ), 0 )!;
		var draft = new KartTrackDraft( station, type );
		NativeCell At( int a, int b ) => new( (byte)(x+a), (byte)(y+b+1) );
		Assert.Equal( At( -2, 0 ), draft.Snap( x-1, y+2 ) );
		Assert.False( draft.Extend( At( 2, 4 ), _ => true ) );
		Assert.False( draft.Extend( At( 10, 0 ), tile => tile != At( 6, 0 ) ) );
		Assert.False( draft.Extend( At( 10, 2 ), _ => true ) );
		Assert.Equal( 2, draft.Path.Count );
		foreach ( var cell in new[] { At( 10, 0 ), At( 10, 12 ), At( -6, 12 ), At( -6, 0 ) } )
			Assert.True( draft.Extend( cell, _ => true ) );
		Assert.Null( draft.Circuit );
		Assert.False( draft.Extend( station.First, _ => true ) );
		Assert.True( draft.Extend( station.Return, _ => true ) );
		Assert.Equal( 28, draft.Circuit!.Sections.Count );
		Assert.Equal( draft.Path, draft.Circuit.Sections.Select( s => s.Tile ) );
		Assert.False( draft.Extend( At( -2, 4 ), _ => true ) );
		draft.Undo();
		Assert.Null( draft.Circuit );
		Assert.True( draft.Extend( station.Return, _ => true ) );
		for ( int i = 0; i < 30; i++ ) draft.Undo();
		Assert.Equal( new[] { station.First, station.Second }, draft.Path );
	}
}
