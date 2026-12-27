using Godot;
using OpenTP.Simulation.Missions;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The Theme Park Inc campaign: the eighteen missions of missions/miss00..17.sam, one at a
/// time, each played in the park its ending theme names. Named saves own their campaign progress.
///
/// Voices: SP_1000 + mission number is the briefing (eighteen consecutive clips for eighteen
/// missions; the executable's call was not traced), SP_0907 "objective conditions met".
/// </summary>
public sealed partial class ParkMissions : Node
{
	public const int Count = 18;
	private const int BriefingVoice = 1000, CompletedVoice = 907;
	internal const string Store = "user://missions.cfg";

	private LevelLoader _loader = null!;
	private ConfigFile _progress = null!;
	private ConfigFile? _session;
	private double _wait;
	private string _park = "";
	private bool _arriving;
	private int _openedGate;
	private bool _announcePending;
	private int _presented;
	private List<int>? _workObstacles, _opened;

	/// <summary>The window to show: a new briefing, or the mission just completed.</summary>
	public event Action? Announce;

	public int Number { get; private set; }
	public bool Completed { get; private set; }

	public void Init( LevelLoader loader )
	{
		_loader = loader;
		Name = "ParkMissions";
		_loader.ActiveChallenges = this;
		_loader.Calendar.TurnAdvanced += AdvanceChallenges;
		_loader.Calendar.TurnAdvanced += GiveAwards;
		_loader.RideBoarded += CountBoarding;
		Read();
	}

	public override void _ExitTree()
	{
		if ( _loader == null ) return;
		if ( _loader.ActiveChallenges == this ) _loader.ActiveChallenges = null;
		_loader.Calendar.TurnAdvanced -= AdvanceChallenges;
		_loader.Calendar.TurnAdvanced -= GiveAwards;
		_loader.RideBoarded -= CountBoarding;
	}

	private void Read()
	{
		_session = _loader.SessionProgress;
		_progress = _session ?? new ConfigFile();
		if ( _session == null ) _progress.Load( Store );
		_runs.Clear();
		_baselines.Clear();
		_board = null;
		_park = _boardPark = "";
		_announcePending = false;
		Number = Math.Clamp( _progress.GetValue( "campaign", "mission", 0 ).AsInt32(), 0, Count - 1 );
		Completed = _progress.GetValue( "campaign", "completed", false ).AsBool();
	}

	/// <summary>How many missions of the campaign are completed.</summary>
	internal static int MissionsDone( ConfigFile? session )
	{
		var progress = session ?? new ConfigFile();
		if ( session == null && progress.Load( Store ) != Error.Ok )
			return 0;
		int number = progress.GetValue( "campaign", "mission", 0 ).AsInt32();
		return Math.Clamp( progress.GetValue( "campaign", "completed", false ).AsBool() ? number + 1 : number, 0, Count );
	}

	/// <summary>Whether a completed mission of the campaign has opened this obstacle.</summary>
	internal static bool ObstacleCleared( int objectId, ConfigFile? session )
	{
		for ( int i = 0; i < MissionsDone( session ); i++ )
			if ( SamLoader.LoadMission( $"missions/miss{i:00}.sam" ) is { } mission &&
				 (mission.BlockingObstacle?.Type == objectId || mission.ObstacleOpenedId == objectId) )
				return true;
		return false;
	}

	/// <summary>The player's promotion level: challenges give it, agencies and missions ask for it.</summary>
	public int PromotionLevel => _progress.GetValue( "campaign", "promotion", 0 ).AsInt32();

	// 00623dc0 creates one slot per SkillSet[i].Num with ability i+1.
	// 0062b640, 00623fb0 match job and ability. 00587219 checks 006243c0
	// before enabling the action. Applies to vict_hs and g-spnr.
	internal bool CanOpenFixedRide( TpiObjectInfo info )
	{
		if ( !_loader.Campaign ) return true;
		if ( GoldenTickets < info.Usage.GoldenTicketCost ) return false;
		for ( int i = 0; i < info.SpecialSkills.Length; ++i )
		{
			if ( info.SpecialSkills[i] <= 0 ) continue;
			int job = (i + 1) switch { <= 6 => 1, <= 8 => 0, 9 => 3, _ => 5 };
			if ( Trained( MissionRules.RoleOfStaffType( job ), i + 1 ) < info.SpecialSkills[i] )
				return false;
		}
		return true;
	}

