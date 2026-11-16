using System.Buffers.Binary;

namespace OpenTP.Simulation.FlyingRides;

/// <summary>Original context image; owner is +9c, last VM result is +48. Other bytes survive.</summary>
public sealed class FlyingRideTourScriptContext
{
    private readonly Func<int, int> read;
    private readonly Action<int, int> write;
    public FlyingRideTourScriptContext(byte[] image) : this(AsMemory(image)) { }

    /// <summary>A live slice, never a snapshot; unrelated bytes are not copied back.</summary>
    public FlyingRideTourScriptContext(Memory<byte> image)
    {
        if (image.Length < 0xcc) throw new ArgumentException("Context must include +c8.", nameof(image));
        read = offset => BinaryPrimitives.ReadInt32LittleEndian(image.Span.Slice(offset, 4));
        write = (offset, value) => BinaryPrimitives.WriteInt32LittleEndian(image.Span.Slice(offset, 4), value);
    }

    /// <summary>Live relative-offset accesses. The caller owns memory lifetime and bounds.</summary>
    public FlyingRideTourScriptContext(Func<int, int> read, Action<int, int> write)
    {
        this.read = read ?? throw new ArgumentNullException(nameof(read));
        this.write = write ?? throw new ArgumentNullException(nameof(write));
    }

    private static Memory<byte> AsMemory(byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);
        return image;
    }
    public int ReadInt32(int offset) => read(offset);
    public void WriteInt32(int offset, int value) => write(offset, value);
}

/// <summary>
/// Already decoded operands AFTER the raw TOUR selector. ReadOperand is 006ad380's
/// value, not an untyped token; non-variable immediates are sign-extended low words.
/// IsVariableOperand checks the original 0x40000000 high-byte tag WITHOUT reading
/// its value. WriteOperand writes the selected variable. No token/IP decoder lives here.
/// </summary>
public interface IFlyingRideTourScriptOperands
{
    bool IsVariableOperand(int index);
    int ReadOperand(int index);
    void WriteOperand(int index, int value);
}

public readonly record struct FlyingRideTourPosition(float X, float Y, float Z);

/// <summary>Mandatory creation adapters at original executable boundaries, not invented defaults.</summary>
public abstract class FlyingRideTourScriptEnvironment(FlyingRideIslandTable table) : FlyingRideDomainEnvironment(table)
{
    /// <summary>4080a8: resolve DAT_00a327a4[asset] and call with (0x800,0x63).</summary>
    public abstract int ResolveConstructionPart(int asset, int category, int ordinal);
    /// <summary>40bd25: asset is the context's +c8 index (reloaded after part resolution).</summary>
    public abstract FlyingRideTourPosition ReadConstructionPosition(int asset, int part);
    /// <summary>86fab0 x87 float-to-integer boundary, called separately X, Y, Z.</summary>
    public abstract int TruncateConstructionCoordinate(float value);
    /// <summary>Reload DAT_00a327a4[asset], then read [entry+8]+10 as signed dword.</summary>
    public abstract int ReadConstructionAngle(int asset);
    public abstract FlyingRideIslandState AllocateIslandImage();
}

/// <summary>
/// Decoded opcode-53 bridge, 006a9464 onward. Selector is the RAW word returned by
/// 006adb90, NOT ReadOperand(0) or a variable-resolved selector. Returns false for
/// unported commands before operand, engine, context or registry effects.
/// </summary>
public static class FlyingRideTourScriptCore
{
    public static bool IsSupportedCommand(int rawCommand) => rawCommand is >= 1 and <= 5 or >= 8 and <= 12 or >= 14 and <= 18;

    private static FlyingRideIslandState? Find(FlyingRideIslandTable table, int owner) =>
        owner > 0 && owner < FlyingRideIslandTable.Capacity ? table[owner] : null;

