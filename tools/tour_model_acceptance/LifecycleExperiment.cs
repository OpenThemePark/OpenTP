using Godot;
using OpenTP.Simulation.FlyingRides;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.IO;

// Explicit acceptance fixtures, never registered with the live loader/VM/scheduler.
public static class LifecycleExperiment
{
    public static LifecycleReport Run(Node root, Node3D template)
    {
        var table = new FlyingRideIslandTable();
        const uint seed = 0x12345678;
        var random = new FlyingRideMapRandomState(seed);
        string library = OS.GetEnvironment("TOUR_ANGLE_LIBRARY");
        if (string.IsNullOrEmpty(library)) library = "/home/bazzite/Documents/repos/OpenTPI-rea-terrain-angle-integration/native/libopentpi_flyingride_angle.so";
        using var angle = FlyingRideAngleCore.Load(library);
        var host = new ModelLifecycleHost(table, random, angle, template, root);
        int probe = host.AtanScaledTruncated(1, 1, 0x0093f280);
        Acceptance.Require(probe > 0 && host.SqrtTruncated(81) == 9 && host.ReadSineTable(0) == 0, "real numeric provider probes");
        GD.Print($"NUMERIC native={library} sha256={Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(library))).ToLowerInvariant()} cw=037f atan(1,1,+652)={probe}");
        var a = Context(0x123456, 73, 9001);
        var b = Context(0x123457, 73, 9001);
        var operands = new ConstructorOperands();
        FlyingRideTourScriptCore.Execute(1, a, operands, table, host);
        uint expected = seed;
        for(int i = 0; i < 5; i++) FlyingRideRandomCore.Next(ref expected);
        Acceptance.Require(a.ReadInt32(0x9c) == 1 && table[1] != null && random.State == expected, "TOUR1 constructor consumes five shared-map draws");
        FlyingRideTourScriptCore.Execute(1, b, operands, table, host);
        Acceptance.Require(b.ReadInt32(0x9c) == 2 && !ReferenceEquals(table[1], table[2]), "two constructors allocate separate owner images");
        for(int n=0; n<25; n++) { host.Populate(1, table[1]!); host.Populate(2, table[2]!); }
        Acceptance.Require(host.Models.Count == 40 && host.Tails.Count == 40, "population reaches twenty slots per owner and full calls allocate nothing");
        int state1 = 0, state4 = 0;
        foreach(int owner in new[]{1,2}) for(int slot=0;slot<20;slot++)
        {
            int state = Read(table[owner]!, 0x5c + slot * 0xe4 + 0x80);
            if(state == 1) state1++; if(state == 4) state4++;
        }
        bool isolated = a.ReadInt32(8) == 0x123456 && b.ReadInt32(8) == 0x123457 && a.ReadInt32(0x9c) == 1 && b.ReadInt32(0x9c) == 2;
        FlyingRideTourScriptCore.Execute(2, a, operands, table, host);
        Acceptance.Require(table[1] == null && table[2] != null, "first TOUR2 clears only its own entry");
        bool survivor = host.Models.Count == 20 && host.Models.Values.All(GodotObject.IsInstanceValid);
        int releases = host.ReleaseCounts.Count;
        FlyingRideTourScriptCore.Execute(2, a, operands, table, host);
        bool stable = releases == host.ReleaseCounts.Count && host.FreeCount == 1;
        FlyingRideTourScriptCore.Execute(2, b, operands, table, host);
        // Explicit removal/recreation simulates adapter reuse, not LevelLoader.Reload.
        var c = Context(0x123458, 73, 9001);
        FlyingRideTourScriptCore.Execute(1, c, operands, table, host);
        Acceptance.Require(c.ReadInt32(0x9c) == 1, "first free owner registry index reused after teardown");
        FlyingRideTourScriptCore.Execute(2, c, operands, table, host);
        expected = seed;
        for(int i=0;i<205;i++) FlyingRideRandomCore.Next(ref expected);
        bool retained = GodotObject.IsInstanceValid(template) && template.GetChildCount() == 1
            && ((MeshInstance3D)template.GetChild(0)).Mesh.GetSurfaceCount() > 0;
        File.WriteAllLines("lifecycle-events.log", host.Events);
        return new LifecycleReport(host.Created, host.ReleaseCounts.Count, host.ReleaseCounts.Values.All(n=>n==1) && host.Models.Count==0,
            host.TailReleases, host.ResourceReleases, !host.AllModelHandles.Overlaps(host.AllTailHandles), host.FreeCount,
            Enumerable.Range(1,99).Count(i=>table[i]!=null), state1, state4, 205, expected==random.State, isolated, retained, survivor, stable);
    }
    private static FlyingRideTourScriptContext Context(int serial, int ownerSlot, int constructionAsset)
    {
        var context = new FlyingRideTourScriptContext(new byte[0xcc]);
        context.WriteInt32(8, serial); context.WriteInt32(0xac, ownerSlot); context.WriteInt32(0xc8, constructionAsset);
        return context;
    }
    public static int Read(FlyingRideIslandState image, int offset) => BinaryPrimitives.ReadInt32LittleEndian(image.Image.Slice(offset,4));
    private sealed class ConstructorOperands : IFlyingRideTourScriptOperands
    {
        public bool IsVariableOperand(int i) => false;
        public int ReadOperand(int i) { Acceptance.Require(i==0, "only constructor mode operand"); return 0; }
        public void WriteOperand(int i, int value) => throw new NotSupportedException("No variable-writing command admitted");
    }
}