	// 005e826c..005e8313 debits config+0x174 via 0074c8c0 then
	// sets VAR_SPECIAL. The entrance must be valid before either change.
	internal void PayFixedRide( TpiObjectInfo info )
	{
		if ( _loader.Campaign ) Save( "tickets", GoldenTickets - info.Usage.GoldenTicketCost );
	}

	// levels/Standard.sam, ShareInfo. The initial holding and every SharePrize add up to
	// 15300 of the 30000 shares: the 51 % the last mission asks for.
	private const int SharesIssued = 30000, InitialShares = 1000;

	public int SharesOwned => InitialShares + _progress.GetValue( "campaign", "shares", 0 ).AsInt32();

	// ParkAward types of 00606be0, each won once across the three parks.
	private const int TrainingAward = 5;
	// levels/Standard.sam, ParkAward.Training and TrainingMinStaff.
	private const int TrainedShare = 50, TrainedMinStaff = 10;

	// 0074c860 counts the eight award slots, 00562260 reads their earned
	// state for the trophy case. Unknown keys must not count towards mission 17.
	public bool HasAward( int index ) => (uint)index < 8 &&
		_progress.GetValue( "awards", index.ToString(), false ).AsBool();

	public int Awards => Enumerable.Range( 0, 8 ).Count( HasAward );

	private IEnumerable<CoasterRecords.Track> TrackRecords( ParkVisitors visitors )
	{
		foreach ( var (root, info, _, _) in _loader.Placed() )
		{
			if ( info.Bumper?.WhichTrackType != 3 || _loader.TrainOf( root ) is not { } train ||
				visitors.RideAt( root ) is not { } ride || visitors.SpeedOf( root ) is not int setting ) continue;
			// 005b7210 / 005b7380. NativeRide.Open is the runtime's projection of mCanLoad.
			yield return new( 3, 3, ride.Open, root.GetMeta( LevelLoader.TrackEditedMeta, false ).AsBool(),
				root.GetMeta( LevelLoader.TrackMonthMeta, false ).AsBool(), train.GetMeta( "track_height", 0f ).AsSingle(),
				train.RecordSpeed( setting ) );
		}
	}

	// 005d6600 and 00606b60: one award at most, in slot order, every 100 turns.
	private void GiveAwards()
	{
		if ( _loader.ParkTurn % 100 != 0 || _loader.IsWorldPark || ParkNumber( _loader.CurrentLevel ) == 0 ||
			 _session != _loader.SessionProgress || _loader.Visitors is not { } visitors ) return;
		if ( !HasAward( 0 ) || !HasAward( 1 ) )
		{
			var records = CoasterRecords.Evaluate( TrackRecords( visitors ) );
			if ( !HasAward( 0 ) && records.EarnsHeight ) { Earn( 0 ); return; }
			if ( !HasAward( 1 ) && records.EarnsSpeed ) { Earn( 1 ); return; }
		}
		if ( !HasAward( 2 ) || !HasAward( 3 ) || !HasAward( 4 ) )
		{
			var survey = visitors.SurveyAwards();
			if ( !HasAward( 2 ) && survey.EarnsHygiene ) { Earn( 2 ); return; }
			if ( !HasAward( 3 ) && survey.EarnsDecoration ) { Earn( 3 ); return; }
			if ( !HasAward( 4 ) && survey.Security.EarnsSecurity ) { Earn( 4 ); return; }
		}

		// 005b3460 and 005b2f40: every kind of employee counts.
		if ( !HasAward( TrainingAward ) && _loader.Staff is { } staff &&
			 staff.Members.Count >= TrainedMinStaff &&
			 staff.Members.Count( member => staff.AbilityOf( member.EntityId ) != 0 ) * 100 / staff.Members.Count >= TrainedShare )
			Earn( TrainingAward );
	}

