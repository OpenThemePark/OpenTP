using System;

namespace OpenTP.Simulation.Visitors;

/// <summary>The Arrival settings of Standard.sam.</summary>
public sealed record ArrivalSettings( int MinPeople, int TimeBetweenArrivals, int NewParkBonus, int PointsPerVisitor );

/// <summary>Game.exe:005bcb10, the vehicle that brings visitors and takes them home.</summary>
public sealed class NativeArrival
{
	private readonly ArrivalSettings _settings;
	private uint _lastDeparture;

	public NativeArrival( ArrivalSettings settings, uint turn )
	{
		_settings = settings;
		_lastDeparture = turn;
	}

	public sealed record Snapshot( uint LastDeparture, int Aboard, bool Offloading );

	public Snapshot Capture() => new( _lastDeparture, Aboard, Offloading );
	public void Restore( Snapshot s ) => (_lastDeparture, Aboard, Offloading) = (s.LastDeparture, s.Aboard, s.Offloading);

	/// <summary>+0x0c.</summary>
	public int Aboard { get; private set; }

	/// <summary>+0x10.</summary>
	public bool Offloading { get; private set; }

	/// <summary>Puts people aboard at once, for the debug menu.</summary>
	public void Board( int count )
	{
		Aboard += count;
		Offloading = true;
	}

	/// <summary>
	/// Game.exe:005bcd60, the size of a load: score and new park bonus, scaled by the
	/// weather, per points of one visitor, and no more than the park may still take.
	/// </summary>
	public static int Count( ArrivalSettings settings, int score, int weatherPercent, int inPark )
	{
		var points = Math.Max( 1, settings.PointsPerVisitor );
		var wanted = (int)((score + settings.NewParkBonus) * (weatherPercent * (double)0.01f) / points);
		var count = Math.Max( settings.MinPeople, wanted );
		return count + inPark > 1500 ? 1500 - inPark : count;
	}

	/// <summary>tp.exe 004cf5b0. World truncates the weather-adjusted score before division.</summary>
	public static int CountWorld( ArrivalSettings settings, int score, bool raining, int inPark,
		bool winningSequence = false, bool online = false )
	{
		if ( winningSequence ) return 0;
		int weighted = unchecked((int)((score + settings.NewParkBonus) * (double)(raining ? 0.8f : 1.2f)));
		int count = Math.Max( settings.MinPeople, weighted / Math.Max( 1, settings.PointsPerVisitor ) );
		int capacity = online ? 500 : 1500;
		return unchecked((uint)(count + inPark)) > capacity ? capacity - inPark : count;
	}

	/// <summary>One park turn with externally supplied readings.</summary>
	public void Tick( uint turn, int phase, bool someoneWaits, Func<int> count, Action spawn, Action<int> command )
		=> Tick( turn, () => phase, () => someoneWaits, count, spawn, command );

	/// <summary>One park turn.</summary>
	/// <param name="count">The size of a load leaving now.</param>
	/// <param name="command">
	/// 0064fb90: tells the running vehicle to go on, or with none running calls one:
	/// 1 the bus, 2 the helicopter, 3 the monorail, 0 any of them.
	/// </param>
	public void Tick( uint turn, Func<int> readPhase, Func<bool> readWaiting, Func<int> count, Action spawn, Action<int> command )
	{
		if ( !Offloading && (turn >> 2) - (_lastDeparture >> 2) > (uint)_settings.TimeBetweenArrivals )
		{
			Aboard = count();
			Offloading = true;
		}

		if ( Offloading )
		{
			int phase = readPhase();
			if ( phase is -1 or 6 )
				command( Aboard < 36 ? 1 : Aboard <= 60 ? 2 : 3 );
			else if ( phase == 2 )
			{
				if ( Aboard > 0 )
				{
					spawn();
					Aboard--;
				}
				else
				{
					_lastDeparture = turn;
					Offloading = false;
					command( 0 );
				}
			}
		}

		// tp.exe 004cf4b6..004cf538 and Game.exe 005bcc30..005bccaf
		// sample the queue and phase after dispatch. A newly called vehicle is
		// already in phase 1 and must not also receive the departure trigger.
		bool someoneWaits = readWaiting();
		int returnPhase = readPhase();
		if ( !someoneWaits )
		{
			if ( returnPhase == 4 )
				command( 0 );
		}
		else if ( returnPhase is -1 or 0 || returnPhase == 2 && Aboard == 0 )
			command( 0 );
	}
}
