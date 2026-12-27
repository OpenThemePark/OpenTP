using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace OpenTP.Files.Tests;

public sealed class HoverBotScriptTests
{
	// Model completion is supplied by the host. The request, answer, timers,
	// seat IDs, door state and order of leaving all come from the two scripts.
	private sealed class Clips : IRseRuntimeHost
	{
		public bool IsAnimationBusy { get; set; }
		public readonly List<(int Id, int Section)> Requests = [];
		public void FlushAnimation( int id, int channel ) { }
		public void EmitEvent( int type, int param, int value, bool extended ) { }
		public void LoopAnimation( int id, int section, int channel ) => Requests.Add( (id, section) );
		public void TriggerAnimation( int id, int section, int direction, int channel )
		{
			Requests.Add( (id, section) );
			IsAnimationBusy = true;
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void DoorsAcknowledgeAndReleaseTheSameRidersAfterReload( bool legacy )
	{
		string? world = Environment.GetEnvironmentVariable( "OPENTPI_WORLD" );
		if ( string.IsNullOrEmpty( world ) ) return;
		using var archive = new WadArchive( Path.Combine( world, "levels", "space", "rides", "hoverbot.wad" ) );
		RseFile Read( string name, string hash )
		{
			byte[] bytes = archive.GetFile( name ).GetData();
			Assert.Equal( hash, Convert.ToHexString( SHA256.HashData( bytes ) ) );
			return new( new MemoryStream( bytes ) );
		}
		var ride = Read( "hoverbot.RSE", "6A4FDF5AB0A10A1F9517EF5DFC520E43F54B63EE188ED674ECCD0A840983DB03" );
		var doors = Read( "HOVBOTFX.RSE", "9B302FBB8D48F23C86CD83C65E03092A9143C452E5AD29ADA0A9D89C5C946C41" );
		Assert.Equal( "HOVBOTFX.rse", ride.PoolName( 9 ) );
		var host = new Clips();
		RseMachine Start( bool bind )
		{
			var parent = new RseMachine( ride, host );
			if ( bind ) parent.BindCompanion( 9, new RseMachine( doors, host ) );
			return parent;
		}
		var vm = Start( !legacy );
		int Word() => vm.Program.Instructions[vm.InstructionPointer].WordOffset;
		void Tick()
		{
			host.IsAnimationBusy = false;
			vm.Advance( .1, 128 );
			vm.ActiveCompanion?.Advance( .1, 128 );
		}
		void Reload()
		{
			var parent = JsonSerializer.Serialize( vm.Capture() );
			var child = JsonSerializer.Serialize( vm.ActiveCompanion?.Capture() );
			vm = Start( true );
			vm.Restore( JsonSerializer.Deserialize<RseMachine.Snapshot>( parent )! );
			vm.RestoreCompanion( JsonSerializer.Deserialize<RseMachine.Snapshot>( child ) );
			Assert.Equal( parent, JsonSerializer.Serialize( vm.Capture() ) );
			Assert.Equal( child, JsonSerializer.Serialize( vm.ActiveCompanion?.Capture() ) );
		}

		vm.SetVar( "VAR_CAPACITY", 6 );
		vm.SetVar( "VAR_DURATION", 3 );
		vm.SetVar( "VAR_LETMEON", 97 );
		for ( int i = 0; i < 32 && Word() != 68; i++ ) Tick();
		Assert.Equal( 68, Word() );
		Assert.Equal( 1, vm.GetVar( 17 ) );
		if ( legacy )
		{
			for ( int i = 0; i < 120; i++ ) Tick();
			Assert.Equal( 68, Word() );
			Assert.Null( vm.ActiveCompanion );
			Reload();
			Tick();
		}
		Assert.NotNull( vm.ActiveCompanion );
		for ( int i = 0; i < 20 && vm.ActiveCompanion!.WaitRemainingMilliseconds == 0; ++i ) Tick();
		Assert.Equal( 1500, vm.ActiveCompanion!.WaitRemainingMilliseconds );
		Assert.Equal( 97, vm.GetVar( "VAR_LETMEON" ) );
		Assert.Equal( 0, vm.GetVar( "VAR_ONRIDE" ) );
		Reload();
		var released = new List<int>();
		bool second = false, twoAboard = false;
		for ( int i = 0; i < 900 && released.Count < 2; i++ )
		{
			Tick();
			if ( !second && vm.GetVar( "VAR_ONRIDE" ) == 1 && vm.GetVar( "VAR_LETMEON" ) == 0 )
			{
				Assert.Equal( 1, vm.ActiveCompanion!.GetVar( 1 ) );
				vm.SetVar( "VAR_LETMEON", 119 );
				second = true;
			}
			if ( !twoAboard && vm.GetVar( "VAR_ONRIDE" ) == 2 )
			{
				twoAboard = true;
				Reload();
			}
			if ( vm.GetVar( "VAR_LETMEOFF" ) is > 0 and var leaving )
			{
				released.Add( leaving );
				vm.SetVar( "VAR_LETMEOFF", 0 );
			}
		}
		Assert.True( twoAboard );
		Assert.Equal( [119, 97], released );
		Assert.Contains( (3, 0), host.Requests );
		Assert.Contains( (3, 2), host.Requests );
		Assert.Contains( (5, 1), host.Requests );
		Assert.Contains( (7, 1), host.Requests );
	}
}
