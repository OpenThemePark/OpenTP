namespace OpenTPW;

/// <summary>
/// TPI sprite sheet format (.TPC / .FPC).
///
/// Layout:
///   [0x00] uint16 cols         — sprite grid columns
///   [0x02] uint16 rows         — sprite grid rows
///   [0x04] uint32 frame_count  — total animation frames
///   [0x08] 256 × RGBA (1024 bytes) — 8-bit indexed colour palette
///   [0x408] frame entries (sequential, no offset table):
///     uint32  data_size       — compressed pixel byte count (PackBits)
///     uint16  width
///     uint16  height
///     int16   center_x        — sprite pivot point (typically 128)
///     int16   center_y
///     int32   draw_offset_x   — draw offset relative to pivot
///     int32   draw_offset_y
///     byte[]  compressed_data — PackBits-encoded palette indices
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

        // 256-entry RGBA palette
        for ( int i = 0; i < 256; i++ )
            Palette[i] = (r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());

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
        var indices = DecompressPackBits( frame.Compressed, frame.Width * frame.Height );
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

    private static byte[] DecompressPackBits( byte[] src, int total )
    {
        var dst = new byte[total];
        int dstPos = 0, srcPos = 0;

        while ( dstPos < total && srcPos < src.Length )
        {
            int n = src[srcPos++];
            if ( n == 128 ) continue; // no-op
            if ( n <= 127 )
            {
                // copy n+1 literal bytes
                int count = n + 1;
                for ( int i = 0; i < count && dstPos < total && srcPos < src.Length; i++ )
                    dst[dstPos++] = src[srcPos++];
            }
            else
            {
                // repeat next byte (257 - n) times
                int count = 257 - n;
                if ( srcPos < src.Length )
                {
                    byte val = src[srcPos++];
                    for ( int i = 0; i < count && dstPos < total; i++ )
                        dst[dstPos++] = val;
                }
            }
        }

        return dst;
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