	private void Earn( int index )
	{
		_progress.SetValue( "awards", index.ToString(), true );
		if ( _session == null ) _progress.Save( Store );
	}

	// How many of a theme's park challenges are won (0 arabian, 1 science, 2 water).
	private int ChallengesWonIn( int theme )
	{
		var park = ParkOf( new TpiMissionInfo { EndingTheme = theme } );
		return SamLoader.LoadLevel( $"levels/{park}" ).ChallengeTypes.Count( id => ChallengeWon( id ) == true );
	}

	/// <summary>Whether a challenge was won or lost, or null while it has no result.</summary>
	public bool? ChallengeWon( int id )
		=> _progress.HasSectionKey( "challenges", $"{id}" ) ? _progress.GetValue( "challenges", $"{id}" ).AsBool() : null;

	/// <summary>Gives a challenge its result; a first win pays its cash and golden tickets.</summary>
	public void Resolve( ParkChallenge challenge, bool won )
	{
		if ( won && ChallengeWon( challenge.Id ) != true )
		{
			_loader.Finance?.AddIncome( challenge.Cash );
			_progress.SetValue( "campaign", "tickets", GoldenTickets + Math.Max( 1, challenge.GoldenTickets ) );
			_progress.SetValue( "campaign", "shares", SharesOwned - InitialShares + challenge.Shares );
			_progress.SetValue( "campaign", "promotion", Math.Max( PromotionLevel, challenge.Promotion ) );
		}
		_progress.SetValue( "challenges", $"{challenge.Id}", won );
		if ( _session == null ) _progress.Save( Store );
	}

	public TpiMissionInfo? Mission => SamLoader.LoadMission( $"missions/miss{Number:00}.sam" );

	/// <summary>Completion.EndingTheme of a mission file: 0 arabian, 1 science, 2 water.</summary>
	public static string ParkOf( TpiMissionInfo mission ) => mission.EndingTheme switch { 0 => "arabian", 2 => "water", _ => "science" };

	/// <summary>Whether the park on screen is the one the mission is played in.</summary>
	public bool Here => Mission is { } mission && ParkOf( mission ).Equals( _loader.CurrentLevel, StringComparison.OrdinalIgnoreCase );

	public override void _Process( double delta )
	{
		if ( _loader.IsWorldPark )
			return;

		if ( _session != _loader.SessionProgress )
			Read();
		// A park just entered is left a moment before anyone speaks.
		if ( _park != _loader.CurrentLevel )
		{
			_park = _loader.CurrentLevel;
			_wait = 2;
			_arriving = ParkNumber( _park ) != 0 && !_progress.GetValue( "arrivals", _park, false ).AsBool();
			_openedGate = _progress.GetValue( "gates", _park, 0 ).AsInt32();
			// The first flight over a park starts with it, before its own view is seen.
			if ( _arriving )
				FlyOver();
		}
		if ( _openedGate != 0 && _loader.ShowGateOpened( _openedGate ) )
			_openedGate = 0;
		// The new land lights up once the shot is over.
		if ( _announcePending && !_loader.CinematicPlaying && !_loader.ObstaclePresenting( _presented ) )
		{
			_announcePending = false;
			_loader.RefreshMissionPreview();
		}
		// A passed mission leads straight to the next, once its shot has played.
		if ( Completed && !_announcePending && !_loader.CinematicPlaying )
			Next();
		_wait -= delta;
		if ( _wait > 0 || UiWindowStack.HasAny || GetTree().Paused )
			return;
		_wait = 1;
		// A park whose flight could not start at once tries again here.
		if ( _arriving && FlyOver() )
			return;
		if ( _loader.CinematicPlaying )
			return;
		if ( ShowObstacleWork() )
			return;
		// A newly unlocked park: its gate opens in the park that earned it.
		int gate = _progress.GetValue( "campaign", "gate", 0 ).AsInt32();
		if ( gate != 0 && _loader.PlayGate( gate ) )
		{
			_progress.SetValue( "gates", _park, gate );
			Save( "gate", 0 );
			return;
		}
		if ( !Here )
			return;

		// A met objective waits for the player's Proceed; the advisor says it is ready.
		bool met = !Completed && (ForceReady || MissionRules.Complete( Requirements() ));
		if ( met && _progress.GetValue( "campaign", "ready", -1 ).AsInt32() != Number )
		{
			Save( "ready", Number );
			if ( GameOptions.EnableAdvisor )
				_loader.CallAdvisor( CompletedVoice );
		}
		else if ( _progress.GetValue( "campaign", "briefed", -1 ).AsInt32() != Number )
		{
			Save( "briefed", Number );
			// Only the first mission opens its mail on its own, to show where it is.
			if ( Number == 0 )
			{
				Speak();
				Announce?.Invoke();
			}
		}
	}

