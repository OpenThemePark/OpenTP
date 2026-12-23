using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace OpenTP.FileTools;

/// <summary>Best-effort disk cache for rendered model PNG thumbnails.</summary>
public static class ModelThumbnailCache
{
    // Bump when rendering changes so old images are not reused.
    private const string RendererVersion = "model-thumbnail-v4";

    public static byte[]? TryRead(string cachePath)
    {
        try
        {
            var bytes = File.ReadAllBytes(cachePath);
            ReadOnlySpan<byte> signature = stackalloc byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
            return bytes.AsSpan().StartsWith(signature) ? bytes : null;
        }
        catch (Exception error) when (IsCacheFailure(error))
        {
            return null;
        }
    }

    public static void TryWrite(string cachePath, byte[] png)
    {
        string? temporaryPath = null;
        try
        {
            var fullPath = Path.GetFullPath(cachePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            temporaryPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                stream.Write(png);
            // Same-directory rename publishes only a completed file, including on overwrite.
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        catch (Exception error) when (IsCacheFailure(error))
        {
            // Caching must not prevent a preview from being displayed.
        }
        finally
        {
            if (temporaryPath != null)
            {
                try { File.Delete(temporaryPath); }
                catch (Exception error) when (IsCacheFailure(error)) { }
            }
        }
    }

    private static bool IsCacheFailure(Exception error) =>
        error is IOException or UnauthorizedAccessException or System.Security.SecurityException
            or ArgumentException or NotSupportedException;

    /// <summary>Returns an empty path (cache disabled) when source metadata is unavailable.</summary>
    public static string GetCachePath(string sourcePath, string entryIdentity, string dependencyStamp = "")
    {
        try { return BuildCachePath(sourcePath, entryIdentity, dependencyStamp); }
        catch (Exception error) when (IsCacheFailure(error)) { return string.Empty; }
    }

    private static string BuildCachePath(string sourcePath, string entryIdentity, string dependencyStamp)
    {
        var fullPath = Path.GetFullPath(sourcePath);
        var source = new FileInfo(fullPath);
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true))
        {
            // Length-prefixed strings prevent collisions between adjacent identity fields.
            writer.Write(RendererVersion);
            writer.Write(fullPath);
            writer.Write(source.Length);
            writer.Write(source.LastWriteTimeUtc.Ticks);
            writer.Write(entryIdentity);
            writer.Write(dependencyStamp);
        }
        var hash = Convert.ToHexString(SHA256.HashData(buffer.ToArray()));
        return Path.Combine(source.DirectoryName!, ".thumb", hash + ".png");
    }
}
