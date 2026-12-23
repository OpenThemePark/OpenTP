using System.Linq;
using System.Text.Json;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

// The corpus comes from the original code: tools/native_path_search_x86_oracle.py.
public class NativePathSearchTests
{
	private static JsonElement Corpus()
		=> JsonDocument.Parse( File.ReadAllText( Path.Combine( AppContext.BaseDirectory,
			"Fixtures", "native-path-search.json" ) ) ).RootElement;

	private static NativeTile Tile( JsonElement t )
		=> new( t[0].GetInt32(), t[1].GetByte(), t[2].GetByte(), t[3].GetByte(), t[4].GetByte(),
			t[5].GetInt32(), t[6].GetBoolean() );

	[Fact]
	public void TheEdgeTestAnswersAsTheOriginal()
	{
		foreach ( var test in Corpus().GetProperty( "edges" ).EnumerateArray() )
		{
			var from = Tile( test.GetProperty( "from" ) );
			var to = Tile( test.GetProperty( "to" ) );
			bool closed = NativeTileEdges.IsClosed( ( x, y ) => x == 20 && y == 20 ? from : to, 20, 20,
				test.GetProperty( "direction" ).GetInt32(), test.GetProperty( "mode" ).GetInt32() );
			Assert.True( closed == (test.GetProperty( "closed" ).GetInt32() != 0), test.GetRawText() );
		}
	}

	[Fact]
	public void PathsFollowTheOriginalPointForPoint()
	{
		int index = 0;
		foreach ( var test in Corpus().GetProperty( "paths" ).EnumerateArray() )
		{
			int mode = test.GetProperty( "mode" ).GetInt32();
			int origin = test.GetProperty( "origin" ).GetInt32();
			var rows = test.GetProperty( "rows" ).EnumerateArray().Select( r => r.GetString()! ).ToArray();
			NativeTile At( int x, int y )
			{
				int rx = x - origin, ry = y - origin;
				if ( ry >= -1 && ry <= rows.Length && rx >= -1 && rx <= rows.Length )
				{
					bool solid = ry < 0 || ry >= rows.Length || rx < 0 || rx >= rows.Length || rows[ry][rx] == '#';
					return new NativeTile( solid ? 2 : mode == 0 ? 1 : 0 );
				}
				return default;
			}

			var search = new NativePathSearch(
				( cell, direction ) => NativeTileEdges.IsClosed( At, cell.X, cell.Y, direction, mode ) );
			var start = test.GetProperty( "start" );
			var target = test.GetProperty( "target" );
			var path = search.Find( new NativeCell( start[0].GetByte(), start[1].GetByte() ),
				new NativeCell( target[0].GetByte(), target[1].GetByte() ) );

			var expected = test.GetProperty( "path" );
			var native = expected.ValueKind == JsonValueKind.Null
				? "none"
				: string.Join( ',', expected.EnumerateArray().Select( v => v.GetInt32() ) );
			var ported = path == null ? "none" : string.Join( ',', path.Select( p => $"{p.X},{p.Y}" ) );
			Assert.True( native == ported, $"case {index}: original {native}, port {ported}" );
			index++;
		}
	}
}
