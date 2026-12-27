namespace OpenTP.Files.Tests;

public sealed class RseMachineTests
{
	[Fact]
	public void Door_companion_round_trips_the_parent_request_across_a_checkpoint()
	{
		var ride = RseTestData.BuildFile(
			[ RseTestData.Opcode( RseOpcode.SPAWNCHILD ), RseTestData.String( 5 ),
			  RseTestData.Opcode( RseOpcode.ENDSLICE ),
			  RseTestData.Opcode( RseOpcode.GETVARINCHILD ), RseTestData.Variable( 1 ), 1,
			  RseTestData.Opcode( RseOpcode.ENDSLICE ) ],
			variableCount: 2, strings: [ "Ride\0Doors.rse", "REQUEST", "RESULT" ] );
		var doors = RseTestData.BuildFile(
			[ RseTestData.Opcode( RseOpcode.GETVARINPARENT ), RseTestData.Variable( 0 ), 0,
			  RseTestData.Opcode( RseOpcode.ENDSLICE ),
			  RseTestData.Opcode( RseOpcode.COPY ), RseTestData.Variable( 1 ), RseTestData.Variable( 0 ),
			  RseTestData.Opcode( RseOpcode.ENDSLICE ) ],
			variableCount: 2, strings: [ "Door", "REQUEST", "ANSWER" ] );
		Assert.Equal( "Doors.rse", ride.PoolName( 5 ) );
		Assert.Null( ride.PoolName( 6 ) );
		Assert.Null( ride.PoolName( -1 ) );
		var parent = new RseMachine( ride );
		parent.BindCompanion( 5, new RseMachine( doors ) );
		parent.SetVar( 0, 2 );
		Assert.Null( parent.ActiveCompanion );
		parent.Advance( 0 );
		parent.ActiveCompanion!.Advance( 0 );
		Assert.Equal( 0, parent.ActiveCompanion.GetVar( 1 ) );
		var restored = new RseMachine( ride );
		restored.Restore( parent.Capture() );
		Assert.Throws<InvalidDataException>( () => restored.RestoreCompanion( parent.ActiveCompanion.Capture() ) );
		restored.BindCompanion( 5, new RseMachine( doors ) );
		restored.RestoreCompanion( parent.ActiveCompanion.Capture() );
		restored.ActiveCompanion!.Advance( 0 );
		restored.Advance( 0 );
		Assert.Equal( 2, restored.GetVar( 1 ) );
		Assert.Equal( 0, parent.GetVar( 1 ) );
	}

	// Game.exe 006a8e34..006a8e37, dbdrop.RSE words 135 and 150..154.
	[Theory]
	[InlineData( 1, 1 )]
	[InlineData( 2, 2 )]
	[InlineData( 0, 1 )]
	public void Positive_branch_repeats_only_while_the_remaining_count_is_strictly_positive( int cycles, int expected )
	{
		var machine = new RseMachine( RseTestData.BuildFile(
			[
				RseTestData.Opcode( RseOpcode.ADD ), RseTestData.Variable( 1 ), RseTestData.Literal( 1 ),
				RseTestData.Opcode( RseOpcode.ADD ), RseTestData.Variable( 0 ), 0xffffu,
				RseTestData.Opcode( RseOpcode.BRANCH_PV ), RseTestData.Address( 0 ),
				RseTestData.Opcode( RseOpcode.END ),
			], variableCount: 2, strings: [ "Ride", "VAR_COUNT", "VAR_TRIPS" ] ) );
		machine.SetVar( 0, cycles );
		machine.Advance( 0, 64 );
		Assert.False( machine.IsRunning );
		Assert.Equal( expected, machine.GetVar( 1 ) );
		Assert.Equal( cycles - expected, machine.GetVar( 0 ) );
	}

