using OpenTP.Simulation.Missions;
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.Staff;

// The challenges of the park on screen, run by ChallengeBoard. Only the types the park can
// measure are offered. Each named campaign keeps one board per park.
public sealed partial class ParkMissions
{
	// levels/Standard.sam, Challenges.DaysBetweenOffers.
	private const int DaysBetweenOffers = 20;
	// What 005e5de0 counts at a shop sale, then visitors' average happiness, visitors present,
	// and customers of one attraction.
	private const int HotDogs = 2, Drinks = 3, Balloons = 6, DrinkAndIceTakings = 45,
		Happiness = 36, VisitorCount = 37, RideCustomers = 17;
	// The two that bring the first promotions: the worst state of repair of any ride
	// (005b7d30), and the satisfaction of one ride's customers (005e6d80).
	private const int SafetyReview = 46, RideSatisfaction = 48;
	private const int AnyPrank = 38, AdultPrank = 39, ChildPrank = 40;
	private const int CostumeShare = 10, NoHungryThought = 42, NoDirtyThought = 43, SideshowReview = 35, MonthlyProfit = 34, StaffHappiness = 25;
	// The later two (005c4dd0): one ride's excitement, with the "dirty" thought kept out of the
	// park's three commonest, or with that ride's satisfaction.
	private const int CleanExcitement = 55, ExcitingAndLiked = 56;
	// Share challenges on one ride: a happy thought among the three commonest; riders with the
	// ride kept in repair; excitement and repair; riders as a share of the visitors.
	private const int HappyPark = 50, CoasterLoops = 51, RidersInRepair = 52, ExcitingInRepair = 53, PhotoSales = 57, RidersOfVisitors = 58;
	// THOUGHTS.str line 8 counts as happy too (005c4dd0 case 0x32).
	private const int OtherHappyThought = 8;
	// UsageInfo.ShopType and SpecialIngredient.
	private const int FoodShop = 2, DrinkShop = 4, BalloonShop = 6;
	private const int Sausage = 1, Ice = 3, Sugar = 4;

	private readonly Dictionary<int, (ParkChallenge Challenge, ChallengeRun Run)> _runs = new();
	private readonly Dictionary<int, int> _baselines = new();
	private ChallengeBoard? _board;
	private string _boardPark = "";

	public int GoldenTickets => _progress.GetValue( "campaign", "tickets", 0 ).AsInt32();

	public ChallengeState? ChallengeStateOf( int id ) => ChallengeWon( id ) == true ? ChallengeState.Won
		: _runs.TryGetValue( id, out var entry ) ? entry.Run.State : null;

	/// <summary>The figure a challenge stands at, zero when the park does not run it.</summary>
	public int ChallengeValue( int id ) => _runs.TryGetValue( id, out var entry ) ? entry.Run.Value : 0;

	/// <summary>The state as a number for scripts: 1 is offered; -1 when the park does not run it.</summary>
	public int ChallengeStage( int id ) => ChallengeStateOf( id ) is { } state ? (int)state : -1;

	/// <summary>Takes on an offered challenge.</summary>
	public bool AcceptChallenge( int id )
	{
		if ( ChallengeStateOf( id ) != ChallengeState.Offered || !_runs.TryGetValue( id, out var entry ) )
			return false;
		if ( UsesTimedDeadline( entry.Challenge.Type ) )
		{
			long ticks = _loader.ParkTimeTicks;
			entry.Run.Accept( (int)(ticks / TimeSpan.TicksPerDay), (int)(ticks % TimeSpan.TicksPerDay / TimeSpan.TicksPerSecond) );
			// 005c4ae0..005c4b35 starts zero-grace surveillance at acceptance.
			if ( entry.Challenge.Type is AnyPrank or AdultPrank or ChildPrank )
				entry.Run.UpdateTimed( ticks );
		}
		else entry.Run.Accept( Day );
		_baselines[id] = Total( entry.Challenge );
		RememberBoard();
		return true;
	}

