namespace OpenTP.Simulation.Rides;

public sealed partial class NativeBumperWorld
{
	// 0069ac44..0069ae90. The first eight nodes are the waiting grid. The
	// start line follows them. The ride's +a4 is the first non-grid target
	// after that line (00693885). Pool indices need not be consecutive.
	private const int FirstScarabTarget = NativeScarabTrack.GridSize + 1;

	private static NativeScarabGoal ScarabGoal( Vehicle vehicle )
		=> new( vehicle.Flags, vehicle.Target, vehicle.Jitter, vehicle.Duration, vehicle.Counter );

	private static void ApplyScarabGoal( Vehicle vehicle, NativeScarabGoal goal )
	{
		vehicle.Flags = goal.Flags;
		vehicle.Target = goal.Target;
		vehicle.Jitter = goal.Jitter;
		vehicle.Duration = goal.Duration;
		vehicle.Counter = goal.Counter;
	}

	private void SpawnScarab( Vehicle vehicle )
	{
		// 0069a4cd starts each new car with an invalid goal. Cars go to
		// their places under their own power, starting at the common origin.
		vehicle.Target = -1;
		ChooseScarab( vehicle );
	}

	private void ChooseScarab( Vehicle vehicle )
	{
		var ride = vehicle.Ride;
		var goal = ScarabGoal( vehicle );
		goal = ride.State switch
		{
			1 => goal.WaitAt( ride.Path[ride.Vehicles - 1].Index ),
			2 => goal.Retarget( ride.Path[FirstScarabTarget].Index, _buoyCount, ride.Acceleration, random ),
			_ => goal with { Flags = goal.Flags & 0xffebff81u, Counter = 0 }
		};
		ApplyScarabGoal( vehicle, goal );
	}

	private void StartScarab( Ride ride )
	{
		if ( ride.State != 1 ) return;
		ride.State = 2;
		foreach ( var vehicle in Of( ride ) )
			ApplyScarabGoal( vehicle, ScarabGoal( vehicle ).Start( ride.Duration,
				ride.Path[FirstScarabTarget].Index, _buoyCount, ride.Acceleration, random ) );
	}

	// 00697170. A first finisher changes the race to state 3, but the
	// other cars keep driving until their own next crossing of the line.
	private void SteerScarab( Vehicle vehicle )
	{
		var ride = vehicle.Ride;
		if ( vehicle.Duration >= 0 && ride.State == 2 && ride.Condition != 2 && --vehicle.Duration == 0 )
			vehicle.Flags = vehicle.Flags & 0xffffffa1 | 0x10020;
		if ( (vehicle.Flags & Finished) != 0 )
		{
			// 006975cd..0069761f. Unlike the approach to a buoy, the final
			// distance must be strictly below the threshold before removal.
			int left = SteerTo( vehicle, ride.X, ride.Y );
			if ( (vehicle.Flags & Turning) != 0 && left <= ride.ArrivalRadius )
				vehicle.Flags = vehicle.Flags & ~Turning | Retarget;
			else if ( left < ride.ArrivalRadius )
				Kill( vehicle );
			return;
		}

		if ( (vehicle.Flags & 0x58) == 0 || _buoys[vehicle.Target] is not { } buoy )
			return;
		int distance = SteerTo( vehicle, buoy.X, buoy.Y );
		if ( (vehicle.Flags & Turning) != 0 && distance <= ride.ArrivalRadius )
		{
			vehicle.Flags = vehicle.Flags & ~Turning | Retarget;
			return;
		}
		if ( (vehicle.Flags & 0x48000) == 0x48000 )
		{
			ChooseScarab( vehicle );
			vehicle.Flags |= Retarget;
			return;
		}
		if ( distance > ride.ArrivalRadius ) return;
		if ( --vehicle.Counter == 0 )
		{
			ChooseScarab( vehicle );
			vehicle.Flags |= Retarget;
			return;
		}
		if ( (vehicle.Flags & 0x40) != 0 )
		{
			// 0069770f..00697749. Reaching the starting grid is more
			// precise than reaching a normal racing target.
			if ( distance <= ride.ArrivalRadius / 4 )
			{
				vehicle.Flags |= Docked;
				vehicle.Target = ride.Path[FirstScarabTarget].Index;
			}
			vehicle.Flags |= Retarget;
			return;
		}

		if ( (buoy.Flags & 4) != 0 )
		{
			if ( ride.State is 0 or 3 || ++vehicle.Duration == 0 )
			{
				if ( ride.State == 2 ) ride.State = 3;
				vehicle.Flags = vehicle.Flags & 0xffffffa1 | 0x10020;
				vehicle.OffsetX = vehicle.OffsetY = 0;
			}
			else
				ChooseScarab( vehicle );
		}
		AdvanceTrackBuoy( vehicle, buoy );
	}

	// 00697e90..00697f49, 006984f2 -> 00698a8f. The intervening
	// model, engine sound and smoke calls do not steer the kart.
	private void MoveScarab( Vehicle vehicle )
	{
		MoveStep( vehicle );
		vehicle.Travel = Angle( vehicle.Vx, -vehicle.Vy );
		int turn = (vehicle.Travel - vehicle.Heading) & 0x1ff;
		if ( turn > 0x100 ) turn -= 0x200;
		vehicle.Spin = vehicle.Speed * turn / 1000;
		vehicle.Heading = (vehicle.Heading + vehicle.Spin) & 0x1ff;
	}
}
