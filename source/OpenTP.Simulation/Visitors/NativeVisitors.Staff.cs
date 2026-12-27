using System;
using System.Collections.Generic;
using System.Linq;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

/// <summary>The employee kinds in the order of the hiring slots (+0x02 of the original: 5, 4, 6, 7, 8, 0x14).</summary>
public enum NativeStaffJob
{
	Handyman,
	Mechanic,
	Entertainer,
	Guard,
	Researcher,
	Gardener,
}

public enum NativeStaffState
{
	Idle,
	Walking,
	Going,
	Working,
	ToTraining,
	Training,
	ToRest,
	Resting,
	WaitingToRest,
	Chasing,
	Escorting,
	Returning,
	Upset,
}

public sealed class NativeStaff
{
	internal NativeStaff( int id, NativeStaffJob job, NativeWalker walker )
	{
		Id = id;
		Job = job;
		Walker = walker;
		PreviousPosition = walker.Position;
	}

	public int Id { get; }

	public NativeStaffJob Job { get; }

	public NativeWalker Walker { get; }

	public NativeVector PreviousPosition { get; internal set; }

	public NativeStaffState State { get; internal set; }

	/// <summary>The attraction being seen to, or zero.</summary>
	public int RideId { get; internal set; }

	/// <summary>The litter tile being seen to.</summary>
	public NativeCell? Litter { get; internal set; }

	/// <summary>+0x24c to +0x258: the patrol rectangle, both corners included, or null.</summary>
	public (NativeCell Min, NativeCell Max)? Zone { get; set; }

	/// <summary>Staff_IsInPatrolZone (0062c610).</summary>
	public bool Covers( NativeCell cell )
		=> Zone is not { } zone ||
		   cell.X >= zone.Min.X && cell.X <= zone.Max.X && cell.Y >= zone.Min.Y && cell.Y <= zone.Max.Y;

	/// <summary>+0x210.</summary>
	public int Experience { get; set; }

	/// <summary>World's grade-dependent work duration. Restored from the roster.</summary>
	public int? WorldWorkDuration { get; set; }

	/// <summary>+0x214, the monthly wage.</summary>
	public int Wage { get; set; }

	/// <summary>Inc +0x234, also held by the employee's payroll subscriber.</summary>
	public StaffMotivation Morale { get; set; } = new();
	public float Motivation => Morale.Value;
	public int AgencyTier { get; set; }
	/// <summary>+0x248, identified by its unique door across a cold reload.</summary>
	public NativeCell? RestEntrance { get; internal set; }

	/// <summary>StaffAgencies[n].TrainingExperienceGainModifier.</summary>
	public int TrainingBonus { get; set; }

	/// <summary>+0x218: the ABILITIES entry learnt, or zero.</summary>
	public int Ability { get; set; }

	/// <summary>+0x220: the ability being learnt.</summary>
	public int Learning { get; internal set; }

	/// <summary>+0x224.</summary>
	public int TrainingProgress { get; internal set; }

	/// <summary>A scientist at a bench (state 0x18), the only state that does research.</summary>
	public bool Researching => Job == NativeStaffJob.Researcher && State == NativeStaffState.Working;

	/// <summary>
	/// 0062e4c0 for a scientist: from Researcher.MinResearchAbility to MaxResearchAbility with
	/// experience. A researcher on a break no longer contributes.
	/// </summary>
	public int ResearchFactor
	{
		get
		{
			if ( Wage < 10 )
				return 1;
			var share = (Math.Min( Experience, NativeVisitors.MaxExperience ) << 14) / NativeVisitors.MaxExperience;
			return ((0x4000 - share) * 2 + share * 6) >> 14;
		}
	}

	internal int Timer { get; set; }

	/// <summary>Inc guard +5d2, the visitor pursued or escorted.</summary>
	public int Suspect { get; internal set; }

	/// <summary>Inc +e0 and +1b8 in state 14: a whingeing visitor holds the employee up.</summary>
	internal int UpsetTurns { get; set; }
	internal NativeStaffState BeforeUpset { get; set; }

	// The last walk to a room failed: wander off before trying again.
	internal bool Lost { get; set; }
}

/// <summary>
/// The work of the employees: what each job looks for, from 005d52a0 (handyman), 005da3d0 and
/// 005da7c0 (mechanic), 005d1a30 (entertainer) and 005d3c10 (guard).
/// </summary>
/// <remarks>
/// Ported: which work each job takes, the nearest one nobody else has, and wandering when
/// there is none. OpenTPI choices, not traced: how long a job takes, how far a handyman sees
/// litter, and what an entertainer gives. Not ported: strikes and crime.
/// </remarks>
public sealed partial class NativeVisitors
{
	public const int CleaningTurns = 20, RepairTurns = 80, LitterSight = 16, EntertainmentReach = 3;

