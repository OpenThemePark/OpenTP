using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using PlbFile = OpenTP.PlbFile;
using TPCFile = OpenTP.TPCFile;

// Presentation state only. Positions and velocities are in 1/64 world units.
// See docs/formats/particle-assets.md for the native packet and fixture limits.
public partial class ParticleSprite : Node3D
{
    private sealed class Bank
    {
        public readonly PlbFile Library;
        public readonly byte[] Esp;
        public readonly Color[] Rects;
        public readonly float[] Ratios;
        public readonly ShaderMaterial Mix, Add;
        public Bank()
        {
            var fs=OpenTP.Common.GlobalNamespace.FileSystem;
            Library=new PlbFile(new MemoryStream(fs.ReadAllBytes("Particle/Tp2.plb")));
            const string path="esprites.wad/Generic/Particles/Spr_pa";
            Esp=fs.ReadAllBytes(path+".esp");
            var tpc=new TPCFile(new MemoryStream(fs.ReadAllBytes(path+".tpc")));
            if(Esp.Length<0x14e || !Esp.AsSpan().StartsWith("ESP_FILE2.00"u8))
                throw new InvalidDataException("Invalid particle sequence table");
            int count=tpc.Frames.Count;
            Rects=new Color[count+1];
            Ratios=new float[count+1];
            int cell=3;
            foreach(var frame in tpc.Frames) cell=Math.Max(cell,2+Math.Max(frame.Width,frame.Height));
            int side=cell*(int)Math.Ceiling(Math.Sqrt(count+1));
            using var atlas=Image.CreateEmpty(side,side,false,Image.Format.Rgba8);
            for(int i=0;i<=count;i++)
            {
                int x=i%(side/cell)*cell+1, y=i/(side/cell)*cell+1;
                int w=1,h=1;
                if(i==count) atlas.SetPixel(x,y,Colors.White); // packet image -1
                else
                {
                    w=tpc.Frames[i].Width;
                    h=tpc.Frames[i].Height;
                    if(w==0 || h==0) continue;
                    using var image=Image.CreateFromData(w,h,false,Image.Format.Rgba8,tpc.DecodeFrame(i));
                    atlas.BlitRect(image,new Rect2I(0,0,w,h),new Vector2I(x,y));
                }
                Rects[i]=new Color((x+.5f)/side,(y+.5f)/side,(w-1f)/side,(h-1f)/side);
                Ratios[i]=(float)w/h;
            }
            var texture=ImageTexture.CreateFromImage(atlas);
            ShaderMaterial Material(string blend)
            {
                var shader=new Shader { Code=@"shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_"+blend+@";
uniform sampler2D sprites : filter_linear, repeat_disable;
void vertex() {
    UV = INSTANCE_CUSTOM.xy + UV * INSTANCE_CUSTOM.zw;
    vec2 offset = (mat2(MODEL_MATRIX[0].xy, MODEL_MATRIX[1].xy) * VERTEX.xy);
    POSITION = PROJECTION_MATRIX * (MODELVIEW_MATRIX[3] + vec4(offset,0.0,0.0));
}
void fragment() {
    vec4 c = texture(sprites,UV) * COLOR;
    ALBEDO = OUTPUT_IS_SRGB ? c.rgb : mix(c.rgb/12.92,pow((c.rgb+0.055)/1.055,vec3(2.4)),step(vec3(0.04045),c.rgb));
    ALPHA = c.a;
}" };
                var mat=new ShaderMaterial { Shader=shader };
                mat.SetShaderParameter("sprites",texture);
                return mat;
            }
            Mix=Material("mix");
            Add=Material("add");
        }
    }

    private static Bank? _bank;
    private static readonly int[] Sin=BuildSine();
    private static int[] BuildSine()
    {
        var table=new int[512];
        for(int i=0;i<512;i++) table[i]=Math.Clamp((int)(256*Math.Sin(Math.PI*i/256)),-255,255);
        return table;
    }

    internal sealed class Stream
    {
        private int _seed=1;
        public int Next() => (_seed=unchecked(_seed*0x343fd+0x269ec3))>>16;
        public int Mod(int n,bool positive=false) => n==0 ? 0 : (Next() & (positive?32767:-1))%n;
    }