	[Fact]
	public void Machine_honors_endslice_across_ticks()
	{
		var machine = new RseMachine(
			RseTestData.BuildFile(
				[
					RseTestData.Opcode( RseOpcode.COPY ),
					RseTestData.Variable( 0 ),
					RseTestData.Literal( 5 ),
					RseTestData.Opcode( RseOpcode.ENDSLICE ),
					RseTestData.Opcode( RseOpcode.ADD ),
					RseTestData.Variable( 0 ),
					RseTestData.Literal( 1 ),
					RseTestData.Opcode( RseOpcode.END ),
				],
				variableCount: 1,
				strings: [ "Slice Script", "VAR_COUNTER" ] ) );

		machine.Advance( 0, 64 );
		Assert.Equal( 5, machine.GetVar( 0 ) );
		Assert.True( machine.IsRunning );
		Assert.True( machine.SliceBlocked );

		machine.Advance( 0, 64 );
		Assert.Equal( 6, machine.GetVar( 0 ) );
		Assert.False( machine.IsRunning );
	}

	// Game.exe:006aa555: a place a person, out on a bounce once the time is over.
	[Fact]
	public void Machine_bounces_people_and_gives_them_back()
	{
		var machine = new RseMachine(
			RseTestData.BuildFile(
				[
					RseTestData.Opcode( RseOpcode.BOUNCE ),
					RseTestData.Literal( 7 ),
					RseTestData.Literal( 2 ),
					RseTestData.Opcode( RseOpcode.ENDSLICE ),
					RseTestData.Opcode( RseOpcode.UNBOUNCE ),
					RseTestData.Variable( 0 ),
					RseTestData.Opcode( RseOpcode.BOUNCING ),
					RseTestData.Variable( 1 ),
					RseTestData.Opcode( RseOpcode.ENDSLICE ),
					RseTestData.Opcode( RseOpcode.BRANCH ),
					RseTestData.Address( 4 ),
				],
				variableCount: 2,
				bounceSize: 1,
				strings: [ "Bounce Script", "VAR_OFF", "VAR_COUNT" ] ) );

		machine.Advance( 0 );
		machine.Advance( 1.0 );
		Assert.Equal( (0, 1), (machine.GetVar( 0 ), machine.GetVar( 1 )) );
		// Over, but in the middle of a bounce.
		machine.Advance( 1.5 );
		Assert.Equal( (0, 1), (machine.GetVar( 0 ), machine.GetVar( 1 )) );
		machine.Advance( 0.6 );
		Assert.Equal( (7, 0), (machine.GetVar( 0 ), machine.GetVar( 1 )) );
		Assert.False( machine.TryGetBouncer( 7, out _, out _ ) );
	}

	// Game.exe:006aa7b7: with no model the way takes the shortest time, 100 ms.
	[Fact]
	public void Machine_walks_people_on_and_hands_them_back()
	{
		var machine = new RseMachine(
			RseTestData.BuildFile(
				[
					RseTestData.Opcode( RseOpcode.WALKON ),
					RseTestData.Literal( 9 ),
					RseTestData.Literal( 1 ),
					RseTestData.Literal( 2 ),
					RseTestData.Literal( 3 ),
					RseTestData.Literal( 4 ),
					RseTestData.Literal( 2 ),
					RseTestData.Literal( 1 ),
					RseTestData.Opcode( RseOpcode.WALKOFF ),
					RseTestData.Literal( 9 ),
					RseTestData.Opcode( RseOpcode.ENDSLICE ),
					RseTestData.Opcode( RseOpcode.WALKGET ),
					RseTestData.Variable( 0 ),
					RseTestData.Opcode( RseOpcode.ENDSLICE ),
					RseTestData.Opcode( RseOpcode.BRANCH ),
					RseTestData.Address( 11 ),
				],
				variableCount: 1,
				walkSize: 1,
				strings: [ "Walk Script", "VAR_BACK" ] ) );

		machine.Advance( 0 );
		machine.Advance( 0.05 );
		Assert.Equal( 0, machine.GetVar( 0 ) );
		machine.Advance( 0.1 );
		Assert.Equal( 9, machine.GetVar( 0 ) );
		machine.Advance( 0.1 );
		Assert.Equal( 0, machine.GetVar( 0 ) );
	}

