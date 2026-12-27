using System.Text.Json;
using OpenTP.Simulation.Timing;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkRideClockTests
{
	[Fact]
	public void ScriptRunsBeforeEvenMovementAndVisitorsAndNeverOnRestore()
	{
		var clock = new ParkCalendarClock();
		clock.Advance( 31 * 8 );
		string legacy = JsonSerializer.Serialize( clock.CapturePhase() );
		Assert.DoesNotContain( "RideScriptCounter", legacy );
		var log = new List<string>();
		clock.RideScriptTick += i => log.Add( i.ToString() );
		clock.FlyingRideTick += () => log.Add( "move" );
		clock.TurnAdvanced += () => log.Add( "people" );
		clock.RestorePhase( JsonSerializer.Deserialize<ParkCalendarClock.Phase>( legacy )! );
		Assert.Empty( log );
		clock.Advance( 0 );
		Assert.Empty( log );
		clock.Advance( 31 * 8 );
		Assert.Equal( ["1", "2", "move", "3", "4", "move", "5", "6", "move", "7", "8", "move", "people"], log );
		clock.Reset();
		Assert.Equal( 0, clock.CapturePhase().RideScriptCounter );
	}

	[Fact]
	public void SuppressedUpdatesDoNotIncrementTheScriptCounterOrMoveThePlane()
	{
		var clock = new ParkCalendarClock();
		int moves = 0, scripts = 0;
		clock.RideScriptTick += i => scripts = i;
		clock.FlyingRideTick += () => moves++;
		clock.Advance( 60000 );
		var phase = clock.CapturePhase();
		Assert.Equal( (24, 12, 3u), (scripts, moves, clock.Turn) );
		Assert.True( phase.Timing.SimulationTickCount > scripts );
		var copy = new ParkCalendarClock();
		copy.Restore( clock.Turn );
		copy.RestorePhase( JsonSerializer.Deserialize<ParkCalendarClock.Phase>( JsonSerializer.Serialize( phase ) )! );
		int next = 0;
		copy.RideScriptTick += i => next = i;
		clock.Advance( 31 );
		copy.Advance( 31 );
		Assert.Equal( 25, next );
		Assert.Equal( clock.CapturePhase(), copy.CapturePhase() );
	}
}