    private struct Slot
    {
        public Vector3 Origin;
        public Vector3I Position,Velocity;
        public int Life,Remaining,Key,Rotation,Frame,Size;
    }
    private readonly List<Slot> _slots=new();
    private Stream _rng=new();
    private PlbFile.Entry _entry=null!;
    private byte[] Data=>_entry.RawData;
    private int I(int p)=>BitConverter.ToInt32(Data,p);
    private int S(int p)=>BitConverter.ToInt16(Data,p);
    private int _timer,_delay,_first,_count,_spin;
    private bool _preview,_continuous,_useDefinitionVelocity,_linked;
    private Vector3I _motion,_velocity;
    private readonly List<ParticleSprite> _children=new();
    private Vector3 Center=>GlobalPosition+ToWorld(_motion);
    private static Vector3 ToWorld(Vector3I v)=>new Vector3(v.X,v.Y,-v.Z)/64f;
    private double _elapsed;
    private MultiMeshInstance3D _draw=null!;
    public bool Emitting { get; set; }
    public double SpeedScale { get; set; }=1;
    internal Action? Finished;
    internal static bool Valid(int id)=> (uint)id<(_bank??=new Bank()).Library.Entries.Count;

    // A standalone preview has no RSE marker. Use the ordinary spawn vector
    // stored in the definition, as in 0065bd10. The oracle uses 0065b6e0.
    public void Preview(int id) { _preview=true; Configure(id,new Stream(),useDefinitionVelocity:true); }
    public void PreviewDirectional(int id) { _preview=true; Configure(id,new Stream()); }
    internal void Configure(int id,Stream rng,bool useDefinitionVelocity=false)
    {
        _useDefinitionVelocity=useDefinitionVelocity;
        var bank=_bank??=new Bank();
        _entry=bank.Library.Entries[id];
        _rng=rng;
        _count=S(0x96);
        int sequence=0x10e+4*S(0x94);
        _first=_count==0 ? bank.Rects.Length-1 : BitConverter.ToUInt16(bank.Esp,sequence);
        if(_count>0 && (_count>bank.Esp[sequence+2] || _first+_count>=bank.Rects.Length))
            throw new InvalidDataException($"Invalid particle sequence for {id}");
        bool additive=(I(0x70)&0x2004)==0x2004;
        // A top-level draw node keeps particles already released in world space.
        _draw=new MultiMeshInstance3D { TopLevel=true, CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        _draw.Multimesh=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
            UseColors=true,UseCustomData=true,Mesh=new QuadMesh { Size=Vector2.One,Material=additive?bank.Add:bank.Mix },
            InstanceCount=Math.Max(I(0x60),Math.Max(1,(int)S(0x64)+Math.Max(Math.Max(Data[104],Data[105]),Math.Max(Data[106],Data[107])))),VisibleInstanceCount=0 };
        AddChild(_draw);
        _draw.GlobalTransform=Transform3D.Identity;
        SetMeta("particle_id",id);
        SetMeta("sequence_start",_first);
        SetMeta("frame_count",_count);
        SetMeta("additive",additive);
        Restart();
    }

    public void Restart()
    {
        foreach(var child in _children) child.QueueFree();
        _children.Clear();
        _slots.Clear();
        _motion=Vector3I.Zero;
        _velocity=new Vector3I(I(0x2c),I(0x30),I(0x34));
        if(_useDefinitionVelocity)
        {
            int jitter=S(0x12);
            _velocity+=new Vector3I(_rng.Mod(jitter),_rng.Mod(jitter),_rng.Mod(jitter));
        }
        _timer=I(0x20);
        _continuous=S(0x26)!=0;
        _delay=S(0x66);
        _spin=I(0x54);
        _elapsed=0;
        Emitting=true;
        for(int i=0;i<I(0x60);i++) Spawn();
        // Linked primary definitions, 0065b6e0 / 0065bd10.
        if(I(0xb4)>=0 && Data[0xba]==0) Child(I(0xb4),Center,S(0xb8)!=0);
        if(_draw!=null) DrawSlots();
    }

