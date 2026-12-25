using Godot;

// Shortcuts of the debug menu: visitors and their vehicles without waiting for the arrival.
public sealed partial class ParkVisitors
{
	internal string DebugSpawn( int count )
	{
		for ( int i = 0; i < count; i++ )
			_visitors.Spawn();
		return $"{count} visitors at the bus stop.";
	}

	internal string DebugSpawnAt( Vector2I mapTile, int count )
	{
		// Off the park there is no ground to stand on, nor any native tile.
		if ( !_level.TryGetParkGround( out _, out _, out _, out _, out var inPark ) || !inPark( mapTile.X, mapTile.Y ) )
			return "The middle of the view is outside the park.";
		for ( int i = 0; i < count; i++ )
			_visitors.Admit( _visitors.Spawn(), Native( mapTile ) );
		return $"{count} visitors at {mapTile}.";
	}

	internal string DebugCall( int kind, int load )
	{
		if ( _vehicles[kind - 1] == null )
			return "This park has no such vehicle.";
		// One vehicle at a time: a running one takes the load.
		var running = TransportPhase >= 0;
		_arrival.Board( load );
		if ( !running )
			CallVehicle( kind );
		return running ? $"A vehicle is already out: {load} more aboard." : $"Called with {load} aboard.";
	}
}
