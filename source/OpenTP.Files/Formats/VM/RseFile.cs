using System.Text;

namespace OpenTP;

/// <summary>
/// RSE compiled bytecode (RSSEQ) — ride/obstacle script.
///
/// Binary layout:
///   [0x00]  "RSSEQ" (5 bytes)
///   [0x05]  0x0F marker
///   [0x06]  uint16 version (= 1)
///   [0x08]  uint32 variable_count
///   [0x0C]  uint32 stack_size
///   [0x10]  uint32 compiler_marker (= 50)
///   [0x14]  uint32 limbo_size
///   [0x18]  uint32 bounce_size
///   [0x1C]  uint32 walk_size
///   [0x20]  "Pad Pad Pad Pad " (16 bytes padding)
///   [0x30]  uint32 instruction_word_count
///   [0x34]  instruction_word_count × uint32 words
///   [...]   string table: repeating { uint32 length, char[length] null-terminated }
///
/// Each instruction word (little-endian uint32):
///   bit 31 = 1  → opcode;   bits 23-0 = opcode ID
///   bit 31 = 0, bit 30 = 1 → variable ref; bits 23-0 = variable index
///   bit 31 = 0, bit 30 = 0, bits 29-28 = 1 → string ref;   bits 23-0 = string table index
///   bit 31 = 0, bit 30 = 0, bits 29-28 = 2 → branch addr;  bits 23-0 = word offset from code start
///   bit 31 = 0, bit 30 = 0, bits 29-28 = 0 → literal value; bits 23-0 = signed 24-bit integer
/// </summary>
public sealed class RseFile : BaseFormat
{
    public int VariableCount  { get; private set; }
    public int StackSize      { get; private set; }
    public int LimboSize      { get; private set; }
    public int BounceSize     { get; private set; }
    public int WalkSize       { get; private set; }

    /// <summary>Flat instruction word stream — one uint32 per word.</summary>
    public uint[] Words { get; private set; } = [];

    /// <summary>
    /// String table in order of appearance.
    /// Typically: [0] = script name, [1..VariableCount] = variable names.
    /// </summary>
    public string[] Strings { get; private set; } = [];

    /// <summary>Variable names in declaration order (last VariableCount strings).</summary>
    public string[] VariableNames { get; private set; } = [];

    public RseFile( Stream stream ) => ReadFromStream( stream );

    protected override void ReadFromStream( Stream stream )
    {
        using var r = new BinaryReader( stream, Encoding.ASCII, leaveOpen: true );

        var magic = Encoding.ASCII.GetString( r.ReadBytes( 5 ) );
        if ( magic != "RSSEQ" )
            throw new InvalidDataException( $"RseFile: bad magic '{magic}'" );

        r.ReadByte();   // 0x0F marker
        r.ReadUInt16(); // version

        VariableCount = (int)r.ReadUInt32();
        StackSize     = (int)r.ReadUInt32();
        r.ReadUInt32(); // compiler marker = 50
        LimboSize     = (int)r.ReadUInt32();
        BounceSize    = (int)r.ReadUInt32();
        WalkSize      = (int)r.ReadUInt32();
        r.ReadBytes( 16 ); // "Pad Pad Pad Pad "

        int wordCount = (int)r.ReadUInt32();
        Words = new uint[wordCount];
        for ( int i = 0; i < wordCount; i++ )
            Words[i] = r.ReadUInt32();

        // The first entry is a NUL-separated byte pool. SPAWNCHILD
        // addresses a byte offset into it, even beyond the first name.
        Strings = ParseStringTable( r, out _pool );

        // Variable names are the last VariableCount entries in the string table.
        int nameOffset = Math.Max( 0, Strings.Length - VariableCount );
        VariableNames = Strings[nameOffset..];
    }

    private byte[] _pool = [];
    public string? PoolName( int offset )
    {
        if ( (uint)offset >= _pool.Length || offset > 0 && _pool[offset - 1] != 0 ) return null;
        int end = Array.IndexOf( _pool, (byte)0, offset );
        return end > offset ? Encoding.ASCII.GetString( _pool, offset, end - offset ) : null;
    }

    private static string[] ParseStringTable( BinaryReader r, out byte[] pool )
    {
        pool = [];
        var list = new List<string>();
        while ( r.BaseStream.Position + 4 <= r.BaseStream.Length )
        {
            int len = r.ReadInt32();
            if ( len <= 0 || r.BaseStream.Position + len > r.BaseStream.Length )
                break;
            var bytes = r.ReadBytes( len );
            if ( list.Count == 0 ) pool = bytes;
            int nullIdx = Array.IndexOf( bytes, (byte)0 );
            int textLen = nullIdx >= 0 ? nullIdx : len;
            list.Add( Encoding.ASCII.GetString( bytes, 0, textLen ) );
        }
        return list.ToArray();
    }

    // ── Word decoding helpers ─────────────────────────────────────────────────

    public static bool IsOpcodeWord ( uint w ) => ( w & 0x80000000 ) != 0;
    public static bool IsVariableWord( uint w ) => ( w & 0x40000000 ) != 0 && ( w & 0x80000000 ) == 0;
    public static int  ImmediateMode ( uint w ) => (int)( ( w >> 28 ) & 0x3 );
    public static int  WordValue     ( uint w ) => (int)( w & 0x00FFFFFF );

    // Sign-extend the 24-bit literal to int32.
    public static int LiteralValue( uint w )
    {
        int v = (int)( w & 0x00FFFFFF );
        if ( ( v & 0x800000 ) != 0 )
            v |= unchecked( (int)0xFF000000 ); // sign-extend
        return v;
    }
}
