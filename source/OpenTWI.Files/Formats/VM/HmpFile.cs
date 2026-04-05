using System.Text;

namespace OpenTPW;

/// <summary>
/// HMP (animation Hitmap) — per-frame state lookup table for obstacle/ride M-file parts.
///
/// Binary layout (all fields little-endian):
///   [0x00]  uint16 num_objects       — total mesh count (base + all M files)
///   [0x02]  uint16 unknown           — 0xAB1E in known samples
///   [0x04]  uint16 unknown2          — typically 5
///   [0x06]  uint16 total_frames      — animation scale (100 in all known files)
///   [0x08]  uint16 num_moving_parts  — number of animated M-suffix meshes / parts
///   [0x0A]  uint16 unknown3
///   [0x0C]  uint32[3] section_offsets — file offsets to section starts:
///             section_offsets[0] = 48 always (0x30 = header end, constant)
///             section_offsets[1] = file offset to transition/opening section
///             section_offsets[2] = file offset to held/open section
///   [0x18]  float[6] bounding_box   — min XYZ, max XYZ in model space
///   [0x30]  idle per-frame table:     IdleFrameCount × NumMovingParts bytes
///   [b1]    transition per-frame table: TransitionFrameCount × NumMovingParts bytes
///   [b2]    held per-frame table:     HeldFrameCount × NumMovingParts bytes
///
/// Per-frame table layout (row-major):
///   byte[stepIndex * NumMovingParts + partIndex]
///   Value = MD2 animation frame index for that part at that state step (0..TotalFrames).
///   Normalised fraction = value / TotalFrames (use to seek compact animation).
///
/// Animation state machine:
///   IDLE     — loop idle table steps 0..IdleFrameCount-1
///   OPENING  — play transition table once, steps 0..TransitionFrameCount-1
///   HELD     — loop held table (or hold last step)
///   CLOSING  — play transition table in reverse
/// </summary>
public sealed class HmpFile : BaseFormat
{
    /// <summary>Total mesh objects including base mesh.</summary>
    public int NumObjects      { get; private set; }
    /// <summary>Animation scale — 100 in all known files; byte values are [0..TotalFrames].</summary>
    public int TotalFrames     { get; private set; }
    /// <summary>Number of animated (M-suffix) mesh parts.</summary>
    public int NumMovingParts  { get; private set; }

    /// <summary>
    /// Raw section boundary values from the file header.
    ///   [0] = 48 always (= 0x30 = header end)
    ///   [1] = file offset to start of transition section
    ///   [2] = file offset to start of held section
    /// </summary>
    public int[] SectionOffsets { get; private set; } = [];

    /// <summary>Bounding box minimum (model space).</summary>
    public (float X, float Y, float Z) BoundsMin { get; private set; }
    /// <summary>Bounding box maximum (model space).</summary>
    public (float X, float Y, float Z) BoundsMax { get; private set; }

    // ── Per-frame state tables ────────────────────────────────────────────────

    /// <summary>
    /// Idle state per-frame table (row-major, NumMovingParts bytes per step).
    /// Index: stepIndex * NumMovingParts + partIndex → byte frame value.
    /// </summary>
    public byte[] IdleTable       { get; private set; } = [];
    /// <summary>Per-frame table for the opening/closing transition.</summary>
    public byte[] TransitionTable { get; private set; } = [];
    /// <summary>Per-frame table for the fully-open held state.</summary>
    public byte[] HeldTable       { get; private set; } = [];

    /// <summary>Number of steps in the idle loop.</summary>
    public int IdleStepCount       { get; private set; }
    /// <summary>Number of steps in the transition animation.</summary>
    public int TransitionStepCount { get; private set; }
    /// <summary>Number of steps in the held state.</summary>
    public int HeldStepCount       { get; private set; }

    // ── Backwards-compat helpers (kept for callers that used FrameBoundaries) ──
    /// <summary>Alias for SectionOffsets — kept for compatibility.</summary>
    public int[] FrameBoundaries => SectionOffsets;

    // ── Per-table accessors ───────────────────────────────────────────────────

    /// <summary>
    /// Returns the raw byte value for <paramref name="partIndex"/> at idle step
    /// <paramref name="stepIndex"/>. Returns 0 if out of range.
    /// </summary>
    public byte GetIdleFrame( int stepIndex, int partIndex )
        => GetTableByte( IdleTable, stepIndex, partIndex );

    /// <summary>
    /// Returns the normalised animation fraction [0..1] for the given idle step and part.
    /// Divide the raw byte by <see cref="TotalFrames"/> (typically 100).
    /// </summary>
    public float GetIdleFraction( int stepIndex, int partIndex )
        => TotalFrames > 0 ? GetIdleFrame( stepIndex, partIndex ) / (float)TotalFrames : 0f;

    /// <summary>Returns the raw byte for a transition step.</summary>
    public byte GetTransitionFrame( int stepIndex, int partIndex )
        => GetTableByte( TransitionTable, stepIndex, partIndex );

    /// <summary>Returns the normalised fraction for a transition step.</summary>
    public float GetTransitionFraction( int stepIndex, int partIndex )
        => TotalFrames > 0 ? GetTransitionFrame( stepIndex, partIndex ) / (float)TotalFrames : 0f;

    /// <summary>Returns the raw byte for a held step.</summary>
    public byte GetHeldFrame( int stepIndex, int partIndex )
        => GetTableByte( HeldTable, stepIndex, partIndex );

    /// <summary>Returns the normalised fraction for a held step.</summary>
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

        NumObjects     = r.ReadUInt16();
        r.ReadUInt16(); // unknown (0xAB1E)
        r.ReadUInt16(); // unknown2 (typically 5)
        TotalFrames    = r.ReadUInt16();
        NumMovingParts = r.ReadUInt16();
        r.ReadUInt16(); // unknown3

        // Three section-offset values at [0x0C].
        var offsets = new int[3];
        for ( int i = 0; i < 3; i++ )
            offsets[i] = (int)r.ReadUInt32();
        SectionOffsets = offsets;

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
