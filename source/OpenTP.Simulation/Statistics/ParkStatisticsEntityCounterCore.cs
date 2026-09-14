namespace OpenTP.Simulation.Statistics;

/// <summary>The timer/value/valid cache records at ParkMap +0x1f0d0/+0x1f0dc.</summary>
public sealed class ParkStatisticsCountCacheState
{
	public int CachedValue { get; set; }
	public byte IsValid { get; set; }
}

/// <summary>Only fields proven to be read by 005b0210 and 005b02e0.</summary>
public sealed record ParkStatisticsEntityView(
	ushort Id,
	byte TypeAt0002,
	ushort ValueAt0016,
	float ValueAt01bc = 0.0f,
	byte ValueAt0003 = 0,
	byte ValueAt0064 = 0 );

public interface IParkStatisticsTimedCacheEnvironment
{
	uint ReadElapsed00448ea0( ParkStatisticsCountCacheState cache );
	void ResetTimer00448da0( ParkStatisticsCountCacheState cache );
}

public interface IParkStatisticsEntityCounterEnvironment : IParkStatisticsTimedCacheEnvironment
{
	ushort GetFirstEntity00649060();
	ParkStatisticsEntityView ResolveEntity( ushort id );
	bool Call0060be00( ParkStatisticsEntityView entity );
	int ReadConfigFieldAt0600Via0043c700( ushort valueAt0016 );
	ushort GetNextEntity006490a0( ParkStatisticsEntityView entity );
}

public interface IParkStatisticsAverageEnvironment : IParkStatisticsEntityCounterEnvironment
{
	bool Call0064fa30();
	int ConvertFloatWithFtol( float value );
	int AddIntegersWithX87AndFtol( int left, int right );
	float DivideIntegersWithX87ToFloat( int dividend, int divisor );
}

/// <summary>Exact cached entity-count functions at Game.exe:005b0210/005b02e0.</summary>
public static class ParkStatisticsEntityCounterCore
{
	/// <summary>Exact average producer at Game.exe:005af940-005afa13.</summary>
	public static float Call005af940(
		uint unusedArgument,
		IParkStatisticsAverageEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( environment );
		_ = unusedArgument;

		if ( environment.Call0064fa30() )
			return 0.0f;

		int count = 0;
		int sum = 0;
		ushort id = environment.GetFirstEntity00649060();
		while ( id != 0 )
		{
			ParkStatisticsEntityView entity = environment.ResolveEntity( id );
			if ( entity.TypeAt0002 == 1 && environment.Call0060be00( entity ) )
			{
				int contribution = environment.ConvertFloatWithFtol( entity.ValueAt01bc ) & 0xff;
				sum = environment.AddIntegersWithX87AndFtol( contribution, sum );
				count = unchecked(count + 1);
			}

			id = environment.GetNextEntity006490a0( entity );
		}

		return count > 0
			? environment.DivideIntegersWithX87ToFloat( sum, count )
			: 0.0f;
	}

	public static int Call005b0210(
		ParkStatisticsCountCacheState cache,
		uint refreshThreshold,
		IParkStatisticsEntityCounterEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( cache );
		ArgumentNullException.ThrowIfNull( environment );

		if ( cache.IsValid != 0 && refreshThreshold >= environment.ReadElapsed00448ea0( cache ) )
			return cache.CachedValue;

		int count = 0;
		ushort id = environment.GetFirstEntity00649060();
		while ( id != 0 )
		{
			ParkStatisticsEntityView entity = environment.ResolveEntity( id );
			if ( entity.TypeAt0002 == 1 && environment.Call0060be00( entity ) )
				count = unchecked(count + 1);

			id = environment.GetNextEntity006490a0( entity );
		}

		cache.CachedValue = count;
		cache.IsValid = 1;
		environment.ResetTimer00448da0( cache );
		return cache.CachedValue;
	}

	public static int Call005b02e0(
		ParkStatisticsCountCacheState cache,
		uint refreshThreshold,
		IParkStatisticsEntityCounterEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( cache );
		ArgumentNullException.ThrowIfNull( environment );

		if ( cache.IsValid != 0 && refreshThreshold >= environment.ReadElapsed00448ea0( cache ) )
			return cache.CachedValue;

		int count = 0;
		ushort id = environment.GetFirstEntity00649060();
		while ( id != 0 )
		{
			ParkStatisticsEntityView entity = environment.ResolveEntity( id );
			if ( entity.TypeAt0002 == 3 &&
				environment.ReadConfigFieldAt0600Via0043c700( entity.ValueAt0016 ) == 0 )
			{
				count = unchecked(count + 1);
			}

			id = environment.GetNextEntity006490a0( entity );
		}

		cache.CachedValue = count;
		cache.IsValid = 1;
		environment.ResetTimer00448da0( cache );
		return cache.CachedValue;
	}
}
