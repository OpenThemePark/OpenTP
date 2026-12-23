using System.IO;
using System.Linq;
using Xunit;

namespace OpenTP.Files.Tests;

public sealed class RseClipsTests
{
	[Theory]
	[InlineData( 0, 0, "ridec1.md2|ridec.md2" )]
	[InlineData( 5, 1, "ridem2.md2" )]
	[InlineData( 11, 0, "rideo1.md2|rideo.md2" )]
	[InlineData( 12, 0, "" )]
	[InlineData( 5, -1, "" )]
	public void Names_clips_from_the_native_letter_table( int id, int section, string expected )
		=> Assert.Equal( expected, string.Join( "|", RseClips.FileNames( "ride", id, section ) ) );

	[Theory]
	[InlineData( "arabian", "Gates", 5, 1 )]
	[InlineData( "fantasy", "gates", 6, 0 )]
	[InlineData( "hallow", "gates", 5, 0 )]
	[InlineData( "jungle", "gates", 5, 0 )]
	[InlineData( "science", "Gates", 5, 0 )]
	[InlineData( "water", "Gates", 5, 0 )]
	public void Reads_the_close_clip_from_each_gate_script( string level, string wad, int id, int section )
	{
		var root = new DirectoryInfo( Directory.GetCurrentDirectory() );
		while ( root != null && !Directory.Exists( Path.Combine( root.FullName, "OGData" ) ) ) root = root.Parent;
		if ( root == null ) return; // shipped data is not part of the repository
		var archive = new WadArchive( Path.Combine( root.FullName, "OGData", "Data", "levels", level, "features", wad + ".wad" ) );
		var name = archive.GetFiles( "" ).Select( Path.GetFileName ).First( f => f!.EndsWith( "Gates.RSE", System.StringComparison.OrdinalIgnoreCase ) );
		var script = new RseFile( new MemoryStream( archive.GetFile( name! ).GetData() ) );

		Assert.True( RseClips.TryGetGateCloseClip( script, out int animationId, out int part ) );
		Assert.Equal( (id, section), (animationId, part) );
	}
}
