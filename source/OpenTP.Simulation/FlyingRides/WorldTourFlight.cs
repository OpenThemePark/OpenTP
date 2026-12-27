using System.Buffers.Binary;

namespace OpenTP.Simulation.FlyingRides;

/// <summary>Jurassic Tours, Jungle. tp.exe 00554318 creates one owner per
/// station. TourRide.RSE words 29..44 request ceil(capacity / 9) birds.</summary>
public sealed class WorldTourFlight
{
	public const int Seats = 9, MaxBirds = 3;
	// RseMachine.CheckpointProgramId, Jungle TourRide.RSE (183 words).
	public const string ProgramId = "E9FCB8CBA43C84041C61D26627E6EEA82D45B4C264E77E9A9B38DFEDD8F2C213";
	// Local handles, never native pointers or transient Godot instance IDs.
	public readonly record struct Binding( int Serial, ushort Station, int Degrees );
	public sealed record Snapshot( Binding Registry, uint Random, int Result, int Owner, byte[]? Image );
	public readonly record struct Rider( int Model, int Seat, int Person );

	private Binding _binding;
	private readonly FlyingRideMapRandomState _random;
	public FlyingRideIslandTable Table { get; }
	public FlyingRideTourScriptContext Context { get; } = new( new byte[0xcc] );
	public FlyingRideTourScriptEnvironment Environment { get; }
	public int Owner => Context.ReadInt32( 0x9c );
	private FlyingRideIslandState? Flight => Owner > 0 && Owner < FlyingRideIslandTable.Capacity ? Table[Owner] : null;

	public WorldTourFlight( Binding binding, FlyingRideIslandTable table, FlyingRideMapRandomState random,
		FlyingRideTourScriptEnvironment environment )
	{
		_binding = binding;
		Table = table;
		_random = random;
		Environment = environment;
		Context.WriteInt32( 8, binding.Serial );
		Context.WriteInt32( 0xac, binding.Station );
		Context.WriteInt32( 0xc8, binding.Station );
	}

	public void AssignSerialBeforeLaunch( int serial )
	{
		if ( serial <= 0 || Owner != 0 ) throw new InvalidOperationException( "Cannot change a live tour serial." );
		_binding = _binding with { Serial = serial };
		Context.WriteInt32( 8, serial );
	}

	// 005516e1..0055173c, 0055179b..005517d4. 0055d950 truncates
	// milliseconds / 64 and clamps the remaining time on all 20 slots.
	public bool ScriptDue( int counter ) => ((counter ^ _binding.Serial) & 7) == 0;
	public void AfterScript( int duration, short control )
	{
		if ( Flight is not { } island ) return;
		FlyingRideControlCore.SetSpeed( Table, Owner, unchecked(duration * 1000) );
		island.Write( 0x50, control / 10 );
	}

	public void Tick()
	{
		if ( Flight is { } island ) FlyingRideMovementCore.TickIsland( Owner, island, Environment );
	}

	public Snapshot Capture() => new( _binding, _random.State, Context.ReadInt32( 0x48 ), Owner, Flight?.Image.ToArray() );

	private static FlyingRideIslandState? Decode( Snapshot state, out List<Rider> riders )
	{
		riders = [];
		if ( state.Registry.Serial <= 0 || state.Registry.Station is 0 or > 16384 ||
			state.Registry.Degrees is not (0 or 90 or 180 or 270) ||
			state.Owner is < 0 or >= FlyingRideIslandTable.Capacity || (state.Owner == 0) != (state.Image == null) )
			throw new InvalidDataException( "Invalid Jungle tour station or owner." );
		if ( state.Image == null ) return null;
		if ( state.Image.Length != FlyingRideIslandState.ImageSize )
			throw new InvalidDataException( "Incomplete Jungle flight." );
		var image = new FlyingRideIslandState();
		state.Image.AsSpan().CopyTo( image.Image );
		if ( image.Read( 0x54 ) != state.Registry.Serial ||
			BinaryPrimitives.ReadUInt16LittleEndian( image.Image[0x58..] ) != state.Registry.Station ||
			image.Read( 0 ) is < 0 or > MaxBirds || image.Read( 4 ) is < 0 or > MaxBirds )
			throw new InvalidDataException( "Unexpected Jungle tour binding or population." );
		var people = new HashSet<int>();
		var models = new HashSet<int>();
		for ( int i = 0; i < FlyingRideIslandState.SlotCount; i++ )
		{
			int offset = i * 0xe4;
			int phase = image.Read( offset + 0xdc );
			if ( phase == 0 ) continue;
			int model = image.Read( offset + 0x11c );
			int cursor = image.Read( offset + 0xe8 );
			if ( phase is < 1 or > 9 || image.Read( offset + 0x5c ) != state.Owner ||
				model is < 1 or > MaxBirds || !models.Add( model ) || cursor is < -Seats or > Seats ||
				image.Read( offset + 0x138 ) != Seats )
				throw new InvalidDataException( "Invalid Jungle bird or boarding cursor." );
			// 0055d8a2..0055d91e attaches after increment. At landing the
			// cursor is negated. 0055d610 removes passengers in reverse order.
			for ( int n = 0; n < Math.Abs( cursor ); n++ )
			{
				int person = image.Read( offset + 0xec + 4 * n );
				int seat = unchecked(image.Read( offset + 0x134 ) + n + 1) % Seats + 1;
				if ( person <= 0 || seat <= 0 || !people.Add( person ) )
					throw new InvalidDataException( "Invalid Jungle passenger." );
				riders.Add( new( model, seat, person ) );
			}
		}
		if ( image.Read( 0xc ) != models.Count || image.Read( 0x48 ) != riders.Count )
			throw new InvalidDataException( "Inconsistent Jungle flight totals." );
		return image;
	}

