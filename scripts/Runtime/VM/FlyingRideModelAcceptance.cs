using Godot;
using OpenTP.Simulation.FlyingRides;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

/// <summary>
/// Explicit CLI-only mixed engine acceptance. Not a gameplay adapter, scheduler,
/// native registry, animation selector mapping, or shipped-script execution.
/// See docs/decompile/flyingride-model-acceptance.md for every admission.
/// </summary>
public partial class FlyingRideModelAcceptance : Node
{
    const string Repo = "/home/bazzite/Documents/repos/OpenTPI";
    const string PlaneSha = "da208db6390d70a705f1977c180c279c16e5db632d7129eab1dc23a28ac120d7";
    static void Require(bool value, string message)
    { if (!value) throw new InvalidOperationException(message); }
    static int Read(FlyingRideIslandState image, int offset) => BinaryPrimitives.ReadInt32LittleEndian(image.Image.Slice(offset, 4));
    static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    static MethodInfo Helper(string name) => typeof(LevelLoader).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingMethodException("Acceptance-only loader seam missing: " + name);

    // No _Ready/_Process activation. The standalone GDScript test calls this explicitly.
    public bool RunAcceptance()
    {
        if (!OS.GetCmdlineUserArgs().Contains("--flyingride-model-acceptance"))
        { GD.PrintErr("MODEL_ACCEPTANCE_REFUSED: explicit CLI flag required"); return false; }
        LevelLoader? loader = null;
        Node3D? template = null;
        Dictionary<string, ImageTexture>? textures = null;
        try
        {
            TpiLoader.Init(Repo + "/OGData/Data");
            var fs = OpenTP.Common.GlobalNamespace.FileSystem;
            loader = new LevelLoader(); // never added to tree; no Load/Reload or level activation
            typeof(LevelLoader).GetField("_fs", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(loader, fs);
            Helper("PopulateCatalog").Invoke(loader, new object[] { "science" });
            var entry = loader.ObjectCatalog.GetAll().Single(o => o.Metadata?.Id == 1170);
            string selected = entry.Metadata!.SupplementalMeshes[0]; // source SAM field, NOT a new catalogue
            Require(selected.Equals("plane.MD2", StringComparison.OrdinalIgnoreCase), "science SAM supplemental[0] selects plane.MD2");
            string wadBase = entry.WadPath[..^Path.GetExtension(entry.WadPath).Length];
            string vfsPath = wadBase + "/" + selected;
            byte[] bytes = fs.ReadAllBytes(vfsPath);
            Require(Hash(bytes) == PlaneSha, "selected supplemental hash must match shipped science vehicle");
            var wad = new OpenTP.WadArchive(Repo + "/OGData/Data/levels/science/rides/tourride.wad");
            using (var canonical = wad.OpenFile(selected))
            using (var copy = new MemoryStream())
            { canonical.CopyTo(copy); Require(bytes.SequenceEqual(copy.ToArray()), "VFS override must not change the canonical selected mesh"); }
            var parsed = new OpenTP.ModelFile(new MemoryStream(bytes));
            template = new Node3D { Name = "AcceptanceRetainedPlane", ProcessMode = ProcessModeEnum.Disabled };
            textures = (Dictionary<string, ImageTexture>)Helper("LoadAllTexturesFromWad").Invoke(loader, new object[] { wadBase })!;
            object?[] args = { parsed, selected, textures, template, null };
            Require((bool)Helper("SpawnModel").Invoke(loader, args)!, "existing LevelLoader.SpawnModel must create geometry");
            var mesh = template.GetChildren().OfType<MeshInstance3D>().Single();
            int vertices = Enumerable.Range(0, mesh.Mesh.GetSurfaceCount()).Sum(i => ((Vector3[])mesh.Mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex]).Length);
            Require(parsed.Meshes.Count > 0 && vertices > 0, "real parsed MD2 and Godot surfaces required");
            string fingerprint = Fingerprint(template);
            GD.Print($"ASSET catalog={entry.Id} SAM=1170 supplementalLogical=1171 selectedBy=SupplementalMeshes[0] path={vfsPath} bytes={bytes.Length} sha256={Hash(bytes)} meshes={parsed.Meshes.Count} surfaces={mesh.Mesh.GetSurfaceCount()} vertices={vertices}");
            RunLifecycle(template, fingerprint);
            Require(Fingerprint(template) == fingerprint && Hash(fs.ReadAllBytes(vfsPath)) == PlaneSha, "retained template and VFS source remain unchanged");
            return true;
        }
        catch (Exception e) { GD.PrintErr("MODEL_ACCEPTANCE_FAIL: " + e); return false; }
        finally
        {
            template?.Free(); loader?.Free();
            if (textures != null) foreach (var texture in textures.Values.Distinct()) texture.Dispose();
        }
    }

