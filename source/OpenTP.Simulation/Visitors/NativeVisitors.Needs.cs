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
/// Not ported: the weather tick, umbrellas, and the special
/// ingredient of food.
/// </remarks>
public sealed partial class NativeVisitors
{
	public bool CollectIncSideshowRatings { get; init; }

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
		// 005d8c80: a stink bomb is region 5, not a common piece of litter.
		if ( _litter.TryGetValue( cell, out int mark ) && mark != Stinkbomb )
			Cheer( person, -1 );
		if ( _settings.Pranks != null ) SmellStinkbombs( person, cell );
		Cheer( person, EntertainmentAt( cell ) );

		if ( (_turn & 15) == 0 )
		{
			var before = (int)person.Toilet;
			person.Toilet = Bound( person.Toilet + 1 );
			if ( before < 0x5f && (int)person.Toilet >= 0x5f )
				Think( person, NativeThought.NeedTheLoo );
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

		// One time in ten the person's state of mind comes out.
		if ( _random.Next() % 10 == 0 &&
			 NativeThought.Mood( person, Mess( cell ), _settings.Thoughts ) is var mood && mood != 0 )
		{
			// One person in sixteen says so.
			if ( mood == NativeThought.NeedTheLoo && (person.Id & 0xf) == 0 )
				_park.Voice( person, 0x85 );
			Think( person, mood );
		}

		// 00619e63..00619eb6 follows the mood draw. Tick() skips riders.
		if ( person.Balloon is { } held && _map.TileAt( cell.X, cell.Y ).Type is 0 or 1 or 3 or 9 or 10 )
		{
			if ( held.Life == 1 ) ReleaseBalloon( person );
			else person.Balloon = held with { Life = held.Life - 1 };
		}
	}

	// 00613d00: a normal expiry does not drop litter.
	private void ReleaseBalloon( NativeVisitor person )
	{
		person.Balloon = null;
		Cheer( person, -_settings.MediumHappinessChange );
	}

	// 005b1690 counts over a square of four tiles around: the litter against the path tiles.
	private float Mess( NativeCell at )
	{
		int littered = 0, paths = 0;
		for ( var x = Math.Max( 0, at.X - 4 ); x <= Math.Min( Size - 1, at.X + 4 ); x++ )
		for ( var y = Math.Max( 0, at.Y - 4 ); y <= Math.Min( Size - 1, at.Y + 4 ); y++ )
		{
			if ( _map.TileAt( x, y ).Type != 1 )
				continue;
			paths++;
			if ( _litter.ContainsKey( new NativeCell( (byte)x, (byte)y ) ) )
				littered++;
		}

		return paths == 0 ? 0 : (float)littered / paths;
	}

	// 00614a40, before anything else is decided.
	private bool BeSickOrDropLitter( NativeVisitor person, uint roll )
	{
		if ( (int)person.Nausea == 100 && roll % 3 == 0 )
		{
			Emote( person, SickAct );
			_park.Voice( person, 0xcc );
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
			// 006126d0: the money is heard changing hands.
			_park.Voice( person, 0xd0 );
			person.Owed = 0;
		}

		// 006118d0 counts what kind of thing was tried.
		if ( stall == null )
			person.RidesTried++;
		else if ( stall.Kind == StallKind.Shop )
			person.Purchases++;
		else if ( stall.Kind == StallKind.Sideshow )
			person.SideshowsTried++;

		if ( stall is { Kind: StallKind.Sideshow } && !person.Won )
		{
			if ( CollectIncSideshowRatings ) ride.Ratings.RecordUnrated();
			Think( person, NativeThought.Disliked );
			Cheer( person, -_settings.SmallHappinessChange );
			ride.Served( person.Happiness );
			return;
		}

		var before = person.Happiness;
		if ( stall is { Kind: StallKind.Sideshow } )
			person.PrizesWon++;
		int satisfaction = ApplyExcitement( person, ride ) + ride.Settings.HappinessEffect;
		if ( stall == null || CollectIncSideshowRatings && stall.Kind == StallKind.Sideshow )
			ride.Ratings.Record( satisfaction );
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
					if ( ride.Settings.IncAppearanceEffect == 1 )
					{
						// 006130b2..0061315a. The second draw belongs to the
						// goods quality check, even for the default quality 50.
						person.Balloon = NativeBalloon.Issue( _random.Next() );
						_random.Next();
					}
					else if ( ride.Settings.IncAppearanceEffect == 2 )
						SettleCostume( person );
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

		// 00612889 and 00613448..0061356e. The walker is at the door, before
		// the exit step. Only a missing link resets +0x208 on a failed offer.
		if ( ride.PhotoBoothId == 0 )
			person.PhotoTargetId = 0;
		else if ( Ride( ride.PhotoBoothId ) is { Queue.Length: > 0 } booth &&
			_settings.PhotoScore( Cell( person ), booth.Queue.Back, satisfaction ) > _settings.PhotoThreshold )
			person.PhotoTargetId = booth.Id;

		// A shop's change also weighs the quality and portion, which are not ported.
		if ( stall is not { Kind: StallKind.Shop or StallKind.Toilet } )
			React( person, person.Happiness - before );
		ride.Served( person.Happiness );
	}

	// The end of 00612740: what the change in happiness brings to mind, against
	// PeepInfo.HappyDiffForVGood (24), Good (14), Poor (5) and VPoor (1).
	private void React( NativeVisitor person, float change )
	{
		if ( change > 14 )
		{
			Think( person, NativeThought.Great );
			if ( change > 24 )
				Say( person, CheerAct( person ) );
		}
		else if ( change < 5 )
		{
			Think( person, NativeThought.Disliked );
			if ( change < 1 )
				Say( person, SadAct );
		}
	}

	// 00612740, the toilet branch, and 005e78e0.
	private void UseToilet( NativeVisitor person, NativeRide toilet )
	{
		if ( _settings.Pranks is { } rules ) SufferToiletPrank( person, toilet, rules );
		var need = (int)person.Toilet;
		if ( person.ToiletPrank )
		{
			// 0061326f..006132da. The trap waits for whoever comes next.
			toilet.PrankedBy = person.Id;
			person.ToiletPrank = false;
			Cheer( person, 1 );
			Think( person, NativeThought.Mischief );
		}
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
	private int ApplyExcitement( NativeVisitor person, NativeRide ride )
	{
		var excitement = ride.Excitement;
		if ( excitement == 0 )
			return 0;
		var choice = _settings.Choice;
		var off = Math.Abs( _settings.Types[person.Type].Excitement - excitement );
		int bonus = off < choice.PerfectMatch ? choice.PerfectRide
			: off < choice.GoodMatch ? choice.GoodRide
			: off < choice.OkMatch ? choice.OkRide : 0;
		Cheer( person, bonus );
		// A full stomach turns more easily.
		person.Nausea = Bound( person.Nausea +
			(100 - (int)person.Hunger) / 20 * (excitement / Math.Max( 1, RideVomitDivisor )) );
		return bonus;
	}
}
