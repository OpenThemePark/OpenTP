using System;
using System.IO;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using OpenTPW;

class Program
{
    static void Main()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string wadPath = Path.Combine(home, "Téléchargements/Theme Park World/data/ui.wad");
        string outputDir = Path.Combine(home, "Téléchargements/ui_textures");

        if (!File.Exists(wadPath))
        {
            Console.WriteLine($"Error: WAD file not found at {wadPath}");
            return;
        }

        Directory.CreateDirectory(outputDir);
        Console.WriteLine($"Extracting textures from {wadPath}");
        Console.WriteLine($"Output directory: {outputDir}\n");

        int count = 0;
        try
        {
            using var wad = new WadArchive(wadPath);
            ExtractTextures(wad.Root, outputDir, "", ref count);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
        }

        Console.WriteLine($"\n✓ Extraction complete! {count} textures extracted.");
    }

    static void ExtractTextures(ArchiveDirectory dir, string baseDir, string relPath, ref int count)
    {
        foreach (var child in dir.Children)
        {
            string childPath = string.IsNullOrEmpty(relPath) ? child.Name! : $"{relPath}/{child.Name}";

            if (child is ArchiveDirectory subDir)
            {
                string subPath = Path.Combine(baseDir, child.Name!);
                Directory.CreateDirectory(subPath);
                ExtractTextures(subDir, subPath, childPath, ref count);
            }
            else if (child is ArchiveFile file)
            {
                string ext = Path.GetExtension(child.Name ?? "").ToLowerInvariant();
                if (ext == ".fsh" || ext == ".wct")
                {
                    try
                    {
                        byte[] data = file.GetData();
                        var textureData = LoadTextureData(data);
                        
                        string outputPath = Path.Combine(baseDir, Path.GetFileNameWithoutExtension(child.Name) + ".png");
                        SaveTextureAsPng(textureData, outputPath);
                        
                        Console.WriteLine($"✓ {childPath} -> {Path.GetFileName(outputPath)}");
                        count++;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"✗ {childPath}: {ex.Message}");
                    }
                }
            }
        }
    }

    static TextureData LoadTextureData(byte[] data)
    {
        // Try as TextureFile (FSH) first
        try
        {
            using var stream = new MemoryStream(data, writable: false);
            var texture = new TextureFile(stream);
            return texture.Data;
        }
        catch (Exception fshEx)
        {
            // If FSH fails and it's a SHPI container, try that
            if (IsShpiContainer(data))
            {
                try
                {
                    return new ShpiFile(data).Data;
                }
                catch
                {
                    throw fshEx; // Re-throw the original FSH exception
                }
            }
            throw;
        }
    }

    static bool IsShpiContainer(byte[] data)
    {
        return data.Length >= 4 &&
               data[0] == (byte)'S' &&
               data[1] == (byte)'H' &&
               data[2] == (byte)'P' &&
               data[3] == (byte)'I';
    }

    static void SaveTextureAsPng(TextureData textureData, string outputPath)
    {
        int width = textureData.Width;
        int height = textureData.Height;
        byte[] rgba = textureData.Data;

        using var image = new Image<Rgba32>(width, height);
        
        // Copy RGBA bytes directly to image
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int srcIdx = (y * width + x) * 4;
                byte r = rgba[srcIdx + 0];
                byte g = rgba[srcIdx + 1];
                byte b = rgba[srcIdx + 2];
                byte a = rgba[srcIdx + 3];
                
                image[x, y] = new Rgba32(r, g, b, a);
            }
        }

        image.SaveAsPng(outputPath);
    }
}
