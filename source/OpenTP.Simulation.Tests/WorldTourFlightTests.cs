using System.Buffers.Binary;
using System.Text.Json;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldTourFlightTests
{
	// tp.exe 0055d830, 0055d610. At touchdown the signed cursor
	// represents the same occupied seats in reverse dispatch order.
	[Theory]
	[InlineData( 1, 1 )]
	[InlineData( 1, -9 )]
	[InlineData( 2, 5 )]
	[InlineData( 3, -9 )]
	public void RestoreKeepsEveryBirdItsOwnSeatsAndTheSharedRandomStream( int birds, int cursor )
	{
		var saved = State( birds, cursor );
		var state = JsonSerializer.Deserialize<WorldTourFlight.Snapshot>( JsonSerializer.Serialize( saved ) )!;
		var table = new FlyingRideIslandTable();
		var host = new Host( table );
		var random = new FlyingRideMapRandomState( 42 );
		var flight = new WorldTourFlight( state.Registry, table, random, host );
		Assert.False( flight.ScriptDue( 8 ) );
		Assert.True( flight.ScriptDue( 9 ) );
		flight.Restore( state, (handle, _, _, _) => host.Created.Add( handle ) );
		Assert.Equal( Enumerable.Range( 1, birds ), host.Created );
		Assert.Equal( state.Image, flight.Capture().Image );
		Assert.Equal( (uint)42, random.State );
		Assert.Equal( birds * Math.Abs( cursor ), host.Seats.Count );
		for ( int i = 0; i < birds; ++i )
		for ( int n = 0; n < Math.Abs( cursor ); ++n )
			Assert.Equal( 1 + 9 * i + n, host.Seats[(i + 1, (i + n + 1) % 9 + 1)] );
		var rendered = new List<int>();
		flight.Draw( 31, true, (handle, _) => rendered.Add( handle ) );
		Assert.Equal( host.Created, rendered );
		Assert.Equal( state.Image, flight.Capture().Image );
		Assert.Throws<InvalidDataException>( () => flight.Restore( state, (_, _, _, _) => { } ) );
		flight.AfterScript( 40, 60 );
		Assert.Equal( 625, table[1]!.SpeedTiming );
		if ( cursor < 0 )
		{
			for ( int i = -cursor; i >= 1; --i ) Assert.Equal( i, FlyingRideTourCore.Pop( table, 1, host ) );
			Assert.Equal( 0, FlyingRideTourCore.Pop( table, 1, host ) );
			Assert.Equal( (birds - 1) * -cursor, WorldTourFlight.ValidatePassengers( flight.Capture() ).Count );
		}
		flight.Destroy();
		Assert.Null( table[1] );
		Assert.Empty( host.Seats );
	}

	[Fact]
	public void SavedWingClipMustIdentifyTheRightBirdAndItsCurrentAnimation()
	{
		var saved = State( 2, 1 );
		BinaryPrimitives.WriteInt32LittleEndian( saved.Image.AsSpan( 0x128 + 0xe4 ), 5 );
		Assert.True( WorldTourFlight.HasClip( saved, 2, 5 ) );
		Assert.False( WorldTourFlight.HasClip( saved, 1, 5 ) );
		Assert.False( WorldTourFlight.HasClip( saved, 3, 5 ) );
		Assert.False( WorldTourFlight.HasClip( saved, 2, 9 ) );
	}

	[Fact]
	public void OlderParkWithoutAFlightReceivesTheDispatcherIdBeforeItsFirstTick()
	{
		var table = new FlyingRideIslandTable();
		var flight = new WorldTourFlight( new( 1, 2520, 90 ), table, new( 42 ), new Host( table ) );
		flight.AssignSerialBeforeLaunch( 12 );
		var saved = flight.Capture();
		Assert.Null( saved.Image );
		Assert.Equal( 12, saved.Registry.Serial );
		Assert.Equal( 12, flight.Context.ReadInt32( 8 ) );
		Assert.Empty( WorldTourFlight.ValidatePassengers( saved ) );
		var active = new WorldTourFlight( new( 9, 2520, 90 ), table, new( 42 ), new Host( table ) );
		active.Restore( State( 1, 1 ), (_, _, _, _) => { } );
		Assert.Throws<InvalidOperationException>( () => active.AssignSerialBeforeLaunch( 12 ) );
	}

	[Theory]
	[InlineData( 0x138, 10 )] // The Science plane has a tenth seat.
	[InlineData( 0xe8, -10 )]
	[InlineData( 0xec, 0 )]
	[InlineData( 0xf0, 1 )]
	[InlineData( 0x48, 1 )]
	[InlineData( 0x11c + 0xe4, 1 )]
	[InlineData( 0x5c, 2 )]
	[InlineData( 4, 4 )]
	public void RejectsMismatchedFlightBeforeCreatingModels( int offset, int value )
	{
		var state = State( 2, 2 );
		BinaryPrimitives.WriteInt32LittleEndian( state.Image.AsSpan( offset ), value );
		Assert.Throws<InvalidDataException>( () => WorldTourFlight.ValidatePassengers( state ) );
	}

	private static WorldTourFlight.Snapshot State( int count, int cursor )
	{
		var bytes = new byte[FlyingRideIslandState.ImageSize];
		void Write( int p, int v ) => BinaryPrimitives.WriteInt32LittleEndian( bytes.AsSpan( p ), v );
		Write( 0, count ); Write( 4, count ); Write( 0xc, count );
		Write( 0x48, count * Math.Abs( cursor ) ); Write( 0x54, 9 ); Write( 0x58, 2520 );
		for ( int i = 0; i < count; ++i )
		{
			int p = i * 0xe4;
			Write( p + 0x5c, 1 ); Write( p + 0xdc, i == 0 ? 1 : 4 ); Write( p + 0xe8, cursor );
			Write( p + 0x11c, i + 1 ); Write( p + 0x134, i ); Write( p + 0x138, 9 );
			for ( int n = 0; n < Math.Abs( cursor ); ++n ) Write( p + 0xec + 4 * n, 9 * i + n + 1 );
		}
		return new( new( 9, 2520, 90 ), 42, 0, 1, bytes );
	}

	private sealed class Host( FlyingRideIslandTable table ) : FlyingRideTourScriptEnvironment( table )
	{
		public readonly List<int> Created = [];
		public readonly Dictionary<(int Handle, int Seat), int> Seats = [];
		public override int FindModelPart( int model, int category, int ordinal ) => ordinal;
		public override void RemoveModelPart( int model, int part ) => Assert.True( Seats.Remove( (model, part) ) );
		public override void AttachModelPart( int model, int part, int payload ) => Seats.Add( (model, part), payload );
		public override void FreeIslandImage( FlyingRideIslandState image ) { }
		public override void ReleaseModel( int handle ) { }
		public override FlyingRideNavigationMap Map => throw new NotSupportedException();
		public override int ResolveConstructionPart( int asset, int category, int ordinal ) => throw new NotSupportedException();
		public override FlyingRideTourPosition ReadConstructionPosition( int asset, int part ) => throw new NotSupportedException();
		public override int TruncateConstructionCoordinate( float value ) => throw new NotSupportedException();
		public override int ReadConstructionAngle( int asset ) => throw new NotSupportedException();
		public override FlyingRideIslandState AllocateIslandImage() => throw new NotSupportedException();
		public override int ReadSineTable( int index ) => throw new NotSupportedException();
		public override int SqrtTruncated( int squared ) => throw new NotSupportedException();
		public override int AtanScaledTruncated( int z, int x, uint scale ) => throw new NotSupportedException();
		public override int GetDistanceCost( int x, int z ) => throw new NotSupportedException();
		public override int ReadTerrainHeightTruncated( int x, int z ) => throw new NotSupportedException();
		public override int ResolveResource( int type, int selector ) => throw new NotSupportedException();
		public override int AdjustResource( int handle, int resource, int amount ) => throw new NotSupportedException();
		public override int MoveResource( int handle, int x, int y, int z ) => throw new NotSupportedException();
		public override int CreateController( int type, int x, int y, int z, int flags ) => throw new NotSupportedException();
		public override void PlayModeSound( int x, int y, int z ) => throw new NotSupportedException();
	}
}
