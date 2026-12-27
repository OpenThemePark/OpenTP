using System;

namespace OpenTP.Simulation.Visitors;

/// <summary>PeepInfo.ThoughtBubble* of Standard.sam: what makes a need or a mood worth a bubble.</summary>
public sealed record ThoughtSettings(
	int Hungry = 80,
	int Thirsty = 80,
	int NeedTheLoo = 80,
	int Sick = 80,
	float Mess = 0.3f,
	int Happy = 80,
	int Unhappy = 20 );

/// <summary>
/// The thought of a person (00638960, 006388f0). A thought is also its line in THOUGHTS.str;
/// the object holding it keeps the last one, and shows its bubble for a short while.
/// </summary>
public static class NativeThought
{
	public const int Hungry = 1, Thirsty = 2, HungryAndThirsty = 3, NeedTheLoo = 4, Great = 5, Disliked = 6,
		Dirty = 7, Happy = 9, Unhappy = 11, Bored = 12, Angry = 13, Unwell = 14, Scared = 15, QueueTooLong = 16,
		Lost = 17, Complaint = 18, Mischief = 21;

	// The animation of the thoughts sheets (Spr_tb, then Spr_tc) each case of the switch plays.
	private static readonly int[] Frames =
		[8, 9, 10, 14, 11, 12, 15, 0, 1, 2, 3, 5, 4, 6, 7, 13, 16, 17, 18, 19, 20, 24, 25, 21, 23, 27, 26, 22, 29, 28];

	/// <summary>The bubble picture of a thought, or -1.</summary>
	public static int Frame( int thought ) => thought >= 1 && thought <= Frames.Length ? Frames[thought - 1] : -1;

	/// <summary>Turns that must have passed since the last bubble.</summary>
	public static uint Gap( int thought ) => thought switch
	{
		>= 1 and <= 4 or 7 or 14 => 20,
		>= 8 and <= 11 or 22 => 60,
		23 => 40,
		_ => 0,
	};

	// 00638960.
	public static void Think( NativeVisitor person, int thought, uint turn )
	{
		if ( Frame( thought ) < 0 || thought == person.Thought && person.ThoughtShown )
			return;
		// A mischief in mind is not interrupted.
		if ( person.Thought == Mischief && person.ThoughtShown && turn <= person.ThoughtTurn + 0x78 )
			return;
		person.Thought = thought;
		person.ThoughtShown = turn >= person.ThoughtTurn + Gap( thought );
		if ( person.ThoughtShown )
			person.ThoughtTurn = turn;
	}

	// 006388f0.
	public static void Expire( NativeVisitor person, uint turn )
	{
		if ( turn > person.ThoughtTurn + 12 && (person.Thought != Mischief || turn > person.ThoughtTurn + 0x78) )
			person.ThoughtShown = false;
	}

	/// <summary>0060fc60: what a person's needs and mood bring to mind, or zero.</summary>
	/// <param name="mess">Littered path tiles around the person, as a share of them.</param>
	public static int Mood( NativeVisitor person, float mess, ThoughtSettings settings )
	{
		if ( (int)person.Hunger > 90 && (int)person.Thirst > 90 )
			return HungryAndThirsty;
		if ( (int)person.Toilet > settings.NeedTheLoo )
			return NeedTheLoo;
		if ( (int)person.Hunger > settings.Hungry )
			return Hungry;
		if ( (int)person.Thirst > settings.Thirsty )
			return Thirsty;
		if ( (int)person.Nausea > settings.Sick )
			return Unwell;
		if ( mess > settings.Mess )
			return Dirty;
		var happiness = (int)person.Happiness;
		return happiness > settings.Happy ? Happy : happiness < settings.Unhappy ? Unhappy : 0;
	}
}
