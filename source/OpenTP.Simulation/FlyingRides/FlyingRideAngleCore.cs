using System.Runtime.InteropServices;

namespace OpenTP.Simulation.FlyingRides;

/// <summary>
/// Explicit native-x87 provider for the FPATAN boundary in Game.exe:006b25f0
/// (006b2864..006b287a), using scales 0093f270=-652 / 0093f280=+652 and
/// signed-QWORD __ftol at 0086fab0, returning low signed EAX.
/// No Math.Atan2, binary64 intermediate, fixture lookup or managed fallback.
/// This provider is opt-in and does not connect engine services or the game loop.
/// </summary>
public sealed class FlyingRideAngleCore : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint AbiDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int AngleDelegate(int z, int x, uint scaleAddress, ushort controlWord, out int result);

    private readonly object gate = new();
    private nint library;
    private readonly AngleDelegate angle;

    private FlyingRideAngleCore(nint library, AngleDelegate angle)
    {
        this.library = library;
        this.angle = angle;
    }

    /// <summary>Deployment capability only, not a claim of cross-CPU FPATAN identity.</summary>
    public static bool IsSupportedPlatform => OperatingSystem.IsLinux()
        && RuntimeInformation.ProcessArchitecture == Architecture.X64;

    /// <summary>
    /// Load an explicitly deployed library built from tools/native/flyingride_angle.c.
    /// Unsupported platforms fail explicitly; absent libraries are never synthesized.
    /// The caller owns this provider's lifetime. Calls and disposal are serialized.
    /// </summary>
    public static FlyingRideAngleCore Load(string absoluteLibraryPath)
    {
        if (!IsSupportedPlatform)
            throw new PlatformNotSupportedException("The original-instruction x87 backend requires Linux x86_64; no managed fallback is implemented.");
        ArgumentException.ThrowIfNullOrEmpty(absoluteLibraryPath);
        if (!Path.IsPathFullyQualified(absoluteLibraryPath))
            throw new ArgumentException("An absolute native-library path is required.", nameof(absoluteLibraryPath));
        nint handle = NativeLibrary.Load(absoluteLibraryPath);
        try
        {
            var abi = Marshal.GetDelegateForFunctionPointer<AbiDelegate>(NativeLibrary.GetExport(handle, "flyingride_angle_abi"));
            if (abi() != 1) throw new NotSupportedException("Unsupported flyingride_angle native ABI (expected 1).");
            var calculate = Marshal.GetDelegateForFunctionPointer<AngleDelegate>(NativeLibrary.GetExport(handle, "flyingride_angle"));
            return new FlyingRideAngleCore(handle, calculate);
        }
        catch
        {
            NativeLibrary.Free(handle);
            throw;
        }
    }

    /// <summary>
    /// FILD signed z, FILD signed x, FPATAN, FMUL original scale, truncating
    /// FISTP signed QWORD, low signed DWORD. Zero/zero follows hardware +0/+0.
    /// Admits canonical control words with all exceptions masked, PC53 or PC64,
    /// and any rounding direction. PC24/reserved/noncanonical words are rejected.
    /// Default 037f is an explicit PC64/nearest choice, NOT a recovered game CW.
    /// The full caller x87 environment and register stack are restored even when
    /// initially nonempty or carrying masked exception flags; MXCSR is untouched.
    /// </summary>
    public int AtanScaledTruncated(int z, int x, uint scaleAddress, ushort controlWord = 0x037f)
    {
        if (scaleAddress != 0x0093f270 && scaleAddress != 0x0093f280)
            throw new ArgumentOutOfRangeException(nameof(scaleAddress), "Only original -652/+652 scale addresses are admitted.");
        int precision = controlWord & 0x0300;
        if ((controlWord & 0xf0ff) != 0x007f || (precision != 0x0200 && precision != 0x0300))
            throw new ArgumentOutOfRangeException(nameof(controlWord), "Requires canonical masked x87 PC53 or PC64 control word.");
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(library == 0, this);
            int status = angle(z, x, scaleAddress, controlWord, out int result);
            if (status != 0) throw new InvalidOperationException($"Native x87 provider rejected an admitted call (status {status}).");
            return result;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (library == 0) return;
            NativeLibrary.Free(library);
            library = 0;
        }
    }
}
