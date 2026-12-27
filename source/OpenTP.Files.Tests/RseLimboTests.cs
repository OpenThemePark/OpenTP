using System.Text.Json;
using static OpenTP.Files.Tests.RseTestData;

namespace OpenTP.Files.Tests;

public sealed class RseLimboTests
{
	// Original 006a73a0 trace "slots" in tools/rse_limbo_x86_probe.py.
	[Fact]
	public void FirstExpiredSlotWinsAndLiteralDestinationsHaveDifferentEffects()
	{
		var file = BuildFile( [
			Opcode( RseOpcode.LIMBOSPACE ), 0,
			Opcode( RseOpcode.LIMBO ), Variable( 0 ), Variable( 1 ),
			Opcode( RseOpcode.LIMBO ), 42, 1,
			Opcode( RseOpcode.LIMBO ), 93, 1,
			Opcode( RseOpcode.INLIMBO ), Variable( 2 ),
			Opcode( RseOpcode.LIMBOSPACE ), 0,
			Opcode( RseOpcode.UNLIMBO ), Variable( 2 ),
			Opcode( RseOpcode.UNLIMBO ), Variable( 2 ),
			Opcode( RseOpcode.FORCEUNLIMBO ), 0,
			Opcode( RseOpcode.LIMBO ), 53, 5,
			Opcode( RseOpcode.FORCEUNLIMBO ), Variable( 2 ),
			Opcode( RseOpcode.INLIMBO ), 0,
			Opcode( RseOpcode.LIMBOSPACE ), Variable( 2 ),
			Opcode( RseOpcode.UNLIMBO ), 0,
			Opcode( RseOpcode.FORCEUNLIMBO ), Variable( 2 ),
		], variableCount: 3, limboSize: 2 );
		int now = 0, reads = 0;
		int Clock() { reads++; return now; }
		var machine = new RseMachine( file );
		machine.BindParkClock( Clock );
		machine.SetVar( 0, 31 );
		machine.SetVar( 1, 5 );

		void Step( int? clock, int result, int count, int output )
		{
			reads = 0;
			now = clock ?? 0;
			machine.Advance( 0, 1 );
			var s = machine.Capture();
			Assert.Equal( (clock.HasValue ? 1 : 0, result, count, output),
				(reads, s.ConditionResult, s.Limbo?.Count ?? 0, machine.GetVar( 2 )) );
			Assert.Equal( (result == 0, result < 0), (s.Zero, s.Sign) );
		}

		Step( null, 2, 0, 0 );
		Step( 91000, 1, 1, 0 );
		Step( 91000, 1, 2, 0 );
		Step( null, 0, 2, 0 ); // full, no clock read
		Step( null, 2, 2, 2 );
		Step( null, 0, 2, 2 );
		Step( 92000, 0, 2, 0 );
		Step( 92001, 42, 1, 42 );
		Step( null, 42, 1, 42 ); // literal FORCE leaves +48 intact
		Step( 92001, 1, 2, 42 );
		Step( null, 31, 1, 31 );
		var saved = machine.Capture();
		Assert.Equal( new RseMachine.LimboSlot( 0, 96000 ), saved.Limbo!.Slots[0] );
		Assert.Equal( new RseMachine.LimboSlot( 53, 97001 ), saved.Limbo.Slots[1] );
		machine = new RseMachine( file );
		machine.BindParkClock( Clock );
		machine.Restore( RoundTrip( saved ) );
		Step( null, 1, 1, 31 );
		Step( null, 1, 1, 1 );
		Step( 97002, 53, 0, 1 ); // literal UNLIMBO pops without writing
		Step( null, 0, 0, 0 );
		Assert.Null( machine.Capture().Limbo );
	}

	[Fact]
	public void SignedComparisonAndWordExtensionMatchTheOriginalEvenAtClockWrap()
	{
		var machine = new RseMachine( BuildFile( [
			Opcode( RseOpcode.LIMBO ), 0xffff, 1,
			Opcode( RseOpcode.UNLIMBO ), Variable( 2 ),
			Opcode( RseOpcode.LIMBO ), 77, 0x4100ffff,
			Opcode( RseOpcode.UNLIMBO ), Variable( 2 ),
		], variableCount: 3, limboSize: 2 ) );
		int now = 0x7ffffff0;
		machine.BindParkClock( () => now );
		machine.Advance( 0, 1 );
		Assert.Equal( new RseMachine.LimboSlot( -1, -2147482664 ), machine.Capture().Limbo!.Slots[0] );
		machine.Advance( 0, 1 );
		Assert.Equal( -1, machine.GetVar( 2 ) );
		now = 9000;
		machine.Advance( 0, 1 );
		Assert.Equal( 8000, machine.Capture().Limbo!.Slots[0].Deadline );
		machine.Advance( 0, 1 );
		Assert.Equal( 77, machine.GetVar( 2 ) );
	}

