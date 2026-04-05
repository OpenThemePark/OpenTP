using System.Text;

namespace OpenTPW;

/// <summary>
/// TPI sprite animation descriptor (.ESP).
///
/// Layout:
///   [0x00]  "ESP_FILE2.00" (12 bytes, null-padded to 256 bytes total)
///           The padded region contains the corresponding .TPC/.TPS filename.
///   [0x100] Animation sequence table (variable, little-endian):
///           uint16 anim_count — number of animation sequences
///           per sequence:
///             uint16 frame_count
///             uint16[] frame_indices (indices into the TPC frame array)
/// </summary>
public class ESPFile : BaseFormat
{
    /// <summary>The associated sprite-sheet filename (without extension; load as .TPC).</summary>
    public string SpriteName { get; private set; } = string.Empty;

    /// <summary>Animation sequences, each a list of TPC frame indices.</summary>
    public IReadOnlyList<IReadOnlyList<ushort>> Animations { get; private set; } = [];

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

        // Animation table at 0x100
        r.BaseStream.Position = 0x100;

        ushort animCount = r.ReadUInt16();
        var anims = new List<IReadOnlyList<ushort>>( animCount );

        for ( int i = 0; i < animCount; i++ )
        {
            ushort frameCount = r.ReadUInt16();
            var indices = new ushort[frameCount];
            for ( int j = 0; j < frameCount; j++ )
                indices[j] = r.ReadUInt16();
            anims.Add( indices );
        }

        Animations = anims;
    }
}
