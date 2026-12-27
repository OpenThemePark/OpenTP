namespace OpenTP;

public partial class TextureFile
{
	struct TextureFileData
	{
		public TextureFlags Flags { get; set; }
		public byte HeaderByte1 { get; set; }
		// Some 32-bit WCTs have byte 1 clear despite carrying a separate alpha block.
		public bool HasAlphaChannel => AlphaChunkSize > 0;
		public byte BitsPerPixel { get; set; }
		public byte Version { get; set; }

		public short Width { get; set; }
		public short Height { get; set; }
		public short YChannelQuantizationScale { get; set; }
		public short CbChannelQuantizationScale { get; set; }
		public short CrChannelQuantizationScale { get; set; }
		public short AChannelQuantizationScale { get; set; }

		public int ColorChunkSize { get; set; }
		public int AlphaChunkSize { get; set; }

		public int Checksum { get; set; }

		public byte[] ColorChunk { get; set; }
		public byte[] AlphaChunk { get; set; }
	}
}
