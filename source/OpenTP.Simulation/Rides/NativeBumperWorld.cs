using System;
using System.Collections.Generic;
using OpenTP.Simulation.Staff;

namespace OpenTP.Simulation.Rides;

/// <summary>
/// The arena rides of Game.exe's vehicle system (bumper boats and cars), which a script drives
/// with BUMP. Ported: the arena types -1, -3, -6, -14 and -15. Track types and type -11 are not.
/// Parity: tools/native_bumper_x86_oracle.py. Positions are in 3072ths of a tile, angles in
/// 512ths of a turn: heading h moves along (sin h, cos h).
/// </summary>
public sealed class NativeBumperWorld( IParkMapRandom random )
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
		/// <summary>Which of the ride's models it is (SupplementalMeshes index).</summary>
		public int Model;
		public int X, Y, Vx, Vy, SavedVx, SavedVy, Speed;
		/// <summary>+0x50 where it steers, +0x54 where it points (the drawn yaw).</summary>
		public int Steering, Heading, Travel, Spin;
		internal int Radius, TargetX, TargetY, OffsetX, OffsetY, Jitter, Target, Chased = -1;
		internal Area? Area;
		public int Duration, Counter;
		/// <summary>The riders aboard; the first sits on the first seat node of the model.</summary>
		public readonly List<int> Riders = [];
	}

	internal sealed class Buoy
	{
		public int Index, X, Y;
	}

	internal sealed class Area
	{
		public int X, Y, Radius;
	}

	public IReadOnlyList<Vehicle?> Slots => _vehicles;

	public Ride? this[int index] => _rides[index];

	/// <summary>The templates at 009d7300 - (type + 1) * 0xd0.</summary>
	private static (int Duration, int Radius, int ArrivalRadius)? Template( int type ) => type switch
	{
		-1 => (4350, 768, 1024),
		-3 => (4350, 1024, 600),
		-6 or -14 => (150, 896, 1024),
		-15 => (150, 1024, 512),
		_ => null,
	};

	public static bool Supports( int type ) => Template( type ) != null;

	/// <summary>00694be0: the ride made when an arena is placed.</summary>
	/// <param name="x">The arena anchor, in vehicle units (00669aa0).</param>
	public Ride? Create( int type, int x, int y )
	{
		var index = Array.IndexOf( _rides, null );
		if ( index < 0 || Template( type ) is not { } template )
			return null;
		var ride = new Ride
		{
			Index = index,
			Type = type,
			Duration = template.Duration,
			VehicleRadius = template.Radius,
			ModelCount = 1,
			ArrivalRadius = template.ArrivalRadius,
			Capacity = 8,
			// {acceleration, friction, turn, bounce} at speed 0 and at speed 100.
			Low = type == -1 ? [8, 960, 8, 1000] : [10, 940, 6, 1000],
			High = type == -1 ? [12, 1010, 14, 1100] : [16, 1000, 12, 1100],
		};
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
			(size, pathStart) = type == -1 ? (0x1200, 0xc00) : (0x1600, 0x1000);
		}

		ride.Arena = new Area { X = ride.X, Y = ride.Y, Radius = size };
		_areas.Add( ride.Arena );

		// Eight buoys around the centre, turning by an eighth.
		int dx = 0, dy = pathStart;
		for ( var i = 0; i < 8; i++ )
		{
			var free = Array.IndexOf( _buoys, null );
			if ( free >= 0 )
			{
				var buoy = new Buoy { Index = free, X = dx + ride.X, Y = dy + ride.Y };
				_buoys[free] = buoy;
				_buoyCount++;
				ride.Path.Add( buoy );
			}

			var turnedX = (Sine[0xc0] * dx + Sine[0x40] * dy) / 256;
			dy = (Sine[0xc0] * dy - dx * Sine[0x40]) / 256;
			dx = turnedX;
		}

		_rides[index] = ride;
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
		_areas.Remove( ride.Arena );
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
		ride.State = 1;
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
		foreach ( var vehicle in Of( ride ) )
		{
			vehicle.Duration = 0;
			vehicle.Flags = vehicle.Flags & 0xffffbfa1 | 0x10020;
		}
	}

	/// <summary>006940b0 (BUMP 3): the waiting boats set off.</summary>
	public void Start( Ride ride )
	{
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
			if ( !Inside( ride.X, ride.Y, area ) )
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

		Choose( vehicle );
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
			Steer( vehicle );
			if ( _vehicles[vehicle.Slot] == vehicle )
				Move( vehicle );
		}

		foreach ( var vehicle in _vehicles )
		{
			if ( vehicle == null )
				continue;
			foreach ( var other in _vehicles )
			{
				if ( other != null && other != vehicle )
					Collide( vehicle, other );
			}

			KeepInArena( vehicle );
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
		if ( --ride.Vehicles == 0 )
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
			var area = _areas.Find( candidate => Inside( x, y, candidate ) );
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
				vehicle.TargetX = nearest.X;
				vehicle.TargetY = nearest.Y;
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
			vehicle.Vx += Sine[vehicle.Steering & 0x1ff] * thrust * 4 / 1024;
			vehicle.Vy += Sine[vehicle.Steering + 0x80 & 0x1ff] * thrust * 4 / 1024;
		}

		return distance;
	}

	/// <summary>00697e90: friction, the step and the drawn heading.</summary>
	private void Move( Vehicle vehicle )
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
		if ( _areas.Find( candidate => Inside( vehicle.X, vehicle.Y, candidate ) ) is { } entered )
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
		var outward = Angle( dx, -dy );
		var mirror = (outward - 0x80 & 0x1ff) * 2 - 0x100 - (travel - 0x100 & 0x1ff) - travel & 0x1ff;
		var by = vehicle.Ride.Bounce * vehicle.Vy / 1024;
		var bx = vehicle.Vx * vehicle.Ride.Bounce / 1024;
		vehicle.Vx = (Sine[mirror] * by + Sine[mirror + 0x80 & 0x1ff] * bx) * 4 / 1024;
		vehicle.Vy = (Sine[mirror + 0x80 & 0x1ff] * by - Sine[mirror] * bx) * 4 / 1024;
		var length = Length( dx, dy );
		vehicle.X = area.Radius * dx / length + area.X;
		vehicle.Y = area.Radius * dy / length + area.Y;
	}

	/// <summary>006997a0 for a circle.</summary>
	private static bool Inside( int x, int y, Area? area )
		=> area != null && Length( area.X - x, area.Y - y ) <= area.Radius;

	/// <summary>006994f0 for circles: the same arena, or two that overlap.</summary>
	private static bool Joined( Area? a, Area? b )
		=> a == b || a != null && b != null && Length( a.X - b.X, a.Y - b.Y ) < a.Radius + b.Radius;

	/// <summary>00699320.</summary>
	private Area? Nearest( Area? from, int x, int y, bool includeSelf = true )
	{
		Area? best = null;
		var bestDistance = int.MaxValue;
		foreach ( var area in _areas )
		{
			if ( !includeSelf && area == from || !Joined( from, area ) )
				continue;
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
