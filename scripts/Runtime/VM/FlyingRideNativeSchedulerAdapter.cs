using System.Buffers.Binary;
using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Runtime;

/// <summary>
/// Address routing for 006a6cf0 and its native owner setters. One authoritative
/// TOUR table, no owner copies. Address mappings outlive registry membership:
/// native retained pointers must not follow a later table replacement.
/// This is an opt-in controlled adapter, not a Godot scheduler or resource engine.
/// </summary>
public sealed class FlyingRideNativeSchedulerAdapter
{
    private const uint Registry = 0xb8ec24;
    private const uint RegistryEnd = Registry + 100 * 4;
    private readonly byte[] image;
    private readonly FlyingRideIslandTable table;
    private readonly Dictionary<uint, FlyingRideIslandState> owners = new();
    private readonly Dictionary<FlyingRideIslandState, uint> addresses = new(ReferenceEqualityComparer.Instance);

    public FlyingRideScriptTickMemory Memory { get; }

    public FlyingRideNativeSchedulerAdapter(byte[] image, FlyingRideIslandTable table)
    {
        this.image = image ?? throw new ArgumentNullException(nameof(image));
        this.table = table ?? throw new ArgumentNullException(nameof(table));
        Memory = new FlyingRideScriptTickMemory(image, Read, Write);
    }

    /// <summary>Admit an exact identity at a disjoint, nonzero native range.
    /// Ranges outside the raw data image avoid accidental ordinary-memory aliases.
    /// Lifecycle allocation callbacks may admit before publication; the table itself
    /// remains authoritative for membership. No implicit allocation or reuse.</summary>
    public void AdmitOwner(uint address, FlyingRideIslandState owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ulong end = (ulong)address + FlyingRideIslandState.ImageSize;
        if (address == 0 || address < (ulong)image.Length || end > (ulong)uint.MaxValue + 1 ||
            ((ulong)address < RegistryEnd && end > Registry) || addresses.ContainsKey(owner) ||
            owners.Keys.Any(start => (ulong)address < (ulong)start + FlyingRideIslandState.ImageSize && end > start))
            throw new ArgumentException("Owner identity/address must be unique and disjoint from admitted storage.", nameof(address));
        owners.Add(address, owner); addresses.Add(owner, address);
    }

    /// <summary>Execute the original scheduler port, with explicit reached services.
    /// Setter bodies belong to the core, never to an engine callback. The optional
    /// entry observer permits native mutation probes but must not repeat setters.
    /// Missing services throw at their original boundary; preceding effects remain.</summary>
    public uint Tick(IReadOnlyDictionary<uint, FlyingRideScriptTickCore.Boundary> services,
        bool admitStartupPc53 = false, FlyingRideScriptTickCore.Boundary? observeSetter = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var admitted = new Dictionary<uint, FlyingRideScriptTickCore.Boundary>();
        foreach (var pair in services)
        {
            if (pair.Key is not (0x6a73a0 or 0x4e0a70 or 0x47c690 or 0x694370 or 0x652c40 or 0x6af510) || pair.Value is null)
                throw new ArgumentException($"Not an external scheduler service: {pair.Key:x8}", nameof(services));
            admitted.Add(pair.Key, pair.Value);
        }
        return FlyingRideScriptTickCore.Tick(Memory, (address, args) => {
            if (address is 0x6b5e60 or 0x6b5ee0) { observeSetter?.Invoke(address, args); return; }
            if (!admitted.TryGetValue(address, out var service))
                throw new NotSupportedException($"Unprovided scheduler service {address:x8}");
            service(address, args);
        }, admitStartupPc53);
    }

    private uint Pointer(int index)
    {
        var owner = table[index];
        if (owner is null) return 0;
        return addresses.TryGetValue(owner, out uint address) ? address :
            throw new NotSupportedException($"Unadmitted owner image in live registry slot {index}");
    }

    private Span<byte> Cell(uint address, int width)
    {
        ulong end = (ulong)address + (uint)width;
        foreach (var pair in owners)
            if (address >= pair.Key && end <= (ulong)pair.Key + FlyingRideIslandState.ImageSize)
                return pair.Value.Image.Slice((int)(address - pair.Key), width);
        if (address != 0 && end <= (ulong)image.Length) return image.AsSpan((int)address, width);
        throw new NotSupportedException($"Unadmitted native data address {address:x8}");
    }

    private static bool TouchesRegistry(uint address, int width) =>
        address < RegistryEnd && (ulong)address + (uint)width > Registry + 4;

    private uint Read(uint address, int width)
    {
        if (TouchesRegistry(address, width))
        {
            if (address < Registry + 4 || (address - Registry) % 4 + width > 4)
                throw new NotSupportedException("Unaligned registry read crosses a pointer cell.");
            int shift = (int)((address - Registry) % 4) * 8;
            uint pointer = Pointer((int)((address - Registry) / 4));
            return width == 4 ? pointer : (pointer >> shift) & (width == 2 ? 0xffffu : 0xffu);
        }
        var cell = Cell(address, width);
        return width switch { 1 => cell[0], 2 => BinaryPrimitives.ReadUInt16LittleEndian(cell),
            4 => BinaryPrimitives.ReadUInt32LittleEndian(cell), _ => throw new ArgumentOutOfRangeException(nameof(width)) };
    }

    private void Write(uint address, int width, uint value)
    {
        if (TouchesRegistry(address, width))
        {
            // Native owner pointers are atomic DWORDs. Reject partial/unknown
            // pointers before changing membership, never publish bytewise aliases.
            if (width != 4 || address < Registry + 4 || (address - Registry) % 4 != 0)
                throw new NotSupportedException("Only aligned admitted owner-pointer DWORD writes are supported.");
            if (value != 0 && !owners.ContainsKey(value))
                throw new NotSupportedException($"Unadmitted owner pointer {value:x8}");
            table[(int)((address - Registry) / 4)] = value == 0 ? null : owners[value];
            return;
        }
        var cell = Cell(address, width);
        if (width == 2) BinaryPrimitives.WriteUInt16LittleEndian(cell, (ushort)value);
        else if (width == 4) BinaryPrimitives.WriteUInt32LittleEndian(cell, value);
        else throw new ArgumentOutOfRangeException(nameof(width));
    }
}