	[Fact]
	public void NativeCountIsIndependentOfSlotOccupancyAndOldCheckpointsClearIt()
	{
		var machine = new RseMachine( BuildFile( [
			Opcode( RseOpcode.LIMBO ), 0, 1,
			Opcode( RseOpcode.LIMBO ), 7, 0,
			Opcode( RseOpcode.INLIMBO ), Variable( 2 ),
			Opcode( RseOpcode.LIMBOSPACE ), Variable( 2 ),
			Opcode( RseOpcode.UNLIMBO ), Variable( 2 ),
			Opcode( RseOpcode.FORCEUNLIMBO ), Variable( 2 ),
		], variableCount: 3, limboSize: 1 ) );
		int now = 1000;
		machine.BindParkClock( () => now );
		var legacy = JsonSerializer.Serialize( machine.Capture() );
		Assert.DoesNotContain( "\"Limbo\"", legacy );
		machine.Advance( 0, 2 );
		var saved = RoundTrip( machine.Capture() );
		machine.Restore( saved );
		Assert.Throws<InvalidDataException>( () => machine.Restore( saved with { Limbo = new( 2, [] ) } ) );
		Assert.Throws<InvalidDataException>( () => machine.Restore( saved with { Limbo = new( 0, [new( 7, 1000 )] ) } ) );
		machine.Advance( 0, 1 );
		Assert.Equal( 2, machine.GetVar( 2 ) );
		machine.Advance( 0, 1 );
		Assert.Equal( -1, machine.GetVar( 2 ) );
		now++;
		machine.Advance( 0, 1 );
		Assert.Equal( 7, machine.GetVar( 2 ) );
		machine.Advance( 0, 1 );
		Assert.Equal( 0, machine.GetVar( 2 ) );
		Assert.Equal( 1, machine.Capture().Limbo!.Count );
		machine.Restore( JsonSerializer.Deserialize<RseMachine.Snapshot>( legacy )! );
		Assert.Equal( legacy, JsonSerializer.Serialize( machine.Capture() ) );
	}

	[Fact]
	public void WaterPhotoScriptHoldsTenVisitorsUntilAfterFiveParkSecondsAndDrainsAtClose()
	{
		var root = new DirectoryInfo( Directory.GetCurrentDirectory() );
		while ( root != null && !Directory.Exists( Path.Combine( root.FullName, "OGData" ) ) ) root = root.Parent;
		if ( root == null ) return;
		var archive = new WadArchive( Path.Combine( root.FullName, "OGData", "Data", "levels", "water", "upgrades", "fotobth.wad" ) );
		var file = new RseFile( new MemoryStream( archive.GetFile( "fotobth.RSE" ).GetData() ) );
		Assert.Equal( 10, file.LimboSize );
		int now = 91000;
		var machine = new RseMachine( file );
		machine.BindParkClock( () => now );
		for ( int i = 1; i <= 11; i++ )
		{
			machine.SetVar( "VAR_LETMEON", i );
			machine.Advance( 0, 128 );
		}
		Assert.Equal( 10, machine.GetVar( "VAR_ONRIDE" ) );
		Assert.Equal( 11, machine.GetVar( "VAR_LETMEON" ) );
		var copy = new RseMachine( file );
		copy.BindParkClock( () => now );
		copy.Restore( RoundTrip( machine.Capture() ) );
		now += 5000;
		copy.Advance( 90, 128 ); // park time governs, even with 90 s of standalone VM time
		Assert.Equal( 0, copy.GetVar( "VAR_LETMEOFF" ) );
		now++;
		copy.Advance( 0, 128 );
		Assert.Equal( 1, copy.GetVar( "VAR_LETMEOFF" ) );
		Assert.Equal( 0, copy.GetVar( "VAR_LETMEON" ) );
		Assert.Equal( 10, copy.GetVar( "VAR_ONRIDE" ) );
		copy.SetVar( "VAR_RIDECLOSED", 1 );
		copy.Advance( 0, 128 );
		Assert.Equal( 1, copy.GetVar( "VAR_LETMEOFF" ) ); // the exit still awaits acknowledgement
		foreach ( int id in new[] { 11, 2, 3, 4, 5, 6, 7, 8, 9, 10, 0 } )
		{
			copy.SetVar( "VAR_LETMEOFF", 0 );
			copy.Advance( 0, 128 );
			Assert.Equal( id, copy.GetVar( "VAR_LETMEOFF" ) );
		}
		Assert.Equal( 0, copy.GetVar( "VAR_ONRIDE" ) );
		Assert.Null( copy.Capture().Limbo );
	}

	private static RseMachine.Snapshot RoundTrip( RseMachine.Snapshot state )
		=> JsonSerializer.Deserialize<RseMachine.Snapshot>( JsonSerializer.Serialize( state ) )!;
}
