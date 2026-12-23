using Avalonia;
using Avalonia.Media.Imaging;
using System.Runtime.InteropServices;

Avalonia.Skia.SkiaPlatform.Initialize();
OpenTP.FileTools.MainWindow.CheckTextures();

namespace OpenTP.FileTools
{
    public partial class MainWindow
    {
        private static readonly string[] TextureFileExtensions = [".tga"];

        public static void CheckTextures()
        {
            var cases = new[] { (192, 96, 96), (96, 192, 96), (32, 16, 96),
                (96, 48, 96), (192, 96, 0), (1, 192, 96) };
            int count = 0;
            foreach (var (width, height, limit) in cases)
            foreach (bool alpha in new[] { false, true })
            foreach (bool topOrigin in new[] { false, true })
            {
                CheckTga(width, height, limit, alpha, topOrigin);
                count++;
            }
            // Exercise the same worker-thread decode path used by thumbnail loading.
            Parallel.For(0, 100, new ParallelOptions { MaxDegreeOfParallelism = 4 },
                _ => CheckTga(192, 96, 96, true, true));
            var window = new MainWindow();
            using var full = window.LoadBitmapFromTextureFile(MakeTga(192, 96, true, true), ".tga");
            using var png = new MemoryStream();
            full.Save(png);
            using var thumbnail = window.LoadBitmapFromTextureFile(png.ToArray(), "test.png", 96);
            if (thumbnail.PixelSize != new PixelSize(96, 48))
                throw new Exception("PNG scaling regression");
            Console.WriteLine($"PASS: {count} TGA cases (size, orientation, RGB/alpha), 100 parallel decodes, PNG scaling; real Skia 11.0.");
        }

        private static void CheckTga(int width, int height, int limit, bool alpha, bool topOrigin)
        {
            var window = new MainWindow();
            using var bitmap = window.LoadBitmapFromTextureFile(MakeTga(width, height, alpha, topOrigin), "test.TGA", limit);
            double scale = limit > 0 && Math.Max(width, height) > limit
                ? limit / (double)Math.Max(width, height) : 1;
            var expected = new PixelSize(Math.Max(1, (int)Math.Round(width * scale)),
                Math.Max(1, (int)Math.Round(height * scale)));
            if (bitmap.PixelSize != expected)
                throw new Exception($"Expected {expected}, got {bitmap.PixelSize}");
            using var pixels = ((WriteableBitmap)bitmap).Lock();
            var first = new byte[4];
            var last = new byte[4];
            Marshal.Copy(pixels.Address, first, 0, 4);
            Marshal.Copy(pixels.Address + (expected.Height - 1) * pixels.RowBytes, last, 0, 4);
            if (!first.SequenceEqual(new byte[] { 120, 60, 30, alpha ? (byte)128 : (byte)255 }) ||
                !last.SequenceEqual(new byte[] { 20, 60, 30, alpha ? (byte)128 : (byte)255 }))
                throw new Exception("TGA color, orientation or alpha changed");
        }

        private static byte[] MakeTga(int width, int height, bool alpha, bool topOrigin)
        {
            // Synthetic valid fixture, not original game data.
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(new byte[] { 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
            writer.Write((ushort)width);
            writer.Write((ushort)height);
            writer.Write((byte)(alpha ? 32 : 24));
            writer.Write((byte)((topOrigin ? 0x20 : 0) | (alpha ? 8 : 0)));
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int targetY = topOrigin ? y : height - 1 - y;
                writer.Write((byte)30);
                writer.Write((byte)60);
                writer.Write((byte)(targetY < height / 2 ? 120 : 20));
                if (alpha) writer.Write((byte)128);
            }
            return stream.ToArray();
        }
    }
}