	[Fact]
	public void Machine_handles_branch_loops()
	{
		var machine = new RseMachine(
			RseTestData.BuildFile(
				[
					RseTestData.Opcode( RseOpcode.COPY ),
					RseTestData.Variable( 0 ),
					RseTestData.Literal( 0 ),
					RseTestData.Opcode( RseOpcode.ADD ),
					RseTestData.Variable( 0 ),
					RseTestData.Literal( 1 ),
					RseTestData.Opcode( RseOpcode.CMP ),
					RseTestData.Variable( 0 ),
					RseTestData.Literal( 3 ),
					RseTestData.Opcode( RseOpcode.BRANCH_NZ ),
					RseTestData.Address( 3 ),
					RseTestData.Opcode( RseOpcode.END ),
				],
				variableCount: 1,
				strings: [ "Loop Script", "VAR_COUNTER" ] ) );

		machine.Advance( 0, 64 );

		Assert.Equal( 3, machine.GetVar( 0 ) );
		Assert.False( machine.IsRunning );
	}

	[Fact]
	public void Machine_supports_three_operand_arithmetic()
	{
		var machine = new RseMachine(
			RseTestData.BuildFile(
				[
					RseTestData.Opcode( RseOpcode.COPY ),
					RseTestData.Variable( 0 ),
					RseTestData.Literal( 10 ),
					RseTestData.Opcode( RseOpcode.COPY ),
					RseTestData.Variable( 1 ),
					RseTestData.Literal( 3 ),
					RseTestData.Opcode( RseOpcode.SUB ),
					RseTestData.Variable( 2 ),
					RseTestData.Variable( 0 ),
					RseTestData.Variable( 1 ),
					RseTestData.Opcode( RseOpcode.END ),
				],
				variableCount: 3,
				strings: [ "Arithmetic Script", "VAR_A", "VAR_B", "VAR_RESULT" ] ) );

		machine.Advance( 0, 64 );

		Assert.Equal( 7, machine.GetVar( 2 ) );
	}

	[Fact]
	public void Machine_tracks_waits_against_elapsed_time()
	{
		var machine = new RseMachine(
			RseTestData.BuildFile(
				[
					RseTestData.Opcode( RseOpcode.WAIT ),
					RseTestData.Literal( 50 ),
					RseTestData.Opcode( RseOpcode.GETTIME ),
					RseTestData.Variable( 0 ),
					RseTestData.Opcode( RseOpcode.WAITABS ),
					RseTestData.Literal( 120 ),
					RseTestData.Opcode( RseOpcode.GETTIME ),
					RseTestData.Variable( 1 ),
					RseTestData.Opcode( RseOpcode.END ),
				],
				variableCount: 2,
				strings: [ "Timing Script", "VAR_T0", "VAR_T1" ] ) );

		machine.Advance( 0, 64 );
		Assert.Equal( 0, machine.GetVar( 0 ) );
		Assert.True( machine.IsRunning );

		machine.Advance( 0.05, 64 );
		Assert.Equal( 50, machine.GetVar( 0 ) );
		Assert.True( machine.IsRunning );

		machine.Advance( 0.05, 64 );
		Assert.Equal( 0, machine.GetVar( 1 ) );
		Assert.True( machine.IsRunning );

		machine.Advance( 0.02, 64 );
		Assert.Equal( 120, machine.GetVar( 1 ) );
		Assert.False( machine.IsRunning );
	}

	[Fact]
	public void Channel_animation_ops_take_the_channel_last()
	{
		var host = new FakeRseRuntimeHost();
		var machine = new RseMachine(
			RseTestData.BuildFile(
				[
					RseTestData.Opcode( RseOpcode.TRIGANIM_CH ),
					RseTestData.Literal( 5 ),
					RseTestData.Literal( 1 ),
					RseTestData.Literal( 0 ),
					RseTestData.Literal( 2 ),
					RseTestData.Opcode( RseOpcode.LOOPANIM_CH ),
					RseTestData.Literal( 5 ),
					RseTestData.Literal( 3 ),
					RseTestData.Literal( 1 ),
					RseTestData.Opcode( RseOpcode.END ),
				] ),
			host );

		machine.Advance( 0, 64 );

		Assert.Equal( ( 5, 1, 0, 2 ), Assert.Single( host.TriggerCalls ) );
		Assert.Equal( ( 5, 3, 1 ), Assert.Single( host.LoopCalls ) );
	}

