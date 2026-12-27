using System.Text.Json;
using OpenTP.Simulation.Animation;
using Xunit;

namespace OpenTP.Files.Tests;

public sealed class CarpetScriptTests
{
	// Inc 006a7eee -> 004df610, WAITANIM at word 92. Missing slot 2,
	// idle channel or carpetl.MD2 active, with a 100-tick loading section.
	// Initial clock 10000. Polling at deadline - 1 retains PC 92, at equality PC 95.
	[Theory]
	[InlineData( 60, 10636, 13666, 12720, 10908 )]
	[InlineData( 80, 10538, 13102, 12302, 10768 )]
	[InlineData( 100, 10466, 12688, 11995, 10666 )]
	public void MissingIdleSectionIncludesRemainderOfLoadingLoop( int speed, int idle, int start, int middle, int tail )
	{
		Assert.Equal( (uint)idle, NativeRideChannel.MissingSectionDeadline( 10000, speed, 0, 0 ) );
		Assert.Equal( (uint)start, NativeRideChannel.MissingSectionDeadline( 10000, speed, 100, 0 ) );
		Assert.Equal( (uint)middle, NativeRideChannel.MissingSectionDeadline( 10000, speed, 100, 31.2f ) );
		Assert.Equal( (uint)tail, NativeRideChannel.MissingSectionDeadline( 10000, speed, 100, 91 ) );
		Assert.Equal( (uint)idle, NativeRideChannel.MissingSectionDeadline( 10000, speed, 100, 100 ) );
	}

	// Exercise the real program with the x86 loading-loop sample above.
	// Other clips complete immediately here. The UI replay covers the live host.
	private sealed class Host : IRseRuntimeHost
	{
		public uint Now;
		public uint? Deadline;
		public bool Loading;
		public bool IsAnimationBusy => Deadline is uint end && Now < end;
		public void FlushAnimation( int id, int channel ) { }
		public void LoopAnimation( int id, int section, int channel ) => Loading = id == 3;
		public void TriggerAnimation( int id, int segment, int direction, int channel ) { }
		public void EmitEvent( int eventType, int param, int value, bool extended ) { }
		public void RequestWaitAnimation( int id, int section, int channel )
		{
			if ( id != 2 ) return;
			Assert.True( Loading );
			Assert.Equal( (0, -1), (section, channel) );
			Deadline = NativeRideChannel.MissingSectionDeadline( Now, 60, 100, 31.2f );
			Loading = false;
		}
	}

	[Fact]
	public void EmptyCarpetReopensAfterRestoringItsWaitAndReturnsNextPassenger()
	{
		var install = Environment.GetEnvironmentVariable( "OPENTPI_INC" );
		if ( string.IsNullOrEmpty( install ) )
		{
			var root = new DirectoryInfo( AppContext.BaseDirectory );
			while ( root != null && !Directory.Exists( Path.Combine( root.FullName, "OGData" ) ) ) root = root.Parent;
			if ( root == null ) return;
			install = Path.Combine( root.FullName, "OGData" );
		}
		using var archive = new WadArchive( Path.Combine( install, "Data", "levels", "arabian", "rides", "carpet.wad" ) );
		var names = archive.GetFiles( "" ).ToHashSet( StringComparer.OrdinalIgnoreCase );
		Assert.Contains( "carpetl.MD2", names );
		Assert.DoesNotContain( RseClips.FileNames( "carpet", 2, 0 ), names.Contains );
		var bytes = archive.GetFile( "carpet.RSE" ).GetData();
		Assert.Equal( "2AC26FF688A55D387C469906EE5CB68C028D1A9A9D3DCA609C2B61026090A8CB",
			Convert.ToHexString( System.Security.Cryptography.SHA256.HashData( bytes ) ) );
		var script = new RseFile( new MemoryStream( bytes ) );
		var host = new Host();
		RseMachine Create()
		{
			var machine = new RseMachine( script, host );
			machine.BindParkClock( () => (int)host.Now );
			return machine;
		}
		var vm = Create();
		vm.SetVar( "VAR_CAPACITY", 15 );
		vm.SetVar( "VAR_DURATION", 3 );
		for ( int i = 0; i < 125 && !host.Deadline.HasValue; i++ )
		{
			host.Now += 100;
			vm.Advance( 0.1 );
		}
		Assert.Equal( host.Now + 2720, host.Deadline );
		Assert.True( vm.IsWaitingForAnimation );
		Assert.Equal( 95, vm.Program.Instructions[vm.InstructionPointer].WordOffset );
		var json = JsonSerializer.Serialize( vm.Capture() );
		host = new Host { Now = host.Now + 2719, Deadline = host.Deadline };
		vm = Create();
		vm.Restore( JsonSerializer.Deserialize<RseMachine.Snapshot>( json )! );
		vm.Advance( 2.719 );
		Assert.Equal( 1, vm.GetVar( "VAR_RUNNING" ) );
		host.Now++;
		vm.Advance( 0.001 );
		Assert.Equal( 0, vm.GetVar( "VAR_RUNNING" ) );
		vm.SetVar( "VAR_LETMEON", 741 );
		for ( int i = 0; i < 200 && vm.GetVar( "VAR_LETMEOFF" ) == 0; i++ )
		{
			host.Now += 100;
			vm.Advance( 0.1 );
		}
		Assert.Equal( 741, vm.GetVar( "VAR_LETMEOFF" ) );
		Assert.Equal( 0, vm.GetVar( "VAR_ONRIDE" ) );
	}
}
