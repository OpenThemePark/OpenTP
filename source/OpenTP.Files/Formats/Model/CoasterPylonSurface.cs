using N = System.Numerics;

namespace OpenTP;

/// <summary>Inc L, I and B clips contain additive vertex displacements and separate
/// marker tracks. Start each instance from the original mesh, including UV seams.</summary>
public sealed class CoasterPylonSurface
{
    private readonly CoasterPylonMotion _motion;
    private readonly List<Part> _parts = new();
    private readonly ModelFile.Mesh? _movingHead;
    private readonly N.Matrix4x4 _original;
    private readonly List<(ModelFile.Mesh Mesh, uint[] Indices, int Number)> _levels = new();
    private readonly ModelFile.Mesh? _movingBrace;
    private readonly N.Matrix4x4 _braceRest;
    public N.Vector3 Pivot { get; }

    private sealed record Part(ModelFile.Mesh Mesh, ModelFile.Vertex[] Initial, Channel? Lift, Channel? Incline, Channel? Bank);

    private sealed record Channel(ModelFile.CompactVertexAnimationTrack Track, int Duration)
    {
        public void Add(ModelFile.Mesh head, float phase)
        {
            float tick = Math.Clamp(phase, 0, 1) * Duration;
            for (int n = 0; n < Track.DeformingBlocks.Length; ++n)
            {
                var block = Track.DeformingBlocks[n];
                var values = Track.SampleDeformingBlockAtTime(n, Math.Clamp(tick, block.FrameTimes[0], block.FrameTimes[^1]));
                for (int i = 0; i < head.VertexOrder.Length; i++)
                {
                    int sample = Array.IndexOf(block.VertexIndices, head.VertexOrder[i]);
                    if (sample >= 0)
                        head.Vertices[i].Position += (Vector3)values[sample];
                }
            }
        }
    }

    private CoasterPylonSurface(ModelFile model, CoasterPylonMotion motion, ModelFile.Mesh? movingHead)
    {
        _motion = motion;
        _movingHead = movingHead;
        if (movingHead != null) _original = movingHead.TransformMatrix;
        foreach (var (index, number) in motion.LevelMeshes)
        {
            var mesh = model.Meshes[index];
            _levels.Add((mesh, mesh.Indices, number));
            if (motion.StackLift is { } lift && model.HierarchyNodes[lift.NodeIndex].VisibleMeshIndex == index)
            {
                _movingBrace = mesh;
                _braceRest = mesh.TransformMatrix;
            }
        }
        // The native one-tile base is centred at (5,0,5). Rectangle11 of
        // Sinbad's Voyage does not trigger ModelTransformComposer's recentering.
        Pivot = new N.Vector3(5, 0, 5) + ModelTransformComposer.FootprintRecentering(model.Meshes);
    }

    // World tp.exe 0042EBBF..0042EC34 copies the control filename. 00430780..0043085E
    // uses tagged nodes, irrespective of mesh names. The L clip of each of the 21
    // supplied support models addresses one visible body (including STANCHION and trunk).
    public static int WorldBody(ModelFile model, ModelFile lift)
    {
        if (lift.CompactAnimation?.VertexAnimationTracks is not [var track] ||
            track.NativeFlags is not (0x11000 or 0x1000) || track.DeformingBlocks.Length == 0) return -1;
        int node = track.SourceTargetMeshIndex & 0xffff;
        if (node >= model.HierarchyNodes.Count) return -1;
        int index = model.HierarchyNodes[node].VisibleMeshIndex;
        return index > 0 && index < model.Meshes.Count ? index : -1;
    }

