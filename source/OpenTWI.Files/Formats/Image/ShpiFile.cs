namespace OpenTPW;

/// <summary>
/// Parser for EA SHPI/FSH old-shape container files.
/// Intended for palette-based textures used by games such as Theme Park World / Theme Park Inc.
/// Especially useful for G231-format SHPI containers.
///
/// This parser:
/// - reads SHPI header + directory
/// - parses old EA entry headers
/// - supports indexed images with external palettes
/// - supports RefPack-compressed and uncompressed payloads
/// - resolves palette from directory entries or immediately-following records
/// </summary>
public sealed class ShpiFile
{
    public TextureData Data { get; }

    public string DirectoryTag { get; }

    private readonly byte[] _file;

    public ShpiFile( Stream stream )
    {
        if ( stream == null ) throw new ArgumentNullException( nameof( stream ) );

        using var ms = new MemoryStream();
        stream.CopyTo( ms );
        _file = ms.ToArray();

        var result = ParseFile( _file );
        Data = result.Data;
        DirectoryTag = result.DirectoryTag;
    }

    public ShpiFile( byte[] bytes )
    {
        _file = bytes ?? throw new ArgumentNullException( nameof( bytes ) );

        var result = ParseFile( _file );
        Data = result.Data;
        DirectoryTag = result.DirectoryTag;
    }

    private static (TextureData Data, string DirectoryTag) ParseFile( byte[] file )
    {
        using var ms = new MemoryStream( file, false );
        using var br = new BinaryReader( ms );

        // SHPI header
        var magic = br.ReadBytes( 4 );
        if ( magic.Length < 4 || magic[0] != (byte)'S' || magic[1] != (byte)'H' || magic[2] != (byte)'P' || magic[3] != (byte)'I' )
            throw new InvalidDataException( "Not an SHPI file." );

        uint totalSize = br.ReadUInt32();
        uint entryCountU32 = br.ReadUInt32();
        string dirTag = System.Text.Encoding.ASCII.GetString( br.ReadBytes( 4 ) );

        if ( entryCountU32 > int.MaxValue )
            throw new InvalidDataException( "Entry count too large." );

        int entryCount = (int)entryCountU32;

        var dirEntries = new List<DirectoryEntry>( entryCount );
        for ( int i = 0; i < entryCount; i++ )
        {
            string name = System.Text.Encoding.ASCII.GetString( br.ReadBytes( 4 ) );
            int offset = (int)br.ReadUInt32();

            if ( offset < 0 || offset >= file.Length )
                throw new InvalidDataException( $"Directory entry {i} has invalid offset {offset}." );

            dirEntries.Add( new DirectoryEntry( name, offset ) );
        }

        // Parse all records from directory
        var records = new List<ShpiRecord>();
        foreach ( var dirEntry in dirEntries )
        {
            var record = ParseRecordAt( file, dirEntry.Name, dirEntry.Offset );
            records.Add( record );
        }

        // Also attempt to discover directly-following palette records
        // for bitmap entries where palette is not listed in directory.
        var extraRecords = new List<ShpiRecord>();
        foreach ( var record in records.Where( r => IsIndexedImageType( r.Type ) ) )
        {
            int nextOffset = record.Offset + record.RecordSize;
            if ( nextOffset + 4 <= file.Length )
            {
                try
                {
                    var extra = ParseRecordAt( file, null, nextOffset, allowUnknown: true );
                    if ( IsPaletteType( extra.Type ) )
                    {
                        // Avoid duplicates if same offset already present
                        if ( !records.Any( r => r.Offset == extra.Offset ) &&
                             !extraRecords.Any( r => r.Offset == extra.Offset ) )
                        {
                            extraRecords.Add( extra );
                        }
                    }
                }
                catch
                {
                    // Ignore invalid trailing records.
                }
            }
        }

        records.AddRange( extraRecords );

        // Pick the best image record to decode.
        // Prefer indexed image records because that's the user's problem case.
        var imageRecord = records.FirstOrDefault( r => IsIndexedImageType( r.Type ) )
                       ?? records.FirstOrDefault( r => IsDirectColorType( r.Type ) );

        if ( imageRecord == null )
            throw new InvalidDataException( "No supported image entry found in SHPI file." );

        byte[] rgba;

        if ( IsIndexedImageType( imageRecord.Type ) )
        {
            var paletteRecord = FindBestPaletteForImage( imageRecord, records );
            if ( paletteRecord == null )
                throw new InvalidDataException(
                    $"Indexed image type 0x{imageRecord.Type:X2} found, but no supported palette entry was found." );

            byte[] indices = DecodeIndexedPayload( imageRecord );
            rgba = ApplyPalette( indices, imageRecord.Width, imageRecord.Height, paletteRecord );
        }
        else
        {
            rgba = DecodeDirectColorImage( imageRecord );
        }

        return (new TextureData( imageRecord.Width, imageRecord.Height, rgba ), dirTag);
    }

