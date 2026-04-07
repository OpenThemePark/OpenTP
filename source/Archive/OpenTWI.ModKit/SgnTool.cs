// SPDX-License-Identifier: MIT
// SGN File Parser Example / FileTools Integration

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using OpenTWI.Files;

namespace OpenTWI.ModKit
{
    /// <summary>
    /// Example command-line tool to parse and inspect SGN (Sign Definition) files.
    /// 
    /// Usage:
    ///   DotNet run --project OpenTWI.ModKit -- sgn [file_path] [options]
    /// 
    /// Examples:
    ///   dotnet run -- sgn "levels/water/features/smrdsgn/smrdsgn.sgn"
    ///   dotnet run -- sgn "levels/water/rides/wspout/wspout.sgn" --verbose
    ///   dotnet run -- sgn "levels/arabian/features/Gates/gates.sgn" --extract-textures
    /// </summary>
    public class SgnToolExample
    {
        public static void DemoParseSign(string filePath)
        {
            if (!File.Exists(filePath))
            {
                Console.WriteLine($"❌ File not found: {filePath}");
                return;
            }

            try
            {
                Console.WriteLine($"📖 Parsing SGN file: {Path.GetFileName(filePath)}");
                Console.WriteLine();

                using var stream = File.OpenRead(filePath);
                var sgn = SgnFile.Parse(stream);

                // Display header info
                Console.WriteLine("═══════════════════════════════════════════");
                Console.WriteLine("SIGN DEFINITION FILE (SGN) INFORMATION");
                Console.WriteLine("═══════════════════════════════════════════");
                Console.WriteLine();

                Console.WriteLine("📋 File Header:");
                Console.WriteLine($"  Magic Number:      0x{sgn.Header.Magic:X2} (version identifier)");
                Console.WriteLine($"  Dimensions:        {sgn.Header.Width} × {sgn.Header.Height} pixels");
                Console.WriteLine($"  Font Name:         {sgn.Header.FontName}");
                Console.WriteLine($"  Font Filename:     {sgn.Header.FontFilename}");
                Console.WriteLine();

                // Display record count
                Console.WriteLine($"📊 Data Records:     {sgn.Records.Count} records ({sgn.Records.Count * 360} bytes)");
                Console.WriteLine();

                // Display first few records as examples
                if (sgn.Records.Count > 0)
                {
                    Console.WriteLine("🔹 Record Summary (first 5):");
                    Console.WriteLine();

                    for (int i = 0; i < Math.Min(5, sgn.Records.Count); i++)
                    {
                        var record = sgn.Records[i];
                        Console.WriteLine($"  Record {i}:");
                        Console.WriteLine($"    Position:      X={record.OffsetX,4} Y={record.OffsetY,4} Z={record.OffsetZ,4}");
                        Console.WriteLine($"    Width:         {record.Width} pixels");
                        Console.WriteLine($"    Font Name:     {(string.IsNullOrEmpty(record.FontName) ? "(empty)" : record.FontName)}");
                        Console.WriteLine($"    Font File:     {(string.IsNullOrEmpty(record.FontFilename) ? "(empty)" : record.FontFilename)}");
                        Console.WriteLine($"    Texture Data:  {record.TextureData.Length} bytes");
                        Console.WriteLine();
                    }
                }

                // Summary statistics
                Console.WriteLine("📈 Statistics:");
                Console.WriteLine($"  Total File Size:   {new FileInfo(filePath).Length:N0} bytes");
                Console.WriteLine($"  Header Size:       144 bytes (magic, dims, font info)");
                Console.WriteLine($"  Data Section:      {sgn.Records.Count * 360:N0} bytes");
                Console.WriteLine();

                // Font analysis
                Console.WriteLine("🔤 Font Information:");
                var uniqueFonts = new HashSet<string>();
                foreach (var record in sgn.Records)
                {
                    if (!string.IsNullOrEmpty(record.FontName))
                        uniqueFonts.Add(record.FontName);
                }
                Console.WriteLine($"  Unique Fonts:      {uniqueFonts.Count}");
                foreach (var font in uniqueFonts)
                {
                    Console.WriteLine($"    - {font}");
                }
                Console.WriteLine();

                Console.WriteLine("✅ Parsing successful!");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error parsing SGN file: {ex.Message}");
                Console.WriteLine(ex.StackTrace);
            }
        }

