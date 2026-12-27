using System;
using System.Collections.Generic;
using System.IO;

namespace OpenTP.Simulation.Visitors;

/// <summary>Game.exe 005e6d80. The last 30 completed days of one attraction, independent of month boundaries.</summary>
public sealed class NativeRideSatisfaction
{
	private const int Window = 30;

	// Relative to the history at ride+0x130: total +110, very good +2a8, good
	// +330, poor +3b8, very poor +440. Neutral customers only add to +110.
	public readonly record struct Day( int Customers, int VeryGood, int Good, int Poor, int VeryPoor );

	/// <summary>Completed days run from oldest to newest. Today is not part of the score.</summary>
	public sealed record Snapshot( Day Today, Day[] Completed );

	private readonly Queue<Day> _completed = new( Window );
	private Day _today;

	public bool IsEmpty => _completed.Count == 0 && _today.Customers == 0;

	public bool HasCompletedCustomers => System.Linq.Enumerable.Any( _completed, day => day.Customers > 0 );

	// 00611942 precedes 00611998. Losing the game skips the four ratings
	// increments at 0061356e..006136c1 but still contributes to the denominator.
	public void RecordUnrated() => _today = _today with { Customers = _today.Customers + 1 };

	/// <summary>One customer (00611942 → 005e5da0), classified by the change before clamping happiness.</summary>
	public void Record( int rawChange )
	{
		// 0061356e..006136c1 uses PeepInfo.HappyDiffForVGood, VPoor, Good and Poor in this order.
		var day = _today with { Customers = _today.Customers + 1 };
		_today = rawChange switch
		{
			> 24 => day with { VeryGood = day.VeryGood + 1 },
			< 1 => day with { VeryPoor = day.VeryPoor + 1 },
			> 14 => day with { Good = day.Good + 1 },
			< 5 => day with { Poor = day.Poor + 1 },
			_ => day,
		};
	}

	/// <summary>005def22..005def38, 005df19f..005df4c5. Message 0x0b archives and clears today's counters.</summary>
	public void CloseDay()
	{
		if ( _completed.Count == Window )
			_completed.Dequeue();
		// Empty days age previous results. Leading empty days have no effect, even after a reload.
		while ( _completed.TryPeek( out var first ) && first.Customers == 0 )
			_completed.Dequeue();
		if ( !IsEmpty )
			_completed.Enqueue( _today );
		_today = default;
	}

	/// <summary>0057a230 reads the archived slots at +4, never the counter at +0 for today.</summary>
	public int Score
	{
		get
		{
			long total = 0, veryGood = 0, good = 0, poor = 0, veryPoor = 0;
			foreach ( var day in _completed )
			{
				total += day.Customers;
				veryGood += day.VeryGood;
				good += day.Good;
				poor += day.Poor;
				veryPoor += day.VeryPoor;
			}
			if ( total == 0 ) return 0;

			// 005e6f31..005e70be truncates each percentage separately, then divides
			// the signed weighted result by four toward zero before adding 50.
			int Percent( long count ) => (int)(100L * count / total);
			return 50 + (2 * (Percent( veryGood ) - Percent( veryPoor )) - Percent( poor ) + Percent( good )) / 4;
		}
	}

	public Snapshot Capture() => new( _today, _completed.ToArray() );

	public static void Validate( Snapshot? s )
	{
		if ( s == null ) return;
		static bool Invalid( Day d ) => d.Customers < 0 || d.VeryGood < 0 || d.Good < 0 || d.Poor < 0 || d.VeryPoor < 0 ||
			(long)d.VeryGood + d.Good + d.Poor + d.VeryPoor > d.Customers;
		if ( s.Completed == null || s.Completed.Length > Window || Invalid( s.Today ) || Array.Exists( s.Completed, Invalid ) )
			throw new InvalidDataException( "Invalid ride satisfaction history." );
	}

	public void Restore( Snapshot? s )
	{
		// Older saves contain lifetime happiness, from which neither the daily counts
		// nor the raw changes can be recovered. Start collecting at the next customer.
		Validate( s );
		_today = s?.Today ?? default;
		_completed.Clear();
		if ( s != null )
			foreach ( var day in s.Completed ) _completed.Enqueue( day );
	}
}