    public static bool Execute(int rawCommand, FlyingRideTourScriptContext context,
        IFlyingRideTourScriptOperands operands, FlyingRideIslandTable table,
        FlyingRideTourScriptEnvironment environment)
    {
        switch (rawCommand)
        {
            case 1:
            {
                int mode = operands.ReadOperand(0);
                int part = environment.ResolveConstructionPart(context.ReadInt32(0xc8), 0x800, 0x63);
                if (part == -1) return true;
                var position = environment.ReadConstructionPosition(context.ReadInt32(0xc8), part);
                int x = unchecked(environment.TruncateConstructionCoordinate(position.X) * 300);
                int y = unchecked(environment.TruncateConstructionCoordinate(position.Y) * 300);
                int z = unchecked(environment.TruncateConstructionCoordinate(position.Z) * 300);
                int angle = unchecked(environment.ReadConstructionAngle(context.ReadInt32(0xc8)) << 12) / 360;
                var map = environment.Map;
                int owner = FlyingRideLifecycleCore.CreateIsland(table, unchecked((ushort)context.ReadInt32(0xac)),
                    context.ReadInt32(8), new(x, y, z), angle, mode, environment.AllocateIslandImage,
                    map.MinX, map.MaxX, map.MinZ, map.MaxZ, environment);
                context.WriteInt32(0x9c, owner);
                return true;
            }
            case 2:
                FlyingRideLifecycleCore.DestroyIsland(table, context.ReadInt32(0x9c), environment);
                return true;
            case 3:
                if (!operands.IsVariableOperand(0)) return true;
                int payload = operands.ReadOperand(0);
                context.WriteInt32(0x48, FlyingRideTourCore.Push(table, context.ReadInt32(0x9c), payload, environment));
                return true;
            case 4:
                if (!operands.IsVariableOperand(0)) return true;
                int popped = FlyingRideTourCore.Pop(table, context.ReadInt32(0x9c), environment);
                operands.WriteOperand(0, popped);
                // 006a95f4 reloads the destination after the write, then stores +48.
                context.WriteInt32(0x48, operands.ReadOperand(0));
                return true;
            case 5: // 006b6300: requested population; effective population only while active.
                int requested = operands.ReadOperand(0);
                var requestedIsland = Find(table, context.ReadInt32(0x9c));
                if (requestedIsland is not null)
                {
                    requestedIsland.Write(4, requested);
                    if (requestedIsland.Read(0x38) != 0) requestedIsland.Write(0, requested);
                }
                return true;
            case 9:
                int controlMode = operands.ReadOperand(0);
                FlyingRideTourCore.SetMode(table, context.ReadInt32(0x9c), controlMode, environment);
                return true;
            case 10: // 006b6340: unconsumed raw completion, not a Boolean conversion.
                _ = operands.ReadOperand(0);
                context.WriteInt32(0x48, Find(table, context.ReadInt32(0x9c))?.Read(0x3c) ?? 0);
                return true;
            case 12: // 006b6430
            case 17: // 006b6460
            case 18: // 006b6490
                int value = operands.ReadOperand(0);
                Find(table, context.ReadInt32(0x9c))?.Write(rawCommand == 12 ? 0x44 : rawCommand == 17 ? 0x20 : 0x24, value);
                return true;
            case 14:
                int active = operands.ReadOperand(0);
                FlyingRideTourCore.SetActive(table, context.ReadInt32(0x9c), active);
                return true;
            case 15: // 006b6370
                _ = operands.ReadOperand(0);
                var stopped = Find(table, context.ReadInt32(0x9c));
                context.WriteInt32(0x48, stopped is not null && stopped.Read(0x114) != 0 && stopped.Read(0xdc) == 1 ? 1 : 0);
                return true;
            case 16: // 006b64c0: write destination first, reload it, then +48.
                if (!operands.IsVariableOperand(0)) return true;
                var busy = Find(table, context.ReadInt32(0x9c));
                int result = busy is not null && (busy.Read(0x48) != 0 || busy.Read(0x3c) == 0 || busy.Read(0xc) != 1) ? 1 : 0;
                operands.WriteOperand(0, result);
                context.WriteInt32(0x48, operands.ReadOperand(0));
                return true;
            case 8:
                int speed = operands.ReadOperand(0);
                FlyingRideControlCore.ApplyDecodedTour8Speed(table, context.ReadInt32(0x9c), speed);
                return true;
            case 11:
                _ = operands.ReadOperand(0); // Native evaluates and discards this operand.
                context.WriteInt32(0x48, FlyingRideTourCore.ConsumeCompletion(table, context.ReadInt32(0x9c)));
                return true;
            default:
                return false;
        }
    }
}