    public static CoasterPylonSurface? Bind(ModelFile model, CoasterPylonMotion motion,
        ModelFile lift, ModelFile? incline, ModelFile? bank, bool world = false)
    {
        int mesh = world ? WorldBody(model, lift) : model.Meshes.FindIndex(m => m.Name.TrimEnd('\0').ToLowerInvariant() is
            "cc_pylon" or "lm_pylon" or "looppylonsection" or "cc_looppylon" or "pylon");
        if (mesh < 0 || motion.Height(1) <= motion.Height(0)) return null;
        Channel? Find(ModelFile? file, int target)
        {
            if (file?.CompactAnimation is not { DurationTicks: > 0 } clip) return null;
            foreach (var track in clip.VertexAnimationTracks)
            {
                int node = track.SourceTargetMeshIndex & 0xffff;
                if ((track.NativeFlags == 0x11000 || world && track.NativeFlags == 0x1000) && node < model.HierarchyNodes.Count &&
                    model.HierarchyNodes[node].VisibleMeshIndex == target && track.DeformingBlocks.Length > 0)
                    return new(track, clip.DurationTicks);
            }
            return null;
        }
        // King Tut translates the entire wheel (and its triangle child).
        // Its legs have different local axes and their own packed tracks.
        // On the other rides the translation belongs to an invisible marker.
        bool rigid = model.HierarchyNodes[motion.Lift.NodeIndex].VisibleMeshIndex == mesh;
        var result = new CoasterPylonSurface(model, motion, rigid ? model.Meshes[mesh] : null);
        for (int i = 0; i < model.Meshes.Count; i++)
        {
            var part = model.Meshes[i];
            if (part == result._movingBrace)
            {
                result._parts.Add(new(part, (ModelFile.Vertex[])part.Vertices.Clone(), null, Find(incline, i), Find(bank, i)));
                continue;
            }
            if (rigid ? part.Name.TrimEnd('\0').ToLowerInvariant() is not ("stack" or "stack01") : i != mesh)
                continue;
            if (Find(lift, i) is not { } l || part.VertexOrder.Length != part.Vertices.Length) return null;
            result._parts.Add(new(part, (ModelFile.Vertex[])part.Vertices.Clone(), l, Find(incline, i), Find(bank, i)));
        }
        return result._parts.Count > 0 ? result : null;
    }

    /// <summary>Changes only the scratch model supplied to Bind. Bake it before the next sample.</summary>
    public void Sample(float height, float pitch, float bank, float inclineMultiplier, float bankMultiplier,
        bool bottom = true, bool top = true)
    {
        // 00489670 and 0046ec57. Resolve the marker interval, not the SAM editor limits.
        float low = _motion.Height(0), high = _motion.Height(1);
        float loft = Math.Clamp((height - low) / (high - low), 0, 1);
        if (_movingHead != null)
        {
            var transform = _original;
            transform.Translation += _motion.Lift.Sample(loft * _motion.Lift.Times[^1]);
            _movingHead.TransformMatrix = transform;
        }
        // 00471b87..00471e52. 0x80000 no. 1 connects to the floor above.
        // King Tut alternates two legs, one for the base and one for higher floors.
        foreach (var (mesh, indices, number) in _levels)
        {
            bool visible = number switch { 1 => !top, 2 => top, 3 => !bottom, 4 => bottom, _ => true };
            mesh.Indices = visible ? indices : [];
        }
        if (_movingBrace != null && _motion.StackLift is { } brace)
        {
            var transform = _braceRest;
            transform.Translation += brace.Sample(loft * brace.Times[^1]);
            _movingBrace.TransformMatrix = transform;
        }
        foreach (var part in _parts)
        {
            Array.Copy(part.Initial, part.Mesh.Vertices, part.Initial.Length);
            part.Lift?.Add(part.Mesh, loft);
            // 0046f6d4..0046f700, 0046f2c6..0046f34d. Angles in turns, centre at 0.5.
            part.Incline?.Add(part.Mesh, .5f + pitch / MathF.Tau * inclineMultiplier);
            part.Bank?.Add(part.Mesh, .5f + bank / MathF.Tau * bankMultiplier);
        }
    }
}