    static string Fingerprint(Node3D template)
    {
        var mesh = template.GetChildren().OfType<MeshInstance3D>().Single();
        // Snapshot IDs, processing/transform/visibility/materials, plus actual vertex/index arrays.
        var pieces = new List<string> { template.GetInstanceId().ToString(), template.Transform.ToString(), template.ProcessMode.ToString(), template.GetChildCount().ToString(), mesh.GetInstanceId().ToString(), mesh.Transform.ToString(), mesh.Visible.ToString(), mesh.Mesh.GetRid().ToString() };
        for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
        {
            pieces.Add(mesh.GetSurfaceOverrideMaterial(i).GetInstanceId().ToString());
            var arrays = mesh.Mesh.SurfaceGetArrays(i);
            pieces.Add(string.Join(";", (Vector3[])arrays[(int)Mesh.ArrayType.Vertex]));
            pieces.Add(string.Join(",", (int[])arrays[(int)Mesh.ArrayType.Index]));
        }
        return Hash(System.Text.Encoding.UTF8.GetBytes(string.Join("|", pieces)));
    }

    void RunLifecycle(Node3D template, string fingerprint)
    {
        var table = new FlyingRideIslandTable();
        const uint seed = 0x12345678;
        var rng = new FlyingRideMapRandomState(seed);
        string library = OS.GetEnvironment("TOUR_ANGLE_LIBRARY");
        if (string.IsNullOrEmpty(library)) library = "/home/bazzite/Documents/repos/OpenTPI-rea-terrain-angle-integration/native/libopentpi_flyingride_angle.so";
        using var angle = FlyingRideAngleCore.Load(library);
        var host = new FixtureHost(table, rng, angle, template, this);
        Require(host.ReadSineTable(0) == 0 && host.SqrtTruncated(81) == 9 && host.TruncateConstructionCoordinate(-30.9f) == -30 && host.AtanScaledTruncated(1, 1, 0x0093f280) == 512, "actual shared RNG/numeric environment and native x87 provider");
        GD.Print($"NUMERIC cw=037f angleLibrary={library} sha256={Hash(File.ReadAllBytes(library))} atanProbe=512");
        var a = Context(0x123456); var b = Context(0x123457); var operands = new ModeOperand();
        void Execute(int command, FlyingRideTourScriptContext context) => Require(FlyingRideTourScriptCore.Execute(command, context, operands, table, host), "actual reconstructed TOUR command accepted");
        Execute(1, a);
        Require(a.ReadInt32(0x9c) == 1 && table[1]!.Position == new FlyingRideVector(3000, 6000, -9000), "constructor owner and real ftol coordinates");
        uint expected = seed;
        for (int i = 0; i < 5; i++) FlyingRideRandomCore.Next(ref expected);
        Require(rng.State == expected, "constructor must consume five actual shared-map RNG draws");
        Execute(1, b);
        Require(b.ReadInt32(0x9c) == 2 && !ReferenceEquals(table[1], table[2]), "second context owns separate image");
        for (int i = 0; i < 19; i++) foreach (int owner in new[] { 1, 2 })
            Require(FlyingRideLifecycleCore.AllocateSlot(table[owner]!, owner, -30000, 30000, -30000, 30000, host), "actual allocation fills next free slot");
        uint fullState = rng.State;
        foreach (int owner in new[] { 1, 2 })
        {
            Require(!FlyingRideLifecycleCore.AllocateSlot(table[owner]!, owner, -30000, 30000, -30000, 30000, host), "full table refuses allocation");
            Require(Read(table[owner]!, 0xc) == 20, "actual owner count twenty");
            for (int slot = 0; slot < 20; slot++)
            {
                int offset = 0x5c + slot * 0xe4;
                Require(Read(table[owner]!, offset + 0x80) == (slot == 0 ? 1 : 4), "states generated by constructor/allocation, not injected");
                Require(host.Models.ContainsKey(Read(table[owner]!, offset + 0xc0)) && host.Tails.Contains(Read(table[owner]!, offset + 0xe0)), "image stores distinct live model/resource handles");
            }
        }
        Require(rng.State == fullState && host.Created == 40, "full allocation makes no calls or random draws");
        Execute(2, a);
        Require(table[1] == null && table[2] != null && host.Models.Count == 20 && host.Models.Values.All(GodotObject.IsInstanceValid), "destroy first owner preserves second owner's real nodes");
        int releases = host.FreedModels.Count;
        Execute(2, a);
        Require(host.FreedModels.Count == releases && host.FreeImages == 1, "repeat DestroyIsland guarded by cleared registry; not direct cleanup idempotence");
        Execute(2, b);
        var c = Context(0x123458); Execute(1, c);
        Require(c.ReadInt32(0x9c) == 1, "destroy/create reuses first free registry index");
        Execute(2, c);
        expected = seed;
        for (int i = 0; i < 205; i++) FlyingRideRandomCore.Next(ref expected);
        Require(rng.State == expected && host.Created == 41 && host.FreedModels.Count == 41 && host.FreedTails.Count == 41 && host.Models.Count == 0 && host.Tails.Count == 0 && host.FreeImages == 3, "41 real models freed once, separate resources released, 205 shared draws");
        Require(host.AllModels.All(m => !host.AllTails.Contains(m)) && Enumerable.Range(1, 99).All(i => table[i] == null), "handle namespaces disjoint and registry empty");
        Require(a.ReadInt32(8) == 0x123456 && b.ReadInt32(8) == 0x123457 && a.ReadInt32(0x9c) == 1 && b.ReadInt32(0x9c) == 2, "context identities remain isolated");
        Require(Fingerprint(template) == fingerprint, "template immutable across all constructors/population/destruction");
        string directory = OS.GetEnvironment("FLYINGRIDE_ACCEPTANCE_OUTPUT");
        if (string.IsNullOrEmpty(directory)) directory = "/home/bazzite/Documents/repos/OpenTPI-rea-model-acceptance-next/packaged";
        Directory.CreateDirectory(directory);
        File.WriteAllLines(Path.Combine(directory, "model-lifecycle-events.log"), host.Events);
        var report = new { ModelsCreated = host.Created, ModelsFreedOnce = host.FreedModels.Count, ResourceTailsFreedOnce = host.FreedTails.Count, C4ResourceReleases = 0, ImagesFreedBeforeRegistryClear = host.FreeImages, SharedRngDraws = 205, RngFinalState = rng.State, TemplateUnchanged = true, RegistryEmpty = true, ContextsIsolated = true, SurvivorIntact = true, FullAllocationNoEffects = true, ConfigureUnmappedFixtureCalls = host.Created, PartEnumerationEmptyFixtureCalls = host.Created, Scope = "decoded TOUR1/TOUR2 constructor, AllocateSlot, real selected MD2 nodes; no script/tick/animation/native resource parity" };
        string json = JsonSerializer.Serialize(report);
        File.WriteAllText(Path.Combine(directory, "model-lifecycle-report.json"), json + "\n");
        GD.Print(json);
    }

