using Xunit;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTP.Simulation.Animation;

namespace OpenTP.Simulation.Tests;

public sealed class NativeAnimationSectionCoreTests
{
    [Fact]
    public void ActualSectionInstructionsCompareCompleteImageAndDoNotCallAnEngineService()
    {
        var type=typeof(NativeAnimationRequestCore).Assembly.GetType("OpenTP.Simulation.Animation.NativeAnimationSectionCore");
        Assert.True(type is not null,"Actual section-application core is missing");
        using var input=new MemoryStream(Convert.FromBase64String(Fixture));
        using var gzip=new System.IO.Compression.GZipStream(input,System.IO.Compression.CompressionMode.Decompress);
        using var doc=JsonDocument.Parse(gzip);
        var rows=doc.RootElement.GetProperty("cases").EnumerateArray().ToArray();
        Assert.Equal(24,rows.Length);
        foreach(var row in rows)
        {
            byte[] bytes=new byte[0x10000];
            for(int i=0;i<bytes.Length;i++)bytes[i]=unchecked((byte)(i*37+row.GetProperty("fill").GetInt32()));
            var image=new NativeAnimationRequestImage(0x2000000,bytes);
            foreach(var cell in row.GetProperty("writes").EnumerateArray())image.Write(0x2000000+cell[0].GetUInt32(),cell[1].GetUInt32());
            NativeAnimationSectionCore.Apply(image,row.GetProperty("descriptor").GetUInt32(),row.GetProperty("resource").GetUInt32(),Domain());
            Assert.Equal(row.GetProperty("observations")[0].GetProperty("image_sha256").GetString(),Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(0x304,0u)]
    [InlineData(0x304,0x2000480u)]
    [InlineData(0x9110,0xffff0000u)]
    [InlineData(0x9118,0xffff0000u)]
    [InlineData(0x912c,0u)]
    [InlineData(0x912c,0x200b004u)]
    [InlineData(0x9138,0x200c102u)]
    [InlineData(0x444,3u)]
    [InlineData(0x440,0xffff0000u)]
    [InlineData(0x470,0u)]
    [InlineData(0x474,0x200e004u)]
    [InlineData(0xb03c,0u)]
    [InlineData(0xb03c,0x200c008u)]
    [InlineData(0xc100,3u)]
    [InlineData(0xc100,65535u)]
    public void InvalidBoundsAndStalePointersRejectBeforeAnySectionWrite(int offset,uint value)
    {
        var image=FirstImage();
        image.Write(0x2000000+(uint)offset,value);
        byte[] before=(byte[])image.Bytes.Clone();
        Assert.Throws<NotSupportedException>(()=>NativeAnimationSectionCore.Apply(image,0x2009100,0x2000300,Domain()));
        Assert.Equal(before,image.Bytes);
    }

    [Theory]
    [InlineData(0u,0x2000300u)]
    [InlineData(0x2009104u,0x2000300u)]
    [InlineData(0xffffffffu,0x2000300u)]
    [InlineData(0x2009100u,0u)]
    [InlineData(0x2009100u,0x2000320u)]
    public void NullAndUnadmittedDescriptorResourceIdentitiesFailClosed(uint descriptor,uint resource)
    {
        var image=FirstImage();byte[] before=(byte[])image.Bytes.Clone();
        Assert.Throws<NotSupportedException>(()=>NativeAnimationSectionCore.Apply(image,descriptor,resource,Domain()));
        Assert.Equal(before,image.Bytes);
    }

    [Fact]
    public void MetadataTargetAliasAndTruncatedBackingRejectBeforeWrites()
    {
        var image=FirstImage();byte[] before=(byte[])image.Bytes.Clone();
        Assert.Throws<NotSupportedException>(()=>NativeAnimationSectionCore.Apply(image,0x2009100,0x2000300,Domain() with { FlagTargets=[0x200b004] }));
        Assert.Throws<NotSupportedException>(()=>NativeAnimationSectionCore.Apply(image,0x2009100,0x2000300,Domain() with { SecondaryRecords=0x200fffc,SecondaryCapacity=1 }));
        Assert.Equal(before,image.Bytes);
    }

    [Theory]
    [InlineData(0u,0u,31f)]
    [InlineData(0u,2u,0f)]
    [InlineData(2u,0u,0f)]
    [InlineData(4u,0u,0f)]
    public void ActiveCarryStopAndForcedTransitionsRemainRejectedBeforeSection(uint stateFlags,uint requestFlags,float progress)
    {
        const uint model=0x2000000;
        var image=FirstImage();
        image.Write(model+4,0);image.Write(model+8,model+0x300);
        image.Write(model+0xc,1u<<16);image.Write(model+0x10,model+0x1000);
        image.Write(model+0x24,3);image.Write(model+0x28,2);image.Write(model+0x2c,model+0x2010);
        image.Write(model+0x1000,stateFlags);image.Write(model+0x1004,1);image.Write(model+0x1008,0);
        image.WriteFloat(model+0x101c,30);image.WriteFloat(model+0x1020,progress);
        byte[] before=(byte[])image.Bytes.Clone();bool called=false;
        Assert.Throws<NotSupportedException>(()=>NativeAnimationRequestCore.Request(image,model,1,0,requestFlags,0x3f800000,0,1000,2000,
            (descriptor,resource)=>{called=true;NativeAnimationSectionCore.Apply(image,descriptor,resource,Domain());}));
        Assert.False(called);Assert.Equal(before,image.Bytes);
    }

    private static NativeAnimationRequestImage FirstImage()
    {
        using var input=new MemoryStream(Convert.FromBase64String(Fixture));
        using var gzip=new System.IO.Compression.GZipStream(input,System.IO.Compression.CompressionMode.Decompress);
        using var doc=JsonDocument.Parse(gzip);
        var row=doc.RootElement.GetProperty("cases")[0];
        byte[] bytes=new byte[0x10000];
        for(int i=0;i<bytes.Length;i++)bytes[i]=unchecked((byte)(i*37+row.GetProperty("fill").GetInt32()));
        var image=new NativeAnimationRequestImage(0x2000000,bytes);
        foreach(var cell in row.GetProperty("writes").EnumerateArray())image.Write(0x2000000+cell[0].GetUInt32(),cell[1].GetUInt32());
        return image;
    }

    private static NativeAnimationSectionDomain Domain() => new(
        Enumerable.Range(0,12).SelectMany(a=>Enumerable.Range(0,2).Select(s=>0x2009000u+(uint)a*0x100+(uint)s*0x60)).ToArray(),
        0x2000300,0x2000400,0x200b000,2,0x200c100,3,0x200d000,2,0x200e000,1,[0x200c000,0x200c004]);

    // SECTION_ORACLE_BASE64
    private const string Fixture = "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";
}
