using System.Buffers.Binary;
using System.Text.Json;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;
using OpenTP.Simulation.Timing;
using static OpenTP.Files.Tests.RseTestData;

namespace OpenTP.Files.Tests;

public sealed class ScienceTourFlightTests
{
	// Original PreBuilt/prebuilt.TPWS, BILZ+28 inflated, Science main context
	// at 0x19acfc. These fixture registry keys have no meaning in a different park.
	private static readonly ScienceTourFlight.Binding Registry = new( 6, 19, 39 );

	private static (ScienceTourFlight Flight, RseMachine Machine, Host Engine) Start(
		RseFile script, FlyingRideAngleCore? angle = null, FlyingRideBaseGround? ground = null )
	{
		var flight = new ScienceTourFlight( Registry, new FlyingRideMapRandomState( 0x12345678 ),
			(table, random) => new Host( table, random, angle, ground ) );
		var host = new FlyingRideRseTourAdapter( flight.Context, flight.Table, flight.Environment );
		return (flight, new RseMachine( script, tourHost: host ), (Host)flight.Environment);
	}

	private static T Persist<T>( T value ) => JsonSerializer.Deserialize<T>( JsonSerializer.Serialize( value ) )!;

	[Fact]
	public void GroundCheckpointRebindsSeatsWithoutConstructorOrSecondBoarding()
	{
		var script = BuildFile( [
			Opcode( RseOpcode.TOUR ), 1, 0,
			Opcode( RseOpcode.TOUR ), 3, Variable( 0 ),
			Opcode( RseOpcode.TOUR ), 3, Variable( 1 ),
			Opcode( RseOpcode.TOUR ), 14, 0, // A closed station flips the unloading cursor.
			Opcode( RseOpcode.ENDSLICE ),
			Opcode( RseOpcode.TOUR ), 4, Variable( 2 ),
			Opcode( RseOpcode.ENDSLICE ),
			Opcode( RseOpcode.TOUR ), 4, Variable( 2 ),
		], variableCount: 3 );
		var live = Start( script );
		Assert.Null( live.Flight.Capture().Image );
		Assert.False( live.Flight.ScriptDue( 5 ) );
		Assert.True( live.Flight.ScriptDue( 6 ) );
		Assert.True( live.Flight.ScriptDue( 14 ) );
		live.Machine.SetVar( 0, 31 );
		live.Machine.SetVar( 1, 42 );
		live.Machine.Advance( 0 );
		live.Flight.AfterScript( 40, 60 );
		var saved = Persist( live.Flight.Capture() );
		Assert.Equal( 625, Read( saved, 0x10 ) );
		Assert.Equal( 6, Read( saved, 0x50 ) );
		Assert.Equal( -2, Read( saved, 0xe8 ) );
		var resumed = Start( script );
		resumed.Machine.Restore( Persist( live.Machine.Capture() ) );
		int calls = 0;
		resumed.Flight.Restore( saved, visual =>
		{
			calls++;
			Assert.Equal( live.Engine.Attached.ToArray(), visual.Passengers );
			Assert.Equal( live.Flight.CurrentPose, visual.Pose );
			Assert.Equal( new ScienceTourFlight.Handles( 80, 0, 0 ), visual.Previous );
			return visual.Previous with { Model = 81 };
		} );
		Assert.Equal( 1, calls );
		Assert.Equal( 0, resumed.Engine.Created );
		Assert.Empty( resumed.Engine.Attached );
		Assert.Equal( 81, Read( resumed.Flight.Capture(), 0x11c ) );
		Assert.Equal( 80, Read( saved, 0x11c ) );
		Assert.Throws<InvalidOperationException>( () => resumed.Flight.Restore( saved, x => x.Previous ) );
		Array.Clear( saved.Image! );
		foreach ( int id in new[] { 42, 31 } )
		{
			resumed.Machine.Advance( 0 );
			Assert.Equal( id, resumed.Machine.GetVar( 2 ) );
		}
		Assert.Equal( 0, resumed.Flight.PassengerCount );
		resumed.Flight.Destroy();
		Assert.Equal( [81], resumed.Engine.Released );
		Assert.Null( resumed.Flight.Capture().Image );
	}