    // World lobby effects use the same fixed-step emitter as RSE, projected
    // onto the UI's X/Z plane. The caller owns the canvas and its sprite bank.
    internal void StartOverlay(PlbFile.Entry entry)
    {
        SetProcess(false);
        _entry=entry;
        _count=S(0x96);
        Restart();
    }

    internal bool AdvanceEmitter(double delta)
    {
        _elapsed+=delta;
        if(_elapsed<.033) return false;
        while(_elapsed>=.033) { _elapsed-=.033; Tick(); }
        return true;
    }

    internal bool OverlayFinished => Done;

    internal void DrawOverlay(CanvasItem canvas, Texture2D[] frames, float scale, float spriteScale)
    {
        foreach(var p in _slots)
        {
            var c=_entry.Palette[p.Key];
            var tex=frames[p.Frame];
            var center=p.Origin+ToWorld(p.Position);
            var extent=tex.GetSize()*(2*p.Size*spriteScale/(1024f*tex.GetHeight()));
            canvas.DrawSetTransform(new Vector2(center.X,-center.Z)*scale,p.Rotation*(Mathf.Tau/65536f));
            canvas.DrawTextureRect(tex,new Rect2(-extent/2,extent),false,new Color(c.R/255f,c.G/255f,c.B/255f,c.A/255f));
        }
    }

    private void Child(int id,Vector3 position,bool linked=false)
    {
        if(id==_entry.Index || !Valid(id)) return;
        var child=new ParticleSprite { TopLevel=true,_linked=linked };
        AddChild(child);
        child.GlobalPosition=position;
        child.Configure(id,_rng,useDefinitionVelocity:true);
        child.SetProcess(false);
        _children.Add(child);
    }

    // 00659e20, 0065b570 and 0065b5c0 distinguish signed and masked draws.
    private void Spawn()
    {
        int life=I(0x78);
        life+=_rng.Mod(life>>2);
        var p=new Slot { Origin=Center,Life=Math.Max(1,life),Remaining=life,
            Rotation=Data[0x6d]!=0 ? _rng.Next()&32767 : 0,
            Key=I(0x58)==0 ? 15 : _rng.Next()&15,Size=S(0x74) };
        int x=I(0x44),y=I(0x48),z=I(0x4c);
        if((x|y|z)!=0)
        {
            if(Data[0xc2]!=0)
                p.Position=new Vector3I(_rng.Mod(x),_rng.Mod(y,S(0xa0)!=0),_rng.Mod(z));
            else
            {
                int a=(_rng.Next()&4095)>>3;
                if(S(0xa8)==0) x=_rng.Mod(x,true);
                y=_rng.Mod(y,S(0xa0)!=0);
                if(S(0xa8)==0) z=_rng.Mod(z,true);
                p.Position=new Vector3I(Sin[(a+128)&511]*x>>8,y,-(Sin[a]*z>>8));
            }
            int angle=I(0xac)/8;
            int sin=Sin[angle&511],cos=Sin[(angle+128)&511];
            if(angle!=0) p.Position=new Vector3I((p.Position.X*cos-p.Position.Z*sin)>>8,p.Position.Y,
                (p.Position.X*sin+p.Position.Z*cos)>>8);
        }
        p.Position+=new Vector3I(Sin[(_spin/8)&511]*S(0xc4)>>8,0,Sin[(_spin/8+128)&511]*S(0xc4)>>8);
        int speed=I(0x5c);
        if(speed!=0)
        {
            int a=(_rng.Next()&4095)>>3, r=_rng.Mod(speed,true);
            p.Velocity=new Vector3I(Sin[(a+128)&511]*r>>8,_rng.Mod(speed),Sin[a]*r>>8);
        }
        else
        {
            int spread=S(0x50);
            p.Velocity=new Vector3I(_rng.Mod(spread),_rng.Mod(spread),_rng.Mod(spread));
            p.Velocity+=_useDefinitionVelocity ? new Vector3I(I(0x38),I(0x3c),I(0x40)) : Direction*I(0xb0)/1024;
        }
        if(Data[0x6c]!=0) p.Velocity+=_velocity;
        _slots.Add(p);
    }

