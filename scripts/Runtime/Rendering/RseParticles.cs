using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModelFile = OpenTP.ModelFile;

using Matrix = System.Numerics.Matrix4x4;

// Presentation only. RSE timing stays with the VM. Marker indices and
// directions follow 00499720, 0049a3d0 and 006acbd0.
internal sealed partial class RseParticles : Node3D
{
    private readonly Dictionary<int,Vector3> _directions=new();
    private readonly Dictionary<int,Vector3> _points = new();
    private readonly ParticleSprite.Stream _random = new();
    private readonly List<(ParticleSprite Fx,int Slot)> _active = new();
    internal int PivotIndex { get; private set; } = -1;
    private readonly Dictionary<int,Vector3> _offsets = new();
    internal void UpdatePivot(Transform3D pose)
    {
        foreach(var pair in _offsets) _points[pair.Key] = pose * pair.Value;
    }
    private readonly Dictionary<int,(int Parent,System.Numerics.Vector3 Offset)> _anchors = new();
    internal void UpdateAnchors(Matrix[] transforms)
    {
        foreach (var (node,anchor) in _anchors)
        {
            if ((uint)anchor.Parent >= transforms.Length) continue;
            var v = System.Numerics.Vector3.Transform(anchor.Offset,transforms[anchor.Parent]);
            _points[node] = new Vector3(v.X,v.Y,-v.Z);
        }
        foreach (var (fx,_) in _active)
        {
            int node = fx.GetMeta("rse_node").AsInt32();
            if (_anchors.ContainsKey(node)) fx.Position = _points[node];
        }
    }

    private bool _stopped;
    private int _serial;
    private bool _demolition;

    internal static void Demolish(Node3D scene,Vector3 position,int id,float radius)
    {
        if(id<=0 || !ParticleSprite.Valid(id)) return;
        var fx=new RseParticles { Name="Demolition",_demolition=true };
        scene.AddChild(fx);
        fx.GlobalPosition=position;
        fx._points[1]=Vector3.Zero;
        fx.Cue(2,1,id);
    }

