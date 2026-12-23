namespace OpenTP.Simulation.Timing;

/// <summary>One registered receiver of the calendar messages, identified like a native entity.</summary>
public interface IParkMessageReceiver
{
	ushort EntityId { get; }

	void ReceiveParkMessage( int messageCode, GameTimeCalendarFields date );
}

/// <summary>
/// Delivery order of MessageBus_Broadcast (Game.exe:00436dd0): the subscribers of a message
/// are walked in the order of their entity identities.
/// </summary>
public sealed class ParkMessageBus
{
	private readonly SortedDictionary<ushort, IParkMessageReceiver> _receivers = new();

	public int Count => _receivers.Count;

	public void Register( IParkMessageReceiver receiver )
	{
		ArgumentNullException.ThrowIfNull( receiver );
		if ( !_receivers.TryAdd( receiver.EntityId, receiver ) && !ReferenceEquals( _receivers[receiver.EntityId], receiver ) )
			throw new InvalidOperationException( $"Entity {receiver.EntityId} is already registered." );
	}

	public void Unregister( IParkMessageReceiver receiver )
	{
		if ( _receivers.TryGetValue( receiver.EntityId, out var current ) && ReferenceEquals( current, receiver ) )
			_receivers.Remove( receiver.EntityId );
	}

	public void Clear() => _receivers.Clear();

	public void Broadcast( int messageCode, GameTimeCalendarFields date )
	{
		// A receiver may leave the park while the message is being delivered.
		foreach ( var receiver in _receivers.Values.ToArray() )
			if ( _receivers.TryGetValue( receiver.EntityId, out var current ) && ReferenceEquals( current, receiver ) )
				receiver.ReceiveParkMessage( messageCode, date );
	}
}
