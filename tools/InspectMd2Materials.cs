using System;
using System.IO;
using OpenTP;

/// <summary>
/// Console tool to inspect MD2 file material structure.
/// Prints: material count, names, and vertex ranges (StartIndex/EndIndex).
/// 
/// Usage: dotnet run -- [path/to/file.MD2]
/// Example: dotnet run -- extracted/Data/levels/science/rides/tvsim/tvsim.MD2
/// </summary>
class Program
{
    static void Main(string[] args)
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
        string filePath = args.Length > 0 ? args[0] :
            Path.Combine(repoRoot, "extracted", "Data", "levels", "science", "rides", "tvsim", "tvsim.MD2");

        if (!File.Exists(filePath))
        {
            Console.WriteLine($"ERROR: File not found: {filePath}");
            return;
        }

        Console.WriteLine($"Loading: {filePath}\n");

        try
        {
            var model = new ModelFile(filePath);

            Console.WriteLine($"Total meshes: {model.Meshes.Count}\n");

            for (int meshIdx = 0; meshIdx < model.Meshes.Count; meshIdx++)
            {
                var mesh = model.Meshes[meshIdx];
                Console.WriteLine($"=== MESH {meshIdx}: {mesh.Name} ===");
                Console.WriteLine($"  Material count: {mesh.Materials.Length}");
                Console.WriteLine($"  Total vertices: {mesh.VertexCount}");
                Console.WriteLine();

                if (mesh.Materials.Length > 0)
                {
                    Console.WriteLine("  Material Details:");
                    Console.WriteLine("  ┌────────────┬───────────┬──────────┬──────────┬──────┐");
                    Console.WriteLine("  │ Material # │ Name      │ Start    │ End      │ Count│");
                    Console.WriteLine("  ├────────────┼───────────┼──────────┼──────────┼──────┤");

                    int matCount = Math.Min(mesh.Materials.Length, 5);
                    for (int i = 0; i < matCount; i++)
                    {
                        var mat = mesh.Materials[i];
                        ushort count = (ushort)(mat.EndIndex - mat.StartIndex + 1);
                        Console.WriteLine(
                            $"  │ {i,10:D} │ {mat.Name,-9} │ {mat.StartIndex,8:D} │ {mat.EndIndex,8:D} │ {count,4:D} │"
                        );
                    }

                    if (mesh.Materials.Length > 5)
                    {
                        Console.WriteLine($"  │    ...     │  ...      │   ...    │   ...    │ ... │");
                        int lastIdx = mesh.Materials.Length - 1;
                        var lastMat = mesh.Materials[lastIdx];
                        ushort lastCount = (ushort)(lastMat.EndIndex - lastMat.StartIndex + 1);
                        Console.WriteLine(
                            $"  │ {lastIdx,10:D} │ {lastMat.Name,-9} │ {lastMat.StartIndex,8:D} │ {lastMat.EndIndex,8:D} │ {lastCount,4:D} │"
                        );
                    }

                    Console.WriteLine("  └────────────┴───────────┴──────────┴──────────┴──────┘");
                }

                Console.WriteLine();
            }

            // Summary for first 5 materials across all meshes
            Console.WriteLine("=== FIRST 5 MATERIAL NAMES (all meshes) ===");
            int count_total = 0;
            for (int meshIdx = 0; meshIdx < model.Meshes.Count && count_total < 5; meshIdx++)
            {
                var mesh = model.Meshes[meshIdx];
                for (int i = 0; i < mesh.Materials.Length && count_total < 5; i++)
                {
                    count_total++;
                    Console.WriteLine($"{count_total}. {mesh.Materials[i].Name}");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"ERROR: {ex.GetType().Name}: {ex.Message}");
            if (ex.InnerException != null)
                Console.WriteLine($"Inner: {ex.InnerException.Message}");
            Console.WriteLine($"\nStack trace:\n{ex.StackTrace}");
        }
    }
}