    internal static RseParticles? Attach(Node3D owner, string resource, OpenTP.RseProgram program)
    {
        string key = resource.ToLowerInvariant();
        bool intro = key.Contains("/wintro/obstacles/camera");
        var cues = program.Instructions.Where(i =>
            i.Opcode is OpenTP.RseOpcode.EVENT or OpenTP.RseOpcode.EVENT_EXT or OpenTP.RseOpcode.ADDOBJ &&
            i.Operands.Length >= 3 && i.Operands[0].Value is 1 or 2).Select(i =>
            (Node:i.Operands[1].Value, Id:i.Operands[2].Value)).Distinct().ToArray();
        if (cues.Length == 0) return null;
        var fx = new RseParticles { Name = "RseParticles" };
        try
        {
            var fs = OpenTP.Common.GlobalNamespace.FileSystem;
            var bytes = fs.ReadAllBytes(resource + ".wad/" + Path.GetFileName(resource).ToLowerInvariant() + ".MD2");
            var model = new ModelFile(new MemoryStream(bytes));
            // The marker table is indexed relative to the first marker node.
            // Neither the exported names nor their suffixes are RSE ordinals.
            int markerTable=BitConverter.ToInt32(bytes,0x7c);
            int markerCount=BitConverter.ToUInt16(bytes,0x48);
            int firstMarker=BitConverter.ToUInt16(bytes,0x46);
            int meshCount=BitConverter.ToUInt16(bytes,0x44);
            int helperBase=BitConverter.ToInt32(bytes,0x74);
            var byOffset=model.HierarchyNodes.ToDictionary(h=>h.Offset);
            var requested=cues.Select(c=>c.Node).ToHashSet();
            for(int i=0;i<markerCount;i++)
            {
                int record=checked(markerTable+20*i);
                int node=BitConverter.ToInt32(bytes,record+4);
                if((BitConverter.ToUInt32(bytes,record)&0x100)==0 || !requested.Remove(node)) continue;
                int ordinal=firstMarker+i;
                int offset=ordinal<meshCount ? BitConverter.ToInt32(bytes,0x70)+ordinal*0xa0
                    : helperBase+(ordinal-meshCount)*0x58;
                if(!byOffset.TryGetValue((uint)offset,out var helper)) continue;
                bool reverse=(BitConverter.ToInt32(bytes,offset)&0x400)!=0;
                fx.SetMeta($"marker_{node}",ordinal);
                var transform=Matrix.Identity;
                int index=helper.Index;
                for(int depth=0;index>=0 && depth<model.HierarchyNodes.Count;depth++)
                {
                    var part=model.HierarchyNodes[index];
                    int p=checked((int)part.Offset+16);
                    float F(int n)=>BitConverter.ToSingle(bytes,p+4*n);
                    if(depth==0 && !intro && part.ParentIndex>=0 && model.HierarchyNodes[part.ParentIndex].IsRenderable)
                        fx._anchors[node]=(part.ParentIndex,new System.Numerics.Vector3(F(12),F(13),F(14)));
                    if(depth==0 && intro && node>=11)
                    {
                        fx.PivotIndex=part.ParentIndex;
                        fx._offsets[node]=new Vector3(F(12),F(13),-F(14));
                    }
                    transform*=new Matrix(F(0),F(1),F(2),F(3),F(4),F(5),F(6),F(7),
                        F(8),F(9),F(10),F(11),F(12),F(13),F(14),F(15));
                    index=part.ParentIndex;
                }
                var direction=new Vector3(transform.M31,transform.M32,-transform.M33);
                fx._directions[node]=reverse ? -direction : direction;
                var v=transform.Translation;
                if(float.IsFinite(v.LengthSquared())) fx._points[node]=new Vector3(v.X,v.Y,-v.Z);
            }
            if(fx._points.Count==0) throw new InvalidDataException("Missing particle helpers");
            fx.SetMeta("anchor_count",fx._points.Count);
            fx.SetMeta("requested_nodes",cues.Select(c=>c.Node).Distinct().Count());
            owner.AddChild(fx);
            return fx;
        }
        catch(Exception e)
        {
            GD.PushWarning($"RSE particles unavailable for {resource}: {e.Message}");
            fx.Free();
            return null;
        }
    }

    internal void Cue(int kind,int node,int id,int slot=-1)
    {
        if(_stopped || kind is not (1 or 2) || !_points.TryGetValue(node,out var origin) || !ParticleSprite.Valid(id)) return;
        if(slot>=0 && _active.Any(x=>x.Slot==slot && x.Fx.Emitting &&
            x.Fx.GetMeta("rse_node").AsInt32()==node && x.Fx.GetMeta("particle_id").AsInt32()==id)) return;
        var emitter=new ParticleSprite { Name=$"Fx_{id}_{node}_{++_serial}",Position=origin };
        emitter.SetMeta("rse_node",node);
        _active.Add((emitter,slot));
        emitter.Finished+=()=>{
            _active.RemoveAll(x=>x.Fx==emitter);
            emitter.QueueFree();
            if(_demolition && _active.Count==0) QueueFree();
        };
        AddChild(emitter);
        if(kind==2 && _directions.TryGetValue(node,out var local))
        {
            var axis=(GlobalBasis*local).Normalized();
            emitter.Direction=(Vector3I)(new Vector3(axis.X,axis.Y,-axis.Z)*1024);
        }
        // 0065bd10 takes velocity from the PLB. Only 0065b6e0 uses the marker axis.
        emitter.Configure(id,_random, useDefinitionVelocity: kind==1);
        SetMeta("cue_count",_serial);
    }

    internal void Stop(int slot=-1,bool fade=false)
    {
        for(int i=_active.Count-1;i>=0;i--)
        {
            var (fx,group)=_active[i];
            if(slot>=0 && group!=slot) continue;
            if(fade) { fx.Emitting=false; continue; }
            fx.QueueFree();
            _active.RemoveAt(i);
        }
    }

    internal void EndIntro() { _stopped=true; Stop(); }
}