        public static void DemoBatchParse(string levelPath)
        {
            Console.WriteLine($"🏞️  Scanning level: {levelPath}");
            Console.WriteLine();

            var sgnFiles = new List<string>();

            // Search for all SGN files
            foreach (string dir in Directory.EnumerateDirectories(levelPath, "*", SearchOption.AllDirectories))
            {
                try
                {
                    foreach (string file in Directory.EnumerateFiles(dir, "*.sgn"))
                    {
                        sgnFiles.Add(file);
                    }
                }
                catch { }
            }

            Console.WriteLine($"Found {sgnFiles.Count} SGN files:");
            Console.WriteLine();

            // Summary table
            var summary = new List<(string Name, string Font, int Width, int RecordCount)>();

            foreach (var filePath in sgnFiles)
            {
                try
                {
                    using var stream = File.OpenRead(filePath);
                    var sgn = SgnFile.Parse(stream);

                    string displayName = Path.GetFileNameWithoutExtension(filePath);
                    string parentDir = Path.GetFileName(Path.GetDirectoryName(filePath));
                    displayName = $"{parentDir}/{displayName}";

                    summary.Add((displayName, sgn.Header.FontName, (int)sgn.Header.Width, sgn.Records.Count));

                    Console.WriteLine($"  ✓ {displayName}");
                    Console.WriteLine($"    Font: {sgn.Header.FontName} | Size: {sgn.Header.Width}×{sgn.Header.Height}");
                    Console.WriteLine();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  ✗ Error: {Path.GetFileName(filePath)} — {ex.Message}");
                }
            }

            // Font usage statistics
            Console.WriteLine("═══════════════════════════════════════════");
            Console.WriteLine("FONT USAGE STATISTICS");
            Console.WriteLine("═══════════════════════════════════════════");
            Console.WriteLine();

            var fontFrequency = new Dictionary<string, int>();
            foreach (var (_, font, _, _) in summary)
            {
                if (!string.IsNullOrEmpty(font))
                {
                    if (!fontFrequency.ContainsKey(font))
                        fontFrequency[font] = 0;
                    fontFrequency[font]++;
                }
            }

            foreach (var (font, count) in fontFrequency)
            {
                Console.WriteLine($"  {font,-30} {count,3} objects");
            }

            Console.WriteLine();
            Console.WriteLine($"📊 Total Objects: {sgnFiles.Count}");
            Console.WriteLine($"📝 Unique Fonts: {fontFrequency.Count}");
        }
    }

    /// <summary>
    /// Quick-start example: Parse a single SGN file and display all information
    /// </summary>
    public class QuickStart
    {
        public static void Main(string[] args)
        {
            if (args.Length == 0)
            {
                Console.WriteLine("SGN File Parser Utility");
                Console.WriteLine("======================");
                Console.WriteLine();
                Console.WriteLine("Usage:");
                Console.WriteLine("  dotnet run <path_to_sgn_file>");
                Console.WriteLine();
                Console.WriteLine("Example:");
                Console.WriteLine("  dotnet run extracted/Data/levels/water/features/smrdsgn/smrdsgn.sgn");
                return;
            }

            string filePath = args[0];

            if (File.Exists(filePath) && Path.GetExtension(filePath).Equals(".sgn", StringComparison.OrdinalIgnoreCase))
            {
                SgnToolExample.DemoParseSign(filePath);
            }
            else if (Directory.Exists(filePath))
            {
                SgnToolExample.DemoBatchParse(filePath);
            }
            else
            {
                Console.WriteLine($"❌ Invalid path: {filePath}");
            }
        }
    }
}
