using System.Buffers.Binary;
using System.Security.Cryptography;

namespace OpenTP;

/// <summary>
/// Opt-in descriptor-only projection of 004d6f20 and 004abd00 for the exact
/// qualified shipped companions. Not a model loader, resource owner, or pose backend.
/// Addresses are explicit 32-bit image identities, never managed pointers.
/// </summary>
public sealed class NativeAnimationModelBinding
{
    private static readonly Dictionary<string, string> Qualified = new(StringComparer.Ordinal)
    {
        ["science:0"] = "905e3a2fcea32299a9db1f60f6c58edce99dce5c04db6c110f19724c8ad27daa",
        ["science:3"] = "cd0f53b7684f883f1b5fa1a5cc04e3d7290b6e71d67b9cd8a292b8e8935d3930",
        ["science:4"] = "066a232261496b4eec2dafe2c2fe0d7a1287940da7cc65afa6f0f052336aa1f2",
        ["science:5"] = "7cf94eb009c300d56b3e1a0552292258e81f64cdf19c13d407d3abfdd00b0305",
        ["science:6"] = "352d5b1078eebac003fb5ab9322d74313248049eba0a020d22069be2aefa9331",
        ["science:9"] = "5282e2d4f245cba2f9ceb6d149facabc9929fe8ca92faa32ac8dc3a653d116a5",
        ["science:10"] = "7d486e9452c29fedaecd05f4cfb7b40aba6b46b9d9ac9feeb4b7d3e61ca86ac1",
        ["water:0"] = "3059a245eff3b68db069120274ed0bafcc5cac631239fc7a5d13e25b7eae72dd",
        ["water:2"] = "aa271df6580370acd76c12711f32d59496b9c5ed218ffdc574c0d55e206303bd",
        ["water:3"] = "0dae36b6258089c97edf431857ec72abf2ecca7913d864832184d0f16ee5fab6",
        ["water:4"] = "b1a167d9e0b89385896a187806302f20d3815ae07fbee571ef4b1b2e84f63b72",
        ["water:5"] = "19cc060f707ebb28f73e7cb18e02ce9eb57537fbacb913021d80cb0d0bc3c2ac",
        ["water:6"] = "fa340e9e1241c9e1acf60cea9c3c55a350b45346267abdcd2d21173fd8d4d547",
        ["arabian:0"] = "6b3ffc06fb95a3f1162d57181f7d8f7403003aeb29976bff809dc7c82ffb0462",
        ["arabian:2"] = "2c28ae0825c929626a69f6f79556b0aac681da222488580f94c690f9c4dceb28",
        ["arabian:3"] = "bbb72f70322909a1ebce1f666ae936946d95ab5167316701c73c56c8ce6a19de",
        ["arabian:4"] = "03f4e3620a5b0b453f88641f18018f47a796d08e7993edc66351cef1877c52d3",
        ["arabian:5"] = "03755d87e17c71badc783b7419ed7bffd17365da7392f71d013803c4fa8fe696",
        ["arabian:6"] = "feb4db60ab04e29ddadcb1c54403abf1955228c077dab3e59ea1e856740f8647",
        ["arabian:9"] = "f4dab374fcb5f96c03690da3dd1dc99180d76c3da4253744713f9417a25914db",
        ["arabian:10"] = "743f34e5d250646b182ea220c1e71f5e24f3155cb070aef5943cfea708eb385c",
    };

    public string SourceSha256 { get; }
    public int DescriptorFileOffset { get; }
    public int SectionFileOffset { get; }
    public uint FileBase { get; }
    /// <summary>Private copy of source bytes with descriptor graph relocations only.
    /// Geometry/header fields other than file+98 are deliberately not loaded.</summary>
    private readonly byte[] image;
    /// <summary>Detached snapshot; even recovering its backing array cannot mutate this binding.</summary>
    public ReadOnlyMemory<byte> RelocatedFile => image.ToArray();
    public int SectionCount => H(image, DescriptorFileOffset + 0x12);

    private NativeAnimationModelBinding(byte[] bytes, uint fileBase, string hash, int descriptor, int sections)
    {
        image = bytes; FileBase = fileBase; SourceSha256 = hash;
        DescriptorFileOffset = descriptor; SectionFileOffset = sections;
    }

    /// <summary>Rejects nonqualified data rather than guessing unproved format branches.</summary>
    public static NativeAnimationModelBinding BindRaw(string theme, int slot, ReadOnlySpan<byte> source, uint fileBase)
    {
        // Snapshot first: qualification and parsing must observe the same bytes,
        // even when the caller owns mutable storage behind its read-only span.
        byte[] b = source.ToArray();
        string hash = Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
        if (!Qualified.TryGetValue($"{theme}:{slot}", out string? expected) || hash != expected)
            throw new NotSupportedException("Only SHA-qualified three-theme MD2 companions are admitted.");
        // 004d6f20 aligns its decoded file pointer with (allocation+7)&~7.
        if (fileBase == 0 || (fileBase & 7) != 0 || (ulong)fileBase + (uint)b.Length > uint.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(fileBase));
        if (U(b, 0) != 0x1cd15d46 || U(b, 4) != 221 || U(b, 8) != 203)
            throw new NotSupportedException("Unqualified MD2 version.");
        int d = checked((int)U(b, 0x98)); int sections = checked((int)U(b, d + 0x2c));
        var binding = new NativeAnimationModelBinding(b, fileBase, hash, d, sections);
        binding.RelocateDescriptorGraph(); return binding;
    }

