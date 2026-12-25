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
