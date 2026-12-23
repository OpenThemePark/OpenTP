using System.Buffers.Binary;

namespace OpenTP;

public sealed class FlyingRideTerrainSource
{
    public int Width { get; }
    public int Depth { get; }
    public int SampleFileOffset { get; }
    public int RecordFileOffset { get; }
    public ReadOnlyMemory<byte> Samples { get; }
    public ReadOnlyMemory<byte> Record { get; }
    public uint Record40Bits { get; }
    public uint Record44Bits { get; }
    public uint Record48Bits { get; }

    private FlyingRideTerrainSource(int width, int depth, int sampleOffset, int recordOffset, byte[] samples, byte[] record)
    {
        Width = width;
        Depth = depth;
        SampleFileOffset = sampleOffset;
        RecordFileOffset = recordOffset;
        Samples = samples;
        Record = record;
        Record40Bits = BinaryPrimitives.ReadUInt32LittleEndian(record.AsSpan(0x40));
        Record44Bits = BinaryPrimitives.ReadUInt32LittleEndian(record.AsSpan(0x44));
        Record48Bits = BinaryPrimitives.ReadUInt32LittleEndian(record.AsSpan(0x48));
    }

    public static FlyingRideTerrainSource FromBytes(ReadOnlySpan<byte> model, ReadOnlySpan<byte> hmp, int expectedWidth, int expectedDepth)
    {
        int width = BinaryPrimitives.ReadUInt16LittleEndian(hmp[8..]);
        int depth = BinaryPrimitives.ReadUInt16LittleEndian(hmp[10..]);
        int sampleOffset = (int)BinaryPrimitives.ReadUInt32LittleEndian(hmp[0x10..]);
        int recordOffset = (int)BinaryPrimitives.ReadUInt32LittleEndian(model[0x78..]);
        int recordSize = (BinaryPrimitives.ReadUInt32LittleEndian(model[recordOffset..]) & 0x200) != 0 ? 0x58 : 0xa0;
        return new(width, depth, sampleOffset, recordOffset, hmp.Slice(sampleOffset, width * depth).ToArray(), model.Slice(recordOffset, recordSize).ToArray());
    }
}
