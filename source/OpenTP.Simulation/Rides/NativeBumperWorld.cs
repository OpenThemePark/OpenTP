using System;
using System.Collections.Generic;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;
using System.Text.Json.Serialization;

namespace OpenTP.Simulation.Rides;

/// <summary>
/// The arena rides of Game.exe's vehicle system (bumper boats and cars), which a script drives
/// with BUMP. Ported: the arena types -1, -3, -6, -11, -14 and -15. Flat tracks -4 and -5 use CreateTrack.
/// Parity: tools/native_bumper_x86_oracle.py. Positions are in 3072ths of a tile, angles in
/// 512ths of a turn: heading h moves along (sin h, cos h).
/// </summary>
public sealed partial class NativeBumperWorld( IParkMapRandom random )
{
	public const int UnitsPerTile = 0xc00;

	private const uint Active = 1, ChasingBit = 4, Wandering = 8, Roaming = 0x10, Finished = 0x20;
	private const uint Driven = 0x4000, Waypoint = 0x8000, Retarget = 0x10000, Turning = 0x20000,
		Docked = 0x80000, New = 0x100000;

	/// <summary>Table 006931c0: 256 sin(2 pi i / 512), truncated.</summary>
	private static readonly int[] Sine = BuildSine();

	private readonly Ride?[] _rides = new Ride?[64];
	private readonly Vehicle?[] _vehicles = new Vehicle?[256];
	private readonly Buoy?[] _buoys = new Buoy?[1024];
	private readonly List<Area> _areas = [];
	private int _buoyCount;

	public sealed class Ride
	{
		public int Index;
		public int Type;
		public NativeKartTrack? Track { get; internal set; }
		public int X, Y;
		/// <summary>+0x04: how long a ride lasts, in simulation ticks.</summary>
		public int Duration;
		public int VehicleRadius, ModelBase, ModelCount, SpeedPercent, Capacity, ArrivalRadius;
		public int Acceleration, Friction, Turn, Bounce;
		internal int[] Low = [], High = [];
		/// <summary>+0x50: 0 closed, 1 loading, 2 running.</summary>
		public int State;
		/// <summary>+0x54: 0 sound, 1 worn, 2 broken down.</summary>
		public int Condition;
		/// <summary>+0x60: the riders aboard, over all vehicles.</summary>
		public int Aboard;
		internal readonly List<int> Boarding = [];
		internal readonly List<int> Leaving = [];
		internal readonly List<Buoy> Path = [];
		internal Area Arena = null!;
		internal Dictionary<Area, (bool AlongX, bool Exit)>? Teleports;
		/// <summary>+0x5c: the vehicles of the ride.</summary>
		public int Vehicles;
		/// <summary>+0x58: the vehicle that sounds the horn.</summary>
		internal Vehicle? Lead;
	}

	public sealed class Vehicle
	{
		public int Slot;
		public Ride Ride = null!;
		public uint Flags;
		public bool HiddenByTeleport => Ride.Teleports != null && (Flags & Masked) != 0;
		/// <summary>Which of the ride's models it is (SupplementalMeshes index).</summary>
		public int Model;
		public int X, Y, Vx, Vy, SavedVx, SavedVy, Speed;
		/// <summary>+0x50 where it steers, +0x54 where it points (the drawn yaw).</summary>
		public int Steering, Heading, Travel, Spin;
		internal int Radius, TargetX, TargetY, OffsetX, OffsetY, Jitter, Target, Chased = -1;
		internal Area? Area;
		public int AreaIndex => Area?.Index ?? -1;
		public int Duration, Counter;
		internal int Age, Hits, HitTimer;
		/// <summary>The riders aboard; the first sits on the first seat node of the model.</summary>
		public readonly List<int> Riders = [];
	}

	internal sealed class Buoy
	{
		public int Index, X, Y, Flags = 1;
		public Area? Area;
	}

	internal sealed class Area
	{
		public int Index, X, Y, Radius, RadiusY;
		public int Flags = 0x1f;
		public Buoy? Buoy;
		public Area? Previous;
	}

	public IReadOnlyList<Vehicle?> Slots => _vehicles;
	public int AreaCount => _areas.Count;
	public int BuoyCount => _buoyCount;

	public Ride? this[int index] => _rides[index];

	// OpenTP continuation of the vehicle pools (00696770), not the layout of a TPWS.
	// Keep slot IDs even when demolition has left holes. Boarding and Leaving are
	// already in the order consumed by BUMP (0069b370, 0069b450, 0069b5a0).
	public sealed record Snapshot( uint Random, RideSnapshot[] Rides, VehicleSnapshot[] Vehicles, AreaSnapshot[] Areas );

	public sealed record BuoySnapshot( int Index, int X, int Y );
	public sealed record AreaSnapshot( int Index, int Ride, int X, int Y, int Radius );

	public sealed record TrackSnapshot( NativeKartTrack.Station Station, NativeCell[] Path );

