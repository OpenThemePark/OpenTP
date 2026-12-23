using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

internal sealed record PersonnelSummary( string Park, int Tickets, int Mission, int Rank, Dictionary<string, int?> Progress )
{
	// Game.exe 74d110 / 74d840 (v12), 74fef0 (per-theme records), 7753e0 (profile).
	internal static PersonnelSummary? Read( string path )
	{
		using var reader = new BinaryReader( File.OpenRead( path ) );
		if ( reader.BaseStream.Length < 4481 ) return null;
		string park = reader.ReadInt32() switch { 0 => "arabian", 1 => "science", 2 => "water", _ => "" };
		if ( park == "" || reader.ReadInt32() != 12 ) return null;
		int tickets = reader.ReadInt32();
		reader.BaseStream.Position = 4136;
		int mission = reader.ReadInt32(), rank = reader.ReadInt32();
		reader.BaseStream.Position = 4405;
		if ( reader.ReadUInt32() != 0x53544154 ) return null; // TATS
		reader.BaseStream.Position = 4469;
		if ( reader.ReadUInt32() != 0x41544d41 ) return null; // AMTA
		int count = reader.ReadInt32();
		if ( count is < 0 or > 4 ) return null;
		var progress = new Dictionary<string, int?>( StringComparer.OrdinalIgnoreCase );
		for ( int i = 0; i < count; i++ )
		{
			int length = reader.ReadInt32();
			if ( length is < 1 or > 32 ) return null;
			string name = Encoding.ASCII.GetString( reader.ReadBytes( length ) );
			long start = reader.BaseStream.Position;
			reader.BaseStream.Position = start + 198;
			bool available = reader.ReadBoolean();
			reader.BaseStream.Position = start + 206;
			int done = reader.ReadInt32();
			progress[name] = available ? done : null;
			reader.BaseStream.Position = start + 215;
		}
		if ( reader.ReadUInt32() != 0x5448454d ) return null; // MEHT
		return new( park, tickets, mission, rank == 0 ? 1 : rank, progress );
	}
}