	public static bool HasClip( Snapshot state, int model, int animation )
	{
		if ( model is < 1 or > MaxBirds || animation is not (0 or 3 or 4 or 5 or 6 or 9 or 10 or 11) ||
			state.Image is not { Length: FlyingRideIslandState.ImageSize } bytes ) return false;
		int Read( int p ) => BinaryPrimitives.ReadInt32LittleEndian( bytes.AsSpan( p ) );
		for ( int i = 0; i < FlyingRideIslandState.SlotCount; i++ )
		{
			int offset = 0xe4 * i;
			if ( Read( offset + 0xdc ) != 0 && Read( offset + 0x11c ) == model )
				return Read( offset + 0x128 ) == animation && Read( offset + 0x12c ) == 0;
		}
		return false;
	}

	public static IReadOnlyList<Rider> ValidatePassengers( Snapshot state )
	{
		Decode( state, out var riders );
		return riders;
	}

	public void Restore( Snapshot state, Action<int, int, int, int> rebind )
	{
		if ( state.Registry != _binding || Owner != 0 || state.Owner is > 0 and < FlyingRideIslandTable.Capacity && Table[state.Owner] != null )
			throw new InvalidDataException( "Incompatible Jungle station or occupied registry slot." );
		var image = Decode( state, out var riders );
		if ( image != null )
		{
			Table[state.Owner] = image;
			for ( int i = 0; i < FlyingRideIslandState.SlotCount; i++ )
			{
				int offset = i * 0xe4;
				if ( image.Read( offset + 0xdc ) != 0 )
					rebind( image.Read( offset + 0x11c ), image.Read( offset + 0x128 ),
						image.Read( offset + 0x12c ), image.Read( offset + 0x130 ) );
			}
			foreach ( var rider in riders ) Environment.AttachModelPart( rider.Model, rider.Seat, rider.Person );
		}
		// The visitor dispatcher restores the one shared map RNG.
		Context.WriteInt32( 0x48, state.Result );
		Context.WriteInt32( 0x9c, state.Owner );
	}

	public void Draw( int elapsed, bool restored, Action<int, ScienceTourPresentation> render )
	{
		if ( Flight is not { } image ) return;
		for ( int i = 0; i < FlyingRideIslandState.SlotCount; i++ )
		{
			int offset = i * 0xe4;
			if ( image.Read( offset + 0xdc ) == 0 ) continue;
			ScienceTourFlight.Pose Pose( int at ) => new( image.ReadVector( offset + at ),
				image.Read( offset + at + 12 ), image.Read( offset + at + 16 ), image.Read( offset + at + 20 ) );
			float F( int at ) => BitConverter.Int32BitsToSingle( image.Read( offset + at ) );
			ScienceTourPresentation? last = image.Read( offset + 0x124 ) == 0
				? new( F( 0x90 ), F( 0x94 ), F( 0x98 ), (int)F( 0xa4 ), (int)F( 0xa0 ), (int)F( 0x9c ) ) : null;
			var frame = restored && last != null ? last.Value : ScienceTourPresentation.Sample( Pose( 0x78 ), Pose( 0x60 ), elapsed, last );
			if ( !restored )
			{
				void Write( int at, float value ) => image.Write( offset + at, BitConverter.SingleToInt32Bits( value ) );
				image.Write( offset + 0x124, 0 );
				Write( 0x90, frame.X ); Write( 0x94, frame.Y ); Write( 0x98, frame.Z );
				Write( 0x9c, frame.Bank ); Write( 0xa0, frame.Pitch ); Write( 0xa4, frame.Heading );
			}
			render( image.Read( offset + 0x11c ), frame );
		}
	}

	public void Destroy()
	{
		if ( Flight != null ) FlyingRideLifecycleCore.DestroyIsland( Table, Owner, Environment );
		Context.WriteInt32( 0x9c, 0 );
	}
}