internal sealed class ModelLifecycleHost : FlyingRideProvenServicesEnvironment
{
    readonly FlyingRideIslandTable table;
    readonly FlyingRideAngleCore angle;
    readonly Node3D template;
    readonly Node root;
    public Dictionary<int,Node3D> Models { get; } = new();
    public HashSet<int> Tails { get; } = new();
    public HashSet<int> AllModelHandles { get; } = new();
    public HashSet<int> AllTailHandles { get; } = new();
    public Dictionary<int,int> ReleaseCounts { get; } = new();
    public List<string> Events { get; } = new();
    public int Created, TailReleases, ResourceReleases, FreeCount;
    public ModelLifecycleHost(FlyingRideIslandTable table, FlyingRideMapRandomState rng, FlyingRideAngleCore angle, Node3D template, Node root)
        : base(table, rng, FlyingRideNumericAdmission.MaskedExceptionsPrecision64)
        => (this.table,this.angle,this.template,this.root)=(table,angle,template,root);
    public override FlyingRideNavigationMap Map => new(-30000,30000,-30000,30000,20,20); // admitted native-unit bounds
    public override int AtanScaledTruncated(int z,int x,uint scale) => angle.AtanScaledTruncated(z,x,scale,0x037f);
    public override int ResolveConstructionPart(int asset,int category,int ordinal)
    {
        Acceptance.Require(asset==9001 && category==0x800 && ordinal==0x63,"raw construction selector boundary");
        Events.Add($"construction-fixture:{asset}:{category:x}:{ordinal:x}"); return 42;
    }
    public override FlyingRideTourPosition ReadConstructionPosition(int asset,int part)
    { Acceptance.Require(asset==9001 && part==42,"construction marker fixture identity"); return new(10.9f,20.5f,-30.9f); }
    public override int ReadConstructionAngle(int asset)
    { Acceptance.Require(asset==9001,"construction angle fixture identity"); return 90; }
    public override FlyingRideIslandState AllocateIslandImage() => new(); // explicitly admitted zero-filled malloc image
    public override int CreateResource(int serial,FlyingRideVector position)
    {
        Acceptance.Require(serial is >= 0x123456 and <= 0x123458,"context+08 is serial fixture, never SAM/template ID");
        int handle=0x100000+AllTailHandles.Count+1;
        Tails.Add(handle); AllTailHandles.Add(handle); Events.Add($"resource-fixture:{handle}:serial={serial}:position={position}"); return handle;
    }
    public override int CreateModel(ushort ownerSlot)
    {
        Acceptance.Require(ownerSlot==73,"native owner-slot/type lookup replaced by explicit selected-template fixture");
        int handle=0x200000+(++Created);
        var clone=(Node3D)template.Duplicate(); clone.Name="AcceptanceVehicle"+Created;
        // No processing/VM on the retained template or clones; actual Node3D + MeshInstance3D instances only.
        root.AddChild(clone);
        var mesh=clone.GetChildren().OfType<MeshInstance3D>().Single();
        Acceptance.Require(GodotObject.IsInstanceValid(mesh) && mesh.Mesh.GetSurfaceCount()>0,"clone must contain actual loaded mesh surfaces");
        Models.Add(handle,clone); AllModelHandles.Add(handle); Events.Add($"model:{handle}:godot={clone.GetInstanceId()}:mesh={mesh.GetInstanceId()}"); return handle;
    }
    public override void ConfigureModel(int model,int a,int b,int c)
    { Acceptance.Require(Models.ContainsKey(model) && a==0 && b==0 && c==0,"allocation configure raw triple; no invented animation selector"); Events.Add($"configure-unmapped:{model}:{a}:{b}:{c}"); }
    public override int FindModelPart(int model,int category,int ordinal)
    { Acceptance.Require(Models.ContainsKey(model) && category==0x80 && ordinal==1,"native category/ordinal lookup remains explicit empty fixture"); Events.Add($"part-unmapped:{model}:{category:x}:{ordinal}:-1"); return -1; }
    public override void RemoveModelPart(int model,int part) => throw Unsupported("native part removal");
    public override void ReleaseModel(int handle)
    {
        Acceptance.Require(Models.Remove(handle,out var node),"no missing or duplicate model release");
        ReleaseCounts[handle]=ReleaseCounts.GetValueOrDefault(handle)+1;
        ulong id=node!.GetInstanceId(); node.Free();
        Acceptance.Require(!GodotObject.IsInstanceIdValid(id),"real Godot instance must be destroyed synchronously");
        Events.Add($"release-model:{handle}:godot={id}");
    }
    public override void ReleaseTail(int handle)
    { Acceptance.Require(Tails.Remove(handle),"tail released once through 00652cb0 boundary"); TailReleases++; Events.Add($"release-tail:{handle}"); }
    public override void ReleaseResource(int handle) { ResourceReleases++; throw Unsupported("+c4 resource release: no fixture allocated in this scenario"); }
    public override void FreeIslandImage(FlyingRideIslandState image)
    {
        int index=Enumerable.Range(1,99).Single(i=>ReferenceEquals(table[i],image));
        Acceptance.Require(LifecycleExperiment.Read(image,0xc)==0,"owner count zero before image free");
        for(int i=0;i<20;i++) Acceptance.Require(LifecycleExperiment.Read(image,0x5c+i*0xe4+0xc0)==0 && LifecycleExperiment.Read(image,0x5c+i*0xe4+0xe0)==0,"slot model and tail cleared before image free");
        FreeCount++; Events.Add($"free-image:{index}:registry-still-present=True");
    }
    static NotSupportedException Unsupported(string name) => new("Unadmitted engine service: "+name);
    public override int GetDistanceCost(int x,int z) => throw Unsupported("terrain cost");
    public override int ReadTerrainHeightTruncated(int x,int z) => throw Unsupported("terrain height");
    public override int ResolveResource(int type,int selector) => throw Unsupported("resource lookup");
    public override int AdjustResource(int handle,int resource,int amount) => throw Unsupported("resource adjustment");
    public override int MoveResource(int handle,int x,int y,int z) => throw Unsupported("movement");
    public override void AttachModelPart(int model,int attachment,int payload) => throw Unsupported("part attach");
    public override int CreateController(int type,int x,int y,int z,int flags) => throw Unsupported("controller");
    public override void PlayModeSound(int x,int y,int z) => throw Unsupported("sound");
}
