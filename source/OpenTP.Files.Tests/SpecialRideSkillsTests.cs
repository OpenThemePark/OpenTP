namespace OpenTP.Files.Tests;

public sealed class SpecialRideSkillsTests
{
	[Fact]
	public void LogMillUsesLastObjectAssignmentsBeforeDefaults()
	{
		const string obj = "SkillSet[13].Num 1\nSkillSet[4].Num 2\nSkillSet[13].Num 1\nSkillSet[4].Num 1 # logmill.sam\n";
		var merged = new SettingsFile( new MemoryStream( System.Text.Encoding.ASCII.GetBytes( obj + "SkillSet[4].Num 0\n" ) ) );
		var skills = SpecialRideSkills.Read( obj, merged );
		Assert.Equal( 14, skills.Length );
		Assert.Equal( 1, skills[4] );
		Assert.Equal( 1, skills[13] );
		Assert.Equal( 2, skills.Sum() );
		Assert.Equal( "2", merged["SkillSet[4].Num"] );
	}

	[Fact]
	public void ExplicitZeroOverridesEarlierValueAndUnspecifiedSlotsInheritDefaults()
	{
		const string obj = "SkillSet[0].Num 2\nskillset[0].num 0\n";
		var merged = new SettingsFile( new MemoryStream( System.Text.Encoding.ASCII.GetBytes( obj + "SkillSet[1].Num 3\n" ) ) );
		var skills = SpecialRideSkills.Read( obj, merged );
		Assert.Equal( 0, skills[0] );
		Assert.Equal( 3, skills[1] );
	}
}
