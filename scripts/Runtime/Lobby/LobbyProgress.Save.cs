using Godot;
using OpenTP.Simulation.World;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

public static partial class LobbyProgress
{
	private sealed record Profile( int Version, WorldTicketBook Book, string[] Revealed );
	private static WorldTicketBook _book = new();
	private static string? _file;
	private static bool _readOnly;
	private static int? _debugKeys;
	private static int _debugTickets;
	internal static bool CanSpend { get; set; }
	internal static int Local( string park ) => _book.Local( park );

	// Lifetime progress belongs to the player, independently of any one saved park.
	// Keep the existing one starting key. World adds the profile bonus after dividing
	// earned tickets by three (005af680). The debug override is never serialized.
	internal static void SelectProfile( string? directory )
	{
		string? path = directory == null ? null : Path.Combine( directory, "world-tickets.json" );
		CanSpend = false;
		if ( _file == path ) return;
		_file = path;
		_readOnly = false;
		_book = new();
		_debugTickets = 0;
		_debugKeys = null;
		Revealed.Clear();
		DebugRevealed.Clear();
		if ( path == null || !File.Exists( path ) ) return;
		try
		{
			var data = JsonSerializer.Deserialize<Profile>( File.ReadAllText( path ) );
			if ( data is not { Version: 1, Book: not null, Revealed: not null } || !data.Book.Valid() ||
				data.Revealed.Any( string.IsNullOrWhiteSpace ) || data.Revealed.Length > data.Book.Spent ||
				data.Revealed.Distinct( StringComparer.OrdinalIgnoreCase ).Count() != data.Revealed.Length )
				throw new InvalidDataException( "Invalid World ticket profile." );
			_book = data.Book;
			Revealed.UnionWith( data.Revealed );
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException )
		{
			_readOnly = true;
			GD.PushWarning( $"[World] Keeping the unreadable ticket profile untouched. {ex.Message}" );
		}
	}

	internal static bool Award( string park, int flags, WorldTicketScan scan = default )
		=> Commit( scan.Award( _book, park, flags ) );

	private static bool Commit( WorldTicketBook next, string? unlock = null )
	{
		if ( next == _book || _file == null || _readOnly ) return false;
		try
		{
			string temporary = _file + "." + Guid.NewGuid().ToString( "N" ) + ".tmp";
			Directory.CreateDirectory( Path.GetDirectoryName( _file )! );
			var items = unlock == null ? Revealed.ToArray() : Revealed.Append( unlock ).ToArray();
			File.WriteAllText( temporary, JsonSerializer.Serialize( new Profile( 1, next, items ) ) );
			File.Move( temporary, _file, true );
			_book = next;
			if ( unlock != null ) Revealed.Add( unlock );
			return true;
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException )
		{
			GD.PushWarning( $"[World] Cannot save ticket progress. {ex.Message}" );
			return false;
		}
	}
}