    static FlyingRideTourScriptContext Context(int serial)
    {
        var result = new FlyingRideTourScriptContext(new byte[0xcc]);
        result.WriteInt32(8, serial); result.WriteInt32(0xac, 73); result.WriteInt32(0xc8, 9001);
        return result;
    }
    sealed class ModeOperand : IFlyingRideTourScriptOperands
    {
        public bool IsVariableOperand(int index) => false;
        public int ReadOperand(int index) { Require(index == 0, "only mode operand admitted"); return 0; }
        public void WriteOperand(int index, int value) => throw new NotSupportedException("No variable-writing command admitted");
    }

    sealed class FixtureHost : FlyingRideProvenServicesEnvironment
    {
        readonly FlyingRideIslandTable table;
        readonly FlyingRideMapRandomState rng;
        readonly FlyingRideAngleCore angle;
        readonly Node3D template;
        readonly Node parent;
        public FixtureHost(FlyingRideIslandTable table, FlyingRideMapRandomState rng, FlyingRideAngleCore angle, Node3D template, Node parent)
            : base(table, rng, FlyingRideNumericAdmission.MaskedExceptionsPrecision64)
            => (this.table, this.rng, this.angle, this.template, this.parent) = (table, rng, angle, template, parent);
        public Dictionary<int, Node3D> Models { get; } = new();
        public HashSet<int> Tails { get; } = new();
        public HashSet<int> AllModels { get; } = new();
        public HashSet<int> AllTails { get; } = new();
        public HashSet<int> FreedModels { get; } = new();
        public HashSet<int> FreedTails { get; } = new();
        public List<string> Events { get; } = new();
        public int Created, FreeImages;
        public override FlyingRideNavigationMap Map => new(-30000, 30000, -30000, 30000, 20, 20);
        public override int AtanScaledTruncated(int z, int x, uint scale) => angle.AtanScaledTruncated(z, x, scale, 0x037f);
        public override int ResolveConstructionPart(int asset, int category, int ordinal)
        { Require(asset == 9001 && category == 0x800 && ordinal == 0x63, "construction selector fixture identity"); Events.Add("construction-marker-fixture:9001:800:63:42"); return 42; }
        public override FlyingRideTourPosition ReadConstructionPosition(int asset, int part)
        { Require(asset == 9001 && part == 42, "construction position fixture identity"); return new(10.9f, 20.5f, -30.9f); }
        public override int ReadConstructionAngle(int asset) { Require(asset == 9001, "construction angle fixture"); return 90; }
        public override FlyingRideIslandState AllocateIslandImage() => new(); // admitted zero malloc image
        public override int CreateResource(int serial, FlyingRideVector position)
        {
            Require(serial is >= 0x123456 and <= 0x123458, "context+08 serial fixture, never SAM ID");
            int handle = 0x100000 + AllTails.Count + 1;
            Require(Tails.Add(handle) && AllTails.Add(handle), "resource unique");
            Events.Add($"resource-fixture:{handle}:serial={serial}:position={position}:rng={rng.State}"); return handle;
        }
        public override int CreateModel(ushort ownerSlot)
        {
            Require(ownerSlot == 73, "explicit owner-to-selected-template fixture");
            int handle = 0x200000 + ++Created;
            var clone = (Node3D)template.Duplicate(); clone.Name = "AcceptanceVehicle" + Created;
            parent.AddChild(clone);
            var mesh = clone.GetChildren().OfType<MeshInstance3D>().Single();
            Require(GodotObject.IsInstanceValid(mesh) && mesh.Mesh.GetSurfaceCount() > 0 && clone.GetInstanceId() != template.GetInstanceId(), "real independent Godot node clone");
            Require(mesh.Mesh.GetRid() == ((MeshInstance3D)template.GetChild(0)).Mesh.GetRid(), "shared immutable geometry; no animation buffers claimed");
            Models.Add(handle, clone); Require(AllModels.Add(handle), "model handle unique");
            Events.Add($"model:{handle}:godot={clone.GetInstanceId()}:mesh={mesh.GetInstanceId()}:rng={rng.State}"); return handle;
        }
        public override void ConfigureModel(int model, int a, int b, int c)
        { Require(Models.ContainsKey(model) && a == 0 && b == 0 && c == 0, "only initial raw configure admitted"); Events.Add($"configure-unmapped-fixture:{model}:{a}:{b}:{c}"); }
        public override int FindModelPart(int model, int category, int ordinal)
        { Require(Models.ContainsKey(model) && category == 0x80 && ordinal == 1, "only empty part-enumeration fixture admitted"); Events.Add($"part-empty-fixture:{model}:80:1:-1"); return -1; }
        public override void ReleaseModel(int handle)
        {
            Require(Models.Remove(handle, out var node) && FreedModels.Add(handle), "model free exactly once");
            ulong id = node!.GetInstanceId(); ulong meshId = node.GetChild(0).GetInstanceId(); node.Free();
            Require(!GodotObject.IsInstanceIdValid(id) && !GodotObject.IsInstanceIdValid(meshId), "Godot root and real mesh child destroyed");
            Events.Add($"release-model:{handle}:godot={id}:child={meshId}:invalid=True");
        }
        public override void ReleaseTail(int handle)
        { Require(Tails.Remove(handle) && FreedTails.Add(handle), "resource tail free exactly once through separate contract"); Events.Add($"release-tail-fixture:{handle}"); }
        public override void FreeIslandImage(FlyingRideIslandState image)
        {
            int owner = Enumerable.Range(1, 99).Single(i => ReferenceEquals(table[i], image));
            Require(Read(image, 0xc) == 0, "count zero before free");
            for (int slot = 0; slot < 20; slot++) Require(Read(image, 0x5c + slot * 0xe4 + 0xc0) == 0 && Read(image, 0x5c + slot * 0xe4 + 0xe0) == 0, "handles cleared before image free");
            FreeImages++; Events.Add($"free-image-fixture:{owner}:registry-still-present=True");
        }
        static NotSupportedException Unsupported() => new("Unadmitted engine boundary; ticks/parts/resources beyond creation are intentionally disconnected");
        public override void ReleaseResource(int handle) => throw Unsupported(); // +c4 never allocated
        public override void RemoveModelPart(int model, int part) => throw Unsupported();
        public override int GetDistanceCost(int x, int z) => throw Unsupported();
        public override int ReadTerrainHeightTruncated(int x, int z) => throw Unsupported();
        public override int ResolveResource(int type, int selector) => throw Unsupported();
        public override int AdjustResource(int handle, int resource, int amount) => throw Unsupported();
        public override int MoveResource(int handle, int x, int y, int z) => throw Unsupported();
        public override void AttachModelPart(int model, int attachment, int payload) => throw Unsupported();
        public override int CreateController(int type, int x, int y, int z, int flags) => throw Unsupported();
        public override void PlayModeSound(int x, int y, int z) => throw Unsupported();
    }
}
