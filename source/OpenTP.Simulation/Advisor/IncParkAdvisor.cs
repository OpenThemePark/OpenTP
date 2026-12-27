using OpenTP.Simulation.Visitors;

namespace OpenTP.Simulation.Advisor;

/// <summary>Ordinary Inc park, not a cutscene, tutorial or director. Read lazily at the
/// descriptor's turn and again before speaking (0071c164 and 0071b8ec).</summary>
public interface IIncAdvisorPark
{
	bool Closed { get; }
	bool HasRideOrSideshow { get; }
	int WaitingAtGate { get; }
	int CountOnFootAbove( bool thirst, byte threshold );
}

/// <summary>Read when the matching automatic descriptor is visited and again before speaking.</summary>
public interface IIncManagementPark : IIncAdvisorPark
{
	bool HasHandymanCandidate { get; }
	int Handymen { get; }
	int LitterPercent { get; }
	int DevelopedCells { get; }
	int Balance { get; }
	int BoughtLoans { get; }
}

public sealed record IncManagementSettings(
	int LitterPoints, int Low, int High, int HeavyLitterPoints, int HeavyLow,
	int IdealCells, int ExtraCellPoints, int MinimumCells, int WealthThreshold, int WealthScore )
{
	public int Score( int response, bool selectionMessages, IIncManagementPark park )
	{
		// 0071fef0, 005c0740 and 005c0eb0. Signed comparison and all eight loan slots.
		if ( response == 96 )
			return selectionMessages && park.Balance > WealthThreshold && park.BoughtLoans == 0 ? WealthScore : 0;

		// 0071c930/ca20/cae0. Only the heavy-litter callback bypasses the selection guard.
		// 00630ce0 looks for any active slot of role 0, even when held by the cursor.
		if ( park.Closed || (!selectionMessages && response != 9) || !park.HasHandymanCandidate ) return 0;
		int staff = park.Handymen;
		if ( response == 10 && staff > 0 )
		{
			// 0071cb73..0071cbba multiplies directly. Despite the SAM key, no division by ten.
			int developed = park.DevelopedCells;
			int excess = developed - staff * IdealCells;
			return developed >= MinimumCells && excess > 0 ? excess * ExtraCellPoints : 0;
		}
		if ( staff != 0 || response is not (8 or 9) ) return 0;
		int dirty = park.LitterPercent;
		return response switch
		{
			8 when dirty <= High => LitterPoints * dirty - Low,
			9 when dirty >= HeavyLow => HeavyLitterPoints * dirty - HeavyLow,
			_ => 0
		};
	}
}

/// <summary>Ordinary Inc park, 005b5590(0,0) and 005b2db0(role).</summary>
public interface IIncStaffingPark : IIncAdvisorPark
{
	int RideCount { get; }
	int EmployeeCount( NativeStaffJob job );
}

public readonly record struct IncStaffingRule( NativeStaffJob Job, int FudgeFactor, int Score )
{
	// 00720530/05c0/0650/06e0/0770. Signed comparison, independent of the gates.
	public int Evaluate( IIncStaffingPark park )
	{
		int limit = unchecked(park.RideCount + FudgeFactor);
		return park.EmployeeCount( Job ) > limit ? Score : 0;
	}
}

public readonly record struct AdvisorMechanic( int TargetRideId, bool RestingOrStriking );
public sealed record IncBreakdownSettings( int Imminent, int NoMechanics, int BusyMechanics, AdvisorMessageGroup Important );

