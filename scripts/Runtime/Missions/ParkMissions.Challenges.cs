using OpenTP.Simulation.Missions;
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTP.Simulation.Visitors;

// The challenges of the park on screen, run by ChallengeBoard. Only the types the park can
// measure are offered. A challenge under way is not saved and ends with the park.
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
	// The later two (005c4dd0): one ride's excitement, with the "dirty" thought kept out of the
	// park's three commonest, or with that ride's satisfaction.
	private const int CleanExcitement = 55, ExcitingAndLiked = 56;
	// Share challenges on one ride: a happy thought among the three commonest; riders with the
	// ride kept in repair; excitement and repair; riders as a share of the visitors.
	private const int HappyPark = 50, RidersInRepair = 52, ExcitingInRepair = 53, RidersOfVisitors = 58;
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
		entry.Run.Accept( Day );
		_baselines[id] = Total( entry.Challenge );
		return true;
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

	/// <summary>One step of the challenges at a park day.</summary>
	public void StepChallenges( int day )
	{
		if ( _loader.Visitors is not { } visitors || ParkNumber( _loader.CurrentLevel ) == 0 )
			return;
		if ( _boardPark != _loader.CurrentLevel )
			BuildBoard();
		if ( _loader.Staff is { } staff && staff.Pool.PromotionLevel != PromotionLevel )
			staff.Pool.PromotionLevel = PromotionLevel;

		foreach ( var (id, (challenge, run)) in _runs )
		{
			if ( run.State == ChallengeState.Won )
				continue;
			var target = Rides( info => info.Id == challenge.Object ).FirstOrDefault();
			run.Value = challenge.Type switch
			{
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
				RidersOfVisitors => visitors.All.Count,
				_ => 0,
			};
			run.CheckTrigger( day, Number, Triggered( challenge, visitors.All.Count ) );

			var before = run.State;
			run.Update( day );
			if ( before != ChallengeState.Running || run.State == ChallengeState.Running )
				continue;
			bool won = run.State == ChallengeState.Won;
			Resolve( challenge, won );
			_loader.PlaySpeech( challenge.ResultSpeech( won, (int)(Godot.GD.Randi() % 6) ) );
		}

		if ( _board?.Offer( day ) is { } offered )
			_loader.PlaySpeech( _runs.Values.First( e => e.Run == offered ).Challenge.Speech );
	}

	private void BuildBoard()
	{
		_boardPark = _loader.CurrentLevel;
		_runs.Clear();
		_baselines.Clear();
		var inPark = SamLoader.LoadLevel( $"levels/{_boardPark}" ).ChallengeTypes;
		foreach ( var c in ParkChallenges.Load() )
		{
			if ( !inPark.Contains( c.Id ) || c.Type is not (HotDogs or Drinks or Balloons or DrinkAndIceTakings or Happiness or VisitorCount or RideCustomers or SafetyReview or RideSatisfaction or CleanExcitement or ExcitingAndLiked
					or HappyPark or RidersInRepair or ExcitingInRepair or RidersOfVisitors) ||
				 ChallengeWon( c.Id ) == true )
				continue;
			_runs.Add( c.Id, (c, new ChallengeRun( new ChallengeRule( c.Type, c.Days, c.Preparation, c.Target,
				c.SecondTarget, c.Cash, c.GoldenTickets, c.MinDays, c.MaxDays, c.Delay, c.CheckAtEndOnly, c.Mission ) )) );
		}
		_board = new ChallengeBoard( _runs.Values.Select( e => e.Run ).ToList(), DaysBetweenOffers );
	}

	// The three thoughts most visitors have in mind (005b0830).
	private static IEnumerable<int> Commonest( ParkVisitors visitors )
		=> visitors.All.Where( v => v.Thought != 0 ).GroupBy( v => v.Thought )
			.OrderByDescending( g => g.Count() ).Take( 3 ).Select( g => g.Key );

	// The count a challenge measures from its acceptance on.
	private int Total( ParkChallenge challenge ) => challenge.Type switch
	{
		HotDogs => Rides( IsHotDogShop ).Sum( ride => ride.Customers ),
		Drinks => Rides( IsDrinkShop ).Sum( ride => ride.Customers ),
		Balloons => Rides( IsBalloonShop ).Sum( ride => ride.Customers ),
		DrinkAndIceTakings => Rides( info => IsDrinkShop( info ) || IsIceShop( info ) ).Sum( ride => ride.Takings ),
		RideCustomers or RidersInRepair or RidersOfVisitors =>
			Rides( info => info.Id == challenge.Object ).Sum( ride => ride.Customers ),
		_ => 0,
	};

	// The type's condition of 005c36d0. "Visitors ever" is read as visitors present.
	private bool Triggered( ParkChallenge challenge, int visitors ) => challenge.Type switch
	{
		HotDogs => Rides( IsHotDogShop ).Any(),
		Balloons => Rides( IsBalloonShop ).Sum( ride => ride.Customers ) >= challenge.Trigger,
		DrinkAndIceTakings => Rides( IsDrinkShop ).Any() && Rides( IsIceShop ).Any() && visitors > 25,
		RideCustomers or RideSatisfaction or CleanExcitement or ExcitingAndLiked or HappyPark or RidersInRepair
			or ExcitingInRepair or RidersOfVisitors => Rides( info => info.Id == challenge.Object ).Any(),
		_ => visitors >= challenge.Trigger,
	};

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
