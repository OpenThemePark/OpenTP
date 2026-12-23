using System;
using System.IO;

namespace OpenTP.Files
{
    public partial class SgnFile
    {
        // Two letter colour ramps start here; the optional board picture follows them.
        private const int RampOffset = 0x3a1;
        private const int BackgroundHeaderSize = 0x24;

        /// <summary>
        /// The painted board behind the lettering, as RGBA, or null when the sign has none
        /// (the Theme Park Inc signs). It is a WCT picture with its own header: width,
        /// height, channel count, four dequantisation scales and the two chunk sizes. Its
        /// colours are stored blue first.
        /// </summary>
        public static TextureData? DecodeBackground(byte[] data)
        {
            int pos = RampOffset;
            for (int ramp = 0; ramp < 2; ramp++)
            {
                if (pos + 12 > data.Length) return null;
                int w = BitConverter.ToInt32(data, pos), h = BitConverter.ToInt32(data, pos + 4);
                if (w is < 1 or > 512 || h is < 1 or > 512 || BitConverter.ToInt32(data, pos + 8) != 4) return null;
                pos += 12 + w * h * 4;
            }
            if (pos + BackgroundHeaderSize > data.Length) return null;

            int width = BitConverter.ToInt32(data, pos), height = BitConverter.ToInt32(data, pos + 4);
            int color = BitConverter.ToInt32(data, pos + 0x1c), alpha = BitConverter.ToInt32(data, pos + 0x20);
            if (width is < 1 or > 1024 || height is < 1 or > 1024 || color <= 0 || alpha < 0 ||
                (long)pos + BackgroundHeaderSize + color + alpha > data.Length)
                return null;

            // Put it back behind the header a .wct file has, at half scale like those.
            using var wct = new MemoryStream();
            using (var writer = new BinaryWriter(wct, System.Text.Encoding.ASCII, leaveOpen: true))
            {
                writer.Write((byte)0);
                writer.Write((byte)(alpha > 0 ? 1 : 0));
                writer.Write((byte)32);
                writer.Write((byte)5);
                writer.Write((short)width);
                writer.Write((short)height);
                writer.Write(Quantization(data, pos + 0x0c, 2));
                writer.Write(Quantization(data, pos + 0x10, 4));
                writer.Write(Quantization(data, pos + 0x14, 4));
                writer.Write(Quantization(data, pos + 0x18, 1));
                writer.Write(color);
                writer.Write(alpha);
                writer.Write(0);
                writer.Write(data, pos + BackgroundHeaderSize, color + alpha);
            }
            wct.Position = 0;
            var picture = new TextureFile(wct).Data;
            for (int i = 0; i < picture.Data.Length; i += 4)
                (picture.Data[i], picture.Data[i + 2]) = (picture.Data[i + 2], picture.Data[i]);
            return picture;
        }

        // The header holds the scale itself; a .wct file holds the step it comes from.
        private static short Quantization(byte[] data, int offset, int steps)
            => (short)MathF.Round((BitConverter.ToSingle(data, offset) - 1f) * steps);
    }
}
