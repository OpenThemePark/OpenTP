namespace OpenTP.Simulation.Rides;

public sealed partial class NativeBumperWorld
{
	// 0069ae97..0069afdb. The first regular buoy follows the start.
	private static void SpawnWater( Vehicle vehicle )
	{
		vehicle.Flags = vehicle.Flags & 0xffebff81 | Wandering | Retarget;
		vehicle.Target = vehicle.Ride.Path[1].Index;
	}

	// 00697170, 006975cd, 0069774d. Water rings follow each section
	// then steer to +90/+94 and disappear on arrival, returning their riders.
	private void SteerWater( Vehicle vehicle )
	{
		var ride = vehicle.Ride;
		if ( vehicle.Duration >= 0 && ride.State == 2 && ride.Condition != 2 && --vehicle.Duration == 0 )
			vehicle.Flags = vehicle.Flags & 0xffffbfa1 | 0x10020;
		bool returning = (vehicle.Flags & Finished) != 0;
		var b = _buoys[vehicle.Target]!;
		var target = returning ? ride.Track!.Point90 : new NativeKartTrack.Point( b.X, b.Y );
		int distance = SteerTo( vehicle, target.X, target.Y );
		if ( distance > ride.ArrivalRadius ) return;
		if ( (vehicle.Flags & Turning) != 0 )
		{
			vehicle.Flags = vehicle.Flags & ~Turning | Retarget;
			return;
		}
		if ( returning )
		{
			if ( distance < ride.ArrivalRadius ) Kill( vehicle );
			return;
		}
		vehicle.Counter--;
		if ( (b.Flags & 4) != 0 && (ride.State == 0 || ++vehicle.Duration == 0) )
		{
			vehicle.Flags = vehicle.Flags & 0xffffffa1 | Retarget | Finished;
			vehicle.OffsetX = vehicle.OffsetY = 0;
		}
		AdvanceTrackBuoy( vehicle, b );
	}

	// 00697f5e..00697fae. +58 is angular momentum for water rings.
	private static void MoveWater( Vehicle vehicle )
	{
		MoveStep( vehicle );
		if ( Math.Abs( vehicle.Travel ) > 48 ) vehicle.Travel = (int)(vehicle.Travel * 99.8f * 0.01f);
		vehicle.Spin = Math.Clamp( vehicle.Travel / 128, -16, 16 );
		vehicle.Heading = vehicle.Heading + vehicle.Spin & 511;
	}

	// 00699b08..00699b7d and 00699f8e..00699ffd.
	private static void WaterSpin( Vehicle v, int oldHeading, int newHeading, int depth )
	{
		int impulse = 48 * depth;
		v.Travel = ((newHeading - oldHeading) & 511) < 256
			? Math.Max( -impulse, v.Travel - impulse ) : Math.Min( impulse, v.Travel + impulse );
	}
}