public sealed record IncAdvisorSettings(
	int Minimum, bool SelectionMessages, AdvisorMessageGroup General,
	int NowOpen, int NowClosed, int PerWaiting, int ClosePark,
	byte ThirstierThan, int PerThirsty, byte HungrierThan, int PerHungry )
{
	public IncBreakdownSettings? Breakdowns { get; init; }
	public IncMechanicAdviceSettings? Mechanics { get; init; }
	public IncManagementSettings? Management { get; init; }
	public IReadOnlyDictionary<int, IncStaffingRule>? Staffing { get; init; }

	// 0071b6b0. Missing settings must not create free-standing advice.
	public static IncAdvisorSettings Read( Func<string, string?> get )
	{
		int Value( string key ) => int.TryParse( get( key ), out int value )
			? value : throw new InvalidDataException( $"Advisor.sam: {key}" );
		IncStaffingRule Staff( string group, NativeStaffJob job )
			=> new( job, Value( group + ".FudgeFactor" ), Value( group + ".Score" ) );
		AdvisorMessageGroup Group( int index )
		{
			string prefix = $"MessageGroups[{index}].";
			uint Repeat( string suffix ) => unchecked((uint)Value( prefix + "MinTimeSameMessage" + suffix ));
			return new( Repeat( "1" ), Repeat( "2" ), Repeat( "3" ), Repeat( "X" ),
				Value( prefix + "SayOnlyOnce" ), Value( prefix + "DiscardAfterSlaps" ) );
		}
		return new( Value( "GeneralAdvisor.MinScoreForConsideration" ),
			Value( "GeneralAdvisor.UISelectionModeMessageFilter" ) != 0,
			Group( 0 ),
			Value( "ParkNowOpen.Score" ), Value( "ParkNowClosed.Score" ),
			Value( "OpenPark.ScorePerWaitingPerson" ), Value( "ClosePark.Score" ),
			unchecked((byte)Value( "VisitorsThirsty.ThirstierThan" )), Value( "VisitorsThirsty.ScorePerThirstyPerson" ),
			unchecked((byte)Value( "VisitorsHungry.HungrierThan" )), Value( "VisitorsHungry.ScorePerHungryPerson" ) )
		{
			Mechanics = new( Value( "StaffHireMechanics1.ScorePerWornRide" ), Value( "StaffHireMechanics1.PoorerStateThan" ),
				Value( "StaffHireMechanics2.ScorePerBrokenRide" ), Value( "StaffHireMechanics3.IdealNumberOfRidesPerMechanic" ),
				Value( "StaffHireMechanics3.ScorePerExtraRide" ), Value( "WaitingTimes.DaysForStaff" ) ),
			Staffing = new Dictionary<int, IncStaffingRule>
			{
				[104] = Staff( "LotsHandyman", NativeStaffJob.Handyman ),
				[105] = Staff( "LotsEntertainers", NativeStaffJob.Entertainer ),
				[106] = Staff( "LotsMechanics", NativeStaffJob.Mechanic ),
				[107] = Staff( "LotsSecurity", NativeStaffJob.Guard ),
				[108] = Staff( "LotsResearchers", NativeStaffJob.Researcher )
			},
			Breakdowns = new( Value( "RidesBreakdownImminent.Score" ), Value( "RidesBreakdownNoMechanics.Score" ),
				Value( "RidesBreakdownBusyMechanics.Score" ), Group( 7 ) ),
			Management = new( Value( "StaffHireHandymen1.ScorePerLitterPoint" ),
				Value( "StaffHireHandymen1.LitterPointCutoffLow" ), Value( "StaffHireHandymen1.LitterPointCutoffHigh" ),
				Value( "StaffHireHandymen2.ScorePerLitterPoint" ), Value( "StaffHireHandymen2.LitterPointCutoffLow" ),
				Value( "StaffHireHandymen3.IdealDevelopedCellsPerHandyman" ),
				Value( "StaffHireHandymen3.ScorePerExtra10Cells" ), Value( "StaffHireHandymen3.MinCellsForConsideration" ),
				Value( "WealthHigh.MoreMoneyThan" ), Value( "WealthHigh.Score" ) )
		};
	}
}

/// <summary>Game.exe 00718190. Only mode-2 responses with traced producers.
/// The descriptor cursor still visits all 290 automatic entries including unsupported ones.</summary>
public sealed class IncParkAdvisor
{
	private readonly IncAdvisorSettings _settings;
	private readonly IIncAdvisorPark _park;
	private readonly AdvisorQueueCore _queue;
	private readonly Dictionary<int, (uint Turn, AdvisorResponseHistory History)> _history = [];
	private int _cursor;
	private uint _turn, _nextStart;
	private bool _closed;

	public IncParkAdvisor( IncAdvisorSettings settings, IIncAdvisorPark park )
	{
		_settings = settings;
		_park = park;
		_closed = park.Closed; // take the baseline after save restoration
		_queue = new( Passes, AdvisorResponseDescriptorCatalog.FindQueueDescriptor );
	}

	public sealed record Presentation( int ResponseId, uint Turn, AdvisorResponseHistory History );
	public sealed record Snapshot( int Cursor, uint RemainingMilliseconds, Presentation[] Presented );

	// 0074e155/0074eba0 serialize 0x284 history records at global save +14f0.
	// An OpenTP checkpoint stores only successful presentations in this park.
	public Snapshot? Capture( uint milliseconds )
	{
		if ( _history.Count == 0 ) return null;
		return new( _cursor, milliseconds < _nextStart ? _nextStart - milliseconds : 0,
			_history.OrderBy( p => p.Key ).Select( p => new Presentation(
				p.Key, p.Value.Turn, p.Value.History ) ).ToArray() );
	}

