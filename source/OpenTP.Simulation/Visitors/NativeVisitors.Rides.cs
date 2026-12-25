using System;
using System.Linq;
using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

/// <summary>
/// Choosing an attraction, queuing, riding and leaving it: states 0xd to 0x14 of the person
/// dispatcher and the ride tick at 005e4cb0.
/// </summary>
/// <remarks>
/// Not ported: the price of a ride, weather, items in hand, sickness, the detour to a side
/// show while walking. The way from the queue onto the ride is a
/// straight step, and riders reappear on the path at the exit.
/// </remarks>
public sealed partial class NativeVisitors
{
	/// <summary>0093e6f8.</summary>
	private const float ShufflePerPlace = 1.2f;

	private NativeRide? Ride( int id ) => id == 0 ? null : _park.Rides.FirstOrDefault( ride => ride.Id == id );

	private NativeVisitor? Person( int id ) => id == 0 ? null : _visitors.FirstOrDefault( person => person.Id == id );

	// 005e4cb0 for every attraction, before the persons.
	private void TickRides()
	{
		foreach ( var ride in _park.Rides )
		{
			if ( ride.Open )
				Operate( ride );
			else
				Evict( ride );

			// VAR_LETMEOFF: the script is done with someone.
			var leaving = ride.Script.Get( "VAR_LETMEOFF" );
			if ( leaving != 0 && Release( ride, leaving ) )
				ride.Script.Set( "VAR_LETMEOFF", 0 );
		}
	}

	// 005e5670: calls the head of the queue when there is room.
	private void Operate( NativeRide ride )
	{
		var capacity = ride.Script.Get( "VAR_CAPACITY" );
		if ( capacity < 1 )
		{
			Evict( ride );
			return;
		}

		if ( ride.Script.Get( "VAR_LETMEON" ) == 0 && ride.Script.Get( "VAR_ONRIDE" ) < capacity &&
			 (ride.Script.Get( "VAR_RUNNING" ) == 0 || ride.Settings.RunsContinuously) && ride.Called == 0 )
		{
			// 00619640 and 00619670.
			if ( ride.Queue.People.Count > 0 && Person( ride.Queue.People[0] ) is
				 { State: NativeVisitorState.InQueue, QueueIndex: 0 } head )
			{
				head.Called = true;
				ride.Called = head.Id;
			}

			return;
		}

		if ( ride.Called != 0 && Person( ride.Called )?.State != NativeVisitorState.Boarding )
			ride.Called = 0;
	}

	// 005e3cc0: a ride that stops running empties its queue, one person a turn.
	private void Evict( NativeRide ride )
	{
		if ( ride.Queue.People.Count == 0 )
			return;
		var head = Person( ride.Queue.People[0] );
		if ( head == null )
			ride.Queue.Remove( ride.Queue.People[0] );
		else if ( ride.Script.Get( "VAR_LETMEON" ) != head.Id && head.State == NativeVisitorState.Admitting )
			Aboard( ride, head );
		else
		{
			// 006197f0.
			if ( head.Id % 3 == 0 )
				Think( head, NativeThought.Angry );
			Unqueue( ride, head.Id );
			Dismiss( head );
		}
	}

	// 00619980: off the ride, onto the path at its exit.
	private bool Release( NativeRide ride, int id )
	{
		if ( Person( id ) is not { RideId: var on } person || on != ride.Id || person.State != NativeVisitorState.Riding )
			return true;
		if ( ride.Exit is not { } exit )
			return false;

		person.Walker.Teleport( ride.Appear ?? NativeVector.TileCentre( exit.X, exit.Y ) );
		person.PreviousPosition = person.Walker.Position;
		person.Landing = exit;
		Ridden( person, ride );
		person.State = NativeVisitorState.LeavingRide;
		return true;
	}

	// 006118d0 and the happiness part of 00612740 and 00611da0.
	private void Ridden( NativeVisitor person, NativeRide ride )
	{
		var ridden = person.Ridden;
		(ridden[0], ridden[1], ridden[2], ridden[3]) = (ride.Id, ridden[0], ridden[1], ridden[1]);
		Settle( person, ride );
	}

	/// <summary>The attraction is gone: everyone gives it up, riders where they boarded.</summary>
	public void RemoveRide( NativeRide ride )
	{
		foreach ( var person in _visitors.Where( person => person.RideId == ride.Id ) )
		{
			if ( person.State == NativeVisitorState.Riding )
			{
				person.Walker.Teleport( NativeVector.TileCentre( ride.Queue.Path.X, ride.Queue.Path.Y ) );
				person.PreviousPosition = person.Walker.Position;
			}

			Dismiss( person );
		}
	}

