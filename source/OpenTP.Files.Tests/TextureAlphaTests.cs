using Xunit;

namespace OpenTP.Files.Tests;

public class TextureAlphaTests
{
	private static byte[] Pixels( params byte[] alphas )
	{
		var rgba = new byte[alphas.Length * 4];
		for ( int i = 0; i < alphas.Length; i++ ) rgba[i * 4 + 3] = alphas[i];
		return rgba;
	}

	private static byte[] Mostly( byte alpha, int count, int total )
		=> Pixels( Enumerable.Range( 0, total ).Select( i => i < count ? alpha : (byte)255 ).ToArray() );

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void AlphaFrom0xF0IsOpaque( bool palette )
		=> Assert.Equal( TextureAlphaMode.Opaque, TextureAlpha.Classify( Pixels( 255, 0xf0 ), palette ).Mode );

	[Fact]
	public void PaletteBlendsAnyPartialAlpha()
		=> Assert.Equal( TextureAlphaMode.Blend, TextureAlpha.Classify( Mostly( 128, 1, 100 ), palette: true ).Mode );

	[Fact]
	public void PaletteBinaryAlphaIsACutout()
	{
		var alpha = TextureAlpha.Classify( Mostly( 0, 40, 100 ), palette: true );
		Assert.Equal( TextureAlphaMode.Cutout, alpha.Mode );
		Assert.Equal( 0x10 / 255f, alpha.Reference );
	}

	[Theory]
	[InlineData( 4, TextureAlphaMode.Cutout )]
	[InlineData( 5, TextureAlphaMode.Blend )]
	public void TrueColourBlendsFromFivePercentPartialAlpha( int partial, TextureAlphaMode expected )
		=> Assert.Equal( expected, TextureAlpha.Classify( Mostly( 128, partial, 100 ), palette: false ).Mode );
}
