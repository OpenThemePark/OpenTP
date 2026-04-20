namespace OpenTP;

/// <summary>
/// TPI sprite sheet format (.TPC / .FPC).
///
/// Layout:
///   [0x00] uint16 cols         — sprite grid columns
///   [0x02] uint16 rows         — sprite grid rows
///   [0x04] uint32 frame_count  — total animation frames
///   [0x08] 256 × BGRA (1024 bytes) — 8-bit indexed colour palette (on-disk byte order: B,G,R,A)
///   [0x408] frame entries (sequential, no offset table):
///     uint32  data_size       — compressed pixel byte count (PackBits)
///     uint16  width
///     uint16  height
///     int16   center_x        — sprite pivot point (typically 128)
///     int16   center_y
///     int32   draw_offset_x   — draw offset relative to pivot
///     int32   draw_offset_y
///     byte[]  compressed_data — row-packed pixel data:
///                               for each scanline, 1 byte compressed-length
///                               followed by a Bullfrog PackBits-style payload
///                               where literal runs use count=n and repeat runs use count=256-n
/// </summary>
public class TPCFile : BaseFormat
{
    public ushort Cols { get; private set; }
    public ushort Rows { get; private set; }
    public IReadOnlyList<TPCFrame> Frames { get; private set; } = [];

    /// <summary>RGBA palette, 256 entries.</summary>
    public (byte R, byte G, byte B, byte A)[] Palette { get; private set; } = new (byte, byte, byte, byte)[256];

    public TPCFile( Stream stream ) => ReadFromStream( stream );
    public TPCFile( string path ) => ReadFromFile( path );

    protected override void ReadFromStream( Stream stream )
    {
        using var r = new BinaryReader( stream );

        Cols = r.ReadUInt16();
        Rows = r.ReadUInt16();
        uint frameCount = r.ReadUInt32();

        // 256-entry palette stored as BGRA on disk — normalize to (R,G,B,A)
        for ( int i = 0; i < 256; i++ )
        {
            byte b = r.ReadByte();
            byte g = r.ReadByte();
            byte rv = r.ReadByte();
            byte a = r.ReadByte();
            Palette[i] = (rv, g, b, a);
        }

        var frames = new List<TPCFrame>( (int)frameCount );
        for ( int i = 0; i < frameCount; i++ )
        {
            uint dataSize = r.ReadUInt32();
            ushort w = r.ReadUInt16();
            ushort h = r.ReadUInt16();
            short cx = r.ReadInt16();
            short cy = r.ReadInt16();
            int dx = r.ReadInt32();
            int dy = r.ReadInt32();
            byte[] compressed = r.ReadBytes( (int)dataSize );
            frames.Add( new TPCFrame( w, h, cx, cy, dx, dy, compressed ) );
        }

        Frames = frames;
    }

    /// <summary>
    /// Decode a single frame to a flat RGBA byte array (width × height × 4).
    /// Transparent pixels have alpha=0 (palette index 0).
    /// </summary>
    public byte[] DecodeFrame( int frameIndex )
    {
        var frame = Frames[frameIndex];
        var indices = DecodeRowPackedIndices( frame );
        var rgba = new byte[frame.Width * frame.Height * 4];

        for ( int i = 0; i < indices.Length; i++ )
        {
            var (r, g, b, a) = Palette[indices[i]];
            rgba[i * 4 + 0] = r;
            rgba[i * 4 + 1] = g;
            rgba[i * 4 + 2] = b;
            rgba[i * 4 + 3] = a;
        }

        return rgba;
    }

