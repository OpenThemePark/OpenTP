using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

/// <summary>Parity with Game.exe on the corpus of tools/native_tile_init_x86_oracle.py.</summary>
public class NativeParkMapTests
{
	[Fact]
	public void WaterDemolitionLeavesBuildableGroundOnlyAtTheFourDotsThroughTheWall()
	{
		var mapBytes = new byte[NativeParkMap.MapDataOffset + 128 * 128];
		for ( int x = 64; x <= 65; x++ )
			for ( int y = 21; y <= 26; y++ )
				mapBytes[NativeParkMap.MapDataOffset + x * 128 + y] = 1;
		var map = new NativeParkMap( mapBytes, ( _, _ ) => true );
		for ( int x = 64; x <= 65; x++ )
		{
			for ( int y = 23; y <= 24; y++ )
			{
				Assert.Equal( 5, map.TileAt( x, y ).Type );
				map.ClearObstacleWall( x, y );
				Assert.Equal( 0, map.TileAt( x, y ).Type );
				map.SetPath( x, y, true );
				map.ClearObstacleWall( x, y );
				Assert.Equal( 1, map.TileAt( x, y ).Type );
				map.SetPath( x, y, false );
				Assert.Equal( 0, map.TileAt( x, y ).Type );
			}
			foreach ( int y in new[] { 21, 22, 25, 26 } ) Assert.Equal( 5, map.TileAt( x, y ).Type );
		}
	}

	[Fact]
	public void ArabianBridgeJoinsBanksOnlyAfterOpeningWithoutLayingAPath()
	{
		var data = new byte[NativeParkMap.MapDataOffset + 128 * 128];
		for ( int x = 31; x <= 34; ++x )
			data[NativeParkMap.MapDataOffset + x * 128 + 22] = 1;
		var map = new NativeParkMap( data, ( _, _ ) => true );
		map.SetPath( 30, 22, true );
		map.SetPath( 35, 22, true );
		Assert.True( map.Closed( 30, 22, 1, 0 ) );
		var before = map.GroundStamp( 2, 1 );
		for ( int x = 31; x <= 34; ++x )
		{
			map.OpenDeck( x, 22 );
			Assert.Equal( 0x1e, map.TileAt( x, 22 ).Type );
			Assert.False( map.Closed( x - 1, 22, 1, 0 ) );
			Assert.False( map.Closed( x, 22, 3, 0 ) );
		}
		Assert.False( map.Closed( 34, 22, 1, 0 ) );
		Assert.True( map.Closed( 30, 22, 1, 2 ) );
		Assert.True( map.Closed( 31, 22, 0, 0 ) );
		var after = map.GroundStamp( 2, 1 );
		Assert.True( after > before );
		map.OpenDeck( 32, 22 );
		Assert.Equal( after, map.GroundStamp( 2, 1 ) );
	}

	[Fact]
	public void TilesStartAsTheOriginalMakesThem()
	{
		using var document = JsonDocument.Parse( File.ReadAllText(
			Path.Combine( AppContext.BaseDirectory, "Fixtures", "native-tile-init.json" ) ) );
		foreach ( var group in document.RootElement.GetProperty( "cases" ).EnumerateArray() )
		{
			var inPark = group.GetProperty( "inPark" ).GetInt32() != 0;
			var themeThree = group.GetProperty( "themeThree" ).GetBoolean();
			var attribute = 0;
			foreach ( var expected in group.GetProperty( "tiles" ).EnumerateArray() )
			{
				var values = expected.EnumerateArray().Select( value => value.GetInt32() ).ToArray();
				var tile = NativeParkMap.InitialTile( (byte)attribute++, inPark, themeThree );
				Assert.Equal( (values[0], values[1], values[2]), (tile.Type, (int)tile.FlagsE, (int)tile.FlagsF) );
			}

			Assert.Equal( 256, attribute );
		}
	}

	[Fact]
	public void APathLaidBesideAQueueLeavesItsLinks()
	{
		var map = new NativeParkMap( new byte[NativeParkMap.MapDataOffset + 128 * 128], ( _, _ ) => true );
		map.SetPath( 20, 20, true );
		map.SetQueue( [new NativeCell( 20, 22 ), new NativeCell( 20, 21 )], new NativeCell( 20, 20 ) );
		var links = map.TileAt( 20, 21 ).Connections;
		Assert.NotEqual( 0, links );
		map.SetPath( 21, 21, true );
		Assert.Equal( links, map.TileAt( 20, 21 ).Connections );
	}

	[Fact]
	public void LaidPathsJoinTheirNeighboursAndRestampTheirBlock()
	{
		var map = new NativeParkMap( new byte[NativeParkMap.MapDataOffset + 128 * 128], ( _, _ ) => true );
		var before = map.NextStamp();
		map.SetPath( 20, 20, true );
		map.SetPath( 21, 20, true );
		Assert.Equal( 0x04, map.TileAt( 20, 20 ).Connections );
		Assert.Equal( 0x40, map.TileAt( 21, 20 ).Connections );
		Assert.True( map.GroundStamp( 1, 1 ) > before );
		map.SetPath( 21, 20, false );
		Assert.Equal( 0, map.TileAt( 20, 20 ).Connections );
		Assert.Equal( 0, map.TileAt( 21, 20 ).Type );
	}
}
