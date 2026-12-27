using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace OpenTP.Files.Tests;

public sealed class SpaceBallsScriptTests
{
	private sealed class Animation : IRseRuntimeHost
	{
		public bool IsAnimationBusy { get; set; }
		public List<int> Requests { get; } = [];
		public void FlushAnimation( int id, int channel ) { }
		public void LoopAnimation( int id, int section, int channel ) { }
		public void TriggerAnimation( int id, int section, int direction, int channel )
		{
			Requests.Add( id );
			IsAnimationBusy = true;
		}
		public void EmitEvent( int type, int param, int value, bool extended ) { }
	}

	// slide.RSE words 58..112. The guest ID lives in PEEPID across the slide
	// animation. tp.exe 004e1426..004e14cb clears slot 1 only on delivery.
	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void UnmodifiedSlideHoldsThePassengerUntilExitAcknowledgement( bool reload )
	{
		string? world = Environment.GetEnvironmentVariable( "OPENTPI_WORLD" );
		if ( string.IsNullOrEmpty( world ) ) return;
		using var archive = new WadArchive( Path.Combine( world, "levels", "space", "rides", "slide.wad" ) );
		var bytes = archive.GetFile( "slide.RSE" ).GetData();
		Assert.Equal( "2FB8BE3A9E531AA6FAD7C1F131C5BC8C7796A5C509884B4242AA5F8E095DEEAE",
			Convert.ToHexString( SHA256.HashData( bytes ) ) );
		var source = new RseFile( new MemoryStream( bytes ) );
		var host = new Animation();
		var vm = new RseMachine( source, host );
		vm.SetVar( "VAR_RIDECLOSED", 1 );
		vm.SetVar( "VAR_LETMEON", 317 );
		void Tick() => vm.Advance( .1, 128 );
		Tick();
		host.IsAnimationBusy = false;
		for ( int i = 0; i < 4; ++i ) Tick();
		Assert.Equal( 317, vm.GetVar( "VAR_LETMEON" ) );
		Assert.Equal( 0, vm.GetVar( "VAR_ONRIDE" ) );
		vm.SetVar( "VAR_RIDECLOSED", 0 );
		for ( int i = 0; i < 8 && !host.IsAnimationBusy; ++i ) Tick();
		Assert.Equal( [0,5], host.Requests );
		Assert.Equal( 1, vm.GetVar( "VAR_ONRIDE" ) );
		Assert.Equal( 317, vm.GetVar( "VAR_PEEPID" ) );
		Assert.Equal( 0, vm.GetVar( "VAR_LETMEON" ) );
		if ( reload )
		{
			var saved = JsonSerializer.Serialize( vm.Capture() );
			vm = new RseMachine( source, host );
			vm.Restore( JsonSerializer.Deserialize<RseMachine.Snapshot>( saved )! );
			Assert.Equal( saved, JsonSerializer.Serialize( vm.Capture() ) );
		}
		Tick();
		Assert.Equal( 0, vm.GetVar( "VAR_LETMEOFF" ) );
		vm.SetVar( "VAR_LETMEOFF", 216 );
		host.IsAnimationBusy = false;
		for ( int i = 0; i < 4; ++i ) Tick();
		Assert.Equal( 216, vm.GetVar( "VAR_LETMEOFF" ) );
		Assert.Equal( 1, vm.GetVar( "VAR_ONRIDE" ) );
		vm.SetVar( "VAR_LETMEOFF", 0 );
		for ( int i = 0; i < 4; ++i ) Tick();
		Assert.Equal( 317, vm.GetVar( "VAR_LETMEOFF" ) );
		Assert.Equal( 0, vm.GetVar( "VAR_ONRIDE" ) );
		Assert.Equal( 0, vm.GetVar( "VAR_RUNNING" ) );
		vm.SetVar( "VAR_LETMEOFF", 0 );
		for ( int i = 0; i < 16; ++i ) Tick();
		Assert.Equal( 0, vm.GetVar( "VAR_LETMEOFF" ) );
		Assert.Equal( [0,5], host.Requests );
	}
}
