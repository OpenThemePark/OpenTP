using System.Text.Json;
using OpenTP;

if (args.Length != 1)
    throw new ArgumentException("Pass the path to the original Science Gates.wad as the only argument.");

using var wad = new WadArchive(args[0]);
var model = new ModelFile(new MemoryStream(wad.GetFile("Gates.MD2").GetData(), writable: false));
var expectedTargets = new Dictionary<int, string>
{
    [10] = "lock02",
    [11] = "lock01",
    [15] = "lock04",
    [17] = "lock03",
};

foreach (var (index, expectedName) in expectedTargets)
{
    if (index >= model.Meshes.Count || !string.Equals(model.Meshes[index].Name.TrimEnd('\0'), expectedName, StringComparison.OrdinalIgnoreCase))
        throw new InvalidDataException($"Science Gates source target {index} is not {expectedName}.");
}

var surfaceNames = new List<string>();
var surfaceIndexByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
var nextVertexBySurface = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
var sourceVertexMap = new Dictionary<(int Mesh, int Vertex), (string Surface, int SurfaceIndex, int SurfaceVertex)>();

// Mirror LevelLoader.MeshSpawning's source-mesh and material ordering to map
// each raw VertexOrder ID to the corresponding combined Godot ArrayMesh slot.
for (int meshIndex = 0; meshIndex < model.Meshes.Count; meshIndex++)
{
    var mesh = model.Meshes[meshIndex];
    if (mesh.Vertices.Length == 0 || mesh.Indices == null || mesh.Indices.Length == 0)
        continue;

    for (int vertexIndex = 0; vertexIndex < mesh.Vertices.Length; vertexIndex++)
    {
        int textureIndex = (int)mesh.Vertices[vertexIndex].TextureIndex;
        string name = mesh.Materials != null && textureIndex < mesh.Materials.Length
            ? mesh.Materials[textureIndex].Name?.TrimEnd('\0') ?? string.Empty
            : string.Empty;
        if (string.IsNullOrWhiteSpace(name) && mesh.Materials != null && textureIndex < mesh.Materials.Length)
            name = $"Tex{textureIndex}";

        if (!surfaceIndexByName.TryGetValue(name, out int surfaceIndex))
        {
            surfaceIndex = surfaceNames.Count;
            surfaceIndexByName[name] = surfaceIndex;
            surfaceNames.Add(name);
            nextVertexBySurface[name] = 0;
        }

        int surfaceVertex = nextVertexBySurface[name];
        nextVertexBySurface[name] = surfaceVertex + 1;
        if (expectedTargets.ContainsKey(meshIndex))
            sourceVertexMap[(meshIndex, vertexIndex)] = (name, surfaceIndex, surfaceVertex);
    }
}

var sidecars = new Dictionary<string, object>();
foreach (string sidecarName in new[] { "GatesM1.MD2", "GatesM2.MD2" })
{
    var sidecar = new ModelFile(new MemoryStream(wad.GetFile(sidecarName).GetData(), writable: false));
    var tracks = new List<object>();
    foreach (var track in sidecar.CompactAnimation?.VertexAnimationTracks ?? Array.Empty<ModelFile.CompactVertexAnimationTrack>())
    {
        int target = track.SourceTargetMeshIndex;
        if (!expectedTargets.ContainsKey(target))
            continue;

        var mesh = model.Meshes[target];
        var payloads = new List<object>();
        foreach (int payloadIndex in track.DeformingBlocks.SelectMany(block => block.VertexIndices).Distinct().Order())
        {
            var refs = new List<object>();
            for (int sourceVertex = 0; sourceVertex < mesh.VertexOrder.Length; sourceVertex++)
            {
                if (mesh.VertexOrder[sourceVertex] != payloadIndex || !sourceVertexMap.TryGetValue((target, sourceVertex), out var map))
                    continue;
                refs.Add(new { sourceVertex, surface = map.Surface, surfaceIndex = map.SurfaceIndex, surfaceVertex = map.SurfaceVertex });
            }
            payloads.Add(new { payloadIndex, refs });
        }

        tracks.Add(new
        {
            trackIndex = track.TrackIndex,
            targetMeshIndex = target,
            targetMeshName = mesh.Name.TrimEnd('\0'),
            flags = track.NativeFlags,
            blockCount = track.DeformingBlocks.Length,
            payloads
        });
    }
    sidecars[sidecarName] = tracks;
}

Console.WriteLine(JsonSerializer.Serialize(new { surfaceNames, sidecars }));
