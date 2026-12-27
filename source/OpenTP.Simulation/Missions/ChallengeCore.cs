namespace OpenTP.Simulation.Missions;

/// <summary>A challenge of Challenges.sam, with the file's own names.</summary>
public sealed record ChallengeRule( int Type, int TargetTime, int GracePeriodLimit, int TargetVal, int TargetVal2,
	int CashPrize, int GTPrize, int MinDaysTilTrigger, int MaxDaysTilTrigger, int DaysDelay, bool CheckAtEndOnly,
	int MissionNeededToActivate )
{
	/// <summary>Challenges_LoadFromSAM (005c21e0) gives at least one ticket.</summary>
	public int Tickets => Math.Max( 1, GTPrize );
}

public enum ChallengeState { Waiting, Offered, Preparing, Running, Won }

/// <summary>One challenge slot over park days, after Game.exe.</summary>
public sealed class ChallengeRun( ChallengeRule rule )
{
	private int? _offerDay;

	public ChallengeRule Rule { get; } = rule;
	public ChallengeState State { get; private set; } = ChallengeState.Waiting;
	public int Losses { get; private set; }

	/// <summary>The day the preparation or the run ends.</summary>
	public int EndDay { get; private set; }

	// Type 42 keeps the sub-day portion of the deadline in the same
	// campaign section as EndDay. The park clock advances in whole seconds.
	public int DeadlineSecond { get; private set; }

	/// <summary>The counted figures; what they count depends on the type.</summary>
	public int Value { get; set; }
	public int Value2 { get; set; }

	// OpenTP's continuation format. Restore deadlines as calendar days,
	// without re-triggering an offer (005c36d0) or accepting it again (005c55a0).
	public readonly record struct Snapshot( ChallengeState State, int OfferDay, int EndDay, int Losses, int Value, int Value2 );

	public Snapshot Capture() => new( State, _offerDay ?? -1, EndDay, Losses, Value, Value2 );

	public void Restore( Snapshot s, int deadlineSecond = 0 )
	{
		if ( deadlineSecond is < 0 or >= 86400 || !Enum.IsDefined( s.State ) || s.OfferDay < -1 || s.EndDay < 0 || s.Losses < 0 ||
			(s.State != ChallengeState.Waiting && s.OfferDay < 0) )
			throw new ArgumentException( "Invalid challenge checkpoint." );
		DeadlineSecond = deadlineSecond;
		_offerDay = s.OfferDay == -1 ? null : s.OfferDay;
		(State, EndDay, Losses, Value, Value2) = (s.State, s.EndDay, s.Losses, s.Value, s.Value2);
	}

	/// <summary>005c36d0: the type's own condition past MinDaysTilTrigger, or MaxDaysTilTrigger past.</summary>
	public void CheckTrigger( int day, int mission, bool condition )
	{
		if ( _offerDay != null || mission < Rule.MissionNeededToActivate )
			return;
		if ( (condition && day > Rule.MinDaysTilTrigger) ||
			 (Rule.MaxDaysTilTrigger != 0 && day > Rule.MaxDaysTilTrigger) )
			_offerDay = day + Rule.DaysDelay;
	}

	internal bool TryOffer( int day )
	{
		if ( State != ChallengeState.Waiting || !(day >= _offerDay) )
			return false;
		State = ChallengeState.Offered;
		return true;
	}

	/// <summary>005c55a0: GracePeriodLimit days of preparation come before the run.</summary>
	public void Accept( int day, int second = 0 )
	{
		if ( State != ChallengeState.Offered )
			throw new InvalidOperationException( $"A challenge {State} cannot be accepted." );
		if ( second is < 0 or >= 86400 ) throw new ArgumentOutOfRangeException( nameof( second ) );
		DeadlineSecond = second;
		State = ChallengeState.Preparing;
		EndDay = day + Rule.GracePeriodLimit;
		Value = Value2 = 0;
	}

	// 0061a834..0061a867 -> 005c8940. Type 17 counts acceptance of a
	// passenger, even before payment. Booth events name the parent ride
	// for type 57 only, so they cannot count as another ride admission.
	public bool RecordBoarding( bool photo )
	{
		if ( Rule.Type == 57 ) return RecordPhotoBoarding( photo );
		if ( Rule.Type != 17 || photo || State is not (ChallengeState.Preparing or ChallengeState.Running) )
			return false;
		Value++;
		return true;
	}

	// 0061a89c..0061a906 -> 005c8940. The numerator is admissions
	// to the linked booth. Both counters also run during preparation.
	public bool RecordPhotoBoarding( bool photo )
	{
		if ( Rule.Type != 57 || State is not (ChallengeState.Preparing or ChallengeState.Running) )
			return false;
		if ( photo ) Value2++;
		else Value++;
		return true;
	}

