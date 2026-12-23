using Godot;
using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.IO;
public static class AcceptanceScenario
{
    public const string Repo = "/home/bazzite/Documents/repos/OpenTPI";
    public static void Run(Node root)
    {
        TpiLoader.Init(Repo + "/OGData/Data");
        var fs = OpenTP.Common.GlobalNamespace.FileSystem;
        var loader = new LevelLoader();
        typeof(LevelLoader).GetField("_fs", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(loader, fs);
        typeof(LevelLoader).GetMethod("PopulateCatalog", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(loader, new object[]{"science"});
        var entry = loader.ObjectCatalog.GetAll().Single(o => o.Metadata?.Id == 1170);
        string meshName = entry.Metadata!.SupplementalMeshes[0];
        Acceptance.Require(meshName.Equals("plane.MD2", StringComparison.OrdinalIgnoreCase), "SAM field must select plane.MD2");
        string wadBase = entry.WadPath[..^System.IO.Path.GetExtension(entry.WadPath).Length];
        string path = wadBase + "/" + meshName;
        var bytes = fs.ReadAllBytes(path);
        Acceptance.Require(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() == "da208db6390d70a705f1977c180c279c16e5db632d7129eab1dc23a28ac120d7", "selected supplemental asset SHA is pinned to observed shipped science plane");
        var shipped = new OpenTP.WadArchive(Repo + "/OGData/Data/levels/science/rides/tourride.wad");
        using (var canonical = shipped.OpenFile(meshName))
        {
            using var canonicalBytes = new MemoryStream(); canonical.CopyTo(canonicalBytes);
            Acceptance.Require(bytes.SequenceEqual(canonicalBytes.ToArray()), "VFS selected model must equal canonical WAD entry despite mounted mod root");
        }
        var model = new OpenTP.ModelFile(new MemoryStream(bytes));
        var template = new Node3D { Name = "RetainedSupplementalTemplate", ProcessMode = Node.ProcessModeEnum.Disabled };
        var textures = (Dictionary<string, ImageTexture>)typeof(LevelLoader).GetMethod("LoadAllTexturesFromWad", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(loader, new object[]{wadBase})!;
        object?[] args = {model, meshName, textures, template, null};
        bool spawned = (bool)typeof(LevelLoader).GetMethod("SpawnModel", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(loader, args)!;
        Acceptance.Require(spawned, "existing Godot loader SpawnModel must succeed");
        var instance = template.GetChildren().OfType<MeshInstance3D>().Single();
        int vertices = Enumerable.Range(0, instance.Mesh.GetSurfaceCount()).Sum(i => ((Vector3[])instance.Mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex]).Length);
        Acceptance.Require(vertices > 0, "selected SAM supplemental MD2 must have nonzero Godot mesh vertices");
        GD.Print($"ASSET catalog={entry.Id} source=1170 logical=1171 SAM=SupplementalMeshes[0].FileName selected={path} bytes={bytes.Length} sha256={Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()} meshes={model.Meshes.Count} vertices={vertices}");
        LifecycleChecks.Run(root, template);
        template.Free(); loader.Free();
        foreach(var texture in textures.Values.Distinct()) texture.Dispose();
    }
}
