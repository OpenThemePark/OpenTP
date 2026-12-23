using System.Text;

namespace OpenTP;

/// <summary>
/// TPI sprite animation descriptor (.ESP).
///
/// Layout:
///   [0x000]  "ESP_FILE2.00", the sprite sheet name, padded to 256 bytes
///   [0x10E]  one little-endian record per animation id until the end of the file:
///              uint16 first frame in the .TPC
///              uint8  frames per direction
///              uint8  directions (0 for a sheet with a single view)
///
/// The records of a sheet cover its frames exactly: frames run direction by direction.
/// Verified on every sheet of esprites.wad.
/// </summary>
public class ESPFile : BaseFormat
{
    private const int TableOffset = 0x10E;

    /// <summary>One animation id of a sheet.</summary>
    public readonly record struct Animation(int FirstFrame, int FramesPerDirection, int Directions)
    {
        /// <summary>Frames of the animation over all its directions.</summary>
        public int Length => FramesPerDirection * Math.Max(1, Directions);
    }

    /// <summary>The associated sprite-sheet filename (without extension; load as .TPC).</summary>
    public string SpriteName { get; private set; } = string.Empty;

    /// <summary>Animations by id; unused ids have no frames.</summary>
    public IReadOnlyList<Animation> Animations { get; private set; } = [];

    public ESPFile( Stream stream ) => ReadFromStream( stream );
    public ESPFile( string path ) => ReadFromFile( path );

    protected override void ReadFromStream( Stream stream )
    {
        using var r = new BinaryReader( stream );

        // Magic check
        var magic = Encoding.ASCII.GetString( r.ReadBytes( 12 ) );
        if ( !magic.StartsWith( "ESP_FILE2.00" ) )
            throw new InvalidDataException( $"Not an ESP file (got '{magic}')" );

        // Remaining 244 bytes of the 256-byte header contain the sprite name
        var nameBytes = r.ReadBytes( 244 );
        int nullIdx = Array.IndexOf( nameBytes, (byte)0 );
        var rawName = nullIdx >= 0 ? nameBytes[..nullIdx] : nameBytes;
        var fullName = Encoding.ASCII.GetString( rawName );
        // Strip path prefix and .TPS extension; caller loads the .TPC file
        SpriteName = Path.GetFileNameWithoutExtension( fullName.TrimStart( '/', '\\' ) );

        r.BaseStream.Position = TableOffset;
        var anims = new List<Animation>();
        while ( r.BaseStream.Position + 4 <= r.BaseStream.Length )
            anims.Add( new Animation( r.ReadUInt16(), r.ReadByte(), r.ReadByte() ) );

        Animations = anims;
    }
}