	/// <summary>Stands in for the research in tests of what follows it.</summary>
	public bool ForceResearched { get; set; }

	/// <summary>Whether the current obstacle needs no more research.</summary>
	public bool Researched
	{
		get
		{
			if ( Mission?.BlockingObstacle is not { ResearchEffort: > 0 } blocking )
				return true;
			if ( _progress.GetValue( "campaign", "researched", -1 ).AsInt32() == Number )
				return true;
			if ( !ForceResearched && !(Here && _loader.Visitors?.Research.IsDone( blocking.Type ) == true) )
				return false;
			Save( "researched", Number );
			return true;
		}
	}

	/// <summary>How far the lab is with the current obstacle, or null while no team is on it.</summary>
	public int? ResearchPercent
	{
		get
		{
			if ( Mission?.BlockingObstacle is not { } blocking || _loader.Visitors?.Research is not { } lab )
				return null;
			for ( int team = 0; team < OpenTP.Simulation.Research.ResearchLab.Teams; team++ )
				if ( lab.Project( team ) is { } project && project.ObjectId == blocking.Type )
					return project.Percent;
			return null;
		}
	}

	/// <summary>The conditions still worth listing: research and its lab leave once it is done.</summary>
	public IEnumerable<MissionRequirement> Listed()
	{
		bool researched = Researched;
		return Requirements().Where( r => r.Kind != MissionRequirementKind.Open &&
			!(researched && r.Kind is MissionRequirementKind.ResearchLab or MissionRequirementKind.Research) );
	}

	/// <summary>Stands in for the conditions in tests of what follows them.</summary>
	public bool ForceReady { get; set; }

	/// <summary>Whether the objective is met and waits for the player's Proceed.</summary>
	public bool AwaitingStart => !Completed && Here &&
		(ForceReady || MissionRules.Complete( Requirements() ));

	internal static string OperationName( int number )
	{
		var name = UiText.Personnel( "OPERATION", number );
		return name.Length == 0 ? $"Mission {number + 1}" : name;
	}

	internal string? ObstacleOperation( int objectId )
	{
		if ( objectId <= 0 || _loader.IsWorldPark )
			return null;

		if ( Mission is { } current && IsObstacleOf( current, objectId ) )
			return OperationName( Number );

		for ( int i = 0; i < Count; i++ )
			if ( i != Number && SamLoader.LoadMission( $"missions/miss{i:00}.sam" ) is { } mission && IsObstacleOf( mission, objectId ) )
				return OperationName( i );

		return null;
	}

	private bool IsObstacleOf( TpiMissionInfo mission, int objectId )
		=> Opens( mission ) == objectId && ParkOf( mission ).Equals( _loader.CurrentLevel, StringComparison.OrdinalIgnoreCase );

