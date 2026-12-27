using Godot;
using System.Linq;
using OpenTP.Simulation.World;

public partial class LevelLoader
{
	public int WorldKeys => LobbyProgress.GoldenKeys;
	public int WorldTickets => LobbyProgress.GoldenTickets;
	public int WorldLocalTickets => LobbyProgress.Local( CurrentLevel );
	public int WorldAdmissions => Visitors?.WorldAdmissions ?? 0;
	private WorldTicketTargets? _worldTargets;
	private (int Id, int WhichUiType, int GoldenTicketCost)[] _worldConstructionCatalog = [];
	private WorldGlobalTargets? _worldGlobals;
	private WorldSecurityEffect? _guardEffect, _cameraEffect;

	private void EnterTicketProfile()
	{
		_worldTargets = null;
		_worldGlobals = null;
		_guardEffect = _cameraEffect = null;
		LobbyProgress.SelectProfile( IsWorldPark ? SaveDirectory( PlayerName ?? "OpenTP" ) : null );
		if ( !IsWorldPark || CurrentLevel == "lobby" ) return;
		var info = SamLoader.LoadLevel( $"levels/{CurrentLevel}" );
		LobbyProgress.CanSpend = info.CanSpendTickets;
		if ( info.CanEarnTickets )
		{
			_worldTargets = SamLoader.LoadWorldTicketTargets( CurrentLevel );
			(_worldGlobals, _guardEffect, _cameraEffect) = SamLoader.LoadWorldGlobalTickets();
		}
	}

	// tp.exe 004d7b40 -> 004d4a00 -> 004d4bc0. One scan per 100 simulation turns.
	private void CheckWorldTickets()
	{
		if ( _worldTargets == null || ParkTurn % 100 != 0 || Visitors == null || Finance == null ) return;
		var (people, sum) = Visitors.WorldSurvey();
		var research = (WorldLocalTickets & 8) == 0 && Visitors.Research.World is { } board
			? WorldResearchSurvey.Measure( board.PendingCount, _worldConstructionCatalog, WorldConstructionIds() )
			: null;
		int flags = _worldTargets.Earned( ParkTurn, WorldAdmissions, people, sum, Finance.Account.ProfitThisYear,
			Visitors.WorldHistory.MonthsAgo( _worldTargets.RecentVisitorMonths ), research );
		// 004d4a44..004d4a84. A global or secret can be the only new ticket.
		var scan = Visitors.WorldTicketSurvey( _worldGlobals, _guardEffect, _cameraEffect, _worldLandSurface );
		if ( LobbyProgress.Award( CurrentLevel, flags, scan ) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.GoldTicket );
			GD.Print( $"[World] {CurrentLevel} T{ParkTurn} local={WorldLocalTickets} tickets={WorldTickets} keys={WorldKeys}" );
		}
	}
}
