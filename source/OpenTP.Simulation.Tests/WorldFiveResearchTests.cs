using System.Text.Json;
using OpenTP.Simulation.Research;
using Xunit;
using Definition = OpenTP.Simulation.Research.WorldResearchBoard.Definition;

namespace OpenTP.Simulation.Tests;

public sealed class WorldFiveResearchTests
{
	private static readonly WorldResearchSettings Standard = new( 2, 35, [4,5,6,8,12], [2,3,4,5,6],
		85, [100,15,30,15,10], [0,0,80,85,85] );

	private static readonly Definition[] Jungle = [
		new( 1100, 0, 0, 0, 250, 300 ), new( 1101, 0, 0, 0, 200, 200 ),
		new( 1102, 0, 0, 0, 150, 150 ), new( 1104, 0, 0, 0, 150, 150 ),
		new( 1106, 0, 1, 550, 500, 500 ), new( 1108, 0, 2, 500, 250, 200 ),
		new( 1112, 0, 0, 0, 250, 250 ), new( 1140, 0, 3, 700, 500, 500 ),
		new( 1150, 0, 1, 600, 500, 750 ), new( 1170, 0, 0, 0, 150, 150 ),
		new( 1212, 1, 1, 450 ), new( 1304, 2, 1, 700 ), new( 1400, 3, 1, 350 ),
		new( 1500, 4, 0, 1000, ParentId: 1150 ) ];

	private static ResearchLab New( Definition[]? data = null, Func<int, bool>? revealed = null )
	{
		var lab = new ResearchLab();
		lab.ConfigureWorld( Standard, data ?? Jungle, revealed ?? (id => id is not (1112 or 1170)) );
		return lab;
	}

	private static ResearchLab.Snapshot RoundTrip( ResearchLab lab ) =>
		JsonSerializer.Deserialize<ResearchLab.Snapshot>( JsonSerializer.Serialize( lab.Capture() ) )!;

	[Fact]
	public void Jungle_selects_five_projects_and_splits_the_native_pulse()
	{
		var lab = New();
		var board = lab.World!;
		board.Tick( 19, 2 );
		Assert.Equal( 0, board.Current( 4 )!.Progress );
		board.Tick( 20, 2 );
		int[] ids = [1106, 1212, 1304, 1400, 1100];
		int[] expected = [1073741824, 1050253721, 1058642329, 1050253721, 1045220556];
		for ( int i = 0; i < 5; ++i )
		{
			var p = lab.Project( i )!;
			Assert.Equal( ids[i], p.ObjectId );
			Assert.Equal( i == 4 ? 1 : 0, p.Level );
			Assert.Equal( expected[i], BitConverter.SingleToInt32Bits( p.Progress ) );
		}
		Assert.Equal( 0, lab.Paid );
	}

	[Fact]
	public void Changing_project_retains_work_and_parked_progress_survives_reload()
	{
		var lab = New();
		var board = lab.World!;
		board.Tick( 20, 2 );
		board.Move( 0, 1 );
		Assert.Equal( 1108, lab.Project( 0 )!.ObjectId );
		board.Move( 0, 1 );
		Assert.Equal( 1150, lab.Project( 0 )!.ObjectId ); // 1140 is still locked.
		board.SetEffort( 0, 0 );
		board.SetEffort( 1, 300 );
		board.Tick( 40, 2 );
		Assert.Equal( 0, lab.Project( 0 )!.Progress );
		var restored = New();
		restored.Restore( RoundTrip( lab ) );
		Assert.Equal( JsonSerializer.Serialize( lab.Capture() ), JsonSerializer.Serialize( restored.Capture() ) );
		Assert.Equal( 100, restored.World!.Effort( 1 ) );
		restored.World.Move( 0, 1 );
		Assert.Equal( 1106, restored.Project( 0 )!.ObjectId );
		Assert.Equal( 2f, restored.Project( 0 )!.Progress );
		restored.World.Move( 0, -1 );
		Assert.Equal( 1150, restored.Project( 0 )!.ObjectId );
	}

