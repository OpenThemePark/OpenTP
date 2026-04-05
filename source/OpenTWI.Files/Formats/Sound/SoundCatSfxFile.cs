using System.Text;

namespace OpenTPW;

/// <summary>
/// Parser for cat_*SFX.map files — maps sound effect indices to SDT positions
/// with spatial audio parameters (min/max distance, scale).
/// Format documented at https://github.com/ufdada/dk2-tools (sfx_struct.bt).
/// </summary>
public sealed class SoundCatSfxFile : BaseFormat
{
	public static readonly uint[] MagicChecksums = { 0xE9612C00, 0x11D231D0, 0xB00009B4, 0x03F293C9 };

	public bool IsValid { get; private set; }
	public SfxEntry[] Entries { get; private set; } = Array.Empty<SfxEntry>();

	public SoundCatSfxFile( Stream stream ) { ReadFromStream( stream ); }

	protected override void ReadFromStream( Stream stream )
	{
		using var br = new BinaryReader( stream, Encoding.ASCII, leaveOpen: true );

		var c0 = br.ReadUInt32();
		var c1 = br.ReadUInt32();
		var c2 = br.ReadUInt32();
		var c3 = br.ReadUInt32();
		IsValid = c0 == MagicChecksums[0] && c1 == MagicChecksums[1]
		       && c2 == MagicChecksums[2] && c3 == MagicChecksums[3];

		/*uint unknown1 =*/ br.ReadUInt32();
		/*uint unknown2 =*/ br.ReadUInt32();

		var entryCount = br.ReadUInt32();
		Entries = new SfxEntry[entryCount];

		for ( int i = 0; i < entryCount; i++ )
		{
			var e = new SfxEntry();
			uint eeCount  = br.ReadUInt32();
			/*uint u1 =*/   br.ReadUInt32();
			/*ushort u2 =*/ br.ReadUInt16();
			/*ushort u3 =*/ br.ReadUInt16();
			e.MinDistance = br.ReadSingle();
			e.MaxDistance = br.ReadSingle();
			e.Scale       = br.ReadSingle();

			// Each EEntry is 20 bytes: index(4) + u1(4) + u2(4) + u3(4) + u4(2) + u5(2)
			e.SoundIndices = new uint[eeCount];
			for ( int j = 0; j < eeCount; j++ )
			{
				e.SoundIndices[j] = br.ReadUInt32();
				/*uint u1 =*/ br.ReadUInt32();
				/*uint u2 =*/ br.ReadUInt32();
				/*uint u3 =*/ br.ReadUInt32();
				/*ushort u4 =*/ br.ReadUInt16();
				/*ushort u5 =*/ br.ReadUInt16();
			}

			// Skip remaining data (EEEntries + Data items) — parsing not fully decoded
			Entries[i] = e;
		}
	}
}

public sealed class SfxEntry
{
	public float MinDistance;
	public float MaxDistance;
	public float Scale;
	/// <summary>SDT sound indices referenced by this entry.</summary>
	public uint[] SoundIndices = Array.Empty<uint>();
}
