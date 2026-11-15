using Godot;
using Vector3 = Godot.Vector3;
using OpenTP;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

/// <summary>CLI-only shipped RSE → native-service VM → TOUR → actual selected Godot model.
/// Controlled fixtures, not ordinary-level integration or native scheduling/engine parity.</summary>
public partial class FlyingRideScriptModelAcceptance : Node
{
    const string Repo = "/home/bazzite/Documents/repos/OpenTPI";
    const string Output = "/home/bazzite/Documents/repos/OpenTPI-rea-script-model-acceptance";
    const int AbsoluteClockFixture = 123456;
    static int assertions, continuationAssertions;
    static bool ContinueShipped => OS.GetCmdlineUserArgs().Contains("--flyingride-script-model-continuation");
    static string ArtifactPrefix => ContinueShipped ? "continuation-" : "";
    static void Require(bool value, string message)
    { assertions++; if (!value) throw new InvalidOperationException(message); }
    static int Read(FlyingRideIslandState image, int offset) => BinaryPrimitives.ReadInt32LittleEndian(image.Image.Slice(offset, 4));
    static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    static MethodInfo Helper(string name) => typeof(LevelLoader).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingMethodException("Acceptance-only loader seam missing: " + name);
    bool continuationCompleted;
    // Queried by the CLI runner in-process; never inferred from flags or report files.
    public bool IsContinuationCompleted() => continuationCompleted;
    public bool RunAcceptance()
    {
        continuationCompleted = false;
        if (!OS.GetCmdlineUserArgs().Contains("--flyingride-script-model-acceptance"))
        { GD.PrintErr("SCRIPT_MODEL_ACCEPTANCE_REFUSED: explicit CLI flag required"); return false; }
        assertions = continuationAssertions = 0;
        var results = new List<object>();
        try
        {
            TpiLoader.Init(Repo + "/OGData/Data");
            foreach (var fixture in new[] {
                (Theme: "science", Sha: "a0413f444d8e37c14db5e340618626c632dded517c0b7c5aaaad3f521fb60271", Word: 22),
                (Theme: "water", Sha: "5de4b7faf6252cca07c1a8f320b76b46021844d7c5fa9461c336bc98bda66573", Word: 12),
                (Theme: "arabian", Sha: "dd3e9c1a709ce397c87e809ec4eacde94072c371a95679e4201ae56d259339c7", Word: 37) })
                results.Add(RunTheme(fixture.Theme, fixture.Sha, fixture.Word));
            if (results.Count != 3 || assertions - continuationAssertions != 452 ||
                continuationAssertions != (ContinueShipped ? 102 : 0))
                throw new InvalidOperationException("All three themes and teardown must complete: 452 baseline checks plus exactly 102 requested continuation checks.");
            var report = new { ThemeCases = results.Count, ShippedConstructors = 6, AuxiliaryNativeServiceProbes = 6,
                ExplicitTeardownVmCalls = 6, Assertions = assertions, BaselineAssertions = assertions - continuationAssertions, ContinuationAssertions = continuationAssertions,
                AbsoluteClockFixture, PrecisionAdmission = "PC53 masked nearest (027f)", Results = results,
                Scope = ContinueShipped
                    ? "unchanged shipped TOUR12,1 / TOUR9,1 / TOUR14,0 / ENDSLICE; explicit domain attempt fails at unbound ResolveResource; no completed movement tick or mapped Godot transform"
                    : "unchanged shipped scripts stopped immediately after first TOUR1; no flight ticks, normal level activation, native engine or scheduler parity" };
            string json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Output + "/" + ArtifactPrefix + "script-model-report.json", json + "\n"); GD.Print(json);
            continuationCompleted = ContinueShipped;
            return true;
        }
        catch (Exception e) { GD.PrintErr("SCRIPT_MODEL_ACCEPTANCE_FAIL: " + e); return false; }
    }
    object RunTheme(string theme, string scriptSha, int constructorWord)
    {
        LevelLoader? loader = null; Node3D? template = null;
        Dictionary<string, ImageTexture>? textures = null;
        var trace = new List<string>(); FixtureHost? host = null;
        try
        {
            var fs = OpenTP.Common.GlobalNamespace.FileSystem;
            loader = new LevelLoader(); // not added to tree; never calls Load/Reload
            typeof(LevelLoader).GetField("_fs", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(loader, fs);
            Helper("PopulateCatalog").Invoke(loader, new object[] { theme });
            var entry = loader.ObjectCatalog.GetAll().Single(o => o.Id.Equals("rides/tourride", StringComparison.OrdinalIgnoreCase));
            string selected = entry.Metadata!.SupplementalMeshes[0];
            string wadBase = entry.WadPath[..^Path.GetExtension(entry.WadPath).Length];
            string meshPath = wadBase + "/" + selected;
            string scriptPath = wadBase + "/TourRide.RSE";
            byte[] meshBytes = fs.ReadAllBytes(meshPath), scriptBytes = fs.ReadAllBytes(scriptPath);
            Require(Hash(scriptBytes) == scriptSha, theme + " immutable shipped script SHA");
            var wad = new OpenTP.WadArchive(Repo + "/OGData/Data/" + entry.WadPath);
            byte[] Canonical(string name) { using var stream = wad.OpenFile(name); using var copy = new MemoryStream(); stream.CopyTo(copy); return copy.ToArray(); }
            Require(meshBytes.SequenceEqual(Canonical(selected)), "selected VFS mesh exactly matches original WAD");
            Require(scriptBytes.SequenceEqual(Canonical("TourRide.RSE")), "executed VFS RSE exactly matches original WAD");
            var parsed = new OpenTP.ModelFile(new MemoryStream(meshBytes));
            template = new Node3D { Name = "Retained_" + theme, ProcessMode = ProcessModeEnum.Disabled };
            textures = (Dictionary<string, ImageTexture>)Helper("LoadAllTexturesFromWad").Invoke(loader, new object[] { wadBase })!;
            object?[] args = { parsed, selected, textures, template, null };
            Require((bool)Helper("SpawnModel").Invoke(loader, args)!, "actual existing parser/spawner produces selected model");
            var mesh = template.GetChildren().OfType<MeshInstance3D>().Single();
            int surfaces = mesh.Mesh.GetSurfaceCount();
            int vertices = Enumerable.Range(0, surfaces).Sum(i => ((Vector3[])mesh.Mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex]).Length);
            Require(parsed.Meshes.Count > 0 && surfaces > 0 && vertices > 0, "actual Godot geometry");
            string fingerprint = Fingerprint(template);
            var table = new FlyingRideIslandTable();
            const uint seed = 0x12345678;
            var rng = new FlyingRideMapRandomState(seed);
            host = new FixtureHost(table, rng, template, this, trace);
            int clockReads = 0, genericDraws = 0;
            // Exactly the SAME state object as TOUR's sealed NextRandom service.
            var native = new RseNativeClockRandomCore(
                () => { clockReads++; trace.Add("absolute-clock-fixture:123456"); return AbsoluteClockFixture; },
                () => { uint before = rng.State; int value = rng.Next(); genericDraws++; trace.Add($"auxiliary-native-RAND:{before}:{rng.State}:{value}"); return value; });
            var a = Context(0x123456); var b = Context(0x123457);
            var machines = new List<RseMachine>(); var steps = new List<int>();
            uint expected = rng.State;
            foreach (var context in new[] { a, b })
            {
                // Explicit AUXILIARY program: shipped prefixes contain no RAND/timer.
                // This proves shared-state interleaving, not an invented shipped draw.
                int draw = FlyingRideRandomCore.Next(ref expected);
                var probe = new RseMachine(FixtureProgram(0x8000001c, 0x40000000, 0x7fff,
                    0x80000007, 0x40000001, 0x8000005f, 42, 0x80000060, 0x40000002, 0x80000034), nativeServices: native);
                probe.Advance(0);
                Require(!probe.IsRunning && probe.GetVar(0) == (int)((uint)draw >> 1) % 32768 && probe.GetVar(1) == AbsoluteClockFixture && probe.GetVar(2) == 42 && rng.State == expected,
                    "auxiliary real VM native RAND/absolute clock/deadline behavior");
                var machine = new RseMachine(new RseFile(new MemoryStream(scriptBytes)), new PrefixHost(trace),
                    new FlyingRideRseTourAdapter(context, table, host), native);
                machine.SetVar(10, 1); // explicit science startup variable, not a runtime writer claim
                int count = 0;
                while (context.ReadInt32(0x9c) == 0 && count++ < 100)
                {
                    Require(machine.IsRunning && machine.InstructionPointer < machine.Program.Instructions.Count, "script still executable before constructor");
                    var instruction = machine.Program.Instructions[machine.InstructionPointer];
                    AdmitPrefix(theme, machine, instruction, trace);
                    uint before = rng.State;
                    // Controlled per-instruction stepping; WAIT gets its declared 300ms elapsed input.
                    machine.Advance(machine.WaitRemainingMilliseconds > 0 ? 0.3 : 0, 1);
                    trace.Add($"shipped-step:context={context.ReadInt32(8)}:word={instruction.WordOffset}:opcode={instruction.Opcode}:rng={before}->{rng.State}:next={machine.InstructionPointer}");
                    if (instruction.Opcode == RseOpcode.TOUR)
                    {
                        Require(instruction.WordOffset == constructorWord, "first actual TOUR is expected original constructor word");
                        for (int i = 0; i < 5; i++) FlyingRideRandomCore.Next(ref expected);
                        Require(rng.State == expected, "each actual constructor consumes exactly five shared-map draws after auxiliary RAND");
                    }
                    else Require(rng.State == before, "shipped prefix does not consume random draws");
                }
                int owner = context.ReadInt32(0x9c);
                Require(owner == machines.Count + 1 && table[owner] != null && Read(table[owner]!, 0xc) == 1, "separate context gets real constructor owner and first slot");
                Require(table[owner]!.Position == new FlyingRideVector(3000, 6000, -9000), "actual ftol and constructor coordinates from marker fixture");
                Require(machine.Program.Instructions[machine.InstructionPointer - 1].WordOffset == constructorWord && machine.Program.Source.Words.SequenceEqual(new RseFile(new MemoryStream(scriptBytes)).Words), "stop directly after constructor without bytecode mutation");
                machines.Add(machine); steps.Add(count);
            }
            Require(a.ReadInt32(8) != b.ReadInt32(8) && !ReferenceEquals(table[1], table[2]) && host.Models.Count == 2, "two machines own distinct images and actual model nodes");
            machines[0].SetVar(0, 777); Require(machines[1].GetVar(0) == 0, "per-machine variables isolated");
            int[] shippedTour2 = machines[0].Program.Instructions.Where(i => i.Opcode == RseOpcode.TOUR && machines[0].Program.Source.Words[i.WordOffset + 1] == 2).Select(i => i.WordOffset).ToArray();
            Require(shippedTour2.Length == 0, "no shipped TOUR2 instruction exists; teardown must be separate, never fake a reachable path");
            object? continuation = null;
            if (ContinueShipped)
            {
                int startAssertions = assertions, startEvents = trace.Count;
                uint startRng = rng.State;
                var modelFingerprints = host.Models.ToDictionary(p => p.Key, p => Fingerprint(p.Value));
                foreach (var instruction in machines[0].Program.Instructions.Skip(machines[0].InstructionPointer).Take(25))
                    trace.Add($"STATIC-SOURCE-NOT-EXECUTION:{theme}:word={instruction.WordOffset}:opcode={instruction.Opcode}:raw=" + string.Join(",", machines[0].Program.Source.Words.Skip(instruction.WordOffset).Take(instruction.Operands.Length + 1).Select(w => $"{w:x8}")));
                foreach (var machine in machines)
                {
                    int owner = machine == machines[0] ? 1 : 2;
                    byte[] otherImage = table[3 - owner]!.Image.ToArray();
                    byte[] expectedControls = table[owner]!.Image.ToArray();
                    BinaryPrimitives.WriteInt32LittleEndian(expectedControls.AsSpan(0x44, 4), 1);
                    BinaryPrimitives.WriteInt32LittleEndian(expectedControls.AsSpan(0x38, 4), 0);
                    int eventsBefore = trace.Count;
                    foreach (var admission in new[] { (Offset: 3, Words: new uint[] { 12, 1 }), (Offset: 6, Words: new uint[] { 9, 1 }), (Offset: 9, Words: new uint[] { 14, 0 }), (Offset: 12, Words: Array.Empty<uint>()) })
                    {
                        var next = machine.Program.Instructions[machine.InstructionPointer];
                        Require(next.WordOffset == constructorWord + admission.Offset &&
                            next.Opcode == (admission.Offset == 12 ? RseOpcode.ENDSLICE : RseOpcode.TOUR) &&
                            next.Operands.Length == admission.Words.Length && machine.Program.Source.Words.Skip(next.WordOffset + 1).Take(next.Operands.Length).SequenceEqual(admission.Words),
                            "exact original subsequent TOUR/control/yield admission");
                        machine.Advance(0, 1);
                        trace.Add($"shipped-continuation:owner={owner}:word={next.WordOffset}:opcode={next.Opcode}:raw=" + string.Join(",", admission.Words));
                        Require(!machine.SliceBlocked || admission.Offset == 12, "only actual ENDSLICE yields");
                    }
                    Require(table[owner]!.Image.SequenceEqual(expectedControls), "only proven +44 and +38 control stores; no manual state transitions");
                    Require(trace.Count == eventsBefore + 4, "three commands and yield need no extra engine fixtures");
                    Require(table[3 - owner]!.Image.SequenceEqual(otherImage), "continuation preserves other owner's entire image");
                    Require(machine.Program.Instructions[machine.InstructionPointer].WordOffset == constructorWord + 13 &&
                        machine.Program.Instructions[machine.InstructionPointer].Opcode == RseOpcode.TEST,
                        "VM parked at exact next shipped TEST, not advanced beyond yield");
                    Require(machine.Program.Source.Words.SequenceEqual(new RseFile(new MemoryStream(scriptBytes)).Words), "continuation never changes original words");
                }
                Require(Read(table[1]!, 0x44) == 1 && Read(table[2]!, 0x44) == 1,
                    "unchanged shipped continuation must execute TOUR12,1 for both owners");
                Require(machines.All(m => m.SliceBlocked) && Read(table[1]!, 0x38) == 0 && Read(table[2]!, 0x38) == 0,
                    "shipped TOUR9,1 and TOUR14,0 must execute through the actual ENDSLICE before domain admission");
                // Deliberately controlled domain opportunity, NOT the full native scheduler.
                // No fabricated resource return and no manual transition/completion writes.
                byte[] imageA = table[1]!.Image.ToArray(), imageB = table[2]!.Image.ToArray();
                int[] ips = machines.Select(m => m.InstructionPointer).ToArray();
                string expectedBoundary = $"MISSING-NATIVE-BINDING:ResolveResource:type={a.ReadInt32(8)}:selector=10:00409db3->006b0cd0";
                bool refused = false;
                try { FlyingRideDomainCore.TickAll(table, host); }
                catch (NotSupportedException e) when (e.Message == expectedBoundary) { refused = true; }
                Require(refused, "domain must throw at exact first unbound resource service, never return success");
                Require(trace.Count(e => e.StartsWith("MISSING-NATIVE-BINDING:ResolveResource:")) == 1,
                    "actual DomainCore.TickAll must reach and fail closed at the first unbound native resource lookup");
                // 006b25f0 copies six current components to previous, halves slot component5,
                // THEN calls ResolveResource. Throwing is not a transactional rollback.
                byte[] expectedA = (byte[])imageA.Clone();
                Array.Copy(imageA, 0x60, expectedA, 0x78, 24);
                BinaryPrimitives.WriteInt32LittleEndian(expectedA.AsSpan(0x70, 4), BinaryPrimitives.ReadInt32LittleEndian(imageA.AsSpan(0x70, 4)) / 2);
                Require(table[1]!.Image.SequenceEqual(expectedA) && table[2]!.Image.SequenceEqual(imageB),
                    "only proven pre-boundary owner-A stores occur; owner B is not visited");
                Require(machines.Select(m => m.InstructionPointer).SequenceEqual(ips) && machines.All(m => m.SliceBlocked), "domain refusal does not resume VM");
                Require(host.Models.All(p => Fingerprint(p.Value) == modelFingerprints[p.Key]) && rng.State == startRng,
                    "no model transform, geometry, processing, handle or RNG changes at refused tick");
                Require(Read(table[1]!, 0xdc) == 1 && Read(table[2]!, 0xdc) == 1 && Read(table[1]!, 0x3c) == 1 && Read(table[2]!, 0x3c) == 1,
                    "no fabricated takeoff or consumed completion");
                continuation = new { InstructionsExecuted = 8, TourCommandsExecuted = 6, YieldWord = constructorWord + 12,
                    ParkedNextWord = constructorWord + 13, ParkedNextOpcode = "TEST (0x80000026)",
                    MissingBinding = expectedBoundary, DomainAttempts = 1, CompletedDomainTicks = 0,
                    GodotTransformMapping = "unknown; unchanged", Events = trace.Count - startEvents,
                    ImageABeforeSha256 = Hash(imageA), ImageAAfterSha256 = Hash(table[1]!.Image.ToArray()), ImageBSha256 = Hash(imageB) };
                continuationAssertions += assertions - startAssertions;
            }
            // Separate, labelled synthetic teardown VM; immutable shipped IPs stay stopped.
            void Teardown(FlyingRideTourScriptContext context)
            {
                var teardown = new RseMachine(FixtureProgram(0x80000035, 2, 0x80000034),
                    tourHost: new FlyingRideRseTourAdapter(context, table, host), nativeServices: native);
                teardown.Advance(0); Require(!teardown.IsRunning, "explicit teardown VM executes real TOUR2");
                trace.Add($"EXPLICIT-TEARDOWN-VM:not-shipped:owner={context.ReadInt32(0x9c)}");
            }
            Teardown(a);
            Require(table[1] == null && table[2] != null && host.Models.Count == 1 && host.Models.Values.All(GodotObject.IsInstanceValid), "free A clears table only after free while preserving B");
            Teardown(b);
            Require(host.Created == 2 && host.FreedModels.Count == 2 && host.FreedTails.Count == 2 && host.FreeImages == 2 && host.Models.Count == 0 && host.Tails.Count == 0 && Enumerable.Range(1,99).All(i => table[i] == null), "all actual models freed once; all registry slots clear");
            Require(genericDraws == 2 && clockReads == 6 && rng.State == expected, "two generic RAND plus ten constructor draws, no teardown RNG; six absolute clock callbacks");
            Require(Fingerprint(template) == fingerprint && Hash(fs.ReadAllBytes(meshPath)) == Hash(meshBytes) && Hash(fs.ReadAllBytes(scriptPath)) == scriptSha && Canonical("TourRide.RSE").SequenceEqual(scriptBytes), "retained template, selected mesh, original RSE unchanged after teardown");

            var result = new { Theme = theme, Catalog = entry.Id, SamId = entry.Metadata.Id, SelectedBy = "SupplementalMeshes[0]", Selected = selected,
                MeshPath = meshPath, MeshSha256 = Hash(meshBytes), MeshBytes = meshBytes.Length, ParsedMeshes = parsed.Meshes.Count, Surfaces = surfaces, Vertices = vertices,
                ScriptPath = scriptPath, ScriptSha256 = scriptSha, ScriptBytes = scriptBytes.Length, ConstructorWord = constructorWord, Steps = steps,
                ShippedRandomInstructionsExecuted = 0, ConstructorDraws = 10, AuxiliaryGenericVmDraws = genericDraws, TotalSharedDraws = 12, RngFinal = rng.State,
                ModelsCreated = host.Created, ModelsFreedOnce = host.FreedModels.Count, ImagesFreedBeforeTableClear = host.FreeImages, TemplateIntact = true, TableEmpty = true,
                ShippedTour2Count = shippedTour2.Length, Teardown = "separate explicit TOUR2 fixture VM, not shipped continuation", ClockReads = clockReads, Continuation = continuation };
            GD.Print("SCRIPT_MODEL_CASE " + JsonSerializer.Serialize(result));
            return result;
        }
        finally
        {
            File.WriteAllLines(Output + "/" + ArtifactPrefix + theme + "-events.log", trace);
            // Failure cleanup is NOT counted as successful reconstructed teardown.
            if (host != null) foreach (var node in host.Models.Values) if (GodotObject.IsInstanceValid(node)) node.Free();
            template?.Free(); loader?.Free();
            if (textures != null) foreach (var texture in textures.Values.Distinct()) texture.Dispose();
        }
    }
    static FlyingRideTourScriptContext Context(int serial)
    {
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(8, serial); context.WriteInt32(0xac, 73); context.WriteInt32(0xc8, 9001); return context;
    }
    static RseFile FixtureProgram(params uint[] words)
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RSSEQ")); writer.Write((byte)15); writer.Write((ushort)1);
        foreach (int value in new[] { 3, 16, 50, 0, 0, 0 }) writer.Write(value);
        writer.Write(new byte[16]); writer.Write(words.Length); foreach (uint word in words) writer.Write(word);
        stream.Position = 0; return new RseFile(stream);
    }
    static void AdmitPrefix(string theme, RseMachine machine, RseInstruction instruction, List<string> trace)
    {
        uint[] words = machine.Program.Source.Words.Skip(instruction.WordOffset + 1).Take(instruction.Operands.Length).ToArray();
        bool Is(params uint[] expected) => words.SequenceEqual(expected);
        switch (instruction.Opcode)
        {
            case RseOpcode.NAME: Require(Is(0x10000000), "exact NAME metadata admission"); break;
            case RseOpcode.SPAWNSOUND:
                Require(instruction.WordOffset == 2 && Is(0x10000012), "exact initial sound fixture");
                trace.Add("DECLARED-NO-EFFECT-FIXTURE:SPAWNSOUND:string18;current-VM-has-no-sound-handler"); break;
            case RseOpcode.ADDOBJ:
                Require(theme == "arabian" && ((instruction.WordOffset is 12 or 17 or 22 or 27 && Is(2, (uint)((instruction.WordOffset - 12) / 5 + 1), 11, 1)) || (instruction.WordOffset == 32 && Is(3, 0xffff, 207, 500))), "exact arabian ADDOBJ prefix fixture");
                trace.Add("DECLARED-NO-EFFECT-FIXTURE:ADDOBJ:" + string.Join(",", words) + ";current-VM-has-no-object-handler"); break;
            case RseOpcode.LOOPANIM:
                Require((theme == "science" && (Is(11,0) || Is(5,1))) || (theme != "science" && Is(5,0)), "exact initial animation loop fixture"); break;
            case RseOpcode.WAITANIM: Require(Is(0,0) || (theme == "science" && Is(5,0)), "exact animation idle fixture"); break;
            case RseOpcode.WAIT: Require(Is(300), "explicit 300ms VM elapsed WAIT fixture"); break;
            case RseOpcode.TEST: Require(theme == "science" && Is(0x4000000a), "science var10 explicit startup fixture"); break;
            case RseOpcode.BRANCH_Z: Require(theme == "science" && Is(0x20000007), "science startup gate branch"); break;
            case RseOpcode.TOUR: Require(Is(1,0), "only real constructor permitted before immediate controlled stop"); break;
            default: throw new NotSupportedException($"Unadmitted script boundary {theme}:word{instruction.WordOffset}:{instruction.Opcode}");
        }
    }
    sealed class PrefixHost(List<string> trace) : IRseRuntimeHost
    {
        public bool IsAnimationBusy { get { trace.Add("animation-idle-fixture:false"); return false; } }
        public void LoopAnimation(int animationId, int section, int channel)
        { Require(channel == -1 && ((animationId == 11 && section == 0) || (animationId == 5 && section is 0 or 1)), "declared unmapped animation loop fixture"); trace.Add($"animation-loop-fixture:{animationId}:{section}:{channel}"); }
        public void FlushAnimation(int animationId, int channel) => throw new NotSupportedException();
        public void TriggerAnimation(int animationId, int segment, int direction, int channel) => throw new NotSupportedException();
        public void EmitEvent(int eventType, int param, int value, bool extended) => throw new NotSupportedException();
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

    sealed class FixtureHost : FlyingRideProvenServicesEnvironment
    {
        readonly FlyingRideIslandTable table;
        readonly FlyingRideMapRandomState rng;
        readonly Node3D template;
        readonly Node parent;
        public FixtureHost(FlyingRideIslandTable table, FlyingRideMapRandomState rng, Node3D template, Node parent, List<string> events)
            : base(table, rng, FlyingRideNumericAdmission.MaskedExceptionsPrecision53)
            => (this.table, this.rng, this.template, this.parent, Events) = (table, rng, template, parent, events);
        public Dictionary<int, Node3D> Models { get; } = new();
        public HashSet<int> Tails { get; } = new();
        public HashSet<int> AllModels { get; } = new();
        public HashSet<int> AllTails { get; } = new();
        public HashSet<int> FreedModels { get; } = new();
        public HashSet<int> FreedTails { get; } = new();
        public List<string> Events { get; }
        public int Created, FreeImages;
        public override FlyingRideNavigationMap Map => new(-30000, 30000, -30000, 30000, 20, 20);
        public override int AtanScaledTruncated(int z, int x, uint scale) => throw Unsupported();
        public override int ResolveConstructionPart(int asset, int category, int ordinal)
        { Require(asset == 9001 && category == 0x800 && ordinal == 0x63, "construction selector fixture identity"); Events.Add("construction-marker-fixture:9001:800:63:42"); return 42; }
        public override FlyingRideTourPosition ReadConstructionPosition(int asset, int part)
        { Require(asset == 9001 && part == 42, "construction position fixture identity"); return new(10.9f, 20.5f, -30.9f); }
        public override int ReadConstructionAngle(int asset) { Require(asset == 9001, "construction angle fixture"); return 90; }
        public override FlyingRideIslandState AllocateIslandImage() => new(); // admitted zero malloc image
        public override int CreateResource(int serial, FlyingRideVector position)
        {
            Require(serial is >= 0x123456 and <= 0x123457, "context+08 serial fixture, never SAM ID");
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
        public override int ResolveResource(int type, int selector)
        {
            string boundary = $"MISSING-NATIVE-BINDING:ResolveResource:type={type}:selector={selector}:00409db3->006b0cd0";
            Events.Add(boundary);
            throw new NotSupportedException(boundary);
        }
        public override int AdjustResource(int handle, int resource, int amount) => throw Unsupported();
        public override int MoveResource(int handle, int x, int y, int z) => throw Unsupported();
        public override void AttachModelPart(int model, int attachment, int payload) => throw Unsupported();
        public override int CreateController(int type, int x, int y, int z, int flags) => throw Unsupported();
        public override void PlayModeSound(int x, int y, int z) => throw Unsupported();
    }
}
