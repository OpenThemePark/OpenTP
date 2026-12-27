using OpenTP.Simulation.Visitors;
using Xunit;
using static OpenTP.Simulation.Visitors.GuardPursuit;

namespace OpenTP.Simulation.Tests;

// tools/native_guard_pursuit.py uses the same manager (5,5) and target (20,20).
public sealed class GuardPursuitTests
{
	[Theory]
	[InlineData( -1, 0, 0 )]
	[InlineData( 0, 0, 0 )]
	[InlineData( 1, 0, 11 )]
	[InlineData( 1, 1, 11 )]
	[InlineData( 1, 26, 12 )]
	public void SelectsInListOrderFromManager( int security, int firstState, int expected )
	{
		Candidate first = new( 11, new( 5, 8 ), firstState );
		Assert.Equal( expected, Select( (short)security, new( 5, 5 ), [first, new( 12, new( 20, 19 ), 0 )] ) );
		Assert.Equal( expected, Select( (short)security, new( 5, 5 ), [first, new( 12, new( 8, 5 ), 0 )] ) );
		Assert.Equal( 0, Select( (short)security, new( 5, 5 ), [] ) );
	}

	[Fact]
	public void NoReportOrRetryUntilRouteAccepted()
	{
		Assert.Null( Begin( 1, true, () => throw new Exception(), () => throw new Exception() ) );
		Assert.Null( Begin( 2, false, () => throw new Exception(), () => throw new Exception() ) );
		Assert.Null( Begin( 0, false, () => false, () => throw new Exception() ) );
		Assert.Equal( 85, Begin( 1, false, () => true, () => 17 ) );
	}

	[Theory]
	[InlineData( 0, false, true, Outcome.Following )]
	[InlineData( 0, false, false, Outcome.Abandoned )]
	[InlineData( 1, false, false, Outcome.Following )]
	[InlineData( 2, false, false, Outcome.Abandoned )]
	[InlineData( 2, true, false, Outcome.Abandoned )]
	[InlineData( 0, true, false, Outcome.Caught )]
	public void LastStep( int walk, bool together, bool route, Outcome expected )
	{
		int remaining = 1, requests = 0;
		Assert.Equal( expected, Advance( ref remaining, () => walk, () => together,
			NativeVisitorState.Wandering, () => { requests++; return route; } ) );
		Assert.Equal( walk == 0 && !together ? 1 : 0, requests );
		Assert.Equal( 0, remaining );
		Assert.Equal( Outcome.Abandoned, Advance( ref remaining, () => throw new Exception(),
			() => true, NativeVisitorState.Wandering, () => true ) );
	}

	[Fact]
	public void CatchabilityMatchesNativeRange()
	{
		Assert.Equal( new[] { 6, 7, 8, 9, 10, 11, 12, 13, 22, 31 },
			Enumerable.Range( 0, 32 ).Where( s => Catchable( (NativeVisitorState)s ) ) );
	}
}
