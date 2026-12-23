using System.Collections;
using System.IO;
using System.Linq;
using OpenTP;

namespace OpenTP.Files.Tests;

public sealed class ModelFileGateVertexAnimationTests
{
    private static string Repo => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));

    [Fact]
    public void Water_gate_M1_preserves_the_native_ice_gate_vertex_track()
    {
        using var wad = new WadArchive(Path.Combine(Repo, "OGData/Data/levels/water/features/Gates.wad"));
        byte[] bytes = wad.GetFile("GatesM1.MD2").GetData();
        var model = new OpenTP.ModelFile(new MemoryStream(bytes, writable: false));

        Assert.NotNull(model.CompactAnimation);
        var tracksProperty = model.CompactAnimation!.GetType().GetProperty("VertexAnimationTracks");
        Assert.NotNull(tracksProperty);
        var tracks = Assert.IsAssignableFrom<IEnumerable>(tracksProperty!.GetValue(model.CompactAnimation));
        var track = Assert.Single(tracks.Cast<object>(), item => ReadInt(item, "SourceTargetMeshIndex") == 5);

        Assert.Equal(0x1000, ReadInt(track, "NativeFlags"));
        var payloadProperty = track.GetType().GetProperty("PayloadBytes");
        Assert.NotNull(payloadProperty);
        var payload = Assert.IsType<byte[]>(payloadProperty!.GetValue(track));
        Assert.Equal(52 + 3 * 20, payload.Length);
    }

    private static int ReadInt(object instance, string propertyName)
    {
        var property = instance.GetType().GetProperty(propertyName);
        Assert.NotNull(property);
        return Assert.IsType<int>(property!.GetValue(instance));
    }
}
