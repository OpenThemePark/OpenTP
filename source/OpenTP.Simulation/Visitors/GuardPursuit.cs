using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

/// <summary>One Inc security event (006323f9) and the chase until its first
/// report to 005aee30. Routing, movement and the eventual escort are separate.</summary>
public static class GuardPursuit
{
	public readonly record struct Candidate( int Id, NativeCell Cell, int State );
	public enum Outcome { Following, Caught, Abandoned }

	// 00632459, 006343c0..006344c6, 005d3af0. In this build EBP holds
	// the manager. The target cell on the stack is never used for distance.
	public static int Select( short security, NativeCell manager, IEnumerable<Candidate> guards )
	{
		if ( security <= 0 ) return 0;
		int best = int.MaxValue, chosen = 0;
		foreach ( var guard in guards )
		{
			if ( guard.State is not (0 or 1) ) continue;
			int dx = guard.Cell.X - manager.X, dy = guard.Cell.Y - manager.Y;
			int distance = dx * dx + dy * dy;
			if ( distance >= best ) continue;
			(best, chosen) = (distance, guard.Id);
		}
		return chosen;
	}

	// 005d3960..005d39df. Check only the selected guard. The caller supplies
	// 0062b010's status and the fatigue test from 0062b3b0, then 0062e4c0.
	// 005d3e90 sets the countdown to five times that guard's work duration.
	public static int? Begin( int status, bool tired, Func<bool> requestRoute, Func<int> workDuration )
		=> !tired && status is 0 or 1 && requestRoute() ? unchecked(5 * workDuration()) : null;

	// 005d4100. Read the cells after 0060b440 has advanced the walker.
	// A last step at time 1 is allowed. Only movement result 0 reroutes.
	public static Outcome Advance( ref int remaining, Func<int> move, Func<bool> sameCell,
		NativeVisitorState target, Func<bool> requestRoute )
	{
		if ( remaining == 0 ) return Outcome.Abandoned;
		remaining--;
		int result = move();
		if ( result == 2 ) return Outcome.Abandoned;
		if ( sameCell() ) return Catchable( target ) ? Outcome.Caught : Outcome.Abandoned;
		return result == 0 && !requestRoute() ? Outcome.Abandoned : Outcome.Following;
	}

	// 00614720..00614799 rejects a list of states, including all queue positions.
	public static bool Catchable( NativeVisitorState state ) => (int)state is not
		(>= 0 and <= 5 or >= 14 and <= 21 or >= 23 and <= 30);
}
