using System.Buffers.Binary;
using System.Text.Json;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;
using OpenTP.Simulation.Timing;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldTourFlightScriptTests
{
	// Original script and angle provider, controlled flat terrain. No park,
	// renderer, profile or saved data is loaded by this test.
	[Theory]
	[InlineData( 9, 1 )]
	[InlineData( 10, 2 )]
	[InlineData( 27, 3 )]
	public void JungleScriptBoardsFliesReloadsAndClearsAllNineSeatMarkers( int capacity, int expected )
	{
		string? path = Environment.GetEnvironmentVariable( "OPENTPI_FLYINGRIDE_ANGLE_LIBRARY" );
		string? world = Environment.GetEnvironmentVariable( "OPENTPI_WORLD" );
		if ( string.IsNullOrEmpty( path ) || string.IsNullOrEmpty( world ) || !FlyingRideAngleCore.IsSupportedPlatform ) return;
		using var angle = FlyingRideAngleCore.Load( path );
		using var wad = new WadArchive( Path.Combine( world, "levels", "jungle", "rides", "tourride.wad" ) );
		var script = new RseFile( new MemoryStream( wad.GetFile( "TourRide.RSE" ).GetData() ) );
		var bytes = wad.GetFile( "Bird.MD2" ).GetData();
		var model = new ModelFile( new MemoryStream( bytes ) );
		for ( int i = 1; i <= 9; i++ ) Assert.True( model.TryGetMarker( bytes, 0x80, i, out _ ) );
		Assert.False( model.TryGetMarker( bytes, 0x80, 10, out _ ) );
		foreach ( int id in new[] { 0, 3, 4, 5, 6, 9, 10, 11 } )
		{
			string pathInWad = RseClips.FileNames( "Bird", id, 0 ).Last();
			var motion = new ModelFile( new MemoryStream( wad.GetFile( pathInWad ).GetData() ) );
			Assert.True( motion.CompactAnimation != null, pathInWad );
		}
		static int Read( WorldTourFlight f, int offset ) => BinaryPrimitives.ReadInt32LittleEndian( f.Table[1]!.Image[offset..] );
		(ParkCalendarClock Clock, WorldTourFlight Flight, RseMachine Machine, Host Engine) Start( uint seed )
		{
			var clock = new ParkCalendarClock();
			var table = new FlyingRideIslandTable();
			var random = new FlyingRideMapRandomState( seed );
			var engine = new Host( table, random, angle );
			var f = new WorldTourFlight( new( 9, 2520, 90 ), table, random, engine );
			var machine = new RseMachine( script, tourHost: new FlyingRideRseTourAdapter( f.Context, table, engine ) );
			Assert.Equal( WorldTourFlight.ProgramId, machine.Capture().ProgramId );
			machine.BindParkClock( () => clock.CurrentMilliseconds );
			clock.RideScriptTick += count =>
			{
				if ( !f.ScriptDue( count ) ) return;
				machine.Advance( 8 * GameLoopFixedStepCore.StepMilliseconds / 1000d, 50 );
				f.AfterScript( machine.GetVar( "VAR_DURATION" ), 60 );
			};
			clock.FlyingRideTick += f.Tick;
			return (clock, f, machine, engine);
		}
		var live = Start( 0x12345678 );
		live.Machine.SetVar( "VAR_CAPACITY", capacity );
		live.Machine.SetVar( "VAR_DURATION", 40 );
		int count = 0;
		for ( int tick = 0; tick < 4000; tick++ )
		{
			if ( count < 9 && live.Machine.GetVar( 0 ) == 0 ) live.Machine.SetVar( 0, ++count );
			live.Clock.Advance( 31 );
			if ( live.Flight.Owner > 0 && Read( live.Flight, 0xdc ) == 3 ) break;
		}
		Assert.Equal( 3, Read( live.Flight, 0xdc ) );
		Assert.Equal( expected, Read( live.Flight, 4 ) );
		Assert.Equal( expected, Read( live.Flight, 0xc ) );
		Assert.Equal( 9, live.Engine.Seats.Count );
		var saved = JsonSerializer.Deserialize<WorldTourFlight.Snapshot>( JsonSerializer.Serialize( live.Flight.Capture() ) )!;
		var reload = Start( saved.Random );
		reload.Clock.Restore( live.Clock.Turn );
		reload.Clock.RestorePhase( live.Clock.CapturePhase() );
		reload.Machine.Restore( live.Machine.Capture() );
		reload.Flight.Restore( saved, (handle, _, _, _) => reload.Engine.Last = Math.Max( reload.Engine.Last, handle ) );
		Assert.Equal( live.Engine.Seats, reload.Engine.Seats );
		var returned = new List<int>();
		for ( int tick = 0; tick < 5000 && returned.Count < 9; tick++ )
		{
			live.Clock.Advance( 100 );
			reload.Clock.Advance( 100 );
			Assert.True( live.Flight.Table[1]!.Image.SequenceEqual( reload.Flight.Table[1]!.Image ) );
			Assert.Equal( live.Machine.GetVar( 1 ), reload.Machine.GetVar( 1 ) );
			if ( reload.Machine.GetVar( 1 ) == 0 ) continue;
			returned.Add( reload.Machine.GetVar( 1 ) );
			live.Machine.SetVar( 1, 0 );
			reload.Machine.SetVar( 1, 0 );
		}
		Assert.Equal( Enumerable.Range( 1, 9 ).Reverse(), returned );
		Assert.Empty( reload.Engine.Seats );
	}

	private sealed class Host( FlyingRideIslandTable table, FlyingRideMapRandomState random, FlyingRideAngleCore angle )
		: FlyingRideProvenServicesEnvironment( table, random, FlyingRideNumericAdmission.MaskedExceptionsPrecision53 )
	{
		public int Last;
		public readonly Dictionary<(int Handle, int Seat), int> Seats = [];
		public override FlyingRideNavigationMap Map => new( 10500, 274500, 10500, 241500, 95, 84 );
		public override int ResolveConstructionPart( int asset, int category, int ordinal ) => category == 0x800 && ordinal == 99 ? 0 : -1;
		public override FlyingRideTourPosition ReadConstructionPosition( int asset, int part ) => new( 200, 30, 200 );
		public override int ReadConstructionAngle( int asset ) => 90;
		public override FlyingRideIslandState AllocateIslandImage() => new();
		public override int AtanScaledTruncated( int z, int x, uint scale ) => angle.AtanScaledTruncated( z, x, scale, 0x027f );
		public override int GetDistanceCost( int x, int z ) => 0;
		public override int ReadTerrainHeightTruncated( int x, int z ) => 0;
		public override int CreateResource( int template, FlyingRideVector position ) => 0;
		public override int CreateModel( ushort type ) => ++Last;
		public override void ConfigureModel( int model, int a, int b, int c ) { }
		public override int FindModelPart( int model, int category, int ordinal ) => ordinal is >= 1 and <= 9 ? ordinal : -1;
		public override void RemoveModelPart( int model, int part ) => Assert.True( Seats.Remove( (model, part) ) );
		public override void AttachModelPart( int model, int part, int payload ) => Seats.Add( (model, part), payload );
		public override int ResolveResource( int type, int selector ) => 0;
		public override int AdjustResource( int handle, int resource, int amount ) => 0;
		public override int MoveResource( int handle, int x, int y, int z ) => 0;
		public override int CreateController( int type, int x, int y, int z, int flags ) => 0;
		public override void PlayModeSound( int x, int y, int z ) { }
	}
}
