using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>A challenge of Challenges.sam.</summary>
public sealed record ParkChallenge( int Id, int Sender, int Days, int Preparation, int Target, int SecondTarget,
	int Object, int Cash, int GoldenTickets, int Mission, int Script )
{
	public int Type { get; init; }
	public int Trigger { get; init; }
	public int MinDays { get; init; }
	public int MaxDays { get; init; }
	public int Delay { get; init; }
	public bool CheckAtEndOnly { get; init; }
	/// <summary>PromoGiven: the promotion level winning it brings, or zero.</summary>
	public int Promotion { get; init; }
	/// <summary>SharePrize: company shares winning it brings.</summary>
	public int Shares { get; init; }

	// The offer message of each script (Game.exe:009cd144) and the base cue of that message. The
	// directors' 86 clips are SP_1022 to SP_1107, their cues 902 to 987: each director has the
	// lines shared by all their challenges first, then one offer clip per challenge.
	private static readonly int[] OfferCue =
	{
		973, 914, 915, 934, 986, 916, 935, 917, 918, 974, 919, 958, 936, 975, 937,
		920, 938, 987, 939, 940, 959, 941, 976, 942, 943, 944, 945, 977, 960, 921,
	};

	private const int DirectorClips = 120;

	/// <summary>The clip the sender reads the offer with, or zero.</summary>
	public int Speech => Script >= 1 && Script <= OfferCue.Length ? OfferCue[Script - 1] + DirectorClips : 0;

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
				Value( "GTPrize" ), Value( "MissionNeededToActivate" ), Value( "ScriptIndex" ) )
			{
				Type = Value( "Type" ), Trigger = Value( "TriggerData" ), MinDays = Value( "MinDaysTilTrigger" ),
				MaxDays = Value( "MaxDaysTilTrigger" ), Delay = Value( "DaysDelay" ), CheckAtEndOnly = Value( "CheckAtEndOnly" ) != 0,
				Promotion = Value( "PromoGiven" ),
				Shares = Value( "SharePrize" ),
			};
		} ).ToList();
	}
}