	internal bool CanResolveObstacle( int objectId )
		=> objectId > 0 && !_loader.IsWorldPark && !_loader.CinematicPlaying && !_loader.ObstaclePresenting( objectId ) &&
			Mission is { } mission && IsObstacleOf( mission, objectId ) && AwaitingStart;

	internal void ResolveObstacle( int objectId )
	{
		if ( CanResolveObstacle( objectId ) )
			Complete();
	}

	/// <summary>The employees filling an ability an obstacle asks for; they are assigned on their own.</summary>
	public IEnumerable<string> Assigned( MissionRequirement need )
		=> _loader.Staff?.Members
			.Where( member => member.Role == need.Role && _loader.Staff.AbilityOf( member.EntityId ) == need.Ability )
			.Take( need.Target ).Select( member => member.Name.Replace( '\n', ' ' ) ) ?? [];

	// The camera flies over a park the first time the campaign gets there.
	private bool FlyOver()
	{
		if ( !_loader.PlayArrivalCamera() )
			return false;
		_arriving = false;
		_progress.SetValue( "arrivals", _park, true );
		if ( _session == null ) _progress.Save( Store );
		return true;
	}

	// The window's mail speaks: the advisor is not the sender and does not appear.
	public void Speak() => _loader.PlaySpeech( Completed ? CompletedVoice : BriefingVoice + Number );

	public void Complete()
	{
		// The obstacle's golden tickets are paid as it opens.
		if ( !Completed && Mission?.BlockingObstacle is { } obstacle )
			Save( "tickets", Math.Max( 0, GoldenTickets - obstacle.GoldenTickets ) );
		Completed = true;
		Save( "completed", true );
		Save( "gate", UnlockedPark() );
		_loader.ShowObstacleStates();
		// What the mission opens plays on screen before the mail says so.
		if ( Here && Mission is { } passed && Opens( passed ) is var opened && opened != 0 &&
			 _loader.SolveObstacle( opened, watch: true ) && _loader.ObstaclePresenting( opened ) )
		{
			_announcePending = true;
			_presented = opened;
			return;
		}
		_loader.RefreshMissionPreview();
		// The last mission ends the game.
		if ( Mission?.EndOfGame == true )
		{
			_loader.EndPark( ParkOutcome.Won );
			return;
		}
	}

	// The obstacle or park fence a mission opens in its own park. The gates between parks
	// (x750) are opened by the gate's own shot.
	private static int Opens( TpiMissionInfo mission )
	{
		int id = mission.BlockingObstacle?.Type ?? mission.ObstacleOpenedId;
		return id % 1000 == 750 ? 0 : id;
	}

	/// <summary>
	/// The obstacles that take work: cleared ones are shown so, and the current mission's gets
	/// its works site, watched once. True when a shot has just started.
	/// </summary>
	private bool ShowObstacleWork()
	{
		_workObstacles ??= Enumerable.Range( 0, Count )
			.Select( i => SamLoader.LoadMission( $"missions/miss{i:00}.sam" )?.BlockingObstacle is { Staff.Length: > 0 } work ? work.Type : 0 )
			.ToList();
		_opened ??= Enumerable.Range( 0, Count )
			.Select( i => SamLoader.LoadMission( $"missions/miss{i:00}.sam" ) is { } mission ? Opens( mission ) : 0 ).ToList();
		for ( int i = 0; i < MissionsDone( _session ); i++ )
			if ( _opened[i] != 0 )
				_loader.SolveObstacle( _opened[i], watch: false );
		// The site goes up once the scientists have found how to clear the obstacle
		// (005f0f50 case 0x24), at once when there is nothing to research.
		if ( !Here || Completed || _workObstacles[Number] == 0 || !Researched )
			return false;
		bool watch = _progress.GetValue( "campaign", "site", -1 ).AsInt32() != Number;
		if ( !_loader.SetUpObstacle( _workObstacles[Number], watch ) || !watch )
			return false;
		Save( "site", Number );
		return true;
	}

	/// <summary>The number Info.GateTo and object ids give a park, or zero.</summary>
	private static int ParkNumber( string park ) => park.ToLowerInvariant() switch
	{
		"science" => 1, "water" => 2, "arabian" => 3, _ => 0,
	};

