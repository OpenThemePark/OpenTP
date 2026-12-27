using System.Collections.Generic;
using System.Linq;
using OpenTP.Simulation.Advisor;
using OpenTP.Simulation.Missions;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Visitors;

public sealed partial class ParkVisitors : IIncManagementPark, IIncMechanicAdvicePark
{
	// 005b5590(0,0) counts category 0, including closed or broken rides.
	// As for HasRideOrSideshow, deletion is projected by the scene lifetime.
	int IIncStaffingPark.RideCount => _level.Placed().Count( item =>
		item.Object.Category.Equals( "rides", System.StringComparison.OrdinalIgnoreCase ) && !item.Root.IsQueuedForDeletion() );

	// 005b2db0. Count employees on the map, excluding unhired agency candidates.
	int IIncStaffingPark.EmployeeCount( NativeStaffJob job ) => Employees.Count( staff => staff.Job == job );

	bool IIncMechanicAdvicePark.MechanicAdviceReady => _level.MechanicAdviceReady;
	int? IIncMechanicAdvicePark.DaysSinceHire => _level.DaysSinceStaffHire;
	bool IIncMechanicAdvicePark.HasMechanicCandidate => _level.Staff?.Pool.Slots.Any(
		slot => slot.Active && slot.Candidate.Role == SimulationStaffRole.Mechanic ) == true;

	// 005e3950 tests state 1 (repairable breakdown), excluding condemned rides.
	IEnumerable<AdvisorRideCondition> IIncMechanicAdvicePark.RideConditions
	{
		get
		{
			foreach ( var item in _level.Placed() )
				if ( item.Object.Category.Equals( "rides", System.StringComparison.OrdinalIgnoreCase ) &&
					!item.Root.IsQueuedForDeletion() )
					yield return new( RideAt( item.Root )?.Condition, _level.GetRideStatus( item.Root ) == RideStatus.BrokenDown );
		}
	}

	bool IIncManagementPark.HasHandymanCandidate => _level.Staff?.Pool.Slots.Any(
		slot => slot.Active && slot.Candidate.Role == SimulationStaffRole.Handyman ) == true;

	// 005b2db0(5). A gardener is a separate job even though the pool shares some tuning.
	int IIncManagementPark.Handymen => Employees.Count( staff => staff.Job == NativeStaffJob.Handyman );

	// 005b80d0. Same truncated percentage and denominator as the hygiene award.
	int IIncManagementPark.LitterPercent => LitterCount == 0 ? 0
		: 100 - ParkAwardRules.Measure( SurveyTiles( null, out _ ), 0 ).Hygiene;

	// 005b0520(0) sums the 4x4 blocks. 005b1770 calls 0067f5b0/5d0/600/620/640/6b0.
	int IIncManagementPark.DevelopedCells => SurveyTiles( null, out _ ).Count(
		cell => cell.Type is 1 or 3 or 4 or 9 or 10 );

	int IIncManagementPark.Balance => _finance.Balance;
	int IIncManagementPark.BoughtLoans => _finance.Account.CountBoughtLoans();
}