	private static bool UsesTimedDeadline( int type ) => type is
		AnyPrank or AdultPrank or ChildPrank or CostumeShare or NoHungryThought or NoDirtyThought or
		SideshowReview or MonthlyProfit or StaffHappiness or NoStrikes;

	// 005d4243 and 005d431a. Count reported outcomes, not dispatches.
	internal void ReportPrank( ParkVisitors source, int generation, bool caught )
	{
		if ( _loader.IsWorldPark || _loader.Visitors != source || ParkNumber( _loader.CurrentLevel ) == 0 ) return;
		if ( _session != _loader.SessionProgress ) Read();
		if ( _boardPark != _loader.CurrentLevel ) BuildBoard();
		if ( _board == null ) return;
		_ = default( ChallengePranks ).Resolve( _board, generation, caught );
		RememberBoard();
	}

	private int Day
	{
		get
		{
			var date = _loader.Calendar.Date;
			var start = new OpenTP.Simulation.Timing.ParkCalendarClock().Date;
			return (new DateTime( date.AbsoluteYear, date.ZeroBasedMonth + 1, date.Day ) -
				new DateTime( start.AbsoluteYear, start.ZeroBasedMonth + 1, start.Day )).Days;
		}
	}

	// 005c8962..005c8985. A booth admission reports its parent's type.
	// Admission may precede the board's first turn after a restore.
	private void CountBoarding( int type, bool photo )
	{
		if ( _loader.IsWorldPark || ParkNumber( _loader.CurrentLevel ) == 0 ) return;
		if ( _session != _loader.SessionProgress ) Read();
		if ( _boardPark != _loader.CurrentLevel ) BuildBoard();
		foreach ( var (challenge, run) in _runs.Values )
			if ( challenge.Object == type && run.RecordBoarding( photo ) )
				RememberBoard();
	}

	// 006495c1 dispatches the active entities on each simulation turn.
	// Type 19 (006375e9, 00637898) reaches 005c7930 via 00637767.
	// The deadline is a calendar date, but early success is checked each turn.
	private void AdvanceChallenges()
	{
		if ( _loader.IsWorldPark || ParkNumber( _loader.CurrentLevel ) == 0 ) return;
		if ( _session != _loader.SessionProgress ) Read();
		StepChallenges( Day );
	}

