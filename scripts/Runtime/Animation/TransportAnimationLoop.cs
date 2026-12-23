using Godot;

/// <summary>
/// Animation test only. Stands in for the engine's transport dispatcher so the shipped
/// bus, monorail, helicopter and seaplane scripts cycle arrival, stop and departure.
/// The original call intervals are not reverse-engineered, so none are imitated here.
/// </summary>
public partial class TransportAnimationLoop : Node
{
	/// <summary>Pause before answering a script that waits for its trigger.</summary>
	[Export] public double StopSeconds { get; set; } = 4.0;

	private double _waited;

	public override void _Process( double delta )
	{
		// In all shipped transport scripts, variable 0 is the trigger they clear
		// and then TEST, and variable 1 is the phase. Phases 2, 4 and 6 wait.
		var vm = (GodotRideVM)GetParent();
		if ( vm.GetVar( 0 ) != 0 || vm.GetVar( 1 ) is not (2 or 4 or 6) )
		{
			_waited = 0;
			return;
		}

		_waited += delta;
		if ( _waited < StopSeconds ) return;
		_waited = 0;
		vm.SetVar( 0, 1 );
	}
}