	public static void Validate( Snapshot state )
	{
		if ( state?.Presented is not { Length: > 0 and <= 0x284 } ||
			state.Cursor <= 0 || state.Cursor >= AdvisorResponseDescriptorCatalog.Count ||
			AdvisorResponseDescriptorCatalog.GetByIndex( state.Cursor - 1 ).InitializationState != 0 ||
			state.RemainingMilliseconds > int.MaxValue + 1000u )
			throw new InvalidDataException( "Invalid advisor checkpoint." );
		var ids = new HashSet<int>();
		foreach ( var entry in state.Presented )
		{
			if ( entry == null || entry.ResponseId is < 0 or >= 0x284 || !ids.Add( entry.ResponseId ) ||
				AdvisorResponseDescriptorCatalog.Find( entry.ResponseId ) is not { Mode: 2 } descriptor ||
				entry.History is not { WasAlreadyPresented08: 1, SlapCount0C: >= 0, PresentationCount10: > 0 } ||
				entry.History.VariantIndex04 < 0 || entry.History.VariantIndex04 >= descriptor.VariantCount )
				throw new InvalidDataException( "Invalid advisor history." );
		}
	}

	public void Restore( Snapshot state, uint milliseconds )
	{
		Validate( state );
		_history.Clear();
		foreach ( var entry in state.Presented )
			_history.Add( entry.ResponseId, (entry.Turn, entry.History) );
		// Never replay a voice or an obsolete queued event during load. Recheck
		// automatic conditions on their own turns and observe the restored gate.
		_queue.Clear();
		_closed = _park.Closed;
		_cursor = state.Cursor;
		_nextStart = unchecked(milliseconds + state.RemainingMilliseconds);
	}

	// 007191c7 initial variant = -1. 00448da0 stamps the turn, 00448e50
	// tests stamp >> 2 and 00448ea0 subtracts *after* shifting both operands.
	private (uint Turn, AdvisorResponseHistory History) Previous( int id )
		=> _history.TryGetValue( id, out var item ) ? item : (0, new( -1, 0, 0, 0 ));

	private bool Passes( int id, byte flag )
	{
		var (turn, history) = Previous( id );
		return AdvisorQueueFilterCore.Passes( new( id, flag, false, (turn >> 2) != 0,
			unchecked((_turn >> 2) - (turn >> 2)), false, AdvisorResponseDescriptorCatalog.FindQueueDescriptor( id ),
			history, id is 65 or 66 ? _settings.Breakdowns!.Important : _settings.General, _queue.Slots ) );
	}

	// 0071c410/4d0: park+1eab44, 005b5590(0,0)/(2,0), 005b2120 (state 3).
	// 0071c590/600: 005b2390/22d0 count only on-foot visitors strictly above the byte cutoff.
	// +28 and 00674280 guard 2..4, not 1. The host supplies ordinary play (no selection).
	private int Score( int id ) => id switch
	{
		1 when _park.Closed && _park.HasRideOrSideshow => _park.WaitingAtGate * _settings.PerWaiting,
		2 when _settings.SelectionMessages && !_park.Closed && !_park.HasRideOrSideshow => _settings.ClosePark,
		3 when _settings.SelectionMessages => _park.CountOnFootAbove( true, _settings.ThirstierThan ) * _settings.PerThirsty,
		4 when _settings.SelectionMessages => _park.CountOnFootAbove( false, _settings.HungrierThan ) * _settings.PerHungry,
		5 or 6 or 7 when _park is IIncMechanicAdvicePark mechanics =>
			_settings.Mechanics?.Score( id, _settings.SelectionMessages, mechanics ) ?? 0,
		8 or 9 or 10 or 96 when _park is IIncManagementPark management =>
			_settings.Management?.Score( id, _settings.SelectionMessages, management ) ?? 0,
		>= 104 and <= 108 when _settings.SelectionMessages && _park is IIncStaffingPark staff &&
			_settings.Staffing?.TryGetValue( id, out var rule ) == true => rule.Evaluate( staff ),
		64 => _settings.Breakdowns!.Imminent,       // 0071ea50
		65 => _settings.Breakdowns!.NoMechanics,    // 0071ea70
		66 => _settings.Breakdowns!.BusyMechanics,  // 0071ea90
		119 => _settings.NowOpen,     // 00720fb0
		120 => _settings.NowClosed,   // 00720fd0
		_ => 0
	};

	public void WarnOfWear( uint turn, int ride, int type ) => RideEvent( turn, ride, type, 64 );

