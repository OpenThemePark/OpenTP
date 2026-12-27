using System.Text.Json;
using OpenTP.Simulation.Research;
using OpenTP.Simulation.Staff;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldResearchTests
{
	private static readonly WorldResearchSettings Jungle = new( 2, 35, [4,5,6,8,12], [2,3,4,5,6],
		85, [100,15,30,15,10], [0,0,80,85,85] );

	[Theory]
	[InlineData( 0, 1, 175 )]
	[InlineData( 1, 2, 210 )]
	[InlineData( 2, 3, 280 )]
	[InlineData( 5, 3, 280 )]
	public void Jungle_researcher_grade_and_wage( int roll, int grade, int wage )
	{
		var settings = StaffCandidateTuning.OriginalStandard with { WorldResearch = Jungle };
		var random = new StaffInitRandomValues( 0, 0, (uint)roll, 49 );
		var generator = new StaffCandidateGenerator( settings );
		var scientist = generator.Generate( SimulationStaffRole.Researcher, 0, 1, random );
		Assert.Equal( grade, scientist.WorldGrade );
		Assert.Equal( wage, scientist.MonthlyWage );
		Assert.Equal( 169, scientist.Timeout );
		Assert.Null( generator.Generate( SimulationStaffRole.Mechanic, 0, 1, random ).WorldGrade );
		Assert.Null( new StaffCandidateGenerator( StaffCandidateTuning.OriginalStandard )
			.Generate( SimulationStaffRole.Researcher, 0, 1, random ).WorldGrade );
	}

	[Theory]
	[InlineData( 0, 1, 150 )]
	[InlineData( 1, 2, 180 )]
	[InlineData( 2, 3, 240 )]
	public void Jungle_mechanic_uses_the_independent_grade_table( int roll, int grade, int wage )
	{
		var settings = StaffCandidateTuning.OriginalStandard with
		{
			WorldResearch = Jungle,
			WorldMechanics = new( 2, 30, Jungle.BaseWages, [80,60,40,30,20] ),
		};
		var random = new StaffInitRandomValues( 0, 0, (uint)roll, 49 );
		var generator = new StaffCandidateGenerator( settings );
		var mechanic = generator.Generate( SimulationStaffRole.Mechanic, 0, 1, random );
		Assert.Equal( grade, mechanic.WorldGrade );
		Assert.Equal( wage, mechanic.MonthlyWage );
		Assert.Equal( 169, mechanic.Timeout );
		Assert.Equal( 6, mechanic.SpriteId );
		Assert.Equal( Jungle.Wage( grade ), generator.Generate( SimulationStaffRole.Researcher, 0, 1, random ).MonthlyWage );
	}

	// tp.exe 00502960 -> 00503430 -> 00504630, f32 bits from the native oracle.
	[Theory]
	[InlineData( 0, 1065353216, 1041865113, 1050253721, 1041865113, 1036831948 )]
	[InlineData( 1, 1069547520, 1046898278, 1055286886, 1046898278, 1041865113 )]
	[InlineData( 2, 1073741824, 1050253721, 1058642329, 1050253721, 1045220556 )]
	[InlineData( 3, 1075838976, 1052770304, 1061158912, 1052770304, 1048576000 )]
	[InlineData( 4, 1077936128, 1055286886, 1063675494, 1055286886, 1050253721 )]
	public void Native_five_category_effort( int grade, params int[] expected )
	{
		for ( int i = 0; i < 5; i++ )
		{
			float gain = WorldResearchSettings.Gain( Jungle.Effort[i], Jungle.Effort.Sum(), 85, Jungle.Abilities[grade] );
			Assert.Equal( expected[i], BitConverter.SingleToInt32Bits( gain ) );
		}
	}

	[Theory]
	[InlineData( 0, 6480 )]
	[InlineData( 1, 4320 )]
	[InlineData( 2, 3240 )]
	[InlineData( 3, 2600 )]
	[InlineData( 4, 2160 )]
	public void Sun_God_finishes_on_the_native_turn_across_a_reload( int grade, int lastTurn )
	{
		var lab = new ResearchLab { WorkRate = Jungle.StartingWorkLoad };
		Assert.True( lab.Start( 1106, 550 ) );
		for ( uint turn = 1; turn <= lastTurn; ++turn )
		{
			Assert.False( lab.IsDone( 1106 ) );
			float before = lab.Project( 0 )!.Progress;
			lab.TickWorld( turn, grade, Jungle, _ => 0 );
			if ( turn % 20 != 0 ) Assert.Equal( before, lab.Project( 0 )!.Progress );
			if ( turn == 1010 )
			{
				string json = JsonSerializer.Serialize( lab.Capture() );
				lab = new ResearchLab();
				lab.Restore( JsonSerializer.Deserialize<ResearchLab.Snapshot>( json )! );
			}
		}
		Assert.True( lab.IsDone( 1106 ) );
		Assert.Null( lab.Project( 0 ) );
		Assert.Equal( 0, lab.Paid );
	}

	[Fact]
	public void Active_projects_share_effort_and_renormalize_after_completion()
	{
		var lab = new ResearchLab { WorkRate = 85 };
		Assert.True( lab.Start( 1106, 2 ) );
		Assert.True( lab.Start( 1212, 450 ) );
		lab.TickWorld( 20, 2, Jungle, id => id == 1106 ? 0 : 1 );
		Assert.True( lab.IsDone( 1106 ) );
		float first = WorldResearchSettings.Gain( 15, 115, 85, 4 );
		Assert.Equal( first, lab.Project( 1 )!.Progress );
		lab.TickWorld( 40, 2, Jungle, _ => 1 );
		Assert.Equal( first + WorldResearchSettings.Gain( 15, 15, 85, 4 ), lab.Project( 1 )!.Progress );
	}

	[Fact]
	public void Tech_groups_and_worker_state_gate()
	{
		Assert.Equal( 2, Jungle.AvailableGroup( [(1,false), (2,false), (3,false)] ) );
		Assert.Equal( 3, Jungle.AvailableGroup( [(1,true), (1,true), (1,true), (2,true), (2,false), (3,false)] ) );
		Assert.Equal( 2, Jungle.AvailableGroup( [(1,true), (1,true), (1,true), (2,false), (3,false)] ) );
		for ( int state = 0; state < 16; ++state )
		{
			Assert.False( WorldResearchSettings.Contributes( 19, state ) );
			Assert.Equal( state is 0 or 1 or 6 or >= 8, WorldResearchSettings.Contributes( 20, state ) );
		}
	}
}
