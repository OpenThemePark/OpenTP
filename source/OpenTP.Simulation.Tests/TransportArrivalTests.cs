using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class TransportArrivalTests
{
	[Theory]
	[InlineData( 35, 1 )]
	[InlineData( 36, 2 )]
	[InlineData( 60, 2 )]
	[InlineData( 61, 3 )]
	public void DispatchRereadsArrivalPhaseBeforePickingUpWaitingGuests( int count, int kind )
	{
		var arrival = new NativeArrival( new ArrivalSettings( 1, 150, 20, 6 ), 10000 );
		int phase = -1;
		int spawned = 0;
		var commands = new List<int>();
		void Tick( uint turn ) => arrival.Tick( turn, () => phase, () => turn >= 10604, () => count,
			() => spawned++, value =>
			{
				commands.Add( value );
				if ( value > 0 ) phase = 1;
			} );
		Tick( 10603 );
		Assert.Empty( commands );
		Tick( 10604 );
		Assert.Equal( [kind], commands );
		Assert.Equal( new NativeArrival.Snapshot( 10000, count, true ), arrival.Capture() );
		phase = 2;
		for ( int i = 1; i <= count; i++ )
		{
			Tick( 10604u + (uint)i );
			Assert.Equal( i, spawned );
			if ( i < count ) Assert.Single( commands );
		}
		// 004cf4de sees the new count immediately when the last visitor disembarks.
		Assert.Equal( [kind, 0], commands );
		Assert.Equal( 0, arrival.Aboard );
	}

	[Fact]
	public void UnloadingAndReturnObserveTheQueueAfterSpawning()
	{
		var arrival = new NativeArrival( new ArrivalSettings( 1, 150, 20, 6 ), 10000 );
		arrival.Board( 1 );
		bool waiting = true;
		var commands = new List<int>();
		void Tick( uint turn, int phase ) => arrival.Tick( turn, () => phase, () => waiting, () => 0,
			() => waiting = false, commands.Add );
		Tick( 10001, 2 );
		Assert.Empty( commands );
		Tick( 10002, 2 );
		Assert.Equal( new NativeArrival.Snapshot( 10002, 0, false ), arrival.Capture() );
		Assert.Equal( [0], commands );
		waiting = true;
		Tick( 10003, 4 );
		Assert.Single( commands );
		waiting = false;
		Tick( 10004, 4 );
		Assert.Equal( [0, 0], commands );
	}
}
