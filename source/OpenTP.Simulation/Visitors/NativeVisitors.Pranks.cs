using OpenTP.Simulation.Missions;
using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

/// <summary>Inc Standard.sam. World never installs this configuration.</summary>
public sealed record IncPrankSettings( int HappinessThreshold, int Likelihood, int StinkbombLikelihood,
	int MinWorkDuration, int MaxWorkDuration, int MotivationFactor, int RestLevel, NativeCell ReleaseA, NativeCell ReleaseB )
{
	/// <summary>PeepInfo.WhingeDuration, 00a01b0c.</summary>
	public int WhingeDuration { get; init; } = 180;

	/// <summary>LitterBin.FireRisk, 00a02998.</summary>
	public int BinFireRisk { get; init; } = 5;

	/// <summary>PeepInfo.ViciousRumoursArea, 00a01b10.</summary>
	public int RumoursArea { get; init; } = 2;

	/// <summary>PeepInfo.WhingeToStaffArea, 00a01b14.</summary>
	public int WhingeArea { get; init; } = 2;

	// 0060c7d8..0060c82c. The table uses the 16-bit guest ID, not another RNG draw.
	private static readonly byte[] Table =
		[1, 1, 2, 2, 3, 3, 4, 4, 6, 6, 8, 8, 8, 8, 7, 7, 7, 7, 6, 6, 8, 8, 8, 8, 7, 7, 7, 7, 6, 6];

	public static int Assign( int generation, int id, uint roll, int likelihood )
		=> roll % 100 < (uint)likelihood ? Table[generation * 10 + (id & 0xffff) % 10] : 0;

	// 0062e4c0, type 7 -> 0062e540, 0062e583..0062e5d4.
	public int GuardDuration( int experience, int wage, float motivation )
	{
		if ( (uint)wage < 10 ) return 1;
		int adjusted = Math.Max( 1, experience - (100 - (byte)(int)motivation) * MotivationFactor );
		if ( adjusted > NativeVisitors.MaxExperience ) return MaxWorkDuration;
		int weight = (adjusted << 14) / NativeVisitors.MaxExperience;
		return ((0x4000 - weight) * MinWorkDuration + weight * MaxWorkDuration) / 0x4000;
	}
}

public sealed partial class NativeVisitors
{
	/// <summary>005b2540. This park's completed guard reports, including escapes.</summary>
	public int PranksEver { get; private set; }

	/// <summary>005aee30. Generation and outcome. Dispatch itself never increments this counter.</summary>
	public event Action<int, bool>? PrankReported;

	private void ReportPrank( NativeVisitor visitor, bool caught )
	{
		PranksEver = unchecked(PranksEver + 1);
		PrankReported?.Invoke( visitor.Generation, caught );
	}

	// 00614e56..0061523f. True when the visitor has started something else and the
	// ordinary choice of this turn is skipped. The preemption by a watched firework
	// (006193b0) has no shipped object, the one by an entertainer (005b1b20) has no
	// equivalent state among the ported entertainers.
	private bool PrankDecision( NativeVisitor visitor, uint roll, IncPrankSettings rules )
	{
		if ( (byte)(int)visitor.Happiness >= rules.HappinessThreshold || visitor.ToiletPrank ||
			roll % 100 >= (uint)rules.Likelihood )
			return false;
		NativeCell cell = Cell( visitor );
		switch ( visitor.Prank )
		{
			case 1 when roll % 100 < (uint)rules.StinkbombLikelihood:
				PrankLitter( cell, Stinkbomb );
				_park.Voice( visitor, 0xcf );
				break;
			case 2:
				// 0061508b. Nothing is reported before someone else uses the toilet.
				visitor.Toilet = 80;
				visitor.ToiletPrank = true;
				return false;
			case 3:
				return SeekFire( visitor, NativeVisitorState.ToBinFire );
			case 4:
				return SeekFire( visitor, NativeVisitorState.ToPlantFire );
			case 7:
				BeginComplaint( visitor, NativeVisitorState.SpreadingRumours, rules );
				return true;
			case 8:
				BeginComplaint( visitor, NativeVisitorState.Whingeing, rules );
				return true;
			case 6:
				// 00615021. First other guest holding a balloon in this tile's chain.
				foreach ( var walker in _crowd.At( cell.X, cell.Y ) )
				{
					var other = _byWalker[walker];
					if ( visitor == other || other.Balloon is not { } balloon ) continue;
					// 00613d2c..00613d60. 009d0614, indexed by balloon colour.
					PrankLitter( cell, balloon.Colour switch { 0 => 9, 1 => 12, 2 => 11, _ => 10 } );
					ReleaseBalloon( other );
					goto report;
				}
				return false;
			default:
				return false;
		}
	report:
		Mischief( visitor, rules );
		return false;
	}

	// 00614f14 and its copies in the two fire states: thought, message 0x0e, then happiness.
	private void Mischief( NativeVisitor visitor, IncPrankSettings rules )
	{
		Think( visitor, NativeThought.Mischief );
		DispatchGuard( visitor, rules );
		Cheer( visitor, 1 );
	}

	private void PrankLitter( NativeCell cell, int kind )
	{
		// 005d8cc2, 005d8e14, 005d8e42. Each successful new mark draws two offsets.
		if ( !_litter.TryAdd( cell, kind ) ) return;
		_random.Next();
		_random.Next();
	}

