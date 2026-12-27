using System.Text.Json;
using Xunit;

namespace OpenTP.Files.Tests;

/// <summary>Drive the shipped Inc 1160 RSE one instruction at a time.
/// The host supplies only the BUMP query results. Vehicle motion, payment
/// and gate eligibility are outside this test.</summary>
public sealed class WaterideScriptTests
{
	private sealed class Probe : IRseRuntimeHost
	{
		public bool Complete;
		public int Vehicles;
		public int Leaving;
		public readonly List<int> Boarding = [];
		public readonly List<int> Commands = [];
		public bool IsAnimationBusy => false;
		public void FlushAnimation( int animationId, int channel ) { }
		public void LoopAnimation( int animationId, int section, int channel ) { }
		public void TriggerAnimation( int animationId, int segment, int direction, int channel ) { }
		public void EmitEvent( int eventType, int param, int value, bool isExtended ) { }
		public int? Bump( int command, int value )
		{
			Commands.Add( command );
			switch ( command )
			{
				case 1: Boarding.Add( value ); return 1;
				case 2: int id = Leaving; Leaving = 0; return id;
				case 4: return ++Vehicles;
				case 5: return Complete ? 1 : 0;
				case 7 or 9 or 17: return 0;
				case 11: return Vehicles;
				default: throw new InvalidOperationException( $"Unexpected BUMP {command}" );
			}
		}
	}

	[Fact]
	public void UnmodifiedWaterideWaitsForTrackAndDispatchesAfterDeadlineThenAtCapacity()
	{
		string? install = Environment.GetEnvironmentVariable( "OPENTPI_INC" );
		if ( string.IsNullOrEmpty( install ) )
		{
			var root = new DirectoryInfo( AppContext.BaseDirectory );
			while ( root != null && !Directory.Exists( Path.Combine( root.FullName, "OGData" ) ) ) root = root.Parent;
			if ( root == null ) return;
			install = Path.Combine( root.FullName, "OGData" );
		}
		using var archive = new WadArchive( Path.Combine( install, "Data", "levels", "science", "rides", "wateride.wad" ) );
		var bytes = archive.GetFile( "Wateride.RSE" ).GetData();
		Assert.Equal( "C13B5B17D704822138B916543CF46FEAB539223A9A87570DB580C63791CB42B1",
			Convert.ToHexString( System.Security.Cryptography.SHA256.HashData( bytes ) ) );
		var host = new Probe();
		var file = new RseFile( new MemoryStream( bytes ) );
		var vm = new RseMachine( file, host );
		void Until( int word, double elapsed = 0 )
		{
			for ( int i = 0; i < 128; ++i )
			{
				vm.Advance( i == 0 ? elapsed : 0, 1 );
				if ( vm.Program.Instructions[vm.InstructionPointer].WordOffset == word ) return;
			}
			Assert.Fail( $"Did not reach wateride.RSE word {word}" );
		}
		vm.SetVar( "VAR_CAPACITY", 3 ); // wateride.sam Upgrades[0]
		vm.SetVar( "VAR_SPECIAL", 1 );
		Until( 77 );
		Until( 77 ); // BUMP 5 reports a gap
		Assert.Equal( [5], host.Commands );
		host.Complete = true;
		Until( 90 );
		Assert.Equal( [5, 5, 7], host.Commands );
		Assert.Equal( 10000, vm.GetVar( "VAR_STARTNOW" ) );
		// No initial BOATCOUNT assignment. The first idle interval starts a ring.
		Until( 90, 10 );
		Assert.Equal( 0, host.Vehicles );
		Until( 90, 0.001 );
		Assert.Equal( 1, host.Vehicles );
		Assert.Equal( 3, vm.GetVar( "VAR_BOATCOUNT" ) );
		foreach ( int id in new[] { 67, 68, 69 } )
		{
			vm.SetVar( "VAR_LETMEON", id );
			Until( 90 );
			Assert.Equal( 0, vm.GetVar( "VAR_LETMEON" ) );
			Assert.Equal( id - 66, vm.GetVar( "VAR_ONRIDE" ) );
			Assert.Equal( id < 69 ? 1 : 2, host.Vehicles );
			if ( id == 68 )
			{
				string json = JsonSerializer.Serialize( vm.Capture() );
				vm = new RseMachine( file, host );
				vm.Restore( JsonSerializer.Deserialize<RseMachine.Snapshot>( json )! );
				Assert.Equal( 1, vm.GetVar( "VAR_BOATCOUNT" ) );
			}
		}
		Assert.Equal( [67, 68, 69], host.Boarding );
		Assert.Equal( 3, vm.GetVar( "VAR_BOATCOUNT" ) );
		host.Leaving = 67;
		Until( 90 );
		Assert.Equal( 67, vm.GetVar( "VAR_LETMEOFF" ) );
		Assert.Equal( 2, vm.GetVar( "VAR_ONRIDE" ) );
		host.Leaving = 68;
		Until( 90 );
		Assert.Equal( 68, host.Leaving ); // previous exit has not been consumed
		vm.SetVar( "VAR_LETMEOFF", 0 );
		Until( 90 );
		Assert.Equal( 68, vm.GetVar( "VAR_LETMEOFF" ) );
		Assert.Equal( 1, vm.GetVar( "VAR_ONRIDE" ) );
	}
}
