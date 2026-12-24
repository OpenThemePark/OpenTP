using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

// RSE_EVENT_Dispatch 0x006ad3c0. Secondary banks belong to the park.
// SFX entries address both the BANK archive and the SDT sample from one.
internal sealed class ParkSoundBank(OpenTP.BaseFileSystem fs, string level)
{
    internal sealed record Sample(string Path, int Index, int Threshold, float Gain);
    internal sealed record Link(int Target, byte Low, byte High);
    internal sealed record Group(int Weight, int MinimumMs, int MaximumMs)
    {
        internal readonly List<Sample> Samples = new();
        internal readonly List<Link> Links = new();

        internal Sample? Pick(int previous = -1)
        {
            if (Samples.Count == 0) return null;
            if (Samples.Count == 1) return Samples[0];
            // 008a3d28..008a3d97: inclusive thresholds, then skip the last
            // variant when continuing a sequence with at least three choices.
            int roll = Random.Shared.Next(65536);
            int index = Samples.FindIndex(x => roll <= x.Threshold);
            if (index < 0) index = Samples.Count-1;
            if (Samples.Count > 2 && Samples[index].Index == previous)
                index = (index+1) % Samples.Count;
            return Samples[index];
        }

        // Game.exe 008a3920: the upper endpoint is exclusive.
        internal int Delay() => Random.Shared.Next(Math.Min(MinimumMs, MaximumMs), Math.Max(MinimumMs, MaximumMs));
    }

    internal sealed record Cue(int Flags, int Parameter, Group[] Groups)
    {
        // 008a34e0, 008a7e80: a slot is a control handle, not a loop flag.
        internal bool Loop => (Flags & 8) != 0;
        internal bool Sequence => (Flags & 4) != 0 && !Loop;
        internal bool Continuous => Sequence && Array.TrueForAll(Groups, g =>
            (Groups.Length == 1 || g.Links.Count > 0) && g.MinimumMs == 0 && g.MaximumMs == 0);

        // 008a5c00..008a5d0b. Link bounds are inclusive. Weight belongs
        // to the destination group, independently of its sample thresholds.
        internal Group? Next(Group current, int value)
        {
            if (!Sequence) return null;
            if (current.Links.Count == 0) return Groups.Length == 1 ? current : null;
            int total = 0;
            foreach (var link in current.Links)
                if (value >= link.Low && value <= link.High) total += Groups[link.Target].Weight;
            if (total <= 0) return null;
            int roll = Random.Shared.Next(total);
            foreach (var link in current.Links)
                if (value >= link.Low && value <= link.High && (roll -= Groups[link.Target].Weight) <= 0)
                    return Groups[link.Target];
            return null;
        }
    }

    private readonly Dictionary<int, Dictionary<int,Cue>> _maps = new();
    private readonly Dictionary<(string,int),Task<byte[]?>> _pcm = new();
    private readonly Dictionary<string,byte[]> _banks = new();
    private readonly Dictionary<(byte[],bool),AudioStreamWav> _streams = new();
    private static readonly SemaphoreSlim Workers = new(2);

    internal Sample? Select(int kind, int id) => Lookup(kind,id)?.Groups[0].Pick();

    internal Cue? Lookup(int kind, int id)
    {
        if (!_maps.TryGetValue(kind, out var map))
        {
            _maps[kind] = map = new();
            try { ReadMap(kind, map); }
            catch (Exception e) { map.Clear(); GD.PushWarning($"Park audio {level}/{kind}: {e.Message}"); }
        }
        return map.TryGetValue(id, out var cue) && cue.Groups.Length != 0 ? cue : null;
    }

    internal AudioStreamWav Stream(int kind, int id, byte[] pcm, bool persistent)
    {
        var cue = _maps[kind][id];
        return Stream(pcm, persistent && cue.Groups.Length == 1 && cue.Groups[0].Samples.Count == 1);
    }

    internal AudioStreamWav Stream(byte[] pcm, bool loop)
    {
        if (_streams.TryGetValue((pcm,loop),out var cached)) return cached;
        var stream = new AudioStreamWav { Format=AudioStreamWav.FormatEnum.Format16Bits, MixRate=22050, Data=pcm };
        if (loop)
        {
            stream.LoopEnd=pcm.Length/2;
            stream.LoopMode=AudioStreamWav.LoopModeEnum.Forward;
        }
        return _streams[(pcm,loop)]=stream;
    }

