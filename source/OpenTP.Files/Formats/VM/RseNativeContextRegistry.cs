using System.Buffers.Binary;
using System.Text;

namespace OpenTP;

/// <summary>
/// Bounded 006aec50 loader over a caller-owned x86 byte image. File opening and
/// allocation are explicit engine boundaries; no audio service is provided.
/// Only null object/mesh association and zero auxiliary header counts are admitted.
/// Globals and intrusive nodes are authoritative, not a managed dictionary.
/// </summary>
public sealed class RseNativeContextRegistry
{
    private readonly Func<uint, byte> read;
    private readonly Action<uint, byte> write;
    private readonly Func<uint, uint> allocate;
    private readonly Func<string, byte[]?> open;
    public const uint Gate = 0xb8c5b8, Counter = 0xb8c5c0, Count = 0xb8c5c4, Head = 0xb8c5c8;
    private const uint Limit = 0x10000;

    public RseNativeContextRegistry(Func<uint, byte> read, Action<uint, byte> write,
        Func<uint, uint> allocate, Func<string, byte[]?> open)
    {
        this.read = read ?? throw new ArgumentNullException(nameof(read));
        this.write = write ?? throw new ArgumentNullException(nameof(write));
        this.allocate = allocate ?? throw new ArgumentNullException(nameof(allocate));
        this.open = open ?? throw new ArgumentNullException(nameof(open));
    }

    /// <summary>Bind VM dispatch to this exact registry memory, not another image.</summary>
    public RseNativeInstructionContext CreateInstructionContext(uint address, Func<uint> absoluteClock,
        bool admitStartupPc53 = false, Func<int>? nextRandom = null) =>
        new(address, R, W, absoluteClock, admitStartupPc53) { Registry = this, NextRandom = nextRandom };

    internal string PrepareSpawnSound(uint ctx, uint operand)
    {
        uint offset = operand & 0xffffff, size = R(ctx + 0x90);
        if (offset >= size) throw new NotSupportedException("String-pool offset outside admitted allocation.");
        string directory = CString(R(ctx + 0x38), 256);
        string filename = CString(R(ctx + 0x34) + offset, size - offset);
        if (directory.Length + filename.Length > 255)
            throw new NotSupportedException("SPAWNSOUND path exceeds native stack buffer admission.");
        return directory + filename;
    }

    internal uint SpawnSoundPrepared(uint ctx, string path)
    {
        uint serial = Load(path, 0, 0);
        W(ctx + 0x14, serial);
        return serial;
    }

    private uint R(uint a) => (uint)(read(a) | read(a + 1) << 8 | read(a + 2) << 16 | read(a + 3) << 24);
    private void W(uint a, uint value)
    {
        for (uint i = 0; i < 4; i++) write(a + i, (byte)(value >> (int)(i * 8)));
    }
    private uint Alloc(uint size, bool zero = false)
    {
        if (size == 0) return 0;
        if (size >= Limit) throw new NotSupportedException("Allocation exceeds bounded loader admission.");
        uint address = allocate(size);
        if (address == 0 || address > uint.MaxValue - size) throw new InvalidOperationException("Invalid engine allocation.");
        if (zero) for (uint i = 0; i < size; i++) write(address + i, 0);
        return address;
    }
    private void Copy(uint dest, ReadOnlySpan<byte> bytes)
    {
        for (int i = 0; i < bytes.Length; i++) write(dest + (uint)i, bytes[i]);
    }

    private uint Fetch(uint ctx)
    {
        uint pc = R(ctx + 0x3c);
        if (unchecked((int)pc) < 0 || pc >= R(ctx + 0x50))
            throw new NotSupportedException("Truncated/out-of-range bounded native instruction.");
        uint word = R(R(ctx + 0x18) + pc * 4);
        W(ctx + 0x3c, pc + 1);
        return word;
    }
    private string CString(uint address, uint maxBytes)
    {
        var bytes = new List<byte>();
        for (uint i = 0; i < maxBytes; i++)
        {
            byte b = read(address + i);
            if (b == 0) return Encoding.ASCII.GetString(bytes.ToArray());
            if (b > 127) throw new NotSupportedException("Non-ASCII native path.");
            bytes.Add(b);
        }
        throw new NotSupportedException("Unterminated native path/pool reference.");
    }

