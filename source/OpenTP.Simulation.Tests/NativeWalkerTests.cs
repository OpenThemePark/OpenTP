using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

/// <summary>Parity with Game.exe on the corpus of tools/native_walker_x86_oracle.py.</summary>
public class NativeWalkerTests
{
	private sealed class Map( Dictionary<(int, int), NativeTile> tiles ) : INativeWalkMap
	{
		public readonly Dictionary<(int, int), uint> Changes = [];
		public uint Stamp;

		private NativeTile At( int x, int y ) => tiles.TryGetValue( (x, y), out var tile ) ? tile : new NativeTile( 0 );

		public bool Closed( int x, int y, int direction, int mode )
			=> NativeTileEdges.IsClosed( At, x, y, direction, mode );

		public uint GroundStamp( int blockX, int blockY ) => Changes.GetValueOrDefault( (blockX, blockY) );

		public uint NextStamp() => ++Stamp;
	}

	[Fact]
	public void PersonsWalkAsTheOriginalStepForStep()
	{
		using var document = JsonDocument.Parse( File.ReadAllText(
			Path.Combine( AppContext.BaseDirectory, "Fixtures", "native-walker.json" ) ) );
		var checkpoint = document.RootElement.GetProperty( "checkpoint" ).GetInt32();
		var number = 0;
		foreach ( var scenario in document.RootElement.GetProperty( "scenarios" ).EnumerateArray() )
		{
			var mode = scenario.GetProperty( "mode" ).GetInt32();
			var origin = scenario.GetProperty( "origin" ).GetInt32();
			var rows = scenario.GetProperty( "rows" ).EnumerateArray().Select( row => row.GetString()! ).ToArray();
			var size = rows.Length;
			var tiles = new Dictionary<(int, int), NativeTile>();
			for ( var y = -1; y <= size; y++ )
			for ( var x = -1; x <= size; x++ )
			{
				var solid = x < 0 || y < 0 || x >= size || y >= size || rows[y][x] == '#';
				tiles[(origin + x, origin + y)] = new NativeTile( solid ? 2 : mode == 0 ? 1 : 0 );
			}

			var map = new Map( tiles );
			var crowd = new NativeCrowd();
			var walkers = new List<(NativeWalker Walker, JsonElement Data)>();
			foreach ( var data in scenario.GetProperty( "walkers" ).EnumerateArray() )
				walkers.Add( (new NativeWalker( map, crowd,
					new NativeVector( data.GetProperty( "x" ).GetInt32(), data.GetProperty( "y" ).GetInt32() ), mode ), data) );
			foreach ( var (walker, data) in walkers )
				Assert.Equal( data.GetProperty( "routed" ).GetInt32() != 0, walker.SetDestination(
					new NativeVector( data.GetProperty( "tx" ).GetInt32(), data.GetProperty( "ty" ).GetInt32() ) ) );

			var changes = scenario.GetProperty( "changes" ).EnumerateArray()
				.ToDictionary( c => c[0].GetInt32(), c => (X: c[1].GetInt32(), Y: c[2].GetInt32()) );
			var checkpoints = scenario.GetProperty( "checkpoints" ).EnumerateArray().ToArray();
			var ticks = scenario.GetProperty( "ticks" ).GetInt32();
			var next = 0;
			for ( var tick = 0; tick < ticks; tick++ )
			{
				if ( changes.TryGetValue( tick, out var cell ) )
				{
					tiles[(cell.X, cell.Y)] = new NativeTile( 2 );
					map.Changes[(cell.X >> 4, cell.Y >> 4)] = map.Stamp + 1;
				}

				foreach ( var (walker, _) in walkers )
					walker.Step();
				if ( (tick + 1) % checkpoint != 0 && tick + 1 != ticks )
					continue;

				var expected = checkpoints[next++];
				for ( var i = 0; i < walkers.Count; i++ )
				{
					var w = walkers[i].Walker;
					var original = expected[i].EnumerateArray().Select( v => v.GetInt64() ).ToArray();
					long[] port =
					[
						w.Position.X, w.Position.Y, w.Velocity.X, w.Velocity.Y, w.PointCount, w.PointIndex,
						w.Arrived ? 1 : 0, w.Failed ? 1 : 0, w.StuckHistory, w.ProgressMade,
					];
					Assert.True( original.SequenceEqual( port ),
						$"scenario {number} tick {tick} walker {i}: original {string.Join( ',', original )}, port {string.Join( ',', port )}" );
				}
			}

			number++;
		}
	}
}