	// 00632270 constructs the event manager at packed tile 1 (0,0).
	// 0064f180 prepends guards. 006343c0 measures from that manager.
	private void DispatchGuard( NativeVisitor visitor, IncPrankSettings rules )
	{
		if ( !_staff.Any( g => g.Job == NativeStaffJob.Guard ) ) return;
		var security = new ParkSecurity();
		var guards = new List<GuardPursuit.Candidate>();
		for ( int i = _staff.Count - 1; i >= 0; i-- )
		{
			var guard = _staff[i];
			if ( guard.Job != NativeStaffJob.Guard ) continue;
			var at = CellOf( guard.Walker );
			security.AddGuard( at, guard.Experience, null );
			guards.Add( new( guard.Id, at, (int)guard.State ) );
		}
		foreach ( var camera in _park.SecurityCameras ) security.AddCamera( camera );
		int id = GuardPursuit.Select( security.Level( Cell( visitor ) ), default, guards );
		if ( id == 0 ) return;
		var chosen = _staff.First( s => s.Id == id );
		bool tired = chosen.Morale.Condition is { } condition && condition.EnergyPercent < rules.RestLevel;
		if ( GuardPursuit.Begin( (int)chosen.State, tired, () => GuardRoute( chosen, Cell( visitor ) ),
			() => rules.GuardDuration( chosen.Experience, chosen.Wage, chosen.Motivation ) ) is not { } duration ) return;
		chosen.Suspect = visitor.Id;
		chosen.State = NativeStaffState.Chasing;
		chosen.Timer = duration;
	}

	// 0062eac0, 0062eb10. Ground at either end uses unrestricted walking.
	private bool GuardRoute( NativeStaff guard, NativeCell to )
	{
		if ( _park.Closed && to.X is 47 or 48 && to.Y == 17 ) return false;
		var from = CellOf( guard.Walker );
		guard.Walker.Mode = _map.TileAt( from.X, from.Y ).Type == 0 || _map.TileAt( to.X, to.Y ).Type == 0 ? 1 : 0;
		return guard.Walker.SetDestination( Centre( to ) );
	}

	private static int GuardMove( NativeStaff guard )
	{
		guard.Walker.Step();
		return guard.Walker.Failed ? 2 : guard.Walker.Progress() == 0x10000 ? 0 : 1;
	}

	/// <summary>True for a visitor arrested during a gesture in a queue. 0061a906 clears their ride
	/// but not their link in its queue (+2cc, +2ce), which they keep until they are deleted.</summary>
	public static bool KeepsPlaceInQueue( PersonSnapshot person ) => person is { Prank: not 0, RideId: 0 } and
		{ State: NativeVisitorState.Escorted or NativeVisitorState.Leaving or NativeVisitorState.AtBusStop };

	private static bool OnPursuit( NativeStaff staff )
		=> (staff.State == NativeStaffState.Upset ? staff.BeforeUpset : staff.State)
			is NativeStaffState.Chasing or NativeStaffState.Escorting or NativeStaffState.Returning;

	// 00614650. False when no way home exists and the visitor is deleted.
	private bool LetGo( NativeStaff guard, NativeVisitor target )
	{
		var release = Centre( CellOf( guard.Walker ) );
		target.Walker.Teleport( release );
		target.PreviousPosition = release;
		_park.Voice( target, 0x80 );
		target.Walker.Mode = 1;
		if ( !RouteWithin( target, _layout.BusStops[0] ) )
		{
			Remove( target );
			return false;
		}
		Enter( target, NativeVisitorState.Leaving );
		return true;
	}

	// 005d3c60, states 26/28/29. Only the chase consumes energy.
	private void GuardTurn( NativeStaff guard )
	{
		var target = Person( guard.Suspect );
		if ( guard.State == NativeStaffState.Chasing )
		{
			guard.Morale.Condition?.Exert( guard.Experience );
			if ( target != null && _settings.Pranks is { } rules )
			{
				int timer = guard.Timer;
				var outcome = GuardPursuit.Advance( ref timer, () => GuardMove( guard ),
					() => Cell( target ) == CellOf( guard.Walker ), target.State, () => GuardRoute( guard, Cell( target ) ) );
				guard.Timer = timer;
				if ( outcome == GuardPursuit.Outcome.Following ) return;
				if ( outcome == GuardPursuit.Outcome.Caught )
				{
					ReportPrank( target, true );
					// 005d425a..005d42d7. One draw, then the opposite release point.
					bool first = (_random.Next() & 1) == 0;
					if ( GuardRoute( guard, first ? rules.ReleaseA : rules.ReleaseB ) ||
						GuardRoute( guard, first ? rules.ReleaseB : rules.ReleaseA ) )
					{
						guard.State = NativeStaffState.Escorting;
						// 00614560 and 0061a906. Remove the balloon without dropping a fragment.
						if ( target.Balloon != null ) ReleaseBalloon( target );
						target.RideId = 0;
						target.Thought = 0;
						target.ThoughtShown = false;
						Enter( target, NativeVisitorState.Escorted );
						return;
					}
					// Both routes failed. Native code falls through to a second report.
				}
				ReportPrank( target, false );
			}
			guard.Suspect = 0;
			guard.Walker.Mode = 0;
			Done( guard );
			return;
		}

		// 005d4620..005d46d6. On either arrival or path failure, put down the
		// guest on the guard's current tile. An orphaned escort returns immediately.
		if ( GuardMove( guard ) == 1 && (guard.State == NativeStaffState.Returning || target != null) ) return;
		if ( guard.State == NativeStaffState.Escorting && target != null )
		{
			if ( LetGo( guard, target ) )
			{
				target.Happiness = 10;
				Think( target, NativeThought.Unhappy );
			}
		}
		guard.Suspect = 0;
		guard.Walker.Mode = 0;
		if ( !GuardRoute( guard, _layout.Entrances[(int)(_turn & 1)] ) ) Done( guard );
		else guard.State = guard.State == NativeStaffState.Escorting ? NativeStaffState.Returning : NativeStaffState.Walking;
	}
}
