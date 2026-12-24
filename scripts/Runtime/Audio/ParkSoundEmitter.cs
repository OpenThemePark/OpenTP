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
    private sealed class Voice(int kind,int node,int id,int? slot,ParkSoundBank.Cue cue)
    {
        public readonly int Kind=kind, Node=node, Id=id;
        public readonly int? Slot=slot;
        public readonly ParkSoundBank.Cue Cue=cue;
        public ParkSoundBank.Group Group=cue.Groups[0];
        public int Value, Offset, SampleIndex;
        public double Delay;
        public AudioStreamGeneratorPlayback? Output;
        public Godot.Vector2[]? Chunk;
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
        if (kind is >=3 and <=9 && IsVisibleInTree() &&
            !_voices.Exists(v=>v.Slot==null && v.Kind==kind && v.Node==node && v.Id==id && !v.Ended))
            Add(kind,node,id,null);
    }

    // 008a31d0: match the control number stored in the event header.
    internal void SetParameter(int slot,int parameter,int value)
    {
        foreach (var v in _voices)
            if (v.Slot==slot && v.Cue.Parameter==parameter && !v.Ended) v.Value=(byte)value;
    }

    internal void ObjectCue(RseOpcode op,int kind,int node,int id,int slot)
    {
        if (op==RseOpcode.ADDOBJ)
        {
            if (kind is <3 or >9) return;
            // A slot may control several distinct layers (e.g. spins 206 + 207).
            // Restarting the same layer during its fade must not double it.
            foreach (var voice in _voices)
            {
                if (voice.Slot!=slot || voice.Kind!=kind || voice.Id!=id || voice.Node!=node || voice.Ended) continue;
                if (!voice.Fading) return;
                voice.Ended=true;
            }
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
        if (Bank.Lookup(kind,id) is not {} cue) return;
        if (!_anchored) AnchorToGeometry();
        var voice=new Voice(kind,node,id,slot,cue) { Direct=Cinematic };
        _voices.Add(voice);
        if (slot!=null && cue.Continuous)
            foreach (var group in cue.Groups)
                foreach (var sample in group.Samples) _=Bank.Decode(sample);
        SetProcess(true);
    }

    public override void _Ready() => SetProcess(_voices.Count!=0);

    private void SelectSample(Voice v)
    {
        if (v.Group.Pick(v.SampleIndex) is not {} sample) { v.Ended=true; return; }
        v.Pending=Bank.Decode(sample);
        v.Gain=sample.Gain;
        v.Offset=0;
        v.Player?.SetMeta("rse_sample",sample.Index);
        v.SampleIndex=sample.Index;
    }

    private static void Advance(Voice v)
    {
        v.Pending=null;
        if (v.Slot==null || v.Fading || v.Cue.Next(v.Group,v.Value) is not {} next)
        {
            v.Ended=true;
            return;
        }
        if (!ReferenceEquals(next,v.Group)) v.SampleIndex=0;
        v.Group=next;
        v.Delay=next.Delay()/1000.0;
    }

    // Queue adjacent engine segments into the same playback. A Finished callback
    // followed by Play on the next game frame leaves a hole at every boundary.
    private void Fill(Voice v, AudioStreamGeneratorPlayback output)
    {
        int available=output.GetFramesAvailable();
        var chunk=v.Chunk ??= new Godot.Vector2[512];
        while (available>=chunk.Length && !v.Ended)
        {
            if (v.Pending==null) SelectSample(v);
            if (v.Pending is not { IsCompleted:true } task) break;
            if (!task.IsCompletedSuccessfully || task.Result is not { Length: >=2 } pcm) { v.Ended=true; break; }
            int count=System.Math.Min(chunk.Length,pcm.Length/2-v.Offset);
            var frames=count==chunk.Length ? chunk : new Godot.Vector2[count];
            for (int j=0;j<count;j++)
            {
                float value=System.BitConverter.ToInt16(pcm,(v.Offset+j)*2)/32768f*v.Gain;
                frames[j]=new Godot.Vector2(value,value);
            }
            if (!output.PushBuffer(frames)) break;
            available-=count;
            v.Offset+=count;
            if (v.Offset==pcm.Length/2) Advance(v);
        }
    }

    // Bound the sum of positional effects before it reaches Master. A hard
    // limiter has unity gain below its ceiling, unlike normalising each ride.
    private static StringName SpatialBus()
    {
        const string name = "ParkSpatialEffects";
        if (AudioServer.GetBusIndex(name) < 0)
        {
            int index=AudioServer.BusCount;
            AudioServer.AddBus();
            AudioServer.SetBusName(index,name);
            AudioServer.SetBusSend(index,"Master");
            AudioServer.AddBusEffect(index,new AudioEffectHardLimiter { CeilingDb=-3f, PreGainDb=0f });
        }
        return name;
    }

    private void Start(Voice v, byte[] pcm)
    {
        bool continuous=v.Slot!=null && v.Cue.Continuous;
        AudioStream stream=continuous
            ? new AudioStreamGenerator { MixRate=22050, BufferLength=0.12f }
            : Bank.Stream(pcm,v.Slot!=null && v.Cue.Loop);
        Node player=v.Direct ? new AudioStreamPlayer { Stream=stream } :
            new AudioStreamPlayer3D { Stream=stream, Bus=SpatialBus(), UnitSize=UnitSize, MaxDistance=320+FootprintRadius, MaxDb=0 };
        v.Player=player;
        player.SetMeta("rse_sound",v.Id);
        player.SetMeta("rse_bank",v.Kind);
        player.SetMeta("rse_node",v.Node);
        player.SetMeta("rse_sample",v.SampleIndex);
        AddChild(player);
        void Finished()
        {
            if (v.Player!=player) return;
            player.QueueFree();
            v.Player=null;
            Advance(v);
        }
        if (player is AudioStreamPlayer direct)
        {
            direct.Finished+=Finished;
            direct.VolumeDb=Volume(v);
            direct.Play();
            if (continuous) v.Output=(AudioStreamGeneratorPlayback)direct.GetStreamPlayback();
        }
        else if (player is AudioStreamPlayer3D spatial)
        {
            spatial.Finished+=Finished;
            spatial.VolumeDb=Volume(v);
            spatial.Play();
            if (continuous) v.Output=(AudioStreamGeneratorPlayback)spatial.GetStreamPlayback();
        }
        if (!continuous) v.Pending=null;
    }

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
                v.Output=null;
                v.Pending=null;
                if(v.Ended || v.Fade<=0 || v.Slot==null || (!v.Cue.Loop && !v.Cue.Sequence)) _voices.RemoveAt(i);
                continue;
            }
            if (v.Delay>0 && (v.Delay-=delta)>0) continue;
            if (v.Fading && v.Player==null) { _voices.RemoveAt(i); continue; }
            if (v.Player==null)
            {
                if (v.Pending==null) SelectSample(v);
                if (v.Pending is not { IsCompleted:true } task) continue;
                if (!task.IsCompletedSuccessfully || task.Result is not { Length: >=2 } pcm) { v.Ended=true; continue; }
                Start(v,pcm);
            }
            if (v.Output is {} output) Fill(v,output);
            if(v.Player is AudioStreamPlayer flat) flat.VolumeDb=Volume(v);
            else if(v.Player is AudioStreamPlayer3D world) world.VolumeDb=Volume(v);
        }
        if(_voices.Count==0) SetProcess(false);
    }

    private static float Volume(Voice v) => -8+Mathf.LinearToDb(Mathf.Max(0.0001f,(v.Output==null ? v.Gain : 1f)*v.Fade*GameOptions.EffectsVolumePercent/100f));
}