	/// <summary>One step of the challenges at a park day.</summary>
	public void StepChallenges( int day )
	{
		if ( _loader.Visitors is not { } visitors || ParkNumber( _loader.CurrentLevel ) == 0 )
			return;
		if ( _boardPark != _loader.CurrentLevel )
			BuildBoard();
		if ( _loader.Staff is { } staff && staff.Pool.PromotionLevel != PromotionLevel )
			staff.Pool.PromotionLevel = PromotionLevel;

		// 005c797e looks for an active slot first. Only the idle branch
		// 005c7b40 checks triggers and calls the offer routine.
		bool active = _runs.Values.Any( e => e.Run.State is ChallengeState.Preparing or ChallengeState.Running );
		foreach ( var (id, (challenge, run)) in _runs )
		{
			// Old OpenTP saves predate staff vitality. No native score can
			// be read from those contracts, even on the maximum trigger day.
			if ( challenge.Type == StaffHappiness && run.State == ChallengeState.Waiting &&
				_loader.Staff?.Members.Any( employee => employee.Condition == null ) == true )
				continue;
			if ( !active && run.State == ChallengeState.Waiting )
				run.CheckTrigger( day, Number, Triggered( challenge, visitors.All.Count ) );
			if ( run.State is not (ChallengeState.Preparing or ChallengeState.Running) )
				continue;
			var target = challenge.Type is CleanExcitement or ExcitingAndLiked or RidersInRepair or ExcitingInRepair
				? Rides( info => info.Id == challenge.Object ).FirstOrDefault() : null;
			var coaster = challenge.Type == CoasterLoops
				? ChallengeCoaster.Measure( challenge.Object, Coasters() ) : default;
			run.Value = challenge.Type switch
			{
				RideCustomers or PhotoSales or AnyPrank or AdultPrank or ChildPrank => run.Value,
				CostumeShare => visitors.CostumePercent,
				// 005c50a0 -> 005b0a30(1). Thirst and combined hunger/thirst have different ids.
				NoHungryThought => Commonest( visitors ).Contains( NativeThought.Hungry ) ? 1 : 0,
				// 005c507a, thought 7 in the same three slots. No counter is closed.
				NoDirtyThought => Commonest( visitors ).Contains( NativeThought.Dirty ) ? 1 : 0,
				SideshowReview => SideshowScore(),
				// 005c50c6 -> 005afed0 reads +230, not motivation (+234).
				StaffHappiness => StaffChallengeReading().Minimum,
				// 005c4f70 and 005c40fc both call 00634240. Warning stages do not count.
				NoStrikes => _strikes!.State.AnyActive ? 1 : 0,
				// 005c4e55..005c4f65 reads only the last closed month.
				MonthlyProfit => _loader.Finance?.Figures.Closed?.Net ?? 0,
				CoasterLoops => coaster.Loops,
				Happiness => visitors.All.Count == 0 ? 0 : (int)visitors.All.Average( v => v.Happiness ),
				VisitorCount => visitors.All.Count,
				SafetyReview => (int)Rides( info => info.WhichUiType == 0 ).Select( ride => ride.Condition ).DefaultIfEmpty( 100 ).Min(),
				RideSatisfaction => Rides( info => info.Id == challenge.Object ).Select( ride => ride.Satisfaction ).FirstOrDefault(),
				CleanExcitement or ExcitingAndLiked or ExcitingInRepair => target?.Excitement ?? 0,
				HappyPark => Commonest( visitors ).Any( t => t == NativeThought.Happy || t == OtherHappyThought ) ? 1 : 0,
				_ => Total( challenge ) - _baselines.GetValueOrDefault( id ),
			};
			run.Value2 = challenge.Type switch
			{
				CleanExcitement => Commonest( visitors ).Contains( NativeThought.Dirty ) ? 1 : 0,
				ExcitingAndLiked => target?.Satisfaction ?? 0,
				RidersInRepair or ExcitingInRepair => (int)(target?.Condition ?? 0),
				PhotoSales => run.Value2,
				CoasterLoops => coaster.Upgraded,
				RidersOfVisitors => visitors.All.Count,
				_ => 0,
			};

			var before = run.State;
			if ( UsesTimedDeadline( challenge.Type ) )
			{
				run.UpdateTimed( _loader.ParkTimeTicks );
				// 005c57bb, 005c73d0 -> 00650800. The expiry path reopens
				// the counters. Early loss (005c47d0) only releases the lock.
				if ( challenge.Type == NoHungryThought && before == ChallengeState.Preparing && run.State == ChallengeState.Running )
					SetSausageCounters( RideStatus.Closed );
				else if ( challenge.Type == NoHungryThought && before == ChallengeState.Running && run.State == ChallengeState.Won )
					SetSausageCounters( RideStatus.Open );
			}
			else run.Update( day );
			if ( before != ChallengeState.Running || run.State == ChallengeState.Running )
				continue;
			bool won = run.State == ChallengeState.Won;
			Resolve( challenge, won );
			_loader.PlayChallengeNotice( challenge, won );
		}

		// 005c8320 dispatches event 0x1b. 00635e5e..00635f01 chooses a
		// short message from the sender, not the letter at 009cd144.
		if ( !active && _board?.Offer( day ) is { } offered )
			_loader.PlayChallengeNotice( _runs.Values.First( e => e.Run == offered ).Challenge );
		RememberBoard();
	}

