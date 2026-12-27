using System.Text.Json;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public partial class NativeVisitorsTests
{
	// Headless host for the shipped Science RSE. No direct writes to the
	// queue, attendance, timers, riders or accounts. No animation output.
	private sealed class WaterScript : IRseRuntimeHost, INativeRideScript
	{
		private readonly RseMachine _vm;
		private NativeBumperWorld _world = new( new ParkMapRandom( 22 ) );
		private NativeBumperWorld.Ride? _platform;
		private int _ms;
		public int WhichTrackType => 2;
		public int Get( string name ) => _vm.GetVar( name );
		public void Set( string name, int value ) => _vm.SetVar( name, value );
		public bool IsAnimationBusy => false;
		public void FlushAnimation( int a, int b ) { }
		public void LoopAnimation( int a, int b, int c ) { }
		public void TriggerAnimation( int a, int b, int c, int d ) { }
		public void EmitEvent( int a, int b, int c, bool d ) { }
		public readonly List<int> Leavers = [];

		public WaterScript( RseFile file )
		{
			_vm = new RseMachine( file, this );
			_vm.BindParkClock( () => _ms );
		}

		public void BuildCircuit( NativeKartTrack track ) => _platform = _world.CreateTrack( track );

		public WaterScript Resume( RseFile file )
		{
			var next = new WaterScript( file ) { _ms = _ms };
			next._world.Restore( JsonSerializer.Deserialize<NativeBumperWorld.Snapshot>(
				JsonSerializer.Serialize( _world.Capture() ) )! );
			next._platform = next._world[_platform!.Index];
			next._vm.Restore( JsonSerializer.Deserialize<RseMachine.Snapshot>(
				JsonSerializer.Serialize( _vm.Capture() ) )! );
			next.Leavers.AddRange( Leavers );
			return next;
		}

		public int? Bump( int command, int value )
		{
			if ( command == 5 ) return _platform == null ? 0 : 1;
			var ride = _platform ?? throw new InvalidOperationException( "Opening an incomplete water circuit." );
			switch ( command )
			{
				case 1: return _world.Board( ride, value ) ? 1 : 0;
				case 2:
					int id = _world.TakeLeaver( ride );
					if ( id != 0 ) Leavers.Add( id );
					return id;
				case 4: return _world.AddVehicle( ride ) != null ? 1 : 0;
				case 7: _world.Open( ride ); return 0;
				case 9: ride.Condition = value != 0 ? 1 : 0; return 0;
				case 11: return ride.Vehicles;
				case 17: return 0; // track mesh animation
				default: throw new InvalidOperationException( $"Unexpected BUMP {command}" );
			}
		}

		public void Turn()
		{
			// A visitor turn lasts 248 ms. Vehicle ticks last 31 ms.
			for ( int i = 0; i < 8; ++i )
			{
				_ms += 31;
				_world.Tick();
				_vm.Advance( 0.031 );
			}
		}
	}

	[Fact]
	public void WaterideBillsTwentyDifferentGuestsAndResumesAPendingExit()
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
		var file = new RseFile( new MemoryStream( archive.GetFile( "Wateride.RSE" ).GetData() ) );
		var script = new WaterScript( file );
		script.Set( "VAR_CAPACITY", 3 );
		script.Set( "VAR_SPECIAL", 1 );
		for ( int i = 0; i < 4; ++i ) script.Turn();
		var station = NativeKartTrack.Locate( new( 20, 20 ), 0 )!;
		NativeCell[] path = [new(20,21), new(22,21), new(24,21), new(26,21), new(26,19), new(26,17),
			new(24,17), new(22,17), new(20,17), new(18,17), new(18,19), new(18,21)];
		script.BuildCircuit( NativeKartTrack.TraceOrdered( station, -5, path )! );
		for ( int i = 0; i < 4; ++i ) script.Turn();
		var (visitors, park, map) = Build();
		NativeRide Attach()
		{
			NativeCell[] tiles = [new( 12, 25 ), new( 11, 25 )];
			var road = new NativeCell( 10, 25 );
			map.SetQueue( tiles, road );
			var queue = new NativeRideQueue( tiles, new( 13, 25 ), road );
			var attraction = new NativeRide( 1, new RideSettings( 1160, 60, 40, true, 100, 100, 100, 0,
				EntryY: 0.7f, ExitY: 0.7f, Price: 25 ), queue, script )
				{ Open = true, Exit = new( 10, 29 ), ExitDoor = new( 11, 29 ) };
			park.Attractions.Add( attraction );
			return attraction;
		}
		var ride = Attach();
		void Resume()
		{
			var saved = JsonSerializer.Serialize( visitors.Capture() );
			var queue = JsonSerializer.Serialize( ride.Capture() );
			var sales = park.Sales;
			(visitors, park, map) = Build();
			park.Sales = sales;
			script = script.Resume( file );
			ride = Attach();
			ride.Restore( JsonSerializer.Deserialize<NativeRide.Snapshot>( queue )! );
			visitors.Restore( JsonSerializer.Deserialize<NativeVisitors.Snapshot>( saved )! );
		}

		// Golden values from a second run driving the native x86 vehicle
		// functions with the same RSE, inputs and seeded synthetic park.
		uint turn = 0;
		int peak = 0;
		while ( turn < 432 )
		{
			if ( turn % 7 == 0 ) visitors.Spawn();
			visitors.Tick( ++turn );
			script.Turn();
			peak = Math.Max( peak, script.Get( "VAR_ONRIDE" ) );
			if ( turn == 240 ) Resume();
		}
		Assert.Equal( (20, 500, 500, 14), (ride.Customers, ride.Takings, park.Sales, peak) );
		Assert.Equal( [1, 2, 3, 5, 6, 7, 8, 4, 9, 11, 12, 14, 10, 16, 18, 19, 20, 21, 23, 24, 25], script.Leavers );
		Assert.Equal( 25, script.Get( "VAR_LETMEOFF" ) );
		Resume();
		var guest = visitors.All.Single( v => v.Id == 25 );
		Assert.Equal( (NativeVisitorState.Riding, 25), (guest.State, visitors.Capture().People.Single( p => p.Id == guest.Id ).Owed) );
		int cash = guest.Cash;
		visitors.Tick( ++turn );
		Assert.Equal( (21, 525, 525, 0), (ride.Customers, ride.Takings, park.Sales, script.Get( "VAR_LETMEOFF" )) );
		Assert.Equal( (NativeVisitorState.LeavingRide, 0, cash - 25), (guest.State, visitors.Capture().People.Single( p => p.Id == guest.Id ).Owed, guest.Cash) );
		visitors.Tick( ++turn );
		Assert.Equal( (21, 525, 525, cash - 25), (ride.Customers, ride.Takings, park.Sales, guest.Cash) );
	}
}
