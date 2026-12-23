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
    private readonly Dictionary<int, Dictionary<int,List<Sample>>> _maps = new();
    private readonly Dictionary<(string,int),Task<byte[]?>> _pcm = new();
    private readonly Dictionary<string,byte[]> _banks = new();
    private readonly Dictionary<(byte[],bool),AudioStreamWav> _streams = new();
    private static readonly SemaphoreSlim Workers = new(2);

    internal Sample? Select(int kind, int id)
    {
        if (!_maps.TryGetValue(kind, out var map))
        {
            _maps[kind] = map = new();
            try { ReadMap(kind, map); }
            catch (Exception e) { map.Clear(); GD.PushWarning($"Park audio {level}/{kind}: {e.Message}"); }
        }
        if (!map.TryGetValue(id, out var choices) || choices.Count == 0) return null;
        int roll = Random.Shared.Next(65535);
        return choices.Find(x => roll < x.Threshold) ?? choices[^1];
    }

    internal AudioStreamWav Stream(int kind, int id, byte[] pcm, bool persistent)
    {
        bool loop = persistent && _maps[kind][id].Count == 1;
        if (_streams.TryGetValue((pcm,loop),out var cached)) return cached;
        var stream = new AudioStreamWav { Format=AudioStreamWav.FormatEnum.Format16Bits, MixRate=22050, Data=pcm };
        if (loop)
        {
            stream.LoopEnd=pcm.Length/2;
            stream.LoopMode=AudioStreamWav.LoopModeEnum.Forward;
        }
        return _streams[(pcm,loop)]=stream;
    }

    private void ReadMap(int kind, Dictionary<int,List<Sample>> map)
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
            var samples=map[id]=new();
            for (int j=0;j<groups;j++,cursor+=42)
            {
                int n=At(cursor), links=At(cursor+4);
                if (n<0 || links<0 || data+16L*n+8L*links>r.BaseStream.Length) throw new InvalidDataException();
                r.BaseStream.Position=cursor+12;
                float gain=r.ReadByte()/100f;
                for (int k=0;k<n;k++,data+=16)
                {
                    int index=At(data), threshold=At(data+4), archive=At(data+12);
                    if (index<=0 || archive<=0 || archive>archives.Entries.Length) continue;
                    string stem=Path.GetFileName(archives.Entries[archive-1].ArchivePath.Replace('\\','/'));
                    samples.Add(new Sample($"{root}/{stem}HD.sdt",index,threshold,gain));
                }
                data+=8L*links;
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
