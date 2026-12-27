using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenTP.Simulation.Advisor;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;
using OpenTP.Simulation.Timing;
using OpenTP.Simulation.Research;

public sealed partial class ParkVisitors
{
	// An entrance and an object type survive a reload. A Godot instance ID does not.
	private sealed record AttractionState( NativeCell Entrance, NativeCell Path, int TypeId, NativeRide.Snapshot Ride, int Speed,
		long Built, RideStatus Status, GodotRideVM.Checkpoint? Script, Counter.State? Counter, Coaster.State? Train );

	private sealed record Checkpoint( ParkCalendarClock.Phase Clock, NativeVisitors.Snapshot Visitors, NativeArrival.Snapshot Arrival,
		int Vehicle, GodotRideVM.Checkpoint? Transport, GodotRideVM.Checkpoint? Gate,
		int NextRide, AttractionState[] Rides, int Sales, ResearchLab.Snapshot? Research,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )] ParkBumpers.Checkpoint? Bumpers = null,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )] IncParkAdvisor.Snapshot? Advisor = null,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )] GodotRideVM.Checkpoint? UnlinkedFlight = null,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingDefault )] int WorldAdmissions = 0,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )] int[]? WorldAdmissionMonths = null );

	// SetupParkAdvisor runs after the entrance script and the clock have been restored.
	internal IncParkAdvisor.Snapshot? RestoredAdvisor { get; private set; }

	public bool ResearchDone( int objectId ) => Research.IsDone( objectId );
	public long ResearchPaid => Research.Paid;
	public int ProjectPercent( int team ) => Research.Project( team )?.Percent ?? -1;

	internal JsonElement? CaptureEmployee( ushort id ) => _visitors.CaptureStaff( id ) is { } worker
		? JsonSerializer.SerializeToElement( worker ) : null;

	internal static NativeVisitors.StaffSnapshot ReadEmployee( JsonElement json )
	{
		var worker = json.Deserialize<NativeVisitors.StaffSnapshot>() ?? throw new InvalidDataException( "Missing employee." );
		NativeVisitors.ValidateStaff( worker );
		return worker;
	}

	internal void ResumeEmployees( Dictionary<ushort, NativeVisitors.StaffSnapshot> workers )
	{
		if ( workers.Count == 0 ) return;
		SyncStaff();
		foreach ( var (id, worker) in workers.OrderByDescending( w => w.Value.ChainIndex ) )
			_visitors.RestoreStaff( id, worker );
	}

	internal JsonElement CaptureCheckpoint()
	{
		var attractions = _attractions.Values.Select( a => new AttractionState(
			a.Ride.Queue.Entrance, a.Ride.Queue.Path, a.TypeId, a.Ride.Capture(), a.Speed,
			a.Root.GetMeta( "built_at_ticks", 0L ).AsInt64(), _level.GetRideStatus( a.Root ),
			a.Script?.CaptureScript(), a.Counter?.Capture(), a.Coaster?.Capture() ) ).ToArray();
		return JsonSerializer.SerializeToElement( new Checkpoint( _level.Calendar.CapturePhase(), _visitors.Capture(), _arrival.Capture(),
			_vehicle, _vehicle == 0 ? null : _vehicles[_vehicle - 1]?.CaptureScript(),
			_level.EntranceGate?.CaptureScript(), _nextRide, attractions, Sales, Research.Capture(), _level.CaptureBumpers(),
			_level.CaptureAdvisor(), attractions.Any( a => a.TypeId == 1170 ) ? null : _level.ScienceStation?.CaptureScript(),
			WorldAdmissions, WorldHistory.Capture() ) );
	}

	internal static void ValidateCheckpoint( JsonElement json ) => ReadCheckpoint( json );

	private static Checkpoint ReadCheckpoint( JsonElement json )
	{
		if ( json.Deserialize<Checkpoint>() is not { Clock: not null, Visitors: not null, Arrival: not null, Rides: not null } s ||
			s.WorldAdmissions < 0 || s.NextRide < 1 || s.Vehicle is < 0 or > 3 || (s.Vehicle == 0) != (s.Transport == null) ||
			s.Arrival.Aboard < 0 || s.Clock.Milliseconds < 0 || !double.IsFinite( s.Clock.Milliseconds ) )
			throw new InvalidDataException( "Incomplete park visitors." );
		WorldAdmissionHistory.Validate( s.WorldAdmissionMonths, s.WorldAdmissions );
		NativeVisitors.Validate( s.Visitors );
		if ( s.Research != null ) ResearchLab.Validate( s.Research );
		if ( s.Advisor != null ) IncParkAdvisor.Validate( s.Advisor );
		var people = s.Visitors.People.ToDictionary( p => p.Id );
		var queued = new HashSet<int>();
		var ids = new HashSet<int>();
		var doors = new HashSet<(NativeCell, int)>();
		foreach ( var a in s.Rides )
		{
			if ( a?.Ride?.Queue == null || !Enum.IsDefined( a.Status ) || !doors.Add( (a.Entrance, a.TypeId) ) ||
				a.Ride.Upgrade.Level > 2 || a.Ride.Upgrade.Requested != (a.Status == RideStatus.Upgrading) ||
				a.Ride.Upgrade is { Requested: true, Level: 2 } || a.Ride.Id < 1 || a.Ride.Id >= s.NextRide || !ids.Add( a.Ride.Id ) ||
				a.Counter is { Variables: null } || a.Train is { Variables: null } or { Riders: null } or { Train: null } )
				throw new InvalidDataException( "Invalid attraction checkpoint." );
			NativeRideSatisfaction.Validate( a.Ride.Ratings );
			foreach ( int id in a.Ride.Queue )
				// 0061a906 clears the ride of a visitor arrested during a gesture in a queue, but
				// leaves them linked in it (+2cc, +2ce) until they are deleted.
				if ( !queued.Add( id ) || !people.TryGetValue( id, out var person ) ||
					person.RideId != a.Ride.Id && !NativeVisitors.KeepsPlaceInQueue( person ) )
					throw new InvalidDataException( "Invalid visitor in queue." );
		}
		if ( people.Values.Any( p => p.State == NativeVisitorState.Riding && !ids.Contains( p.RideId ) ) )
			throw new InvalidDataException( "Rider without attraction." );
		var scripts = s.Rides.Select( a => a.Script ).Append( s.Transport ).Append( s.Gate ).Append( s.UnlinkedFlight );
		int flights = 0;
		void CheckFlight( GodotRideVM.Checkpoint? script, int? rideId )
		{
			if ( ++flights > 1 || script?.Tour is not { } flight || flight.Random != s.Visitors.Random ||
				script.Machine?.ProgramId != ScienceTourScript.ProgramId )
				throw new InvalidDataException( "Inconsistent Science station or visitor map state." );
			foreach ( int id in ScienceTourFlight.ValidatePassengers( flight, ScienceTourScript.Registry, ScienceTourTerrain.Bounds ) )
				if ( rideId == null || !people.TryGetValue( id, out var person ) || person.RideId != rideId ||
					person.State is not (NativeVisitorState.Admitting or NativeVisitorState.Riding) )
					throw new InvalidDataException( "Flight passenger does not match the visitor dispatcher." );
		}
		if ( s.UnlinkedFlight != null ) CheckFlight( s.UnlinkedFlight, null );
		var tourOwners = new HashSet<int>();
		var tourStations = new HashSet<ushort>();
		foreach ( var a in s.Rides )
		{
			if ( a.Script?.WorldTour is { } world )
			{
				if ( a.TypeId != 1170 || a.Script.Tour != null || a.Script.Machine?.ProgramId != WorldTourFlight.ProgramId ||
					world.Registry.Serial != a.Ride.Id || world.Random != s.Visitors.Random ||
					!tourStations.Add( world.Registry.Station ) || world.Owner != 0 && !tourOwners.Add( world.Owner ) )
					throw new InvalidDataException( "Inconsistent Jurassic Tours station or owner." );
				foreach ( var rider in WorldTourFlight.ValidatePassengers( world ) )
					if ( !people.TryGetValue( rider.Person, out var person ) || person.RideId != a.Ride.Id ||
						person.State is not (NativeVisitorState.Admitting or NativeVisitorState.Riding) )
						throw new InvalidDataException( "Jurassic Tours passenger does not match the visitor dispatcher." );
			}
			else if ( a.TypeId == 1170 ) CheckFlight( a.Script, a.Ride.Id );
			else if ( a.Script?.Tour != null ) throw new InvalidDataException( "Flight attached to a different ride." );
		}
		if ( s.Bumpers is { } bumpers )
		{
			ParkBumpers.Validate( bumpers );
			scripts = scripts.Concat( bumpers.Bindings.Select( b => b.StandaloneScript ) );
			var attractions = s.Rides.ToDictionary( a => a.Ride.Id );
			var owners = bumpers.Bindings.ToDictionary( b => b.Index );
			foreach ( var arena in bumpers.World.Rides )
			{
				var binding = owners[arena.Index];
				if ( binding.VisitorRide is int id && (!attractions.TryGetValue( id, out var a ) ||
					a.TypeId != binding.TypeId || a.Script == null) )
					throw new InvalidDataException( "Arena does not match the saved attraction." );

				// The RSE can accept a person between two dispatcher turns. That
				// person remains in Admitting until 00619ff0 observes VAR_LETMEON.
				var seated = bumpers.World.Vehicles.Where( v => v.Ride == arena.Index ).SelectMany( v => v.Riders );
				foreach ( int passenger in arena.Boarding.Concat( seated ).Concat( arena.Leaving ) )
					if ( !people.TryGetValue( passenger, out var person ) || person.RideId != binding.VisitorRide ||
						person.State is not (NativeVisitorState.Admitting or NativeVisitorState.Riding) )
						throw new InvalidDataException( "Arena passenger does not match the visitor dispatcher." );
			}
		}
		foreach ( var script in scripts )
			if ( script != null && (script.Machine is not { ProgramId.Length: 64, InstructionPointer: >= 0,
				Variables: not null, Bouncing: not null, Walkers: not null, Values: not null,
				Calls: not null, Hops: not null, Timers: not null, ElapsedMilliseconds: >= 0, WaitRemainingMilliseconds: >= 0 } ||
				script.BirdClips is { } birds && (script.WorldTour == null || birds.Length > WorldTourFlight.MaxBirds ||
					birds.Any( c => c == null || !WorldTourFlight.HasClip( script.WorldTour, c.Channel, c.Index ) ||
						!double.IsFinite( c.Elapsed ) || c.Elapsed < 0 ) || birds.Select( c => c.Channel ).Distinct().Count() != birds.Length) ||
				script.Host?.Clips == null ||
				script.Host.Clips.Any( c => c == null || c.Index < 0 || c.Elapsed < 0 )) )
				throw new InvalidDataException( "Invalid ride script." );
		return s;
	}

	// SyncRides retains the last known path when a previously connected
	// queue loses its link. Seed that same entry before the first sync so an
	// occupied arena can finish unloading even if its path was just removed.
	private void RestoreDisconnectedArenas( Checkpoint checkpoint )
	{
		var linked = checkpoint.Bumpers?.Bindings.Where( b => b.VisitorRide.HasValue ).Select( b => b.VisitorRide ).ToHashSet() ?? [];
		foreach ( var ride in checkpoint.Rides.Where( a => a.Script?.Tour != null || a.Script?.WorldTour != null ) ) linked.Add( ride.Ride.Id );
		if ( linked.Count == 0 ) return;
		var saved = checkpoint.Rides.Where( a => linked.Contains( a.Ride.Id ) ).ToDictionary( a => (a.Entrance, a.TypeId) );
		foreach ( var (root, info, cells, entrance, path, _) in _level.QueueLayouts() )
		{
			if ( !saved.TryGetValue( (Native( entrance ), info.Id), out var old ) ) continue;
			if ( old.Script?.WorldTour != null )
			{
				_level.BindWorldTour( root, info, old.Ride.Id );
				if ( !root.GetChildren().OfType<GodotRideVM>().Any( child => child.IsJurassicScript && child.TakesPassengers ) )
					throw new InvalidDataException( "Jurassic Tours runtime unavailable." );
			}
			if ( path != null || root.GetChildren().OfType<GodotRideVM>().FirstOrDefault( child => child.TakesPassengers ) is not { } vm )
				continue;
			var tiles = cells.Select( Native ).ToArray();
			var ride = new NativeRide( old.Ride.Id, CircuitSettings( root, info ),
				new NativeRideQueue( tiles, old.Entrance, old.Path ), new Script( vm, info ) )
				{ UpgradeTiers = Tiers( info ), UpgradeLimits = Limits( info ) };
			_attractions.Add( root.GetInstanceId(), new Attraction( ride, root, info.Id )
				{ Tiles = tiles, Path = old.Path, Script = vm, Queued = true } );
			_map.SetQueue( tiles, old.Path );
			_rides.Add( ride );
		}
	}

	// Early OpenTP v2 files saved hvbumps.RSE and its riders before we saved
	// the vehicle pool. Re-saving one of those parks can also leave a pristine,
	// closed arena under a running script. Migrate only this impossible pairing.
	// Keep the restored frame observable, including for a save before turn one.
	private readonly List<(Attraction Attraction, int[] People)> _legacyBumpers = [];

	private void RememberMissingVehicles( Checkpoint saved )
	{
		_legacyBumpers.Clear();
		foreach ( var a in _attractions.Values )
		{
			if ( a.TypeId != 1140 || a.Script is not { } vm || _level.ArenaRide( a.Root )?.Bumper?.BumperType != -6 ||
				vm.GetVar( "VAR_RUNNING" ) != 1 || vm.GetVar( "VAR_CARS" ) <= 0 ||
				vm.GetVar( "VAR_RIDECLOSED" ) != 0 || vm.GetVar( "VAR_LETMEON" ) != 0 || vm.GetVar( "VAR_LETMEOFF" ) != 0 )
				continue;
			// Do not apply a script-specific migration to a replacement RSE.
			if ( saved.Rides.FirstOrDefault( r => r.Ride.Id == a.Ride.Id )?.Script?.Machine.ProgramId !=
				"D60FCC488EB1ACB3E4287257B6A611CAAE3C3EE50249CB21D4B8615170A21D7A" )
				continue;
			if ( saved.Bumpers is { } pool )
			{
				var binding = pool.Bindings.FirstOrDefault( b => b.VisitorRide == a.Ride.Id );
				if ( binding != null && pool.World.Rides.First( r => r.Index == binding.Index ) is not
					{ Type: -6, State: 0, Vehicles: 0, Aboard: 0, Boarding.Length: 0, Leaving.Length: 0 } )
					continue;
			}
			var people = saved.Visitors.People.Where( p => p.RideId == a.Ride.Id && p.State == NativeVisitorState.Riding )
				.Select( p => p.Id ).ToArray();
			if ( !saved.Visitors.People.Any( p => p.RideId == a.Ride.Id && p.State == NativeVisitorState.Admitting ) &&
				people.Length > 0 && people.Length == vm.GetVar( "VAR_ONRIDE" ) &&
				people.Length <= vm.GetVar( "VAR_CAPACITY" ) )
				_legacyBumpers.Add( (a, people) );
		}
	}

	private void RecoverMissingVehicles()
	{
		foreach ( var (a, people) in _legacyBumpers )
		{
			if ( !_rides.Contains( a.Ride ) || a.Script is not { } vm || !Godot.GodotObject.IsInstanceValid( a.Root ) ||
				_level.Bump( a.Root, 11, 0 ) != 0 ) continue;
			// Positions were lost. Return the riders through the normal exit
			// handshake. 00693810 opens, 0069b370 prepends, 00693a20 moves
			// boarding to leaving. Only the RSE (words 199..212, BUMP 2)
			// releases and charges them. It resumes at word 18, after OPEN,
			// and rebuilds the pool from VAR_CARS at words 28..55.
			_level.Bump( a.Root, 7, 0 );
			for ( int i = people.Length - 1; i >= 0; i-- )
				_level.Bump( a.Root, 1, people[i] );
			_level.Bump( a.Root, 6, 0 );
			_level.Bump( a.Root, 7, 0 );
			vm.SetVar( "VAR_CARS", 0 );
			Godot.GD.PushWarning( $"Restoring {people.Length} Hover Bumpers passengers from an incomplete OpenTP checkpoint." );
		}
		_legacyBumpers.Clear();
	}

	internal void RestoreCheckpoint( JsonElement json )
	{
		var s = ReadCheckpoint( json );
		if ( s.UnlinkedFlight != null || s.Rides.Any( a => a.TypeId == 1170 && a.Script?.WorldTour == null ) )
		{
			var station = _level.ScienceStation ?? throw new InvalidDataException( "Science flight runtime unavailable." );
			if ( s.UnlinkedFlight != null ) station.RestoreScript( s.UnlinkedFlight );
		}
		// The first SyncRides builds the empty queues. Do this before the first
		// turn, so Tick never sees a passenger without their script or vice versa.
		_level.Calendar.RestorePhase( s.Clock );
		RestoredAdvisor = s.Advisor;
		SyncPaths( restoring: true );
		RestoreDisconnectedArenas( s );
		SyncRides();
		var saved = s.Rides.ToDictionary( a => (a.Entrance, a.TypeId) );
		_nextRide = s.NextRide;
		var missing = new HashSet<int>( s.Rides.Select( a => a.Ride.Id ) );
		foreach ( var a in _attractions.Values )
		{
			if ( !saved.TryGetValue( (a.Ride.Queue.Entrance, a.TypeId), out var old ) )
			{
				// Built since the last park turn, not seen by any visitor yet.
				a.Ride.Restore( a.Ride.Capture() with { Id = _nextRide++ } );
				// Earlier World saves can have a station and queue but no
				// dispatcher entry. Assign the actual new ID before the first
				// script tick. Never bind a new owner over a saved flight.
				a.Script?.AssignNewWorldTourId( a.Ride.Id );
				// A pre-flight Jungle station has no saved script variables.
				// Initialise capacity and duration just as a new purchase does.
				if ( a.Script is { IsJurassicScript: true } )
					_level.SetRideStatus( a.Root, _level.GetRideStatus( a.Root ) );
				continue;
			}
			a.Root.SetMeta( "built_at_ticks", old.Built );
			_level.SetRideStatus( a.Root, old.Status );
			SetSpeed( a.Root, old.Speed );
			a.Ride.Restore( old.Ride );
			ApplyUpgradeSettings( a );
			if ( old.Script != null ) a.Script?.RestoreScript( old.Script );
			if ( old.Counter != null ) a.Counter?.Restore( old.Counter );
			if ( old.Train != null ) a.Coaster?.Restore( old.Train, _level );
			missing.Remove( old.Ride.Id );
		}
		// SyncRides discovers stalls before rides on a fresh map. Restore the
		// original dispatch order for counter updates, ageing and subsequent saves.
		var order = s.Rides.Select( (a, i) => (a.Ride.Id, i) ).ToDictionary( t => t.Id, t => t.i );
		var restored = _attractions.OrderBy( p => order.GetValueOrDefault( p.Value.Ride.Id, int.MaxValue ) ).ToArray();
		_attractions.Clear();
		foreach ( var pair in restored ) _attractions.Add( pair.Key, pair.Value );
		_rides.Sort( (x, y) => x.Id.CompareTo( y.Id ) );
		if ( s.Bumpers != null ) _level.RestoreBumpers( s.Bumpers );
		if ( s.Gate != null ) _level.EntranceGate?.RestoreScript( s.Gate );
		if ( s.Transport != null && _vehicles[s.Vehicle - 1] is { } transport )
		{
			_vehicle = s.Vehicle;
			transport.Call();
			transport.RestoreScript( s.Transport );
		}
		_arrival.Restore( s.Arrival );
		_visitors.Restore( s.Visitors );
		RememberMissingVehicles( s );
		Sales = s.Sales;
		WorldAdmissions = _level.IsWorldPark ? s.WorldAdmissions : 0;
		WorldHistory.Restore( _level.IsWorldPark ? s.WorldAdmissionMonths : null, WorldAdmissions );
		if ( s.Research != null ) Research.Restore( s.Research );
		// A demolition may be saved before the next SyncRides. Use the same
		// dismissal path as the next park turn, never settle an absent ride.
		foreach ( var a in s.Rides.Where( a => missing.Contains( a.Ride.Id ) ) )
			_visitors.RemoveRide( a.Ride.Id );
		SyncLitter();
	}
}
