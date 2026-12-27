using System.Text;
using System.Text.RegularExpressions;

namespace OpenTP.Files.Tests;

public sealed class CoasterRailSectionsTests
{
	private static CoasterRailSections Read( string park, string ride )
	{
		string root = Environment.GetEnvironmentVariable( "OPENTPI_WORLD" ) ??
			Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "../../../../../OGData/Data" ) );
		using var archive = new WadArchive( Path.Combine( root, "levels", park, "rides", ride + ".wad" ) );
		string text = Encoding.Latin1.GetString( archive.GetFile( "coaster.sam" ).GetData() );
		return CoasterRailSections.Read( key =>
			Regex.Match( text, $@"(?m)^{Regex.Escape( key )}[ \t]+([^ \t\r\n]+)" ) is { Success: true } match
				? match.Groups[1].Value : null );
	}

	[Fact]
	public void EscapeVelocityUsesBothAuthoredChainsAndOnlyAdjacentProfiles()
	{
		var rails = Read( "space", "megacost" );
		Assert.Equal( 8, rails.Standard.Points.Length );
		Assert.Equal( 10, rails.Winch.Points.Length );
		Assert.Equal( 6, rails.Standard.Edges.Length );
		Assert.Equal( 6, rails.Winch.Edges.Length );
		Assert.Equal( (1, 4, 3), rails.Winch.Edges[2] );
		Assert.Equal( (1, 8, 9), rails.Winch.Edges[5] );
		Assert.Equal( (2.6f, 0f, .28125f), rails.Winch.Points[8] );
		Assert.Equal( (3.2f, 1.2f, .71875f), rails.Winch.Points[9] );
		Assert.Same( rails.Standard.Points, rails.Ring( false, false ) );
		Assert.Same( rails.Winch.Points, rails.Ring( true, true ) );
		foreach ( bool before in new[] { false, true } )
		foreach ( bool after in new[] { false, true } )
		{
			var ring = rails.Ring( before, after );
			Assert.Equal( before != after ? 18 : (after ? 10 : 8), ring.Length );
			foreach ( bool lift in new[] { before, after } )
			{
				var profile = lift ? rails.Winch : rails.Standard;
				foreach ( var edge in profile.Edges )
				foreach ( int point in new[] { edge.From, edge.To } )
					Assert.Equal( profile.Points[point], ring[rails.Offset( lift, ring.Length ) + point] );
			}
		}
	}

	[Fact]
	public void SharedTroughRetainsWaterAndRatchetMaterials()
	{
		var rails = Read( "fantasy", "b_drip" );
		Assert.Same( rails.Standard.Points, rails.Winch.Points );
		Assert.Contains( (1, 5, 6), rails.Standard.Edges );
		Assert.Contains( (2, 5, 6), rails.Winch.Edges );
	}

	[Fact]
	public void MinecartUsesOneGeometryForTwoEdgeBlocks()
	{
		var rails = Read( "jungle", "minecart" );
		Assert.Equal( 9, rails.Standard.Points.Length );
		Assert.Same( rails.Standard.Points, rails.Winch.Points );
		Assert.Same( rails.Standard.Points, rails.Ring( true, false ) );
		Assert.NotSame( rails.Standard.Edges, rails.Winch.Edges );
	}
}