    private static ShpiRecord ParseRecordAt( byte[] file, string? name, int offset, bool allowUnknown = false )
    {
        if ( offset < 0 || offset + 16 > file.Length )
            throw new InvalidDataException( $"Record offset {offset} is outside file bounds." );

        using var ms = new MemoryStream( file, false );
        using var br = new BinaryReader( ms );
        ms.Position = offset;

        byte type = br.ReadByte();
        int recordSize = ReadUInt24LE( br );

        if ( recordSize < 16 )
        {
            // G231 palette records sometimes have size=0 even though the palette data is present
            // immediately after the 16-byte header. Recover by treating the rest of the file
            // as the payload, but only for known palette types in discovery mode.
            if ( allowUnknown && IsPaletteType( type ) && offset + 16 <= file.Length )
                recordSize = file.Length - offset;
            else
                throw new InvalidDataException( $"Invalid SHPI record size {recordSize} at 0x{offset:X}." );
        }

        if ( offset + recordSize > file.Length )
            throw new InvalidDataException( $"SHPI record at 0x{offset:X} extends beyond file size." );

        ushort width = br.ReadUInt16();
        ushort height = br.ReadUInt16();
        short centerX = br.ReadInt16();
        short centerY = br.ReadInt16();
        uint flags = br.ReadUInt32();

        int payloadOffset = offset + 16;
        int payloadSize = recordSize - 16;

        var payload = new byte[payloadSize];
        Buffer.BlockCopy( file, payloadOffset, payload, 0, payloadSize );

        if ( !allowUnknown || IsIndexedImageType( type ) || IsPaletteType( type ) || IsDirectColorType( type ) )
        {
            return new ShpiRecord(
                Name: name,
                Offset: offset,
                Type: type,
                RecordSize: recordSize,
                Width: width,
                Height: height,
                CenterX: centerX,
                CenterY: centerY,
                Flags: flags,
                Payload: payload
            );
        }

        return new ShpiRecord(
            Name: name,
            Offset: offset,
            Type: type,
            RecordSize: recordSize,
            Width: width,
            Height: height,
            CenterX: centerX,
            CenterY: centerY,
            Flags: flags,
            Payload: payload
        );
    }

    private static int ReadUInt24LE( BinaryReader br )
    {
        int b0 = br.ReadByte();
        int b1 = br.ReadByte();
        int b2 = br.ReadByte();
        return b0 | (b1 << 8) | (b2 << 16);
    }

    private static bool IsProbablyRefPack( byte[] data )
    {
        if ( data == null || data.Length < 2 )
            return false;

        // Common RefPack starts include 0x10, 0x11, 0x12, 0x90, 0x91, 0x92, 0x50.
        // This is heuristic, but good enough for practical parsing.
        byte b0 = data[0];
        return b0 == 0x10 || b0 == 0x11 || b0 == 0x12 || b0 == 0x50 || b0 == 0x90 || b0 == 0x91 || b0 == 0x92;
    }

