using System.Security.Cryptography;
using System.Text.Json;
using OpenTP.Simulation.Animation;

namespace OpenTP.Files.Tests;

internal static class NativeAnimationSectionConnectionFixture
{
    internal static void ReplayAll()
    {
        using var stream = new MemoryStream(Convert.FromBase64String(Fixture));
        using var gzip = new System.IO.Compression.GZipStream(stream,System.IO.Compression.CompressionMode.Decompress);
        using var document = JsonDocument.Parse(gzip);
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7",document.RootElement.GetProperty("sha256").GetString());
        var rows=document.RootElement.GetProperty("cases").EnumerateArray().ToArray();
        Assert.Equal(4,rows.Length);
        Assert.Equal(4,rows.Select(r=>r.GetProperty("name").GetString()).Distinct().Count());
        Assert.Equal(25,rows.Sum(r=>r.GetProperty("operations").GetArrayLength()));
        foreach(var row in rows) Replay(row);
    }

    private static void Replay(JsonElement row)
    {
        const uint address=0x2000000;
        byte[] bytes=new byte[0x10000];
        for(int i=0;i<bytes.Length;i++) bytes[i]=unchecked((byte)(i*37+row.GetProperty("fill").GetInt32()));
        var image=new NativeAnimationRequestImage(address,bytes);
        foreach(var cell in row.GetProperty("writes").EnumerateArray()) image.Write(address+cell[0].GetUInt32(),cell[1].GetUInt32());
        uint[] words=row.GetProperty("vm_words").EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
        var calls=new List<string>(); uint now=0;
        var host=new FixtureHost(image,calls);
        var machines=Enumerable.Range(0,2).Select(_=>new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true))).ToArray();
        JsonElement current=default;
        uint Read(uint p)=>p switch { 0xa327c0=>address,0xa327c4=>address+0x5000,_=>image.Read(p) };
        uint Clock() {
            calls.Add($"clock:{now}");
            if(current.TryGetProperty("clock_mutations",out var changes))
                foreach(var cell in changes.EnumerateArray()) image.Write(address+cell[0].GetUInt32(),cell[1].GetUInt32());
            return now;
        }
        var contexts=Enumerable.Range(0,2).Select(i=>new RseNativeInstructionContext(address+0x6000+(uint)i*0x200,Read,image.Write,Clock,true) { AnimationHost=host }).ToArray();
        int index=0;
        foreach(var operation in row.GetProperty("operations").EnumerateArray())
        {
            current=operation;
            now=operation.GetProperty("now").GetUInt32();
            image.Write(address+0xf000,now);
            int selected=operation.GetProperty("context").GetInt32();
            machines[selected].ExecuteNativeInstruction(contexts[selected]);
            var expected=row.GetProperty("observations")[index++];
            Assert.Equal(expected.GetProperty("calls").EnumerateArray().Select(x=>x.GetString()),calls);
            for(int peer=0;peer<2;peer++) Assert.Equal(expected.GetProperty("contexts")[peer].GetString(),Convert.ToHexString(bytes.AsSpan(0x6000+peer*0x200,0xf4)).ToLowerInvariant());
            Assert.True(expected.GetProperty("image_sha256").GetString()==Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),$"{row.GetProperty("name").GetString()} operation {index}: full request/VM image differs");
        }
        if(row.GetProperty("name").GetString()=="actual-section-shared-two-vms")
        {
            Assert.Equal(0x2001400u,image.Read(address+0x10));
            Assert.Equal(0x2000320u,image.Read(address+8));
            Assert.Equal(0x2008100u,image.Read(address+0x601c));
            Assert.Equal(0x2009200u,image.Read(address+0x2014));
            // Must actually reach a later section through the replacement resource.
            Assert.Contains("section:33591648:33555232",calls);
        }
    }

    // Controlled raw-image service fixture ONLY, not a production animation host.
    private sealed class FixtureHost(NativeAnimationRequestImage image,List<string> calls) : IRseNativeAnimationRuntimeHost
    {
        public void AdmitNativeAnimation(RseNativeInstructionContext context,RseOpcode opcode)
        {
            if(opcode is not (RseOpcode.WAITANIM or RseOpcode.LOOPANIM)) throw new NotSupportedException("Fixture opcode");
        }
        public uint RequestNativeAnimation(RseNativeInstructionContext context,uint model,int animationId,int sectionIndex,uint flags,uint speedBits,uint channel)
        {
            calls.Add($"request:{context.Read(0x3c)}:{model}:{animationId}:{sectionIndex}:{flags}:{speedBits}:{channel}");
            uint result=NativeAnimationRequestCore.Request(image,model,animationId,sectionIndex,flags,speedBits,channel,
                image.Read(0x200f000),image.Read(0x200f004),(descriptor,resource)=> {
                    calls.Add($"section:{descriptor}:{resource}");
                    NativeAnimationSectionCore.Apply(image,descriptor,resource,Domain(resource));
                });
            calls.Add($"return:{result}");
            return result;
        }
    }

    private static NativeAnimationSectionDomain Domain(uint resource) => new(
        Enumerable.Range(0,12).SelectMany(a=>Enumerable.Range(0,2).Select(s=>0x2009000u+(uint)a*0x100+(uint)s*0x60)).ToArray(),
        resource is 0x2000300 or 0x2000320 ? resource : throw new NotSupportedException("Unadmitted fixture resource"),
        0x2000400,0x200b000,2,0x200c100,3,0x200d000,2,0x200e000,1,[0x200c000,0x200c004]);

    // SECTION_ORACLE_BASE64
    internal const string Fixture = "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";
}
