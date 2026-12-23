namespace OpenTP;

public enum TextureAlphaMode { Opaque, Cutout, Blend }

/// <summary>
/// Transparency class of a texture, after the native renderer's rules
/// (docs/decompile/subsystem-renderer.md). <see cref="Reference"/> is the alpha
/// test threshold: texels below it are discarded.
/// </summary>
public readonly record struct TextureAlpha( TextureAlphaMode Mode, float Reference )
{
	private const byte OpaqueFrom = 0xf0;          // native 006b73a0 and 006d96d0
	private const float LowReference = 0x10 / 255f;  // native DAT_0093f4cc
	private const float HighReference = 0xf0 / 255f; // native DAT_0093f4d0

	/// <param name="rgba">RGBA8 pixels.</param>
	/// <param name="palette">True for a palettised SHPI/FSH texture.</param>
	public static TextureAlpha Classify( ReadOnlySpan<byte> rgba, bool palette )
	{
		int pixels = rgba.Length / 4, below = 0, partial = 0;
		for ( int i = 3; i < rgba.Length; i += 4 )
		{
			if ( rgba[i] >= OpaqueFrom ) continue;
			below++;
			if ( rgba[i] > 0 ) partial++;
		}

		if ( below == 0 )
			return new( TextureAlphaMode.Opaque, 0f );

		// The game blends every palette texture that has any alpha. With only
		// fully clear texels below the threshold a plain cut-out gives the same image.
		if ( palette )
			return new( partial == 0 ? TextureAlphaMode.Cutout : TextureAlphaMode.Blend, LowReference );

		// True colour: blended when at least 5% of the texels are partly transparent.
		return partial >= pixels * 5 / 100
			? new( TextureAlphaMode.Blend, LowReference )
			: new( TextureAlphaMode.Cutout, HighReference );
	}
}