	public sealed record RideSnapshot( int Index, int Type, int X, int Y, int Duration, int SpeedPercent,
		int State, int Condition, int Aboard, int Vehicles, int Lead, int[] Boarding, int[] Leaving, BuoySnapshot[] Path,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )] TrackSnapshot? Track = null );

	public sealed record VehicleSnapshot( int Slot, int Ride, uint Flags, int Model,
		int X, int Y, int Vx, int Vy, int SavedVx, int SavedVy, int Speed, int Steering, int Heading, int Travel,
		int Spin, int Radius, int TargetX, int TargetY, int OffsetX, int OffsetY, int Jitter,
		int Target, int Chased, int Area, int Duration, int Counter, int[] Riders,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingDefault )] int Age = 0,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingDefault )] int Hits = 0,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingDefault )] int HitTimer = 0 );

	public Snapshot Capture()
	{
		if ( random is not ParkMapRandom rng )
			throw new InvalidOperationException( "Unsupported bumper random source." );
		var rides = new List<RideSnapshot>();
		var areas = new List<AreaSnapshot>();
		var positions = new Dictionary<Area, int>();
		int Position( Area? area, int owner = -1 )
		{
			if ( area == null ) return -1;
			if ( positions.TryGetValue( area, out int index ) ) return index;
			positions.Add( area, areas.Count );
			areas.Add( new( area.Index, owner, area.X, area.Y, area.Radius ) );
			return areas.Count - 1;
		}

		foreach ( var ride in _rides.OfType<Ride>() )
		{
			// Capture the +0xc0 chain in head-first order independently of pool indices.
			for ( Area? area = ride.Arena; area != null; area = area.Previous )
				Position( area, ride.Index );
			rides.Add( new( ride.Index, ride.Type, ride.X, ride.Y, ride.Duration, ride.SpeedPercent,
				ride.State, ride.Condition, ride.Aboard, ride.Vehicles, ride.Lead?.Slot ?? -1,
				[.. ride.Boarding], [.. ride.Leaving], ride.Path.Select( b => new BuoySnapshot( b.Index, b.X, b.Y ) ).ToArray(),
				ride.Track is { } track ? new( track.Platform, track.Sections.Select( s => s.Tile ).ToArray() ) : null ) );
		}

		// Area here is an index into Snapshot.Areas. A boat can still be inside a
		// neighbouring arena removed since its last movement (00699c60). Preserve
		// that reference separately from any live area that reused its slot.
		var vehicles = _vehicles.OfType<Vehicle>().Select( v => new VehicleSnapshot( v.Slot, v.Ride.Index,
			v.Flags, v.Model, v.X, v.Y, v.Vx, v.Vy, v.SavedVx, v.SavedVy, v.Speed, v.Steering, v.Heading,
			v.Travel, v.Spin, v.Radius, v.TargetX, v.TargetY, v.OffsetX, v.OffsetY, v.Jitter,
			v.Target, v.Chased, Position( v.Area ), v.Duration, v.Counter, [.. v.Riders], v.Age, v.Hits, v.HitTimer ) ).ToArray();
		return new( rng.State, [.. rides], vehicles, [.. areas] );
	}

	public static void Validate( Snapshot s )
	{
		if ( s == null || s.Rides is not { Length: <= 64 } || s.Vehicles is not { Length: <= 256 } ||
			s.Areas is not { Length: <= 2304 } ) // 2048 pooled plus one detached reference per vehicle.
			throw new InvalidDataException( "Invalid bumper pools." );

		var rides = new Dictionary<int, RideSnapshot>();
		var slots = new HashSet<int>();
		var paths = new HashSet<int>();
		var circles = new HashSet<int>();
		var people = new HashSet<int>();
		bool Unique( int[] ids ) => ids != null && ids.All( id => id > 0 && people.Add( id ) );
		foreach ( var r in s.Rides )
		{
			if ( r == null || r.Index is < 0 or >= 64 || !rides.TryAdd( r.Index, r ) || !Supports( r.Type ) ||
				r.SpeedPercent is < 0 or > 100 || r.State < 0 || r.State > (r.Type == -4 ? 3 : 2) ||
				r.Condition is < 0 or > 2 || (r.Type is -4 or -5) != (r.Track != null) ||
				r.Vehicles < 0 || r.Vehicles > (r.Type == -5 ? 64 : 8) || r.Lead is < -1 or >= 256 ||
				!Unique( r.Boarding ) || !Unique( r.Leaving ) ||
				r.Path is not { Length: > 0 and <= 1024 } || r.Type != -11 && r.Track == null && r.Path.Length != 8 ||
				r.Path.Any( b => b == null || b.Index is < 0 or >= 1024 || !paths.Add( b.Index ) ) )
				throw new InvalidDataException( "Invalid bumper ride or passenger list." );
		}

		foreach ( var a in s.Areas )
			if ( a == null || a.Index is < 0 or >= 2048 || a.Radius <= 0 ||
				a.Ride != -1 && (!rides.ContainsKey( a.Ride ) || !circles.Add( a.Index )) )
				throw new InvalidDataException( "Invalid bumper area." );

		foreach ( var v in s.Vehicles )
		{
			// Chased and Target may point at a slot vacated since Choose. The next
			// tick handles that absence. A passenger or vehicle cannot have two owners.
			if ( v == null || v.Slot is < 0 or >= 256 || !slots.Add( v.Slot ) || !rides.TryGetValue( v.Ride, out var r ) ||
				(v.Flags & Active) == 0 || ((v.Flags & 0x400000) != 0) != (r.Lead == v.Slot) ||
				v.Area < -1 || v.Area >= s.Areas.Length || v.Radius <= 0 ||
				v.Target is < 0 or >= 1024 || v.Chased is < -1 or >= 256 || !Unique( v.Riders ) )
				throw new InvalidDataException( "Invalid bumper vehicle." );
			if ( r.Track != null && (v.Area < 0 || v.Age < 0 || v.Hits < 0 || v.HitTimer is < 0 or > 32 ||
				v.Model < 0 || v.Model >= (r.Type == -4 ? 4 : 1) || v.Radius != Template( r.Type )!.Value.Radius ||
				!r.Path.Any( b => b.Index == v.Target )) )
				throw new InvalidDataException( "Invalid track vehicle." );
		}

		foreach ( var r in s.Rides )
		{
			int count = s.Areas.Count( a => a.Ride == r.Index );
			var vehicles = s.Vehicles.Where( v => v.Ride == r.Index ).ToArray();
			if ( count == 0 || r.Type != -11 && r.Track == null && count != 1 || r.Vehicles != vehicles.Length ||
				r.Aboard != vehicles.Sum( v => v.Riders.Length ) || r.Lead != -1 && !vehicles.Any( v => v.Slot == r.Lead ) )
				throw new InvalidDataException( "Inconsistent bumper ride totals." );
			if ( r.Track != null ) CheckTrack( r, s.Areas );
		}
	}

	/// <summary>Bind the saved pools without rerunning Choose, Seat or any BUMP call.</summary>
	public void Restore( Snapshot s )
	{
		if ( _rides.Any( r => r != null ) )
			throw new InvalidOperationException( "Expected an empty bumper world." );
		Validate( s );
		random = new ParkMapRandom( s.Random );
		foreach ( var r in s.Rides )
		{
			// The type selects the immutable radius, model and speed tables.
			var ride = NewRide( r.Type )!;
			_rides[r.Index] = ride;
			(ride.Index, ride.X, ride.Y, ride.Duration) = (r.Index, r.X, r.Y, r.Duration);
			(ride.State, ride.Condition, ride.Aboard, ride.Vehicles) = (r.State, r.Condition, r.Aboard, r.Vehicles);
			SetSpeed( ride, r.SpeedPercent );
			ride.Boarding.AddRange( r.Boarding );
			ride.Leaving.AddRange( r.Leaving );
			foreach ( var b in r.Path )
			{
				var buoy = new Buoy { Index = b.Index, X = b.X, Y = b.Y };
				_buoys[b.Index] = buoy;
				ride.Path.Add( buoy );
				_buoyCount++;
			}
		}

		var areas = new Area[s.Areas.Length];
		for ( int i = areas.Length - 1; i >= 0; i-- )
		{
			var a = s.Areas[i];
			var area = areas[i] = new Area { Index = a.Index, X = a.X, Y = a.Y, Radius = a.Radius };
			if ( a.Ride == -1 ) continue;
			var owner = _rides[a.Ride]!;
			area.Previous = owner.Arena;
			owner.Arena = area;
			_areas.Add( area );
		}
		_areas.Sort( (a, b) => a.Index.CompareTo( b.Index ) );
		foreach ( var r in s.Rides )
			if ( r.Track != null ) CheckTrack( r, s.Areas, _rides[r.Index] );

		foreach ( var v in s.Vehicles )
		{
			var vehicle = _vehicles[v.Slot] = new Vehicle
			{
				Slot = v.Slot, Ride = _rides[v.Ride]!, Flags = v.Flags, Model = v.Model,
				X = v.X, Y = v.Y, Vx = v.Vx, Vy = v.Vy, SavedVx = v.SavedVx, SavedVy = v.SavedVy,
				Speed = v.Speed, Steering = v.Steering, Heading = v.Heading, Travel = v.Travel, Spin = v.Spin,
				Radius = v.Radius, TargetX = v.TargetX, TargetY = v.TargetY, OffsetX = v.OffsetX, OffsetY = v.OffsetY,
				Jitter = v.Jitter, Target = v.Target, Chased = v.Chased, Area = v.Area == -1 ? null : areas[v.Area],
				Duration = v.Duration, Counter = v.Counter, Age = v.Age, Hits = v.Hits, HitTimer = v.HitTimer,
			};
			vehicle.Riders.AddRange( v.Riders );
		}
		foreach ( var r in s.Rides )
			if ( r.Lead >= 0 ) _rides[r.Index]!.Lead = _vehicles[r.Lead];
	}

	/// <summary>The templates at 009d7300 - (type + 1) * 0xd0.</summary>
	private static (int Duration, int Radius, int ArrivalRadius)? Template( int type ) => type switch
	{
		-1 => (4350, 768, 1024),
		-4 => (-3, 900, 2048),
		-5 => (-1, 1024, 512),
		-3 => (4350, 1024, 600),
		-6 or -14 => (150, 896, 1024),
		-11 => (150, 896, 512),
		-15 => (150, 1024, 512),
		_ => null,
	};

	public static bool Supports( int type ) => Template( type ) != null;

	private Ride? NewRide( int type )
	{
		var index = Array.IndexOf( _rides, null );
		if ( index < 0 || Template( type ) is not { } template )
			return null;
		return new Ride
		{
			Index = index,
			Type = type,
			Duration = template.Duration,
			VehicleRadius = template.Radius,
			ModelCount = type == -4 ? 4 : 1,
			ArrivalRadius = template.ArrivalRadius,
			Capacity = type == -5 ? 64 : 8,
			// {acceleration, friction, turn, bounce} at speed 0 and at speed 100.
			Low = type switch
			{
				-4 => [16, 960, 18, 900], -5 => [4, 970, 7, 980],
				-1 => [8, 960, 8, 1000], _ => [10, 940, 6, 1000],
			},
			High = type switch
			{
				-4 => [30, 950, 34, 900], -5 => [9, 1000, 14, 980],
				-1 => [12, 1010, 14, 1100], _ => [16, 1000, 12, 1100],
			},
		};
	}

	// 00694d49..00694de1 allocates the first free pool slot and prepends
	// to this ride's own chain. 0069a51b tests the pool in ascending slot order.
	private void AddArea( Ride ride, int x, int y, int radius )
	{
		int index = 0;
		while ( index < _areas.Count && _areas[index].Index == index )
			index++;
		ride.Arena = new Area { Index = index, X = x, Y = y, Radius = radius, Previous = ride.Arena };
		_areas.Insert( index, ride.Arena );
	}

	private void AddBuoy( Ride ride, int x, int y )
	{
		int index = Array.IndexOf( _buoys, null );
		if ( index < 0 )
			return;
		var buoy = new Buoy { Index = index, X = x, Y = y };
		_buoys[index] = buoy;
		_buoyCount++;
		ride.Path.Add( buoy );
	}

	/// <summary>
	/// 00694caf..00694efa, vict_hs. The caller has converted the SAM coordinates
	/// to absolute vehicle units. The start is independent of the model anchor.
	/// Each collision circle owns a slot, including identical authored circles.
	/// The last one supplies the placement radius (0069a75e). The buoys are
	/// appended to the path in file order (00694eb7), unlike the circles.
	/// </summary>
	public Ride? CreateSpecial( int type, int startX, int startY,
		IReadOnlyList<(int X, int Y, int Radius)> circles, IReadOnlyList<(int X, int Y)> buoys )
	{
		if ( type != -11 || circles.Count == 0 || circles.Count > 0x800 - _areas.Count ||
			buoys.Count == 0 || buoys.Count > _buoys.Length - _buoyCount || NewRide( type ) is not { } ride )
			return null;
		foreach ( var circle in circles )
			if ( circle.Radius <= 0 )
				return null;

		(ride.X, ride.Y) = (startX, startY);
		foreach ( var circle in circles )
			AddArea( ride, circle.X, circle.Y, circle.Radius );
		foreach ( var buoy in buoys )
			AddBuoy( ride, buoy.X, buoy.Y );
		_rides[ride.Index] = ride;
		SetSpeed( ride, 50 );
		return ride;
	}

	/// <summary>00694be0: the ride made when an arena is placed.</summary>
	/// <param name="x">The arena anchor, in vehicle units (00669aa0).</param>
	public Ride? Create( int type, int x, int y ) => CreateArena( type, x, y, false );

	// World 005458f9 copies all 51 controller words identically for -11,
	// -6 and -14. Inc -11 is already the unrelated multi-area lake.
	// Keep the shared arena controller in the snapshot. Its area and all
	// eight actual buoy positions are part of the existing save format.
	public Ride? CreateFantasyBugs( int x, int y ) => CreateArena( -6, x, y, true );

	private Ride? CreateArena( int type, int x, int y, bool fantasyBugs )
	{
		if ( type is -11 or -4 or -5 || _areas.Count >= 0x800 || _buoys.Length - _buoyCount < 8 ||
			NewRide( type ) is not { } ride )
			return null;
		int size, pathStart;
		if ( type == -15 )
		{
			ride.X = x + 0xc00;
			ride.Y = y + 0x800;
			(size, pathStart) = (0x1000, 0x1000);
		}
		else
		{
			ride.X = x + 0x600;
			ride.Y = y + 0x600;
			// World 00545c95..00545e02 has a separate branch for Bumper Bugs.
			(size, pathStart) = fantasyBugs ? (0x1100, 0xb00) :
				type == -1 ? (0x1200, 0xc00) : (0x1600, 0x1000);
		}

		AddArea( ride, ride.X, ride.Y, size );

		// Eight buoys around the centre, turning by an eighth.
		int dx = 0, dy = pathStart;
		for ( var i = 0; i < 8; i++ )
		{
			AddBuoy( ride, ride.X + dx, ride.Y + dy );

			var turnedX = (Sine[0xc0] * dx + Sine[0x40] * dy) / 256;
			dy = (Sine[0xc0] * dy - dx * Sine[0x40]) / 256;
			dx = turnedX;
		}

		_rides[ride.Index] = ride;
		SetSpeed( ride, 50 );
		return ride;
	}

	/// <summary>006948d0: the ride is demolished.</summary>
	public void Remove( Ride ride )
	{
		KillAll( ride );
		foreach ( var buoy in ride.Path )
		{
			_buoys[buoy.Index] = null;
			_buoyCount--;
		}

		ride.Path.Clear();
		// 00694a49 follows the complete +0xc0 chain, including repeated circles.
		for ( Area? area = ride.Arena; area != null; area = area.Previous )
			_areas.Remove( area );
		_rides[ride.Index] = null;
	}

	/// <summary>00694370.</summary>
	public void SetSpeed( Ride ride, int percent )
	{
		ride.SpeedPercent = Math.Clamp( percent, 0, 100 );
		int Blend( int i ) => (ride.High[i] - ride.Low[i]) * ride.SpeedPercent / 100 + ride.Low[i];
		(ride.Acceleration, ride.Friction, ride.Turn, ride.Bounce) = (Blend( 0 ), Blend( 1 ), Blend( 2 ), Blend( 3 ));
	}

	/// <summary>00693810 (BUMP 7).</summary>
	public void Open( Ride ride )
	{
		// 00693885 (-4) and 006938fd (-5). BUMP 7 is issued again on
		// breakdown. Resetting an active race strands every kart on the grid
		// because the repair branch only clears BUMP 8, without another start.
		if ( ride.Type is -4 or -5 && ride.State != 0 ) return;
		ride.State = ride.Type == -5 ? 2 : 1;
		SetSpeed( ride, ride.SpeedPercent );
	}

	/// <summary>00693a20 (BUMP 6).</summary>
	public void Close( Ride ride )
	{
		if ( ride.State == 0 )
			return;
		ride.State = 0;
		ride.Leaving.AddRange( ride.Boarding );
		ride.Boarding.Clear();
		if ( ride.Track != null ) return; // 00693b30
		foreach ( var vehicle in Of( ride ) )
		{
			vehicle.Duration = 0;
			vehicle.Flags = vehicle.Flags & 0xffffbfa1 | 0x10020;
		}
	}

	/// <summary>006940b0 (BUMP 3): the waiting boats set off.</summary>
	public void Start( Ride ride )
	{
		if ( ride.Type == -4 ) { StartScarab( ride ); return; }
		if ( ride.State != 1 )
			return;
		ride.State = 2;
		foreach ( var vehicle in Of( ride ) )
		{
			vehicle.Flags &= 0xfff7ffbf;
			vehicle.Duration = ride.Duration;
			Choose( vehicle );
		}
	}

	/// <summary>0069b370 (BUMP 1): a person waits for the next vehicle.</summary>
	public bool Board( Ride ride, int person )
	{
		if ( ride.State == 0 )
			return false;
		ride.Boarding.Insert( 0, person );
		return true;
	}

	/// <summary>0069b450 (BUMP 2): the next person to get off, or 0.</summary>
	public int TakeLeaver( Ride ride )
	{
		if ( ride.Leaving.Count == 0 )
			return 0;
		var person = ride.Leaving[0];
		ride.Leaving.RemoveAt( 0 );
		return person;
	}

	/// <summary>0069a3f0 (BUMP 4): one more vehicle, with whoever waits.</summary>
	public Vehicle? AddVehicle( Ride ride )
	{
		var slot = Array.IndexOf( _vehicles, null );
		if ( ride.Vehicles >= ride.Capacity || ride.State == 0 || slot < 0 )
			return null;
		var vehicle = new Vehicle
		{
			Slot = slot, Ride = ride, X = ride.X, Y = ride.Y, Radius = ride.VehicleRadius,
			Flags = Active | Driven | (ride.Vehicles == 0 ? 2u : 0),
		};
		_vehicles[slot] = vehicle;
		ride.Vehicles++;
		vehicle.Duration = ride.Duration;
		foreach ( var area in _areas )
		{
			if ( (area.Flags & 0x40) != 0 || !Inside( ride.X, ride.Y, area ) )
				continue;
			vehicle.Area = area;
			break;
		}

		vehicle.Riders.AddRange( ride.Boarding );
		ride.Boarding.Clear();
		vehicle.Flags |= New;
		vehicle.Model = ride.Vehicles % ride.ModelCount + ride.ModelBase;
		ride.Aboard += vehicle.Riders.Count;
		if ( ride.Lead == null )
		{
			ride.Lead = vehicle;
			vehicle.Flags |= 0x400000;
		}

		if ( ride.Type == -5 ) SpawnWater( vehicle );
		else if ( ride.Type == -4 ) SpawnScarab( vehicle );
		else Choose( vehicle );
		vehicle.Flags |= 0x4000000;
		return vehicle;
	}

	/// <summary>0069a140 (BUMP 12): whoever waits gets into the first empty vehicle.</summary>
	public bool Seat( Ride ride )
	{
		if ( ride.State == 0 )
			return false;
		foreach ( var vehicle in Of( ride ) )
		{
			if ( vehicle.Riders.Count != 0 )
				continue;
			vehicle.Riders.AddRange( ride.Boarding );
			ride.Boarding.Clear();
			vehicle.Flags |= Docked | Driven;
			vehicle.Duration = ride.Duration;
			ride.Aboard += vehicle.Riders.Count;
			Choose( vehicle );
			return true;
		}

		return false;
	}

	/// <summary>0069b720 (BUMP 16): takes a vehicle away, an empty one first.</summary>
	public bool RemoveVehicle( Ride ride )
	{
		foreach ( var emptyOnly in new[] { true, false } )
		{
			foreach ( var vehicle in Of( ride ) )
			{
				if ( emptyOnly && vehicle.Riders.Count != 0 )
					continue;
				Kill( vehicle );
				return emptyOnly;
			}
		}

		return false;
	}

	/// <summary>00693b90 (BUMP 10): every vehicle goes and the ride closes.</summary>
	public void KillAll( Ride ride )
	{
		foreach ( var vehicle in Of( ride ) )
			Kill( vehicle );
		Close( ride );
	}

	/// <summary>00696770: one simulation tick (31 ms), for all arenas at once.</summary>
	public void Tick()
	{
		foreach ( var vehicle in _vehicles )
		{
			if ( vehicle == null )
				continue;
			if ( vehicle.Ride.Track != null ) vehicle.Age++;
			if ( vehicle.Ride.Type == -5 ) SteerWater( vehicle );
			else if ( vehicle.Ride.Type == -4 ) SteerScarab( vehicle );
			else Steer( vehicle );
			if ( _vehicles[vehicle.Slot] != vehicle ) continue;
			if ( vehicle.Ride.Type == -5 ) MoveWater( vehicle );
			else if ( vehicle.Ride.Type == -4 ) MoveScarab( vehicle );
			else Move( vehicle );
			if ( vehicle.Ride.Teleports != null ) UpdateTeleport( vehicle );
		}

		foreach ( var vehicle in _vehicles )
		{
			if ( vehicle == null )
				continue;
			foreach ( var other in _vehicles )
			{
				if ( other != null && other != vehicle && !vehicle.HiddenByTeleport && !other.HiddenByTeleport )
					Collide( vehicle, other );
			}

			if ( vehicle.Ride.Track != null ) CheckTrackProgress( vehicle );
			KeepInArena( vehicle );
			if ( vehicle.Ride.Track != null ) KeepOutsideBends( vehicle );
		}
	}

	private IEnumerable<Vehicle> Of( Ride ride )
	{
		for ( var i = 0; i < _vehicles.Length; i++ )
		{
			if ( _vehicles[i]?.Ride == ride )
				yield return _vehicles[i]!;
		}
	}

	/// <summary>0069b5a0: the riders of a vehicle join those leaving.</summary>
	private void Unload( Vehicle vehicle )
	{
		foreach ( var person in vehicle.Riders )
		{
			vehicle.Ride.Leaving.Insert( 0, person );
			vehicle.Ride.Aboard--;
		}

		vehicle.Riders.Clear();
	}

	/// <summary>0069b800.</summary>
	private void Kill( Vehicle vehicle )
	{
		var ride = vehicle.Ride;
		Unload( vehicle );
		_vehicles[vehicle.Slot] = null;
		if ( (vehicle.Flags & 0x400000) != 0 )
			ride.Lead = null;
		if ( --ride.Vehicles == 0 && ride.Type != -5 )
			ride.State = 1;
	}

	/// <summary>0069a710: what a vehicle does next.</summary>
	private void Choose( Vehicle vehicle )
	{
		var ride = vehicle.Ride;
		if ( (vehicle.Flags & New) != 0 )
			Place( vehicle );

		if ( (vehicle.Flags & 0x40004) == 0 && (random.Next() & 0xf) < 3 && ride.Vehicles > 1 )
		{
			var others = new List<Vehicle>();
			foreach ( var other in _vehicles )
			{
				if ( other != null && other != vehicle && (other.Flags & Finished) == 0 && other.Ride == ride
					 && Joined( vehicle.Area, other.Area ) )
					others.Insert( 0, other );
			}

			if ( others.Count > 0 )
			{
				vehicle.Chased = others[(int)(random.Next() % (uint)others.Count)].Slot;
				vehicle.Counter = 0x5a;
				vehicle.Flags = vehicle.Flags & 0xffebff85 | Waypoint | ChasingBit;
				return;
			}
		}

		var at = 0;
		uint steps;
		if ( (vehicle.Flags & Wandering) == 0 || (random.Next() & 0xf) > 3 )
		{
			steps = random.Next() % (uint)ride.Path.Count;
		}
		else
		{
			at = ride.Path.FindIndex( buoy => buoy.Index == vehicle.Target );
			// The target can be a buoy of another ride; the original walks that ride's chain.
			if ( at < 0 )
				at = 0;
			steps = 1;
		}

		vehicle.Flags = vehicle.Flags & 0xfffbff89 | 0x10008;
		vehicle.Target = ride.Path[(int)((at + steps) % (uint)ride.Path.Count)].Index;
		vehicle.Flags = vehicle.Flags & ~New | Waypoint;
		vehicle.Counter = 3;
	}

	/// <summary>A new vehicle: a random free spot of the arena and a random heading.</summary>
	private void Place( Vehicle vehicle )
	{
		var ride = vehicle.Ride;
		for ( var tries = 99; ; tries-- )
		{
			var distance = (int)(random.Next() % (uint)ride.Arena.Radius);
			var angle = (int)(random.Next() & 0x1ff);
			vehicle.X = ride.X + Sine[angle + 0x80 & 0x1ff] * distance / 256;
			vehicle.Y = ride.Y - distance * Sine[angle] / 256;
			var free = true;
			foreach ( var other in _vehicles )
			{
				if ( other != null && other != vehicle
					 && Length( other.X - vehicle.X, other.Y - vehicle.Y ) < other.Radius + vehicle.Radius )
				{
					free = false;
					break;
				}
			}

			if ( free || tries == 0 )
				break;
		}

		vehicle.Flags &= ~Driven;
		vehicle.Steering = vehicle.Heading = (int)(random.Next() & 0x1ff);
		vehicle.Flags &= ~New;
		// Type -1 boats carry a second model, the wake.
		if ( ride.Type == -1 )
			vehicle.Flags |= 0x3000000;
	}

	/// <summary>00697170.</summary>
	private void Steer( Vehicle vehicle )
	{
		var ride = vehicle.Ride;
		if ( vehicle.Duration >= 0 && ride.State == 2 && ride.Condition != 2 && --vehicle.Duration == 0 )
		{
			vehicle.Flags &= ~Driven;
			vehicle.Flags = vehicle.Flags & 0xffffffa1 | 0x10020;
		}

		if ( (vehicle.Flags & ChasingBit) != 0 )
		{
			Chase( vehicle );
		}
		else if ( (vehicle.Flags & Finished) != 0 )
		{
			Unload( vehicle );
			if ( ride.Aboard == 0 )
			{
				ride.State = 1;
				vehicle.Flags &= 0xffffff81;
			}
		}
		else if ( (vehicle.Flags & 0x58) != 0 && _buoys[vehicle.Target] is { } buoy )
		{
			var distance = SteerTo( vehicle, buoy.X, buoy.Y );
			if ( (vehicle.Flags & Turning) != 0 && distance <= ride.ArrivalRadius )
			{
				vehicle.Flags = vehicle.Flags & ~Turning | Retarget;
				return;
			}

			if ( (vehicle.Flags & 0x48000) == 0x48000 )
			{
				Choose( vehicle );
				vehicle.Flags |= Retarget;
				return;
			}

			if ( distance > ride.ArrivalRadius )
				return;
			if ( --vehicle.Counter == 0 )
			{
				Choose( vehicle );
				vehicle.Flags |= Retarget;
				return;
			}

			if ( (vehicle.Flags & Wandering) == 0 )
			{
				if ( (vehicle.Flags & Roaming) != 0 )
					vehicle.Target = (int)(random.Next() % (uint)_buoyCount);
			}
			else
			{
				var owner = Array.Find( _rides, other => other != null && other.Path.Contains( buoy ) ) ?? ride;
				var path = ride.Path;
				var next = owner.Path.IndexOf( buoy ) + 1;
				vehicle.Target = next < owner.Path.Count ? owner.Path[next].Index : path[0].Index;
				vehicle.OffsetY = vehicle.OffsetX;
				vehicle.OffsetX = (int)(ride.ArrivalRadius / 2 - random.Next() % (uint)ride.ArrivalRadius);
			}

			vehicle.Flags |= Retarget;
		}
	}

	/// <summary>The part of 00697170 for a vehicle going after another one.</summary>
	private void Chase( Vehicle vehicle )
	{
		var counter = vehicle.Counter--;
		var target = vehicle.Chased >= 0 ? _vehicles[vehicle.Chased] : null;
		if ( counter - 1 < 1 || target == null || (target.Flags & 0x40021) != Active )
		{
			Choose( vehicle );
			return;
		}

		vehicle.Flags |= Retarget;
		var speed = Length( vehicle.Vx, vehicle.Vy );
		if ( speed < 1 )
			speed = 1;
		var distance = Length( vehicle.X - target.X, vehicle.Y - target.Y );
		var lead = distance / speed < 0x19 ? distance / speed : 0x18;
		var x = target.Vx * lead + target.X;
		var y = target.Vy * lead + target.Y;
		if ( !Inside( x, y, target.Area ) && !_areas.Exists( area => Inside( x, y, area ) )
			 && Nearest( target.Area, x, y ) is { } nearest )
		{
			var dx = (x - nearest.X) / 8;
			var dy = (y - nearest.Y) / 8;
			var length = Length( dx, dy ) + 0x20;
			x = nearest.Radius * dx / length + nearest.X;
			y = nearest.Radius * dy / length + nearest.Y;
		}

		var left = SteerTo( vehicle, x, y );
		if ( (vehicle.Flags & Turning) != 0 && left <= vehicle.Ride.ArrivalRadius )
			vehicle.Flags &= ~Turning;
	}

	/// <summary>00697af0: turns towards a point and throttles; returns the distance to it.</summary>
	private int SteerTo( Vehicle vehicle, int x, int y )
	{
		var ride = vehicle.Ride;
		if ( (vehicle.Flags & Retarget) != 0 && vehicle.Area != null )
		{
			var area = _areas.Find( candidate => (candidate.Flags & 0x40) == 0 && Inside( x, y, candidate ) );
			if ( area == null )
			{
				vehicle.TargetX = x;
				vehicle.TargetY = y;
				return -1;
			}

			if ( Joined( vehicle.Area, area ) )
			{
				vehicle.TargetX = vehicle.OffsetX + x;
				vehicle.TargetY = vehicle.OffsetY + y;
			}
			else if ( Nearest( vehicle.Area, x, y, includeSelf: false ) is { } nearest )
			{
				(vehicle.TargetX, vehicle.TargetY) = WaypointOf( nearest );
				vehicle.Flags |= Turning;
			}
			else
			{
				vehicle.Vx = vehicle.Vy = 0;
				return -1;
			}

			vehicle.Flags &= ~Retarget;
		}

		var dy = vehicle.TargetY - vehicle.Y;
		var dx = vehicle.TargetX - vehicle.X;
		var delta = -(vehicle.Steering - Angle( dx, -dy )) & 0x1ff;
		var distance = Length( dx, dy );
		var turn = ride.Turn;
		if ( delta > 0x100 )
		{
			turn = -turn;
			delta = 0x200 - delta;
		}

		if ( ride.Turn / 2 < delta && ride.Condition != 2 && (vehicle.Flags & Driven) != 0 )
			vehicle.Steering = vehicle.Steering + turn & 0x1ff;
		var cone = Math.Clamp( distance / 512, 0x16, 0x30 );
		if ( delta < cone && (vehicle.Flags & (Docked | Driven)) == Driven && ride.Condition != 2 )
		{
			var thrust = ride.Acceleration + vehicle.Jitter;
			if ( vehicle.Area != null && (vehicle.Area.Flags & 0x1e) != 0x1e )
				thrust = 3 * thrust / 4; // 00697d46
			vehicle.Vx += Sine[vehicle.Steering & 0x1ff] * thrust * 4 / 1024;
			vehicle.Vy += Sine[vehicle.Steering + 0x80 & 0x1ff] * thrust * 4 / 1024;
		}

		return distance;
	}

	/// <summary>00697e90: friction, the step and the drawn heading.</summary>
	private static void MoveStep( Vehicle vehicle )
	{
		var ride = vehicle.Ride;
		var friction = ride.Friction;
		if ( (vehicle.Flags & Docked) != 0 )
			friction = friction * 7 / 10;
		else if ( ride.Condition == 2 )
			friction = 1000;
		var vx = friction * vehicle.Vx / 1024;
		var vy = vehicle.Vy * friction / 1024;
		vehicle.Speed = Root( vy * vy + vx * vx );
		vehicle.Vx = vehicle.SavedVx = vx;
		vehicle.Vy = vehicle.SavedVy = vy;
		vehicle.X += vx;
		vehicle.Y += vy;
	}

	private static void Move( Vehicle vehicle )
	{
		MoveStep( vehicle );
		var ride = vehicle.Ride;
		int vx = vehicle.Vx, vy = vehicle.Vy;
		if ( ride.State == 2 )
		{
			// Type -1 points where it steers, the others where they drift.
			vehicle.Travel = ride.Type == -1 ? vehicle.Steering : Angle( vx, -vy );
			var turn = vehicle.Travel - vehicle.Heading & 0x1ff;
			if ( turn > 0x100 )
				turn -= 0x200;
			vehicle.Spin = vehicle.Speed * turn / 1000;
		}
		else
		{
			vehicle.Spin = 0;
		}

		vehicle.Heading = vehicle.Spin + vehicle.Heading & 0x1ff;
	}

	/// <summary>The collision of two vehicles (00696770): an impulse head on, else they part.</summary>
	private void Collide( Vehicle self, Vehicle other )
	{
		var dx = other.X - self.X;
		var dy = other.Y - self.Y;
		var reach = self.Radius + other.Radius;
		var distance = Length( dx, dy );
		if ( distance == 0 || distance >= reach )
			return;
		var towards = Angle( dx, -dy );
		var rvx = self.SavedVx - other.SavedVx;
		var rvy = self.SavedVy - other.SavedVy;
		var delta = -(towards - Angle( rvx, -rvy )) & 0x1ff;
		if ( delta < 0x80 || delta > 0x180 )
		{
			var closing = Root( rvy * rvy + rvx * rvx ) * Sine[delta + 0x80 & 0x1ff] * 4 / 1024;
			var given = other.Ride.Bounce * closing / 1024;
			other.Vx += Sine[towards & 0x1ff] * 4 * given / 1024;
			other.Vy += Sine[towards + 0x80 & 0x1ff] * 4 * given / 1024;
			other.Flags |= 0x50000;
			var kept = closing - given;
			self.Vx -= Sine[towards & 0x1ff] * 4 * kept / 1024;
			self.Vy -= Sine[towards + 0x80 & 0x1ff] * 4 * kept / 1024;
		}
		else
		{
			var px = dx - reach * dx / distance;
			var py = dy - reach * dy / distance;
			var movedX = other.Ride.Bounce * px / 1024;
			var movedY = other.Ride.Bounce * py / 1024;
			other.X -= movedX;
			other.Y -= movedY;
			self.X += px - movedX;
			self.Y += py - movedY;
		}
	}

	/// <summary>00699c60: a vehicle past the rim is put back on it and bounces.</summary>
	private void KeepInArena( Vehicle vehicle )
	{
		if ( Inside( vehicle.X, vehicle.Y, vehicle.Area ) )
			return;
		if ( _areas.Find( candidate => (candidate.Flags & 0x40) == 0 && Inside( vehicle.X, vehicle.Y, candidate ) ) is { } entered )
		{
			vehicle.Area = entered;
			vehicle.Flags |= Retarget;
			return;
		}

		if ( vehicle.Area is not { } area )
			return;
		var dx = vehicle.X - area.X;
		var dy = vehicle.Y - area.Y;
		var travel = Angle( vehicle.SavedVx, -vehicle.SavedVy );
		if ( vehicle.Ride.Track != null && vehicle.Hits >= 0 ) ++vehicle.Hits;
		if ( (area.Flags & 0x20) != 0 )
		{
			ReflectRectangle( vehicle, area, dx, dy, travel );
			return;
		}
		var outward = Angle( dx, -dy );
		var mirror = (outward - 0x80 & 0x1ff) * 2 - 0x100 - (travel - 0x100 & 0x1ff) - travel & 0x1ff;
		var by = vehicle.Ride.Bounce * vehicle.Vy / 1024;
		var bx = vehicle.Vx * vehicle.Ride.Bounce / 1024;
		vehicle.Vx = (Sine[mirror] * by + Sine[mirror + 0x80 & 0x1ff] * bx) * 4 / 1024;
		vehicle.Vy = (Sine[mirror + 0x80 & 0x1ff] * by - Sine[mirror] * bx) * 4 / 1024;
		var length = Length( dx, dy );
		vehicle.X = area.Radius * dx / length + area.X;
		vehicle.Y = area.Radius * dy / length + area.Y;
		if ( vehicle.Ride.Type == -5 )
			WaterSpin( vehicle, travel, Angle( vehicle.Vx, -vehicle.Vy ), Math.Abs( area.Radius - length ) );
	}

	/// <summary>00699320.</summary>
	private Area? Nearest( Area? from, int x, int y, bool includeSelf = true )
	{
		Area? best = null;
		var bestDistance = int.MaxValue;
		foreach ( var area in _areas )
		{
			if ( (area.Flags & 0x40) != 0 || !includeSelf && area == from || !Joined( from, area ) )
				continue;
			var (px, py) = WaypointOf( area );
			if ( _areas.Exists( a => (a.Flags & 0x40) != 0 && Inside( px, py, a ) ) ) continue;
			var distance = Length( area.X - x, area.Y - y );
			if ( distance < bestDistance )
				(best, bestDistance) = (area, distance);
		}

		return best;
	}

	/// <summary>006992b0: the length of a vector, halved down until its square fits.</summary>
	private static int Length( int x, int y )
	{
		var a = Math.Abs( x );
		var b = Math.Abs( y );
		var shift = 0;
		while ( a > 0x8000 || b > 0x7fff )
		{
			shift++;
			a >>= 1;
			b >>= 1;
		}

		return Root( a * a + b * b ) << shift;
	}

	// The game opens DirectDraw without DDSCL_FPUPRESERVE (0070a7f3), so its FPU rounds every
	// product and root to single precision before truncating.
	private static int Root( int square ) => (int)(float)Math.Sqrt( square );

	/// <summary>trunc(256 - atan2(x, y) * 256 / pi), with the constants the executable holds.</summary>
	private static int Angle( int x, int y )
	{
		var turns = (float)(Math.Atan2( x, y ) * 0.31831015504887655);
		var units = (float)(turns * 256.0);
		return (int)(float)(256.0 - units);
	}

	private static int[] BuildSine()
	{
		var table = new int[512];
		for ( var i = 0; i < table.Length; i++ )
			table[i] = (int)(float)(Math.Sin( 2 * i * 0.00613591796875 ) * 256.0);
		return table;
	}
}