	private void BuildBoard()
	{
		_boardPark = _loader.CurrentLevel;
		_runs.Clear();
		_baselines.Clear();
		var inPark = SamLoader.LoadLevel( $"levels/{_boardPark}" ).ChallengeTypes;
		BindStrikes( inPark.Contains( 18 ) );
		foreach ( var c in ParkChallenges.Load() )
		{
			if ( !inPark.Contains( c.Id ) || (c.Type == NoStrikes && _strikes == null) || c.Type is not (AnyPrank or AdultPrank or ChildPrank or CostumeShare or NoHungryThought or NoDirtyThought or SideshowReview or MonthlyProfit or StaffHappiness or NoStrikes or HotDogs or Drinks or Balloons or DrinkAndIceTakings or Happiness or VisitorCount or RideCustomers or SafetyReview or RideSatisfaction or CleanExcitement or ExcitingAndLiked
					or HappyPark or CoasterLoops or RidersInRepair or ExcitingInRepair or PhotoSales or RidersOfVisitors) ||
				 ChallengeWon( c.Id ) == true )
				continue;
			_runs.Add( c.Id, (c, new ChallengeRun( new ChallengeRule( c.Type, c.Days, c.Preparation, c.Target,
				c.SecondTarget, c.Cash, c.GoldenTickets, c.MinDays, c.MaxDays, c.Delay, c.CheckAtEndOnly, c.Mission ) )) );
		}
		_board = new ChallengeBoard( _runs.Values.Select( e => e.Run ).ToList(), DaysBetweenOffers );
		if ( _session == null || !_session.HasSection( BoardSection ) ) return;
		int ReadNumber( string key, int fallback = 0 ) => _session.GetValue( BoardSection, key, fallback ).AsInt32();
		_board.RestoreNextOfferDay( Math.Max( 0, ReadNumber( "next" ) ) );
		foreach ( var (id, (challenge, run)) in _runs )
		{
			if ( ReadNumber( $"{id}.type", -1 ) != challenge.Type ) continue;
			var state = (ChallengeState)ReadNumber( $"{id}.state" );
			// A won slot must have a matching campaign result. BuildBoard
			// already excludes those, so a stale slot cannot grant a prize.
			if ( state == ChallengeState.Won ) continue;
			try
			{
				run.Restore( new( state, ReadNumber( $"{id}.offer", -1 ), ReadNumber( $"{id}.end" ),
					ReadNumber( $"{id}.losses" ), ReadNumber( $"{id}.value" ), ReadNumber( $"{id}.second" ) ), ReadNumber( $"{id}.deadlineSecond" ) );
				if ( state is ChallengeState.Preparing or ChallengeState.Running )
					_baselines[id] = ReadNumber( $"{id}.baseline" );
			}
			catch ( ArgumentException ) { Godot.GD.PushWarning( $"Invalid saved challenge {id} in {_boardPark}." ); }
		}
	}

	private string BoardSection => $"offers-{_boardPark}";

	// Only the in-memory session changes here. The save dialog writes it
	// atomically with the park, including the board's cooldown (005c8140).
	private void RememberBoard()
	{
		if ( _session == null || _board == null || _runs.Count == 0 ) return;
		var section = BoardSection;
		_session.SetValue( section, "next", _board.NextOfferDay );
		foreach ( var (id, (challenge, run)) in _runs )
		{
			var s = run.Capture();
			if ( s.OfferDay < 0 ) continue;
			_session.SetValue( section, $"{id}.type", challenge.Type );
			_session.SetValue( section, $"{id}.state", (int)s.State );
			_session.SetValue( section, $"{id}.offer", s.OfferDay );
			_session.SetValue( section, $"{id}.end", s.EndDay );
			if ( UsesTimedDeadline( challenge.Type ) )
				_session.SetValue( section, $"{id}.deadlineSecond", run.DeadlineSecond );
			_session.SetValue( section, $"{id}.losses", s.Losses );
			_session.SetValue( section, $"{id}.value", s.Value );
			_session.SetValue( section, $"{id}.second", s.Value2 );
			_session.SetValue( section, $"{id}.baseline", _baselines.GetValueOrDefault( id ) );
		}
	}

