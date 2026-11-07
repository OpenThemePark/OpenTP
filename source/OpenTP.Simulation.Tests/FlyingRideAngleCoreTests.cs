using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideAngleCoreTests
{
    private sealed record Artifacts(string Library, string Capture);
    private static readonly Lazy<Artifacts> Native = new(BuildArtifacts);

    // Tests, not the production provider, may explicitly build the native artifact.
    // Override BOTH paths to reuse a retained independently generated capture.
    private static Artifacts BuildArtifacts()
    {
        string? library = Environment.GetEnvironmentVariable("OPENTPI_FLYINGRIDE_ANGLE_LIBRARY");
        string? capture = Environment.GetEnvironmentVariable("OPENTPI_FLYINGRIDE_ANGLE_CAPTURE");
        if (library is not null && capture is not null) return new(library, capture);
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "tools/flyingride_angle_x86_oracle.py")))
            root = root.Parent;
        if (root is null) throw new InvalidOperationException("Cannot locate the original-PE angle oracle.");
        string scratch = Environment.GetEnvironmentVariable("TMPDIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".hermes/cache/scratch");
        string output = Path.Combine(scratch, "opentpi-angle-tests-" + Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo("python3") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(Path.Combine(root.FullName, "tools/flyingride_angle_x86_oracle.py"));
        start.ArgumentList.Add("--build");
        start.ArgumentList.Add("--output");
        start.ArgumentList.Add(output);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Cannot run native angle oracle.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(120000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("Native angle oracle exceeded 120 seconds.");
        }
        Assert.True(process.ExitCode == 0, stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult());
        return new(Path.Combine(output, "libopentpi_flyingride_angle.so"), Path.Combine(output, "angle-capture.json"));
    }

    private static FlyingRideAngleCore Load() => FlyingRideAngleCore.Load(Native.Value.Library);

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(1, 0, 1024)]
    [InlineData(-1, 0, -1024)]
    [InlineData(0, -1, 2048)]
    [InlineData(1, 1, 512)]
    [InlineData(-1, -1, -1536)]
    public void NativeAxesAndQuadrants(int z, int x, int expected)
    {
        if (!FlyingRideAngleCore.IsSupportedPlatform) return;
        using var core = Load();
        Assert.Equal(expected, core.AtanScaledTruncated(z, x, 0x0093f280));
        Assert.Equal(-expected, core.AtanScaledTruncated(z, x, 0x0093f270));
    }

    [Fact]
    public void ManagedProviderMatchesEveryShaBoundNativePeCaptureRow()
    {
        if (!FlyingRideAngleCore.IsSupportedPlatform) return;
        using var core = Load();
        using var capture = JsonDocument.Parse(File.ReadAllText(Native.Value.Capture));
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7", capture.RootElement.GetProperty("pe_sha256").GetString());
        var cases = capture.RootElement.GetProperty("cases");
        Assert.True(cases.GetArrayLength() > 500000);
        var words = new HashSet<ushort>();
        var axes = new HashSet<(int, int)>();
        foreach (var row in cases.EnumerateArray())
        {
            int z = row[0].GetInt32(), x = row[1].GetInt32();
            ushort cw = row[3].GetUInt16();
            Assert.Equal(row[4].GetInt32(), core.AtanScaledTruncated(z, x, row[2].GetUInt32(), cw));
            words.Add(cw);
            if (z == 0 || x == 0 || z == int.MinValue || x == int.MaxValue) axes.Add((z, x));
        }
        Assert.Equal(8, words.Count);
        Assert.Contains((0, 0), axes);
        Assert.Contains((int.MinValue, int.MaxValue), axes);
    }

    [Theory]
    [InlineData(-2147473823, -915871136, 0x027f, -1287)]
    [InlineData(-2147473823, -915871136, 0x037f, -1286)]
    [InlineData(-2147260155, -338151268, 0x027f, -1126)]
    [InlineData(-2147260155, -338151268, 0x037f, -1125)]
    public void PreservesObservedPrecisionDependentIntegerBoundaries(int z, int x, int cw, int expected)
    {
        if (!FlyingRideAngleCore.IsSupportedPlatform) return;
        using var core = Load();
        Assert.Equal(expected, core.AtanScaledTruncated(z, x, 0x93f280, (ushort)cw));
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Probe(ushort controlWord);

    [Fact]
    public void NativeCallPreservesCompleteNonemptyX87StateAndStickyExceptions()
    {
        if (!FlyingRideAngleCore.IsSupportedPlatform) return;
        nint library = NativeLibrary.Load(Native.Value.Library);
        try
        {
            var probe = Marshal.GetDelegateForFunctionPointer<Probe>(NativeLibrary.GetExport(library, "flyingride_angle_restore_probe"));
            foreach (ushort pc in new ushort[] { 0x200, 0x300 })
                foreach (ushort rc in new ushort[] { 0, 0x400, 0x800, 0xc00 })
                    Assert.Equal(1, probe((ushort)(0x7f | pc | rc)));
        }
        finally { NativeLibrary.Free(library); }
    }

    [Theory]
    [InlineData(0x007f)] // PC24
    [InlineData(0x017f)] // reserved precision
    [InlineData(0x037e)] // unmasked invalid
    [InlineData(0x033f)] // noncanonical reserved bit
    [InlineData(0x137f)] // unsupported infinity-control/reserved state
    public void RejectsUnadmittedControlWords(int word)
    {
        if (!FlyingRideAngleCore.IsSupportedPlatform) return;
        using var core = Load();
        Assert.Throws<ArgumentOutOfRangeException>(() => core.AtanScaledTruncated(1, 1, 0x93f280, (ushort)word));
    }

    [Fact]
    public void RejectsUnknownScaleAndUseAfterDisposal()
    {
        if (!FlyingRideAngleCore.IsSupportedPlatform) return;
        var core = Load();
        Assert.Throws<ArgumentOutOfRangeException>(() => core.AtanScaledTruncated(1, 1, 0x93f278));
        core.Dispose();
        core.Dispose();
        Assert.Throws<ObjectDisposedException>(() => core.AtanScaledTruncated(1, 1, 0x93f280));
    }

    [Fact]
    public void ConcurrentCallsDoNotLeakRoundingControl()
    {
        if (!FlyingRideAngleCore.IsSupportedPlatform) return;
        using var core = Load();
        Parallel.For(0, 4096, i =>
        {
            ushort cw = (ushort)(0x27f | ((i & 3) << 10) | ((i & 4) << 6));
            Assert.Equal(-1536, core.AtanScaledTruncated(int.MinValue, int.MinValue, 0x93f280, cw));
        });
    }

    [Fact]
    public void CapabilityAndDeploymentFailureAreExplicit()
    {
        Assert.Equal(OperatingSystem.IsLinux() && RuntimeInformation.ProcessArchitecture == Architecture.X64,
            FlyingRideAngleCore.IsSupportedPlatform);
        if (!FlyingRideAngleCore.IsSupportedPlatform)
        {
            Assert.Throws<PlatformNotSupportedException>(() => FlyingRideAngleCore.Load("unsupported"));
            return;
        }
        Assert.Throws<ArgumentException>(() => FlyingRideAngleCore.Load("relative.so"));
        Assert.Throws<DllNotFoundException>(() => FlyingRideAngleCore.Load("/nonexistent/opentpi-angle.so"));
    }
}