	// 00610080: the best attraction that scores at least 10 and can be walked to.
	private void ChooseRide( NativeVisitor person )
	{
		person.RideId = 0;
		var best = 0;
		foreach ( var ride in _park.Rides )
		{
			var score = Score( person, ride );
			if ( score < 10 || score < best || score == best && (_turn & 1) == 0 )
				continue;
			// 005dfc90.
			if ( !ride.Open || !ride.Queue.HasRoom || !Route( person, ride.Queue.Back ) )
				continue;
			person.RideId = ride.Id;
			best = score;
		}
	}

	// 006101e0.
	private int Score( NativeVisitor person, NativeRide ride )
	{
		var kinds = person.Ridden[0];
		if ( kinds != 0 && Ride( kinds )?.Settings.Kind == ride.Settings.Kind )
			return 0;

		var choice = _settings.Choice;
		var at = Cell( person );
		var back = ride.Queue.Back;
		var near = (at.X - back.X) * (at.X - back.X) + (at.Y - back.Y) * (at.Y - back.Y) < 9;
		var stall = ride.Settings.Stall;
		var toilet = stall?.Kind == StallKind.Toilet;
		var score = PersonCosScore.ScoreCore( new PersonCosCoreInput(
			at.X, at.Y, back.X, back.Y, 0, ride.Queue.People.Count, ride.Queue.Length, near,
			(byte)_settings.Types[person.Type].Excitement, (byte)ride.Excitement, ride.Excitement != 0,
			(byte)person.Thirst, (byte)Math.Clamp( stall?.Thirst ?? 0, 0, 100 ),
			(byte)person.Hunger, (byte)Math.Clamp( stall?.Hunger ?? 0, 0, 100 ),
			(byte)person.Toilet, (byte)person.Nausea, toilet ), choice.Weights ).Score;

		if ( ride.AgeDays <= choice.NewRideDays )
			score *= (uint)choice.NewRideMultiplier;
		var percentage = person.Generation switch
		{
			0 => ride.Settings.KidScorePercentage,
			1 => ride.Settings.ParentScorePercentage,
			_ => ride.Settings.GrandparentScorePercentage,
		};
		var result = (int)(score * (uint)percentage / 100);

		var ridden = person.Ridden;
		if ( ride.Id == ridden[0] )
			result /= 5;
		else if ( ride.Id == ridden[1] )
			result /= 4;
		else if ( ride.Id == ridden[2] )
			result /= 3;
		else if ( ride.Id == ridden[3] )
			result /= 2;

		var refused = person.Refused;
		for ( var i = 0; i < 4; i++ )
			if ( ride.Id == refused[i] )
				result /= i switch { 0 => 5, 1 => 4, 2 => 3, _ => 2 };
		return result;
	}

	// 00611d20.
	private static void Refuse( NativeVisitor person, NativeRide ride )
	{
		var refused = person.Refused;
		(refused[0], refused[1], refused[2], refused[3]) = (ride.Id, refused[0], refused[1], refused[1]);
		person.RideId = 0;
	}

	// 00616ac0.
	private void ToRide( NativeVisitor person )
	{
		var walk = Walk( person );
		if ( Ride( person.RideId ) is not { Open: true } ride || walk == 2 || walk != 0 && _park.Closed )
		{
			person.RideId = 0;
			Enter( person, NativeVisitorState.Deciding );
			return;
		}

		if ( walk != 0 )
			return;

		if ( Cell( person ) != ride.Queue.Back )
		{
			if ( !Route( person, ride.Queue.Back ) )
				Enter( person, NativeVisitorState.Deciding );
			return;
		}

		// Not traced: what 00617f80 does with an empty purse. Here the person turns away.
		if ( ride.Price > person.Cash )
			Think( person, NativeThought.Disliked );
		if ( !ride.Queue.HasRoom || ride.Price > person.Cash )
		{
			Enter( person, NativeVisitorState.Deciding );
			return;
		}

		if ( ride.Excitement != 0 && Math.Abs( _settings.Types[person.Type].Excitement - ride.Excitement ) > 44 )
		{
			Think( person, ride.Excitement < _settings.Types[person.Type].Excitement
				? NativeThought.Bored : NativeThought.Scared );
			Refuse( person, ride );
			person.LastChoice = 0;
			Enter( person, NativeVisitorState.Deciding );
		}
		else if ( ride.Tolerance <= ride.Queue.People.Count )
		{
			Think( person, NativeThought.QueueTooLong );
			Refuse( person, ride );
			Enter( person, NativeVisitorState.Deciding );
		}
		else
		{
			ride.Queue.Add( person.Id );
			if ( !GoToPlace( person, ride ) )
			{
				Unqueue( ride, person.Id );
				Dismiss( person );
			}
		}
	}

	// 00619530.
	private bool GoToPlace( NativeVisitor person, NativeRide ride )
	{
		var index = ride.Queue.People.ToList().IndexOf( person.Id );
		if ( index < 0 )
			return false;
		person.QueueIndex = index;
		if ( !person.Walker.SetDestination( ride.Queue.Place( index, _random.Next() ) ) )
			return false;
		Enter( person, NativeVisitorState.MovingUp );
		return true;
	}

