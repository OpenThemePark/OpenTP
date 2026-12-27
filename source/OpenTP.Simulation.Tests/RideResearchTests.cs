using System.IO;
using System.Text.Json;
using OpenTP.Simulation.Research;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class RideResearchTests
{
	// Inc Arabian: apcoast.sam overrides the inherited Rides.sam first tier.
	private static readonly ResearchLab.UpgradePath Palace = new( 3180, 0, 100, 100 );

	private static ResearchLab Resume( ResearchLab lab )
	{
		var copy = new ResearchLab();
		var json = JsonSerializer.Serialize( lab.Capture() );
		copy.Restore( JsonSerializer.Deserialize<ResearchLab.Snapshot>( json )! );
		Assert.Equal( json, JsonSerializer.Serialize( copy.Capture() ) );
		return copy;
	}

	[Fact]
	public void PalaceOffersOneTierAtATimeWithoutAPlacedRide()
	{
		var lab = new ResearchLab { WorkRate = 100 };
		Assert.False( lab.AssignUpgrade( null, Palace, 2 ) );
		for ( int tier = 1; tier <= 2; tier++ )
		{
			Assert.Equal( (tier, 100f), (lab.NextUpgrade( Palace )!.Level, lab.NextUpgrade( Palace )!.Goal) );
			Assert.True( lab.AssignUpgrade( null, Palace, tier ) );
			Assert.Null( lab.NextUpgrade( Palace ) );
			Assert.False( lab.AssignUpgrade( 1, Palace, tier ) );
			Assert.False( lab.Start( Palace.ObjectId, 100 ) );
			Assert.Equal( 0, lab.Tick( 5, 2 ) );
			Assert.Equal( 0, lab.Tick( 6, 0 ) );
			for ( uint step = 1; step <= 99; step++ ) Assert.Equal( 1, lab.Tick( step * 6, 2 ) );
			lab = Resume( lab );
			Assert.Equal( 99, lab.Project( 0 )!.Percent );
			Assert.Equal( tier, lab.Project( 0 )!.Level );
			Assert.Equal( tier - 1, lab.AvailableLevel( 3180, 0, 100, 100 ) );
			Assert.Equal( 1, lab.Tick( 600, 2 ) );
			lab = Resume( lab );
			Assert.Null( lab.Project( 0 ) );
			Assert.Equal( tier, lab.AvailableLevel( 3180, 0, 100, 100 ) );
			Assert.Equal( tier * 100L, lab.Paid );
			Assert.False( lab.IsDone( 3180 ) );
			Assert.Empty( lab.Capture().Done );
			Assert.False( lab.AssignUpgrade( null, Palace, tier ) );
		}
		Assert.Null( lab.NextUpgrade( Palace ) );
		Assert.False( lab.AssignUpgrade( null, Palace, 3 ) );
	}

	[Theory]
	[InlineData( 100, 100, 0, 1 )]
	[InlineData( 100, 0, 0, 1 )]
	[InlineData( 0, 100, 1, 2 )]
	[InlineData( -1, 100, 1, 2 )]
	[InlineData( 0, 0, 2, null )]
	[InlineData( 0, null, 1, null )]
	[InlineData( null, 100, 0, null )]
	public void FreeTiersAdvanceOnlyThroughPresentEntries( int? first, int? second, int available, int? project )
	{
		var lab = new ResearchLab();
		var path = Palace with { FirstCost = first, SecondCost = second };
		Assert.Equal( available, lab.AvailableLevel( 3180, 0, first, second ) );
		Assert.Equal( project, lab.NextUpgrade( path )?.Level );
		Assert.Null( lab.Capture().Upgrades );
		Assert.Equal( 0L, lab.Paid );
	}

	[Fact]
	public void PaidBaseMustFinishBeforeAFreeTierAndSecondProject()
	{
		var lab = new ResearchLab { WorkRate = 100 };
		var path = new ResearchLab.UpgradePath( 1200, 1, 0, 2 );
		Assert.False( lab.AssignUpgrade( null, path, 2 ) );
		Assert.Equal( 0, lab.AvailableLevel( 1200, 1, 0, 2 ) );
		Assert.True( lab.Start( 1200, 1 ) );
		Assert.Null( lab.NextUpgrade( path ) );
		Assert.Equal( 1, lab.Tick( 6, 2 ) );
		Assert.Equal( 1, lab.AvailableLevel( 1200, 1, 0, 2 ) );
		Assert.False( lab.AssignUpgrade( null, path, 1 ) );
		Assert.True( lab.AssignUpgrade( null, path, 2 ) );
		lab = Resume( lab );
		Assert.True( lab.IsDone( 1200 ) );
		Assert.Equal( 2, lab.Tick( 12, 4 ) );
		Assert.Equal( 3L, lab.Paid );
		Assert.Equal( 2, lab.AvailableLevel( 1200, 1, 0, 2 ) );
		Assert.Null( lab.NextUpgrade( path ) );
	}

	[Fact]
	public void EditingAndCancellationLeaveOtherTeamAndSharedFractionIntact()
	{
		var lab = new ResearchLab { WorkRate = 100 };
		Assert.True( lab.Start( 100, 9 ) );
		Assert.True( lab.Start( 101, 9 ) );
		Assert.False( lab.AssignUpgrade( null, Palace, 1 ) );
		Assert.False( lab.AssignUpgrade( 1, Palace, 2 ) );
		Assert.Equal( 101, lab.Project( 1 )!.ObjectId );
		Assert.True( lab.AssignUpgrade( 1, Palace, 1 ) );
		Assert.Equal( 0, lab.Tick( 6, 1 ) );
		lab = Resume( lab );
		Assert.Equal( 0.5f, lab.Capture().Owed );
		lab.Cancel( 1 );
		Assert.Equal( 0, lab.AvailableLevel( 3180, 0, 100, 100 ) );
		Assert.Equal( 1, lab.Tick( 12, 1 ) );
		Assert.Equal( 0.75f, lab.Project( 0 )!.Progress );
		Assert.True( lab.AssignUpgrade( null, Palace, 1 ) );
		Assert.Equal( 0f, lab.Project( 1 )!.Progress );
	}

	[Fact]
	public void ExistingOrdinaryCheckpointRoundTripsWithoutNewFields()
	{
		const string json = """{"Rate":85,"Owed":0.25,"Done":[99],"Teams":[{"ObjectId":100,"Goal":20,"Progress":0.25},null],"Paid":10}""";
		var lab = new ResearchLab();
		lab.Restore( JsonSerializer.Deserialize<ResearchLab.Snapshot>( json )! );
		Assert.True( lab.IsDone( 99 ) );
		Assert.False( lab.Start( 99, 1 ) );
		Assert.Equal( 0, lab.AvailableLevel( 99, 1, 100, 100 ) );
		Assert.Equal( 0, lab.Project( 0 )!.Level );
		Assert.Equal( json, JsonSerializer.Serialize( lab.Capture() ) );
	}

	[Fact]
	public void InvalidCheckpointDoesNotReplaceCurrentLab()
	{
		var lab = new ResearchLab();
		Assert.True( lab.AssignUpgrade( null, Palace, 1 ) );
		var state = lab.Capture();
		var current = state.Teams[0]!;
		foreach ( var invalid in new[]
		{
			state with { Upgrades = [new( 3180, 1 )] },
			state with { Upgrades = [new( 100, 1 ), new( 100, 2 )] },
			state with { Upgrades = [new( 100, 0 )] },
			state with { Upgrades = [new( 100, 3 )] },
			state with { Teams = [current, current] },
			state with { Teams = [current with { Level = 3 }, null] },
			state with { Teams = [current with { Goal = 0 }, null] },
		} )
			Assert.Throws<InvalidDataException>( () => lab.Restore( invalid ) );
		Assert.Equal( JsonSerializer.Serialize( state ), JsonSerializer.Serialize( lab.Capture() ) );
	}
}