    private static byte[] MaybeDecompressRefPack( byte[] payload )
    {
        if ( payload.Length == 0 )
            return payload;

        if ( !IsProbablyRefPack( payload ) )
            return payload;

        try
        {
            return new Refpack( payload ).Decompress().ToArray();
        }
        catch
        {
            // Some files are raw even when the heuristic looks compressed.
            return payload;
        }
    }

    private static bool IsIndexedImageType( byte type )
    {
        return type is
            0x01 or 0x02 or 0x18 or 0x19 or
            0x40 or 0x41 or
            0x5C or 0x5D or
            0x79 or 0x7A or 0x7B or
            0x82 or
            0xC0 or 0xC1 or
            0xFB;
    }

    private static bool IsPaletteType( byte type )
    {
        return type is
            0x21 or 0x22 or 0x23 or 0x24 or
            0x29 or 0x2A or 0x2C or 0x2D or 0x2E or 0x2F or 0x30 or 0x31 or 0x32 or 0x33 or
            0x3A or 0x3B;
    }

    private static bool IsDirectColorType( byte type )
    {
        // Minimal direct-color support for some common SHPI cases.
        return type is
            0x60 or 0x61 or 0x62 or
            0x6D or
            0x78 or 0x7D or 0x7E or 0x7F or
            0xED or 0xF8 or 0xFF;
    }

    private static ShpiRecord? FindBestPaletteForImage( ShpiRecord image, List<ShpiRecord> allRecords )
    {
        // 1. Nearest following palette
        var following = allRecords
            .Where( r => IsPaletteType( r.Type ) && r.Offset > image.Offset )
            .OrderBy( r => r.Offset - image.Offset )
            .FirstOrDefault();

        if ( following != null )
            return following;

        // 2. Any palette in the file
        var anyPalette = allRecords.FirstOrDefault( r => IsPaletteType( r.Type ) );
        if ( anyPalette != null )
            return anyPalette;

        return null;
    }

    private static byte[] DecodeIndexedPayload( ShpiRecord image )
    {
        byte[] raw = MaybeDecompressRefPack( image.Payload );

        int pixelCount = image.Width * image.Height;
        if ( raw.Length < pixelCount )
            throw new InvalidDataException(
                $"Indexed image payload too small. Need {pixelCount} bytes, got {raw.Length}." );

        if ( raw.Length == pixelCount )
            return raw;

        // Some payloads may contain trailing padding or metadata; keep only needed pixels.
        var indices = new byte[pixelCount];
        Buffer.BlockCopy( raw, 0, indices, 0, pixelCount );
        return indices;
    }

    private static byte[] ApplyPalette( byte[] indices, int width, int height, ShpiRecord paletteRecord )
    {
        var palette = DecodePalette( paletteRecord );
        if ( palette.Length < 256 * 4 )
            throw new InvalidDataException( $"Palette decode failed for type 0x{paletteRecord.Type:X2}." );

        var rgba = new byte[width * height * 4];
        for ( int i = 0; i < width * height; i++ )
        {
            int idx = indices[i];
            int src = idx * 4;
            int dst = i * 4;

            rgba[dst + 0] = palette[src + 0];
            rgba[dst + 1] = palette[src + 1];
            rgba[dst + 2] = palette[src + 2];
            rgba[dst + 3] = palette[src + 3];
        }

        return rgba;
    }

    private static byte[] DecodePalette( ShpiRecord paletteRecord )
    {
        byte[] raw = MaybeDecompressRefPack( paletteRecord.Payload );
        byte type = paletteRecord.Type;

        return type switch
        {
            0x21 => DecodePalette32Rgba( raw ),
            0x22 => DecodePalette32BgraFallback( raw ),
            0x23 => DecodePalette16Argb1555( raw ),
            0x24 => DecodePalette24Rgb( raw ),
            0x29 => DecodePalette32Rgba( raw ),
            0x2A => DecodePalette32BgraFallback( raw ),
            0x2C => DecodePalette16Rgb565( raw ),
            0x2D => DecodePalette24Bgr( raw ),
            0x2E => DecodePalette16Argb4444Fallback( raw ),
            0x2F => DecodePalette16Argb1555( raw ),
            0x30 => DecodePalette16Rgb565( raw ),
            0x31 => DecodePalette16Argb1555( raw ),
            0x32 => DecodePalette24Rgb( raw ),
            0x33 => DecodePalette32Rgba( raw ),
            0x3A => DecodePalette32Rgba( raw ),
            0x3B => DecodePalette32Rgba( raw ),
            _ => throw new NotSupportedException( $"Unsupported palette type 0x{type:X2}." )
        };
    }