    public byte[] DecodeCompositeFrame( int frameIndex, TPCFile? overlay, out TPCFrame compositeFrame )
    {
        var baseFrame = Frames[frameIndex];
        byte[] baseRgba = DecodeFrame( frameIndex );

        if ( overlay == null || frameIndex < 0 || frameIndex >= overlay.Frames.Count )
        {
            compositeFrame = baseFrame;
            return baseRgba;
        }

        var overlayFrame = overlay.Frames[frameIndex];
        byte[] overlayRgba = overlay.DecodeFrame( frameIndex );

        int left = Math.Min( baseFrame.DrawOffsetX, overlayFrame.DrawOffsetX );
        int top = Math.Min( baseFrame.DrawOffsetY, overlayFrame.DrawOffsetY );
        int right = Math.Max( baseFrame.DrawOffsetX + baseFrame.Width, overlayFrame.DrawOffsetX + overlayFrame.Width );
        int bottom = Math.Max( baseFrame.DrawOffsetY + baseFrame.Height, overlayFrame.DrawOffsetY + overlayFrame.Height );

        int width = Math.Max( 1, right - left );
        int height = Math.Max( 1, bottom - top );
        var rgba = new byte[width * height * 4];

        BlitFrame( rgba, width, height, baseRgba, baseFrame, left, top );
        BlitFrame( rgba, width, height, overlayRgba, overlayFrame, left, top );

        compositeFrame = new TPCFrame(
            (ushort)width,
            (ushort)height,
            baseFrame.CenterX,
            baseFrame.CenterY,
            left,
            top,
            [] );
        return rgba;
    }

    private static void BlitFrame( byte[] dst, int dstWidth, int dstHeight, byte[] src, TPCFrame frame, int left, int top )
    {
        int baseX = frame.DrawOffsetX - left;
        int baseY = frame.DrawOffsetY - top;

        for ( int y = 0; y < frame.Height; y++ )
        {
            for ( int x = 0; x < frame.Width; x++ )
            {
                int srcIndex = (y * frame.Width + x) * 4;
                byte alpha = src[srcIndex + 3];
                if ( alpha == 0 )
                    continue;

                int dx = baseX + x;
                int dy = baseY + y;
                if ( (uint)dx >= (uint)dstWidth || (uint)dy >= (uint)dstHeight )
                    continue;

                int dstIndex = (dy * dstWidth + dx) * 4;
                dst[dstIndex + 0] = src[srcIndex + 0];
                dst[dstIndex + 1] = src[srcIndex + 1];
                dst[dstIndex + 2] = src[srcIndex + 2];
                dst[dstIndex + 3] = alpha;
            }
        }
    }

    private static byte[] DecodeRowPackedIndices( TPCFrame frame )
    {
        int width = frame.Width;
        int height = frame.Height;
        var dst = new byte[width * height];

        int srcPos = 0;
        for ( int row = 0; row < height; row++ )
        {
            if ( srcPos >= frame.Compressed.Length )
                throw new InvalidDataException( $"TPC frame ended before row {row}." );

            int rowByteCount = frame.Compressed[srcPos++];
            if ( srcPos + rowByteCount > frame.Compressed.Length )
                throw new InvalidDataException( $"TPC row {row} overruns compressed payload." );

            DecompressPackBitsRow(
                frame.Compressed,
                srcPos,
                rowByteCount,
                dst,
                row * width,
                width );

            srcPos += rowByteCount;
        }

        if ( srcPos != frame.Compressed.Length )
            throw new InvalidDataException( $"TPC frame left {frame.Compressed.Length - srcPos} unread compressed bytes." );

        return dst;
    }

    private static void DecompressPackBitsRow( byte[] src, int srcOffset, int srcLength, byte[] dst, int dstOffset, int width )
    {
        int dstPos = 0;
        int srcPos = srcOffset;
        int srcEnd = srcOffset + srcLength;

        while ( dstPos < width && srcPos < srcEnd )
        {
            int n = src[srcPos++];
            if ( n == 128 ) continue; // no-op
            if ( n < 128 )
            {
                // Bullfrog variant: copy exactly n literal bytes.
                int count = n;
                for ( int i = 0; i < count && dstPos < width && srcPos < srcEnd; i++ )
                    dst[dstOffset + dstPos++] = src[srcPos++];
            }
            else
            {
                // Bullfrog variant: repeat next byte (256 - n) times.
                int count = 256 - n;
                if ( srcPos < srcEnd )
                {
                    byte val = src[srcPos++];
                    for ( int i = 0; i < count && dstPos < width; i++ )
                        dst[dstOffset + dstPos++] = val;
                }
            }
        }
    }
}

/// <summary>Single animation frame within a TPC sprite sheet.</summary>
public record TPCFrame(
    ushort Width,
    ushort Height,
    short CenterX,
    short CenterY,
    int DrawOffsetX,
    int DrawOffsetY,
    byte[] Compressed
);
