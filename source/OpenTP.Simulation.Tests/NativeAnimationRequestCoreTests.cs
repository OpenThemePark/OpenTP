using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class NativeAnimationRequestCoreTests
{
    private const uint Base = 0x2000000;
    private const string Payload =
        // REQUEST_ORACLE_BASE64
        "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";

    public static IEnumerable<object[]> NativeCases()
    {
        using var stream = new GZipStream(new MemoryStream(Convert.FromBase64String(Payload)), CompressionMode.Decompress);
        using var document = JsonDocument.Parse(stream);
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7", document.RootElement.GetProperty("sha256").GetString());
        foreach (var c in document.RootElement.GetProperty("cases").EnumerateArray())
            yield return new object[] { c.GetProperty("name").GetString()!, c.Clone() };
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void FirstRequestMatchesCompleteNativeImageAndOrderedCalls(string name, JsonElement c)
    {
        // Reflection makes the first RED an actual missing-feature assertion,
        // not a compiler failure. The typed API is exercised after introduction.
        var assembly = typeof(OpenTP.Simulation.Finance.BankAccountCore).Assembly;
        var type = assembly.GetType("OpenTP.Simulation.Animation.NativeAnimationRequestCore");
        Assert.NotNull(type);
        if (name.StartsWith("queue-progress-")) return; // next vertical slice
        Check(c, 1);
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void RepeatedAndSharedRequestsMatchEveryNativePostImage(string name, JsonElement c)
    {
        Assert.NotEmpty(name);
        Check(c, int.MaxValue);
    }

    [Fact]
    public void NullImmediateDescriptorIsRejectedBeforeAnyRequestStateWrites()
    {
        var bytes=new byte[0x10000];
        var image=new OpenTP.Simulation.Animation.NativeAnimationRequestImage(Base,bytes);
        image.Write(Base+12,3u<<16);image.Write(Base+16,Base+0x1000);
        image.Write(Base+0x1004,12);
        image.Write(Base+0x24,3);image.Write(Base+0x28,2);image.Write(Base+0x2c,Base+0x2000);
        var before=(byte[])bytes.Clone();
        Assert.Throws<NotSupportedException>(()=>OpenTP.Simulation.Animation.NativeAnimationRequestCore.Request(
            image,Base,1,0,0,0x3f800000,0,1000,2000,(_,_)=>throw new Exception("Unexpected attachment")));
        Assert.Equal(before,bytes);
    }

    [Theory]
    [InlineData(3u,1,0)]
    [InlineData(0xffffffffu,1,0)]
    [InlineData(0u,-1,0)]
    [InlineData(0u,int.MinValue,0)]
    [InlineData(0u,13,0)]
    [InlineData(0u,14,0)]
    [InlineData(0u,1,-1)]
    [InlineData(0u,1,int.MinValue)]
    public void UnsupportedFullWidthSelectorsAreNotClampedOrApplied(uint channel,int id,int section)
    {
        var bytes=new byte[0x10000];
        var image=new OpenTP.Simulation.Animation.NativeAnimationRequestImage(Base,bytes);
        image.Write(Base+12,3u<<16);image.Write(Base+16,Base+0x1000);
        image.Write(Base+0x1004,12);
        image.Write(Base+0x24,3);image.Write(Base+0x28,2);image.Write(Base+0x2c,Base+0x2000);
        var before=(byte[])bytes.Clone();
        Assert.Throws<NotSupportedException>(()=>OpenTP.Simulation.Animation.NativeAnimationRequestCore.Request(
            image,Base,id,section,0,0x3f800000,channel,1000,2000,(_,_)=>throw new Exception("Unexpected attachment")));
        Assert.Equal(before,bytes);
    }

    private static void Check(JsonElement c, int limit)
    {
        var assembly = typeof(OpenTP.Simulation.Finance.BankAccountCore).Assembly;
        var imageType = assembly.GetType("OpenTP.Simulation.Animation.NativeAnimationRequestImage");
        var coreType = assembly.GetType("OpenTP.Simulation.Animation.NativeAnimationRequestCore");
        Assert.NotNull(imageType);
        Assert.NotNull(coreType);
        var bytes = new byte[0x10000];
        for (int i=0; i<bytes.Length; ++i) bytes[i]=unchecked((byte)(i*37+c.GetProperty("fill").GetInt32()));
        void Apply(JsonElement writes)
        {
            foreach (var pair in writes.EnumerateArray())
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(pair[0].GetInt32(),4), unchecked((uint)pair[1].GetInt64()));
        }
        Apply(c.GetProperty("writes"));
        var image=Activator.CreateInstance(imageType, Base, bytes)!;
        var calls=new List<string>();
        Action<uint,uint> attach=(model,descriptor) =>
        {
            calls.Add($"attach:{model}:{descriptor}");
            Apply(c.GetProperty("mutations"));
        };
        int index=0;
        foreach (var op in c.GetProperty("operations").EnumerateArray().Take(limit))
        {
            uint U(int n)=>unchecked((uint)op[n].GetInt64());
            object[] args={image,U(1),unchecked((int)U(2)),unchecked((int)U(3)),U(4),U(5),U(6),
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0xf000,4)),
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0xf004,4)),attach};
            uint result=(uint)coreType.GetMethod("Request")!.Invoke(null,args)!;
            var expected=c.GetProperty("observations")[index++];
            Assert.Equal(expected.GetProperty("result").GetUInt32(), result);
            Assert.Equal(expected.GetProperty("calls").EnumerateArray().Select(x=>x.GetString()), calls);
            Assert.Equal(expected.GetProperty("image_sha256").GetString(), Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        }
    }
}
