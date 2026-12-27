using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Files.Tests;

public sealed class ScienceTourEnvironmentTests
{
	private static string? ScienceInstall()
	{
		string? install = Environment.GetEnvironmentVariable( "OPENTPI_INC" );
		if ( string.IsNullOrEmpty( install ) )
		{
			var root = new DirectoryInfo( AppContext.BaseDirectory );
			while ( root != null && !Directory.Exists( Path.Combine( root.FullName, "OGData" ) ) ) root = root.Parent;
			if ( root == null ) return null;
			install = Path.Combine( root.FullName, "OGData" );
		}
		return install;
	}

	private static TerrainHeightField LoadField( string install )
	{
		using var archive = new WadArchive( Path.Combine( install, "Data", "levels", "science", "terrain.wad" ) );
		return TerrainHeightField.FromBytes( archive.GetFile( "base.MD2" ).GetData() );
	}

	private static string Costs( ScienceTourTerrain terrain, int x0, int z0, int width, int depth )
	{
		var data = new byte[width * depth * 4];
		for ( int z = 0; z < depth; z++ )
		for ( int x = 0; x < width; x++ )
		{
			int cost = FlyingRideTerrainCore.GetDistanceCost( (x + x0) * 3000 + 1500,
				(z + z0) * 3000 + 1500, terrain, terrain, FlyingRideNumericAdmission.MaskedExceptionsPrecision53 );
			BinaryPrimitives.WriteInt32LittleEndian( data.AsSpan( (z * width + x) * 4 ), cost );
		}
		return Convert.ToHexString( SHA256.HashData( data ) );
	}

	[Fact]
	public void GroundStationAndLiveIslandMatchTheNativeCostReader()
	{
		if ( ScienceInstall() is not { } install ) return;
		var table = new FlyingRideIslandTable();
		var terrain = new ScienceTourTerrain( table, LoadField( install ) );
		using var wad = new WadArchive( Path.Combine( install, "Data", "levels", "science", "rides", "tourride.wad" ) );
		var source = FlyingRideTerrainSource.FromBytes( wad.GetFile( "tourride.MD2" ).GetData(),
			wad.GetFile( "tourride.hmp" ).GetData(), 5, 7 );
		// 006b2550 and 006b4df0 -> 004a8760 -> 004a8430. Sample the full
		// grid including the edge cells outside the navigation rectangle.
		Assert.Equal( new FlyingRideNavigationMap( 10500, 277500, 10500, 244500, 96, 85 ), terrain.Map );
		const string empty = "582C9EC4BB9DE3FDA115EF5DBA15BA1CE4EACB1B8BC51C63E60A9974B29FD61F";
		Assert.Equal( empty, Costs( terrain, 0, 0, 96, 85 ) );
		Assert.Throws<InvalidDataException>( () => terrain.BindStation( source, 92, 23, 0 ) );
		terrain.BindStation( source, 78, 23, -7.445012f );
		// native_flyingride_science_surface.py uses the actual HMP pixels at this
		// controlled elevation, resolving the owner through three native paths.
		const string station = "921D1802928B85610C199E73395D595FC8259B0CEFEF95C35341130D98EB4D81";
		Assert.Equal( station, Costs( terrain, 78, 23, 5, 7 ) );
		Assert.NotEqual( 0, terrain.ReadCellObjectId( 80, 23 ) );
		Assert.Equal( terrain.ReadCellObjectId( 80, 23 ), terrain.ReadCellObjectId( 80, 29 ) );
		Assert.Equal( 0, terrain.ReadCellObjectId( 83, 23 ) );
		Assert.Throws<InvalidDataException>( () => terrain.BindStation( source, 78, 23, 0 ) );
		terrain.BindSurface( source, 78, 23, 0 );
		Assert.NotEqual( station, Costs( terrain, 78, 23, 5, 7 ) );
		terrain.ClearOwners();
		terrain.BindSurface( source, 78, 23, -7.445012f );
		Assert.Equal( station, Costs( terrain, 78, 23, 5, 7 ) );
		terrain.ClearOwners();
		Assert.Equal( empty, Costs( terrain, 0, 0, 96, 85 ) );

		int Cost( int x, int z ) => FlyingRideTerrainCore.GetDistanceCost( x, z, terrain,
			terrain, FlyingRideNumericAdmission.MaskedExceptionsPrecision53 );
		table[99] = new FlyingRideIslandState();
		BinaryPrimitives.WriteInt32LittleEndian( table[99]!.Image[0x14..], 175000 );
		BinaryPrimitives.WriteInt32LittleEndian( table[99]!.Image[0x1c..], 119000 );
		Assert.Equal( 30000, Cost( 175000, 119000 ) );
		table[99] = null;
		Assert.NotEqual( 30000, Cost( 175000, 119000 ) );
		Assert.Equal( 0, Cost( 297499, 1000 ) );
		Assert.Equal( 100000, Cost( 297500, 1000 ) );
		Assert.Equal( 0, Cost( -9500, 119000 ) );
		Assert.Equal( 100000, Cost( -9501, 119000 ) );
	}