	[Fact]
	public void Ticket_and_unfinished_parent_gate_upgrades()
	{
		bool revealed = false;
		var lab = New( revealed: id => id is not (1112 or 1170) || revealed );
		var board = lab.World!;
		foreach ( int id in new[] {1101, 1102, 1104, 1100} )
		{
			board.Move( 4, 1 );
			Assert.Equal( id, lab.Project( 4 )!.ObjectId );
		}
		revealed = true;
		board.Move( 4, -1 );
		Assert.Equal( 1170, lab.Project( 4 )!.ObjectId );
		board.Move( 4, -1 );
		Assert.Equal( 1112, lab.Project( 4 )!.ObjectId );
	}

	[Fact]
	public void Completion_adds_the_next_tier_and_preserves_its_order_across_a_reload()
	{
		Definition[] data = [new( 1150, 0, 1, 3, 3, 3 ), new( 1500, 4, 0, 3, ParentId: 1150 )];
		var lab = New( data );
		Assert.Null( lab.Project( 4 ) );
		lab.World!.Tick( 20, 2 );
		Assert.True( lab.IsDone( 1150 ) );
		Assert.Null( lab.Project( 0 ) );
		lab.World.Tick( 40, 2 );
		Assert.True( lab.IsDone( 1500 ) );
		Assert.Equal( 1, lab.Project( 4 )!.Level );
		lab.World.Tick( 60, 2 );
		Assert.Equal( 1, lab.AvailableLevel( 1150, 3, 3, 3 ) );
		Assert.Equal( 2, lab.Project( 4 )!.Level );
		var restored = New( data );
		restored.Restore( RoundTrip( lab ) );
		restored.World!.Tick( 80, 2 );
		Assert.Equal( 2, restored.AvailableLevel( 1150, 3, 3, 3 ) );
		Assert.Null( restored.Project( 4 ) );
		Assert.Equal( 0, restored.Paid );
	}

	[Fact]
	public void Zero_effort_and_free_first_tier()
	{
		var lab = New( [new( 7, 0, 0, 0, 0, 10 )] );
		Assert.Equal( 2, lab.Project( 4 )!.Level );
		lab.World!.SetEffort( 4, 0 );
		lab.World.Tick( 20, 2 );
		Assert.Equal( 0, lab.Project( 4 )!.Progress );
		lab.World.SetEffort( 4, 1 );
		lab.World.Tick( 40, 2 );
		Assert.Equal( WorldResearchSettings.Gain( 1, 1, 85, 4 ), lab.Project( 4 )!.Progress );
	}

	[Fact]
	public void Legacy_slots_restore_by_category_and_Inc_json_stays_unchanged()
	{
		var old = new ResearchLab();
		Assert.True( old.Start( 1304, 700 ) );
		Assert.True( old.Start( 1108, 500 ) );
		old.TickWorld( 20, 2, Standard, id => id == 1304 ? 2 : 0 );
		string raw = JsonSerializer.Serialize( old.Capture() );
		Assert.DoesNotContain( "World", raw );
		var inc = new ResearchLab();
		inc.Restore( RoundTrip( old ) );
		Assert.Equal( raw, JsonSerializer.Serialize( inc.Capture() ) );
		var world = New();
		world.Restore( RoundTrip( old ) );
		Assert.Equal( old.Project( 1 )!.Progress, world.Project( 0 )!.Progress );
		Assert.Equal( old.Project( 0 )!.Progress, world.Project( 2 )!.Progress );
		Assert.All( world.Capture().Teams, Assert.Null );
		Assert.Throws<InvalidDataException>( () => inc.Restore( RoundTrip( world ) ) );
	}

	[Fact]
	public void Reject_malformed_selectors_and_incompatible_projects()
	{
		var s = New().Capture();
		var w = s.World!;
		Assert.Throws<InvalidDataException>( () => ResearchLab.Validate( s with { World = w with { Effort = [0] } } ) );
		Assert.Throws<InvalidDataException>( () => ResearchLab.Validate( s with { World = w with { Selected = [0,0,0,0,0] } } ) );
		w.Pending[0] = w.Pending[0] with { Goal = 99 };
		Assert.Throws<InvalidDataException>( () => New().Restore( s ) );
	}
}
