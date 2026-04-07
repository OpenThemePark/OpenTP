using Godot;
using System;

/// <summary>
/// Generates a per-tile-resolution terrain texture from base.lnd + proc_tex/control.fsh.
///
/// control.fsh  — SHPI G231, one "cont" entry (0xFB indexed, RefPack-compressed).
///                Decompresses to 384×344 palette indices that span the park.
/// base.lnd     — 256-RGBA palette at offset 0x14.
///
/// Output texture: (tileGridW × pixelsPerTile) × (tileGridH × pixelsPerTile).
/// The control image is bilinearly resampled to that resolution, giving the terrain
/// gradient colour at the precision the original game offered (16 / 32 / 64 px/tile).
/// </summary>
public static class TerrainTextureGen
{
	private const int LndPaletteOffset = 0x14;

	/// <summary>
	/// Generate terrain texture.
	/// tileGridW = tile count in U direction (rty span, bbMaxTy−bbMinTy+1).
	/// tileGridH = tile count in V direction (rtx span, bbMaxTx−bbMinTx+1).
	/// pixelsPerTile must be 16, 32, or 64 (matches original game config options).
	/// Returns null on any parse / decompress failure.
	/// </summary>
	public static ImageTexture? Generate(
		byte[] lndBytes,
		byte[] controlFshBytes,
		int    tileGridW,
		int    tileGridH,
		int    pixelsPerTile = 32 )
	{
		if ( lndBytes == null || controlFshBytes == null ) return null;
		if ( tileGridW <= 0 || tileGridH <= 0 ) return null;
		pixelsPerTile = Math.Clamp( pixelsPerTile, 1, 64 );

		// Parse LND palette (256 × RGBA at offset 0x14, version byte 0x03)
		if ( lndBytes.Length < LndPaletteOffset + 256 * 4 || lndBytes[0] != 0x03 ) return null;
		var palette = new byte[256 * 4];
		Buffer.BlockCopy( lndBytes, LndPaletteOffset, palette, 0, 256 * 4 );

		// Extract raw 8-bit palette indices from control.fsh
		if ( !ExtractShpiIndices( controlFshBytes, out int ctrlW, out int ctrlH, out byte[]? indices ) )
			return null;
		if ( indices == null ) return null;

		// Generate output at per-tile resolution using bilinear resampling of the control image
		int outW = tileGridW * pixelsPerTile;
		int outH = tileGridH * pixelsPerTile;
		var rgba = new byte[outW * outH * 4];

		for ( int oy = 0; oy < outH; oy++ )
		for ( int ox = 0; ox < outW; ox++ )
		{
			// Map output pixel to a float coordinate in the control image
			float cx = ( ox + 0.5f ) * ctrlW / outW - 0.5f;
			float cy = ( oy + 0.5f ) * ctrlH / outH - 0.5f;

			// Bilinear neighbourhood, clamped to control image bounds
			int cx0 = Math.Max( 0, (int)MathF.Floor( cx ) );
			int cy0 = Math.Max( 0, (int)MathF.Floor( cy ) );
			int cx1 = Math.Min( ctrlW - 1, cx0 + 1 );
			int cy1 = Math.Min( ctrlH - 1, cy0 + 1 );
			float fx = Math.Clamp( cx - cx0, 0f, 1f );
			float fy = Math.Clamp( cy - cy0, 0f, 1f );

			// Sample palette at 4 corners
			int p00 = indices[cy0 * ctrlW + cx0] * 4;
			int p10 = indices[cy0 * ctrlW + cx1] * 4;
			int p01 = indices[cy1 * ctrlW + cx0] * 4;
			int p11 = indices[cy1 * ctrlW + cx1] * 4;

			// Bilinear lerp of RGBA channels
			int dst = ( oy * outW + ox ) * 4;
			for ( int c = 0; c < 3; c++ )
			{
				rgba[dst + c] = (byte)(
					palette[p00 + c] * (1f - fx) * (1f - fy) +
					palette[p10 + c] * fx         * (1f - fy) +
					palette[p01 + c] * (1f - fx) * fy         +
					palette[p11 + c] * fx         * fy         + 0.5f );
			}
			rgba[dst + 3] = 255;
		}

		var img = Image.CreateFromData( outW, outH, false, Image.Format.Rgba8, rgba );
		return ImageTexture.CreateFromImage( img );
	}

	// ── SHPI parser ────────────────────────────────────────────────────────────

	private static bool ExtractShpiIndices(
		byte[] file, out int width, out int height, out byte[]? indices )
	{
		width = 0; height = 0; indices = null;
		if ( file == null || file.Length < 24 ) return false;

		try
		{
			using var ms = new System.IO.MemoryStream( file, false );
			using var br = new System.IO.BinaryReader( ms );

			// SHPI header: magic(4) + totalSize(4) + entryCount(4) + dirTag(4) = 16 bytes
			var magic = br.ReadBytes( 4 );
			if ( magic[0] != 'S' || magic[1] != 'H' || magic[2] != 'P' || magic[3] != 'I' )
				return false;

			br.ReadUInt32();               // totalSize (ignored)
			int count = (int)br.ReadUInt32();
			br.ReadBytes( 4 );             // dirTag ("G231")

			if ( count < 1 ) return false;

			// First directory entry: 4-byte name + 4-byte offset
			br.ReadBytes( 4 );             // name ("cont")
			int imgOffset = (int)br.ReadUInt32();
			if ( imgOffset < 16 || imgOffset + 16 > file.Length ) return false;

			// Image record: type(1) + size24LE(3) + width(2) + height(2) + cx(2) + cy(2) + flags(4) = 16 bytes
			ms.Position = imgOffset;
			br.ReadByte();                 // type (0xFB)
			int b0 = br.ReadByte(), b1 = br.ReadByte(), b2 = br.ReadByte();
			int recordSize = b0 | (b1 << 8) | (b2 << 16);
			width  = br.ReadUInt16();
			height = br.ReadUInt16();
			br.ReadInt16();                // centerX (ignored)
			br.ReadInt16();                // centerY (ignored)
			br.ReadUInt32();               // flags   (ignored)

			if ( width <= 0 || height <= 0 || recordSize < 16 ) return false;

			int payloadOffset = imgOffset + 16;
			int payloadSize   = recordSize - 16;
			if ( payloadOffset + payloadSize > file.Length ) return false;

			var payload = new byte[payloadSize];
			Buffer.BlockCopy( file, payloadOffset, payload, 0, payloadSize );

			byte[] raw = IsRefPackPayload( payload )
				? new OpenTPW.Refpack( payload ).Decompress().ToArray()
				: payload;

			int pixelCount = width * height;
			if ( raw.Length < pixelCount ) return false;

			indices = new byte[pixelCount];
			Buffer.BlockCopy( raw, 0, indices, 0, pixelCount );
			return true;
		}
		catch { return false; }
	}

	private static bool IsRefPackPayload( byte[] data )
	{
		if ( data == null || data.Length < 2 ) return false;
		byte b = data[0];
		return b is 0x10 or 0x11 or 0x12 or 0x50 or 0x90 or 0x91 or 0x92;
	}
}
