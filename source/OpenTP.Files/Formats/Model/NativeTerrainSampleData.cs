using System.Buffers.Binary;

namespace OpenTP;

/// <summary>
/// Raw owner +0xcc HMP cache data, not the base.MD2 float corner field.
/// Original loader: Game.exe 004a6e50; generator/serializer: 004a7120.
/// See docs/decompile/flyingride-native-terrain-source.md for admission limits.
/// </summary>
public sealed class NativeTerrainSampleData
{
    private NativeTerrainSampleData(byte[] header, int width, int depth, int fineOffset,
        int sampleOffset, int maskOffset, byte[] fine, byte[] samples, byte[] mask)
    {
        Header = header;
        Width = width;
        Depth = depth;
        FineGridFileOffset = fineOffset;
        SampleFileOffset = sampleOffset;
        MaskFileOffset = maskOffset;
        FineGrid = fine;
        Samples = samples;
        Mask = mask;
    }

    public int Width { get; }
    public int Depth { get; }
    public int FineGridFileOffset { get; }
    public int SampleFileOffset { get; }
    public int MaskFileOffset { get; }
    public ReadOnlyMemory<byte> Header { get; }
    public ReadOnlyMemory<byte> FineGrid { get; }
    public ReadOnlyMemory<byte> Samples { get; }
    public ReadOnlyMemory<byte> Mask { get; }
    public int? RecordFileOffset { get; private set; }
    public ReadOnlyMemory<byte> Record { get; private set; }
    public uint Record40Bits => ReadRecordBits(0x40);
    public uint Record44Bits => ReadRecordBits(0x44);
    public uint Record48Bits => ReadRecordBits(0x48);

    private uint ReadRecordBits(int offset)
    {
        if (Record.IsEmpty)
            throw new InvalidOperationException("No source model descriptor was supplied.");
        return BinaryPrimitives.ReadUInt32LittleEndian(Record.Span[offset..]);
    }

    /// <summary>
    /// Extracts a caller-selected model/HMP pair. This does not resolve runtime IDs,
    /// establish that two filenames belong together, or apply runtime transform writers.
    /// The admitted model version is the shipped 0xdd relocation branch of 004d6f20.
    /// </summary>
    public static NativeTerrainSampleData FromBytes(byte[] model, byte[] hmp, int expectedWidth, int expectedDepth)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.Length < 0xb8 || BinaryPrimitives.ReadUInt32LittleEndian(model) != 0x1cd15d46 ||
            BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(4)) != 0xdd ||
            (BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(0x30)) & 1) == 0)
            throw new InvalidDataException("Model is not in the admitted 0xdd self-relative layout.");
        uint offset = BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(0x78));
        if (offset < 0xb8 || (long)offset + 4 > model.Length)
            throw new InvalidDataException("Model +0x78 record is outside the file.");
        int length = (BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan((int)offset)) & 0x200) != 0 ? 0x58 : 0xa0;
        if ((long)offset + length > model.Length)
            throw new InvalidDataException("Model +0x78 record is truncated.");
        var data = FromHmpBytes(hmp, expectedWidth, expectedDepth);
        data.RecordFileOffset = (int)offset;
        data.Record = model.AsSpan((int)offset, length).ToArray();
        return data;
    }

    public static NativeTerrainSampleData FromHmpBytes(byte[] hmp, int expectedWidth, int expectedDepth)
    {
        ArgumentNullException.ThrowIfNull(hmp);
        if (hmp.Length < 0x30 || BinaryPrimitives.ReadUInt32LittleEndian(hmp) != 0xab1e0003 ||
            BinaryPrimitives.ReadUInt32LittleEndian(hmp.AsSpan(4)) != 0x00640005)
            throw new InvalidDataException("Not an admitted native HMP sample cache.");
        int width = BinaryPrimitives.ReadUInt16LittleEndian(hmp.AsSpan(8));
        int depth = BinaryPrimitives.ReadUInt16LittleEndian(hmp.AsSpan(10));
        if (width == 0 || depth == 0 || width != expectedWidth || depth != expectedDepth)
            throw new InvalidDataException("HMP dimensions do not match the resource request; native code would regenerate it.");
        long countLong = (long)width * depth;
        if (countLong * 25 > int.MaxValue)
            throw new InvalidDataException("HMP sample cache is too large.");
        int count = (int)countLong;
        int Range(int cell, int size)
        {
            uint offset = BinaryPrimitives.ReadUInt32LittleEndian(hmp.AsSpan(cell));
            if (offset < 0x30 || (long)offset + size > hmp.Length)
                throw new InvalidDataException("HMP section is outside the file.");
            return (int)offset;
        }
        int fine = Range(12, count * 25);
        int sample = Range(16, count);
        int mask = Range(20, count);
        return new(hmp.AsSpan(0, 0x30).ToArray(), width, depth, fine, sample, mask,
            hmp.AsSpan(fine, checked(count * 25)).ToArray(),
            hmp.AsSpan(sample, count).ToArray(), hmp.AsSpan(mask, count).ToArray());
    }
}
