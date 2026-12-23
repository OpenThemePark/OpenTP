using Godot;
using System.Collections.Generic;
using System.IO;

// RSE_EVENT_Dispatch 0x006ad3c0, type 5 selects the primary cat_rides bank.
// The IDs below are the distinct type-5 values in wIntro/camera.RSE.
internal sealed class IntroEffects
{
    private readonly Dictionary<int,AudioStreamWav> _sounds = new();
    private readonly Node _parent;
    public IntroEffects(Node parent, OpenTP.BaseFileSystem fs)
    {
        _parent = parent;
        using var map = new BinaryReader(new MemoryStream(fs.ReadAllBytes("global/sound/cat_ridesSFX.map")));
        using var bank = new BinaryReader(new MemoryStream(fs.ReadAllBytes("global/sound/RideHD.sdt")));
        int At(BinaryReader r,long p) { r.BaseStream.Position=p; return r.ReadInt32(); }
        if (At(map,0)!=unchecked((int)0xe9612c00) || At(map,24)!=1) throw new InvalidDataException("Unexpected rides map");
        int count=At(map,28), files=At(bank,0);
        long cursor=52+20L*count;
        for(int i=0;i<count;i++)
        {
            int id=At(map,52+20*i), groups=At(map,56+20*i);
            int items=0, extras=0;
            for(int j=0;j<groups;j++,cursor+=42)
            {
                items+=At(map,cursor);
                extras+=At(map,cursor+4);
            }
            if (id is 224 or 242 or 245 or 250 or 252 or 253 or 254)
            {
                int index=At(map,cursor)-1;
                if (items!=1 || At(map,cursor+12)!=1 || index<0 || index>=files)
                    throw new InvalidDataException("Ambiguous intro sound");
                int offset=At(bank,4+4*index), header=At(bank,offset), length=At(bank,offset+4);
                bank.BaseStream.Position=offset+header;
                if(CameraIntro.Decode(bank.ReadBytes(length)) is {} clip) _sounds[id]=clip;
            }
            cursor+=16L*items+8L*extras;
        }
        if(cursor!=map.BaseStream.Length) throw new InvalidDataException("Incomplete rides map");
        GD.Print($"[CameraIntro] {_sounds.Count}/7 effects");
    }

    public void Play(int kind,int node,int sound)
    {
        if(kind!=5 || !_sounds.TryGetValue(sound,out var clip)) return;
        var player=new AudioStreamPlayer { Stream=clip, VolumeDb=-8 };
        _parent.AddChild(player);
        player.Finished+=player.QueueFree;
        player.Play();
        GD.Print($"[CameraIntro] effect {sound} node={node}");
    }
}
