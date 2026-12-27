using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using Godot;
using OpenTP.Simulation.Rides;

// NativeBumperWorld runs the arenas and closed circuits in one shared pool.
// Supplemental models are templates, drawn once per active vehicle.
public partial class LevelLoader
{
	private ParkBumpers? _bumpers;

	private ParkBumpers Bumpers
	{
		get
		{
			if ( _bumpers == null || !IsInstanceValid( _bumpers ) || _bumpers.IsQueuedForDeletion() )
				AddChild( _bumpers = new ParkBumpers { Name = "bumpers", Level = this } );
			return _bumpers;
		}
	}

	// Observing a save must not create an arena or consume a random seed.
	internal ParkBumpers.Checkpoint? CaptureBumpers()
		=> _bumpers != null && IsInstanceValid( _bumpers ) && !_bumpers.IsQueuedForDeletion() ? _bumpers.Capture() : null;

	internal void RestoreBumpers( ParkBumpers.Checkpoint checkpoint ) => Bumpers.Restore( checkpoint );

	// 005df9b0 -> 006b0c00 changes context +c0 only. A setting changed
	// between saves is also replayed by ParkVisitors.Restore via SetSpeed.
	internal void SetCircuitSpeed( Node3D root, int speed )
	{
		if ( IsWorldPark && KartTrackOf( root ) != null )
			root.GetChildren().OfType<GodotRideVM>().FirstOrDefault( vm => vm.TakesPassengers )?.QueueCircuitSpeed( speed );
		else if ( IsCircuitSite( root ) )
			root.GetNodeOrNull<GodotRideVM>( $"{root.Name}_rse" )?.QueueCircuitSpeed( speed );
	}

	internal void PublishCircuitSpeed( Node3D root, int speed )
	{
		if ( _bumpers != null && IsInstanceValid( _bumpers ) && !_bumpers.IsQueuedForDeletion() )
			_bumpers.PublishCircuitSpeed( root, speed );
	}

	internal bool IsFantasyBugs( TpiObjectInfo info ) =>
		IsWorldPark && CurrentLevel == "fantasy" && info is
		{ Id: 4140, HasQueue: true, IsSpecial: false, Bumper: { WhichTrackType: 0, BumperType: -11 }, SupplementalMeshes.Length: 1 };

	// Only the internal simulation template is shared. The SAM keeps -11.
	internal int ArenaController( TpiObjectInfo info ) => IsFantasyBugs( info ) ? -6 : BumperController( info );

	/// <summary>The settings of a ride whose arena is ported, else null.</summary>
	internal TpiObjectInfo? ArenaRide( Node3D attraction )
	{
		if ( _objectCatalog.Get( attraction.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata is not
			{ Bumper: { } bumper, SupplementalMeshes.Length: > 0 } info ) return null;
		if ( bumper.WhichTrackType != 0 )
		{
			// Jungle GoKarts.RSE words 15..189 issue the same 17 BUMP calls
			// as Inc Scarabs. Wait for the placed instance's closed circuit.
			if ( IsWorldKart( info ) ) return KartTrackOf( attraction )?.Type == BumperController( info ) ? info : null;
			if ( !info.IsSpecial || !IsCircuitSite( attraction ) ||
				(info.Id, bumper.WhichTrackType, bumper.BumperType) is not ((3150, 1, -4) or (1160, 2, -5)) ||
				bumper.BumperType == -4 && info.SupplementalMeshes.Length < 4 ) return null;
			return KartTrackOf( attraction )?.Type == bumper.BumperType ? info : null;
		}
		return bumper.BumperType switch
		{
			-1 or -3 or -6 or -14 => info,
			-11 when IsLakeRide( attraction ) || IsFantasyBugs( info ) => info,
			-15 when info.Id == 3140 && info.IsSpecial && IsScorpionRide( attraction ) => info,
			_ => null
		};
	}

	internal bool HasArena( Node3D attraction ) => attraction.HasMeta( "footprint" ) && ArenaRide( attraction ) != null;

	internal int? Bump( Node3D attraction, int command, int value )
	{
		if ( HasArena( attraction ) ) return Bumpers.Call( attraction, command, value );
		// 006a9925 reads the closure flag at ride +34 even before a circuit exists.
		return command == 5 && IsCircuitSite( attraction ) ? 0 : null;
	}

	internal bool TryGetArenaRider( Node3D attraction, int person, out Vector3 global, out RiderView.Seat? seatFrame )
	{
		global = default;
		seatFrame = null;
		if ( _jurassic.TryGetValue( attraction, out var birds ) && birds.Rider( person, out global, out seatFrame ) ) return true;
		if ( _plane != null && _plane.Rider( attraction, person, out global ) ) return true;
		return _bumpers != null && IsInstanceValid( _bumpers ) && _bumpers.TryGetRider( attraction, person, out global, out seatFrame );
	}
}

/// <summary>Ticks the arenas at the game's 31 ms and keeps one mesh per vehicle.</summary>
public sealed partial class ParkBumpers : Node3D
{
	private const double TickSeconds = 0.031;
	// The templates' native tile (x, y) is grid tile (y + 4, x), as for the visitors.
	private const int ColumnShift = 4;

