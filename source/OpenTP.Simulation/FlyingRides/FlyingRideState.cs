using System.Buffers.Binary;

namespace OpenTP.Simulation.FlyingRides;

public readonly record struct FlyingRideVector(int X, int Y, int Z);

/// <summary>
/// Raw IslandSim image (Game.exe:006b1f40, 006b6510, 006b6720).
/// Unknown cells and serialized handles remain untouched, not guessed or repaired.
/// </summary>
public sealed class FlyingRideIslandState
{
    public const int ImageSize = 0x122c;
    public const int SlotCount = 20;
    private readonly byte[] image = new byte[ImageSize];
    public Span<byte> Image => image;

    public int SpeedTiming
    {
        get => Read(0x10);
        set => Write(0x10, value);
    }

    public FlyingRideVector Position
    {
        get => ReadVector(0x14);
        set => WriteVector(0x14, value);
    }

    public FlyingRideSlotState GetSlot(int index)
    {
        if ((uint)index >= SlotCount) throw new ArgumentOutOfRangeException(nameof(index));
        return new FlyingRideSlotState(this, 0x5c + index * 0xe4);
    }

    internal int Read(int offset) => BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(offset, 4));
    internal void Write(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(offset, 4), value);
    internal FlyingRideVector ReadVector(int offset) => new(Read(offset), Read(offset + 4), Read(offset + 8));
    internal void WriteVector(int offset, FlyingRideVector value)
    {
        Write(offset, value.X);
        Write(offset + 4, value.Y);
        Write(offset + 8, value.Z);
    }
}

/// <summary>View of one 0xe4-byte slot, starting at island+0x5c, never +0x60.</summary>
public sealed class FlyingRideSlotState
{
    private readonly FlyingRideIslandState owner;
    private readonly int start;
    internal FlyingRideSlotState(FlyingRideIslandState owner, int start) => (this.owner, this.start) = (owner, start);

    public FlyingRideVector Position
    {
        get => owner.ReadVector(start + 0x04);
        set => owner.WriteVector(start + 0x04, value);
    }
    public FlyingRideVector Target
    {
        get => owner.ReadVector(start + 0x4c);
        set => owner.WriteVector(start + 0x4c, value);
    }
    public FlyingRideVector CommittedTarget
    {
        get => owner.ReadVector(start + 0x58);
        set => owner.WriteVector(start + 0x58, value);
    }
    public int StateCountdown
    {
        get => owner.Read(start + 0x84);
        set => owner.Write(start + 0x84, value);
    }
    public int WaypointCycle
    {
        get => owner.Read(start + 0x88);
        set => owner.Write(start + 0x88, value);
    }
}
