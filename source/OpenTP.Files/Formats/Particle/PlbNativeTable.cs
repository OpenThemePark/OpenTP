using System.Buffers.Binary;

namespace OpenTP;

/// <summary>Separate definition image for the verified Tp2.plb layout, not a save or a running pool.</summary>
public static class PlbNativeTable
{
    public static byte[] Build(PlbFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Entries.Count != 105 || file.RecordSize != 320 ||
            file.AuxiliaryEntries.Count != 20 || file.AuxiliaryRecordSize != 104 || file.FooterData.Length != 8)
            throw new InvalidDataException("Expected the two complete Tp2.plb tables and eight-byte footer.");

        // 006580e0 reads records into 00ae0fa8 and 00ae92e8. Headers/footer are separate.
        byte[] image = new byte[105 * 320 + 20 * 104];
        int offset = 0;
        foreach (var entry in file.Entries)
        {
            Span<byte> record = image.AsSpan(offset, 320);
            entry.RawData.CopyTo(record);
            // 00658343..366: clear word zero and supply the default only for zero +a2.
            record[..2].Clear();
            if (BinaryPrimitives.ReadUInt16LittleEndian(record[0xa2..]) == 0)
                BinaryPrimitives.WriteUInt16LittleEndian(record[0xa2..], 1000);
            offset += record.Length;
        }
        foreach (var entry in file.AuxiliaryEntries)
        {
            Span<byte> record = image.AsSpan(offset, 104);
            entry.RawData.CopyTo(record);
            record[..4].Clear(); // 00658368..377
            offset += record.Length;
        }
        return image;
    }
}