	[Fact]
	public void ScienceFlightResumesWithTheStationSurfaceAndItsInstanceMarker()
	{
		string? path = Environment.GetEnvironmentVariable( "OPENTPI_FLYINGRIDE_ANGLE_LIBRARY" );
		if ( string.IsNullOrEmpty( path ) || ScienceInstall() is not { } install ) return;
		using var angle = FlyingRideAngleCore.Load( path );
		var field = LoadField( install );
		using var wad = new WadArchive( Path.Combine( install, "Data", "levels", "science", "rides", "tourride.wad" ) );
		var script = new RseFile( new MemoryStream( wad.GetFile( "TourRide.RSE" ).GetData() ) );
		byte[] md2 = wad.GetFile( "tourride.MD2" ).GetData();
		var source = FlyingRideTerrainSource.FromBytes( md2, wad.GetFile( "tourride.hmp" ).GetData(), 5, 7 );
		var model = new global::OpenTP.ModelFile( new MemoryStream( md2 ) );
		Assert.True( model.TryGetMarker( md2, 0x800, 99, out var local ) );
		var centre = ModelTransformComposer.FootprintRecentering( model.Meshes );
		var marker = new FlyingRideTourPosition( 805 + (local.X + centre.X), -7.445012f + (local.Y + centre.Y),
			265 + (local.Z + centre.Z) );
		(ScienceTourFlight Flight, RseMachine Machine, Host Engine) Start()
		{
			var flight = new ScienceTourFlight( new( 6, 19, 39 ), new FlyingRideMapRandomState( 0x12345678 ),
				(table, random) => new Host( table, random, angle, field, marker ) );
			var engine = (Host)flight.Environment;
			engine.Terrain.BindStation( source, 78, 23, -7.445012f );
			var host = new FlyingRideRseTourAdapter( flight.Context, flight.Table, engine );
			return (flight, new RseMachine( script, tourHost: host ), engine);
		}
		var live = Start();
		Assert.Null( ScienceTourPresentation.Read( live.Flight ) );
		Assert.Null( ScienceTourPresentation.Draw( live.Flight, 0 ) );
		Assert.Equal( 5, live.Engine.ResolveConstructionPart( 39, 0x800, 99 ) );
		Assert.Equal( -1, live.Engine.ResolveConstructionPart( 21, 0x800, 99 ) );
		Assert.Equal( 32, live.Engine.ReadTerrainHeightTruncated( 80, 26 ) );
		live.Machine.SetVar( "VAR_CAPACITY", 6 );
		live.Machine.SetVar( "VAR_DURATION", 40 );
		live.Machine.SetVar( "VAR_SPECIAL", 1 );
		int tick = 0;
		void Step( ScienceTourFlight flight, RseMachine machine )
		{
			// Single enabled park, no catch-up throttling, script before even-tick movement.
			if ( flight.ScriptDue( tick ) )
			{
				machine.Advance( 8 * 0.031, 50 );
				flight.AfterScript( machine.GetVar( 3 ), 60 );
			}
			if ( ( tick & 1 ) == 0 ) flight.TickMovement();
			ScienceTourPresentation.Draw( flight, (tick & 1) * 31 );
		}
		int offered = 0;
		while ( ++tick < 4000 )
		{
			if ( offered < 6 && live.Machine.GetVar( 0 ) == 0 ) live.Machine.SetVar( 0, ++offered );
			Step( live.Flight, live.Machine );
			if ( live.Flight.Phase == 3 ) break;
		}
		Assert.Equal( 3, live.Flight.Phase );
		Assert.Equal( 6, live.Flight.PassengerCount );
		Assert.Equal( 6, live.Machine.GetVar( 5 ) );
		var pose = ScienceTourPresentation.Read( live.Flight );
		Assert.NotNull( pose );
		var checkpoint = Persist( live.Flight.Capture() );
		var ids = ScienceTourFlight.ValidatePassengers( checkpoint, checkpoint.Registry, live.Engine.Map );
		Assert.Equal( live.Engine.Attached.Select( seat => seat.Person ), ids );
		Assert.Throws<InvalidDataException>( () => ScienceTourFlight.ValidatePassengers( checkpoint, default, live.Engine.Map ) );
		Assert.Throws<InvalidDataException>( () => ScienceTourFlight.ValidatePassengers( checkpoint, checkpoint.Registry, default ) );
		var duplicate = Persist( checkpoint );
		BinaryPrimitives.WriteInt32LittleEndian( duplicate.Image.AsSpan( 0xf0 ), ids[0] );
		Assert.Throws<InvalidDataException>( () => ScienceTourFlight.ValidatePassengers( duplicate, checkpoint.Registry, live.Engine.Map ) );
		var resumed = Start();
		resumed.Machine.Restore( Persist( live.Machine.Capture() ) );
		resumed.Flight.Restore( checkpoint, visual =>
		{
			Assert.Equal( live.Engine.Attached.ToArray(), visual.Passengers );
			return visual.Previous;
		} );
		Assert.Equal( pose, ScienceTourPresentation.Read( resumed.Flight ) );
		Assert.Equal( checkpoint.Image, resumed.Flight.Capture().Image );
		var exited = new List<int>();
		int savedAt = tick;
		while ( ++tick < savedAt + 6000 && exited.Count < 6 )
		{
			Step( live.Flight, live.Machine );
			Step( resumed.Flight, resumed.Machine );
			Assert.Equal( ScienceTourPresentation.Read( live.Flight ), ScienceTourPresentation.Read( resumed.Flight ) );
			Assert.Equal( live.Flight.CurrentPose, resumed.Flight.CurrentPose );
			Assert.Equal( live.Flight.PreviousPose, resumed.Flight.PreviousPose );
			Assert.Equal( live.Flight.Phase, resumed.Flight.Phase );
			Assert.Equal( live.Machine.InstructionPointer, resumed.Machine.InstructionPointer );
			Assert.Equal( live.Machine.GetVar( 1 ), resumed.Machine.GetVar( 1 ) );
			if ( live.Machine.GetVar( 1 ) == 0 ) continue;
			exited.Add( live.Machine.GetVar( 1 ) );
			live.Machine.SetVar( 1, 0 );
			resumed.Machine.SetVar( 1, 0 );
		}
		Assert.Equal( [6, 5, 4, 3, 2, 1], exited );
		Assert.Equal( 0, resumed.Flight.PassengerCount );
		Assert.Equal( 0, resumed.Machine.GetVar( 5 ) );
		Assert.Equal( 0, resumed.Engine.Created );
		Assert.Equal( live.Flight.Capture().Image, resumed.Flight.Capture().Image );
		Assert.Equal( live.Flight.Capture().Random, resumed.Flight.Capture().Random );
		Assert.NotEqual( checkpoint.Random, resumed.Flight.Capture().Random );
		Assert.Equal( JsonSerializer.Serialize( live.Machine.Capture() ), JsonSerializer.Serialize( resumed.Machine.Capture() ) );
	}

