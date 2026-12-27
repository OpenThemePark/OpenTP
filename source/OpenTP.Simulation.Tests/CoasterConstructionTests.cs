using OpenTP.Simulation.Visitors;
using Xunit;
using Cell = Godot.Vector2I;
using Point = Godot.Vector3;

namespace OpenTP.Simulation.Tests;

public sealed class CoasterConstructionTests
{
	[Theory]
	[InlineData( 29.17557f, 30f, 44.17557f )]
	[InlineData( 15f, 42.426407f, 36.213203f )]
	[InlineData( 15f, 28.284271f, 29.142136f )]
	[InlineData( -8f, 30f, 10f )]
	[InlineData( 90f, 40f, 100f )]
	public void Loop_pair_uses_world_height_of_last_regular_marker( float reference, float span, float expected )
		=> Assert.Equal( expected, CoasterHeight.LoopSupport( reference, span, 10, 100 ), 4 );

	// Inc 0048de20. Asymmetric rounding of the absolute cell is observable on diagonals.
	[Theory]
	[InlineData( 55, 60, 56, 60 )]
	[InlineData( 65, 60, 64, 60 )]
	[InlineData( 60, 55, 60, 56 )]
	[InlineData( 55, 55, 57, 57 )]
	[InlineData( 65, 65, 62, 62 )]
	[InlineData( 55, 65, 57, 62 )]
	public void Prefab_returns_towards_previous_support( int x, int y, int endX, int endY )
		=> Assert.Equal( new Cell( endX, endY ), CoasterLoopPlacement.ReturnTile( new( x, y ), new( 60, 60 ) ) );

	// tools/native_loop_reach.py exercises the actual bounds, independent of terrain and occupancy.
	[Theory]
	[InlineData( 3, 0, false, false )]
	[InlineData( -3, 0, false, true )]
	[InlineData( 3, 1, false, true )]
	[InlineData( 0, 3, false, true )]
	[InlineData( -2, 0, false, false )]
	[InlineData( -9, 0, false, true )]
	[InlineData( -10, 0, false, false )]
	[InlineData( 3, 0, true, false )]
	[InlineData( -3, 0, true, false )]
	[InlineData( 3, 1, true, true )]
	[InlineData( 0, 3, true, false )]
	public void First_loop_support_obeys_its_own_controls( int dx, int dy, bool station, bool allowed )
		=> Assert.Equal( allowed, CoasterLoopPlacement.InReach( new( 55, 60 ), new( 60, 60 ), new( 60 + dx, 60 + dy ), station ) );

	// Synthetic world markers from native_loop_heading.py with Z reflected into Godot.
	[Theory]
	[InlineData( 80, 15, 60, -90 )]
	[InlineData( 50, 15, 90, -111.31055f )]
	[InlineData( 50, 35, 90, -112.5f )]
	[InlineData( 20, 35, 100, -135 )]
	[InlineData( 60, 35, 80, -103.28253f )]
	[InlineData( 80, 35, 60, 0 )]
	public void Loop_exit_faces_the_native_heading_in_a_bend( int x, int y, int z, float degrees )
	{
		var axis = CoasterLoopPlacement.Heading( new( 60, 35, -60 ), new( 20, 35, -60 ), new Point( x, y, -z ), false );
		Assert.InRange( Math.Abs( Math.Atan2( axis.X, -axis.Z ) * 180 / Math.PI - degrees ), 0, 0.00005 );
	}

	[Fact]
	public void Unfinished_loop_uses_previous_chord_until_the_next_support_exists()
	{
		Point p = new( 0, 15, -60 ), a = new( 60, 35, -60 ), b = new( 20, 35, -60 );
		Assert.Equal( Point.Right, CoasterLoopPlacement.Heading( p, a, null, true ) );
		Assert.Equal( Point.Left, CoasterLoopPlacement.Heading( a, b, null, false, p ) );
		Assert.Equal( Point.Right, CoasterLoopPlacement.Heading( a, b, null, false, new Point( 120, 15, -60 ) ) );
		Assert.Equal( Point.Forward, CoasterLoopPlacement.Heading( new( 0, 35, -60 ), a, b, true ) );
	}

	// Game.exe 004722d0, empty cell. See tools/native_coaster_loft_x86.py.
	[Theory]
	[InlineData( 15f, 100f, 8f, 15f )] // Log Mill, initial pylon
	[InlineData( 20f, 100f, 10f, 20f )]
	[InlineData( 10f, 100f, 15f, 15f )]
	[InlineData( 15f, 100f, -2f, 15f )]
	[InlineData( 15f, 100f, 14.75f, 15f )]
	[InlineData( 15f, 100f, 15f, 15f )]
	[InlineData( 15f, 100f, 15.25f, 15.25f )]
	[InlineData( 15f, 100f, 99.75f, 99.75f )]
	[InlineData( 15f, 100f, 100f, 100f )]
	[InlineData( 15f, 100f, 100.25f, 100f )]
	[InlineData( 10f, 70f, 70.25f, 70f )]
	public void First_support_obeys_native_loft_bounds( float low, float high, float requested, float expected )
		=> Assert.Equal( expected, CoasterHeight.Pylon( requested, low, high ) );

	[Fact]
	public void Flat_guides_fill_four_complete_tiles_without_borders_or_stacked_duplicates()
	{
		int sampled = 0;
		var (v, indices) = CoasterGuideMesh.Build(
			[new( 0, 0 ), new( 1, 0 ), new( 0, 1 ), new( 1, 1 ), new( 1, 0 )],
			p => { sampled++; return new Point( 10 * p.Y, 7, -10 * p.X ); } );
		Assert.Equal( 9, sampled );
		Assert.Equal( 13, v.Length );
		Assert.Equal( 48, indices.Length );
		Assert.All( v, p => Assert.Equal( 7f, p.Y ) );
		Assert.Equal( 20f, v.Max( p => p.X ) - v.Min( p => p.X ) );
		Assert.Equal( 20f, v.Max( p => p.Z ) - v.Min( p => p.Z ) );
		for ( int i = 0; i < indices.Length; i += 3 )
		{
			var a = v[indices[i]];
			var b = v[indices[i+1]];
			var c = v[indices[i+2]];
			Assert.Equal( 25f, (b-a).Cross( c-a ).Y * 0.5f );
		}
	}

	[Fact]
	public void Sloped_guides_use_the_floor_centres_and_share_both_edge_vertices()
	{
		var (v, i) = CoasterGuideMesh.Build( [new Cell( 0, 0 ), new Cell( 1, 0 )],
			p => new Point( 10 * p.Y, p.X * p.X * 4 + 2 * p.Y, -10 * p.X ) );
		Assert.Equal( 8, v.Length );
		Assert.Equal( 24, i.Length );
		Assert.Equal( i[7], i[12] );
		Assert.Equal( i[4], i[13] );
		Assert.Equal( new Point( 5, 3, -5 ), v[i[2]] );
		Assert.Equal( new Point( 5, 11, -15 ), v[i[14]] );
	}

	[Fact]
	public void Empty_guide_does_not_query_the_terrain()
	{
		var (v, i) = CoasterGuideMesh.Build( [], _ => throw new InvalidOperationException() );
		Assert.Empty( v );
		Assert.Empty( i );
	}
}
