using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using OpenTP;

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
	public static string? ObjectSign(int id) => ObjectSignNames.Lookup(id, _objectNames, _objectNamesFromWorld);
	private static bool _objectNamesFromWorld;
	private static string?[] _worldStrings = Array.Empty<string?>();
	private static readonly Dictionary<string, string?[]> PersonnelTables = new();
	internal static string Personnel( string table, int id )
		=> PersonnelTables.TryGetValue( table, out var entries ) && (uint)id < (uint)entries.Length
			? entries[id]?.Replace( '\n', ' ' ).Trim() ?? "" : "";

	/// <summary>
	/// A table entry to be wrapped by its window: these texts separate their words with the
	/// line break code, so only a doubled one starts a new paragraph.
	/// </summary>
	internal static string Letter( string table, int id )
		=> PersonnelTables.TryGetValue( table, out var entries ) && (uint)id < (uint)entries.Length
			? Flow( entries[id] ?? "" ) : "";

	/// <summary>An interface string on one line, for captions.</summary>
	internal static string Line( int index ) => Get( index ).Replace( '\n', ' ' ).Trim();

	internal static string Flow( string text )
		=> System.Text.RegularExpressions.Regex.Replace( text.Trim(), "(?<!\n)\n(?!\n)", " " );

	private static string?[] _monthNames = Array.Empty<string?>();
	private static readonly Dictionary<string, string?[]> _staffNames = new();
	/// <summary>Entry of a staff name table such as GUARD_NAMES.str.</summary>
	public static string StaffName( string table, int index )
		=> _staffNames.TryGetValue( table, out var names ) && (uint)index < (uint)names.Length
			? names[index] ?? $"{table} {index}" : $"{table} {index}";
	/// <summary>Short month name of MONTHS.str, 0 = January.</summary>
	public static string Month( int zeroBased )
		=> (uint)zeroBased < (uint)_monthNames.Length && _monthNames[zeroBased] is { } name
			? name : $"{zeroBased + 1:00}";

	/// <summary>
	/// Load the tables for the given language. Must be called after GameData.Activate().
	/// The interface is Theme Park Inc's, so UITEXT indices are Inc's in every park; park
	/// content (object and staff names) comes from the mounted game.
	/// </summary>
	public static void Load( GameLanguage lang )
	{
		_loaded  = false;
		_objectNames = Array.Empty<string?>();
		PersonnelTables.Clear();
		_monthNames = Array.Empty<string?>();
		_staffNames.Clear();
		_strings = Array.Empty<string?>();
		_worldStrings = Array.Empty<string?>();

		var active = GameData.Active;
		const GameTitle ui = GameTitle.Inc;

		// Inc indices never address a World table directly. Keep the known
		// translations and the active park's catalogue even without Inc.
		if ( GameData.Has( ui ) )
			_strings = ReadUiText( ui, lang );
		if ( active == GameTitle.World )
			_worldStrings = ReadUiText( GameTitle.World, lang );
		_loaded = _strings.Length != 0 || _worldStrings.Length != 0;

		foreach ( string name in new[] { "PROMOTIONLEVELS", "OPERATION", "THEMENAMES", "MISSION_DESC", "OBJECTIVE_COMPLETE", "ABILITIES",
			"CHALLENGE_TITLES", "CHALLENGE_SPECIFIC", "CHALLENGE_GENERIC", "TAG_SYSTEM",
			"STAFF_TYPES", "STAFFSTATES", "KIDSTATES", "LOANNAMES", "THOUGHTS" } )
			if ( ReadTable( ui, lang, name ) is { } entries )
				PersonnelTables[name] = entries;
		_monthNames = ReadTable( ui, lang, "MONTHS" ) ?? Array.Empty<string?>();

		var content = active;
		// Catalogue descriptions belong to the park's own game.
		if ( ReadTable( content, lang, "OBJECT_DESC" ) is { } descriptions )
			PersonnelTables["OBJECT_DESC"] = descriptions;
		_objectNamesFromWorld = content == GameTitle.World;
		_objectNames = ReadTable( content, lang, "OBJECT_NAMES" ) ?? Array.Empty<string?>();
		foreach ( string names in new[] { "HANDYMAN", "MECHANIC", "ENTERTAINER", "GUARD", "RESEARCHER", "GARDENER" } )
			// Theme Park World has no gardeners: the other game's table stands in.
			if ( (ReadTable( content, lang, $"{names}_NAMES" )
				?? ReadTable( content == GameTitle.Inc ? GameTitle.World : GameTitle.Inc, lang, $"{names}_NAMES" )) is { } entries )
				_staffNames[names] = entries;

		GD.Print( $"[UiText] Loaded {_strings.Length} UITEXT strings from {ui}, content from {content}, for {lang}." );
	}

	/// <summary>
	/// Returns the decoded string at the given Theme Park Inc index, or "[index]" if not available.
	/// </summary>
	public static string Get( int index )
	{
		if ( !_loaded )
			return $"[{index}]";
		// Theme Park World worded some lines differently: it has mechanics, not engineers.
		if ( WorldIndices.TryGetValue( index, out int own ) && (uint)own < (uint)_worldStrings.Length && _worldStrings[own] is { } text )
			return text;
		if ( _strings.Length == 0 && _worldStrings.Length > 0 )
		{
			// Captions local to the port when the installed game has no Inc UI table.
			bool fr = GameOptions.Language == GameLanguage.French;
			return index switch
			{
				37 => fr ? "Niveau initial" : "Base level",
				105 => fr ? "Embauchez un chercheur." : "Hire a researcher.",
				123 => fr ? "Coût mensuel" : "Monthly running cost",
				UiString.ResearchWorkRate => fr ? "Cadence" : "Work rate",
				UiString.HireCleaners => fr ? "Agents d’entretien" : "Cleaners",
				UiString.HireEngineers => fr ? "Mécaniciens" : "Mechanics",
				UiString.HireEntertainers => fr ? "Animateurs" : "Entertainers",
				UiString.HireGuards => fr ? "Agents de sécurité" : "Guards",
				UiString.HireScientists => fr ? "Chercheurs" : "Researchers",
				UiString.Balance => fr ? "Solde" : "Balance",
				UiString.ColCandidateName => fr ? "Candidat" : "Candidate",
				UiString.ColMonthlyWage => fr ? "Salaire mensuel" : "Monthly wage",
				UiString.HireNoneAvailable => fr ? "Aucun candidat disponible" : "No candidates available",
				UiString.HireNeedResearchLab => fr ? "Construisez un laboratoire" : "Build a research lab",
				_ => $"[{index}]",
			};
		}
		if ( (uint)index >= (uint)_strings.Length )
			return $"[{index}]";
		return _strings[index] ?? $"[{index}]";
	}

	// UITEXT index in Theme Park Inc to the same line in Theme Park World.
	private static readonly Dictionary<int, int> WorldIndices = new()
	{
		// World UITEXT groups the ride statistics at 17–23. The amount
		// represented by Inc 123 has no matching line in this group.
		[117] = 17, [118] = 19, [119] = 20, [120] = 21, [121] = 22,
		[122] = 46, [124] = 23, [UiString.ResearchLab] = 184,
		[932] = 426, [935] = 52, [936] = 427, [937] = 428, [938] = 429,
		[939] = 430, [940] = 431,
		[214] = 140, [240] = 108,
		[879] = 369, [880] = 370, [881] = 371, [882] = 372,
		[891] = 381, [892] = 382, [893] = 383, [894] = 384,
		[895] = 385, [898] = 388, [899] = 389, [900] = 390,
	};

	/// <summary>A game's copy of a language file, in the closest language that game has.</summary>
	private static (byte[] Data, char[] Table)? ReadLanguageFile( GameTitle title, GameLanguage lang, string file )
	{
		if ( GameData.DataDirectory( title ) is not { } data )
			return null;

		foreach ( var folder in new[] { LangFolder( lang ), "English", "French" } )
		{
			var path = GameFolders.Resolve( data, $"Language/{folder}/{file}" );
			var table = GameFolders.Resolve( data, $"Language/{folder}/MBToUni.dat" );
			if ( !File.Exists( path ) || !File.Exists( table ) )
				continue;
			return ParseMbToUni( File.ReadAllBytes( table ) ) is { } chars ? (File.ReadAllBytes( path ), chars) : null;
		}
		return null;
	}

	internal static string?[]? ReadTable( GameTitle title, GameLanguage lang, string name )
		=> ReadLanguageFile( title, lang, $"{name}.str" ) is { } file ? ParseBfst( file.Data, file.Table ) : null;

	private static string?[] ReadUiText( GameTitle title, GameLanguage lang )
	{
		if ( ReadLanguageFile( title, lang, "UITEXT.str" ) is not var (uitextData, table) )
		{
			GD.PrintErr( $"[UiText] No UITEXT.str for {title}." );
			return Array.Empty<string?>();
		}

		var strings = ParseBfst( uitextData, table );
		// UITEXT 27 alternates numbered arguments and word-aligned literal segments.
		if ( title == GameTitle.Inc && strings.Length > 28 )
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
			strings[27] = text.ToString();
		}
		return strings;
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

			// Three bytes: briefings and advisor texts run past 255 characters.
			int charCount = data[recStart + 1] | data[recStart + 2] << 8 | data[recStart + 3] << 16;
			int payloadStart = recStart + 4;

			if ( payloadStart + charCount > data.Length )
				charCount = data.Length - payloadStart;

			var text = new System.Text.StringBuilder( DecodeBytes( data, payloadStart, charCount, table ) );

			// Further segments: a number to insert (type 2) or more words (type 1), word aligned.
			int end = i + 1 < (int)numStrings ? 12 + (int)BitConverter.ToUInt32( data, 12 + (i + 1) * 4 ) : data.Length;
			for ( int p = payloadStart + ((charCount + 3) & ~3); p + 4 <= end && end <= data.Length; )
			{
				int n = data[p + 1] | data[p + 2] << 8 | data[p + 3] << 16;
				if ( data[p] == 2 ) { text.Append( $"{{{n}}}" ); p += 4; }
				else if ( data[p] == 1 && p + 4 + n <= end )
				{
					text.Append( DecodeBytes( data, p + 4, n, table ) );
					p += 4 + ((n + 3) & ~3);
				}
				else break;
			}
			result[i] = text.ToString();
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