	private static T Persist<T>( T value ) => JsonSerializer.Deserialize<T>( JsonSerializer.Serialize( value ) )!;

	private sealed class Host( FlyingRideIslandTable table, FlyingRideMapRandomState random,
		FlyingRideAngleCore angle, TerrainHeightField ground, FlyingRideTourPosition station )
		: ScienceTourEnvironment( table, random, angle, ground, 39, station, 0 )
	{
		public int Created;
		public readonly List<int> Released = [];
		public readonly List<ScienceTourFlight.Passenger> Attached = [];
		public override int CreateResource( int template, FlyingRideVector position ) => 0;
		public override int ResolveResource( int type, int selector )
		{
			Assert.Equal( (6, 10), (type, selector) );
			return 0;
		}
		public override int CreateModel( ushort type )
		{
			Assert.Equal( (ushort)19, type );
			Created++;
			return 80;
		}
		public override void ConfigureModel( int model, int a, int b, int c ) { }
		public override int FindModelPart( int model, int category, int ordinal )
			=> category == 0x80 && ordinal is >= 1 and <= 10 ? ordinal : -1;
		public override void RemoveModelPart( int model, int part ) { }
		public override void AttachModelPart( int model, int attachment, int payload ) => Attached.Add( new( payload, attachment ) );
		public override void ReleaseModel( int handle ) => Released.Add( handle );
		public override int AdjustResource( int handle, int resource, int amount ) => throw new InvalidOperationException();
		public override int MoveResource( int handle, int x, int y, int z ) => throw new InvalidOperationException();
		public override int CreateController( int type, int x, int y, int z, int flags ) => throw new InvalidOperationException();
		public override void PlayModeSound( int x, int y, int z ) => throw new InvalidOperationException();
	}
}
