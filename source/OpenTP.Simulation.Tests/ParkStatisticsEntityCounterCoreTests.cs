using OpenTP.Simulation.Statistics;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkStatisticsEntityCounterCoreTests
{
	[Fact]
	public void ValidCacheUsesUnsignedThresholdAndSkipsTraversal()
	{
		var cache = new ParkStatisticsCountCacheState { CachedValue = 19, IsValid = 1 };
		var environment = CreateEnvironment();
		environment.Elapsed = 7;

		int result = ParkStatisticsEntityCounterCore.Call005b0210( cache, 7, environment );

		Assert.Equal( 19, result );
		Assert.Equal( new[] { "elapsed" }, environment.Calls );
	}

	[Fact]
	public void Type1CounterCallsPredicateOnlyForType1AndResetsAfterStateWrite()
	{
		var cache = new ParkStatisticsCountCacheState();
		var environment = CreateEnvironment();
		environment.Type1Matches.UnionWith( [1, 4] );

		int result = ParkStatisticsEntityCounterCore.Call005b0210( cache, 0, environment );

		Assert.Equal( 2, result );
		Assert.Equal( 2, cache.CachedValue );
		Assert.Equal( 1, cache.IsValid );
		Assert.Equal(
			new[] { "first", "resolve:1", "0060be00:1", "next:1", "resolve:2", "next:2", "resolve:4", "0060be00:4", "next:4", "reset:2:1" },
			environment.Calls );
	}

	[Fact]
	public void Type3CounterReadsConfigOnlyForType3InEntityOrder()
	{
		var cache = new ParkStatisticsCountCacheState { CachedValue = 99, IsValid = 1 };
		var environment = CreateEnvironment();
		environment.Elapsed = uint.MaxValue;
		environment.ConfigValues[22] = 0;

		int result = ParkStatisticsEntityCounterCore.Call005b02e0( cache, 0, environment );

		Assert.Equal( 1, result );
		Assert.Equal(
			new[] { "elapsed", "first", "resolve:1", "next:1", "resolve:2", "config:22", "next:2", "resolve:4", "next:4", "reset:1:1" },
			environment.Calls );
	}

	private static CapturedEnvironment CreateEnvironment() => new(
		[
			new ParkStatisticsEntityView( 1, 1, 11 ),
			new ParkStatisticsEntityView( 2, 3, 22 ),
			new ParkStatisticsEntityView( 4, 1, 44 ),
		] );

	private sealed class CapturedEnvironment : IParkStatisticsEntityCounterEnvironment
	{
		private readonly List<ParkStatisticsEntityView> _entities;
		private readonly Dictionary<ushort, ParkStatisticsEntityView> _byId;

		public CapturedEnvironment( IReadOnlyList<ParkStatisticsEntityView> entities )
		{
			_entities = entities.ToList();
			_byId = entities.ToDictionary( entity => entity.Id );
		}

		public uint Elapsed { get; set; }
		public HashSet<ushort> Type1Matches { get; } = [];
		public Dictionary<ushort, int> ConfigValues { get; } = [];
		public List<string> Calls { get; } = [];

		public uint ReadElapsed00448ea0( ParkStatisticsCountCacheState cache )
		{
			Calls.Add( "elapsed" );
			return Elapsed;
		}

		public ushort GetFirstEntity00649060()
		{
			Calls.Add( "first" );
			return _entities.Count == 0 ? (ushort)0 : _entities[0].Id;
		}

		public ParkStatisticsEntityView ResolveEntity( ushort id )
		{
			Calls.Add( $"resolve:{id}" );
			return _byId[id];
		}

		public bool Call0060be00( ParkStatisticsEntityView entity )
		{
			Calls.Add( $"0060be00:{entity.Id}" );
			return Type1Matches.Contains( entity.Id );
		}

		public int ReadConfigFieldAt0600Via0043c700( ushort valueAt0016 )
		{
			Calls.Add( $"config:{valueAt0016}" );
			return ConfigValues.GetValueOrDefault( valueAt0016, 1 );
		}

		public ushort GetNextEntity006490a0( ParkStatisticsEntityView entity )
		{
			Calls.Add( $"next:{entity.Id}" );
			int index = _entities.IndexOf( entity );
			return index + 1 < _entities.Count ? _entities[index + 1].Id : (ushort)0;
		}

		public void ResetTimer00448da0( ParkStatisticsCountCacheState cache ) =>
			Calls.Add( $"reset:{cache.CachedValue}:{cache.IsValid}" );
	}
}
