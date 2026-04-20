using System;
using System.Collections.Generic;
using System.IO;

namespace OpenTP.FileTools;

internal static class SpeechTrackCatalog
{
	private static readonly Lazy<IReadOnlyDictionary<string, SpeechTrackInfo>> Entries = new( LoadEntries );

	public static bool TryGet( string? trackName, out SpeechTrackInfo info )
	{
		info = default;
		if ( string.IsNullOrWhiteSpace( trackName ) )
			return false;

		return Entries.Value.TryGetValue( NormalizeTrackName( trackName ), out info );
	}

	private static IReadOnlyDictionary<string, SpeechTrackInfo> LoadEntries()
	{
		var entries = new Dictionary<string, SpeechTrackInfo>( StringComparer.OrdinalIgnoreCase );
		var csvPath = GetCatalogPath();
		if ( !File.Exists( csvPath ) )
			return entries;

		foreach ( var line in File.ReadLines( csvPath ) )
		{
			if ( string.IsNullOrWhiteSpace( line ) )
				continue;

			var parts = line.Trim().Split( ';', 4, StringSplitOptions.None );
			if ( parts.Length < 4 )
				continue;

			if ( parts[0].Equals( "SOUND FILE", StringComparison.OrdinalIgnoreCase ) )
				continue;

			var key = NormalizeTrackName( parts[0] );
			if ( key.Length == 0 )
				continue;

			entries[key] = new SpeechTrackInfo(
				parts[1].Trim(),
				parts[2].Trim(),
				parts[3].Trim() );
		}

		return entries;
	}

	private static string GetCatalogPath()
	{
		var solutionDir = Path.GetFullPath( Path.Combine(
			AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		return Path.Combine( solutionDir, "content", "inc-speech-map.csv" );
	}

	private static string NormalizeTrackName( string value )
	{
		var normalized = Path.GetFileNameWithoutExtension( value.Trim() );
		return normalized.Replace( '-', '_' ).ToUpperInvariant();
	}
}

internal readonly record struct SpeechTrackInfo(
	string Speaker,
	string Description,
	string Category );
