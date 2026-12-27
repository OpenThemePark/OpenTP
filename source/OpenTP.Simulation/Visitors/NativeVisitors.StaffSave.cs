using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

public sealed partial class NativeVisitors
{
	// OpenTP runtime continuation. The staff roster owns the entity ID, patrol
	// rectangle and learned ability. Learning (+0x220) and progress (+0x224)
	// belong to the in-progress assignment, consumed by Study (0062aa50).
	public sealed record StaffSnapshot( NativeStaffJob Job, NativeWalker.Snapshot Walker, int ChainIndex,
		NativeVector PreviousPosition, NativeStaffState State, int RideId, NativeCell? Litter,
		int Experience, int Wage, int TrainingBonus, int Learning, int TrainingProgress, int Timer, bool Lost )
	{
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
		public NativeCell? RestEntrance { get; init; }

		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		public int Suspect { get; init; }

		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		public int UpsetTurns { get; init; }

		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		public NativeStaffState BeforeUpset { get; init; }
	}

	public StaffSnapshot? CaptureStaff( int id )
	{
		if ( _staff.FirstOrDefault( s => s.Id == id ) is not { } person )
			return null; // Hired since the last SyncStaff.
		var (x, y) = person.Walker.Cell;
		int index = 0;
		foreach ( var walker in _staffCrowd.At( x, y ) )
		{
			if ( walker == person.Walker ) break;
			index++;
		}
		return new( person.Job, person.Walker.Capture(), index, person.PreviousPosition, person.State,
			person.RideId, person.Litter, person.Experience, person.Wage, person.TrainingBonus,
			person.Learning, person.TrainingProgress, person.Timer, person.Lost ) { RestEntrance = person.RestEntrance, Suspect = person.Suspect,
			UpsetTurns = person.UpsetTurns, BeforeUpset = person.BeforeUpset };
	}

	public static void ValidateStaff( StaffSnapshot s )
	{
		if ( s == null || !Enum.IsDefined( s.Job ) || !Enum.IsDefined( s.State ) || s.ChainIndex < 0 ||
			s.Walker is not { Points.Length: 5, Segments.Length: 4, Count: >= 0, Index: >= 0, Mode: 0 or 1 } ||
			s.Walker.WindowSize != Math.Min( 5, s.Walker.Count ) || s.Walker.Index >= Math.Max( 1, s.Walker.WindowSize ) )
			throw new InvalidDataException( "Invalid staff route." );

		if ( s.UpsetTurns < 0 || !Enum.IsDefined( s.BeforeUpset ) || s.BeforeUpset == NativeStaffState.Upset )
			throw new InvalidDataException( "Invalid staff interruption." );
		// 00628180 keeps every assignment of the interrupted state.
		if ( s.State == NativeStaffState.Upset ) s = s with { State = s.BeforeUpset };

		bool pursuing = s.State is NativeStaffState.Chasing or NativeStaffState.Escorting;
		if ( s.Suspect < 0 || !pursuing && s.Suspect != 0 ||
			(s.Job != NativeStaffJob.Guard && (pursuing || s.State == NativeStaffState.Returning || s.Walker.Mode != 0)) ||
			(s.State == NativeStaffState.Chasing && s.Timer < 0) )
			throw new InvalidDataException( "Invalid guard assignment." );

		bool onBreak = s.State is NativeStaffState.ToRest or NativeStaffState.Resting or NativeStaffState.WaitingToRest;
		if ( onBreak != s.RestEntrance.HasValue || s.RestEntrance is { X: >= 128 } or { Y: >= 128 } )
			throw new InvalidDataException( "Invalid staff room." );

		var (first, last) = AbilitiesOf( s.Job );
		if ( s.Learning != 0 && (s.Learning < first || s.Learning > last) ||
			s.Learning == 0 && s.State is NativeStaffState.ToTraining or NativeStaffState.Training ||
			s.TrainingProgress is < 0 or >= TrainingLength || s.TrainingProgress % SkillIncrement != 0 ||
			s.TrainingProgress != 0 && s.State != NativeStaffState.Training )
			throw new InvalidDataException( "Invalid staff training." );

		// FindWork reserves a target by setting exactly one field on the employee.
		// The target can disappear before Finish, which already handles that case.
		if ( s.RideId < 0 || s.RideId != 0 && s.Job is not (NativeStaffJob.Mechanic or NativeStaffJob.Handyman) ||
			s.Litter != null && (s.RideId != 0 || s.Job != NativeStaffJob.Handyman) ||
			(s.RideId != 0 || s.Litter != null) && s.State is not (NativeStaffState.Going or NativeStaffState.Working) )
			throw new InvalidDataException( "Invalid staff assignment." );
	}

	/// <summary>After hiring the roster, restore in descending ChainIndex order. Teleport inserts at the head.</summary>
	public void RestoreStaff( int id, StaffSnapshot s )
	{
		ValidateStaff( s );
		if ( _staff.FirstOrDefault( member => member.Id == id ) is not { } person || person.Job != s.Job )
			throw new InvalidDataException( "Staff checkpoint does not match the roster." );
		if ( _staff.Any( other => other != person &&
			(s.RideId != 0 && other.RideId == s.RideId || s.Litter != null && other.Litter == s.Litter) ) )
			throw new InvalidDataException( "Duplicate staff assignment." );

		// Keep the object retained by the roster. A fresh route or a second call
		// to Train would reset progress. Only the next real TickStaff may finish it.
		person.Walker.Teleport( s.Walker.Position );
		person.Walker.Mode = s.Walker.Mode;
		person.Walker.Restore( s.Walker );
		person.PreviousPosition = s.PreviousPosition;
		person.State = s.State;
		person.RestEntrance = s.RestEntrance;
		person.Suspect = s.Suspect;
		person.UpsetTurns = s.UpsetTurns;
		person.BeforeUpset = s.BeforeUpset;
		person.RideId = s.RideId;
		person.Litter = s.Litter;
		person.Experience = s.Experience;
		person.Wage = s.Wage;
		person.TrainingBonus = s.TrainingBonus;
		person.Learning = s.Learning;
		person.TrainingProgress = s.TrainingProgress;
		person.Timer = s.Timer;
		person.Lost = s.Lost;
	}
}
