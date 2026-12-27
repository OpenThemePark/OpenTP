using System.Buffers.Binary;

namespace OpenTP.Simulation.FlyingRides;

/// <summary>
/// Science's single High Flyer (1170). The shipped TourRide.RSE always requests
/// one plane (word 55, TOUR 5 1). RseMachine and the park clock stay with the
/// caller. Its FlyingRideRseTourAdapter must use this Context, Table and Environment.
/// </summary>
public sealed class ScienceTourFlight
{
	// 006a9464 reads +08, +ac and +c8. These are native registry keys, not SAM IDs
	// or Godot instance IDs. PreBuilt/prebuilt.TPWS happens to use 6, 19, 39.
	public readonly record struct Binding( int Serial, ushort EntitySlot, int StationAsset );
	public readonly record struct Handles( int Model, int Controller, int Sound );
	public readonly record struct Passenger( int Person, int PartOrdinal );
	public readonly record struct Pose( FlyingRideVector Position, int Heading, int Pitch, int Bank );
	public sealed record Reattachment( Handles Previous, Pose Pose, int Animation, int Parameter0, int Parameter1,
		Passenger[] Passengers );
	public sealed record Snapshot( Binding Registry, FlyingRideNavigationMap Map, uint Random,
		int Result, int Owner, byte[]? Image );

	private readonly Binding _binding;
	private readonly FlyingRideMapRandomState _random;
	public FlyingRideIslandTable Table { get; } = new();
	public FlyingRideTourScriptContext Context { get; } = new( new byte[0xcc] );
	public FlyingRideProvenServicesEnvironment Environment { get; }
	private int Owner => Context.ReadInt32( 0x9c );
	private FlyingRideIslandState? Flight => Owner == 0 ? null : Table[Owner];

	public ScienceTourFlight( Binding binding, FlyingRideMapRandomState mapRandom,
		Func<FlyingRideIslandTable, FlyingRideMapRandomState, FlyingRideProvenServicesEnvironment> makeEnvironment )
	{
		ArgumentNullException.ThrowIfNull( mapRandom );
		ArgumentNullException.ThrowIfNull( makeEnvironment );
		_binding = binding;
		_random = mapRandom;
		Environment = makeEnvironment( Table, mapRandom ) ?? throw new ArgumentException( nameof( makeEnvironment ) );
		Context.WriteInt32( 8, binding.Serial );
		Context.WriteInt32( 0xac, binding.EntitySlot );
		Context.WriteInt32( 0xc8, binding.StationAsset );
	}

	// 006a6cf0. The Science RSE has no TURBO. Supply the incremented
	// 00b8c5bc, not the render frame or the visitors' turn counter.
	public bool ScriptDue( int scriptCounter ) => ((scriptCounter ^ _binding.Serial) & 7) == 0;

	// Post-script callbacks, before 006b25f0. Duration is VAR_DURATION in
	// seconds. Control is the current signed context +c0, not a rescaled value.
	public void AfterScript( int duration, short control )
	{
		if ( Flight is not { } island ) return;
		FlyingRideControlCore.SetSpeed( Table, Owner, unchecked(duration * 1000) ); // 006b5e60
		island.Write( 0x50, control / 10 ); // 006b5ee0
	}

	// Call once from the guarded even-tick movement boundary of GameLoopFixedStepCore.
	public void TickMovement() => FlyingRideDomainCore.TickAll( Table, Environment );

	public int Phase => Flight?.Read( 0xdc ) ?? 0;
	public int PassengerCount => Flight?.Read( 0x48 ) ?? 0;
	public Pose? CurrentPose => Flight is { } island ? ReadPose( island, 0x60 ) : null;
	public Pose? PreviousPose => Flight is { } island ? ReadPose( island, 0x78 ) : null;
	private static Pose ReadPose( FlyingRideIslandState island, int at )
		=> new( island.ReadVector( at ), island.Read( at + 12 ), island.Read( at + 16 ), island.Read( at + 20 ) );

	// Capture between operations, alongside the RSE and scheduler checkpoints.
	// All unknown owner bytes, previous transform and signed unloading cursor survive.
	public Snapshot Capture() => new( _binding, Environment.Map, _random.State,
		Context.ReadInt32( 0x48 ), Owner, Flight?.Image.ToArray() );

	private FlyingRideIslandState? Decode( Snapshot state ) => Decode( state, _binding, Environment.Map );

