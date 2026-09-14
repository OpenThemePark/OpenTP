using OpenTP.Simulation.Statistics;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkStatisticsRideCounterCoreTests
{
	[Fact]
	public void ZeroConfigAppliesInclusiveByteThresholdAfterPredicate()
	{
		var environment = new CapturedEnvironment(
		[
			new ParkStatisticsEntityView( 1, 1, 10 ),
			new ParkStatisticsEntityView( 2, 3, 20, ValueAt0064: 1 ),
			new ParkStatisticsEntityView( 3, 3, 30, ValueAt0064: 2 ),
			new ParkStatisticsEntityView( 4, 3, 40, ValueAt0064: 3 ),
		] );
		environment.ConfigValues[20] = 0;
		environment.ConfigValues[30] = 0;
		environment.ConfigValues[40] = 1;
		environment.EligibilityIds.Add( 99 );

		int result = ParkStatisticsRideCounterCore.Call005b5590( 0, 2, environment );

		Assert.Equal( 1, result );
		Assert.Equal(
			new[]
			{
				"first", "resolve:1", "next:1", "resolve:2", "config:20",
				"eligible-count", "eligible:0", "next:2", "resolve:3", "config:30",
				"eligible-count", "eligible:0",
				"next:3", "resolve:4", "config:40", "next:4",
			},
			environment.Calls );
	}

	[Fact]
	public void NonzeroConfigDoesNotApplyMinimumIndexCondition()
	{
		var environment = new CapturedEnvironment(
		[
			new ParkStatisticsEntityView( 1, 3, 10, ValueAt0064: 0 ),
		] );
		environment.ConfigValues[10] = 7;

		int result = ParkStatisticsRideCounterCore.Call005b5590( 7, int.MaxValue, environment );

		Assert.Equal( 1, result );
	}

	[Fact]
	public void EligibilityRejectsMatchingIdAndHonorsNonpositiveCount()
	{
		var environment = new CapturedEnvironment( [] );
		environment.EligibilityIds.AddRange( [4, 7, 9] );

		Assert.False( ParkStatisticsRideEligibilityCore.Call006242f0( 7, environment ) );
		environment.ForcedEligibilityCount = -1;
		Assert.True( ParkStatisticsRideEligibilityCore.Call006242f0( 7, environment ) );
	}

	private sealed class CapturedEnvironment : IParkStatisticsRideCounterEnvironment
	{
		private readonly List<ParkStatisticsEntityView> _entities;

		public CapturedEnvironment( IEnumerable<ParkStatisticsEntityView> entities ) =>
			_entities = entities.ToList();

		public Dictionary<ushort, int> ConfigValues { get; } = [];
		public List<ushort> EligibilityIds { get; } = [];
		public int? ForcedEligibilityCount { get; set; }
		public List<string> Calls { get; } = [];

		public ushort GetFirstEntity00649060()
		{
			Calls.Add( "first" );
			return _entities.Count == 0 ? (ushort)0 : _entities[0].Id;
		}

		public ParkStatisticsEntityView ResolveEntity( ushort id )
		{
			Calls.Add( $"resolve:{id}" );
			return _entities.Single( entity => entity.Id == id );
		}

		public int ReadConfigFieldAt0600Via0043c700( ushort valueAt0016 )
		{
			Calls.Add( $"config:{valueAt0016}" );
			return ConfigValues[valueAt0016];
		}

		public int ReadActiveEntryCountAtAa071c()
		{
			Calls.Add( "eligible-count" );
			return ForcedEligibilityCount ?? EligibilityIds.Count;
		}

		public ushort ReadEntityIdAtAa0420Stride00f4( uint index )
		{
			Calls.Add( $"eligible:{index}" );
			return EligibilityIds[(int)index];
		}

		public ushort GetNextEntity006490a0( ParkStatisticsEntityView entity )
		{
			Calls.Add( $"next:{entity.Id}" );
			int index = _entities.IndexOf( entity );
			return index + 1 < _entities.Count ? _entities[index + 1].Id : (ushort)0;
		}
	}
}