	[Fact]
	public void CorruptOrForeignImageIsRejectedBeforeBindingOrRandomConsumption()
	{
		var script = BuildFile( [Opcode( RseOpcode.TOUR ), 1, 0] );
		var live = Start( script );
		live.Machine.Advance( 0 );
		var saved = live.Flight.Capture();
		var copy = Start( script );
		int callbacks = 0;
		void Reject( ScienceTourFlight.Snapshot state )
		{
			Assert.Throws<InvalidDataException>( () => copy.Flight.Restore( state, visual =>
			{
				callbacks++;
				return visual.Previous;
			} ) );
		}
		Reject( saved with { Image = [] } );
		Reject( saved with { Owner = 0 } );
		Reject( saved with { Registry = Registry with { EntitySlot = 21 } } );
		Reject( saved with { Map = saved.Map with { MinX = -1 } } );
		foreach ( int address in new[] { 0x48, 0x54, 0x58, 0x5c, 0xdc, 0xe8, 0x138, 0xdc + 0xe4 } )
		{
			var damaged = Persist( saved );
			BinaryPrimitives.WriteInt32LittleEndian( damaged.Image!.AsSpan( address ), int.MinValue );
			Reject( damaged );
		}
		Assert.Equal( 0, callbacks );
		Assert.Equal( 0x12345678u, copy.Flight.Capture().Random );
		Assert.Null( copy.Flight.Capture().Image );
	}

	[Fact]
	public void ShippedScienceScriptResumesDuringCruiseAndReleasesAllSixExactlyOnce()
		=> RunScienceScript( false );

	[Fact]
	public void ScienceCruiseResumesOverShippedGroundWithoutSurfaceOwners()
		=> RunScienceScript( true );

	[Fact]
	public void StationBindingRejectsAnUnrelatedTourScript()
	{
		var script = BuildFile( [Opcode( RseOpcode.TOUR ), 1, 0] );
		var world = Start( script );
		Assert.Null( ScienceTourScript.Bind( new RseMachine( script ), world.Flight, null, () => 0 ) );
		Assert.Null( world.Flight.Capture().Image );
	}

