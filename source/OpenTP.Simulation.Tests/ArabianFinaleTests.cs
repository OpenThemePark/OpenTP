using OpenTP.Simulation.Missions;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ArabianFinaleTests
{
	// Inc miss17.sam ExitStatistic[0..3], Standard.sam ShareInfo.
	private static readonly MissionGoals Finale = new( 17, null, 0,
	[
		new( MissionStatisticType.VisitorsInPark, 200 ),
		new( MissionStatisticType.ParkAwards, 6 ),
		new( MissionStatisticType.SharePercent, 51 ),
		new( MissionStatisticType.BankBalance, 100000 )
	] );

	[Theory]
	[InlineData( 199, 6, 15300, 100000, false )]
	[InlineData( 200, 5, 15300, 100000, false )]
	[InlineData( 200, 6, 15299, 100000, false )]
	[InlineData( 200, 6, 15300,  99999, false )]
	[InlineData( 200, 6, 15300, 100000, true )]
	[InlineData( 533, 6, 15300, 108188, true )]
	public void RequiresAllFourGoalsTogether( int visitors, int awards, int shares, int netBalance, bool ready )
	{
		var facts = new MissionFacts( netBalance, visitors, awards, shares * 100 / 30000 );
		var requirements = MissionRules.Evaluate( Finale, facts );
		Assert.Equal( 4, requirements.Count );
		Assert.Equal( ready, MissionRules.Complete( requirements ) );
	}
}
