using System.Text.Json;
using OpenTP.Simulation.Advisor;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class IncAdvisorHistoryTests : IIncAdvisorPark
{
	private static readonly IncAdvisorSettings Settings = new( 10, true, new( 120, 300, 600, 1800, 0, 0 ),
		20, 20, 20, 99, 80, 1, 80, 1 );
	public bool Closed { get; set; } = true;
	public bool HasRideOrSideshow => true;
	public int WaitingAtGate { get; set; }
	public int CountOnFootAbove( bool thirst, byte threshold ) => 0;
	private readonly List<int> _spoken = [];

	private int? Play( int speech )
	{
		_spoken.Add( speech );
		return 4000;
	}

	private static IncParkAdvisor.Snapshot Save( IncParkAdvisor advisor, uint milliseconds )
	{
		string json = JsonSerializer.Serialize( advisor.Capture( milliseconds ) );
		return Assert.IsType<IncParkAdvisor.Snapshot>( JsonSerializer.Deserialize<IncParkAdvisor.Snapshot>( json ) );
	}

	[Fact]
	public void LegacyShapeUntilARealPresentationStarts()
	{
		var advisor = new IncParkAdvisor( Settings, this );
		Assert.Null( advisor.Capture( 0 ) );
		Closed = false;
		advisor.Advance( 10, 1000, true, false, _ => null );
		Closed = true;
		advisor.Advance( 11, 1248, true, true, Play );
		Assert.Null( advisor.Capture( 1248 ) );
		Assert.Empty( _spoken );
	}

	[Fact]
	public void ShiftedTurnThresholdsAndIndependentVariantsSurviveTwoReloads()
	{
		var advisor = new IncParkAdvisor( Settings, this );
		void Command( bool closed, uint turn )
		{
			Closed = closed;
			advisor.Advance( turn, turn * 248, true, false, Play );
		}
		void Reload( uint turn )
		{
			var state = Save( advisor, turn * 248 );
			advisor = new IncParkAdvisor( Settings, this );
			advisor.Restore( state, turn * 248 );
			Assert.Equal( JsonSerializer.Serialize( state ), JsonSerializer.Serialize( advisor.Capture( turn * 248 ) ) );
		}
		Command( false, 23 ); // 23 >> 2 = 5
		Command( true, 80 );
		Reload( 82 );
		Command( false, 1219 ); // 304 - 5 < 300
		Command( true, 1220 );  // 305 - 20 < 300
		Assert.Equal( [342, 344], _spoken );
		Command( false, 1221 );
		Command( true, 1280 );
		Reload( 1302 );
		Command( false, 3620 ); // 905 - 305 = 600
		Assert.Equal( [342, 344, 343, 345, 342], _spoken );
	}

	[Fact]
	public void RestoringDuringSpeechKeepsOnlyTheRemainingDelayAndDiscardsPendingEvents()
	{
		var advisor = new IncParkAdvisor( Settings, this );
		Closed = false;
		advisor.Advance( 10, 1000, true, false, Play );
		Closed = true;
		advisor.Advance( 11, 1248, true, true, Play );
		var state = Save( advisor, 2000 );
		Assert.Equal( 4000u, state.RemainingMilliseconds );
		Assert.Single( state.Presented );
		advisor.Restore( state, 7000 );
		advisor.Advance( 12, 11000, true, false, Play );
		Assert.Equal( [342], _spoken ); // no pending close message
		advisor = new IncParkAdvisor( Settings, this );
		Closed = false; // bind the gate after restoring its script
		advisor.Restore( state, 7000 );
		advisor.Advance( 1210, 7000, true, false, Play );
		Closed = true;
		advisor.Advance( 1211, 10999, true, false, Play );
		Assert.Single( _spoken );
		advisor.Advance( 1212, 11000, true, false, Play );
		Assert.Equal( [342, 344], _spoken );
		Assert.Equal( 0u, Save( advisor, 16000 ).RemainingMilliseconds );
	}

	[Fact]
	public void WaitingAtGateKeepsTheScanPhaseAndSkipsFourRepeatedScans()
	{
		WaitingAtGate = 1;
		var advisor = new IncParkAdvisor( Settings, this );
		for ( uint i = 100; i <= 157; i++ ) advisor.Advance( i, i * 248, true, false, Play );
		var state = Save( advisor, 157 * 248 );
		Assert.Equal( 101u, Assert.Single( state.Presented ).Turn );
		advisor = new IncParkAdvisor( Settings, this );
		advisor.Restore( state, 157 * 248 );
		for ( uint i = 158; i < 101 + 5 * 290; i++ ) advisor.Advance( i, i * 248, true, false, Play );
		Assert.Equal( [1], _spoken );
		advisor.Advance( 1551, 1551 * 248, true, false, Play );
		Assert.Equal( [1, 2], _spoken );
	}

	[Fact]
	public void InvalidHistoryIsRejectedBeforeReplacingTheLiveState()
	{
		var advisor = new IncParkAdvisor( Settings, this );
		Closed = false;
		advisor.Advance( 10, 1000, true, false, Play );
		var state = Save( advisor, 1000 );
		var item = Assert.Single( state.Presented );
		void Reject( IncParkAdvisor.Snapshot invalid ) =>
			Assert.Throws<InvalidDataException>( () => advisor.Restore( invalid, 1000 ) );
		Reject( state with { Cursor = 1 } ); // descriptor zero is skipped
		Reject( state with { Cursor = AdvisorResponseDescriptorCatalog.Count } );
		Reject( state with { RemainingMilliseconds = uint.MaxValue } );
		Reject( state with { Presented = null! } );
		Reject( state with { Presented = [] } );
		Reject( state with { Presented = [null!] } );
		Reject( state with { Presented = [item, item] } );
		Reject( state with { Presented = [item with { ResponseId = 0x285 }] } );
		Reject( state with { Presented = [item with { History = item.History with { VariantIndex04 = 2 } }] } );
		Reject( state with { Presented = [item with { History = item.History with { PresentationCount10 = 0 } }] } );
		Assert.Equal( JsonSerializer.Serialize( state ), JsonSerializer.Serialize( advisor.Capture( 1000 ) ) );
	}
}
