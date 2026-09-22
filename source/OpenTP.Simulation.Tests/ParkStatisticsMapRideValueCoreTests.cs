using OpenTP.Simulation.Statistics;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkStatisticsMapRideValueCoreTests
{
	[Fact]
	public void ValidCacheSkipsMapAndRideTraversal()
	{
		var cache = new ParkStatisticsCountCacheState { CachedValue = 91, IsValid = 1 };
		var environment = new CapturedEnvironment { Elapsed = 4 };

		int result = ParkStatisticsMapRideValueCore.Call005affb0( cache, 4, environment );

		Assert.Equal( 91, result );
		Assert.Equal( new[] { "elapsed" }, environment.Events );
	}

	[Fact]
	public void RefreshUsesDescendingGridWeightsAndInclusiveRideConfigLoop()
	{
		var cache = new ParkStatisticsCountCacheState();
		var environment = new CapturedEnvironment
		{
			Ride = new ParkStatisticsRideValueView( 7, 0, 12, 50.9f, 1 ),
		};

		int result = ParkStatisticsMapRideValueCore.Call005affb0( cache, 0, environment );

		Assert.Equal( 133, result );
		Assert.Equal( 0x4000, environment.ResolvedTileCount );
		Assert.Equal( new ParkStatisticsMapTileView( 0x7f, 0x7f ), environment.FirstTile );
		Assert.Equal( new ParkStatisticsMapTileView( 0, 0 ), environment.LastTile );
		Assert.Equal(
			new[]
			{
				"590", "5b0", "5d0", "600", "620", "640", "6d0", "890",
				"first-ride", "ride:7", "005e3970:7", "config:12:0",
				"config:12:1", "ftol:50.9", "reset:133:1",
			},
			environment.Events );
	}

	private sealed class CapturedEnvironment : IParkStatisticsMapRideValueEnvironment
	{
		public uint Elapsed { get; set; }
		public ParkStatisticsRideValueView? Ride { get; set; }
		public int ResolvedTileCount { get; private set; }
		public ParkStatisticsMapTileView? FirstTile { get; private set; }
		public ParkStatisticsMapTileView? LastTile { get; private set; }
		public List<string> Events { get; } = [];

		public uint ReadElapsed00448ea0( ParkStatisticsCountCacheState cache )
		{
			Events.Add( "elapsed" );
			return Elapsed;
		}

		public void ResetTimer00448da0( ParkStatisticsCountCacheState cache ) =>
			Events.Add( $"reset:{cache.CachedValue}:{cache.IsValid}" );

		public ParkStatisticsMapTileView ResolveMapTile( int row, int column )
		{
			var tile = new ParkStatisticsMapTileView( row, column );
			FirstTile ??= tile;
			LastTile = tile;
			ResolvedTileCount++;
			return tile;
		}

		public bool Call0067eca0( ParkStatisticsMapTileView tile, int mask ) =>
			tile.Row != 0x7f || tile.Column != 0x7f || mask != 0x40;

		public bool Call0067f590( ParkStatisticsMapTileView tile ) { Events.Add( "590" ); return true; }
		public bool Call0067f5b0( ParkStatisticsMapTileView tile ) { Events.Add( "5b0" ); return true; }
		public bool Call0067f5d0( ParkStatisticsMapTileView tile ) { Events.Add( "5d0" ); return true; }
		public bool Call0067f600( ParkStatisticsMapTileView tile ) { Events.Add( "600" ); return true; }
		public bool Call0067f620( ParkStatisticsMapTileView tile ) { Events.Add( "620" ); return true; }
		public bool Call0067f640( ParkStatisticsMapTileView tile ) { Events.Add( "640" ); return true; }
		public bool Call0067f6d0( ParkStatisticsMapTileView tile ) { Events.Add( "6d0" ); return true; }
		public bool Call0067f890( ParkStatisticsMapTileView tile ) { Events.Add( "890" ); return true; }

		public ushort GetFirstRideIdAtParkMap1eab88()
		{
			Events.Add( "first-ride" );
			return Ride?.Id ?? 0;
		}

		public ParkStatisticsRideValueView ResolveRide( ushort id )
		{
			Events.Add( $"ride:{id}" );
			return Ride!;
		}

		public bool Call005e3970( ParkStatisticsRideValueView ride )
		{
			Events.Add( $"005e3970:{ride.Id}" );
			return false;
		}

		public int ReadConfigDwordAt02acStride0048( ushort configId, int inclusiveIndex )
		{
			Events.Add( $"config:{configId}:{inclusiveIndex}" );
			return inclusiveIndex == 0 ? 50 : 70;
		}

		public int ConvertFloatWithFtol( float value )
		{
			Events.Add( FormattableString.Invariant( $"ftol:{value}" ) );
			return (int)value;
		}
	}
}
