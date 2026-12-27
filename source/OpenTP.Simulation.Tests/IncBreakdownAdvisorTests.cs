using OpenTP.Simulation.Advisor;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class IncBreakdownAdvisorTests
{
	private sealed class Park : IIncAdvisorPark
	{
		public bool Closed => false;
		public bool HasRideOrSideshow => true;
		public int WaitingAtGate => 0;
		public int CountOnFootAbove( bool thirst, byte threshold ) => 0;
	}

	private sealed class Variables : Dictionary<string, int>, INativeRideScript
	{
		public int Get( string name ) => this.GetValueOrDefault( name );
		public void Set( string name, int value ) => this[name] = value;
	}

	private static readonly RideWear Wear = new( 6, 100, 60, 8, 5, 5, false ) { Imminent = 10 };
	private readonly IncParkAdvisor _advisor = new( new IncAdvisorSettings(
		10, true, new( 120, 300, 600, 1800, 0, 0 ), 20, 20, 20, 99, 80, 1, 80, 1 )
		{ Breakdowns = new( 100, 105, 107, new( 0, 0, 0, 0, 0, 0 ) ) }, new Park() );

	[Theory]
	[InlineData( 10.0f, 4f, false )]
	[InlineData( 9.99f, 0.9f, false )] // original adds to the byte, not the float
	[InlineData( 9.99f, 1f, true )]
	[InlineData( 6f, 4f, true )]
	[InlineData( 7f, 2.9999998f, false )] // x87 addition must not round up to float 10
	public void ImminentUsesBothStrictAndInclusiveComparisons( float condition, float worn, bool expected )
		=> Assert.Equal( expected, Wear.WarnAdvisor( condition, worn ) );

	[Fact]
	public void BellowsWarnsOnceBeforeTheScriptIsAskedToBreakDown()
	{
		var script = new Variables { ["VAR_ONRIDE"] = 5 };
		var tile = new NativeCell( 1, 1 );
		var ride = new NativeRide( 1, new RideSettings( 1100, 0, 0, true, 0, 0, 0, 0, Wear: Wear ),
			new NativeRideQueue( [tile], tile, tile ), script ) { Open = true };
		var warnings = new List<uint>();
		for ( uint turn = 1; turn <= 23 * 64; turn++ )
		{
			ride.Age( turn, 60, out bool imminent );
			if ( !imminent ) continue;
			Assert.Equal( 0, script.Get( "VAR_WORN" ) );
			Assert.Equal( 0, script.Get( "VAR_BREAKSTAT" ) );
			warnings.Add( turn );
		}
		Assert.Equal( [21u * 64], warnings );
		Assert.Equal( 1, script.Get( "VAR_BREAKSTAT" ) );
	}

	[Fact]
	public void MessageSevenUsesTheMechanicListAndTheActualDescriptor()
	{
		var spoken = new List<int>();
		uint turn = 100;
		void Break( params AdvisorMechanic[] staff )
		{
			_advisor.ReportBreakdown( turn, 1, 1100, staff );
			_advisor.Advance( turn, turn * 248, true, false, speech => { spoken.Add( speech ); return 2000; } );
			turn += 20;
		}
		Break( new AdvisorMechanic( 0, false ) );
		Break( new AdvisorMechanic( 1, false ) );
		Assert.Empty( spoken );
		Assert.Equal( 0x00408ec7u, AdvisorResponseDescriptorCatalog.Find( 67 )!.Value.ScoreFunctionAddress );
		Break();
		Break( new AdvisorMechanic( 2, false ) );
		Break( new AdvisorMechanic( 0, true ) );
		Break( new AdvisorMechanic( 2, false ), new AdvisorMechanic( 0, false ) );
		Break();
		Break();
		Break();
		Assert.Equal( [196, 199, 200, 197, 198, 196], spoken );
	}

	[Fact]
	public void BreakdownOutranksWearWhileBothWaitForTheDirector()
	{
		var spoken = new List<int>();
		int? Play( int speech ) { spoken.Add( speech ); return 2000; }
		_advisor.WarnOfWear( 600, 1, 1100 );
		_advisor.Advance( 600, 148800, true, true, Play );
		_advisor.ReportBreakdown( 601, 2, 1102, [] );
		_advisor.Advance( 601, 149048, true, false, Play );
		_advisor.Advance( 614, 152272, true, false, Play );
		_advisor.WarnOfWear( 650, 2, 1102 );
		_advisor.Advance( 650, 161200, true, false, Play );
		Assert.Equal( [196, 191], spoken );
	}
}
