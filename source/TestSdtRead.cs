using System;
using System.IO;
using OpenTP;

class Program
{
    static void Main(string[] args)
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", ".."));
        var path = Path.Combine(repoRoot, "OGData", "Data", "global", "Speech", "speechHD.SDT");
        Console.WriteLine($"Testing {path}");
        Console.WriteLine($"File size: {new FileInfo(path).Length:N0}");
        
        try
        {
            var archive = new SdtArchive(path);
            Console.WriteLine($"Loaded successfully: {archive.soundFiles.Count} files");
            if (archive.soundFiles.Count > 0)
            {
                Console.WriteLine($"First file: {archive.soundFiles[0].Name}");
                Console.WriteLine($"Last file: {archive.soundFiles[^1].Name}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"ERROR: {ex.GetType().Name}: {ex.Message}");
            if (ex.InnerException != null)
                Console.WriteLine($"Inner: {ex.InnerException.Message}");
        }
    }
}