    // Original 004d6f20 version203 descriptor branch. Geometry is outside this projection.
    private void RelocateDescriptorGraph()
    {
        byte[] b = image; int d = DescriptorFileOffset;
        Rebase(0x98);
        int tracks = checked((int)U(b, d + 0x20));
        Rebase(d + 0x20);
        for (int i = 0; i < H(b, d + 0xc); i++)
        { Rebase(tracks + i * 16 + 8); Rebase(tracks + i * 16 + 12); }
        foreach (int o in new[] { 0x24, 0x28, 0x2c, 0x38, 0x3c }) Rebase(d + o);
        int selectors = checked((int)U(b, d + 0x30)); Rebase(d + 0x30);
        for (int i = 0; i < H(b, d + 0x18); i++)
            W(b, selectors + i * 8 + 4, checked(U(b, selectors + i * 8 + 4) + FileBase));
        for (int i = 0; i < SectionCount; i++)
        {
            int s = SectionFileOffset + i * 64;
            foreach (int o in new[] { 0x18, 0x20, 0x1c }) Rebase(s + o);
            int p = checked((int)U(b, s + 0x24));
            Rebase(s + 0x24); if (p != 0) Rebase(p + 0xc);
            p = checked((int)U(b, s + 0x28)); Rebase(s + 0x28);
            if (p != 0)
            {
                if ((U(b, s + 4) & 0x4000) == 0)
                {
                    int nested = checked((int)U(b, p + 0xc)); Rebase(p + 0xc);
                    if (nested != 0)
                        for (int j = 0; j < H(b, p + 2); j++)
                            foreach (int o in new[] { 4, 8, 12 }) Rebase(nested + j * 20 + o);
                    Rebase(p + 0x10);
                }
                else { Rebase(p); Rebase(p + 8); }
            }
            p = checked((int)U(b, s + 0x2c)); Rebase(s + 0x2c);
            if (p != 0) foreach (int o in new[] { 4, 12, 16 }) Rebase(p + o);
            Rebase(s + 0x30); Rebase(s + 0x34);
        }
    }

    /// <summary>004abd00: copies 48h header, 40h sections, and only the conditional
    /// 34h payload + count*14h nested records. Other pointers retain source identity.
    /// Section+3c is NOT a post-clone rebound primary node.</summary>
    public DescriptorClone CloneDescriptor(uint cloneBase)
    {
        byte[] b = image; int d = DescriptorFileOffset; int n = SectionCount;
        int size = checked(0x48 + n * 64);
        for (int i = 0; i < n; i++)
        {
            int s = SectionFileOffset + i * 64;
            if (OwnsPayload(U(b, s + 4))) size = checked(size + 52 + H(b, Offset(U(b, s + 0x28)) + 2) * 20);
        }
        if (cloneBase == 0 || (ulong)cloneBase + (uint)size > uint.MaxValue ||
            ((ulong)cloneBase < (ulong)FileBase + (uint)b.Length && (ulong)FileBase < (ulong)cloneBase + (uint)size))
            throw new ArgumentOutOfRangeException(nameof(cloneBase), "Clone must be a nonoverlapping 32-bit range.");
        byte[] result = new byte[size]; Array.Fill(result, (byte)0xcd);
        b.AsSpan(d, 0x48).CopyTo(result); W(result, 0x44, cloneBase);
        if (U(b, d + 0x2c) != 0)
        {
            W(result, 0x2c, checked(cloneBase + 0x48));
            b.AsSpan(SectionFileOffset, n * 64).CopyTo(result.AsSpan(0x48));
        }
        int tail = 0x48 + n * 64;
        for (int i = 0; i < n; i++)
        {
            int s = SectionFileOffset + i * 64;
            if (!OwnsPayload(U(b, s + 4))) continue;
            int p = Offset(U(b, s + 0x28)); int count = H(b, p + 2);
            W(result, 0x48 + i * 64 + 0x28, checked(cloneBase + (uint)tail));
            b.AsSpan(p, 52).CopyTo(result.AsSpan(tail));
            W(result, tail + 12, checked(cloneBase + (uint)tail + 52));
            if (count != 0) b.AsSpan(Offset(U(b, p + 12)), count * 20).CopyTo(result.AsSpan(tail + 52));
            tail += 52 + count * 20;
        }
        return new DescriptorClone(cloneBase, result);
    }

    public sealed record DescriptorClone(uint Address, byte[] Bytes);
    private static bool OwnsPayload(uint flags) => (flags & 0x5000) == 0x1000;
    private int Offset(uint pointer)
    {
        if (pointer < FileBase || (ulong)pointer >= (ulong)FileBase + (uint)image.Length)
            throw new InvalidDataException("Descriptor pointer outside source image.");
        return checked((int)(pointer - FileBase));
    }
    private void Rebase(int offset)
    {
        uint value = U(image, offset);
        if (value == 0) return;
        if (value >= image.Length) throw new InvalidDataException("Raw pointer outside file.");
        W(image, offset, checked(value + FileBase));
    }
    private static uint U(byte[] b, int o) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(o, 4));
    private static ushort H(byte[] b, int o) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(o, 2));
    private static void W(byte[] b, int o, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(o, 4), v);
}
