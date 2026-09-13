namespace OpenTP.Simulation.Statistics;

public sealed record ParkStatisticsMapTileView( int Row, int Column );

public sealed record ParkStatisticsRideValueView(
	ushort Id,
	ushort NextIdAt0014,
	ushort ConfigIdAt0016,
	float ValueAt0054,
	byte InclusiveConfigIndexAt0064 );

public interface IParkStatisticsMapRideValueEnvironment : IParkStatisticsTimedCacheEnvironment
{
	ParkStatisticsMapTileView ResolveMapTile( int row, int column );
	bool Call0067eca0( ParkStatisticsMapTileView tile, int mask );
	bool Call0067f590( ParkStatisticsMapTileView tile );
	bool Call0067f5b0( ParkStatisticsMapTileView tile );
	bool Call0067f5d0( ParkStatisticsMapTileView tile );
	bool Call0067f600( ParkStatisticsMapTileView tile );
	bool Call0067f620( ParkStatisticsMapTileView tile );
	bool Call0067f640( ParkStatisticsMapTileView tile );
	bool Call0067f6d0( ParkStatisticsMapTileView tile );
	bool Call0067f890( ParkStatisticsMapTileView tile );
	ushort GetFirstRideIdAtParkMap1eab88();
	ParkStatisticsRideValueView ResolveRide( ushort id );
	bool Call005e3970( ParkStatisticsRideValueView ride );
	int ReadConfigDwordAt02acStride0048( ushort configId, int inclusiveIndex );
	int ConvertFloatWithFtol( float value );
}

/// <summary>Exact cached map/ride aggregation at Game.exe:005affb0-005b0181.</summary>
public static class ParkStatisticsMapRideValueCore
{
	public static int Call005affb0(
		ParkStatisticsCountCacheState cache,
		uint refreshThreshold,
		IParkStatisticsMapRideValueEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( cache );
		ArgumentNullException.ThrowIfNull( environment );

		if ( cache.IsValid != 0 && refreshThreshold >= environment.ReadElapsed00448ea0( cache ) )
			return cache.CachedValue;

		int total = 0;
		for ( int column = 0x7f; column >= 0; column-- )
		{
			for ( int row = 0x7f; row >= 0; row-- )
			{
				ParkStatisticsMapTileView tile = environment.ResolveMapTile( row, column );
				if ( environment.Call0067eca0( tile, 0x40 ) )
					continue;

				if ( environment.Call0067f590( tile ) ) total = unchecked(total + 1);
				if ( environment.Call0067f5b0( tile ) ) total = unchecked(total + 3);
				if ( environment.Call0067f5d0( tile ) ) total = unchecked(total + 5);
				if ( environment.Call0067f600( tile ) ) total = unchecked(total + 1);
				if ( environment.Call0067f620( tile ) ) total = unchecked(total + 1);
				if ( environment.Call0067f640( tile ) ) total = unchecked(total + 10);
				if ( environment.Call0067f6d0( tile ) ) total = unchecked(total + 2);
				if ( environment.Call0067f890( tile ) ) total = unchecked(total + 0x32);
			}
		}

		ushort rideId = environment.GetFirstRideIdAtParkMap1eab88();
		while ( rideId != 0 )
		{
			ParkStatisticsRideValueView ride = environment.ResolveRide( rideId );
			int rideValue = 0;
			if ( !environment.Call005e3970( ride ) )
			{
				for ( int index = 0; index <= ride.InclusiveConfigIndexAt0064; index++ )
				{
					rideValue = unchecked(
						rideValue + environment.ReadConfigDwordAt02acStride0048( ride.ConfigIdAt0016, index ));
				}

				int multiplier = environment.ConvertFloatWithFtol( ride.ValueAt0054 ) & 0xff;
				int product = unchecked(multiplier * rideValue);
				rideValue = product / 100;
			}

			total = unchecked(total + rideValue);
			rideId = ride.NextIdAt0014;
		}

		cache.CachedValue = total;
		cache.IsValid = 1;
		environment.ResetTimer00448da0( cache );
		return cache.CachedValue;
	}
}
