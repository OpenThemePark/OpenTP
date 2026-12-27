using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

// tools/native_inc_staff_condition.py executes the Inc code with these inputs.
public sealed class StaffConditionTests
{
	private static readonly StaffCandidateTuning Inc = StaffCandidateTuning.OriginalStandard;

	[Fact]
	public void OnlyARealHireInitialisesBothReadings()
	{
		var stated = StaffCondition.Hire( Inc )!;
		Assert.Equal( (100f, 100f), (stated.Happiness, stated.Energy) );
		Assert.Null( StaffCondition.Hire( Inc with { Motivation = null } ) );
		Assert.Null( StaffCondition.Restore( Inc, null, null ) );
		Assert.Throws<InvalidDataException>( () => StaffCondition.Restore( Inc, 25f, null ) );
		Assert.Throws<InvalidDataException>( () => StaffCondition.Restore( Inc, float.NaN, 0f ) );
		var save = new ParkSnapshot { Level = "science" };
		save.Staff.Add( new() { Role = "Entertainer" } );
		var old = ParkSnapshot.FromJson( save.ToJson() ).Staff.Single();
		Assert.Null( old.Happiness );
		Assert.Null( old.Energy );
		save.Staff[0].Happiness = 60;
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( save.ToJson() ) );
		save.Staff[0].Energy = 101;
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( save.ToJson() ) );
	}

	[Theory]
	[InlineData( SimulationStaffRole.Mechanic, 130 )]
	[InlineData( SimulationStaffRole.Handyman, 50 )]
	[InlineData( SimulationStaffRole.Entertainer, 50 )]
	[InlineData( SimulationStaffRole.Guard, 90 )]
	[InlineData( SimulationStaffRole.Researcher, 150 )]
	[InlineData( SimulationStaffRole.Gardener, 50 )]
	public void SalaryAndHappinessUseDistinctIncrements( SimulationStaffRole role, int target )
	{
		var employee = new StaffMotivation { Condition = StaffCondition.Restore( Inc, 81.25f, 55f ) };
		employee.Restore( 73.75f );
		employee.ApplySalary( Inc, role, 0, 50000, target - 1 );
		Assert.Equal( (72.5f, 56.75f, 55f), (employee.Condition!.Happiness, employee.Value, employee.Condition.Energy) );
		employee.ApplySalary( Inc, role, 0, 50000, target );
		Assert.Equal( (86.5f, 70.75f, 55f), (employee.Condition.Happiness, employee.Value, employee.Condition.Energy) );
	}

	[Theory]
	[InlineData( 0, 39.26530838012695f, 35.671531677246094f )]
	[InlineData( 1, 39.44852066040039f, 35.7098503112793f )]
	[InlineData( 2, 39.63172912597656f, 35.748172760009766f )]
	[InlineData( 3, 39.99814987182617f, 35.82481384277344f )]
	public void RestUsesTheSeparateAgencyRates( int tier, float happiness, float energy )
	{
		var employee = new StaffMotivation { Condition = StaffCondition.Restore( Inc, 37.25f, 35.25f ) };
		employee.Restore( 9.5f );
		employee.RecoverAtRest( Inc, tier, 18321 );
		Assert.Equal( (happiness, energy), (employee.Condition!.Happiness, employee.Condition.Energy) );
		employee.RecoverAtRest( Inc, tier, 50000 );
		Assert.Equal( (happiness + 3f, energy + .75f), (employee.Condition.Happiness, employee.Condition.Energy) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void ExertionDoesNotRoundLiveValuesToSavedBytes( bool research )
	{
		var condition = StaffCondition.Hire( Inc )!;
		for ( int i = 0; i < 1200; i++ ) condition.Exert( 18321, research );
		Assert.Equal( (50.9918212890625f, 1.9842098951339722f), (condition.Happiness, condition.Energy) );
		Assert.Equal( ((byte)50, (byte)1), (condition.HappinessPercent, condition.EnergyPercent) );
		var saved = new SavedStaff { Role = "Researcher", Happiness = condition.HappinessPercent,
			Energy = condition.EnergyPercent, Motivation = 70 };
		var park = new ParkSnapshot { Level = "science", Staff = [saved] };
		var after = ParkSnapshot.FromJson( park.ToJson() ).Staff.Single();
		Assert.Equal( (50f, 70f, 1f), (after.Happiness!.Value, after.Motivation!.Value, after.Energy!.Value) );
		Assert.True( condition.Happiness > 50 );
		park.Level = "jungle";
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( park.ToJson() ) );
	}
}
