using System;
using System.Collections.Generic;
using Godot;
using OpenTP;

/// <summary>
/// Materials of models, floors and paths. The texture's alpha alone picks the
/// opaque, cut-out or blended shader, as in the native renderer
/// (docs/decompile/subsystem-renderer.md). Change a surface's texture with
/// <see cref="SetTexture"/> so the shader follows.
/// </summary>
public static class SurfaceMaterials
{
	private static readonly StringName ModeMeta = "alpha_mode";
	private static readonly StringName ReferenceMeta = "alpha_ref";

	// Indexed by TextureAlphaMode: three clamped shaders, then three repeating ones.
	private static readonly Shader[] Linear = WithClamped(
		GD.Load<Shader>( "res://shaders/surface_opaque.gdshader" ),
		GD.Load<Shader>( "res://shaders/surface_cutout.gdshader" ),
		GD.Load<Shader>( "res://shaders/surface_blend.gdshader" ) );
	private static Shader[]? _nearest;
	// Every shader that samples a surface, and its code as written.
	private static readonly Shader[] Surfaces = [.. Linear,
		GD.Load<Shader>( "res://shaders/water.gdshader" ),
		GD.Load<Shader>( "res://shaders/lake_wiggle.gdshader" ),
		GD.Load<Shader>( "res://shaders/unlit.gdshader" )];
	private static readonly string[] Authored = Array.ConvertAll( Surfaces, shader => shader.Code );
	private static TextureSampling _sampling = TextureSampling.Smooth;
	private static bool _lit;

	/// <summary>The player's texture filtering, applied to every surface at once.</summary>
	public static void SetSampling( TextureSampling sampling )
	{
		if ( sampling == _sampling )
			return;
		_sampling = sampling;
		Rewrite();
	}

	/// <summary>
	/// Lets the sun, its shadows, ambient occlusion and the rim light act on the
	/// surfaces (see <see cref="ParkLighting"/>). Off is the authored, unshaded code.
	/// </summary>
	public static void SetLit( bool lit )
	{
		if ( lit == _lit )
			return;
		_lit = lit;
		Rewrite();
	}

	private static void Rewrite()
	{
		string hint = _sampling switch
		{
			TextureSampling.Pixel => "filter_nearest_mipmap",
			TextureSampling.Smooth => "filter_linear_mipmap",
			_ => "filter_linear_mipmap_anisotropic",
		};
		for ( int i = 0; i < Surfaces.Length; i++ )
			Surfaces[i].Code = Lit( Authored[i] ).Replace( "filter_linear_mipmap", hint );
		if ( _nearest == null )
			return;
		for ( int i = 0; i < _nearest.Length; i++ )
			_nearest[i].Code = Lit( Authored[i] ).Replace( "filter_linear_mipmap", "filter_nearest" );
	}

	// Water, lake and sky shaders do not have this line and stay as written.
	private const string AlbedoLine = "ALBEDO = col.rgb * COLOR.rgb * HoverBrightness * TileBrightness;";

	// Floors and several models are wound or store normals pointing away from the side
	// that is seen, which left them unlit: light the visible side. Then the hover rim.
	private const string RimCode = """

		if (dot(NORMAL, VIEW) < 0.0) {
			NORMAL = -NORMAL;
		}
		EMISSION = mix(ALBEDO, vec3(1.0), 0.5) * park_rim * HoverRim
			* pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.5);
	""";

	// The wrap keeps the far side of thin double-sided surfaces from turning black.
	private const string LightCode = """

	void light() {
		DIFFUSE_LIGHT += clamp(dot(NORMAL, LIGHT) * 0.7 + 0.3, 0.0, 1.0) * ATTENUATION * LIGHT_COLOR / PI;
	}
	""";

	private static string Lit( string code )
	{
		if ( !_lit || !code.Contains( AlbedoLine ) || !code.Contains( "unshaded" ) )
			return code;
		return code
			.Replace( "unshaded", "specular_disabled" )
			.Replace( "uniform sampler2D Color", "global uniform float park_rim;\nuniform sampler2D Color" )
			.Replace( AlbedoLine, AlbedoLine + RimCode ) + LightCode;
	}

	private static Shader[] WithClamped( params Shader[] repeating )
		=> [.. Variants( repeating, "repeat_enable", "repeat_disable" ), .. repeating];

	private static Shader[] Variants( Shader[] shaders, string from, string to )
		=> Array.ConvertAll( shaders, shader => new Shader { Code = shader.Code.Replace( from, to ) } );

	public static void Tag( Texture2D texture, TextureAlpha alpha )
	{
		texture.SetMeta( ModeMeta, (int)alpha.Mode );
		texture.SetMeta( ReferenceMeta, alpha.Reference );
	}

	public static TextureAlpha AlphaOf( Texture2D texture )
	{
		if ( texture.HasMeta( ModeMeta ) )
			return new( (TextureAlphaMode)texture.GetMeta( ModeMeta ).AsInt32(), texture.GetMeta( ReferenceMeta ).AsSingle() );

		// Untagged textures come from image files: treat them as true colour.
		var alpha = new TextureAlpha( TextureAlphaMode.Opaque, 0f );
		using ( var image = texture.GetImage() )
		{
			if ( image != null )
			{
				if ( image.IsCompressed() ) image.Decompress();
				image.Convert( Image.Format.Rgba8 );
				var data = image.GetData();
				alpha = TextureAlpha.Classify( data.AsSpan( 0, image.GetWidth() * image.GetHeight() * 4 ), palette: false );
			}
		}
		Tag( texture, alpha );
		return alpha;
	}

	/// <summary>
	/// A texture stops at its edges unless the model material asks it to wrap
	/// (flags 0x10/0x20) or the surface scrolls; repeating it anyway bleeds the
	/// opposite edge in as a line along the border.
	/// </summary>
	public static ShaderMaterial Create( Texture2D texture, bool repeat = false )
	{
		var material = new ShaderMaterial();
		if ( repeat ) material.Shader = Linear[3];
		SetTexture( material, texture );
		return material;
	}

	/// <summary>Sets the "Color" texture; materials with another shader keep it.</summary>
	public static void SetTexture( ShaderMaterial material, Texture2D texture )
	{
		var family = Linear;
		int index = material.Shader == null ? 0 : Array.IndexOf( family, material.Shader );
		if ( index < 0 && _nearest != null )
			index = Array.IndexOf( family = _nearest, material.Shader );
		if ( index >= 0 )
		{
			var alpha = AlphaOf( texture );
			material.Shader = family[index / 3 * 3 + (int)alpha.Mode];
			if ( alpha.Mode != TextureAlphaMode.Opaque )
				material.SetShaderParameter( "AlphaRef", alpha.Reference );
		}
		material.SetShaderParameter( "Color", texture );
	}

	/// <summary>Switches a surface material between linear and nearest filtering.</summary>
	public static void SetFiltering( ShaderMaterial material, bool nearest )
	{
		_nearest ??= Array.ConvertAll( Authored[..Linear.Length],
			code => new Shader { Code = Lit( code ).Replace( "filter_linear_mipmap", "filter_nearest" ) } );
		int index = Array.IndexOf( Linear, material.Shader );
		if ( index < 0 ) index = Array.IndexOf( _nearest, material.Shader );
		if ( index >= 0 ) material.Shader = ( nearest ? _nearest : Linear )[index];
	}
}
