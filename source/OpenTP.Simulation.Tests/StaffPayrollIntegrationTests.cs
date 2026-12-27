using OpenTP.Common;
using OpenTP.Simulation.Finance;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Timing;
using Xunit;

namespace OpenTP.Simulation.Tests;

// ParkStaff reads sprite names via the mounted file system.
[CollectionDefinition( "Staff payroll", DisableParallelization = true )]
public sealed class StaffPayrollCollection { }

[Collection( "Staff payroll" )]
public sealed class StaffPayrollIntegrationTests
{
	[Fact]
	public void TrainingUpdatesTheSameEmployeeSubscribedToMonthChanges()
	{
		var previous = GlobalNamespace.FileSystem;
		try
		{
			GlobalNamespace.FileSystem = new BaseFileSystem( [AppContext.BaseDirectory], [] );
			var bus = new ParkMessageBus();
			var finance = new ParkFinance( new ParkEconomyTuning( 1000, 0,
				Enumerable.Repeat( new LoanOffer( 10, 0, 12, 0 ), 8 ).ToArray(), new( 1, 1, 1, 1, 1 ) ) );
			var empty = Enum.GetValues<SimulationStaffRole>().ToDictionary( role => role, _ => 0 );
			var roster = new ParkStaff( "science", StaffCandidateTuning.OriginalStandard,
				new StaffPoolTuning( empty, empty, empty, empty, 90, 10 ), 1, finance, bus );
			var member = roster.Restore( SimulationStaffRole.Mechanic, "A", 90, 40000, 0, 0, default, null! );
			bus.Broadcast( 0x0c, default );
			Assert.Equal( 910, finance.Balance );
			Assert.Equal( 100f, member.Morale.Value );
			roster.Trained( member.EntityId, 1, 50000 );
			Assert.Same( member, Assert.Single( roster.Members ) );
			bus.Broadcast( 0x0c, default );
			Assert.Equal( 820, finance.Balance );
			Assert.Equal( 180, roster.Payroll.TotalStaffWages );
			Assert.Equal( 83f, member.Morale.Value );
			Assert.Null( member.Condition );

			var artist = roster.Restore( SimulationStaffRole.Entertainer, "B", 49, 50000, 0, 0, default, null!,
				happiness: 70, energy: 93 );
			bus.Broadcast( 0x0c, default );
			Assert.Equal( 61.25f, artist.Condition!.Happiness );
			Assert.Equal( 93f, artist.Condition.Energy );
			Assert.Equal( 83f, artist.Morale.Value );
			Assert.Null( member.Condition );
		}
		finally
		{
			GlobalNamespace.FileSystem = previous;
		}
	}
}
