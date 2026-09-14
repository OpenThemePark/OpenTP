namespace OpenTP.Simulation.Statistics;

public interface IParkStatisticsRideEligibilityEnvironment
{
	int ReadActiveEntryCountAtAa071c();
	ushort ReadEntityIdAtAa0420Stride00f4( uint index );
}

public interface IParkStatisticsRideCounterEnvironment : IParkStatisticsRideEligibilityEnvironment
{
	ushort GetFirstEntity00649060();
	ParkStatisticsEntityView ResolveEntity( ushort id );
	int ReadConfigFieldAt0600Via0043c700( ushort valueAt0016 );
	ushort GetNextEntity006490a0( ParkStatisticsEntityView entity );
}

public static class ParkStatisticsRideEligibilityCore
{
	/// <summary>Exact low-byte boolean result at Game.exe:006242f0-00624327.</summary>
	public static bool Call006242f0(
		ushort entityId,
		IParkStatisticsRideEligibilityEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( environment );

		int activeCount = environment.ReadActiveEntryCountAtAa071c();
		if ( activeCount > 0 )
		{
			for ( uint index = 0; unchecked((int)index) < activeCount; index++ )
			{
				if ( environment.ReadEntityIdAtAa0420Stride00f4( index ) == entityId )
					return false;
			}
		}

		return true;
	}
}

/// <summary>Exact ride-count metric at Game.exe:005b5590-005b5642.</summary>
public static class ParkStatisticsRideCounterCore
{
	public static int Call005b5590(
		int configValueAt0600,
		int minimumIndex,
		IParkStatisticsRideCounterEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( environment );

		int count = 0;
		ushort id = environment.GetFirstEntity00649060();
		while ( id != 0 )
		{
			ParkStatisticsEntityView entity = environment.ResolveEntity( id );
			if ( entity.TypeAt0002 == 3 &&
				environment.ReadConfigFieldAt0600Via0043c700( entity.ValueAt0016 ) == configValueAt0600 &&
				ParkStatisticsRideEligibilityCore.Call006242f0( id, environment ) &&
				(configValueAt0600 != 0 || minimumIndex <= entity.ValueAt0064) )
			{
				count = unchecked(count + 1);
			}

			id = environment.GetNextEntity006490a0( entity );
		}

		return count;
	}
}
