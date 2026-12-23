// SGN (Sign Definition) File Format Parser
// Used for interactive signs/name boards on rides and features
// Each SGN file contains font configuration and cached rendering data for dynamic text display

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OpenTP.Files
{
    /// <summary>
    /// Represents an SGN (Sign Definition) file that stores font info for interactive signs.
    /// Signs are text-based overlays displayed on 3D models using texture swapping (sign1/sign2 textures).
    /// </summary>
    public partial class SgnFile
    {
        /// <summary>
        /// SGN file magic/version constant (0x65 = 101 decimal)
        /// </summary>
        private const uint SGN_MAGIC = 0x65;

        /// <summary>
        /// Size of font name buffer (64 bytes)
        /// </summary>
        private const int FONT_NAME_SIZE = 64;

        /// <summary>
        /// Size of font filename buffer (64 bytes)
        /// </summary>
        private const int FONT_FILENAME_SIZE = 64;

        /// <summary>
        /// Size of each sign record in the data section (360 bytes = 0x168)
        /// </summary>
        private const int RECORD_SIZE = 0x168;

        /// <summary>
        /// Offset of the font metrics block inside each record.
        /// </summary>
        private const int FONT_METRICS_OFFSET = 0x10;

        /// <summary>
        /// Size of the font metrics block inside each record.
        /// </summary>
        private const int FONT_METRICS_SIZE = 0x30;

        /// <summary>
        /// Offset where font info starts (after magic/counts)
        /// </summary>
        private const int FONT_INFO_OFFSET = 0x11;

        /// <summary>
        /// Offset where data section begins (after header and padding)
        /// </summary>
        private const int DATA_SECTION_OFFSET = 0x155;

        public class SgnHeader
        {
            /// <summary>
            /// Magic number / version (0x65)
            /// </summary>
            public uint Magic { get; set; }

            /// <summary>
            /// Reserved field (always 0)
            /// </summary>
            public uint Reserved { get; set; }

            /// <summary>
            /// Width dimension (typically 256)
            /// </summary>
            public uint Width { get; set; }

            /// <summary>
            /// Height dimension (typically 256)
            /// </summary>
            public uint Height { get; set; }

            /// <summary>
            /// Font name (null-terminated ASCII string, max 63 chars)
            /// Examples: "Arial", "AtmosphereITC TT"
            /// </summary>
            public string FontName { get; set; } = string.Empty;

            /// <summary>
            /// Font filename (null-terminated ASCII string, max 63 chars)
            /// Examples: "ARIAL.TTF", "ATMOI___.TTF"
            /// </summary>
            public string FontFilename { get; set; } = string.Empty;
        }

        public class SgnRecord
        {
            /// <summary>
            /// Width of the sign (e.g., 100 pixels)
            /// </summary>
            public int Width { get; set; }

            /// <summary>
            /// X offset (can be negative, e.g., -10)
            /// Represents position on model or within texture space
            /// </summary>
            public int OffsetX { get; set; }

            /// <summary>
            /// Y offset (can be negative, e.g., -167)
            /// </summary>
            public int OffsetY { get; set; }

            /// <summary>
            /// Z offset or other parameter (e.g., 48)
            /// </summary>
            public int OffsetZ { get; set; }

            /// <summary>
            /// Font parameters/metrics block
            /// Contains font size, metrics, and rendering parameters
            /// </summary>
            public byte[] FontMetrics { get; set; } = new byte[0];

            /// <summary>
            /// Font name from this record (usually matches header)
            /// </summary>
            public string FontName { get; set; } = string.Empty;

            /// <summary>
            /// Font filename from this record (usually matches header)
            /// </summary>
            public string FontFilename { get; set; } = string.Empty;

            /// <summary>
            /// Raw texture/bitmap data
            /// Size ~16996 bytes, might be:
            /// - 128x128 L8 (grayscale) = 16384 bytes + overhead
            /// - Compressed texture data
            /// - Cached glyph atlas
            /// </summary>
            public byte[] TextureData { get; set; } = new byte[0];
        }

        public SgnHeader Header { get; set; } = new();
        public List<SgnRecord> Records { get; set; } = new();

        /// <summary>
        /// Parse an SGN file from a stream
        /// </summary>
        public static SgnFile Parse(Stream stream)
        {
            using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);
            var sgn = new SgnFile();

            // Read header
            sgn.Header = ReadHeader(reader);

            // Read records from data section
            stream.Seek(DATA_SECTION_OFFSET, SeekOrigin.Begin);

            // The file contains repeating 360-byte records
            // Each record has: width (4) + offsets (12) + padding (344)
            // Within padding: font metrics + font name + font filename + texture data
            sgn.Records = ReadRecords(reader, stream.Length);

            return sgn;
        }

        private static SgnHeader ReadHeader(BinaryReader reader)
        {
            var header = new SgnHeader();

            // Read fixed header (16 bytes)
            header.Magic = reader.ReadUInt32();      // 0x00: should be 0x65
            header.Reserved = reader.ReadUInt32();   // 0x04: should be 0x00
            header.Width = reader.ReadUInt32();      // 0x08: usually 256
            header.Height = reader.ReadUInt32();     // 0x0C: usually 256

            // Packed SGN v101 has a flag byte before the face name.
            reader.BaseStream.Position = FONT_INFO_OFFSET;
            byte[] fontNameBuf = reader.ReadBytes(FONT_NAME_SIZE);
            header.FontName = ExtractNullTerminatedString(fontNameBuf);

            // Font filename at 0x51 (64 bytes)
            byte[] fontFileBuf = reader.ReadBytes(FONT_FILENAME_SIZE);
            header.FontFilename = ExtractNullTerminatedString(fontFileBuf);

            return header;
        }

        private static List<SgnRecord> ReadRecords(BinaryReader reader, long fileLength)
        {
            var records = new List<SgnRecord>();

            // Calculate how many records we can fit
            // Data section starts at 0x155, each record is 0x168 (360 bytes)
            long dataSize = fileLength - DATA_SECTION_OFFSET;
            int recordCount = (int)(dataSize / RECORD_SIZE);

            for (int i = 0; i < recordCount; i++)
            {
                try
                {
                    var record = ReadRecord(reader);
                    if (record != null && IsValidRecord(record))
                    {
                        records.Add(record);
                    }
                }
                catch (EndOfStreamException)
                {
                    break;
                }
            }

            return records;
        }

        /// <summary>
        /// Check if a record contains valid data (not all zeros or garbage)
        /// Most SGN files only have 1-2 valid records, rest are padding
        /// </summary>
        private static bool IsValidRecord(SgnRecord record)
        {
            // A valid record should have:
            // - Non-zero width
            // - Reasonable offsets (not extreme values indicating garbage)
            // - Optional: non-empty font name
            
            if (record.Width <= 0 || record.Width > 1000)
                return false;

            // Check for extreme values indicating memory garbage
            if (Math.Abs(record.OffsetX) > 10000 || Math.Abs(record.OffsetY) > 10000 || Math.Abs(record.OffsetZ) > 10000)
                return false;

            return true;
        }

        private static SgnRecord? ReadRecord(BinaryReader reader)
        {
            long startPos = reader.BaseStream.Position;
            byte[] recordData = new byte[RECORD_SIZE];

            int bytesRead = reader.Read(recordData, 0, RECORD_SIZE);
            if (bytesRead < RECORD_SIZE)
            {
                return null;
            }

            var record = new SgnRecord();

            // Parse offsets within record (first 16 bytes)
            record.Width = BitConverter.ToInt32(recordData, 0);
            record.OffsetX = BitConverter.ToInt32(recordData, 4);
            record.OffsetY = BitConverter.ToInt32(recordData, 8);
            record.OffsetZ = BitConverter.ToInt32(recordData, 12);
            record.FontMetrics = ExtractStringBuffer(recordData, FONT_METRICS_OFFSET, FONT_METRICS_SIZE);

            // Font info appears around offset 0x1C-0x24 in the record
            // Look for font name (typically at offset ~0x1C within record)
            // The data is: 
            //  - some count/marker (1 byte)
            //  - font name string (null-terminated)
            //  - padding
            //  - font filename

            // Search for recognizable start of font data (look for text)
            int fontDataStart = FindFontDataStart(recordData, 16);
            if (fontDataStart >= 0 && fontDataStart < recordData.Length - 1)
            {
                // Skip count/marker byte
                if (fontDataStart + 1 < recordData.Length)
                {
                    fontDataStart += 1; // skip marker
                }

                // Extract font name
                byte[] fontNameBuf = ExtractStringBuffer(recordData, fontDataStart, 64);
                record.FontName = ExtractNullTerminatedString(fontNameBuf);

                // Font filename usually follows, also 64 bytes
                int fontFileStart = fontDataStart + 64;
                if (fontFileStart + 64 <= recordData.Length)
                {
                    byte[] fontFileBuf = new byte[64];
                    Array.Copy(recordData, fontFileStart, fontFileBuf, 0, 64);
                    record.FontFilename = ExtractNullTerminatedString(fontFileBuf);
                }
            }

            // Rest of data is texture or cached glyph data
            record.TextureData = recordData;

            return record;
        }

        /// <summary>
        /// Find the start of font data within a record by looking for ASCII text
        /// </summary>
        private static int FindFontDataStart(byte[] data, int searchStart)
        {
            // Look for "Atmosp", "Arial", "Times", etc. (common font names)
            for (int i = searchStart; i < data.Length - 4; i++)
            {
                // Look for uppercase letters followed by lowercase (typical font name start)
                if (data[i] >= 0x41 && data[i] <= 0x5A &&  // Uppercase A-Z
                    data[i + 1] >= 0x61 && data[i + 1] <= 0x7A) // lowercase a-z
                {
                    return i - 1; // Return position before marker byte
                }
            }
            return -1;
        }

        /// <summary>
        /// Extract a fixed-size buffer from data
        /// </summary>
        private static byte[] ExtractStringBuffer(byte[] data, int offset, int size)
        {
            if (offset < 0 || offset + size > data.Length)
            {
                return new byte[size];
            }

            byte[] buffer = new byte[size];
            Array.Copy(data, offset, buffer, 0, size);
            return buffer;
        }

        /// <summary>
        /// Extract null-terminated ASCII string from buffer
        /// </summary>
        private static string ExtractNullTerminatedString(byte[] buffer)
        {
            int length = 0;
            while (length < buffer.Length && buffer[length] != 0)
            {
                length++;
            }

            if (length == 0)
            {
                return string.Empty;
            }

            return Encoding.ASCII.GetString(buffer, 0, length);
        }

        /// <summary>
        /// Get summary information about this sign
        /// </summary>
        public string GetInfo()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"SGN File Info:");
            sb.AppendLine($"  Magic: 0x{Header.Magic:X} (expected 0x65)");
            sb.AppendLine($"  Dimensions: {Header.Width} x {Header.Height}");
            sb.AppendLine($"  Font: {Header.FontName}");
            sb.AppendLine($"  Font File: {Header.FontFilename}");
            sb.AppendLine($"  Records: {Records.Count}");

            for (int i = 0; i < Records.Count; i++)
            {
                var record = Records[i];
                sb.AppendLine($"  Record {i}:");
                sb.AppendLine($"    Position: ({record.OffsetX}, {record.OffsetY}, {record.OffsetZ})");
                sb.AppendLine($"    Width: {record.Width}");
                sb.AppendLine($"    Font: {record.FontName}");
                sb.AppendLine($"    Data Size: {record.TextureData.Length} bytes");
            }

            return sb.ToString();
        }
    }
}
