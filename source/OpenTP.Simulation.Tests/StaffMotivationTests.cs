using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class StaffMotivationTests
{
	private static readonly StaffCandidateTuning Inc = StaffCandidateTuning.OriginalStandard;

	// Inc x86 0062cda0..0062d016, type 4, experience 50000.
	[Theory]
	[InlineData( 0, 130, 83f, 64.25f )]
	[InlineData( 1, 140, 80f, 66.25f )]
	[InlineData( 2, 150, 78f, 68.25f )]
	[InlineData( 3, 170, 75f, 70.25f )]
	public void SalaryOneBelowTargetLosesAndExactTargetGains( int tier, int target, float lost, float gained )
	{
		var morale = new StaffMotivation();
		Assert.Equal( 100f, morale.Value );
		morale.ApplyMechanicSalary( Inc, tier, 50000, target - 1 );
		Assert.Equal( lost, morale.Value );
		morale.Restore( 50.25f );
		morale.ApplyMechanicSalary( Inc, tier, 50000, target );
		Assert.Equal( gained, morale.Value );
		morale.Restore( 98f );
		morale.ApplyMechanicSalary( Inc, tier, 50000, target + 1 );
		Assert.Equal( 100f, morale.Value );
		morale.Restore( 5f );
		morale.ApplyMechanicSalary( Inc, tier, 50000, target - 1 );
		Assert.Equal( 0f, morale.Value );
	}

	[Fact]
	public void Q14RoundingAndFlatAgencyAmountDifferFromTheHiringPercentage()
	{
		var morale = new StaffMotivation();
		// 0062ce35 produces 99 before rounding to 80. The hiring offer was 80 + 8.
		morale.ApplyMechanicSalary( Inc, 0, 40000, 88 );
		Assert.Equal( 83f, morale.Value );
		morale.ApplyMechanicSalary( Inc, 0, 40000, 90 );
		Assert.Equal( 97f, morale.Value );
	}

	// Inc x86 0062a1c0 with energy at zero, no exit from state 3.
	[Theory]
	[InlineData( 0, 39.26530838012695f )]
	[InlineData( 1, 39.44852066040039f )]
	[InlineData( 2, 39.63172912597656f )]
	[InlineData( 3, 39.99814987182617f )]
	public void RestUsesHappinessRateAndCapsTheIncrement( int tier, float expected )
	{
		var morale = new StaffMotivation();
		morale.Restore( 37.25f );
		morale.RecoverAtRest( Inc, tier, 0 );
		Assert.Equal( 37.25f, morale.Value );
		morale.RecoverAtRest( Inc, tier, 18321 );
		Assert.Equal( expected, morale.Value );
		morale.Restore( 37.25f );
		morale.RecoverAtRest( Inc, tier, 100000 );
		Assert.Equal( 40.25f, morale.Value );
	}

	[Fact]
	public void CompatibilityPoolHasNoIncSalaryOrRestEffects()
	{
		var world = Inc with { Motivation = null };
		var morale = new StaffMotivation();
		morale.Restore( 72f );
		morale.ApplyMechanicSalary( world, 0, 50000, 1 );
		morale.RecoverAtRest( world, 0, 50000 );
		Assert.Equal( 72f, morale.Value );
	}

	[Fact]
	public void SavingTruncatesOnlyTheStoredFloatAndLegacySavesRetainTheHiringValue()
	{
		var morale = new StaffMotivation();
		morale.Restore( 49.875f );
		var park = new ParkSnapshot { Level = "science" };
		park.Staff.Add( new SavedStaff { Role = "Mechanic", Motivation = morale.Capture() } );
		park.Staff.Add( new SavedStaff { Role = "Mechanic" } );
		var loaded = ParkSnapshot.FromJson( park.ToJson() );
		Assert.Equal( 49.875f, morale.Value );
		Assert.Equal( 49f, loaded.Staff[0].Motivation );
		Assert.Null( loaded.Staff[1].Motivation );
		Assert.Throws<InvalidDataException>( () => morale.Restore( float.NaN ) );
		park.Staff[0].Motivation = 101;
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( park.ToJson() ) );
	}
}