	private StaffChallenge StaffChallengeReading()
	{
		var reading = new StaffChallenge();
		if ( _loader.Staff is { } staff )
			foreach ( var employee in staff.Members )
				if ( employee.Condition is { } condition )
					reading.Include( employee.Role, employee.Experience, condition.HappinessPercent );
		return reading;
	}

	// 005b70e0. Only a closed track gets a train in DrawCoaster. +64h is
	// the work completed on that instance, independent of catalogue research.
	private IEnumerable<ChallengeCoaster> Coasters()
	{
		foreach ( var (root, info, _, _) in _loader.Placed() )
			if ( info.Bumper?.WhichTrackType == 3 && _loader.TrainOf( root ) is { } train )
				yield return new( info.Id, 3, true, train.GetMeta( "track_loops", 0 ).AsInt32(),
					_loader.Visitors?.RideAt( root )?.Upgrade.Level ?? 0 );
	}

	// The three thoughts most visitors have in mind (005b0830).
	private static int[] Commonest( ParkVisitors visitors ) =>
		ChallengeThoughts.Commonest( visitors.All.Where( visitors.IsSurveyTile ).Select( v => v.Thought ) );

	// 005c8b70 tests the descriptor at +218 and active state 3.
	internal bool CounterLocked( TpiObjectInfo? info ) =>
		info?.Usage.SpecialIngredient == Sausage && _boardPark == _loader.CurrentLevel &&
		_runs.Values.Any( e => e.Challenge.Type == NoHungryThought && e.Run.State == ChallengeState.Running );

	private void SetSausageCounters( RideStatus status )
	{
		foreach ( var (root, info, _, _) in _loader.Placed().ToArray() )
			if ( info.Usage.SpecialIngredient == Sausage ) _loader.SetRideStatus( root, status );
	}

	// The count a challenge measures from its acceptance on.
	private int Total( ParkChallenge challenge ) => challenge.Type switch
	{
		HotDogs => Rides( IsHotDogShop ).Sum( ride => ride.Customers ),
		Drinks => Rides( IsDrinkShop ).Sum( ride => ride.Customers ),
		Balloons => Rides( IsBalloonShop ).Sum( ride => ride.Customers ),
		DrinkAndIceTakings => Rides( info => IsDrinkShop( info ) || IsIceShop( info ) ).Sum( ride => ride.Takings ),
		RidersInRepair or RidersOfVisitors =>
			Rides( info => info.Id == challenge.Object ).Sum( ride => ride.Customers ),
		_ => 0,
	};

