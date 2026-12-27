using System.Text.Json;
using OpenTP.Simulation.FlyingRides;
using static OpenTP.Files.Tests.RseTestData;

namespace OpenTP.Files.Tests;

public sealed class RseParkRandomTests
{
	// robot.RSE words 141..143, Inc Game.exe 006a8c47..006a7615.
	private static RseMachine Robot( FlyingRideMapRandomState map, int bound = 3 )
	{
		var file = BuildFile( [
			Opcode( RseOpcode.RAND ), Variable( 16 ), Literal( bound ),
			Opcode( RseOpcode.RAND ), Variable( 16 ), Literal( bound ),
			Opcode( RseOpcode.ENDSLICE )
		], variableCount: 17 );
		var machine = new RseMachine( file );
		machine.BindParkClock( () => 1100 );
		machine.BindParkRandom( map.Next );
		return machine;
	}

	private static void Draw( RseMachine robot, FlyingRideMapRandomState map, uint expected, int result )
	{
		robot.Advance( 0, maxSteps: 1 );
		Assert.Equal( expected, map.State );
		Assert.Equal( result, robot.GetVar( 16 ) );
		Assert.Equal( result, robot.Capture().ConditionResult );
		Assert.Equal( result == 0, robot.Capture().Zero );
	}

	[Fact]
	public void SharedMapAndRideCheckpointsResumeTheSameDraws()
	{
		var map = new FlyingRideMapRandomState( 0 );
		var robot = Robot( map );
		var other = Robot( map );
		Draw( robot, map, 0x9af9e377, 0 );
		Draw( other, map, 0x535712ff, 3 );

		var savedMap = new FlyingRideMapRandomState( map.State );
		var restored = Robot( savedMap );
		restored.Restore( JsonSerializer.Deserialize<RseMachine.Snapshot>(
			JsonSerializer.Serialize( robot.Capture() ) )! );
		Assert.Equal( 0x535712ffu, savedMap.State );
		// A visitor consumes the next draw, shared by all attractions.
		Assert.Equal( map.Next(), savedMap.Next() );
		Assert.Equal( 0x2290229cu, savedMap.State );
		Draw( robot, map, 0xea5e6636, 1 );
		Draw( restored, savedMap, 0xea5e6636, 1 );
		Assert.Equal( JsonSerializer.Serialize( robot.Capture() ), JsonSerializer.Serialize( restored.Capture() ) );
	}

	[Theory]
	[InlineData( 3, 3 )]
	[InlineData( 1, 1 )]
	[InlineData( 0, 0 )]
	public void InclusiveBoundAndOneDrawEvenAtZero( int bound, int result )
	{
		var map = new FlyingRideMapRandomState( 1 );
		Draw( Robot( map, bound ), map, 0xcb61e442, result );
	}
}
