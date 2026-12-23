using System.Text;

namespace OpenTP;

/// <summary>
/// Parses the shared .hmp header and byte sections. The legacy table view below is
/// not evidence that these bytes are animation: the original executable consumes
/// matching headers as a terrain byte-cache. Use <see cref="IsNativeTerrainCacheFormat"/>
/// to keep that established format out of animation playback.
/// </summary>
public sealed class HmpFile : BaseFormat
{
    /// <summary>Raw lower half of the first header DWORD; legacy parser name.</summary>
    public int NumObjects      { get; private set; }
    /// <summary>Raw upper half of the second header DWORD; legacy parser name.</summary>
    public int TotalFrames     { get; private set; }
    /// <summary>Header dimension at +8; legacy parser name.</summary>
    public int NumMovingParts  { get; private set; }

    /// <summary>
    /// True when the original native cache signature, grid dimensions, section offsets,
    /// and exact byte length agree with the terrain byte-cache layout.
    /// </summary>
    public bool IsNativeTerrainCacheFormat { get; private set; }

    /// <summary>
    /// Raw section offsets. In the native terrain-cache signature these delimit the
    /// sample and mask regions; they are not animation state boundaries.
    /// </summary>
    public int[] SectionOffsets { get; private set; } = [];

    /// <summary>Bounding box minimum (model space).</summary>
    public (float X, float Y, float Z) BoundsMin { get; private set; }
    /// <summary>Bounding box maximum (model space).</summary>
    public (float X, float Y, float Z) BoundsMax { get; private set; }

    // ── Per-frame state tables ────────────────────────────────────────────────

    /// <summary>First raw byte section; legacy row/part interpretation is not native animation semantics.</summary>
    public byte[] IdleTable       { get; private set; } = [];
    /// <summary>Second raw byte section; legacy transition-table interpretation is unverified.</summary>
    public byte[] TransitionTable { get; private set; } = [];
    /// <summary>Third raw byte section; legacy held-table interpretation is unverified.</summary>
    public byte[] HeldTable       { get; private set; } = [];

    /// <summary>Legacy row count derived from the first section, not a native animation count.</summary>
    public int IdleStepCount       { get; private set; }
    /// <summary>Legacy row count derived from the second section.</summary>
    public int TransitionStepCount { get; private set; }
    /// <summary>Legacy row count derived from the third section.</summary>
    public int HeldStepCount       { get; private set; }

    // ── Backwards-compat helpers (kept for callers that used FrameBoundaries) ──
    /// <summary>Alias for SectionOffsets — kept for compatibility.</summary>
    public int[] FrameBoundaries => SectionOffsets;

    // ── Per-table accessors ───────────────────────────────────────────────────

    /// <summary>Returns a legacy raw byte from the first parsed section.</summary>
    public byte GetIdleFrame( int stepIndex, int partIndex )
        => GetTableByte( IdleTable, stepIndex, partIndex );

    /// <summary>Legacy normalization helper; not a native animation fraction.</summary>
    public float GetIdleFraction( int stepIndex, int partIndex )
        => TotalFrames > 0 ? GetIdleFrame( stepIndex, partIndex ) / (float)TotalFrames : 0f;

    /// <summary>Returns a legacy raw byte from the second parsed section.</summary>
    public byte GetTransitionFrame( int stepIndex, int partIndex )
        => GetTableByte( TransitionTable, stepIndex, partIndex );

    /// <summary>Legacy normalization helper; not a native animation fraction.</summary>
    public float GetTransitionFraction( int stepIndex, int partIndex )
        => TotalFrames > 0 ? GetTransitionFrame( stepIndex, partIndex ) / (float)TotalFrames : 0f;

    /// <summary>Returns a legacy raw byte from the third parsed section.</summary>
    public byte GetHeldFrame( int stepIndex, int partIndex )
        => GetTableByte( HeldTable, stepIndex, partIndex );

    /// <summary>Legacy normalization helper; not a native animation fraction.</summary>
    public float GetHeldFraction( int stepIndex, int partIndex )
        => TotalFrames > 0 ? GetHeldFrame( stepIndex, partIndex ) / (float)TotalFrames : 0f;

    private byte GetTableByte( byte[] table, int stepIndex, int partIndex )
    {
        if ( table.Length == 0 || NumMovingParts <= 0 ) return 0;
        int idx = stepIndex * NumMovingParts + partIndex;
        return (uint)idx < (uint)table.Length ? table[idx] : (byte)0;
    }

    public HmpFile( Stream stream ) => ReadFromStream( stream );

    protected override void ReadFromStream( Stream stream )
    {
        using var r = new BinaryReader( stream, Encoding.ASCII, leaveOpen: true );

        NumObjects = r.ReadUInt16();
        ushort headerMarker = r.ReadUInt16();
        ushort headerCode = r.ReadUInt16();
        TotalFrames = r.ReadUInt16();
        NumMovingParts = r.ReadUInt16();
        ushort gridHeight = r.ReadUInt16();
        uint headerWord0 = (uint)NumObjects | (uint)headerMarker << 16;
        uint headerWord1 = (uint)headerCode | (uint)TotalFrames << 16;

        // Three section-offset values at [0x0C].
        var offsets = new int[3];
        for ( int i = 0; i < 3; i++ )
            offsets[i] = (int)r.ReadUInt32();
        SectionOffsets = offsets;

        long cells = (long)NumMovingParts * gridHeight;
        IsNativeTerrainCacheFormat =
            headerWord0 == 0xab1e0003u && headerWord1 == 0x00640005u &&
            cells > 0 && offsets[0] == 0x30 &&
            offsets[1] == 0x30L + 25 * cells &&
            offsets[2] == 0x30L + 26 * cells &&
            stream.Length == 0x30L + 27 * cells;

        // Bounding box — 6 floats.
        float minX = r.ReadSingle(), minY = r.ReadSingle(), minZ = r.ReadSingle();
        float maxX = r.ReadSingle(), maxY = r.ReadSingle(), maxZ = r.ReadSingle();
        BoundsMin = (minX, minY, minZ);
        BoundsMax = (maxX, maxY, maxZ);

        // Decode per-frame state tables from the three sections.
        if ( NumMovingParts > 0 && offsets.Length == 3 )
            ReadFrameTables( r, (int)stream.Length, offsets[0], offsets[1], offsets[2] );
    }

    private void ReadFrameTables( BinaryReader r, int fileSize, int b0, int b1, int b2 )
    {
        // Validate offsets: b0 = header end (48), b1 and b2 are file positions.
        if ( b0 < 0x30 || b1 <= b0 || b2 <= b1 || b2 > fileSize ) return;

        int idleBytes  = b1 - b0;
        int transBytes = b2 - b1;
        int heldBytes  = fileSize - b2;

        IdleStepCount       = idleBytes  / NumMovingParts;
        TransitionStepCount = transBytes / NumMovingParts;
        HeldStepCount       = heldBytes  / NumMovingParts;

        if ( IdleStepCount > 0 )
        {
            r.BaseStream.Seek( b0, System.IO.SeekOrigin.Begin );
            IdleTable = r.ReadBytes( IdleStepCount * NumMovingParts );
        }
        if ( TransitionStepCount > 0 )
        {
            r.BaseStream.Seek( b1, System.IO.SeekOrigin.Begin );
            TransitionTable = r.ReadBytes( TransitionStepCount * NumMovingParts );
        }
        if ( HeldStepCount > 0 )
        {
            r.BaseStream.Seek( b2, System.IO.SeekOrigin.Begin );
            HeldTable = r.ReadBytes( HeldStepCount * NumMovingParts );
        }
    }
}
