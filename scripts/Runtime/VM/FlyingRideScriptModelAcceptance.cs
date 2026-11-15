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
    bool registryBindingCompleted;
    public bool IsRegistryBindingCompleted() => registryBindingCompleted;
    static bool RegistryBinding => OS.GetCmdlineUserArgs().Contains("--flyingride-script-model-registry-binding");
    public bool RunAcceptance()
    {
        registryBindingCompleted = false;
        continuationCompleted = false;
        if (!OS.GetCmdlineUserArgs().Contains("--flyingride-script-model-acceptance"))
        { GD.PrintErr("SCRIPT_MODEL_ACCEPTANCE_REFUSED: explicit CLI flag required"); return false; }
        assertions = continuationAssertions = 0;
        var results = new List<object>();
        try
        {
            TpiLoader.Init(Repo + "/OGData/Data");
            if (RegistryBinding)
            {
                if (ContinueShipped) throw new InvalidOperationException("Registry binding is a separate versioned mode; do not combine with continuation.");
                return RunRegistryBinding();
            }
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
    // Version 1 intentionally admits a companion opportunity immediately after each
    // actual SPAWNSOUND, before TOUR. This is not an observed native schedule.
    bool RunRegistryBinding()
    {
        var results = new List<object>();
        foreach (var fixture in new[] {
            (Theme: "science", Main: "a0413f444d8e37c14db5e340618626c632dded517c0b7c5aaaad3f521fb60271", Child: "7d3698c0b86e397affe3833f78c5eb6c68764b78b2fb60cb2f53ff5620ec3925", Word: 22),
            (Theme: "water", Main: "5de4b7faf6252cca07c1a8f320b76b46021844d7c5fa9461c336bc98bda66573", Child: "b37e0547eca38318565b57ccf2f6f8052f395d1f25cc021db0de37ad6eb1ea73", Word: 12),
            (Theme: "arabian", Main: "dd3e9c1a709ce397c87e809ec4eacde94072c371a95679e4201ae56d259339c7", Child: "b37e0547eca38318565b57ccf2f6f8052f395d1f25cc021db0de37ad6eb1ea73", Word: 37) })
            results.Add(RunRegistryTheme(fixture.Theme, fixture.Main, fixture.Child, fixture.Word));
        Require(results.Count == 3, "all registry themes completed their bounded outcome checks");
        if (assertions != 294) throw new InvalidOperationException("Registry binding v1 must execute exactly 294 checks, including bounded failures and available teardown.");
        var report = new { ThemeCases = results.Count, RegistryBinding = true, Version = 1, Assertions = assertions,
            CompanionOpportunity = "explicit immediately after SPAWNSOUND, before TOUR; not native scheduling",
            Results = results, Scope = "science zero skips sound creation; water/arabian fail at real sound allocation before model creation; no rendered flight" };
        string json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Output + "/registry-script-model-report.json", json + "\n");
        GD.Print(json);
        registryBindingCompleted = true;
        return true;
    }

    object RunRegistryTheme(string theme, string mainSha, string childSha, int constructorWord)
    {
        var events = new List<string>();
        LevelLoader? loader = null; Node3D? template = null; RegistryHost? host = null;
        Dictionary<string, ImageTexture>? textures = null;
        try
        {
            var fs = OpenTP.Common.GlobalNamespace.FileSystem;
            loader = new LevelLoader();
            typeof(LevelLoader).GetField("_fs", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(loader, fs);
            Helper("PopulateCatalog").Invoke(loader, new object[] { theme });
            var entry = loader.ObjectCatalog.GetAll().Single(o => o.Id.Equals("rides/tourride", StringComparison.OrdinalIgnoreCase));
            string selected = entry.Metadata!.SupplementalMeshes[0];
            string wadBase = entry.WadPath[..^Path.GetExtension(entry.WadPath).Length];
            var wad = new WadArchive(Repo + "/OGData/Data/" + entry.WadPath);
            byte[] Canonical(string name) { using var s = wad.OpenFile(name); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
            byte[] main = Canonical("TourRide.RSE"), child = Canonical("EventMap.rse"), meshBytes = Canonical(selected);
            Require(Hash(main) == mainSha && Hash(child) == childSha, "both immutable shipped raw RSE hashes");
            Require(fs.ReadAllBytes(wadBase + "/TourRide.RSE").SequenceEqual(main) && fs.ReadAllBytes(wadBase + "/" + selected).SequenceEqual(meshBytes), "selected WAD and VFS bytes agree");
            var binding = new RegistryImage(wadBase.Replace('/', '\\'), main, child, events);
            // The injected open boundary, not the registry's path parser, owns the sandbox.
            foreach (string bad in new[] { "../EventMap.rse", "/EventMap.rse", "C:\\EventMap.rse", binding.Directory + "..\\EventMap.rse", binding.Directory + "other.rse", "other\\TourRide.RSE" })
            {
                bool rejected = false;
                try { binding.Open(bad); } catch (NotSupportedException) { rejected = true; }
                Require(rejected, "WAD namespace rejects traversal, absolute and nonallowlisted paths: " + bad);
            }
            template = new Node3D { Name = "RegistryRetained_" + theme, ProcessMode = ProcessModeEnum.Disabled };
            textures = (Dictionary<string, ImageTexture>)Helper("LoadAllTexturesFromWad").Invoke(loader, new object[] { wadBase })!;
            object?[] args = { new ModelFile(new MemoryStream(meshBytes)), selected, textures, template, null };
            Require((bool)Helper("SpawnModel").Invoke(loader, args)!, "actual selected Godot template spawned");
            string fingerprint = Fingerprint(template);
            var table = new FlyingRideIslandTable();
            var rng = new FlyingRideMapRandomState(0x12345678);
            host = new RegistryHost(table, rng, template, this, events, binding);
            var machines = new List<RseMachine>();
            var contexts = new List<FlyingRideTourScriptContext>();
            var serials = new List<uint>(); var children = new List<uint>();
            var boundaries = new List<string>(); var steps = new List<int>();
            for (int attempt = 0; attempt < 2; attempt++)
            {
                uint serial = binding.Registry.Load(binding.Directory + "TourRide.RSE");
                uint node = binding.R(RseNativeContextRegistry.Head);
                Require(serial == 1193046u + (uint)attempt * 2 && binding.R(node + 8) == serial, "actual interleaved main serial");
                serials.Add(serial);
                var context = Context((int)serial); contexts.Add(context);
                var machine = new RseMachine(new RseFile(new MemoryStream(main)), new PrefixHost(events), new FlyingRideRseTourAdapter(context, table, host));
                machine.SetVar(10, 1);
                int count = 0; bool blocked = false;
                while (context.ReadInt32(0x9c) == 0 && count++ < 100)
                {
                    Require(machine.IsRunning && machine.InstructionPointer < machine.Program.Instructions.Count, "registry prefix executable");
                    var instruction = machine.Program.Instructions[machine.InstructionPointer];
                    if (instruction.Opcode == RseOpcode.SPAWNSOUND)
                    {
                        Require(instruction.WordOffset == 2 && main.AsSpan(60, 8).SequenceEqual(new byte[] { 0x40, 0, 0, 0x80, 0x12, 0, 0, 0x10 }), "original raw SPAWNSOUND and byte-offset operand");
                        binding.W(node + 0x3c, 2); // Explicit native-handler PC admission, not scheduling.
                        uint childSerial = binding.Registry.SpawnSound(node);
                        uint childNode = binding.R(RseNativeContextRegistry.Head);
                        Require(childSerial == serial + 1 && binding.R(node + 0x14) == childSerial, "actual nested loader publishes child serial");
                        children.Add(childSerial);
                        Require(binding.Registry.Resolve(serial, 0) == 0 && binding.Registry.Resolve(serial, 10) == 0, "native zero-initialized companion before declared opportunity");
                        events.Add($"DECLARED-COMPANION-OPPORTUNITY:main={serial}:child={childSerial}:after-SPAWNSOUND-before-TOUR:not-native-scheduler");
                        int executed = binding.Registry.InitializeCompanionFirstSlice(childNode);
                        uint sound = theme == "science" ? 0u : 157u, selector = theme == "science" ? 0u : 31u;
                        Require(executed == (theme == "science" ? 1 : 12) && binding.Registry.Resolve(serial, 0) == sound && binding.Registry.Resolve(serial, 10) == selector, "actual shipped COPY/ENDSLICE initialization and Resolve");
                        events.Add($"companion-slice:main={serial}:instructions={executed}:slot0={sound}:slot10={selector}");
                    }
                    else AdmitPrefix(theme, machine, instruction, events);
                    events.Add($"registry-shipped-attempt:main={serial}:word={instruction.WordOffset}:opcode={instruction.Opcode}");
                    try { machine.Advance(machine.WaitRemainingMilliseconds > 0 ? 0.3 : 0, 1); }
                    catch (NotSupportedException e) when (e.Message == $"MISSING-NATIVE-BINDING:CreateResource:serial={serial}:sound=157:00657950")
                    {
                        Require(theme != "science" && instruction.Opcode == RseOpcode.TOUR && instruction.WordOffset == constructorWord, "first actual unsupported service is sound allocation, before model");
                        boundaries.Add(e.Message); blocked = true; break;
                    }
                }
                Require(count < 100 && Read(table[attempt + 1]!, 0x54) == (int)serial && context.ReadInt32(8) == (int)serial, "same loaded main serial reaches TOUR context+8 and owner+54 even on partial construction");
                Require(machine.Program.Source.Words.SequenceEqual(new RseFile(new MemoryStream(main)).Words), "original main words unchanged");
                Require(blocked == (theme != "science"), "only genuine zero sound can skip missing allocation");
                if (!blocked)
                {
                    Require(context.ReadInt32(0x9c) == attempt + 1 && Read(table[attempt + 1]!, 0x13c) == 0, "science constructor has real model and no fabricated sound tail");
                    machines.Add(machine);
                }
                steps.Add(count);
            }
            Require(serials.SequenceEqual(new uint[] { 1193046, 1193048 }) && children.SequenceEqual(new uint[] { 1193047, 1193049 }) && binding.R(RseNativeContextRegistry.Count) == 4, "main-child-main-child real allocation sequence");
            int commands = 0, attempts = 0, completed = 0;
            if (theme == "science")
            {
                foreach (var machine in machines)
                {
                    foreach (var admission in new[] { (Offset: 3, Words: new uint[] { 12, 1 }), (Offset: 6, Words: new uint[] { 9, 1 }), (Offset: 9, Words: new uint[] { 14, 0 }), (Offset: 12, Words: Array.Empty<uint>()) })
                    {
                        var i = machine.Program.Instructions[machine.InstructionPointer];
                        Require(i.WordOffset == constructorWord + admission.Offset && i.Opcode == (admission.Offset == 12 ? RseOpcode.ENDSLICE : RseOpcode.TOUR) && i.Operands.Length == admission.Words.Length && machine.Program.Source.Words.Skip(i.WordOffset + 1).Take(i.Operands.Length).SequenceEqual(admission.Words), "exact unchanged shipped control/yield sequence");
                        machine.Advance(0, 1); commands++;
                        events.Add($"registry-control:word={i.WordOffset}:opcode={i.Opcode}");
                    }
                    Require(machine.SliceBlocked && machine.Program.Instructions[machine.InstructionPointer].WordOffset == constructorWord + 13, "parked at next TEST without resumption");
                }
                var before = host.Models.ToDictionary(p => p.Key, p => Fingerprint(p.Value));
                uint rngBefore = rng.State;
                events.Add("DECLARED-DOMAIN-OPPORTUNITY:not-native-scheduler"); attempts++;
                FlyingRideDomainCore.TickAll(table, host); completed++;
                Require(rng.State == rngBefore && host.Models.All(p => Fingerprint(p.Value) == before[p.Key]), "stationary state1 tick changes no RNG or Godot transform");
                Require(Read(table[1]!, 0xdc) == 1 && Read(table[2]!, 0xdc) == 1 && Read(table[1]!, 0x3c) == 1 && Read(table[2]!, 0x3c) == 1, "no fabricated takeoff/completion");
                Require(events.Count(e => e.Contains(":selector=10:value=0")) == 2, "actual movement performs two proven registry lookups even with zero handles");
                foreach (var context in contexts)
                {
                    var teardown = new RseMachine(FixtureProgram(0x80000035, 2, 0x80000034), tourHost: new FlyingRideRseTourAdapter(context, table, host));
                    teardown.Advance(0);
                    Require(!teardown.IsRunning, "separate synthetic teardown VM completes");
                }
                Require(host.Created == 2 && host.FreedModels.Count == 2 && host.FreeImages == 2 && host.AllTails.Count == 0 && host.Models.Count == 0 && Enumerable.Range(1,99).All(i => table[i] == null), "science actual model/image lifecycle, no synthetic resource tails");
            }
            else
            {
                Require(host.Created == 0 && host.AllTails.Count == 0 && machines.Count == 0 && boundaries.Count == 2, "stop both original constructors before model, controls, domain and fake cleanup");
                Require(contexts.All(c => c.ReadInt32(0x9c) == 0) && table[1] != null && table[2] != null, "partial constructor allocations retained; no native rollback/teardown claim");
            }
            Require(Fingerprint(template) == fingerprint && Canonical("TourRide.RSE").SequenceEqual(main) && Canonical("EventMap.rse").SequenceEqual(child) && Canonical(selected).SequenceEqual(meshBytes), "all raw sources and retained template unchanged");
            return new { Theme = theme, MainSerials = serials, ChildSerials = children, MainSha256 = mainSha, CompanionSha256 = childSha,
                MeshSha256 = Hash(meshBytes), Steps = steps, ConstructorAttempts = 2, ConstructorsCompleted = machines.Count,
                ControlInstructionsExecuted = commands, DomainAttempts = attempts, CompletedDomainTicks = completed,
                ModelsCreated = host.Created, ModelsFreedOnce = host.FreedModels.Count, ImagesFreed = host.FreeImages,
                SyntheticTailHandles = host.AllTails.Count, PartialImagesAbandoned = theme == "science" ? 0 : 2,
                MissingBindings = boundaries, NativeRegistryTeardown = "not implemented; caller-owned passive image discarded after case",
                GodotTransformMapping = "unknown; never assigned", NativeScheduler = false };
        }
        finally
        {
            File.WriteAllLines(Output + "/registry-" + theme + "-events.log", events);
            if (host != null) foreach (var model in host.Models.Values) if (GodotObject.IsInstanceValid(model)) model.Free();
            template?.Free(); loader?.Free();
            if (textures != null) foreach (var texture in textures.Values.Distinct()) texture.Dispose();
        }
    }

    // Trusted passive memory, individually mapped bounded allocations; no sparse
    // zero fallback and no reads outside the explicitly seeded global cell block.
    sealed class RegistryImage
    {
        readonly byte[] heap = new byte[0x20000], globals = new byte[0x20];
        readonly List<(uint Start, uint Size)> allocations = new();
        readonly byte[] main, child; readonly List<string> events;
        uint next;
        public string Directory { get; }
        public RseNativeContextRegistry Registry { get; }
        public RegistryImage(string directory, byte[] main, byte[] child, List<string> events)
        {
            Directory = directory + "\\"; this.main = main; this.child = child; this.events = events;
            Registry = new RseNativeContextRegistry(ReadByte, WriteByte, Allocate, Open);
            W(RseNativeContextRegistry.Gate, 1); W(RseNativeContextRegistry.Counter, 0x123456);
            W(RseNativeContextRegistry.Count, 0); W(RseNativeContextRegistry.Head, 0);
        }
        int HeapIndex(uint a)
        {
            if (!allocations.Any(b => a >= b.Start && a - b.Start < b.Size)) throw new InvalidOperationException($"Unmapped passive image byte {a:x8}");
            return checked((int)(a - 0x100000));
        }
        byte ReadByte(uint a) => a >= 0xb8c5b0 && a < 0xb8c5d0 ? globals[a - 0xb8c5b0] : heap[HeapIndex(a)];
        void WriteByte(uint a, byte v) { if (a >= 0xb8c5b0 && a < 0xb8c5d0) globals[a - 0xb8c5b0] = v; else heap[HeapIndex(a)] = v; }
        public uint R(uint a) { uint v = 0; for (int i = 0; i < 4; i++) v |= (uint)ReadByte(a + (uint)i) << (i * 8); return v; }
        public void W(uint a, uint v) { for (int i = 0; i < 4; i++) WriteByte(a + (uint)i, (byte)(v >> (i * 8))); }
        uint Allocate(uint size)
        {
            if (size == 0 || size >= 0x10000 || size > heap.Length - next) throw new NotSupportedException("Bounded registry image allocation exhausted");
            uint a = 0x100000 + next; allocations.Add((a, size));
            Array.Fill(heap, (byte)0xa5, (int)next, (int)size); next += size;
            events.Add($"registry-allocate:{a:x8}:{size}"); return a;
        }
        public byte[]? Open(string path)
        {
            // Only original bytes of the two chosen entries can cross this boundary.
            // No Path normalization or host filesystem access is performed.
            if (path.Length == 0 || path[0] is '/' or '\\' || path.Contains(':') || path.Contains('/') ||
                path.Split('\\').Any(p => p is "" or "." or "..")) throw new NotSupportedException("Rejected WAD path");
            if (path.Equals(Directory + "TourRide.RSE", StringComparison.OrdinalIgnoreCase)) { events.Add("registry-open:" + path); return main; }
            if (path.Equals(Directory + "EventMap.rse", StringComparison.OrdinalIgnoreCase)) { events.Add("registry-open:" + path); return child; }
            throw new NotSupportedException("Nonallowlisted WAD path");
        }
    }

    sealed class RegistryHost(FlyingRideIslandTable table, FlyingRideMapRandomState rng, Node3D template, Node parent, List<string> events, RegistryImage binding)
        : FixtureHost(table, rng, template, parent, events)
    {
        public override int ResolveResource(int serial, int selector)
        {
            int value = unchecked((int)binding.Registry.Resolve(unchecked((uint)serial), selector));
            Events.Add($"registry-resolve:serial={serial}:selector={selector}:value={value}"); return value;
        }
        public override int CreateResource(int serial, FlyingRideVector position)
        {
            int sound = ResolveResource(serial, 0);
            Events.Add($"resource-create-request:serial={serial}:sound={sound}:position={position}");
            // 00657950's proven zero sound-ID guard skips backend construction.
            // This is a genuine registry result, not an unimplemented-service default.
            if (sound == 0) { Events.Add("native-zero-sound-skip:no-handle-allocated"); return 0; }
            string boundary = $"MISSING-NATIVE-BINDING:CreateResource:serial={serial}:sound={sound}:00657950";
            Events.Add(boundary); throw new NotSupportedException(boundary);
        }
        public override int AdjustResource(int handle, int resource, int amount)
        { string b = $"MISSING-NATIVE-BINDING:AdjustResource:handle={handle}:selector={resource}:amount={amount}:00652390"; Events.Add(b); throw new NotSupportedException(b); }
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

    class FixtureHost : FlyingRideProvenServicesEnvironment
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