    private static byte[] DecodePalette24Rgb( byte[] raw )
    {
        if ( raw.Length < 256 * 3 )
            throw new InvalidDataException( "RGB888 palette payload too small." );

        var outPal = new byte[256 * 4];
        for ( int i = 0; i < 256; i++ )
        {
            outPal[i * 4 + 0] = raw[i * 3 + 0];
            outPal[i * 4 + 1] = raw[i * 3 + 1];
            outPal[i * 4 + 2] = raw[i * 3 + 2];
            outPal[i * 4 + 3] = 255;
        }
        return outPal;
    }

    private static byte[] DecodePalette24Bgr( byte[] raw )
    {
        if ( raw.Length < 256 * 3 )
            throw new InvalidDataException( "BGR888 palette payload too small." );

        var outPal = new byte[256 * 4];
        for ( int i = 0; i < 256; i++ )
        {
            outPal[i * 4 + 0] = raw[i * 3 + 2];
            outPal[i * 4 + 1] = raw[i * 3 + 1];
            outPal[i * 4 + 2] = raw[i * 3 + 0];
            outPal[i * 4 + 3] = 255;
        }
        return outPal;
    }

    private static byte[] DecodePalette32Rgba( byte[] raw )
    {
        if ( raw.Length < 256 * 4 )
            throw new InvalidDataException( "RGBA8888 palette payload too small." );

        var outPal = new byte[256 * 4];
        Buffer.BlockCopy( raw, 0, outPal, 0, 256 * 4 );
        return outPal;
    }

    private static byte[] DecodePalette32BgraFallback( byte[] raw )
    {
        // G231 palettes may have fewer than 256 entries. Accept any count and pad remainder with zeros.
        int entryCount = Math.Min( 256, raw.Length / 4 );
        if ( entryCount == 0 )
            throw new InvalidDataException( "BGRA8888 palette payload too small." );

        var outPal = new byte[256 * 4];
        for ( int i = 0; i < entryCount; i++ )
        {
            outPal[i * 4 + 0] = raw[i * 4 + 2];
            outPal[i * 4 + 1] = raw[i * 4 + 1];
            outPal[i * 4 + 2] = raw[i * 4 + 0];
            outPal[i * 4 + 3] = raw[i * 4 + 3];
        }
        return outPal;
    }

    private static byte[] DecodePalette16Rgb565( byte[] raw )
    {
        if ( raw.Length < 256 * 2 )
            throw new InvalidDataException( "RGB565 palette payload too small." );

        var outPal = new byte[256 * 4];
        for ( int i = 0; i < 256; i++ )
        {
            ushort v = (ushort)(raw[i * 2 + 0] | (raw[i * 2 + 1] << 8));

            byte r = Expand5To8( (v >> 11) & 0x1F );
            byte g = Expand6To8( (v >> 5) & 0x3F );
            byte b = Expand5To8( v & 0x1F );

            outPal[i * 4 + 0] = r;
            outPal[i * 4 + 1] = g;
            outPal[i * 4 + 2] = b;
            outPal[i * 4 + 3] = 255;
        }
        return outPal;
    }

    private static byte[] DecodePalette16Argb1555( byte[] raw )
    {
        if ( raw.Length < 256 * 2 )
            throw new InvalidDataException( "ARGB1555 palette payload too small." );

        var outPal = new byte[256 * 4];
        for ( int i = 0; i < 256; i++ )
        {
            ushort v = (ushort)(raw[i * 2 + 0] | (raw[i * 2 + 1] << 8));

            byte a = ((v & 0x8000) != 0) ? (byte)255 : (byte)0;
            byte r = Expand5To8( (v >> 10) & 0x1F );
            byte g = Expand5To8( (v >> 5) & 0x1F );
            byte b = Expand5To8( v & 0x1F );

            outPal[i * 4 + 0] = r;
            outPal[i * 4 + 1] = g;
            outPal[i * 4 + 2] = b;
            outPal[i * 4 + 3] = a;
        }
        return outPal;
    }

