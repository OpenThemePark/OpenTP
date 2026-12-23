using System.Buffers.Binary;
using System.IO;
using OpenTP;

namespace OpenTP.Files.Tests;

public sealed class CompactVertexAnimationNativeParityTests
{
    private static string Repo => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));

    [Fact]
    public void Water_ice_gate_track_exposes_its_native_deforming_vertex_count()
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/water/features/Gates.wad"));
        byte[] bytes = wad.GetFile("GatesM1.MD2").GetData();
        var baseModel = new OpenTP.ModelFile(new MemoryStream(wad.GetFile("Gates.MD2").GetData(), writable: false));
        Assert.Equal("ice gate", baseModel.Meshes[5].Name.TrimEnd('\0'));
        Assert.Equal(21u, baseModel.Meshes[5].VertexCount);

        uint animationOffset = ReadUInt32(bytes, 0x98);
        uint secondaryOffset = ReadUInt32(bytes, checked((int)animationOffset + 0x2c));
        int trackCount = checked((int)(animationOffset - secondaryOffset) / 0x40);
        var nativeVertexTracks = new List<(uint Payload, int VertexCount)>();
        for (int i = 0; i < trackCount; i++)
        {
            int trackOffset = checked((int)secondaryOffset + i * 0x40);
            uint flags = ReadUInt32(bytes, trackOffset + 4);
            uint targetMeshIndex = ReadUInt32(bytes, trackOffset + 0x14);
            if ((flags & 0x1000) == 0 || targetMeshIndex != 5)
                continue;

            uint payloadOffset = ReadUInt32(bytes, trackOffset + 0x28);
            uint nestedOffset = ReadUInt32(bytes, checked((int)payloadOffset + 0x0c));
            int nestedCount = ReadUInt16(bytes, checked((int)payloadOffset + 2));
            Assert.Equal(3, nestedCount);
            int deformingBlockOffset = checked((int)nestedOffset + 2 * 0x14);
            nativeVertexTracks.Add((payloadOffset, ReadUInt16(bytes, deformingBlockOffset + 2)));
        }

        var nativeTrack = Assert.Single(nativeVertexTracks);
        Assert.Equal(7, nativeTrack.VertexCount);

        var model = new OpenTP.ModelFile(new MemoryStream(bytes, writable: false));
        Assert.NotNull(model.CompactAnimation);
        var tracksProperty = model.CompactAnimation!.GetType().GetProperty("VertexAnimationTracks");
        Assert.NotNull(tracksProperty);
        var tracks = Assert.IsAssignableFrom<System.Collections.IEnumerable>(tracksProperty!.GetValue(model.CompactAnimation));
        var parsedTrack = Assert.Single(tracks.Cast<object>(), item => ReadInt(item, "SourceTargetMeshIndex") == 5);
        Assert.Equal(nativeTrack.VertexCount, ReadInt(parsedTrack, "DeformingVertexCount"));
    }

    [Fact]
    public void Science_gate_vertex_tracks_preserve_native_lock_targets_and_deforming_counts()
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/science/features/Gates.wad"));
        byte[] bytes = wad.GetFile("Gatesm1.MD2").GetData();
        var model = new OpenTP.ModelFile(new MemoryStream(bytes, writable: false));
        Assert.NotNull(model.CompactAnimation);

        var vertexTracks = model.CompactAnimation!.VertexAnimationTracks
            .OrderBy(track => track.SourceTargetMeshIndex)
            .ToArray();
        Assert.Equal(new[] { 10, 11, 15, 17 }, vertexTracks.Select(track => track.SourceTargetMeshIndex));
        Assert.All(vertexTracks, track => Assert.Equal(0x1000, track.NativeFlags));
        Assert.All(vertexTracks, track => Assert.Equal(16, track.DeformingVertexCount));
        Assert.All(vertexTracks, track => Assert.NotEmpty(track.DeformingBlocks));
    }

    [Fact]
    public void Water_ice_gate_preserves_native_source_vertex_order_for_animation_binding()
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/water/features/Gates.wad"));
        byte[] bytes = wad.GetFile("Gates.MD2").GetData();
        var model = new OpenTP.ModelFile(new MemoryStream(bytes, writable: false));
        var mesh = model.Meshes[5];

        var property = mesh.GetType().GetProperty("VertexOrder");
        Assert.NotNull(property);
        var actual = Assert.IsType<ushort[]>(property!.GetValue(mesh));
        var expected = Enumerable.Range(0, checked((int)mesh.VertexOrderLen))
            .Select(index => ReadUInt16(bytes, checked((int)mesh.VertexOrderOffset + index * sizeof(ushort))))
            .ToArray();
        Assert.Equal(expected, actual);
        Assert.Equal(30, actual.Length);
    }

    [Fact]
    public void Water_ice_gate_native_time_keys_choose_the_expected_interpolation_interval()
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/water/features/Gates.wad"));
        byte[] bytes = wad.GetFile("GatesM1.MD2").GetData();
        var model = new OpenTP.ModelFile(new MemoryStream(bytes, writable: false));
        var track = Assert.Single(model.CompactAnimation!.VertexAnimationTracks, item => item.SourceTargetMeshIndex == 5);
        var block = Assert.Single(track.DeformingBlocks);
        Assert.Equal((ushort)0, block.FrameTimes[0]);
        Assert.Equal((ushort)9, block.FrameTimes[1]);

        var halfway = track.SampleDeformingBlockAtTime(0, 4.5f);
        var exactNextKey = track.SampleDeformingBlockAtTime(0, 9f);
        var expectedHalfway = track.SampleDeformingBlock(0, 0, 0.5f);
        var expectedNextKey = track.SampleDeformingBlock(0, 0, 1f);
        for (int i = 0; i < halfway.Length; i++)
        {
            AssertVectorNear(expectedHalfway[i], halfway[i]);
            AssertVectorNear(expectedNextKey[i], exactNextKey[i]);
        }
    }

    [Fact]
    public void Water_ice_gate_first_vertex_interval_matches_native_FUN_004dcfd0()
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/water/features/Gates.wad"));
        byte[] bytes = wad.GetFile("GatesM1.MD2").GetData();
        var model = new OpenTP.ModelFile(new MemoryStream(bytes, writable: false));
        Assert.NotNull(model.CompactAnimation);

        var track = Assert.Single(model.CompactAnimation!.VertexAnimationTracks, item => item.SourceTargetMeshIndex == 5);
        var block = Assert.Single(track.DeformingBlocks);
        Assert.Equal(Enumerable.Range(0, 7).Select(value => (ushort)value), block.VertexIndices);
        var atFirstKey = track.SampleDeformingBlock(0, 0, 0f);
        var atNextKey = track.SampleDeformingBlock(0, 0, 1f);
        var nativeFirst = new[]
        {
            new System.Numerics.Vector3(-9.5161972f, 9.1956835f, -2.3979459f),
            new System.Numerics.Vector3(-7.0554428f, 9.2543793f, -2.0045326f),
            new System.Numerics.Vector3(-4.0371742f, 9.2152491f, -2.2699304f),
            new System.Numerics.Vector3(-1.5571958f, 9.2935104f, -1.4799818f),
            new System.Numerics.Vector3(2.2108335f, 9.2152491f, -3.1878946f),
            new System.Numerics.Vector3(6.2672324f, 9.2739449f, -0.8180485f),
            new System.Numerics.Vector3(9.3816242f, 9.2152491f, -2.6633437f),
        };
        var nativeNext = new[]
        {
            new System.Numerics.Vector3(-9.5161972f, 2.2499890f, -2.3979459f),
            new System.Numerics.Vector3(-7.0554428f, 2.7782531f, -2.0045326f),
            new System.Numerics.Vector3(-4.0371742f, 2.5239036f, -2.2699304f),
            new System.Numerics.Vector3(-1.5571958f, 3.1695597f, -1.4799818f),
            new System.Numerics.Vector3(2.2108335f, 2.4456422f, -3.1878946f),
            new System.Numerics.Vector3(6.2672324f, 3.0326023f, -0.8180485f),
            new System.Numerics.Vector3(9.3816242f, 2.4456422f, -2.6633437f),
        };
        Assert.Equal(7, atFirstKey.Length);
        Assert.Equal(7, atNextKey.Length);
        for (int i = 0; i < nativeFirst.Length; i++)
        {
            AssertVectorNear(nativeFirst[i], atFirstKey[i]);
            AssertVectorNear(nativeNext[i], atNextKey[i]);
        }
    }

    private static void AssertVectorNear(System.Numerics.Vector3 expected, System.Numerics.Vector3 actual)
    {
        Assert.InRange(MathF.Abs(expected.X - actual.X), 0f, 0.00002f);
        Assert.InRange(MathF.Abs(expected.Y - actual.Y), 0f, 0.00002f);
        Assert.InRange(MathF.Abs(expected.Z - actual.Z), 0f, 0.00002f);
    }

    private static int ReadInt(object instance, string propertyName)
    {
        var property = instance.GetType().GetProperty(propertyName);
        Assert.NotNull(property);
        return Assert.IsType<int>(property!.GetValue(instance));
    }

    private static uint ReadUInt32(byte[] bytes, int offset)
        => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, sizeof(uint)));

    private static ushort ReadUInt16(byte[] bytes, int offset)
        => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset, sizeof(ushort)));
}
