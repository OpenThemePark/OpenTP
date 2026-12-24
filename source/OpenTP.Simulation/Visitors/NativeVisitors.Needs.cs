using System;
using System.Collections.Generic;
using System.Linq;
using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

/// <summary>
/// Needs, what a purchase does and litter: the cell effect tick at 00619b50, the settlement
/// at 006118d0 with 00612740 and 00611da0, and the bin states of 00614a40 and 00616f10.
/// </summary>
/// <remarks>
/// Not ported: the weather tick, pranks, thought bubbles, balloons and other items in hand,
/// and the special ingredient of food.
/// </remarks>
public sealed partial class NativeVisitors
{
	/// <summary>PeepInfo.RideVomitDivisor in Standard.sam.</summary>
	public int RideVomitDivisor { get; set; } = 10;

	private readonly Dictionary<NativeCell, int> _litter = [];

	/// <summary>Litter on the paths: the tile and its kind (7 is vomit).</summary>
	public IReadOnlyDictionary<NativeCell, int> Litter => _litter;

	private void Drop( NativeCell cell, int kind ) => _litter.TryAdd( cell, kind );

	private static float Bound( float value ) => Math.Clamp( value, 0, 100 );

	// 00619b50: every fourth turn of a person, and their needs on the sixteenth.
	private void NeedTick( NativeVisitor person )
	{
		if ( (person.Id & 3) != (_turn & 3) )
			return;

		var cell = Cell( person );
		if ( _litter.ContainsKey( cell ) )
			Cheer( person, -1 );
		Cheer( person, EntertainmentAt( cell ) );

		if ( (_turn & 15) == 0 )
		{
			person.Toilet = Bound( person.Toilet + 1 );
			person.Hunger = Bound( person.Hunger + 2 );
			person.Thirst = Bound( person.Thirst + 2 );
		}

		if ( (int)person.Nausea == 100 )
			Cheer( person, -1 );
		if ( (int)person.Hunger == 100 )
			Cheer( person, -1 );
		if ( (int)person.Thirst == 100 )
			Cheer( person, -1 );
		if ( person.Toilet > 80 )
		{
			Cheer( person, -1 );
			if ( (int)person.Toilet == 100 )
				Cheer( person, -1 );
		}
	}

	// 00614a40, before anything else is decided.
	private bool BeSickOrDropLitter( NativeVisitor person, uint roll )
	{
		if ( (int)person.Nausea == 100 && roll % 3 == 0 )
		{
			Emote( person );
			Drop( Cell( person ), 7 );
			person.Nausea = 0;
			return true;
		}

		if ( person.Litter <= 89 || (_random.Next() & 3) != 0 )
			return false;

		// A bin within three tiles, else it goes on the floor.
		var here = Cell( person );
		var bin = _park.Bins
			.Where( cell => Math.Abs( cell.X - here.X ) <= 3 && Math.Abs( cell.Y - here.Y ) <= 3 )
			.OrderBy( cell => Math.Abs( cell.X - here.X ) + Math.Abs( cell.Y - here.Y ) )
			.Cast<NativeCell?>().FirstOrDefault();
		if ( bin is { } target && Route( person, target ) )
		{
			person.Landing = target;
			person.State = NativeVisitorState.ToBin;
			return true;
		}

		Drop( here, (int)(_random.Next() % 5) + 1 );
		person.Litter = 0;
		return false;
	}

	// State 9.
	private void ToBin( NativeVisitor person )
	{
		var walk = Walk( person );
		if ( walk == 1 )
			return;
		if ( walk == 2 )
			Drop( Cell( person ), (int)(_random.Next() % 5) + 1 );
		person.Litter = 0;
		Enter( person, NativeVisitorState.Deciding );
	}

	// 006118d0: pay, then what the visit did.
	private void Settle( NativeVisitor person, NativeRide ride )
	{
		var stall = ride.Settings.Stall;
		if ( person.Owed > 0 )
		{
			person.Cash -= person.Owed;
			person.Spent += person.Owed;
			ride.Takings += person.Owed;
			_park.CollectSale( person.Owed, stall?.CostOfGoods ?? 0 );
			person.Owed = 0;
		}

		if ( stall is { Kind: StallKind.Sideshow } && !person.Won )
		{
			Cheer( person, -_settings.SmallHappinessChange );
			ride.Served( person.Happiness );
			return;
		}

		ApplyExcitement( person, ride );
		Cheer( person, ride.Settings.HappinessEffect );
		if ( stall != null )
		{
			person.Nausea = Bound( person.Nausea + stall.Vomit );
			switch ( stall.Kind )
			{
				case StallKind.Shop:
					person.Thirst = Bound( person.Thirst - stall.Thirst );
					person.Hunger = Bound( person.Hunger - stall.Hunger );
					person.Litter = Bound( person.Litter + stall.Litter );
					person.Toilet = Bound( person.Toilet + stall.ToiletNeed );
					break;
				case StallKind.Sideshow when stall.Prize > 0 && ride.Price > 0:
					Cheer( person, (int)(Math.Log2( (double)stall.Prize / ride.Price ) * 15) );
					_park.PayPrize( stall.Prize );
					break;
				case StallKind.Toilet:
					UseToilet( person, ride );
					break;
			}
		}

		ride.Served( person.Happiness );
	}

	// 00612740, the toilet branch, and 005e78e0.
	private void UseToilet( NativeVisitor person, NativeRide toilet )
	{
		var need = (int)person.Toilet;
		if ( (int)person.Nausea > 90 )
		{
			person.Nausea = 0;
			Cheer( person, -50 );
		}
		else
			Cheer( person, toilet.Dirty ? -20 : need / 2 );
		person.Toilet = 0;
		toilet.Cleanliness = Bound( toilet.Cleanliness - need * 0.05f );
	}

	// 00611da0.
	private void ApplyExcitement( NativeVisitor person, NativeRide ride )
	{
		var excitement = ride.Excitement;
		if ( excitement == 0 )
			return;
		var choice = _settings.Choice;
		var off = Math.Abs( _settings.Types[person.Type].Excitement - excitement );
		Cheer( person, off < choice.PerfectMatch ? choice.PerfectRide
			: off < choice.GoodMatch ? choice.GoodRide
			: off < choice.OkMatch ? choice.OkRide : 0 );
		// A full stomach turns more easily.
		person.Nausea = Bound( person.Nausea +
			(100 - (int)person.Hunger) / 20 * (excitement / Math.Max( 1, RideVomitDivisor )) );
	}
}