    private static byte[] DecodePalette16Argb4444Fallback( byte[] raw )
    {
        if ( raw.Length < 256 * 2 )
            throw new InvalidDataException( "ARGB4444 palette payload too small." );

        var outPal = new byte[256 * 4];
        for ( int i = 0; i < 256; i++ )
        {
            ushort v = (ushort)(raw[i * 2 + 0] | (raw[i * 2 + 1] << 8));

            byte a = Expand4To8( (v >> 12) & 0x0F );
            byte r = Expand4To8( (v >> 8) & 0x0F );
            byte g = Expand4To8( (v >> 4) & 0x0F );
            byte b = Expand4To8( v & 0x0F );

            outPal[i * 4 + 0] = r;
            outPal[i * 4 + 1] = g;
            outPal[i * 4 + 2] = b;
            outPal[i * 4 + 3] = a;
        }
        return outPal;
    }

    private static byte[] DecodeDirectColorImage( ShpiRecord image )
    {
        byte[] raw = MaybeDecompressRefPack( image.Payload );
        int pixelCount = image.Width * image.Height;

        switch ( image.Type )
        {
            case 0x7D: // likely 24-bit RGB/BGR family
            {
                if ( raw.Length < pixelCount * 3 )
                    throw new InvalidDataException( "Direct-color payload too small for 24-bit image." );

                var rgba = new byte[pixelCount * 4];
                for ( int i = 0; i < pixelCount; i++ )
                {
                    rgba[i * 4 + 0] = raw[i * 3 + 0];
                    rgba[i * 4 + 1] = raw[i * 3 + 1];
                    rgba[i * 4 + 2] = raw[i * 3 + 2];
                    rgba[i * 4 + 3] = 255;
                }
                return rgba;
            }

            case 0x7E:
            case 0x30:
            case 0x78:
            {
                if ( raw.Length < pixelCount * 2 )
                    throw new InvalidDataException( "Direct-color payload too small for RGB565 image." );

                var rgba = new byte[pixelCount * 4];
                for ( int i = 0; i < pixelCount; i++ )
                {
                    ushort v = (ushort)(raw[i * 2 + 0] | (raw[i * 2 + 1] << 8));
                    rgba[i * 4 + 0] = Expand5To8( (v >> 11) & 0x1F );
                    rgba[i * 4 + 1] = Expand6To8( (v >> 5) & 0x3F );
                    rgba[i * 4 + 2] = Expand5To8( v & 0x1F );
                    rgba[i * 4 + 3] = 255;
                }
                return rgba;
            }

            case 0x7F:
            case 0xED:
            case 0xF8:
            case 0xFF:
            {
                if ( raw.Length < pixelCount * 4 )
                    throw new InvalidDataException( "Direct-color payload too small for 32-bit image." );

                var rgba = new byte[pixelCount * 4];
                Buffer.BlockCopy( raw, 0, rgba, 0, pixelCount * 4 );
                return rgba;
            }

            default:
                throw new NotSupportedException( $"Unsupported direct-color image type 0x{image.Type:X2}." );
        }
    }

    private static byte Expand4To8( int v ) => (byte)((v << 4) | v);
    private static byte Expand5To8( int v ) => (byte)((v << 3) | (v >> 2));
    private static byte Expand6To8( int v ) => (byte)((v << 2) | (v >> 4));

    private sealed record DirectoryEntry( string Name, int Offset );

    private sealed record ShpiRecord(
        string? Name,
        int Offset,
        byte Type,
        int RecordSize,
        int Width,
        int Height,
        int CenterX,
        int CenterY,
        uint Flags,
        byte[] Payload
    );
}