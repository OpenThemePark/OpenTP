using System;
using System.Buffers.Binary;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace OpenTP.FileTools;

public partial class MainWindow
{
    private const string RseEvidenceScope =
        "Limited native coverage: fixed arities only for GETTIME 7, RAND 28, SETTIMER 95, GETTIMER 96.\n" +
        "Other opcodes retain delimiter heuristics; names/decoded tags are not proof of native semantics.\n" +
        "Inspection only: no script or native code executes here; not active in live game through this preview.";

    private static string BuildInspectedByteIdentity(byte[] data, string name)
        => $"Inspected data: {name}\nBytes: {data.Length}; SHA-256: {Convert.ToHexString(SHA256.HashData(data))}";

    private static bool IsNativeHmpCache(byte[] data)
        => data.Length >= 8 && BinaryPrimitives.ReadUInt32LittleEndian(data) == 0xab1e0003 &&
           BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4)) == 0x00640005;

    private static string BuildNativeHmpEvidenceText(byte[] data, string name)
    {
        if (data.Length < 0x30)
            throw new System.IO.InvalidDataException("Native HMP header is truncated (requires 48 bytes).");
        int width = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(8));
        int depth = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(10));
        // Header values admit inspection, NOT a live resource-request match.
        var cache = NativeTerrainSampleData.FromHmpBytes(data, width, depth);
        var sb = new StringBuilder();
        sb.AppendLine("Native HMP terrain byte cache — NOT animation HmpFile");
        sb.AppendLine(BuildInspectedByteIdentity(data, name));
        sb.AppendLine("Confirmed binary field: magic +00=0xAB1E0003, +04=0x00640005");
        sb.AppendLine($"Dimensions: {width} x {depth} (ushort file +08 / +0A)");
        sb.AppendLine($"Sample count: {cache.Samples.Length}");
        sb.AppendLine("Evidence: 004a6e50 accepts/relocates cache; 004a707f attaches pointer to owner +cc.");
        sb.AppendLine("live binding unknown: dimensions are from this header, NOT a match against a live request.");
        sb.AppendLine("No model placement, runtime owner ID, or matching asset is inferred from the basename.");
        sb.AppendLine("Inspection only; not active in live game through this preview. No native code executes.");
        sb.AppendLine("Regeneration 004a7120 / 004a7830 is not performed; no substitute grid is generated.");
        sb.AppendLine();
        sb.AppendLine($"Raw sections: header={cache.Header.Length} bytes; fine={cache.FineGrid.Length}; samples={cache.Samples.Length}; mask={cache.Mask.Length}");
        void Section(string label, int headerCell, int offset, ReadOnlyMemory<byte> bytes)
        {
            var values = bytes.ToArray();
            var groups = values.GroupBy(x => x).OrderBy(x => x.Key).ToArray();
            sb.AppendLine($"{label}: header +{headerCell:X2} -> file 0x{offset:X8}; length={values.Length}; min={values.Min()}; max={values.Max()}; distinct={groups.Length}");
            sb.AppendLine("  Histogram (hex byte : count): " + string.Join("  ", groups.Select(g => $"{g.Key:X2}:{g.Count()}")));
        }
        Section("Fine bytes", 12, cache.FineGridFileOffset, cache.FineGrid);
        Section("Coarse samples", 16, cache.SampleFileOffset, cache.Samples);
        Section("Mask bytes", 20, cache.MaskFileOffset, cache.Mask);
        sb.AppendLine("Bounds +18..+2F (raw DWORD bits, not a placed transform): " +
            string.Join(" ", Enumerable.Range(0, 6).Select(i => $"0x{BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0x18 + i * 4)):X8}")));
        sb.AppendLine();
        sb.AppendLine($"Coarse byte table: first {Math.Min(64, cache.Samples.Length)} of {cache.Samples.Length} in file storage order (not world coordinates)");
        sb.AppendLine("index   file offset  byte   decimal");
        for (int i = 0; i < Math.Min(64, cache.Samples.Length); i++)
            sb.AppendLine($"{i,5}   0x{cache.SampleFileOffset + i:X8}   {cache.Samples.Span[i]:X2}    {cache.Samples.Span[i],3}");
        return sb.ToString();
    }

    private static string BuildRseRawOperands(RseFile file, RseInstruction instruction)
        => string.Join("  ", instruction.Operands.Select((_, index) =>
        {
            int word = instruction.WordOffset + index + 1;
            uint raw = file.Words[word];
            return $"word={word:D4} file=0x{0x34L + word * 4L:X8} raw=0x{raw:X8} tag=0x{raw >> 24:X2}";
        }));
}
