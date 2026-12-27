using System.Text.Json;
using OpenTP.Simulation.Research;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class DebugResearchTests
{
	[Fact]
	public void IncRetainsUnrelatedOperationsAndPaidWork()
	{
		var lab = new ResearchLab();
		Assert.True( lab.Start( 1703, 100 ) );
		Assert.True( lab.Start( 1103, 400 ) );
		lab.Tick( 6, 2 );
		var before = lab.Capture();
		ResearchLab.UpgradePath[] catalog = [new( 1103, 400, 50, 80 ), new( 1200, 0, null, null )];
		Assert.Equal( (2, 2), lab.DebugResearchAll( catalog ) );
		Assert.Equal( before.Teams[0], lab.Capture().Teams[0] );
		Assert.Null( lab.Project( 1 ) );
		Assert.False( lab.IsDone( 1703 ) );
		Assert.Equal( (0, 0), lab.DebugResearchAll( catalog ) );
		var copy = new ResearchLab();
		copy.Restore( lab.Capture() );
		Assert.Equal( before.Paid, copy.Paid );
		Assert.Equal( before.Owed, copy.Capture().Owed );
		Assert.Equal( 2, copy.AvailableLevel( 1103, 400, 50, 80 ) );
		Assert.True( copy.IsDone( 1200 ) );
	}

	[Fact]
	public void WorldRetainsEffortAndIncludesAttachmentsAfterReload()
	{
		static ResearchLab New()
		{
			var lab = new ResearchLab();
			lab.ConfigureWorld( new( 2, 35, [4,5,6,8,12], [2,3,4,5,6], 85,
				[100,15,30,15,10], [0,0,80,85,85] ), [new( 1150, 0, 1, 600, 500, 750 ),
				new( 1500, 4, 0, 1000, ParentId: 1150 )], _ => false );
			return lab;
		}
		var lab = New();
		lab.World!.SetEffort( 1, 47 );
		Assert.Equal( (2, 2), lab.DebugResearchAll( [] ) );
		var copy = New();
		copy.Restore( JsonSerializer.Deserialize<ResearchLab.Snapshot>( JsonSerializer.Serialize( lab.Capture() ) )! );
		Assert.Equal( 47, copy.World!.Effort( 1 ) );
		Assert.Equal( 0, copy.World.PendingCount );
		Assert.True( copy.IsDone( 1500 ) );
		Assert.Equal( 2, copy.AvailableLevel( 1150, 600, 500, 750 ) );
		Assert.Equal( (0, 0), copy.DebugResearchAll( [] ) );
		Assert.False( New().IsDone( 1150 ) );
	}
}