	private static FlyingRideIslandState? Decode( Snapshot state, Binding binding, FlyingRideNavigationMap map )
	{
		if ( state == null || state.Registry != binding || state.Map != map ||
			state.Owner is < 0 or >= FlyingRideIslandTable.Capacity || ( state.Owner == 0 ) != ( state.Image == null ) )
			throw new InvalidDataException( "Incompatible High Flyer registry or map." );
		if ( state.Image == null ) return null;
		if ( state.Image.Length != FlyingRideIslandState.ImageSize )
			throw new InvalidDataException( "Incomplete High Flyer image." );

		var island = new FlyingRideIslandState();
		state.Image.AsSpan().CopyTo( island.Image );
		// 006b1f40, 006b2080, 006b5d20 and 006b5a80. The landing transition
		// negates +e8. +48 stays positive until each individual TOUR 4.
		int cursor = island.Read( 0xe8 );
		if ( island.Read( 0x54 ) != binding.Serial ||
			BinaryPrimitives.ReadUInt16LittleEndian( island.Image[0x58..] ) != binding.EntitySlot ||
			island.Read( 0x5c ) != state.Owner || island.Read( 0xc ) != 1 ||
			island.Read( 0xdc ) is < 1 or > 9 || cursor is < -10 or > 10 ||
			island.Read( 0x48 ) != Math.Abs( cursor ) || island.Read( 0x138 ) != 10 )
			throw new InvalidDataException( "Invalid High Flyer vehicle or passenger count." );
		for ( int i = 1; i < FlyingRideIslandState.SlotCount; i++ )
			if ( island.Read( 0xdc + i * 0xe4 ) != 0 )
				throw new InvalidDataException( "Unexpected extra vehicle in Science TourRide." );
		return island;
	}

	// Resolve ownership before the loader mutates any park, even while the
	// script is draining the seats in reverse order (negative cursor).
	public static int[] ValidatePassengers( Snapshot state, Binding registry, FlyingRideNavigationMap map )
	{
		if ( Decode( state, registry, map ) is not { } image ) return [];
		int[] people = new int[image.Read( 0x48 )];
		for ( int i = 0; i < people.Length; i++ ) people[i] = image.Read( 0xec + 4 * i );
		if ( people.Distinct().Count() != people.Length )
			throw new InvalidDataException( "Duplicate passenger on the High Flyer." );
		return people;
	}

	public void Validate( Snapshot state ) => _ = Decode( state );

	/// <summary>
	/// Restore into an empty registry. Rebind presentation once per occupied plane,
	/// without TOUR 1, random draws, boarding, payments or a tick. The host resolves
	/// the previous logical handles and returns the handles valid in the new scene.
	/// </summary>
	public void Restore( Snapshot state, Func<Reattachment, Handles> rebind )
	{
		ArgumentNullException.ThrowIfNull( rebind );
		if ( Owner != 0 || Enumerable.Range( 1, FlyingRideIslandTable.Capacity - 1 ).Any( i => Table[i] != null ) )
			throw new InvalidOperationException( "Restore requires an empty High Flyer registry." );
		var island = Decode( state );
		if ( island != null )
		{
			// plane.MD2 has ten indexed 0x80 attachment nodes. 006b5d20
			// and 006b5a80 use the same ordinal in opposite passenger order.
			var seats = new Passenger[island.Read( 0x48 )];
			for ( int i = 0; i < seats.Length; i++ )
			{
				int ordinal = unchecked(island.Read( 0x134 ) + i + 1) % island.Read( 0x138 ) + 1;
				seats[i] = new( island.Read( 0xec + i * 4 ), ordinal );
			}
			var old = new Handles( island.Read( 0x11c ), island.Read( 0x120 ), island.Read( 0x13c ) );
			var live = rebind( new( old, ReadPose( island, 0x60 ), island.Read( 0x128 ),
				island.Read( 0x12c ), island.Read( 0x130 ), seats ) );
			if ( ( old.Model == 0 ) != ( live.Model == 0 ) || ( old.Controller == 0 ) != ( live.Controller == 0 ) ||
				( old.Sound == 0 ) != ( live.Sound == 0 ) )
				throw new InvalidDataException( "High Flyer resource ownership changed on restore." );
			island.Write( 0x11c, live.Model );
			island.Write( 0x120, live.Controller );
			island.Write( 0x13c, live.Sound );
			Table[state.Owner] = island;
		}
		Context.WriteInt32( 0x48, state.Result );
		Context.WriteInt32( 0x9c, state.Owner );
		_random.Seed( state.Random );
	}

	public void Destroy()
	{
		FlyingRideLifecycleCore.DestroyIsland( Table, Owner, Environment );
		Context.WriteInt32( 0x9c, 0 );
	}
}
