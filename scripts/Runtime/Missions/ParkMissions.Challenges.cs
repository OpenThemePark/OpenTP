using OpenTP.Simulation.Missions;
using System;
using System.Collections.Generic;
using System.Linq;

// The challenges of the park on screen, run by ChallengeBoard. Only the types the park can
// measure are offered. A challenge under way is not saved and ends with the park.
public sealed partial class ParkMissions
{
	// levels/Standard.sam, Challenges.DaysBetweenOffers.
	private const int DaysBetweenOffers = 20;
	// Visitors' average happiness, visitors present, and customers of one attraction.
	private const int Happiness = 36, VisitorCount = 37, RideCustomers = 17;

	private readonly Dictionary<int, (ParkChallenge Challenge, ChallengeRun Run)> _runs = new();
	private readonly Dictionary<int, int> _baselines = new();
	private ChallengeBoard? _board;
	private string _boardPark = "";

	public int GoldenTickets => _progress.GetValue( "campaign", "tickets", 0 ).AsInt32();

	public ChallengeState? ChallengeStateOf( int id ) => ChallengeWon( id ) == true ? ChallengeState.Won
		: _runs.TryGetValue( id, out var entry ) ? entry.Run.State : null;

	/// <summary>Takes on an offered challenge.</summary>
	public bool AcceptChallenge( int id )
	{
		if ( ChallengeStateOf( id ) != ChallengeState.Offered || !_runs.TryGetValue( id, out var entry ) )
			return false;
		entry.Run.Accept( Day );
		_baselines[id] = Customers( entry.Challenge.Object );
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

		foreach ( var (id, (challenge, run)) in _runs )
		{
			if ( run.State == ChallengeState.Won )
				continue;
			run.Value = challenge.Type switch
			{
				Happiness => visitors.All.Count == 0 ? 0 : (int)visitors.All.Average( v => v.Happiness ),
				VisitorCount => visitors.All.Count,
				_ => Customers( challenge.Object ) - _baselines.GetValueOrDefault( id ),
			};
			run.CheckTrigger( day, Number, challenge.Type == RideCustomers
				? HasRide( challenge.Object )
				: visitors.All.Count >= challenge.Trigger );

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
			if ( !inPark.Contains( c.Id ) || c.Type is not (Happiness or VisitorCount or RideCustomers) ||
				 ChallengeWon( c.Id ) == true )
				continue;
			_runs.Add( c.Id, (c, new ChallengeRun( new ChallengeRule( c.Type, c.Days, c.Preparation, c.Target,
				c.SecondTarget, c.Cash, c.GoldenTickets, c.MinDays, c.MaxDays, c.Delay, c.CheckAtEndOnly, c.Mission ) )) );
		}
		_board = new ChallengeBoard( _runs.Values.Select( e => e.Run ).ToList(), DaysBetweenOffers );
	}

	private IEnumerable<OpenTP.Simulation.Visitors.NativeRide> RidesOf( int objectId )
		=> _loader.Placed().Where( p => p.Object.Id == objectId )
			.Select( p => _loader.Visitors?.RideAt( p.Root ) ).OfType<OpenTP.Simulation.Visitors.NativeRide>();

	private bool HasRide( int objectId ) => RidesOf( objectId ).Any();

	private int Customers( int objectId ) => RidesOf( objectId ).Sum( ride => ride.Customers );
}