    private void ReadMap(int kind, Dictionary<int,Cue> map)
    {
        string? cat = kind switch { 3 or 5 => "rides", 4 or 8 => "ambient", 6 => "kids", 7 => "staff", 9 => "ui",
            100 => "locallobbysfx", 101 => "globallobbysfx", _ => null }; // 100, 101: the lobby screen
        if (cat == null) return;
        string root = kind is 3 or 4 or 100 ? $"levels/{level}/Sound" : "global/sound";
        string prefix = $"{root}/cat_{cat}";
        if (!fs.FileExists(prefix+"SFX.map") || !fs.FileExists(prefix+"BANK.map")) return;
        using var bank = new MemoryStream(fs.ReadAllBytes(prefix+"BANK.map"));
        var archives = new OpenTP.SoundCatBankFile(bank);
        using var r = new BinaryReader(new MemoryStream(fs.ReadAllBytes(prefix+"SFX.map")));
        int At(long pos) { r.BaseStream.Position=pos; return r.ReadInt32(); }
        if (!archives.IsValid || At(0)!=unchecked((int)0xe9612c00) || At(24)!=1) return;
        int count=At(28);
        long cursor=52+20L*count;
        if (count<0 || cursor>r.BaseStream.Length) throw new InvalidDataException();
        for (int i=0;i<count;i++)
        {
            int id=At(52+20*i), groups=At(56+20*i);
            long data=cursor+42L*groups;
            if (groups<0 || data>r.BaseStream.Length) throw new InvalidDataException();
            int flags=At(52+20*i+16);
            var cue=map[id]=new Cue(flags & 0xffff, (flags >> 16) & 255, new Group[groups]);
            for (int j=0;j<groups;j++,cursor+=42)
            {
                int n=At(cursor), links=At(cursor+4);
                if (n<0 || links<0 || data+16L*n+8L*links>r.BaseStream.Length) throw new InvalidDataException();
                r.BaseStream.Position=cursor+12;
                float gain=r.ReadByte()/100f;
                r.BaseStream.Position=cursor+16;
                int low=r.ReadUInt16(), high=r.ReadUInt16();
                var group=cue.Groups[j]=new Group(At(cursor+30),low,high);
                for (int k=0;k<n;k++,data+=16)
                {
                    int index=At(data), threshold=At(data+4), archive=At(data+12);
                    if (index<=0 || archive<=0 || archive>archives.Entries.Length) continue;
                    string stem=Path.GetFileName(archives.Entries[archive-1].ArchivePath.Replace('\\','/'));
                    group.Samples.Add(new Sample($"{root}/{stem}HD.sdt",index,threshold,gain));
                }
                for (int k=0;k<links;k++,data+=8)
                {
                    int target=At(data)-1;
                    if ((uint)target >= groups) continue;
                    r.BaseStream.Position=data+6;
                    group.Links.Add(new Link(target,r.ReadByte(),r.ReadByte()));
                }
            }
            cursor=data;
        }
        if(cursor!=r.BaseStream.Length) throw new InvalidDataException("Incomplete SFX table");
    }

    internal Task<byte[]?> Decode(Sample sample)
    {
        var key=(sample.Path,sample.Index);
        if (_pcm.TryGetValue(key,out var task)) return task;
        try
        {
            if (!_banks.TryGetValue(sample.Path,out var data))
                _banks[sample.Path]=data=fs.ReadAllBytes(sample.Path);
            using var r=new BinaryReader(new MemoryStream(data));
            if (sample.Index>r.ReadInt32()) throw new InvalidDataException();
            r.BaseStream.Position=4L*sample.Index;
            int offset=r.ReadInt32();
            r.BaseStream.Position=offset;
            int header=r.ReadInt32(), length=r.ReadInt32();
            if (header<8 || length<=0 || (long)offset+header+length>data.Length) throw new InvalidDataException();
            r.BaseStream.Position=(long)offset+header;
            byte[] mp2=r.ReadBytes(length);
            // Sound type 2 (.wav entries, such as the bus engine) is already 22050 Hz 16-bit PCM.
            if (header>=28 && data[offset+27]==2 && BitConverter.ToUInt16(data,offset+24)==22050 && data[offset+26]==16)
                return _pcm[key]=Task.FromResult<byte[]?>(mp2);
            return _pcm[key]=Task.Run(async () => {
                await Workers.WaitAsync().ConfigureAwait(false);
                try { return CameraIntro.DecodePcm(mp2); }
                catch (Exception e) { GD.PushWarning($"Park audio decoder: {e.Message}"); return null; }
                finally { Workers.Release(); }
            });
        }
        catch (Exception e)
        {
            GD.PushWarning($"Park audio {key}: {e.Message}");
            return _pcm[key]=Task.FromResult<byte[]?>(null);
        }
    }
}
