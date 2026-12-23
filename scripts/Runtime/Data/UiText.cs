using System;
using System.Collections.Generic;
using System.IO;
using Godot;

/// <summary>
/// Parses and caches UITEXT.str (BFST format) using MBToUni.dat for character decoding.
///
/// BFST binary layout:
///   offset  0: magic "BFST" (4 bytes)
///   offset  4: charset_id (uint32)
///   offset  8: num_strings (uint32)
///   offset 12: offsets[num_strings] (uint32 each, relative to byte 12)
///   string records at (12 + offsets[i]):
///     byte 0: 0x01 validity marker
///     byte 1: char_count
///     byte 2-3: 0x00 0x00 (unused)
///     bytes 4..4+char_count-1: encoded characters (game multibyte encoding)
///
/// MBToUni.dat layout:
///   offset 0: "BFMU" magic
///   offset 4: two 0x00 bytes then uint16 count (little-endian)
///   offset 8: table[count] of uint16 Unicode codepoints (little-endian)
///   Decode: char = table[b - 1]  (1-based lookup)
///
/// Control codes:
///   0x0C = line break → '\n'
///   0x01 = UI decorator glyph → stripped
/// </summary>
public static class UiText
{
	private static string?[] _strings = Array.Empty<string?>();
	private static bool _loaded;
	private static string?[] _objectNames = Array.Empty<string?>();
	public static string? ObjectSign(int id) => ObjectSignNames.Lookup(id, _objectNames);
	private static readonly Dictionary<string, string?[]> PersonnelTables = new();
	internal static string Personnel( string table, int id )
		=> PersonnelTables.TryGetValue( table, out var entries ) && (uint)id < (uint)entries.Length
			? entries[id]?.Replace( '\n', ' ' ).Trim() ?? "" : "";

	private static string?[] _monthNames = Array.Empty<string?>();
	private static readonly Dictionary<string, string?[]> _staffNames = new();
	/// <summary>Entry of a staff name table such as GUARD_NAMES.str.</summary>
	public static string StaffName( string table, int index )
		=> _staffNames.TryGetValue( table, out var names ) && (uint)index < (uint)names.Length
			? names[index] ?? $"{table} {index}" : $"{table} {index}";
	/// <summary>Short month name of MONTHS.str, 0 = January.</summary>
	public static string Month( int zeroBased )
		=> (uint)zeroBased < (uint)_monthNames.Length ? _monthNames[zeroBased] ?? $"[{zeroBased}]" : $"[{zeroBased}]";

	/// <summary>
	/// Load UITEXT.str and MBToUni.dat for the given language.
	/// Must be called after TpiLoader.Init().
	/// </summary>
	public static void Load( GameLanguage lang )
	{
		_loaded  = false;
		_objectNames = Array.Empty<string?>();
		PersonnelTables.Clear();
		_monthNames = Array.Empty<string?>();
		_staffNames.Clear();
		_strings = Array.Empty<string?>();

		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		if ( fs == null )
		{
			GD.PrintErr( "[UiText] FileSystem not initialised — call TpiLoader.Init() first." );
			return;
		}

		string langFolder = LangFolder( lang );
		string mbPath     = $"Language/{langFolder}/MBToUni.dat";
		string uitextPath = $"Language/{langFolder}/UITEXT.str";

		byte[] mbData;
		byte[] uitextData;

		try
		{
			mbData     = fs.ReadAllBytes( mbPath );
			uitextData = fs.ReadAllBytes( uitextPath );
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[UiText] Failed to load files for language '{lang}': {ex.Message}" );
			return;
		}

		var table = ParseMbToUni( mbData );
		if ( table == null )
			return;

		_strings = ParseBfst( uitextData, table );
		foreach ( string name in new[] { "PROMOTIONLEVELS", "OPERATION", "THEMENAMES" } )
		{
			try { PersonnelTables[name] = ParseBfst( fs.ReadAllBytes( $"Language/{langFolder}/{name}.str" ), table ); }
			catch ( System.IO.IOException ) { }
		}
		// UITEXT 27 alternates numbered arguments and word-aligned literal segments.
		if ( _strings.Length > 28 && _strings[27] == "" )
		{
			int start = 12 + BitConverter.ToInt32( uitextData, 12 + 27 * 4 );
			int end = 12 + BitConverter.ToInt32( uitextData, 12 + 28 * 4 );
			var text = new System.Text.StringBuilder();
			for ( int p = start + 4; p + 4 <= end && end <= uitextData.Length; )
			{
				int n = uitextData[p + 1];
				if ( uitextData[p] == 2 ) { text.Append( $"{{{n - 1}}}" ); p += 4; }
				else if ( uitextData[p] == 1 && p + 4 + n <= end )
				{
					text.Append( DecodeBytes( uitextData, p + 4, n, table ) );
					p += 4 + ((n + 3) & ~3);
				}
				else break;
			}
			_strings[27] = text.ToString();
		}
		_loaded  = true;
		try { _objectNames = ParseBfst(fs.ReadAllBytes($"Language/{langFolder}/OBJECT_NAMES.str"), table); }
		catch (Exception ex) { GD.PushWarning($"OBJECT_NAMES: {ex.Message}"); }
		try { _monthNames = ParseBfst(fs.ReadAllBytes($"Language/{langFolder}/MONTHS.str"), table); }
		catch (Exception ex) { GD.PushWarning($"MONTHS: {ex.Message}"); }
		foreach (string names in new[] { "HANDYMAN", "MECHANIC", "ENTERTAINER", "GUARD", "RESEARCHER", "GARDENER" })
		{
			try { _staffNames[names] = ParseBfst(fs.ReadAllBytes($"Language/{langFolder}/{names}_NAMES.str"), table); }
			catch (Exception ex) { GD.PushWarning($"{names}_NAMES: {ex.Message}"); }
		}
		GD.Print( $"[UiText] Loaded {_strings.Length} UITEXT strings for {lang}." );
	}

