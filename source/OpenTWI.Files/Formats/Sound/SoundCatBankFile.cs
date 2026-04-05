using System.Text;

namespace OpenTPW;

/// <summary>
/// Parser for cat_*BANK.map files — maps a sound category to SDT archive paths.
/// Format documented at https://github.com/ufdada/dk2-tools (bank_struct.bt).
///
/// Binary layout (all LE):
///   uint32[4]  checksums  (magic validation)
///   uint32     not_used1
///   uint32     not_used2
///   uint32     count
///   count × 11 bytes  entry headers  { uint32 nulled, uint32 unknown_1, uint16 unknown_2, uint8 unknown_3 }
///   count × archive   archive names  { int32 length, char[length] name (null-terminated) }
///
/// Entry headers and archive names are stored in TWO SEPARATE ARRAYS, not interleaved.
/// </summary>
public sealed class SoundCatBankFile : BaseFormat
{
	public static readonly uint[] MagicChecksums = { 0xE9612C01, 0x11D231D0, 0xA00009B4, 0x03F293C9 };

	public bool IsValid { get; private set; }
	public BankMapEntry[] Entries { get; private set; } = Array.Empty<BankMapEntry>();

	public SoundCatBankFile( Stream stream ) { ReadFromStream( stream ); }

	protected override void ReadFromStream( Stream stream )
	{
		using var br = new BinaryReader( stream, Encoding.ASCII, leaveOpen: true );

		// ── Header ────────────────────────────────────────────────────────────
		var c0 = br.ReadUInt32();
		var c1 = br.ReadUInt32();
		var c2 = br.ReadUInt32();
		var c3 = br.ReadUInt32();
		IsValid = c0 == MagicChecksums[0] && c1 == MagicChecksums[1]
		       && c2 == MagicChecksums[2] && c3 == MagicChecksums[3];

		/*uint notUsed1 =*/ br.ReadUInt32();
		/*uint notUsed2 =*/ br.ReadUInt32();

		var count = (int)br.ReadUInt32();
		Entries = new BankMapEntry[count];

		// ── Entry headers (count × 11 bytes, all read before any archive names) ──
		for ( int i = 0; i < count; i++ )
		{
			Entries[i] = new BankMapEntry
			{
				Nulled   = br.ReadUInt32(),
				Unknown1 = br.ReadUInt32(),
				Unknown2 = br.ReadUInt16(),
				Unknown3 = br.ReadByte(),
			};
		}

		// ── Archive name array (count entries, sequential) ────────────────────
		for ( int i = 0; i < count; i++ )
		{
			var nameLen = br.ReadInt32();
			var nameBytes = nameLen > 0 ? br.ReadBytes( nameLen ) : Array.Empty<byte>();
			Entries[i].ArchivePath = Encoding.ASCII.GetString( nameBytes ).TrimEnd( '\0' );
		}
	}
}

public sealed class BankMapEntry
{
	public uint   Nulled;
	public uint   Unknown1;
	public ushort Unknown2;
	public byte   Unknown3;
	/// <summary>
	/// Backslash-separated path relative to the level folder, e.g. "Sound\Ambient".
	/// Append ".sdt" to get the SDT archive filename.
	/// </summary>
	public string ArchivePath = string.Empty;
}
