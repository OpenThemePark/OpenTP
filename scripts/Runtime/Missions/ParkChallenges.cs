using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>A challenge of Challenges.sam. Challenges are shown, not yet played.</summary>
public sealed record ParkChallenge( int Id, int Sender, int Days, int Preparation, int Target, int SecondTarget,
	int Object, int Cash, int GoldenTickets, int Mission )
{
	/// <summary>The park of the object the challenge names, or null when any park will do.</summary>
	public string? Park => (Object / 1000) switch { 1 => "science", 2 => "water", 3 => "arabian", _ => null };
}

public static class ParkChallenges
{
	public static IReadOnlyList<ParkChallenge> Load()
	{
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		if ( !fs.FileExists( "Challenges.sam" ) )
			return Array.Empty<ParkChallenge>();

		var challenges = new Dictionary<int, Dictionary<string, int>>();
		var text = Encoding.ASCII.GetString( fs.ReadAllBytes( "Challenges.sam" ) );
		foreach ( Match line in Regex.Matches( text, @"(?m)^Challenges\[(\d+)\]\.(\w+)[ \t]+(-?\d+)" ) )
		{
			int id = int.Parse( line.Groups[1].Value );
			if ( !challenges.TryGetValue( id, out var values ) )
				challenges[id] = values = new( StringComparer.OrdinalIgnoreCase );
			values[line.Groups[2].Value] = int.Parse( line.Groups[3].Value );
		}

		return challenges.OrderBy( c => c.Key ).Select( c =>
		{
			int Value( string key ) => c.Value.GetValueOrDefault( key );
			return new ParkChallenge( c.Key, Value( "Sender" ), Value( "TargetTime" ), Value( "GracePeriodLimit" ),
				Value( "TargetVal" ), Value( "TargetVal2" ), Value( "TargetObj" ), Value( "CashPrize" ),
				Value( "GTPrize" ), Value( "MissionNeededToActivate" ) );
		} ).ToList();
	}
}
