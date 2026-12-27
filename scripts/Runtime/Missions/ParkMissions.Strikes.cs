using Godot;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Timing;
using System.Collections.Generic;
using System.Linq;

public sealed partial class ParkMissions
{
	private const int NoStrikes = 41;
	private StrikeWatch? _strikes;

	// The board is per campaign park. Do not invent a clean slate on an older
	// park that has already reached its first possible strike review.
	private void BindStrikes( bool needed )
	{
		var bus = _loader.Calendar.Messages;
		if ( _strikes != null ) bus.Unregister( _strikes );
		_strikes = null;
		if ( !needed || _loader.IsWorldPark || _loader.Staff is not { } staff ||
			staff.Members.Any( m => m.Condition == null ) ||
			SamLoader.LoadStrikeRules( _boardPark ) is not { } rules ) return;
		var watch = new StrikeWatch( _loader, staff, rules, _session, $"strikes-{_boardPark}" );
		if ( !watch.Restore() ) return;
		_strikes = watch;
		bus.Register( watch );
	}

	private sealed class StrikeWatch( LevelLoader level, ParkStaff staff, StaffStrikeRules rules,
		ConfigFile? session, string section ) : IParkMessageReceiver, IStaffStrikeMonthlyEnvironment
	{
		public StaffStrikeMonthlyState State { get; } = new();
		// The manager is already present before employees are hired and subscribe to payroll.
		public ushort EntityId => 0;
		private readonly List<StaffStrikeRules.Reading>[] _teams = [[], [], [], [], [], []];

		public bool Restore()
		{
			if ( session == null || !session.HasSection( section ) ) return !rules.CanStart( level.ParkTimeTicks );
			for ( int i = 0; i < State.Categories.Count; ++i )
			{
				int Read( string key ) => session.GetValue( section, $"{i}.{key}", -1 ).AsInt32();
				var row = State.Categories[i];
				row.StageAt00 = Read( "stage" );
				row.StrikeActiveAt04 = Read( "active" );
				row.LastProcessedTurnAt08 = Read( "turn" );
				if ( row.StageAt00 is < 0 or > 4 || row.StrikeActiveAt04 is < 0 or > 1 ||
					row.StrikeActiveAt04 != 0 && row.StageAt00 < 2 ||
					(uint)row.LastProcessedTurnAt08 > level.ParkTurn ) return false;
			}
			return true;
		}

		public void ReceiveParkMessage( int code, GameTimeCalendarFields date )
		{
			if ( code != 0x0c || level.Staff != staff ) return;
			foreach ( var team in _teams ) team.Clear();
			foreach ( var employee in staff.Members )
			{
				if ( employee.Condition is not { } c ) return;
				_teams[(int)StaffStrikeRules.Category( employee.Role )].Add(
					new( c.EnergyPercent, c.HappinessPercent, (byte)employee.Morale.Value ) );
			}
			short Head( int i ) => (short)(_teams[i].Count == 0 ? 0 : 1);
			StaffStrikeMonthlyCore.ProcessMonthChanged( State, new( Head( 0 ), Head( 1 ), Head( 2 ),
				Head( 3 ), Head( 4 ), Head( 5 ) ), (int)level.ParkTurn, this );
			if ( session == null ) return;
			for ( int i = 0; i < State.Categories.Count; ++i )
			{
				var row = State.Categories[i];
				session.SetValue( section, $"{i}.stage", row.StageAt00 );
				session.SetValue( section, $"{i}.active", row.StrikeActiveAt04 );
				session.SetValue( section, $"{i}.turn", row.LastProcessedTurnAt08 );
			}
		}

		public void ConsiderOrAdvanceStrike006330b0( int i )
			=> rules.Advance( State.Categories[i], _teams[i], level.ParkTimeTicks );

		// End state is committed by 006342cf before the optional UI notification.
		public void BroadcastStrikeEnded( int categoryIndex, int messageSubtype, int value ) { }
	}
}
