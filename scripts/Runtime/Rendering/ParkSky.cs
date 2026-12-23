using Godot;
using System.Linq;

/// <summary>
/// A park's sky from the three pictures in its sky/ folder: sky_rgb.tga is the dome seen from
/// below, sky_cyl.tga the band standing on the horizon and sky.tga the clouds, its alpha giving
/// their density. The clouds drift as the lobby's do; the motion is an OpenTPI choice.
/// Moons and planets come from the level's SkyObjects.
/// </summary>
public static class ParkSky
{
	public static void Apply( Godot.Environment environment, string level )
	{
		if ( environment.Sky is not { SkyMaterial: ShaderMaterial material } sky )
			return;

		var dome = Load( level, "sky_rgb.tga" );
		var band = Load( level, "sky_cyl.tga" );
		var clouds = Load( level, "sky.tga" );
		bool found = dome != null && band != null && clouds != null;
		material.SetShaderParameter( "level_sky", found );
		material.SetShaderParameter( "storm", 0f );
		if ( !found )
			return;

		// How dense a cloud is differs a lot between parks: stretch each picture's own range.
		using var image = clouds!.GetImage();
		if ( image.IsCompressed() ) image.Decompress();
		var alpha = new byte[64 * 64];
		for ( int y = 0; y < 64; y++ )
		for ( int x = 0; x < 64; x++ )
			alpha[y * 64 + x] = (byte)image.GetPixel( x * image.GetWidth() / 64, y * image.GetHeight() / 64 ).A8;
		var sorted = alpha.OrderBy( a => a ).ToArray();
		float thin = sorted[sorted.Length * 30 / 100] / 255f;
		float thick = sorted[sorted.Length * 98 / 100] / 255f;
		image.GenerateMipmaps();

		material.SetShaderParameter( "dome", dome );
		material.SetShaderParameter( "band", band );
		material.SetShaderParameter( "clouds", ImageTexture.CreateFromImage( image ) );
		material.SetShaderParameter( "cloud_range", new Vector2( thin - 0.02f, Mathf.Max( thick, thin + 0.05f ) ) );
		var moons = SamLoader.LoadSkyObjects( level );
		for ( int i = 0; i < 2; i++ )
		{
			var moon = i < moons.Count ? moons[i] : null;
			var picture = moon != null ? Load( level, moon.Filename ) : null;
			material.SetShaderParameter( $"moon{i}_size", picture != null ? moon!.Size * 0.25f / moon.Position.Length() : 0f );
			if ( picture == null )
				continue;
			// The level's second ground axis runs the other way in Godot.
			material.SetShaderParameter( $"moon{i}_at", new Vector3( moon!.Position.X, moon.Position.Y, -moon.Position.Z ).Normalized() );
			material.SetShaderParameter( $"moon{i}_front", moon.Front );
			material.SetShaderParameter( $"moon{i}", CutOut( picture ) );
		}

		// The clouds drift, so the sky's reflection map is redrawn: keep it small.
		sky.RadianceSize = Sky.RadianceSizeEnum.Size32;
	}

	// Water's moon has no alpha, only a black surround: cut it away from the edges inwards,
	// which leaves the black eyes of the snowman's face.
	private static ImageTexture CutOut( ImageTexture picture )
	{
		using var image = picture.GetImage();
		if ( image.IsCompressed() ) image.Decompress();
		if ( image.DetectAlpha() != Image.AlphaMode.None )
			return picture;

		image.Convert( Image.Format.Rgba8 );
		int width = image.GetWidth(), height = image.GetHeight();
		var open = new System.Collections.Generic.Stack<Vector2I>();
		for ( int x = 0; x < width; x++ ) { open.Push( new( x, 0 ) ); open.Push( new( x, height - 1 ) ); }
		for ( int y = 0; y < height; y++ ) { open.Push( new( 0, y ) ); open.Push( new( width - 1, y ) ); }
		while ( open.TryPop( out var at ) )
		{
			if ( at.X < 0 || at.Y < 0 || at.X >= width || at.Y >= height ) continue;
			var colour = image.GetPixelv( at );
			if ( colour.A == 0f || colour.Luminance > 0.06f ) continue;
			image.SetPixelv( at, new Color( colour, 0f ) );
			open.Push( at + Vector2I.Left ); open.Push( at + Vector2I.Right );
			open.Push( at + Vector2I.Up ); open.Push( at + Vector2I.Down );
		}

		return ImageTexture.CreateFromImage( image );
	}

	private static ImageTexture? Load( string level, string name )
	{
		var path = $"levels/{level}/sky/{name}";
		return TpiLoader.TextureExists( path ) ? TpiLoader.LoadTexture( path ) : null;
	}
}