	// The type's condition of 005c36d0. "Visitors ever" is read as visitors present.
	private bool Triggered( ParkChallenge challenge, int visitors ) => challenge.Type switch
	{
		// 005c3828 -> 00647850 and 005e8210. Purchase of the special
		// attraction unlocks the offer, independently of the booth.
		PhotoSales or CoasterLoops => _loader.Placed().Any( p => p.Object.Id == challenge.Object && p.Object.IsSpecial ),
		// 005c39d8 reads the filtered population. 005c380f and 005c394a
		// both read the lifetime total, irrespective of past offenders' ages.
		AnyPrank or AdultPrank or ChildPrank => _loader.Visitors is { } crowd &&
			new ChallengePranks( 0, 0, crowd.PranksEver ).Triggered( challenge.Type, challenge.Trigger,
				challenge.Type == AnyPrank ? crowd.All.Count( crowd.IsSurveyTile ) : 0 ),
		// 005c3991 -> 005b9ad0. The comparison is strictly greater than TriggerData.
		CostumeShare => _loader.Visitors is { } guests && guests.CostumesIssued > challenge.Trigger,
		// 005c38bd -> 005b9380 tests the placed object, not its first sale.
		NoHungryThought => _loader.Placed().Any( p => p.Object.Usage.SpecialIngredient == Sausage ),
		// 005c378a -> 005b32f0(6), signed comparison at 005c3917.
		StaffHappiness => StaffChallengeReading().EntertainerExperience >= challenge.Trigger,
		// 005b2f40 counts the six hired employee classes together.
		NoStrikes => _loader.Staff is { } team && team.Members.Count >= challenge.Trigger,
		// 005c38df -> 005b9880. Gross sales and admissions, before expenses.
		MonthlyProfit => _loader.Finance?.Figures.Closed is { } month && month.Takings >= challenge.Trigger,
		// 005c3764 calls 0061d670(2). Placing a free stall cannot unlock this review.
		SideshowReview => _loader.Visitors is { } fair && IncChallengeResearch.CompletedBases(
			fair.Research, _loader.ObjectCatalog.GetAll().Select( o => o.Metadata ).OfType<TpiObjectInfo>(), 2 ) >= challenge.Trigger,
		NoDirtyThought => _loader.Visitors is { } park && IncChallengeResearch.CompletedShops(
			park.Research, _loader.ObjectCatalog.GetAll().Select( o => o.Metadata ).OfType<TpiObjectInfo>() ) >= challenge.Trigger,
		HotDogs => Rides( IsHotDogShop ).Any(),
		Balloons => Rides( IsBalloonShop ).Sum( ride => ride.Customers ) >= challenge.Trigger,
		DrinkAndIceTakings => Rides( IsDrinkShop ).Any() && Rides( IsIceShop ).Any() && visitors > 25,
		// 005c3828..005c3890. A special site requires purchase (+12c).
		// The ordinary shooting gallery (challenge 12) has no such flag.
		RideCustomers => _loader.Placed().Any( p => p.Object.Id == challenge.Object &&
			(p.Object.IsSpecial || _loader.Visitors?.RideAt( p.Root ) != null) ),
		RideSatisfaction or CleanExcitement or ExcitingAndLiked or HappyPark or RidersInRepair
			or ExcitingInRepair or RidersOfVisitors => Rides( info => info.Id == challenge.Object ).Any(),
		_ => visitors >= challenge.Trigger,
	};

	// 005c4e36 -> 005b69c0. Equal weight per eligible stand, zero if none.
	private int SideshowScore()
	{
		int total = 0, count = 0;
		foreach ( var (root, info, _, _) in _loader.Placed() )
		{
			if ( info.WhichUiType != 2 || _loader.AttractionAge( root ) <= 30 ||
				_loader.Visitors?.RideAt( root ) is not { } ride || !ride.Ratings.HasCompletedCustomers )
				continue;
			total += ride.Ratings.Score;
			count++;
		}
		return count == 0 ? 0 : total / count;
	}

	private static bool IsHotDogShop( TpiObjectInfo info )
		=> info.Usage.ShopType == FoodShop && info.Usage.SpecialIngredient == Sausage;

	private static bool IsDrinkShop( TpiObjectInfo info )
		=> info.Usage.ShopType == DrinkShop && info.Usage.SpecialIngredient == Ice;

	private static bool IsIceShop( TpiObjectInfo info )
		=> info.Usage.ShopType == DrinkShop && info.Usage.SpecialIngredient == Sugar;

	private static bool IsBalloonShop( TpiObjectInfo info ) => info.Usage.ShopType == BalloonShop;

	private IEnumerable<OpenTP.Simulation.Visitors.NativeRide> Rides( Func<TpiObjectInfo, bool> wanted )
		=> _loader.Placed().Where( p => wanted( p.Object ) )
			.Select( p => _loader.Visitors?.RideAt( p.Root ) ).OfType<OpenTP.Simulation.Visitors.NativeRide>();
}
