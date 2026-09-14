using OpenTP.Simulation.Statistics;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkStatisticsEntityTypeCounterCoreTests
{
	[Fact]
	public void CountsOnlyRequestedSupportedTypeWithZeroByteAt0003()
	{
		var environment = new Environment(
		[
			new ParkStatisticsEntityView( 1, 6, 0 ),
			new ParkStatisticsEntityView( 2, 6, 0, ValueAt0003: 1 ),
			new ParkStatisticsEntityView( 3, 7, 0 ),
			new ParkStatisticsEntityView( 4, 0x14, 0 ),
		] );

		Assert.Equal( 1, ParkStatisticsEntityTypeCounterCore.Call005b2db0( 6, environment ) );
		Assert.Equal( 1, ParkStatisticsEntityTypeCounterCore.Call005b2db0( 0x14, environment ) );
		Assert.Equal( 0, ParkStatisticsEntityTypeCounterCore.Call005b2db0( 3, environment ) );
	}

	private sealed class Environment : IParkStatisticsEntityTypeCounterEnvironment
	{
		private readonly List<ParkStatisticsEntityView> _entities;

		public Environment( IEnumerable<ParkStatisticsEntityView> entities ) =>
			_entities = entities.ToList();

		public ushort GetFirstEntity00649060() => _entities.Count == 0 ? (ushort)0 : _entities[0].Id;
		public ParkStatisticsEntityView ResolveEntityDirect( ushort id ) =>
			_entities.Single( entity => entity.Id == id );

		public ushort GetNextEntity006490a0( ParkStatisticsEntityView entity )
		{
			int index = _entities.IndexOf( entity );
			return index + 1 < _entities.Count ? _entities[index + 1].Id : (ushort)0;
		}
	}
}
