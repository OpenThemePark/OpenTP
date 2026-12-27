using System;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;
using OpenTP.Simulation.Timing;

public partial class GodotRideVM
{
	private WorldTourFlight? _worldTour;
	private Action<int, int, int, int>? _rebindBird;
	private Action<bool>? _drawBirds;
	private Func<ClipState[]>? _captureBirds;
	private Action<ClipState[]>? _restoreBirds;
	internal bool IsJurassicScript { get; private set; }

	internal bool BindWorldTour( WorldTourFlight flight, Action<int, int, int, int> rebind, Action<bool> draw,
		Func<ClipState[]> captureClips, Action<ClipState[]> restoreClips )
	{
		if ( !IsJurassicScript || _worldTour != null || _machine == null || _runtimeHost == null ||
			AnimationHost is not LevelLoader park || TourHost != null ) return false;
		var saved = _machine.Capture();
		var adapter = new FlyingRideRseTourAdapter( flight.Context, flight.Table, flight.Environment );
		var machine = new OpenTP.RseMachine( _machine.Program, _runtimeHost, adapter );
		machine.BindParkClock( () => park.Calendar.CurrentMilliseconds );
		machine.Restore( saved );
		_machine.ObjectCue -= OnObjectCue;
		_machine.SoundParameter -= OnSoundParameter;
		_machine = machine;
		_machine.ObjectCue += OnObjectCue;
		_machine.SoundParameter += OnSoundParameter;
		_worldTour = flight;
		_rebindBird = rebind;
		_drawBirds = draw;
		_captureBirds = captureClips;
		_restoreBirds = restoreClips;
		return true;
	}

	internal void AssignNewWorldTourId( int serial ) => _worldTour?.AssignSerialBeforeLaunch( serial );

	internal void StepWorldTour( int speed )
	{
		if ( _machine == null || _worldTour == null ) return;
		_runtimeHost!.StartQueuedLoop();
		_machine.Advance( 8 * GameLoopFixedStepCore.StepMilliseconds / 1000d, 50 );
		_worldTour.AfterScript( _machine.GetVar( "VAR_DURATION" ), checked((short)speed) );
	}

	internal void UnbindWorldTour()
	{
		_worldTour = null;
		_rebindBird = null;
		_drawBirds = null;
		_captureBirds = null;
		_restoreBirds = null;
		if ( _machine == null || !IsInsideTree() || IsQueuedForDeletion() ) return;
		var old = _machine;
		_machine = CreateMachine();
		foreach ( string name in new[] { "VAR_CAPACITY", "VAR_DURATION", "VAR_RIDECLOSED", "VAR_BREAKSTAT", "VAR_WORN" } )
			_machine.SetVar( name, old.GetVar( name ) );
		_machine.ObjectCue += OnObjectCue;
		_machine.SoundParameter += OnSoundParameter;
	}
}
