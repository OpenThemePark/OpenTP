using System.Text.Json;
using OpenTP.Simulation.Research;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WorldConstructionTicketTests
{
	private static readonly WorldTicketTargets Targets = new( 100, 200, 75, 150, 15000 );

	// tp.exe 004ca6b0. Each input is an Info.Id in the supplied park WADs, with
	// WhichUIType, the original GoldenTicketCost and Research.Category.
	[Theory]
	[InlineData( "jungle", 70, 59, 3 )]
	[InlineData( "hallow", 70, 59, 3 )]
	[InlineData( "fantasy", 66, 55, 2 )]
	[InlineData( "space", 68, 56, 3 )]
	public void Every_live_definition_counts_once( string island, int total, int required, int attachments )
	{
		using var file = JsonDocument.Parse( File.ReadAllText( Path.Combine(
			AppContext.BaseDirectory, "Fixtures", "world-construction.json" ) ) );
		var rows = file.RootElement.GetProperty( island ).EnumerateArray().ToArray();
		var inventory = rows.Select( r => (Id: r[0].GetInt32(), Ui: r[1].GetInt32(), Price: r[2].GetInt32()) ).ToArray();
		Assert.Equal( total, inventory.Length );
		var placed = inventory.Where( d => d.Ui != 4 && d.Price == 0 ).Select( d => d.Id ).ToHashSet();
		Assert.Equal( required, placed.Count );
		Assert.Equal( attachments, rows.Count( r => r[3].GetInt32() == 4 && placed.Contains( r[0].GetInt32() ) ) );

		int Flags( uint turn, int pending, IEnumerable<int> ids ) =>
			Targets.Earned( turn, 0, 0, 0, 0, research: WorldResearchSurvey.Measure( pending, inventory, ids ) );

		Assert.Equal( 0, Flags( 99, 0, placed ) );
		Assert.Equal( 0, Flags( 100, 1, placed ) );
		Assert.Equal( 8, Flags( 100, 0, placed ) );
		Assert.Equal( 0, Flags( 101, 0, placed ) );
		foreach ( var d in inventory )
		{
			var copies = placed.Append( d.Id ).ToList();
			copies.Remove( d.Id );
			Assert.Equal( 8, Flags( 100, 0, copies ) );
			var removed = copies.Remove( d.Id );
			Assert.Equal( removed ? 0 : 8, Flags( 100, 0, copies ) );
		}
		var wallet = new WorldTicketBook().Award( island, Flags( 100, 0, placed ) );
		Assert.Equal( 1, wallet.Total() );
		Assert.Same( wallet, wallet.Award( island, Flags( 200, 0, placed ) ) );
		Assert.Same( wallet, wallet.Award( island, Flags( 300, 0, [] ) ) );
	}

	[Fact]
	public void Pending_means_all_projects_including_paused_locked_and_next_tiers()
	{
		var lab = new ResearchLab();
		var settings = new WorldResearchSettings( 2, 35, [4,5,6,8,12], [2,3,4,5,6], 85,
			[100,15,30,15,10], [0,0,80,85,85] );
		bool revealed = false;
		lab.ConfigureWorld( settings, [new( 7, 0, 1, 1, 1, 1 ), new( 8, 0, 1, 3 ), new( 9, 0, 0, 0, 1 )],
			id => id != 9 || revealed );
		var board = lab.World!;
		Assert.Equal( 3, board.PendingCount );
		board.Tick( 20, 2 );
		Assert.True( lab.IsDone( 7 ) );
		Assert.Equal( 3, board.PendingCount ); // Newly available 7.1 replaces base 7.
		for ( uint turn = 40; turn <= 200; turn += 20 ) board.Tick( turn, 2 );
		Assert.Equal( 2, lab.AvailableLevel( 7, 1, 1, 1 ) );
		Assert.Null( board.Current( 4 ) );
		Assert.Equal( 1, board.PendingCount );
		revealed = true;
		board.Tick( 220, 2 );
		Assert.Equal( 0, board.PendingCount );
	}

	[Fact]
	public void Absent_inventory_cannot_win_and_only_hidden_type_four_is_exempt()
	{
		Assert.Null( WorldResearchSurvey.Measure( 0, [], [] ) );
		Assert.True( WorldResearchSurvey.Measure( 0, [(1, 4, 0), (2, 0, 1)], [] )!.Complete );
		Assert.False( WorldResearchSurvey.Measure( 0, [(1, 5, 0)], [] )!.Complete );
		Assert.False( WorldResearchSurvey.Measure( 0, [(1, 0, 0), (2, 0, 0)], [1,1] )!.Complete );
	}
}