	// 006176c0.
	private void InQueue( NativeVisitor person )
	{
		if ( Ride( person.RideId ) is not { } ride )
		{
			Dismiss( person );
			return;
		}

		if ( person.QueueIndex == 0 && person.Called )
		{
			if ( ride.Called != person.Id )
			{
				Quit( person, ride );
				return;
			}

			person.Called = false;
			Enter( person, NativeVisitorState.Boarding );
			return;
		}

		var index = ride.Queue.People.ToList().IndexOf( person.Id );
		if ( index < 0 )
		{
			Quit( person, ride );
			return;
		}

		if ( index == person.QueueIndex )
		{
			if ( ride.Tolerance < person.QueueIndex )
			{
				Think( person, NativeThought.QueueTooLong );
				Quit( person, ride );
				return;
			}
		}
		else if ( person.Shuffle == 0 || person.QueueIndex - index > 2 )
		{
			if ( !GoToPlace( person, ride ) )
			{
				Quit( person, ride );
				return;
			}
		}
		else
			person.Shuffle--;

		if ( _turn - person.LastEmote < 31 )
		{
			// Too long at one place, without even the patience to show it.
			if ( _turn > person.LastChoice + 100 )
			{
				Think( person, NativeThought.Bored );
				Quit( person, ride );
			}
			else if ( person.State == NativeVisitorState.InQueue )
				_random.Next();
			return;
		}

		var happiness = (int)person.Happiness;
		if ( happiness > 80 )
			Emote( person, CheerAct( person ) );
		else if ( happiness is >= 10 and < 20 )
			Emote( person, UpsetAct );
		else if ( happiness < 10 )
		{
			Think( person, NativeThought.Unhappy );
			Quit( person, ride );
		}
		else if ( (int)person.Toilet > 80 )
		{
			Think( person, NativeThought.NeedTheLoo );
			if ( ride.Settings.Stall?.Kind != StallKind.Toilet )
				Quit( person, ride );
		}
	}

	// 00617f80: onto the ride, then VAR_LETMEON names who got on (005e4420).
	private void Boarding( NativeVisitor person )
	{
		if ( Ride( person.RideId ) is not { } ride )
		{
			Dismiss( person );
			return;
		}

		if ( !person.Walker.StepTowards( ride.Stand ) )
			return;

		if ( ride.Open && ride.Script.Get( "VAR_LETMEON" ) == 0 )
		{
			ride.Called = 0;
			ride.Script.Set( "VAR_LETMEON", person.Id );
			Enter( person, NativeVisitorState.Admitting );
			// 005e7a00: the draw whether a side show is won; anything else always gives its turn.
			var draw = _random.Next() % 100;
			person.Won = ride.Settings.Stall is not { Kind: StallKind.Sideshow } show || draw <= show.WinChance;
			person.Owed = ride.Price;
			ride.Script.Set( "VAR_PARAM", person.Won ? 1 : 0 );
		}
		else if ( !GoToPlace( person, ride ) )
			Quit( person, ride );
	}

	// State 0x11: the script took the name.
	private void Admitting( NativeVisitor person )
	{
		if ( Ride( person.RideId ) is not { } ride )
			Dismiss( person );
		else if ( ride.Script.Get( "VAR_LETMEON" ) != person.Id )
			Aboard( ride, person );
	}

	private void Aboard( NativeRide ride, NativeVisitor person )
	{
		Unqueue( ride, person.Id );
		person.Walker.Leave();
		person.State = NativeVisitorState.Riding;
	}

	// 00618380: out of the exit tile onto the path beside it.
	private void LeavingRide( NativeVisitor person )
	{
		if ( !person.Walker.StepTowards( NativeVector.TileCentre( person.Landing.X, person.Landing.Y ) ) )
			return;
		person.RideId = 0;
		Enter( person, NativeVisitorState.Deciding );
		Emote( person );
	}

	// 005e0100.
	private static void Unqueue( NativeRide ride, int id )
	{
		if ( ride.Script.Get( "VAR_LETMEON" ) == id )
			ride.Script.Set( "VAR_LETMEON", 0 );
		ride.Queue.Remove( id );
		if ( ride.Called == id )
			ride.Called = 0;
	}

	// 00619700: a person who gives up grumbles, one in eight aloud.
	private void Quit( NativeVisitor person, NativeRide ride )
	{
		if ( (person.Id & 7) == 0 )
			_park.Voice( person, 0x80 );
		Unqueue( ride, person.Id );
		Dismiss( person );
	}

	// 00619700.
	private void Dismiss( NativeVisitor person )
	{
		person.Called = false;
		person.RideId = 0;
		person.QueueIndex = 0;
		Enter( person, NativeVisitorState.Deciding );
	}
}
