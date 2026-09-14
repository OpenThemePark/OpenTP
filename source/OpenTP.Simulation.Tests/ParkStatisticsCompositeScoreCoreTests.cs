using OpenTP.Simulation.Statistics;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkStatisticsCompositeScoreCoreTests
{
	[Fact]
	public void BelowCapsRescansAndRepeatsMetricCallsInExecutableOrder()
	{
		var environment = new CapturedEnvironment();
		environment.Values5590[(0, 0)] = new Queue<int>( [5, 6] );
		environment.Values5590[(1, 0)] = new Queue<int>( [5] );
		environment.Values5590[(2, 0)] = new Queue<int>( [4, 3] );
		environment.Values5590[(3, 0)] = new Queue<int>( [12] );
		environment.Values5590[(0, 2)] = new Queue<int>( [8, 7] );
		environment.Values2db0[4] = new Queue<int>( [2] );
		environment.Values2db0[6] = new Queue<int>( [3, 2] );
		environment.Values2db0[7] = new Queue<int>( [4] );
		environment.Values2db0[8] = new Queue<int>( [1, 3] );

		int result = ParkStatisticsCompositeScoreCore.Call005b81f0( environment );

		Assert.Equal( 53, result );
		Assert.Equal( 5, environment.FirstEntityCalls );
		Assert.Equal(
			new[]
			{
				"5590:0:0", "5590:0:0", "5590:1:0", "5590:2:0", "5590:2:0",
				"5590:3:0", "5590:0:2", "5590:0:2", "2db0:4", "2db0:6",
				"2db0:6", "2db0:7", "2db0:8", "2db0:8",
			},
			environment.MetricCalls );
	}

	[Fact]
	public void CountsAtCapsAvoidSecondScansAndClampToOriginalLimits()
	{
		var environment = CapturedEnvironment.WithCapEntities();

		ParkStatisticsCompositeScoreCore.Call005b81f0( environment );

		// One visitor scan, one type-5 scan, and one type-4 scan.
		Assert.Equal( 3, environment.FirstEntityCalls );
	}

	private sealed class CapturedEnvironment : IParkStatisticsCompositeScoreEnvironment
	{
		private readonly List<ParkStatisticsEntityView> _entities = [];

		public int FirstEntityCalls { get; private set; }
		public List<string> MetricCalls { get; } = [];
		public Dictionary<(int, int), Queue<int>> Values5590 { get; } = [];
		public Dictionary<int, Queue<int>> Values2db0 { get; } = [];

		public static CapturedEnvironment WithCapEntities()
		{
			var environment = new CapturedEnvironment();
			for ( ushort id = 1; id <= 1000; id++ )
				environment._entities.Add( new ParkStatisticsEntityView( id, 1, 0 ) );
			for ( ushort id = 1001; id <= 1004; id++ )
				environment._entities.Add( new ParkStatisticsEntityView( id, 5, 0 ) );
			return environment;
		}

		public ushort GetFirstEntity00649060()
		{
			FirstEntityCalls++;
			return _entities.Count == 0 ? (ushort)0 : _entities[0].Id;
		}

		public ParkStatisticsEntityView ResolveEntityDirect( ushort id ) =>
			_entities.Single( entity => entity.Id == id );
		public ParkStatisticsEntityView ResolveEntityVia005b8690( ushort id ) =>
			_entities.Single( entity => entity.Id == id );
		public bool Call0060be00( ParkStatisticsEntityView entity ) => true;
		public bool Call004f93e0( ParkStatisticsEntityView entity ) => true;

		public ushort GetNextEntity006490a0( ParkStatisticsEntityView entity )
		{
			int index = _entities.IndexOf( entity );
			return index + 1 < _entities.Count ? _entities[index + 1].Id : (ushort)0;
		}

		public int Call005b5590( int firstArgument, int secondArgument )
		{
			MetricCalls.Add( $"5590:{firstArgument}:{secondArgument}" );
			return Values5590.TryGetValue( (firstArgument, secondArgument), out Queue<int>? values )
				? values.Dequeue()
				: 20;
		}

		public int Call005b2db0( int argument )
		{
			MetricCalls.Add( $"2db0:{argument}" );
			return Values2db0.TryGetValue( argument, out Queue<int>? values )
				? values.Dequeue()
				: 4;
		}
	}
}
