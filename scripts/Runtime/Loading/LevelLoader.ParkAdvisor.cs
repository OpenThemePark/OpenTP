using Godot;
using OpenTP.Simulation.Advisor;
using OpenTP.Simulation.Visitors;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private IncParkAdvisor? _parkAdvisor;
	private readonly IncAdvisorClock _advisorClock = new();
	private uint? _firstHourMinutes;
	internal bool MechanicAdviceReady => _advisorClock.Ready( _firstHourMinutes );
	internal int? DaysSinceStaffHire => _advisorClock.DaysSinceHire( ParkTimeTicks );

	internal IncParkAdvisor.Snapshot? CaptureAdvisor()
		=> _parkAdvisor?.Capture( unchecked((uint)Calendar.CurrentMilliseconds) );

	private void SetupParkAdvisor()
	{
		// 0071bdc0: the connected responses have mode 2, for
		// ordinary parks. World has its own introduction and speech numbering.
		if ( IsWorldPark || GameData.Active != OpenTP.GameTitle.Inc || Visitors == null || EntranceGate == null )
			return;
		try
		{
			_firstHourMinutes = SamLoader.FirstHourMinutes( CurrentLevel );
			if ( Staff != null ) Staff.Hired += () => _advisorClock.Hired( ParkTimeTicks );
			using var stream = _fs.OpenRead( ResolveVfsPath( "Advisor/Advisor.sam" ) );
			var settings = new OpenTP.SettingsFile( stream );
			_parkAdvisor = new( IncAdvisorSettings.Read( key => settings[key] ), Visitors );
			if ( Visitors.RestoredAdvisor is { } history )
				_parkAdvisor.Restore( history, unchecked((uint)Calendar.CurrentMilliseconds) );
		}
		catch ( System.Exception error )
		{
			GD.PushWarning( $"[Advisor] {CurrentLevel}: {error.Message}" );
		}
	}

	internal void WarnOfWear( int ride, int type )
	{
		if ( GameOptions.EnableAdvisor ) _parkAdvisor?.WarnOfWear( ParkTurn, ride, type );
	}

	internal void ReportBreakdown( int ride, int type, IReadOnlyList<NativeStaff> staff )
	{
		// 0062b010 returns 3 or 4 only for native rest and strike states
		// 2..5. None is represented in the current visitor simulation.
		if ( GameOptions.EnableAdvisor )
			_parkAdvisor?.ReportBreakdown( ParkTurn, ride, type, staff.Where( s => s.Job == NativeStaffJob.Mechanic )
				.Select( s => new AdvisorMechanic( s.RideId, RestingOrStriking: false ) ) );
	}

	private void AdvanceParkAdvisor()
	{
		if ( _parkAdvisor == null ) return;
		_advisorClock.Advance( ParkTurn );
		// 007163cc gives the director the screen. Do not call StopSpeech
		// through CallAdvisor while a sender or a letter still owns the voice.
		bool busy = CinematicPlaying || UiWindowStack.HasAny || IsInstanceValid( _director ) ||
			(IsInstanceValid( _speech ) && _speech!.Playing) ||
			(IsInstanceValid( _advisorDialogue ) && _advisorDialogue!.Busy);
		_parkAdvisor.Advance( ParkTurn, unchecked((uint)Calendar.CurrentMilliseconds),
			GameOptions.EnableAdvisor, busy, PlayParkAdvice );
	}

	private int? PlayParkAdvice( int speech )
	{
		CallAdvisor( speech );
		if ( _advisorDialogue is not { Speaking: true } dialogue ) return null;
		GD.Print( $"[Advisor] {CurrentLevel}, turn {ParkTurn}: SP_{speech:D4}" );
		return dialogue.GeneratedDurationMs;
	}
}