	[Fact]
	public void BoundStationUsesParkDispatchAndResumesWithoutAnotherAdmission()
	{
		string? path = Environment.GetEnvironmentVariable( "OPENTPI_FLYINGRIDE_ANGLE_LIBRARY" );
		if ( string.IsNullOrEmpty( path ) || ScienceInstall() is not { } install ) return;
		using var angle = FlyingRideAngleCore.Load( path );
		using var wad = new WadArchive( Path.Combine( install, "Data", "levels", "science", "rides", "tourride.wad" ) );
		var script = new RseFile( new MemoryStream( wad.GetFile( "TourRide.RSE" ).GetData() ) );
		var ground = LoadGround( install );
		(ParkCalendarClock Clock, ScienceTourScript Session) Bind()
		{
			var clock = new ParkCalendarClock();
			var station = new RseMachine( script );
			station.Advance( 0.1, 50 ); // The fixed site is waiting for its purchase.
			var before = station.Capture();
			var flight = Start( script, angle, ground ).Flight;
			var session = ScienceTourScript.Bind( station, flight, null, () => clock.CurrentMilliseconds )!;
			Assert.Equal( JsonSerializer.Serialize( before ), JsonSerializer.Serialize( session.Machine.Capture() ) );
			clock.RideScriptTick += count => session.Step( count, 60 );
			clock.FlyingRideTick += flight.TickMovement;
			return (clock, session);
		}

		var (live, original) = Bind();
		var machine = original.Machine;
		machine.SetVar( "VAR_CAPACITY", 6 );
		machine.SetVar( "VAR_DURATION", 40 );
		machine.SetVar( "VAR_SPECIAL", 1 );
		live.Advance( 5 * 31 );
		Assert.Equal( 100d, machine.ElapsedMilliseconds );
		live.Advance( 31 );
		Assert.Equal( 348d, machine.ElapsedMilliseconds );
		int offered = 0;
		for ( int i = 0; i < 4000 && original.Flight.Phase != 3; i++ )
		{
			if ( offered < 6 && machine.GetVar( 0 ) == 0 ) machine.SetVar( 0, ++offered );
			live.Advance( 31 );
		}
		Assert.Equal( (3, 6), (original.Flight.Phase, original.Flight.PassengerCount) );
		live.Advance( 19 );
		var (copy, resumed) = Bind();
		copy.Restore( live.Turn );
		copy.RestorePhase( Persist( live.CapturePhase() ) );
		resumed.Machine.Restore( Persist( machine.Capture() ) );
		int reattached = 0;
		resumed.Flight.Restore( Persist( original.Flight.Capture() ), plane =>
		{
			reattached += plane.Passengers.Length;
			return plane.Previous;
		} );
		Assert.Equal( 6, reattached );
		var returned = new List<int>();
		for ( int i = 0; i < 3000 && returned.Count < 6; i++ )
		{
			live.Advance( 100 );
			copy.Advance( 100 );
			Assert.Equal( original.Flight.CurrentPose, resumed.Flight.CurrentPose );
			Assert.Equal( machine.InstructionPointer, resumed.Machine.InstructionPointer );
			Assert.Equal( machine.GetVar( 1 ), resumed.Machine.GetVar( 1 ) );
			if ( machine.GetVar( 1 ) == 0 ) continue;
			returned.Add( machine.GetVar( 1 ) );
			machine.SetVar( 1, 0 );
			resumed.Machine.SetVar( 1, 0 );
		}
		Assert.Equal( [6, 5, 4, 3, 2, 1], returned );
		Assert.Empty( ((Host)resumed.Flight.Environment).Attached );
		Assert.Equal( live.CapturePhase(), copy.CapturePhase() );
		Assert.Equal( original.Flight.Capture().Image, resumed.Flight.Capture().Image );
		Assert.Equal( JsonSerializer.Serialize( machine.Capture() ), JsonSerializer.Serialize( resumed.Machine.Capture() ) );
	}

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

	private static FlyingRideBaseGround LoadGround( string install )
	{
		using var archive = new WadArchive( Path.Combine( install, "Data", "levels", "science", "terrain.wad" ) );
		var field = TerrainHeightField.FromBytes( archive.GetFile( "base.MD2" ).GetData() );
		Assert.Equal( (96, 85), (field.Width, field.Depth) );
		return new FlyingRideBaseGround( field );
	}

	[Fact]
	public void ScienceGroundMatchesEveryNativeDistanceCostWithoutSurfaceOwners()
	{
		if ( ScienceInstall() is not { } install ) return;
		var ground = LoadGround( install );
		var surface = new BareMap( ground, new FlyingRideIslandTable() );
		var costs = new byte[96 * 85 * 4];
		for ( int z = 0; z < 85; z++ )
		for ( int x = 0; x < 96; x++ )
			BinaryPrimitives.WriteInt32LittleEndian( costs.AsSpan( (z * 96 + x) * 4 ),
				surface.Cost( x * 3000 + 1500, z * 3000 + 1500 ) );
		// tools/native_flyingride_science_ground.py, PC53, 006b4df0 through 0086fab0.
		Assert.Equal( "06EFA6CA1A960149CA13BA8F61D9A55596049C81434BD1B47887E3A711422D76",
			Convert.ToHexString( System.Security.Cryptography.SHA256.HashData( costs ) ) );
		Assert.Equal( 0, ground.ReadFallbackHeightTruncated( -10, 0 ) );
		Assert.Equal( 0, ground.ReadFallbackHeightTruncated( 960, 0 ) );
		Assert.Equal( 0, ground.ReadFallbackHeightTruncated( 0, 850 ) );
		Assert.Throws<ArgumentOutOfRangeException>( () => ground.ReadFallbackHeightTruncated( 5, 0 ) );
		Assert.Throws<ArgumentOutOfRangeException>( () => ground.ReadFallbackHeightTruncated( 0, float.NaN ) );
	}