	/// <summary>AllStaffConstants of Standard.sam.</summary>
	/// <summary>
	/// What the training window asks for (00639b20, a constant of the executable).
	/// MinExperienceForTraining of Standard.sam (30000) is only read when an employee is dropped
	/// on the training room (00629b20), to send them there at once; that gesture is not ported.
	/// </summary>
	public const int TrainingWindowExperience = 10000;

	public const int MaxExperience = 100000, TrainingExperience = 5000,
		SkillIncrement = 10, TrainingLength = 3000;

	/// <summary>The abilities of ABILITIES.str a job can learn: the ones the missions ask of it.</summary>
	public static (int First, int Last) AbilitiesOf( NativeStaffJob job ) => job switch
	{
		NativeStaffJob.Mechanic => (1, 6),
		NativeStaffJob.Handyman => (7, 8),
		NativeStaffJob.Guard => (9, 9),
		NativeStaffJob.Gardener => (10, 14),
		_ => (1, 0),
	};

	/// <summary>Sends an employee to the training room; false when they cannot learn that now.</summary>
	public bool Train( int id, int ability )
	{
		if ( _staff.FirstOrDefault( staff => staff.Id == id ) is not { } staff || staff.Learning != 0 )
			return false;
		var (first, last) = AbilitiesOf( staff.Job );
		if ( ability < first || ability > last || ability == staff.Ability ||
			 staff.Experience < TrainingWindowExperience || _park.TrainingRooms.Count == 0 )
			return false;
		staff.Learning = ability;
		staff.TrainingProgress = 0;
		// A guard first finishes the chase or the escort. Their detainee depends on it.
		if ( !OnPursuit( staff ) ) Done( staff );
		return true;
	}

	/// <summary>Staff_CancelTraining (0062e7a0): what was learnt so far is lost.</summary>
	public void CancelTraining( int id )
	{
		if ( _staff.FirstOrDefault( staff => staff.Id == id ) is not { Learning: not 0 } staff )
			return;
		staff.Learning = 0;
		staff.TrainingProgress = 0;
		if ( !OnPursuit( staff ) ) Done( staff );
	}

	// 0062aa50.
	private void Study( NativeStaff staff )
	{
		staff.TrainingProgress += SkillIncrement;
		if ( staff.TrainingProgress < TrainingLength )
			return;
		staff.Ability = staff.Learning;
		staff.Learning = 0;
		staff.TrainingProgress = 0;
		staff.Morale.CompleteTraining(); // 0062aae0
		var experience = staff.Experience + TrainingExperience;
		experience += staff.TrainingBonus * experience / 100;
		staff.Experience = Math.Min( experience, MaxExperience );
		Done( staff );
		_park.Trained( staff );
	}

	// To the nearest of these tiles; false when none can be walked to.
	private bool Head( NativeStaff staff, IEnumerable<NativeCell> rooms )
	{
		var here = CellOf( staff.Walker );
		return rooms.OrderBy( cell => Squared( here, cell ) ).Any( cell => staff.Walker.SetDestination( Centre( cell ) ) );
	}

	private readonly List<NativeStaff> _staff = [];
	private readonly NativeCrowd _staffCrowd = new();

	public IReadOnlyList<NativeStaff> Staff => _staff;

	public NativeStaff Hire( int id, NativeStaffJob job, NativeCell at )
	{
		INativeWalkMap map = _park.EmployeeTuning?.Motivation?.Rest == null ? _map : new StaffDoors( _map, _park );
		var staff = new NativeStaff( id, job, new NativeWalker( map, _staffCrowd, Centre( at ), 0 ) );
		_staff.Add( staff );
		return staff;
	}

	public void Fire( int id )
	{
		if ( _staff.FirstOrDefault( staff => staff.Id == id ) is not { } staff )
			return;
		// 005d33e5..005d342d. Dismissal puts the detainee down where the guard stands,
		// without the thought and happiness of an ordinary release.
		if ( staff.State == NativeStaffState.Escorting && Person( staff.Suspect ) is { } detainee )
			LetGo( staff, detainee );
		staff.Walker.Leave();
		_staff.Remove( staff );
	}

	private int EntertainmentAt( NativeCell cell )
		=> _staff.Any( staff => staff.Job == NativeStaffJob.Entertainer &&
			Distance( CellOf( staff.Walker ), cell ) <= EntertainmentReach ) ? 1 : 0;

