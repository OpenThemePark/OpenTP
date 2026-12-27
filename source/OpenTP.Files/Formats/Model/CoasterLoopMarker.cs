using System.Buffers.Binary;
using N = System.Numerics;

namespace OpenTP;

/// <summary>
/// Inc loop support, TrackDummyCenter #1. The native pairs of R tracks
/// drive two nodes in the same hierarchy. Only the axes are sampled here.
/// </summary>
public sealed class CoasterLoopMarker
{
    private readonly record struct Key(int Tick, N.Quaternion Rotation, byte[]? Ease);
    private sealed record Track(int Node, Key[] Keys);
    private readonly record struct Joint(N.Matrix4x4 Rest, Track? Motion);
    private readonly Joint[] _chain;
    private readonly Track _r1;

    private CoasterLoopMarker(Joint[] chain, Track r1) => (_chain, _r1) = (chain, r1);

    // Check offsets before dereferencing raw companion records. Unlike
    // CompactRotationKeyframe, a loop key needs its authored easing table.
    private static bool Fits(byte[] data, int at, int size) => at > 0 && at <= data.Length - size;
    private static int I(byte[] data, int at) => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at));
    private static int H(byte[] data, int at) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(at));
    private static float F(byte[] data, int at) => BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(at));

    private static Track? ReadRotation(byte[] data)
    {
        if (data.Length < 0x9c || I(data, 0) != 0x1cd15d46) return null;
        int descriptor = I(data, 0x98);
        if (!Fits(data, descriptor, 0x30) || H(data, descriptor + 0x12) != 1) return null;
        int track = I(data, descriptor + 0x2c);
        if (!Fits(data, track, 0x40) || I(data, track + 4) is not (0x18 or 0x48)) return null;
        int start = I(data, track + 0x1c), table = I(data, track + 0x34);
        int target = I(data, track + 0x14);
        // All verified R1/R2 clips have a single revolution in five keys.
        if (H(data, track + 0x10) != 5 || !Fits(data, start, 5 * 20)) return null;
        var keys = new Key[5];
        for (int i = 0; i < keys.Length; i++)
        {
            int p = start + i * 20;
            int tick = H(data, p), ease = H(data, p + 2);
            if (i == 0 ? tick != 0 : tick <= keys[i - 1].Tick) return null;
            var q = new N.Quaternion(F(data, p + 4), F(data, p + 8), F(data, p + 12), F(data, p + 16));
            if (!(MathF.Abs(q.LengthSquared() - 1) < .001f)) return null;
            if (i > 0 && MathF.Abs(MathF.Abs(N.Quaternion.Dot(q, keys[i - 1].Rotation)) - .70710678f) > .001f)
                return null;
            byte[]? steps = null;
            if (ease != 0xffff)
            {
                if (!Fits(data, table, (ease + 1) * 8)) return null;
                steps = data.AsSpan(table + ease * 8, 8).ToArray();
            }
            keys[i] = new(tick, q, steps);
        }
        if (keys[^1].Tick != I(data, track + 12)) return null;
        return new(target, keys);
    }

    /// <summary>Returns null for missing or unverified model/track layouts.</summary>
    public static CoasterLoopMarker? Read(byte[] model, byte[] r1, byte[] r2)
    {
        // 0046dd6d, 0046dde4 -> 004c2f07 -> 004c22e3 preserves mode 4.
        if (model.Length < 0x80 || I(model, 0) != 0x1cd15d46 || (I(model, 0x30) & 4) == 0 ||
            ReadRotation(r1) is not { } first || ReadRotation(r2) is not { } second || first.Node == second.Node)
            return null;
        int total = H(model, 0x42), meshes = H(model, 0x44), markers = H(model, 0x48);
        int table = I(model, 0x7c), bodies = I(model, 0x70), helpers = I(model, 0x74);
        if (meshes > total || !Fits(model, table, markers * 20) ||
            !Fits(model, bodies, meshes * 160) || !Fits(model, helpers, (total - meshes) * 88)) return null;
        int index = -1;
        for (int i = 0; i < markers; ++i)
        {
            int entry = table + i * 20;
            if ((I(model, entry) & 0x400000) == 0 || I(model, entry + 4) != 1) continue;
            index = H(model, 0x46) + i;
            break;
        }
        if ((uint)index >= (uint)total || second.Node != index) return null;
        var joints = new List<Joint>();
        var seen = new HashSet<int>();
        while (seen.Add(index))
        {
            int node = index < meshes ? bodies + index * 160 : helpers + (index - meshes) * 88;
            float At(int i) => F(model, node + 16 + i * 4);
            var basis = new N.Matrix4x4(At(0), At(1), At(2), 0, At(4), At(5), At(6), 0,
                At(8), At(9), At(10), 0, 0, 0, 0, 1);
            if (!(MathF.Abs(basis.GetDeterminant() - 1) < .001f)) return null;
            joints.Add(new(basis, index == first.Node ? first : index == second.Node ? second : null));
            if (node == I(model, 0x78))
                return seen.Contains(first.Node) ? new CoasterLoopMarker(joints.ToArray(), first) : null;
            int parent = I(model, node + 4);
            if (parent >= bodies && parent < bodies + meshes * 160 && (parent - bodies) % 160 == 0)
                index = (parent - bodies) / 160;
            else if (parent >= helpers && parent < helpers + (total - meshes) * 88 && (parent - helpers) % 88 == 0)
                index = meshes + (parent - helpers) / 88;
            else return null;
        }
        return null;
    }

    // 004ddf01..aa. Eight intermediate bytes divide a key span into nine intervals.
    private static float Remap(float fraction, byte[] steps)
    {
        float at = fraction * 8.99999523f;
        int i = Math.Clamp((int)at, 0, 8);
        float a = i == 0 ? 0 : steps[i - 1] / 255f;
        float b = i == 8 ? 1 : steps[i] / 255f;
        return a + (b - a) * (at - i);
    }

    // 004e1240 uses the signed dot product. Flipping the second quaternion
    // for the shortest arc reverses King Tut's first two R1 intervals.
    // 004dc860/004e12a9..132c use a 4096-entry trigonometric table.
    private static float Sine(float angle)
    {
        int sample = (int)MathF.Round(angle * 651.8986206054688f) & 4095;
        return MathF.Sin(sample * (MathF.Tau / 4096));
    }

    private static N.Matrix4x4 Rotation(Track track, float turns)
    {
        var keys = track.Keys;
        float time = (turns - MathF.Floor(turns)) * keys[^1].Tick;
        int i = 0;
        while (i + 1 < keys.Length - 1 && time >= keys[i + 1].Tick) i++;
        var a = keys[i];
        var b = keys[i + 1];
        float f = (time - a.Tick) / (b.Tick - a.Tick);
        if (a.Ease != null) f = Remap(f, a.Ease);
        float theta = MathF.Acos(Math.Clamp(N.Quaternion.Dot(a.Rotation, b.Rotation), -1, 1));
        // Consecutive rotations in these clips differ by 90 or 270 degrees.
        // 004e0c30 divides by the squared quaternion norm. The common
        // denominator of the two weights therefore cancels.
        var q = a.Rotation * Sine((1 - f) * theta) + b.Rotation * Sine(f * theta);
        return N.Matrix4x4.CreateFromQuaternion(N.Quaternion.Normalize(q));
    }

    /// <summary>Inc 00470d40..0047106c. Factor for a loop support facing
    /// another loop support. The paired foot provides the horizontal chord
    /// even when the previous or next arc is itself a loop. The ordinary
    /// outer attachment has its own constant 1.7 and does not call this.</summary>
    public static float ReachFactor(float yawInRadians, float phaseR2InTurns, int deltaColumn, int deltaRow)
    {
        // 0046f689..6d4 stores the fractional yaw in turns. 00470e28
        // converts it back to radians before the two independent lookups.
        static double Lookup(double angle)
        {
            int index = (int)Math.Round((float)(angle * 651.8986206054688f)) & 4095;
            return (float)Math.Sin(index * (MathF.Tau / 4096d));
        }
        float turns = (float)((yawInRadians * (double)0.15915493667125702f) % 1);
        if (turns < 0) turns += 1;
        float radians = turns * MathF.Tau;
        double x = deltaColumn * 10d, z = deltaRow * 10d;
        float distance = (float)Math.Sqrt(x * x + z * z);
        float dx = distance == 0 ? 0 : (float)(x / distance);
        float dz = distance == 0 ? 1 : (float)(z / distance);
        double dot = Math.Clamp(dx * Lookup(radians) + dz * Lookup((double)radians + MathF.PI / 2), -1d, 1d);
        double alignment = dot * dot;
        float baseFactor = (float)((1 - alignment) * 1.25f + alignment * 2.1f);

        // 00470eea..f7e. F8 has a half-turn period. Both vertical
        // defaults give 2.1, a quarter turn uses the alignment alone.
        float phase = phaseR2InTurns - MathF.Floor(phaseR2InTurns);
        double weight = (1 + Lookup((phase % .5d) * 2 * MathF.Tau + MathF.PI / 2)) * .5;
        return (float)((1 - weight) * baseFactor + weight * 2.1f);
    }

    /// <summary>Native-space Y for Q = P + 2Y (0046f7f8), Z for both tangents (00470b33).</summary>
    public (N.Vector3 Guide, N.Vector3 Tangent) Sample(float yawInRadians, float phaseR2InTurns)
    {
        float r1 = yawInRadians * (1f / MathF.Tau);
        var basis = N.Matrix4x4.Identity;
        foreach (var joint in _chain)
        {
            if (joint.Motion is { } motion)
                basis *= Rotation(motion, ReferenceEquals(motion, _r1) ? r1 : phaseR2InTurns);
            basis *= joint.Rest;
        }
        return (N.Vector3.Normalize(new(basis.M21, basis.M22, basis.M23)),
            N.Vector3.Normalize(new(basis.M31, basis.M32, basis.M33)));
    }
}
