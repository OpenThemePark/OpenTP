namespace OpenTP.Simulation.Missions;

/// <summary>Inc 005aee30. One park's guard chases, including escapes.
/// Event 0xe alone does not count. The two outcomes are reported at 005d4243 and 005d431a.</summary>
public readonly record struct ChallengePranks( int ThisMonth, int EscapedThisMonth, int Ever )
{
	// 005c380f, 005c394a, 005c39d8. Both 39 and 40 read 005b2540.
	// 39 ignores TriggerData and the generation of previous offenders.
	// The caller supplies 005b0210(0)'s filtered headcount, not all arrivals.
	public bool Triggered( int type, int trigger, int inPark ) => type switch
	{
		38 => inPark >= trigger,
		39 => Ever != 0,
		40 => Ever >= trigger,
		_ => false,
	};

	// 005af581..005af58d. +2282c survives the monthly reset.
	public ChallengePranks NextMonth() => new( 0, 0, Ever );

	// 005aee5b..005aeede -> 005c8940. The object filter is zero.
	// The native fan-out includes 48. Its separate periodic measurement
	// at 005c5132 still applies before evaluation.
	public ChallengePranks Resolve( ChallengeBoard board, int generation, bool caught )
	{
		int category = generation == 0 ? 40 : 39;
		foreach ( var run in board.Slots )
		{
			if ( run.State is not (ChallengeState.Preparing or ChallengeState.Running) )
				continue;
			if ( run.Rule.Type is 38 or 48 || run.Rule.Type == category )
				run.Value = unchecked(run.Value + 1);
		}
		return new( unchecked(ThisMonth + 1), caught ? EscapedThisMonth : unchecked(EscapedThisMonth + 1),
			unchecked(Ever + 1) );
	}
}