	private static void RunScienceScript( bool useGround )
	{
		string? anglePath = Environment.GetEnvironmentVariable( "OPENTPI_FLYINGRIDE_ANGLE_LIBRARY" );
		if ( string.IsNullOrEmpty( anglePath ) ) return; // optional native x87 provider
		if ( ScienceInstall() is not { } install ) return;
		using var angle = FlyingRideAngleCore.Load( anglePath );
		using var archive = new WadArchive( Path.Combine( install, "Data", "levels", "science", "rides", "tourride.wad" ) );
		var bytes = archive.GetFile( "TourRide.RSE" ).GetData();
		Assert.Equal( "A0413F444D8E37C14DB5E340618626C632DDED517C0B7C5AAAAD3F521FB60271",
			Convert.ToHexString( System.Security.Cryptography.SHA256.HashData( bytes ) ) );
		var station = archive.GetFile( "tourride.MD2" ).GetData();
		Assert.True( new global::OpenTP.ModelFile( new MemoryStream( station ) ).TryGetMarker( station, 0x800, 99, out _ ) );
		var plane = archive.GetFile( "plane.MD2" ).GetData();
		var model = new global::OpenTP.ModelFile( new MemoryStream( plane ) );
		for ( int i = 1; i <= 10; i++ ) Assert.True( model.TryGetMarker( plane, 0x80, i, out _ ) );
		Assert.False( model.TryGetMarker( plane, 0x80, 11, out _ ) );

		var script = new RseFile( new MemoryStream( bytes ) );
		var ground = useGround ? LoadGround( install ) : null;
		var live = Start( script, angle, ground );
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
		var checkpoint = Persist( live.Flight.Capture() );
		var resumed = Start( script, angle, ground );
		resumed.Machine.Restore( Persist( live.Machine.Capture() ) );
		resumed.Flight.Restore( checkpoint, visual =>
		{
			Assert.Equal( live.Engine.Attached.ToArray(), visual.Passengers );
			return visual.Previous;
		} );
		var exited = new List<int>();
		int savedAt = tick;
		while ( ++tick < savedAt + 6000 && exited.Count < 6 )
		{
			Step( live.Flight, live.Machine );
			Step( resumed.Flight, resumed.Machine );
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
		if ( useGround )
		{
			Assert.True( live.Engine.Surface!.Heights.Count > 1 );
			Assert.True( resumed.Engine.Surface!.Heights.Count > 1 );
		}
		Assert.Equal( 0, resumed.Flight.PassengerCount );
		Assert.Equal( 0, resumed.Machine.GetVar( 5 ) );
		Assert.Equal( 0, resumed.Engine.Created );
		Assert.Equal( live.Flight.Capture().Image, resumed.Flight.Capture().Image );
		Assert.Equal( live.Flight.Capture().Random, resumed.Flight.Capture().Random );
		Assert.NotEqual( checkpoint.Random, resumed.Flight.Capture().Random );
		Assert.Equal( JsonSerializer.Serialize( live.Machine.Capture() ), JsonSerializer.Serialize( resumed.Machine.Capture() ) );
	}

	private static int Read( ScienceTourFlight.Snapshot state, int at )
		=> BinaryPrimitives.ReadInt32LittleEndian( state.Image!.AsSpan( at ) );

	// Sparse test memory matching the oracle's empty surface map, plus the active
	// flight's own island as a proximity obstacle when the script is running.
	private sealed class BareMap( FlyingRideBaseGround ground, FlyingRideIslandTable table )
		: IFlyingRideTerrainMemory, IFlyingRideTerrainServices
	{
		private const uint MapBase = 0x2000000, IslandBase = 0x2300000;
		private const FlyingRideNumericAdmission Precision = FlyingRideNumericAdmission.MaskedExceptionsPrecision53;
		public readonly HashSet<int> Heights = [];
		public int Cost( int x, int z ) => FlyingRideTerrainCore.GetDistanceCost( x, z, this, this, Precision );
		public int Height( int x, int z ) => FlyingRideTerrainCore.ReadTerrainHeightTruncated( x, z, this, this, Precision );
		public byte ReadByte( uint address )
		{
			if ( address >= IslandBase + 0x14 && address < IslandBase + 0x20 )
				return table[1]!.Image[(int)(address - IslandBase)];
			uint word = address & ~3u;
			uint value = word switch
			{
				0x9d94b4 => 96 * 3000, 0x9d94bc => 85 * 3000, 0x9d94b8 or 0x9d94c0 => 0,
				0xa2abe4 => 96, 0xa2ac44 => 85, 0xaa1484 => MapBase,
				0x93a238 => BitConverter.SingleToUInt32Bits( 10 ),
				0xb8ec28 when table[1] != null => IslandBase,
				>= 0xb8ec28 and < 0xb8edb4 => 0,
				>= MapBase + 0x120438 and < MapBase + 0x1c0438
					when (word - MapBase - 0x120438) % 40 is 4 or 8 => 0,
				_ => throw new InvalidOperationException( $"Unmapped test address {address:x8}" )
			};
			return unchecked((byte)(value >> (int)(8 * (address & 3))));
		}
		public int ReadFallbackHeightTruncated( float x, float z )
		{
			int h = ground.ReadFallbackHeightTruncated( x, z );
			Heights.Add( h );
			return h;
		}
		public ushort ReadCellObjectId( int x, int z ) => 0;
		public bool HasOriginOverride( uint obj ) => throw new InvalidOperationException();
		public uint ReadObjectDefinition( uint obj ) => throw new InvalidOperationException();
		public void MissingTrackMesh() => throw new InvalidOperationException();
	}

	// Explicit test world only. Synthetic station, map bounds, idle animation.
	// Science's actual EventMap first slice resolves both 0 and 10 to sound 0.
	private sealed class Host( FlyingRideIslandTable table, FlyingRideMapRandomState random, FlyingRideAngleCore? angle,
		FlyingRideBaseGround? ground )
		: FlyingRideProvenServicesEnvironment( table, random, FlyingRideNumericAdmission.MaskedExceptionsPrecision53 )
	{
		public int Created;
		public readonly List<int> Released = [];
		public readonly List<ScienceTourFlight.Passenger> Attached = [];
		public readonly BareMap? Surface = ground == null ? null : new( ground, table );
		public override FlyingRideNavigationMap Map => Surface == null
			? new( 0, 300000, 0, 300000, 100, 100 ) : new( 0, 96 * 3000, 0, 85 * 3000, 96, 85 );
		public override int ResolveConstructionPart( int asset, int category, int ordinal )
		{
			Assert.Equal( (39, 0x800, 99), (asset, category, ordinal) );
			return 5; // Native model part for (0x800, 99) in Science tourride.MD2.
		}
		public override FlyingRideTourPosition ReadConstructionPosition( int asset, int part )
		{
			Assert.Equal( (39, 5), (asset, part) );
			return new( 200.9f, 3.9f, 200.9f );
		}
		public override int ReadConstructionAngle( int asset ) => 90;
		public override FlyingRideIslandState AllocateIslandImage() => new();
		public override int AtanScaledTruncated( int z, int x, uint scale )
			=> (angle ?? throw new InvalidOperationException()).AtanScaledTruncated( z, x, scale, 0x027f );
		public override int GetDistanceCost( int x, int z ) => Surface?.Cost( x, z ) ?? 0;
		public override int ReadTerrainHeightTruncated( int x, int z ) => Surface?.Height( x, z ) ?? 0;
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
		public override void FreeIslandImage( FlyingRideIslandState image ) { }
		public override void ReleaseModel( int handle ) => Released.Add( handle );
		public override int AdjustResource( int handle, int resource, int amount ) => throw new InvalidOperationException();
		public override int MoveResource( int handle, int x, int y, int z ) => throw new InvalidOperationException();
		public override int CreateController( int type, int x, int y, int z, int flags ) => throw new InvalidOperationException();
		public override void PlayModeSound( int x, int y, int z ) => throw new InvalidOperationException();
	}
}