    internal Vector3I Direction;
    // 006598b0 and 00659ce0, newest live slot first.
    private void Tick()
    {
        for(int i=_children.Count-1;i>=0;i--)
        {
            var child=_children[i];
            if(child._linked) child.GlobalPosition=Center;
            child.Tick();
            if(child.Done) { child.QueueFree(); _children.RemoveAt(i); }
        }
        if(Emitting && (_continuous || --_timer>=0))
        {
            // 0065a8d0 integrates the emitter before spawning its trail.
            if(!_linked)
            {
                _velocity-=_velocity*S(0x24)/1024;
                _velocity.Y-=S(0x28);
                _motion+=_velocity;
            }
            _spin=(_spin+I(0xc8))&4095;
            int phase=I(0x20)==0 ? 3 : Math.Min(3,4*_timer/I(0x20));
            int n=(sbyte)Data[0x6b-phase];
            if(_slots.Count<S(0x64))
            {
                if(n<0 && --_delay<1) { _delay=-n; Spawn(); }
                for(int i=0;i<n;i++) Spawn();
            }
        }
        else if(Emitting)
        {
            Emitting=false;
            if(S(0x10)>=0 && Data[0xbb]==0) Child(S(0x10),Center);
        }
        for(int i=_slots.Count-1;i>=0;i--)
        {
            var p=_slots[i];
            if(--p.Remaining<0)
            {
                if(I(0x98)>=0) Child(I(0x98),p.Origin+ToWorld(p.Position));
                _slots.RemoveAt(i);
                continue;
            }
            if(_timer<0 && Data[0xaa]!=0) p.Remaining=-1;
            int r=p.Remaining,d=p.Life;
            // 0065b21e..0065b2ec. No extra fade or smooth color interpolation.
            if(I(0x58)==0) p.Key=15*r/d;
            else if((I(0x58)&1)!=0) p.Key=_rng.Mod(16,true);
            p.Frame=_count<=1 ? 0 : _count-1-(_count-1)*Math.Max(0,r)/d;
            p.Size=S(0xa6)+(S(0x74)-S(0xa6))*r/d;
            p.Rotation=(p.Rotation+S(0xbe)+_rng.Mod(S(0xc6)-S(0xbe),true))&65535;
            p.Velocity+=new Vector3I(_rng.Mod(I(0x84)),_rng.Mod(I(0x88)),_rng.Mod(I(0x8c)));
            p.Velocity-=p.Velocity*I(0x7c)/1024;
            p.Velocity.Y-=I(0x80);
            if(r!=d-1) p.Position+=p.Velocity;
            _slots[i]=p;
        }
    }

    private bool Done=>!Emitting && _slots.Count==0 && _children.Count==0;

    private void DrawSlots()
    {
        foreach(var child in _children) child.DrawSlots();
        var bank=_bank!;
        var mesh=_draw.Multimesh;
        mesh.VisibleInstanceCount=_slots.Count;
        for(int i=0;i<_slots.Count;i++)
        {
            var p=_slots[_slots.Count-1-i];
            int frame=_first+p.Frame;
            var c=_entry.Palette[p.Key];
            var center=p.Origin+ToWorld(p.Position);
            float size=(ushort)(2*p.Size)/1024f;
            var basis=new Basis(Vector3.Back,p.Rotation*(Mathf.Tau/65536f))
                .ScaledLocal(new Vector3(size*bank.Ratios[frame],size,1));
            mesh.SetInstanceTransform(i,new Transform3D(basis,center));
            mesh.SetInstanceColor(i,new Color(c.R/255f,c.G/255f,c.B/255f,c.A/255f));
            mesh.SetInstanceCustomData(i,bank.Rects[frame]);
        }
    }

    public override void _Process(double delta)
    {
        if(_entry==null || SpeedScale==0 || !AdvanceEmitter(delta*SpeedScale)) return;
        DrawSlots();
        if(Done)
        {
            if(_preview) Restart();
            else { SetProcess(false); Finished?.Invoke(); }
        }
    }
}