    /// <summary>006aa141..006aa1dd. PC must name SPAWNSOUND, not its operand.
    /// No scheduler runs here; child starts with its native zero variable table.</summary>
    public uint SpawnSound(uint ctx)
    {
        if (Fetch(ctx) != 0x80000040) throw new NotSupportedException("Expected native SPAWNSOUND.");
        uint operand = Fetch(ctx);
        if ((operand & 0xff000000) != 0x10000000)
            throw new NotSupportedException("SPAWNSOUND requires a raw string-pool byte offset.");
        uint offset = operand & 0xffffff, size = R(ctx + 0x90);
        if (offset >= size) throw new NotSupportedException("String-pool offset outside admitted allocation.");
        string directory = CString(R(ctx + 0x38), 256);
        string filename = CString(R(ctx + 0x34) + offset, size - offset);
        uint serial = Load(directory + filename, 0, 0);
        // Retain caller context across nested allocation; publish native return, including failure zero.
        W(ctx + 0x14, serial);
        return serial;
    }

    /// <summary>
    /// Deliberately separate from the general VM/scheduler: execute only COPY(3)
    /// and first ENDSLICE(6), on a fresh companion PC. 006a7452..006a74ea
    /// preserves low16 signed immediates, variable sources and result+48 reload.
    /// The caller, not this function, admits when that first opportunity occurs.
    /// </summary>
    public int InitializeCompanionFirstSlice(uint ctx, int maxInstructions = 50)
    {
        if (R(ctx + 0x3c) != 0 || maxInstructions < 1 || maxInstructions > 1000)
            throw new NotSupportedException("Only a bounded fresh companion first slice is admitted.");
        for (int executed = 1; executed <= maxInstructions; executed++)
        {
            uint opcode = Fetch(ctx);
            if (opcode == 0x80000006)
            {
                // Jump-table entry 6 targets 006a7441, after the global-stop write.
                W(ctx + 0x98, 0);
                return executed;
            }
            if (opcode != 0x80000003)
                throw new NotSupportedException($"Unqualified companion instruction {opcode:x8}.");
            uint dest = Fetch(ctx);
            if ((dest & 0xff000000) != 0x40000000)
                throw new NotSupportedException("COPY requires variable destination.");
            dest &= 0xffffff;
            if (dest >= R(ctx + 0x8c)) throw new NotSupportedException("COPY destination outside variable allocation.");
            uint source = Fetch(ctx), value;
            if ((source & 0xff000000) == 0x40000000)
            {
                uint index = source & 0xffffff;
                if (index >= R(ctx + 0x8c)) throw new NotSupportedException("COPY source outside variable allocation.");
                value = R(R(ctx + 0x1c) + index * 4);
            }
            else value = unchecked((uint)(short)source);
            W(R(ctx + 0x1c) + dest * 4, value);
            W(ctx + 0x48, R(R(ctx + 0x1c) + dest * 4));
        }
        throw new NotSupportedException("No first ENDSLICE within explicit instruction cap.");
    }

    /// <summary>006b0cd0: retain original head for the second walk. Duplicate
    /// serials select the first intrusive node, never the last dictionary entry.
    /// Zero is the native lookup outcome, not permission to fabricate flight/audio state.</summary>
    public uint Resolve(uint serial, int selector)
    {
        if (R(Gate) == 0) return 0;
        uint head = R(Head), main = Find(head, serial);
        if (main == 0) return 0;
        uint companion = Find(head, R(main + 0x14));
        if (companion == 0 || selector < 0 || selector >= unchecked((int)R(companion + 0x8c))) return 0;
        return R(R(companion + 0x1c) + (uint)selector * 4);
    }
    private uint Find(uint head, uint serial)
    {
        // Corrupt/cyclic images are outside the admitted native registry domain.
        for (int visited = 0; head != 0; visited++, head = R(head))
        {
            if (visited == 4096) throw new NotSupportedException("Registry walk exceeds explicit node cap.");
            if (R(head + 8) == serial) return head;
        }
        return 0;
    }