	// 005daeb0: message 7. A free mechanic or one already on this ride
	// suppresses the warning. 005db06f/005da4d4 may enqueue 67, but its
	// actual callback at 009df808 -> 00408ec7 -> 0071c3d0 returns zero.
	// The separate 0071eab0 score accessor is not bound to this descriptor.
	public void ReportBreakdown( uint turn, int ride, int type, IEnumerable<AdvisorMechanic> mechanics )
	{
		int response = 65;
		foreach ( var mechanic in mechanics )
		{
			if ( mechanic.TargetRideId == ride || mechanic.TargetRideId == 0 && !mechanic.RestingOrStriking )
				return;
			response = 66;
		}
		RideEvent( turn, ride, type, response );
	}

	private void RideEvent( uint turn, int ride, int type, int response )
	{
		if ( _settings.Breakdowns == null ) return;
		_turn = turn;
		_queue.TryQueue( new( unchecked((ushort)ride), unchecked((ushort)type), uint.MaxValue, response, Score( response ) ) );
	}

	// 0071c0b0(1) increments the budget only for state 0, resets on state 2.
	private int NextAutomatic()
	{
		while ( true )
		{
			var descriptor = AdvisorResponseDescriptorCatalog.GetByIndex( _cursor++ );
			if ( descriptor.InitializationState == 2 ) _cursor = 0;
			if ( descriptor.InitializationState == 0 ) return descriptor.ResponseId;
		}
	}

	/// <summary>One park turn. play returns the 00716230 duration in ms, or null on failure.
	/// A window, director or unfinished manual call retains the speech channel.</summary>
	public void Advance( uint turn, uint milliseconds, bool enabled, bool busy, Func<int, int?> play )
	{
		_turn = turn;
		bool changed = _park.Closed != _closed;
		_closed = _park.Closed;
		int automatic = NextAutomatic();
		if ( !enabled )
		{
			_queue.Clear();
			return;
		}

		// 0064f759/8ad -> 00435af0: message 0x13, subcodes 3/4.
		// 007197a4 -> 00719155/180 builds a general message with implicit score and variant.
		if ( changed )
		{
			int id = _closed ? 120 : 119;
			_queue.TryQueue( new( 0, 0, uint.MaxValue, id, Score( id ) ) );
		}
		if ( automatic is (>= 1 and <= 10) or 96 or (>= 104 and <= 108) &&
			Score( automatic ) is var score && score > _settings.Minimum )
			_queue.TryQueue( new( 0, 0, uint.MaxValue, automatic, score ) );
		if ( busy || milliseconds < _nextStart ) return;

		// 00718f80: highest positive priority, first slot on ties (no type 8 here).
		int best = -1, priority = 0;
		for ( int i = 0; i < _queue.Slots.Count; i++ )
			if ( _queue.Slots[i] is { Active: not 0 } candidate && candidate.Priority > priority )
				(best, priority) = (i, candidate.Priority);
		if ( best < 0 || priority <= _settings.Minimum ) return;

		var message = _queue.Slots[best]!;
		_queue.Deactivate( best ); // 0071aa18, even if the condition disappeared
		int response = message.ResponseId;
		if ( Score( response ) < _settings.Minimum ) return; // 0071aa92 permits equality
		var entry = AdvisorResponseDescriptorCatalog.Find( response )!.Value;
		var previous = Previous( response ).History;
		int variant = AdvisorCueVariantCore.SelectVariant( unchecked((int)message.ContextValue08), response,
			entry.VariantCount, entry.VariantSelectionMode, previous.VariantIndex04,
			static () => throw new InvalidOperationException( "These Inc descriptors all cycle." ) );
		int cue = AdvisorCueVariantCore.ResolveCueId( (int)entry.BaseCueId, entry.VariantCount, variant );
		// 00708bf0 global table: cue +0x00 -> SP sound +0x04, not the cue itself.
		int speech = cue switch
		{
			>= 2 and <= 19 => cue - 1,      // 00708ccb..007093db
			>= 20 and <= 31 => cue,         // 00709422..0070985f
			>= 190 and <= 192 => cue + 1,   // 0070b69f..0070b6e5
			>= 193 and <= 198 => cue + 3,   // 0070b708..0070b7b7
			255 or 256 => cue + 41,         // 0070bfdc..0070c023
			>= 271 and <= 280 => cue + 31,  // 0070c22b..0070c390
			>= 296 and <= 299 => cue + 46,  // 0070c5e3..0070c655
			_ => throw new InvalidOperationException( $"Unknown advisor cue {cue}" )
		};
		if ( play( speech ) is not int duration ) return;
		_nextStart = unchecked(milliseconds + (uint)duration + 1000); // 00718580..007185a2
		_history[response] = (turn, AdvisorCueVariantCore.RecordPresentation( previous, variant ));
	}
}
