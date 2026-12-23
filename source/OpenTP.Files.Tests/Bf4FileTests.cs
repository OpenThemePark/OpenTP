namespace OpenTP.Files.Tests;

public sealed class Bf4FileTests
{
	private static string? FindCashFont()
	{
		var root = new DirectoryInfo( Directory.GetCurrentDirectory() );
		while ( root != null && !Directory.Exists( Path.Combine( root.FullName, "OGData" ) ) ) root = root.Parent;
		return root == null ? null
			: Path.Combine( root.FullName, "OGData", "Data", "Language", "English", "CASHBIG.bf4" );
	}

	[Fact]
	public void CashBig_has_the_money_glyphs()
	{
		if ( FindCashFont() is not { } path || !File.Exists( path ) )
			return; // shipped data is not part of the repository

		var font = new BF4File( path );
		foreach ( char c in "$-0123456789" )
		{
			var glyph = Assert.Single( font.Glyphs, g => g.CharacterCode == c );
			var alpha = BF4File.DecodeAlpha( glyph );
			Assert.Equal( glyph.Width * glyph.Height, alpha.Length );
			Assert.Contains( alpha, a => a > 0 );
		}
	}

	[Theory]
	[InlineData( 0u, new byte[] { 0xF0, 0x80 }, new byte[] { 255, 0, 136, 0 } )]
	[InlineData( 2u, new byte[] { 0xA0 }, new byte[] { 255, 0, 255, 0 } )]
	public void DecodeAlpha_reads_both_encodings( uint encoding, byte[] data, byte[] expected )
	{
		var glyph = new BF4Glyph( 0, 'x', 0, 2, encoding, 2, 2, 0, 0, 2, data );

		Assert.Equal( expected, BF4File.DecodeAlpha( glyph ) );
	}
}
