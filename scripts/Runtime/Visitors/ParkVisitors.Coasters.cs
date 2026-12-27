using System.Collections.Generic;

// A coaster's own script drives its cars with COAST, which is not ported: the track's train
// answers the visitors' variables instead. It loads at the station, runs one lap, unloads.
public sealed partial class ParkVisitors
{
	private sealed class Coaster( CoasterTrain train, int capacity ) : OpenTP.Simulation.Visitors.INativeRideScript
	{
		// Turns a part-full train waits for one more rider.
		private const int Patience = 40;
		private readonly Dictionary<string, int> _variables = new() { ["VAR_CAPACITY"] = capacity };
		private readonly Queue<int> _riders = new();
		private int _waited;
		private bool _away;

		public sealed record State( Dictionary<string, int> Variables, int[] Riders, int Waited, bool Away, CoasterTrain.Motion Train );
		public State Capture() => new( new( _variables ), [.. _riders], _waited, _away, train.CaptureMotion() );
		public void Restore( State s, LevelLoader loader )
		{
			(_waited, _away) = (s.Waited, s.Away);
			_variables.Clear();
			foreach ( var pair in s.Variables ) _variables.Add( pair.Key, pair.Value );
			_riders.Clear();
			foreach ( var id in s.Riders ) _riders.Enqueue( id );
			train.RestoreMotion( s.Train, loader );
		}

		public int Get( string name ) => _variables.GetValueOrDefault( name );

		public void Set( string name, int value ) => _variables[name] = value;

		public void Tick()
		{
			if ( !Godot.GodotObject.IsInstanceValid( train ) )
				return;
			if ( _away )
			{
				if ( train.Running )
					return;
				// Home: one rider a turn steps off before anyone else boards.
				if ( Get( "VAR_LETMEOFF" ) != 0 )
					return;
				if ( _riders.Count > 0 )
				{
					Set( "VAR_LETMEOFF", _riders.Dequeue() );
					Set( "VAR_ONRIDE", _riders.Count );
					return;
				}
				_away = false;
				Set( "VAR_RUNNING", 0 );
				return;
			}

			if ( Get( "VAR_BREAKSTAT" ) != 0 && _riders.Count == 0 )
				Set( "VAR_BROKEN", 1 );
			else if ( Get( "VAR_BREAKSTAT" ) == 0 )
				Set( "VAR_BROKEN", 0 );

			if ( Get( "VAR_LETMEON" ) != 0 && _riders.Count < Get( "VAR_CAPACITY" ) )
			{
				_riders.Enqueue( Get( "VAR_LETMEON" ) );
				Set( "VAR_ONRIDE", _riders.Count );
				Set( "VAR_LETMEON", 0 );
				_waited = 0;
			}
			else if ( _riders.Count > 0 && (_riders.Count >= Get( "VAR_CAPACITY" ) || ++_waited >= Patience) )
			{
				_away = true;
				_waited = 0;
				Set( "VAR_RUNNING", 1 );
				train.Launch();
			}
		}
	}
}