	[Fact]
	public void Machine_dispatches_animation_and_event_ops_to_host()
	{
		var host = new FakeRseRuntimeHost { IsAnimationBusy = true };
		var machine = new RseMachine(
			RseTestData.BuildFile(
				[
					RseTestData.Opcode( RseOpcode.TRIGWAITANIM ),
					RseTestData.Literal( 5 ),
					RseTestData.Literal( 1 ),
					RseTestData.Literal( 0 ),
					RseTestData.Opcode( RseOpcode.EVENT ),
					RseTestData.Literal( 2 ),
					RseTestData.Literal( 7 ),
					RseTestData.Literal( 99 ),
					RseTestData.Opcode( RseOpcode.FLUSHANIM ),
					RseTestData.Literal( 5 ),
					RseTestData.Opcode( RseOpcode.END ),
				] ),
			host );

		machine.Advance( 0, 64 );

		Assert.Single( host.TriggerCalls );
		Assert.True( machine.IsWaitingForAnimation );
		Assert.Empty( host.EventCalls );

		host.IsAnimationBusy = false;
		machine.Advance( 0, 64 );

		Assert.Single( host.EventCalls );
		Assert.Single( host.FlushCalls );
		Assert.False( machine.IsRunning );
		Assert.Equal( ( 5, 1, 0, -1 ), host.TriggerCalls[0] );
		Assert.Equal( ( 2, 7, 99, false ), host.EventCalls[0] );
	}

	[Fact]
	public void Machine_waitanim_requests_selected_section_once_before_waiting()
	{
		var host = new FakeRseRuntimeHost { BecomeBusyOnTrigger = true };
		var machine = new RseMachine(
			RseTestData.BuildFile(
				[
					RseTestData.Opcode( RseOpcode.WAITANIM ),
					RseTestData.Literal( 5 ),
					RseTestData.Literal( 0 ),
					RseTestData.Opcode( RseOpcode.EVENT ),
					RseTestData.Literal( 2 ),
					RseTestData.Literal( 7 ),
					RseTestData.Literal( 99 ),
					RseTestData.Opcode( RseOpcode.END ),
				] ),
			host );

		machine.Advance( 0, 64 );

		Assert.Equal( ( 5, 0, 0, -1 ), Assert.Single( host.TriggerCalls ) );
		Assert.True( machine.IsWaitingForAnimation );
		Assert.Empty( host.EventCalls );

		host.IsAnimationBusy = false;
		machine.Advance( 0, 64 );

		Assert.Single( host.TriggerCalls );
		Assert.Single( host.EventCalls );
		Assert.False( machine.IsRunning );
	}

	private sealed class FakeRseRuntimeHost : IRseRuntimeHost
	{
		public List<(int animationId, int channel)> FlushCalls { get; } = [];

		public bool IsAnimationBusy { get; set; }

		public bool BecomeBusyOnTrigger { get; set; }

		public List<(int animationId, int section, int channel)> LoopCalls { get; } = [];

		public List<(int eventType, int param, int value, bool isExtended)> EventCalls { get; } = [];

		public List<(int animationId, int segment, int direction, int channel)> TriggerCalls { get; } = [];

		public void EmitEvent( int eventType, int param, int value, bool isExtended )
		{
			EventCalls.Add( ( eventType, param, value, isExtended ) );
		}

		public void FlushAnimation( int animationId, int channel )
		{
			FlushCalls.Add( ( animationId, channel ) );
		}

		public void LoopAnimation( int animationId, int section, int channel )
		{
			LoopCalls.Add( ( animationId, section, channel ) );
		}

		public void TriggerAnimation( int animationId, int segment, int direction, int channel )
		{
			TriggerCalls.Add( ( animationId, segment, direction, channel ) );
			if ( BecomeBusyOnTrigger )
				IsAnimationBusy = true;
		}
	}
}