	private static int Distance( NativeCell a, NativeCell b )
		=> Math.Max( Math.Abs( a.X - b.X ), Math.Abs( a.Y - b.Y ) );

	private static int Squared( NativeCell a, NativeCell b )
		=> (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

	private void TickStaff()
	{
		foreach ( var staff in _staff )
		{
			staff.PreviousPosition = staff.Walker.Position;
			switch ( staff.State )
			{
				case NativeStaffState.Chasing:
				case NativeStaffState.Escorting:
				case NativeStaffState.Returning:
					GuardTurn( staff );
					break;
				case NativeStaffState.Upset:
					// 005d14d0 family, state 14. Every timer of the interrupted task waits.
					if ( --staff.UpsetTurns > 0 ) staff.Morale.Condition?.ChangeHappiness( -1 );
					else staff.State = staff.BeforeUpset;
					break;
				case NativeStaffState.Idle:
					FindWork( staff );
					break;
				case NativeStaffState.ToRest:
				case NativeStaffState.Resting:
				case NativeStaffState.WaitingToRest:
					RestTurn( staff );
					break;
				case NativeStaffState.Walking:
					staff.Walker.Step();
					if ( staff.Walker.Failed || staff.Walker.Progress() == 0x10000 )
					{
						staff.State = NativeStaffState.Idle;
						// 005d3d2b and the five sibling state-1 callers dispatch on arrival.
						if ( RestSettings( staff ) is { } rules && staff.Morale.Condition!.EnergyPercent <= rules.Level )
							FindWork( staff );
					}
					// 005d1eeb, 005d2aa5, 005d3d13, 005d5755, 005da2c5, 0061b65d:
					// state 1 charges only a step returning neither arrival nor failure.
					else staff.Morale.Condition?.Exert( staff.Experience );
					break;
				case NativeStaffState.Going:
					staff.Walker.Step();
					if ( staff.Walker.Failed )
						GiveUpOn( staff );
					else if ( staff.Walker.Progress() == 0x10000 )
					{
						staff.Timer = staff.Job != NativeStaffJob.Mechanic ? CleaningTurns
							: Ride( staff.RideId ) is { Upgrade.Requested: true } target
								? staff.WorldWorkDuration is { } duration
									? target.Upgrade.WorldWorkTurns( target.UpgradeTiers, duration )
									: target.Upgrade.WorkTurns( target.UpgradeTiers, staff.Experience, staff.Wage, staff.Motivation )
								: RepairTurns;
						staff.State = NativeStaffState.Working;
					}

					break;
				case NativeStaffState.ToTraining:
					staff.Walker.Step();
					if ( staff.Walker.Failed )
						GiveUpOn( staff );
					else if ( staff.Walker.Progress() == 0x10000 )
						staff.State = NativeStaffState.Training;
					break;
				case NativeStaffState.Training:
					Study( staff );
					break;
				case NativeStaffState.Working:
					// 005da7c5, 005d5780/92. Travel to a job is a distinct state.
					if ( staff.Job is NativeStaffJob.Mechanic or NativeStaffJob.Handyman )
						staff.Morale.Condition?.Exert( staff.Experience );
					// A scientist stays at the bench while the lab stands.
					if ( staff.Job == NativeStaffJob.Researcher )
					{
						if ( _park.ResearchRooms.Count == 0 )
							staff.State = NativeStaffState.Idle;
						else
						{
							staff.Morale.Condition?.Exert( staff.Experience, researching: true );
							// 00628a4a..00628ac1 tests after the state-24 debit.
							if ( RestSettings( staff ) is { } lab && staff.Morale.Condition!.EnergyPercent <= lab.Level )
							{
								Done( staff );
								FindWork( staff );
							}
						}
					}
					else if ( staff.Job == NativeStaffJob.Mechanic && Ride( staff.RideId ) is { Upgrade.Requested: true } )
					{
						int remaining = staff.Timer;
						if ( NativeRideUpgrade.WorkTurn( ref remaining ) ) Finish( staff );
						staff.Timer = remaining;
					}
					else if ( --staff.Timer <= 0 )
						Finish( staff );
					break;
			}
		}
	}

	private static void GiveUpOn( NativeStaff staff )
	{
		Done( staff );
		staff.Lost = true;
	}

	private void FindWork( NativeStaff staff )
	{
		var here = CellOf( staff.Walker );
		if ( RestSettings( staff ) is { } rules && staff.Morale.Condition!.EnergyPercent <= rules.Level )
		{
			if ( SeekRest( staff, rules ) ) return;
			// 0062b3b0 is strict after the room check. The guard has
			// no separate work gate (005d3c10); it too resumes patrol.
			if ( staff.Morale.Condition.EnergyPercent < rules.Level )
			{
				Patrol( staff, here );
				return;
			}
		}
		if ( staff.Lost )
		{
			staff.Lost = false;
			if ( RandomDestination( staff.Walker ) )
			{
				BeginPatrol( staff );
				return;
			}
		}

		if ( staff.Learning != 0 && Head( staff, _park.TrainingRooms ) )
		{
			staff.State = NativeStaffState.ToTraining;
			return;
		}

		if ( staff.Job == NativeStaffJob.Researcher && Head( staff, _park.ResearchRooms ) )
		{
			staff.State = NativeStaffState.Going;
			return;
		}

		if ( staff.Job is NativeStaffJob.Mechanic or NativeStaffJob.Handyman )
		{
			var ride = _park.Rides
				.Where( ride => (staff.Job == NativeStaffJob.Mechanic ? NeedsRepair( ride ) : ride.Dirty) &&
					staff.Covers( ride.Queue.Back ) && _staff.All( other => other.RideId != ride.Id ) )
				.OrderBy( ride => Squared( here, ride.Queue.Back ) )
				.FirstOrDefault( ride => staff.Walker.SetDestination( Centre( ride.Queue.Back ) ) );
			if ( ride != null )
			{
				staff.RideId = ride.Id;
				staff.State = NativeStaffState.Going;
				return;
			}
		}

		if ( staff.Job == NativeStaffJob.Handyman )
		{
			var litter = _litter.Keys
				.Where( cell => staff.Covers( cell ) && Distance( here, cell ) <= LitterSight && _staff.All( other => other.Litter != cell ) )
				.OrderBy( cell => Squared( here, cell ) )
				.Cast<NativeCell?>()
				.FirstOrDefault( cell => staff.Walker.SetDestination( Centre( cell!.Value ) ) );
			if ( litter != null )
			{
				staff.Litter = litter;
				staff.State = NativeStaffState.Going;
				return;
			}
		}

		Patrol( staff, here );
	}

	private void Patrol( NativeStaff staff, NativeCell here )
	{
		// Strayed or just assigned: back to the middle of the patrol area first.
		var strayed = !staff.Covers( here ) && staff.Zone is { } zone && staff.Walker.SetDestination( Centre(
			new NativeCell( (byte)((zone.Min.X + zone.Max.X) / 2), (byte)((zone.Min.Y + zone.Max.Y) / 2) ) ) );
		if ( strayed || RandomDestination( staff.Walker ) )
			BeginPatrol( staff );
	}

	// A manual call uses the usual patrol, routing and service time. Cancelling
	// withdraws that request only. Breakdowns still require automatic service.
	public void ToggleMechanicRequest( NativeRide ride )
	{
		if ( ride.Upgrade.Requested ) return;
		if ( !ride.MechanicRequested && (byte)ride.Life == 0 ) return;
		ride.MechanicRequested = !ride.MechanicRequested;
		if ( NeedsRepair( ride ) ) return;
		foreach ( var staff in _staff )
			if ( staff.Job == NativeStaffJob.Mechanic && staff.RideId == ride.Id )
				Done( staff );
	}

	public void CancelUpgrade( NativeRide ride )
	{
		if ( !ride.Upgrade.Requested ) return;
		ride.CancelUpgrade();
		foreach ( var staff in _staff )
			if ( staff.Job == NativeStaffJob.Mechanic && staff.RideId == ride.Id )
				Done( staff );
	}

	private static bool NeedsRepair( NativeRide ride )
		=> (byte)ride.Life != 0 && (ride.Upgrade.Requested || ride.MechanicRequested || ride.Script.Get( "VAR_BREAKSTAT" ) != 0 || ride.Script.Get( "VAR_WORN" ) != 0);

	private void Finish( NativeStaff staff )
	{
		if ( staff.Litter is { } cell )
			_litter.Remove( cell );
		else if ( Ride( staff.RideId ) is { } ride )
		{
			if ( staff.Job == NativeStaffJob.Mechanic )
			{
				ride.Repair();
				if ( ride.FinishUpgrade() is { } work ) _park.Upgraded( ride, work );
				else _park.Repaired( ride );
			}
			else
				ride.Clean();
		}

		Done( staff );
	}

	private static void Done( NativeStaff staff )
	{
		staff.RideId = 0;
		staff.Litter = null;
		staff.RestEntrance = null;
		staff.State = NativeStaffState.Idle;
	}
}