	private sealed record VehicleModel( MeshInstance3D? Template, OpenTP.ModelFile? Model, byte[]? Bytes )
	{
		private readonly Dictionary<int, (Transform3D Frame, uint Flags)?> _seats = [];

		public (Transform3D Frame, uint Flags)? Seat( int number )
		{
			if ( !_seats.TryGetValue( number, out var seat ) )
			{
				if ( Model != null && Bytes != null && Model.TryGetMarkerTransform( Bytes, 0x80, number, out var marker, out uint flags ) )
					seat = (LevelLoader.ConvertGamePlacementToGodotTransform( marker ), flags);
				_seats[number] = seat;
			}
			return seat;
		}
	}

	private sealed class Arena( Node3D root, NativeBumperWorld.Ride ride, TpiObjectInfo info )
	{
		public readonly Node3D Root = root;
		public readonly NativeBumperWorld.Ride Ride = ride;
		public readonly TpiObjectInfo Info = info;
		public readonly VehicleModel[] Models = new VehicleModel[ride.ModelCount];
		public bool? CircuitAnimation;
		public int? PendingSpeed;
		public Vector3[]? Surface;
	}

	internal LevelLoader Level { get; init; } = null!;
	private readonly NativeBumperWorld _world = new( new OpenTP.Simulation.Staff.ParkMapRandom(
		unchecked((uint)System.DateTime.Now.Ticks) ) );
	private readonly Dictionary<ulong, Arena> _arenas = [];
	private readonly Dictionary<NativeBumperWorld.Vehicle, Node3D> _boats = [];
	private double _sinceTick;
	internal bool HasTrackSpace( NativeKartTrack track ) => _world.HasTrackSpace( track );
	private bool _speedQueued;

	internal void PublishCircuitSpeed( Node3D root, int speed )
	{
		if ( !_arenas.TryGetValue( root.GetInstanceId(), out var arena ) || arena.Ride.Track == null ) return;
		// If the slider moves twice before the tick, only its last value survives.
		arena.PendingSpeed = speed == arena.Ride.SpeedPercent ? null : speed;
		_speedQueued |= arena.PendingSpeed.HasValue;
	}