	// The park the next mission is the first to be played in, or zero.
	private int UnlockedPark()
	{
		if ( Number >= Count - 1 || SamLoader.LoadMission( $"missions/miss{Number + 1:00}.sam" ) is not { } next )
			return 0;
		var park = ParkOf( next );
		for ( int i = 0; i <= Number; i++ )
			if ( SamLoader.LoadMission( $"missions/miss{i:00}.sam" ) is { } played && ParkOf( played ) == park )
				return 0;
		return ParkNumber( park );
	}

	/// <summary>On to the following mission; its briefing comes when its park is on screen.</summary>
	public void Next()
	{
		if ( !Completed || Number >= Count - 1 )
			return;
		Number++;
		Completed = false;
		Save( "mission", Number );
		Save( "completed", false );
		_wait = 0.5;
	}

	public IReadOnlyList<MissionRequirement> Requirements()
	{
		if ( Mission is not { } mission )
			return Array.Empty<MissionRequirement>();

		var obstacle = mission.BlockingObstacle is { } blocking
			? new MissionObstacle( blocking.Type, blocking.ResearchEffort, blocking.GoldenTickets, blocking.Staff
				.Select( s => new MissionStaffNeed( MissionRules.RoleOfStaffType( s.StaffType ), s.Ability, s.Number ) ).ToList() )
			: null;
		var goals = new MissionGoals( mission.Number, obstacle, mission.ObstacleOpenedId,
			mission.ExitStatistics.Select( s => new MissionStatistic( (MissionStatisticType)s.Type, s.TargetValue ) ).ToList() )
		{
			Promotion = mission.RequiredPromotion, ChallengesToWin = mission.RequiredChallengeCount,
			GoldenTickets = mission.RequiredGoldenTickets,
		};

		var finance = _loader.Finance;
		var visitors = _loader.Visitors;
		var staffed = _loader.Staff;
		bool? researched = obstacle == null || visitors == null ? null : Researched;
		// Stand-in for the work on an obstacle: it opens once its research, staff and golden
		// tickets are there.
		int tickets = Completed && obstacle != null ? Math.Max( GoldenTickets, obstacle.GoldenTickets ) : GoldenTickets;
		bool? opened = obstacle == null || staffed == null ? null : tickets >= obstacle.GoldenTickets &&
			(obstacle.ResearchEffort <= 0 || researched == true) &&
			obstacle.Staff.All( need => Trained( need.Role, need.Ability ) >= need.Number ) ? true : false;
		var facts = new MissionFacts(
			BankBalance: finance == null ? null
				: finance.Balance - finance.Account.Loans.Where( loan => loan.Bought != 0 ).Sum( loan => loan.Amount ),
			VisitorsInPark: _loader.Visitors?.All.Count,
			HiredStaff: staffed != null ? staffed.HiredCount : null,
			TrainedStaff: staffed != null ? Trained : null,
			HasResearchLab: visitors == null ? null : _loader.HasResearchRoom(),
			ObstacleResearched: researched,
			GoldenTickets: tickets,
			ObstacleOpened: opened )
		{
			PromotionLevel = PromotionLevel,
			SharePercent = SharesOwned * 100 / SharesIssued,
			ParkAwards = Awards,
			ChallengesWon = mission.RequiredChallengeCount > 0 ? ChallengesWonIn( mission.RequiredChallengeTheme ) : null,
		};
		return MissionRules.Evaluate( goals, facts );
	}

	private int Trained( OpenTP.Simulation.Staff.SimulationStaffRole role, int ability )
		=> _loader.Staff?.Members.Count( member =>
			member.Role == role && _loader.Staff.AbilityOf( member.EntityId ) == ability ) ?? 0;

	private void Save( string key, Variant value )
	{
		_progress.SetValue( "campaign", key, value );
		if ( _session == null ) _progress.Save( Store );
	}
}