    /// <summary>
    /// Native serial assignment occurs after code/pool loading; insertion precedes
    /// table allocations. Counter seed/gate must be explicitly admitted by caller.
    /// Native debug-variable-name records are intentionally not consumed.
    /// </summary>
    public uint Load(string path, ushort objectAssociation = 0, uint mode = 1)
    {
        if (objectAssociation != 0) throw new NotSupportedException("Live object/mesh association is not qualified.");
        if (R(Gate) == 0) return 0;
        if (path.Length > 255 || path.IndexOf('\\') < 0 || path.Any(c => c == 0 || c > 127))
            throw new NotSupportedException("Only bounded native ASCII directory paths are admitted.");
        byte[]? bytes = open(path);
        if (bytes is null) return 0;
        if (bytes.Length < 4 || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != 0x45535352) return 0;
        if (bytes.Length < 56 || !bytes.AsSpan(4, 4).SequenceEqual(new byte[] { 0x51, 0x0f, 1, 0 }))
            throw new NotSupportedException("RSE header outside qualified corpus format.");
        uint H(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4));
        foreach (int offset in new[] { 12, 20, 24, 28 })
            if (H(offset) != 0) throw new NotSupportedException("Auxiliary RSE allocations are not qualified.");
        uint variables = H(8), words = H(48);
        if (variables >= Limit / 4 || words >= Limit / 4)
            throw new NotSupportedException("RSE counts exceed bounded admission.");
        int poolSizeOffset = checked(52 + (int)words * 4);
        if (poolSizeOffset > bytes.Length - 4) throw new InvalidDataException("Truncated code.");
        uint poolSize = H(poolSizeOffset);
        if (poolSize >= Limit || poolSize > bytes.Length - poolSizeOffset - 4)
            throw new InvalidDataException("Truncated or oversized raw string pool.");

        // 006aecfc..006aed1a: zero f4 bytes, count++, prepend and fix old head+4.
        uint ctx = Alloc(0xf4, true);
        W(Count, unchecked(R(Count) + 1));
        uint oldHead = R(Head);
        W(ctx, oldHead);
        if (oldHead != 0) W(oldHead + 4, ctx);
        W(Head, ctx);
        W(ctx + 0x8c, variables);
        W(ctx + 0x1c, Alloc(variables * 4, true));
        W(ctx + 0x54, H(12));
        W(ctx + 0x94, H(16));
        W(ctx + 0x58, H(20)); W(ctx + 0x64, H(24)); W(ctx + 0x7c, H(28));
        W(ctx + 0x50, words);
        uint code = Alloc(words * 4); W(ctx + 0x18, code);
        Copy(code, bytes.AsSpan(52, (int)words * 4));
        W(ctx + 0x90, poolSize);
        uint pool = Alloc(poolSize); W(ctx + 0x34, pool);
        Copy(pool, bytes.AsSpan(poolSizeOffset + 4, (int)poolSize));
        W(ctx + 0x40, unchecked(R(ctx + 0x54) - 1));
        W(ctx + 8, R(Counter)); W(Counter, unchecked(R(Counter) + 1));
        W(ctx + 0x88, 0x03e803e8); W(ctx + 0xe4, 0xffff03e8);
        W(ctx + 0xc0, 50); W(ctx + 0x70, 1); W(ctx + 0x74, uint.MaxValue);
        W(ctx + 0xa8, 0xffff); W(ctx + 0xd8, uint.MaxValue);
        byte[] directory = Encoding.ASCII.GetBytes(path[..(path.LastIndexOf('\\') + 1)] + "\0");
        uint dir = Alloc((uint)directory.Length); W(ctx + 0x38, dir); Copy(dir, directory);
        return R(ctx + 8);
    }
}