	// Native pool indices belong to this world. Godot node IDs do not survive
	// travel or process restart. The anchor and SAM type identify the placed root.
	internal sealed record Binding( int Index, int TypeId, int AnchorX, int AnchorY, int? VisitorRide,
		GodotRideVM.Checkpoint? StandaloneScript, long Built, RideStatus Status,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )] bool? CircuitAnimation = null );
	internal sealed record Checkpoint( NativeBumperWorld.Snapshot World, double SinceTick, Binding[] Bindings );

	internal Checkpoint Capture()
	{
		var placed = Level.Placed().ToDictionary( item => item.Root.GetInstanceId() );
		var bindings = new List<Binding>();
		var snapshot = _world.Capture();
		NativeBumperWorld? pending = null;
		foreach ( var (id, arena) in _arenas.OrderBy( pair => pair.Value.Ride.Index ) )
		{
			if ( !placed.TryGetValue( id, out var item ) )
			{
				// A demolition can precede _Process. Apply its pending removal to
				// a private copy only. The visitor dispatcher handles the dismissal.
				if ( pending == null )
				{
					pending = new NativeBumperWorld( new OpenTP.Simulation.Staff.ParkMapRandom( snapshot.Random ) );
					pending.Restore( snapshot );
				}
				pending.Remove( pending[arena.Ride.Index]! );
				continue;
			}

			int? visitorRide = Level.Visitors?.RideAt( arena.Root )?.Id;
			// Before the queue first connects SyncRides does not own this RSE.
			var script = visitorRide == null ? PassengerScript( arena.Root )?.CaptureScript() : null;
			bindings.Add( new( arena.Ride.Index, item.Object.Id, item.Anchor.X, item.Anchor.Y, visitorRide,
				script, item.Built, Level.GetRideStatus( arena.Root ), arena.CircuitAnimation ) );
		}
		return new( pending?.Capture() ?? snapshot, _sinceTick, [.. bindings] );
	}

	private static GodotRideVM? PassengerScript( Node3D root )
		=> root.GetChildren().OfType<GodotRideVM>().FirstOrDefault( vm => vm.TakesPassengers );

	internal static void Validate( Checkpoint checkpoint )
	{
		if ( !double.IsFinite( checkpoint.SinceTick ) || checkpoint.SinceTick < 0 || checkpoint.SinceTick >= TickSeconds ||
			checkpoint.Bindings == null || checkpoint.World == null )
			throw new InvalidDataException( "Incomplete bumper checkpoint." );
		NativeBumperWorld.Validate( checkpoint.World );
		var indices = checkpoint.World.Rides.Select( ride => ride.Index ).ToHashSet();
		var anchors = new HashSet<(int, int)>();
		var rides = new HashSet<int>();
		foreach ( var b in checkpoint.Bindings )
			if ( b == null || !indices.Remove( b.Index ) || !anchors.Add( (b.AnchorX, b.AnchorY) ) ||
				!Enum.IsDefined( b.Status ) || b.VisitorRide is int id && !rides.Add( id ) ||
				b.CircuitAnimation.HasValue && b.TypeId is not (1160 or 2160 or 3150 or 3160 or 4160) ||
				(b.VisitorRide == null) != (b.StandaloneScript != null) )
				throw new InvalidDataException( "Invalid bumper binding." );
		if ( indices.Count != 0 )
			throw new InvalidDataException( "Bumper arena without a placed object." );
	}

	internal void Restore( Checkpoint checkpoint )
	{
		// ReadCheckpoint validated the graph before the old park was unloaded.
		// Resolve every new root before publishing the vehicle pools.
		var placed = Level.Placed().ToDictionary( item => (item.Anchor.X, item.Anchor.Y) );
		var rides = checkpoint.World.Rides.ToDictionary( ride => ride.Index );
		var roots = new List<(Binding Binding, Node3D Root, TpiObjectInfo Info, GodotRideVM Vm)>();
		foreach ( var b in checkpoint.Bindings )
		{
			if ( !placed.TryGetValue( (b.AnchorX, b.AnchorY), out var item ) || item.Object.Id != b.TypeId ||
				b.CircuitAnimation.HasValue && b.TypeId == 3150 && !Level.IsWorldPark ||
				Level.ArenaRide( item.Root ) is not { } info || Level.ArenaController( info ) != rides[b.Index].Type ||
				rides[b.Index].Track is { } saved && (Level.KartTrackOf( item.Root ) is not { } track ||
					track.Platform != saved.Station || !track.Sections.Select( s => s.Tile ).SequenceEqual( saved.Path )) ||
				PassengerScript( item.Root ) is not { } vm ||
				b.VisitorRide is int id && Level.Visitors?.RideAt( item.Root )?.Id != id )
				throw new InvalidDataException( $"Unmatched bumper arena {b.TypeId} at {b.AnchorX},{b.AnchorY}." );
			roots.Add( (b, item.Root, info, vm) );
		}

		_world.Restore( checkpoint.World );
		_sinceTick = checkpoint.SinceTick;
		foreach ( var (b, root, info, vm) in roots )
		{
			if ( b.StandaloneScript != null )
			{
				root.SetMeta( "built_at_ticks", b.Built );
				Level.SetRideStatus( root, b.Status );
				vm.RestoreScript( b.StandaloneScript );
			}
			var arena = Attach( root, _world[b.Index]!, info );
			if ( b.CircuitAnimation is bool running )
			{
				arena.CircuitAnimation = running;
				Level.SetCircuitAnimation( root, running );
			}
		}
		Draw( (float)(_sinceTick / TickSeconds) );
	}

	// 00694caf..00694efa. ColObjects is ordered. Coincident circles are
	// separate entries and the first containing the start owns the boat.
	private NativeBumperWorld.Ride? ReadLake( Node3D root )
	{
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		string path = $"levels/{Level.CurrentLevel}/rides/{root.Name}.wad/bumper.sam";
		if ( !fs.FileExists( path ) ) return null;
		using var file = fs.OpenRead( path );
		var sam = new OpenTP.SettingsFile( file );
		static int Units( int x ) => (int)(x * (double)307.2f);
		int Read( string key ) => int.TryParse( sam[key], out int n ) && n >= 0 && n <= 512 ? n : -1;
		int sx = Read( "Info.StartX" ), sy = Read( "Info.StartY" );
		if ( sx < 0 || sy < 0 ) return null;
		var circles = new List<(int, int, int)>();
		var buoys = new List<(int, int)>();
		for ( int i = 0; ; ++i )
		{
			if ( i >= 64 ) return null;
			int x = Read( $"ColObjects[{i}].X" );
			if ( x == 512 ) break;
			int y = Read( $"ColObjects[{i}].Y" ), r = Read( $"ColObjects[{i}].Rad" );
			if ( x < 0 || y < 0 || r < 1 ) return null;
			circles.Add( (Units( x ), Units( y ), Units( r )) );
		}
		for ( int i = 0; ; ++i )
		{
			if ( i >= 64 ) return null;
			int x = Read( $"Buoys[{i}].X" );
			if ( x == 512 ) break;
			int y = Read( $"Buoys[{i}].Y" );
			if ( x < 0 || y < 0 ) return null;
			buoys.Add( (Units( x ), Units( y )) );
		}
		return _world.CreateSpecial( -11, Units( sx ), Units( sy ), circles, buoys );
	}

	private Arena? Find( Node3D root )
	{
		if ( _arenas.TryGetValue( root.GetInstanceId(), out var arena ) )
			return arena;
		if ( Level.ArenaRide( root ) is not { } info )
			return null;

		var cells = root.GetMeta( "footprint" ).AsGodotArray<Vector2I>();
		int middleX = (cells.Min( c => c.Y ) + cells.Max( c => c.Y ) + 1) * NativeBumperWorld.UnitsPerTile / 2;
		int middleY = (cells.Min( c => c.X ) + cells.Max( c => c.X ) + 1 - 2 * ColumnShift) * NativeBumperWorld.UnitsPerTile / 2;
		int controller = Level.ArenaController( info );
		var ride = controller switch
		{
			-4 or -5 when Level.KartTrackOf( root ) is { } track => _world.CreateTrack( track,
				track.Type == -4 ? new NativeScarabTrack( track ).Buoys.Take( NativeScarabTrack.GridSize ).ToArray() : null ),
			-4 or -5 => null,
			-6 when Level.IsFantasyBugs( info ) => _world.CreateFantasyBugs( middleX - 0x600, middleY - 0x600 ),
			-11 => ReadLake( root ),
			// 00669aa0: the 6x6 north-facing Scorpions SAM starts at (2,3)
			// from its minimum corner. Create applies 00694be0's (0xc00,0x800).
			-15 => _world.Create( -15, middleX - NativeBumperWorld.UnitsPerTile, middleY ),
			_ => _world.Create( controller, middleX - 0x600, middleY - 0x600 )
		};
		if ( ride == null )
			return null;
		int initial = info.Upgrades.FirstOrDefault()?.InitSpeed is > 0 and var speed ? speed : 50;
		_world.SetSpeed( ride, ride.Track == null ? initial : Level.Visitors?.SpeedOf( root ) ?? initial );

		return Attach( root, ride, info );
	}

	private Arena Attach( Node3D root, NativeBumperWorld.Ride ride, TpiObjectInfo info )
	{
		var arena = new Arena( root, ride, info );
		var templates = root.FindChildren( "*", "MeshInstance3D", true, false ).OfType<MeshInstance3D>().ToArray();
		var wad = root.GetMeta( "dbg_catalog_wad", "" ).AsString();
		var folder = $"levels/{Level.CurrentLevel}/{root.GetMeta( "dbg_catalog_subdir", "rides" ).AsString()}/{wad}.wad";
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		// 0069a59d..0069a5d9 selects a supplemental mesh by vehicle.Model.
		// The four Scarabs have distinct models. One ring carries up to five visitors.
		// World 005458f9 copies model base +14 and count +18. Space and
		// Fantasy put the shadow first. Keep the shared controller's saved
		// slots 0..3, and resolve the real mesh and its seat together.
		var (first, count) = (Level.IsWorldPark, info.Bumper?.BumperType) switch
		{
			(true, -9) => (1, 4),
			(true, -10) => (1, 1),
			_ => (0, arena.Models.Length)
		};
		for ( int i = 0; i < arena.Models.Length; i++ )
		{
			if ( i >= count ) { arena.Models[i] = arena.Models[i % count]; continue; }
			var name = info.SupplementalMeshes[first + i];
			var template = templates.FirstOrDefault( node =>
				node.GetMeta( "dbg_model", "" ).AsString().Equals( name, StringComparison.OrdinalIgnoreCase ) );
			if ( template == null )
				GD.PushWarning( $"[Bumpers] '{root.Name}': no mesh '{name}', vehicles are not drawn" );
			else template.Visible = false;
			var path = $"{folder}/{name}";
			byte[]? bytes = fs.FileExists( path ) ? fs.ReadAllBytes( path ) : null;
			arena.Models[i] = new( template, bytes == null ? null : new OpenTP.ModelFile( new MemoryStream( bytes ) ), bytes );
		}

		_arenas.Add( root.GetInstanceId(), arena );
		if ( info.Bumper?.BumperType == -9 ) SyncTeleports( root );
		return arena;
	}

	internal void SyncTeleports( Node3D root )
	{
		if ( _arenas.TryGetValue( root.GetInstanceId(), out var arena ) && arena.Info.Bumper?.BumperType == -9 &&
			root.GetNodeOrNull<CircuitLayout>( "Circuit" ) is { } route )
			NativeBumperWorld.ConfigureTeleports( arena.Ride,
				route.Addons.Where( a => a.TypeId == 3500 ).Select( a => a.Section ) );
	}

	/// <summary>The BUMP calls of the ride script (006a9804).</summary>
	public int? Call( Node3D root, int command, int value )
	{
		if ( Find( root ) is not { } arena )
			return command == 5 && Level.IsCircuitSite( root ) ? 0 : null;
		foreach ( var model in arena.Models )
			if ( model.Template is { Visible: true } template ) template.Visible = false;
		var ride = arena.Ride;
		switch ( command )
		{
			case 1: return _world.Board( ride, value ) ? 1 : 0;
			case 2: return _world.TakeLeaver( ride );
			case 3: _world.Start( ride ); break;
			case 4: return _world.AddVehicle( ride ) != null ? 1 : 0;
			case 5 when ride.Track != null: return 1;
			case 6: _world.Close( ride ); break;
			case 7: _world.Open( ride ); break;
			case 8: ride.Condition = value != 0 ? 2 : 0; break;
			case 9: ride.Condition = value != 0 ? 1 : 0; break;
			case 10: _world.KillAll( ride ); break;
			case 11: return ride.Vehicles;
			case 12: return _world.Seat( ride ) ? 1 : 0;
			case 13: ride.Duration = value * 30; return value;
			// 006a9a6a hands the negated argument over as it is.
			case 14: ride.Duration = -value; return value;
			case 16: return _world.RemoveVehicle( ride ) ? 1 : 0;
			// 006a9aba..006a9b25 toggles the two section animation passes.
			// 0066a4d4 / 0066a7d9 issue command 5 for true and 12 for false.
			case 17 when ride.Type == -5 || arena.Info.Bumper?.BumperType == -9:
				bool running = value == 0;
				if ( arena.CircuitAnimation != running )
				{
					arena.CircuitAnimation = running;
					Level.SetCircuitAnimation( root, running );
				}
				break;
			default: return null;
		}

		return 0;
	}

	public override void _Process( double delta )
	{
		if ( Level.HoldingRestoredFrame ) return;
		foreach ( var (id, arena) in _arenas.Where( pair => !IsInstanceValid( pair.Value.Root ) ||
			pair.Value.Root.IsQueuedForDeletion() ).ToList() )
		{
			_world.Remove( arena.Ride );
			_arenas.Remove( id );
		}

		_sinceTick = System.Math.Min( _sinceTick + delta, 8 * TickSeconds );
		for ( ; _sinceTick >= TickSeconds; _sinceTick -= TickSeconds )
		{
			_world.Tick();
			// 006a5087..8c / 006a5bbc..c1: movement precedes the script
			// broadcast. Preserve that order even if the VM node processed first.
			if ( !_speedQueued ) continue;
			_speedQueued = false;
			foreach ( var arena in _arenas.Values )
			{
				if ( arena.PendingSpeed is not int speed ) continue;
				_world.SetSpeed( arena.Ride, speed );
				arena.PendingSpeed = null;
			}
		}
		Draw( (float)(_sinceTick / TickSeconds) );
	}

	private void Draw( float alpha )
	{
		if ( !Level.TryGetParkGround( out int minColumn, out int minRow, out _, out _, out _ ) )
			return;
		var alive = new HashSet<NativeBumperWorld.Vehicle>();
		foreach ( var vehicle in _world.Slots )
		{
			if ( vehicle == null || _arenas.Values.FirstOrDefault( a => a.Ride == vehicle.Ride ) is not { } arena ||
				arena.Models[vehicle.Model].Template is not { } template )
				continue;
			alive.Add( vehicle );
			float? previousY = null;
			if ( !_boats.TryGetValue( vehicle, out var boat ) )
			{
				boat = new Node3D { Name = $"boat_{vehicle.Slot}" };
				var mesh = (MeshInstance3D)template.Duplicate();
				mesh.Transform = Transform3D.Identity;
				mesh.Visible = true;
				boat.AddChild( mesh );
				AddChild( boat );
				_boats.Add( vehicle, boat );
			}
			else if ( arena.Ride.Track != null && Level.IsWorldPark ) previousY = boat.GlobalPosition.Y;

			// 00695b70 draws each vehicle its velocity ahead by the time since the tick.
			float x = (vehicle.X + vehicle.Vx * alpha) / NativeBumperWorld.UnitsPerTile;
			float y = (vehicle.Y + vehicle.Vy * alpha) / NativeBumperWorld.UnitsPerTile;
			// CircuitStation and DrawCircuit use coordinates relative to the park origin.
			if ( arena.Ride.Track == null )
			{
				x -= minRow;
				y += ColumnShift - minColumn;
			}
			var local = new Vector3( x * TileGrid.TileWorldSize, 0, -y * TileGrid.TileWorldSize );
			var global = Level.GlobalTransform * local;
			global.Y = arena.Root.GlobalPosition.Y;
			boat.GlobalTransform = Float( arena, vehicle, global, previousY );
			if ( arena.Info.Bumper?.BumperType == -9 ) boat.Visible = !vehicle.HiddenByTeleport;
		}

		foreach ( var (vehicle, boat) in _boats.Where( pair => !alive.Contains( pair.Key ) ).ToList() )
		{
			boat.QueueFree();
			_boats.Remove( vehicle );
		}
	}

	// 00695b70: the yaw is the heading less half a turn; the height and tilt come from the
	// surface of the ride's model, sampled a vehicle radius ahead, behind and to each side.
	// Not ported: the bob of the type -1 boats.
	private Transform3D Float( Arena arena, NativeBumperWorld.Vehicle vehicle, Vector3 at, float? previousY )
	{
		var yaw = new Basis( Vector3.Up, Mathf.Pi - vehicle.Heading * Mathf.Tau / 512 );
		var route = arena.Ride.Track != null && Level.IsWorldPark
			? arena.Root.GetNodeOrNull<CircuitLayout>( "Circuit" ) : null;
		if ( arena.Ride.Track != null && route == null )
		{
			// Inc uses its own deck and water heights.
			// Sampling the station building would lift the vehicle onto its roof.
			at.Y = Level.CircuitSurfaceY( arena.Root, at );
			return new Transform3D( yaw, at );
		}
		var reach = (float)arena.Ride.VehicleRadius / NativeBumperWorld.UnitsPerTile * TileGrid.TileWorldSize;
		var ahead = yaw * Vector3.Back * reach;
		var side = yaw * Vector3.Right * reach;
		if ( route == null ) arena.Surface ??= Surface( arena.Root );
		// World 005468eb..00546969 uses the radius and the mean of four
		// samples, also while crossing the station or accessory boundary.
		float Height( Vector3 offset ) => route != null
			? Level.WorldCircuitY( route, at + offset, at.Y, previousY )
			: SurfaceHeight( arena.Surface!, at + offset ) ?? at.Y;
		float front = Height( ahead ), back = Height( -ahead ), right = Height( side ), left = Height( -side );
		at.Y = (front + back + right + left) / 4;
		var forward = 2 * ahead + Vector3.Up * (front - back);
		var across = 2 * side + Vector3.Up * (right - left);
		var up = forward.Cross( across ).Normalized();
		var tilt = up.Y > 0 ? new Basis( new Quaternion( Vector3.Up, up ) ) : Basis.Identity;
		return new Transform3D( tilt * yaw, at );
	}

	// The triangles of the ride's model, without the vehicle template.
	private static Vector3[] Surface( Node3D root )
		=> root.FindChildren( "*", "MeshInstance3D", true, false ).OfType<MeshInstance3D>()
			.Where( node => node.Visible && node.Mesh != null && node.GetMeta( "dbg_model", "" ).AsString().Length > 0 )
			.SelectMany( node => node.Mesh.GetFaces().Select( vertex => node.GlobalTransform * vertex ) )
			.ToArray();

	internal static float? SurfaceHeight( Vector3[] triangles, Vector3 at, bool firstHit = false )
	{
		float? height = null;
		var from = new Vector3( at.X, at.Y + 1000, at.Z );
		for ( int i = 0; i + 2 < triangles.Length; i += 3 )
		{
			var hit = Geometry3D.RayIntersectsTriangle( from, Vector3.Down, triangles[i], triangles[i + 1], triangles[i + 2] );
			if ( hit.VariantType == Variant.Type.Nil )
				hit = Geometry3D.RayIntersectsTriangle( from, Vector3.Down, triangles[i], triangles[i + 2], triangles[i + 1] );
			// World 00451342 and 004515e8 stop on the first marked face for tag 0x0f.
			if ( firstHit && hit.VariantType != Variant.Type.Nil ) return hit.AsVector3().Y;
			if ( hit.VariantType != Variant.Type.Nil && !(hit.AsVector3().Y <= height) )
				height = hit.AsVector3().Y;
		}

		return height;
	}

	/// <summary>Where a person aboard sits: the seat marker of the vehicle's model.</summary>
	public bool TryGetRider( Node3D root, int person, out Vector3 global, out RiderView.Seat? seatFrame )
	{
		global = default;
		seatFrame = null;
		if ( !_arenas.TryGetValue( root.GetInstanceId(), out var arena ) )
			return false;
		foreach ( var (vehicle, boat) in _boats )
		{
			int seat = vehicle.Ride == arena.Ride ? vehicle.Riders.IndexOf( person ) : -1;
			if ( seat < 0 )
				continue;
			if ( vehicle.HiddenByTeleport ) return false;
			if ( arena.Models[vehicle.Model].Seat( seat + 1 ) is not { } marker ) return false;
			var frame = boat.GlobalTransform * marker.Frame;
			global = frame.Origin;
			seatFrame = new RiderView.Seat( frame.Basis, marker.Flags );
			return true;
		}

		return false;
	}
}
