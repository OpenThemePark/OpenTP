using System.Reflection;

var root = Path.Combine(Environment.GetEnvironmentVariable("TMPDIR") ?? Path.GetTempPath(), "model-thumbnail-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var type = Assembly.GetExecutingAssembly().GetType("OpenTP.FileTools.ModelThumbnailCache");
    Check(type != null, "cache helper exists");
    string Key(string source, string entry, string dependency = "") =>
        (string)type!.GetMethod("GetCachePath")!.Invoke(null, new object[] { source, entry, dependency })!;
    var source = Path.Combine(root, "models.wad");
    File.WriteAllText(source, "source");
    var key = Key(source, "model.md2");
    Check(Path.GetDirectoryName(key) == Path.Combine(root, ".thumb"), "cache is beside source in .thumb");
    Check(Path.GetFileNameWithoutExtension(key).Length == 64 && Path.GetFileNameWithoutExtension(key).All(Uri.IsHexDigit), "SHA256 filename");
    Check(key == Key(source, "model.md2"), "stable key");
    Check(!Directory.Exists(Path.Combine(root, ".thumb")), "key lookup does not create cache");
    Check(key != Key(source, "other.md2"), "entry identities differ");
    Check(key != Key(source, "model.md2", "texture-v2"), "dependency change invalidates");
    Check(Key(source, "a\nb", "c") != Key(source, "a", "b\nc"), "identity fields are unambiguous");
    var time = File.GetLastWriteTimeUtc(source);
    File.AppendAllText(source, "longer");
    File.SetLastWriteTimeUtc(source, time);
    Check(key != Key(source, "model.md2"), "length change invalidates independently");
    key = Key(source, "model.md2");
    File.SetLastWriteTimeUtc(source, time.AddSeconds(5));
    Check(key != Key(source, "model.md2"), "timestamp change invalidates independently");
    var other = Path.Combine(root, "other.wad");
    File.Copy(source, other);
    File.SetLastWriteTimeUtc(other, File.GetLastWriteTimeUtc(source));
    Check(Path.GetFileName(Key(source, "model.md2")) != Path.GetFileName(Key(other, "model.md2")), "full source path distinguishes keys");
    var readMethod = type!.GetMethod("TryRead");
    var writeMethod = type.GetMethod("TryWrite");
    Check(readMethod != null && writeMethod != null, "read/write API exists");
    byte[]? Read(string path) => (byte[]?)readMethod!.Invoke(null, new object[] { path });
    void Write(string path, byte[] bytes) => writeMethod!.Invoke(null, new object[] { path, bytes });
    var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a5S8AAAAASUVORK5CYII=");
    Check(Read(key) == null, "missing cache is a miss");
    Write(key, png);
    Check(Read(key)?.SequenceEqual(png) == true, "PNG roundtrip");
    Write(key, png.Concat(new byte[] { 42 }).ToArray());
    Check(Read(key)?.SequenceEqual(png.Concat(new byte[] { 42 })) == true, "existing cache atomically replaced");
    File.WriteAllBytes(key, new byte[] { 137, 80, 78 });
    Check(Read(key) == null, "truncated signature is a miss");
    File.WriteAllBytes(key, new byte[32]);
    Check(Read(key) == null, "corrupt signature is a miss");
    Parallel.For(0, 40, i => Write(key, png.Concat(new byte[] { (byte)i }).ToArray()));
    var concurrent = Read(key);
    Check(concurrent != null && concurrent.Length == png.Length + 1 && concurrent.Take(png.Length).SequenceEqual(png), "concurrent writers publish complete bytes");
    Check(!Directory.EnumerateFiles(Path.GetDirectoryName(key)!, "*.tmp").Any(), "successful writes leave no temporary files");
    var blocked = Path.Combine(root, "blocked");
    File.WriteAllText(blocked, "not a directory");
    Write(Path.Combine(blocked, "cache.png"), png);
    Check(Read(Path.Combine(blocked, "cache.png")) == null, "unwritable cache IO failure is nonfatal");
    var directoryTarget = Path.Combine(root, ".thumb", "directory.png");
    Directory.CreateDirectory(directoryTarget);
    Write(directoryTarget, png);
    Check(Read(directoryTarget) == null, "directory target is nonfatal");
    Check(!Directory.EnumerateFiles(Path.Combine(root, ".thumb"), "*.tmp").Any(), "failed publish cleans temporary files");
    if (!OperatingSystem.IsWindows())
    {
        var denied = Path.Combine(root, "denied");
        Directory.CreateDirectory(denied);
        File.SetUnixFileMode(denied, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var deniedPath = Path.Combine(denied, "cache.png");
            Write(deniedPath, png);
            Check(!File.Exists(deniedPath) && Read(deniedPath) == null, "permission-denied write is nonfatal");
        }
        finally { File.SetUnixFileMode(denied, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
    }
    Check(Key(Path.Combine(root, "missing.wad"), "entry") == "", "unavailable source disables cache without throwing");
    Check(Read("") == null, "disabled cache read is a miss");
    Write("", png);
    Console.WriteLine("PASS: disabled cache write is nonfatal");
    Console.WriteLine("PASS: all cache checks");
    return 0;
}
catch (Exception error)
{
    Console.WriteLine("FAIL: " + (error.InnerException ?? error).Message);
    return 1;
}
finally
{
    Directory.Delete(root, true);
}

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    Console.WriteLine("PASS: " + name);
}