	/// <summary>
	/// Returns the decoded string at the given index, or "[index]" if not available.
	/// </summary>
	public static string Get( int index )
	{
		if ( !_loaded )
			return $"[{index}]";
		if ( (uint)index >= (uint)_strings.Length )
			return $"[{index}]";
		return _strings[index] ?? $"[{index}]";
	}

	/// <summary>
	/// Returns the decoded string split on '\n'. Useful for multi-line labels.
	/// </summary>
	public static string[] GetLines( int index )
		=> Get( index ).Split( '\n', StringSplitOptions.None );

	// ─── Private helpers ────────────────────────────────────────────────────

	internal static string LangFolder( GameLanguage lang ) => lang switch
	{
		GameLanguage.English => "English",
		GameLanguage.French  => "French",
		GameLanguage.Dutch   => "Dutch",
		GameLanguage.German  => "German",
		GameLanguage.Swedish => "Swedish",
		_                    => "English",
	};

	/// <summary>Parse MBToUni.dat; returns null on error.</summary>
	private static char[]? ParseMbToUni( byte[] data )
	{
		if ( data.Length < 8 )
		{
			GD.PrintErr( "[UiText] MBToUni.dat too short." );
			return null;
		}

		// magic "BFMU"
		if ( data[0] != 'B' || data[1] != 'F' || data[2] != 'M' || data[3] != 'U' )
		{
			GD.PrintErr( "[UiText] MBToUni.dat: bad magic." );
			return null;
		}

		// bytes 4-5: 0x00 0x00; bytes 6-7: count (little-endian uint16)
		int count = data[6] | ( data[7] << 8 );
		if ( data.Length < 8 + count * 2 )
		{
			GD.PrintErr( $"[UiText] MBToUni.dat: expected {count} entries but file is too short." );
			return null;
		}

		var table = new char[count];
		for ( int i = 0; i < count; i++ )
		{
			int cp = data[8 + i * 2] | ( data[8 + i * 2 + 1] << 8 );
			table[i] = (char)cp;
		}

		return table;
	}

	/// <summary>Parse BFST file; returns decoded string array.</summary>
	private static string?[] ParseBfst( byte[] data, char[] table )
	{
		if ( data.Length < 12 )
		{
			GD.PrintErr( "[UiText] UITEXT.str too short." );
			return Array.Empty<string?>();
		}

		// offset 8: num_strings
		uint numStrings = BitConverter.ToUInt32( data, 8 );
		if ( numStrings > 0x10000 )
		{
			GD.PrintErr( $"[UiText] Implausible string count {numStrings}." );
			return Array.Empty<string?>();
		}

		int headerEnd = 12 + (int)numStrings * 4;
		if ( data.Length < headerEnd )
		{
			GD.PrintErr( "[UiText] UITEXT.str offset table truncated." );
			return Array.Empty<string?>();
		}

		var result = new string?[numStrings];
		for ( int i = 0; i < (int)numStrings; i++ )
		{
			uint relOffset = BitConverter.ToUInt32( data, 12 + i * 4 );
			int  recStart  = 12 + (int)relOffset;

			if ( recStart >= data.Length )
				continue;

			byte validity = data[recStart];
			if ( validity != 0x01 )
				continue;

			if ( recStart + 1 >= data.Length )
				continue;

			int charCount = data[recStart + 1];
			int payloadStart = recStart + 4;

			if ( payloadStart + charCount > data.Length )
				charCount = data.Length - payloadStart;

			result[i] = DecodeBytes( data, payloadStart, charCount, table );
		}

		return result;
	}

	private static string DecodeBytes( byte[] data, int start, int count, char[] table )
	{
		var sb = new System.Text.StringBuilder( count );
		for ( int j = 0; j < count; j++ )
		{
			byte b = data[start + j];
			if ( b == 0x0C )
			{
				sb.Append( '\n' );
			}
			else if ( b == 0x01 )
			{
				// UI decorator glyph — strip
			}
			else if ( b >= 1 && b <= table.Length )
			{
				sb.Append( table[b - 1] );
			}
			// else: unknown byte, skip
		}
		return sb.ToString();
	}
}