	/// <summary>005c7930: starts the run, fails it early or decides it at its end. Set the values first.</summary>
	public void Update( int day ) => Update( day, 0, day >= EndDay );

	// 005c54e0, 005c79f4 and 005c7a8a..005c7aad. The game tests the
	// signed quotient of the remaining FILETIME ticks by one day for zero.
	// At exactly one day remaining an early loss can still occur.
	public void UpdateTimed( long ticks )
	{
		long remaining = EndDay * TimeSpan.TicksPerDay + DeadlineSecond * TimeSpan.TicksPerSecond - ticks;
		Update( (int)(ticks / TimeSpan.TicksPerDay), (int)(ticks % TimeSpan.TicksPerDay / TimeSpan.TicksPerSecond),
			remaining / TimeSpan.TicksPerDay == 0 );
	}

	private void Update( int day, int second, bool due )
	{
		if ( State == ChallengeState.Preparing && due )
		{
			State = ChallengeState.Running;
			EndDay = day + Rule.TargetTime;
			DeadlineSecond = second;
			return;
		}
		if ( State != ChallengeState.Running )
			return;
		if ( due )
			Finish( Met() );
		else if ( Broken() )
			Finish( false );
		else if ( !Rule.CheckAtEndOnly && Met() )
			Finish( true );
	}

	// A lost challenge stays on offer.
	private void Finish( bool won )
	{
		State = won ? ChallengeState.Won : ChallengeState.Offered;
		if ( !won )
			Losses++;
	}

	/// <summary>005c3db0: the types whose condition must never fail.</summary>
	private bool Broken() => Rule.Type switch
	{
		10 or 25 or 34 or 35 or 36 or 37 or 46 => Value < Rule.TargetVal,
		38 or 39 or 40 => Value > Rule.TargetVal,
		41 or 42 or 43 => Value != 0,
		48 => Value2 != 0 || Value < Rule.TargetVal,
		50 => Value == 0,
		52 => Value2 < Rule.TargetVal2,
		53 or 56 => Value < Rule.TargetVal || Value2 < Rule.TargetVal2,
		55 => Value < Rule.TargetVal || Value2 != 0,
		_ => false,
	};

	/// <summary>005c3f60.</summary>
	private bool Met() => Rule.Type switch
	{
		19 => Value > 2,
		24 or 25 or 27 or 34 or 35 or 36 or 38 or 39 or 40 or 42 or 43 => true,
		41 => Value == 0,
		48 => Value2 == 0 && Value >= Rule.TargetVal,
		50 => Value != 0,
		51 => Value >= Rule.TargetVal && Value2 != 0,
		52 or 53 or 56 => Value >= Rule.TargetVal && Value2 >= Rule.TargetVal2,
		55 => Value >= Rule.TargetVal && Value2 == 0,
		57 => Percent( Value2, Value ) >= Rule.TargetVal,
		58 => Percent( Value, Value2 ) >= Rule.TargetVal,
		_ => Value >= Rule.TargetVal,
	};

	private static int Percent( int part, int whole ) => whole == 0 ? 0 : part * 100 / whole;
}

/// <summary>The park's challenge slots: one is offered at a time (005c8140).</summary>
public sealed class ChallengeBoard( IReadOnlyList<ChallengeRun> slots, int daysBetweenOffers )
{
	private int _nextOfferDay;
	public int NextOfferDay => _nextOfferDay;
	public void RestoreNextOfferDay( int day )
	{
		ArgumentOutOfRangeException.ThrowIfNegative( day );
		_nextOfferDay = day;
	}

	public IReadOnlyList<ChallengeRun> Slots { get; } = slots;

	/// <summary>The challenge newly offered this day, if any.</summary>
	public ChallengeRun? Offer( int day )
	{
		if ( day < _nextOfferDay ||
			 Slots.Any( s => s.State is ChallengeState.Preparing or ChallengeState.Running ) )
			return null;
		var offered = Slots.FirstOrDefault( s => s.TryOffer( day ) );
		if ( offered != null )
			_nextOfferDay = day + daysBetweenOffers;
		return offered;
	}
}

/// <summary>The golden tickets of a park: challenges earn them, obstacles spend them.</summary>
public sealed class GoldenTicketAccount( int balance = 0 )
{
	public int Balance { get; private set; } = balance;

	public void Earn( int tickets )
	{
		ArgumentOutOfRangeException.ThrowIfNegative( tickets );
		Balance += tickets;
	}

	public bool TrySpend( int tickets )
	{
		ArgumentOutOfRangeException.ThrowIfNegative( tickets );
		if ( tickets > Balance )
			return false;
		Balance -= tickets;
		return true;
	}
}
