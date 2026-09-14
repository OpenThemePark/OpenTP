namespace OpenTP.Simulation.Statistics;

public interface IParkStatisticsEntityTypeCounterEnvironment
{
	ushort GetFirstEntity00649060();
	ParkStatisticsEntityView ResolveEntityDirect( ushort id );
	ushort GetNextEntity006490a0( ParkStatisticsEntityView entity );
}

public interface IParkStatisticsCompositeScoreEnvironment : IParkStatisticsEntityTypeCounterEnvironment
{
	ParkStatisticsEntityView ResolveEntityVia005b8690( ushort id );
	bool Call0060be00( ParkStatisticsEntityView entity );
	bool Call004f93e0( ParkStatisticsEntityView entity );
	int Call005b5590( int firstArgument, int secondArgument );
}

public static class ParkStatisticsEntityTypeCounterCore
{
	/// <summary>Exact entity-type count at Game.exe:005b2db0-005b2e32.</summary>
	public static int Call005b2db0(
		uint requestedType,
		IParkStatisticsEntityTypeCounterEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( environment );

		int count = 0;
		ushort id = environment.GetFirstEntity00649060();
		while ( id != 0 )
		{
			ParkStatisticsEntityView entity = environment.ResolveEntityDirect( id );
			byte type = entity.TypeAt0002;
			if ( type is 4 or 5 or 6 or 7 or 8 or 0x14 &&
				(uint)type == requestedType &&
				entity.ValueAt0003 == 0 )
			{
				count = unchecked(count + 1);
			}
			id = environment.GetNextEntity006490a0( entity );
		}

		return count;
	}
}

/// <summary>Exact composite monthly score at Game.exe:005b81f0-005b8599.</summary>
public static class ParkStatisticsCompositeScoreCore
{
	public static int Call005b81f0( IParkStatisticsCompositeScoreEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( environment );

		int type1Count = CountEligibleType1( environment );
		if ( type1Count < 1000 )
			type1Count = CountEligibleType1( environment );
		else
			type1Count = 1000;
		int type1Component = unchecked(type1Count * 20) / 1000;

		int value = environment.Call005b5590( 0, 0 );
		int component00 = ScaleThreeHalves( value ) < 20
			? ScaleThreeHalves( environment.Call005b5590( 0, 0 ) )
			: 20;

		value = environment.Call005b5590( 1, 0 );
		int component10 = unchecked(value * 2) < 10
			? unchecked(environment.Call005b5590( 1, 0 ) * 2)
			: 10;

		value = environment.Call005b5590( 2, 0 );
		int component20 = unchecked(value * 2) < 10
			? unchecked(environment.Call005b5590( 2, 0 ) * 2)
			: 10;

		value = environment.Call005b5590( 3, 0 );
		int component30 = value < 10 ? environment.Call005b5590( 3, 0 ) : 10;

		value = environment.Call005b5590( 0, 2 );
		int component02 = value < 10 ? environment.Call005b5590( 0, 2 ) : 10;

		int type5Count = CountEligibleType( environment, 5 );
		if ( type5Count < 4 )
			type5Count = CountEligibleType( environment, 5 );
		else
			type5Count = 4;

		int type4Count = CountEligibleType( environment, 4 );
		int type4Component = type4Count >= 4
			? 4
			: ParkStatisticsEntityTypeCounterCore.Call005b2db0( 4, environment );
		int component6 = CappedRepeatedCall005b2db0( environment, 6 );
		int component7 = CappedRepeatedCall005b2db0( environment, 7 );
		int component8 = CappedRepeatedCall005b2db0( environment, 8 );

		int result = unchecked(component8 + component7);
		result = unchecked(result + component6);
		result = unchecked(result + type4Component);
		result = unchecked(result + type5Count);
		result = unchecked(result + component02);
		result = unchecked(result + component30);
		result = unchecked(result + component20);
		result = unchecked(result + component10);
		result = unchecked(result + component00);
		return unchecked(result + type1Component);
	}

	private static int CountEligibleType1( IParkStatisticsCompositeScoreEnvironment environment )
	{
		int count = 0;
		ushort id = environment.GetFirstEntity00649060();
		while ( id != 0 )
		{
			ParkStatisticsEntityView entity = environment.ResolveEntityDirect( id );
			if ( entity.TypeAt0002 == 1 && environment.Call0060be00( entity ) )
				count = unchecked(count + 1);
			id = environment.GetNextEntity006490a0( entity );
		}
		return count;
	}

	private static int CountEligibleType(
		IParkStatisticsCompositeScoreEnvironment environment,
		byte entityType )
	{
		int count = 0;
		ushort id = environment.GetFirstEntity00649060();
		while ( id != 0 )
		{
			ParkStatisticsEntityView entity = environment.ResolveEntityVia005b8690( id );
			if ( environment.Call004f93e0( entity ) &&
				entity.TypeAt0002 == entityType &&
				entity.ValueAt0003 == 0 )
			{
				count = unchecked(count + 1);
			}
			id = environment.GetNextEntity006490a0( entity );
		}
		return count;
	}

	private static int ScaleThreeHalves( int value ) => unchecked(value * 3) / 2;

	private static int CappedRepeatedCall005b2db0(
		IParkStatisticsCompositeScoreEnvironment environment,
		int argument )
	{
		int value = ParkStatisticsEntityTypeCounterCore.Call005b2db0( (uint)argument, environment );
		return value < 4
			? ParkStatisticsEntityTypeCounterCore.Call005b2db0( (uint)argument, environment )
			: 4;
	}
}
