using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenTP;

// Parent space follows placement, camera changes and object removal. Until
// native spline anchors are available, world-space obstacles use their footprint.
internal sealed partial class ParkSoundEmitter : Node3D
{
    internal ParkSoundBank Bank { get; init; } = null!;
    internal bool Cinematic { get; set; }
    internal float FootprintRadius { get; set; }
    internal float UnitSize { get; set; } = 65;
    private sealed class Voice(int kind,int node,int id,int? slot)
    {
        public readonly int Kind=kind, Node=node, Id=id;
        public readonly int? Slot=slot;
        public Task<byte[]?>? Pending;
        public Node? Player;
        public bool Direct;
        public float Gain;
        public bool Ended, Fading;
        public float Fade=1;
    }
    private readonly List<Voice> _voices=new();

    internal void StopAll()
    {
        foreach (var voice in _voices) voice.Player?.QueueFree();
        _voices.Clear();
        SetProcess(false);
    }

    internal void OneShot(int kind,int node,int id)
    {
        if (kind is >=3 and <=9 && IsVisibleInTree()) Add(kind,node,id,null);
    }

    internal void ObjectCue(RseOpcode op,int kind,int node,int id,int slot)
    {
        if (op==RseOpcode.ADDOBJ)
        {
            if (kind is >=3 and <=9 && !_voices.Exists(v=>v.Slot==slot && v.Kind==kind && v.Id==id && v.Node==node && !v.Fading && !v.Ended))
                Add(kind,node,id,slot);
            return;
        }
        foreach(var v in _voices)
            if(v.Slot==slot)
            {
                if(op==RseOpcode.FADEOBJ) v.Fading=true;
                else v.Ended=true;
            }
    }

    // Some park objects bake their placement into the MD2 vertices and keep their
    // root at the origin: put their voices where the geometry is.
    private bool _anchored;
    private void AnchorToGeometry()
    {
        _anchored=true;
        if (GetParent() is not Node3D root || !root.GlobalPosition.IsZeroApprox() || !Position.IsZeroApprox()) return;
        Aabb? bounds=null;
        foreach (var node in root.FindChildren("*","MeshInstance3D",true,false))
            if (node is MeshInstance3D { Mesh: not null } mesh)
            {
                var box=mesh.GlobalTransform*mesh.GetAabb();
                bounds=bounds?.Merge(box) ?? box;
            }
        if (bounds is not {} area) return;
        GlobalPosition=area.GetCenter();
        FootprintRadius=new Godot.Vector2(area.Size.X,area.Size.Z).Length()*0.5f;
    }

    private void Add(int kind,int node,int id,int? slot)
    {
        if (!_anchored) AnchorToGeometry();
        _voices.Add(new Voice(kind,node,id,slot) { Direct=Cinematic });
        SetProcess(true);
    }

    public override void _Ready() => SetProcess(_voices.Count!=0);

    public override void _Process(double delta)
    {
        bool audible=IsVisibleInTree() && GameOptions.EffectsVolumePercent>0;
        for(int i=_voices.Count-1;i>=0;i--)
        {
            var v=_voices[i];
            if(v.Fading) v.Fade-= (float)delta/0.25f;
            if(v.Ended || v.Fade<=0 || !audible)
            {
                v.Player?.QueueFree();
                v.Player=null;
                if(v.Ended || v.Fade<=0 || v.Slot==null) _voices.RemoveAt(i);
                continue;
            }
            if(v.Player==null && v.Pending==null)
            {
                var sample=Bank.Select(v.Kind,v.Id);
                if(sample==null) { _voices.RemoveAt(i); continue; }
                v.Pending=Bank.Decode(sample);
                v.Gain=sample.Gain;
            }
            if(v.Pending is { IsCompletedSuccessfully:true } ready)
            {
                v.Pending=null;
                if(ready.Result is not {} pcm) { _voices.RemoveAt(i); continue; }
                var stream=Bank.Stream(v.Kind,v.Id,pcm,v.Slot!=null);
                Node player = v.Direct ? new AudioStreamPlayer { Stream=stream } :
                    new AudioStreamPlayer3D { Stream=stream, UnitSize=UnitSize, MaxDistance=320+FootprintRadius, MaxDb=0 };
                v.Player=player;
                player.SetMeta("rse_sound",v.Id);
                player.SetMeta("rse_bank",v.Kind);
                player.SetMeta("rse_node",v.Node);
                AddChild(player);
                void Finished() {
                    player.QueueFree();
                    v.Player=null;
                    if(v.Slot==null) v.Ended=true;
                }
                if (player is AudioStreamPlayer direct)
                {
                    direct.Finished+=Finished;
                    direct.VolumeDb=Volume(v);
                    direct.Play();
                }
                else if (player is AudioStreamPlayer3D spatial)
                {
                    spatial.Finished+=Finished;
                    spatial.VolumeDb=Volume(v);
                    spatial.Play();
                }
            }
            else if(v.Player is AudioStreamPlayer flat) flat.VolumeDb=Volume(v);
            else if(v.Player is AudioStreamPlayer3D world) world.VolumeDb=Volume(v);
        }
        if(_voices.Count==0) SetProcess(false);
    }

    private static float Volume(Voice v) => -8+Mathf.LinearToDb(Mathf.Max(0.0001f,v.Gain*v.Fade*GameOptions.EffectsVolumePercent/100f));
}
