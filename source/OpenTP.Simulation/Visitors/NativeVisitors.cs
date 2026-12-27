using System;
using System.Collections.Generic;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

/// <summary>
/// The visitors of one park: the states of the person dispatcher at 00619ff0 from the bus
/// stop to the gate, about the paths, on the rides and back.
/// </summary>
public sealed partial class NativeVisitors
{
	private const int Size = NativeTileEdges.MapSize;

	private readonly NativeParkMap _map;
	private readonly VisitorSettings _settings;
	private readonly VisitorLayout _layout;
	private readonly IReadOnlyList<int> _spriteVariants;
	private readonly INativeVisitorPark _park;
	private IParkMapRandom _random;
	private readonly NativeCrowd _crowd = new();
	private readonly List<NativeVisitor> _visitors = [];
	private readonly Dictionary<NativeWalker, NativeVisitor> _byWalker = [];
	private int _nextId = 1;
	private uint _turn;

	/// <param name="spriteVariants">Sprite sheets of kids, parents and grandparents.</param>
	public NativeVisitors( NativeParkMap map, VisitorSettings settings, VisitorLayout layout,
		IReadOnlyList<int> spriteVariants, INativeVisitorPark park, IParkMapRandom random )
	{
		_map = map;
		_settings = settings;
		_layout = layout;
		_spriteVariants = spriteVariants;
		_park = park;
		_random = random;
	}

	public IReadOnlyList<NativeVisitor> All => _visitors;

	// 0064fcb1..0064fcf6: only an unspecified transport consumes a draw
	// from ParkMap+0x1eab3c. The caller has already ruled out a running vehicle.
	public int ChooseTransport( int requested )
		=> requested == 0 ? 1 + (int)(_random.Next() % 3) : requested;

	/// <summary>006503f0: the first person on the drop off tile is waiting to be taken home.</summary>
	public bool SomeoneWaitsForTransport
		=> Head( _layout.BusStops[0] ) is { State: NativeVisitorState.AtBusStop };

	/// <summary>Game.exe:0060c3f0, a person leaving the vehicle at its drop off tile.</summary>
	public NativeVisitor Spawn( int stop = 0 )
	{
		var drop = _layout.BusStops[stop];
		var walker = new NativeWalker( _map, _crowd, NativeVector.TileCentre( drop.X, drop.Y ), 0 );
		var visitor = new NativeVisitor( _nextId++, walker ) { Happiness = 50 };
		_visitors.Add( visitor );
		_byWalker.Add( walker, visitor );

		// 00608f00 draws the animation pace.
		_random.Next();
		var spread = _settings.ExitLevelVar;
		visitor.ExitLevel = _settings.ExitLevel + (spread == 0 ? 0 : (int)(_random.Next() % (uint)(spread * 2)) - spread);

		// World defines eight child profiles. Inc defines eight per generation.
		var perGeneration = _settings.Types.Count == 8 ? 8 : _settings.Types.Count / 3;
		var index = (int)(_random.Next() % (uint)perGeneration);
		var roll = (int)(_random.Next() % 100);
		var kids = _settings.PercentageOfKids;
		var parents = kids + _settings.PercentageOfParents;
		visitor.Generation = roll < kids ? 0 : roll < parents ? 1
			: roll < parents + _settings.PercentageOfGrandparents ? 2 : index;
		visitor.Type = perGeneration * visitor.Generation + index;
		visitor.PreferredExcitement = _settings.Types[visitor.Type].Excitement;

		var cashSpread = _settings.StartingCashVarPc;
		var percent = (int)(_random.Next() % (uint)(cashSpread * 2 + 1)) - cashSpread + 100;
		visitor.Cash = Math.Max( 0, percent * _settings.Types[visitor.Type].StartingCash / 100 );

		visitor.Thirst = _random.Next() % 50;
		visitor.Hunger = _random.Next() % 50;
		visitor.Toilet = _random.Next() % 30;
		// 0060c7c2..0060c82c. The second draw is used even if no prank is assigned.
		_random.Next();
		uint prankRoll = _random.Next();
		if ( _settings.Pranks != null )
			visitor.Prank = IncPrankSettings.Assign( visitor.Generation, visitor.Id, prankRoll, _settings.PrankeryLikelihood );
		visitor.SpriteVariant = (int)((_random.Next() >> 2) % (uint)Math.Max( 1, _spriteVariants[visitor.Generation] ));

		// The crossing side is drawn and not used.
		_random.Next();
		_random.Next();
		var booths = _layout.Booths.Count;
		var booth = visitor.Id % booths;
		for ( var tried = 0; tried < booths; tried++ )
		{
			if ( Route( visitor, _layout.Booths[booth] ) )
				break;
			booth ^= 1;
		}

		visitor.State = NativeVisitorState.ToBooth;
		return visitor;
	}

	/// <summary>Puts a person inside the park as one who has paid, for the debug menu.</summary>
	public void Admit( NativeVisitor visitor, NativeCell tile )
	{
		visitor.Walker.Teleport( Centre( tile ) );
		visitor.Walker.Mode = 0;
		visitor.PreviousPosition = visitor.Walker.Position;
		visitor.Paid = true;
		visitor.State = NativeVisitorState.Deciding;
	}

	/// <summary>One park turn of every person.</summary>
	public void Tick( uint turn )
	{
		_turn = turn;
		TickRides();
		TickStaff();
		foreach ( var visitor in _visitors.ToArray() )
		{
			visitor.PreviousPosition = visitor.Walker.Position;
			// 00619b50 runs before the states, for those on their feet.
			if ( visitor.State != NativeVisitorState.Riding )
				NeedTick( visitor );
			NativeThought.Expire( visitor, _turn );
			Update( visitor );
		}
	}

	private void Update( NativeVisitor visitor )
	{
		switch ( visitor.State )
		{
			case NativeVisitorState.ToBooth:
				ToBooth( visitor );
				break;
			case NativeVisitorState.Admitted:
				Admitted( visitor );
				break;
			case NativeVisitorState.AtBooth:
				AtBooth( visitor );
				break;
			case NativeVisitorState.Entering:
				Entering( visitor );
				break;
			case NativeVisitorState.Deciding:
				Deciding( visitor );
				break;
			case NativeVisitorState.Escorted:
				// 0061a317..0061a376. A fired guard cannot leave someone detained.
				if ( !_staff.Any( g => g.State == NativeStaffState.Escorting && g.Suspect == visitor.Id ) )
					Remove( visitor );
				break;
			case NativeVisitorState.Wandering:
				// A finished walk may go straight on.
				if ( Walk( visitor ) != 1 &&
					 !((_random.Next() & 3) == 0 && RandomDestination( visitor.Walker )) )
					visitor.State = NativeVisitorState.Deciding;
				break;
			case NativeVisitorState.Emote:
				if ( _turn > visitor.LastEmote + 10 )
					Enter( visitor, visitor.BeforeEmote );
				break;
			case NativeVisitorState.ToBin:
				ToBin( visitor );
				break;
			case NativeVisitorState.ToBinFire:
			case NativeVisitorState.ToPlantFire:
				ToFire( visitor );
				break;
			case NativeVisitorState.Whingeing:
			case NativeVisitorState.SpreadingRumours:
				Complain( visitor );
				break;
			case NativeVisitorState.Upset:
				// 0061a2c8.
				if ( --visitor.UpsetTurns > 0 ) Cheer( visitor, -1 );
				else Enter( visitor, NativeVisitorState.Deciding );
				break;
			case NativeVisitorState.ToRide:
				ToRide( visitor );
				break;
			case NativeVisitorState.MovingUp:
				if ( Walk( visitor ) != 1 )
					Enter( visitor, NativeVisitorState.InQueue );
				break;
			case NativeVisitorState.InQueue:
				InQueue( visitor );
				break;
			case NativeVisitorState.Boarding:
				Boarding( visitor );
				break;
			case NativeVisitorState.Admitting:
				Admitting( visitor );
				break;
			case NativeVisitorState.LeavingRide:
				LeavingRide( visitor );
				break;
			case NativeVisitorState.Leaving:
				Leaving( visitor );
				break;
			case NativeVisitorState.AtBusStop:
				AtBusStop( visitor );
				break;
		}
	}

	// 0061a540, the part of entering a state that the ported states read.
	private void Enter( NativeVisitor visitor, NativeVisitorState state )
	{
		visitor.State = state;
		if ( state == NativeVisitorState.Admitted )
			visitor.Wait = (int)(_random.Next() % 150) + 200;
		if ( state == NativeVisitorState.InQueue )
		{
			visitor.LastChoice = _turn;
			visitor.Shuffle = (int)(visitor.QueueIndex * ShufflePerPlace);
		}
	}

	// 00615a80.
	private void ToBooth( NativeVisitor visitor )
	{
		var hurry = !_park.OtherTransportRunning && _park.TransportPhase == 3;
		visitor.Running = hurry || (visitor.Id & 3) == 0;
		if ( Walk( visitor ) == 0 )
			Enter( visitor, _park.Closed ? NativeVisitorState.Admitted : NativeVisitorState.AtBooth );
	}

	// 00615e90.
	private void AtBooth( NativeVisitor visitor )
	{
		if ( visitor.Wait != 0 )
		{
			visitor.Wait--;
			return;
		}

		var fee = _park.AdmissionFee;
		var verdict = Judge( _park.Score, fee, _random.Next(), _settings );
		switch ( verdict )
		{
			case AdmissionVerdict.FarTooExpensive:
				Think( visitor, NativeThought.Disliked );
				GiveUp( visitor );
				break;
			case AdmissionVerdict.Expensive:
				visitor.Wait = (int)(_random.Next() % 50) + 50;
				Think( visitor, NativeThought.Disliked );
				Cheer( visitor, -_settings.MediumHappinessChange );
				if ( (int)visitor.Happiness == 0 )
					GiveUp( visitor );
				break;
			default:
				if ( verdict == AdmissionVerdict.Cheap )
					Cheer( visitor, _settings.MediumHappinessChange );
				_park.CollectAdmission();
				visitor.Paid = true;
				visitor.Spent += fee;
				Enter( visitor, NativeVisitorState.Admitted );
				break;
		}
	}

	/// <summary>Game.exe:006157d0, the admission fee against what the park seems worth.</summary>
	public static AdmissionVerdict Judge( int score, int fee, uint roll, VisitorSettings settings )
	{
		var divisor = (uint)settings.ExcitementToCostDivisor;
		var least = (uint)settings.MinimumEntryFee;
		var worth = (uint)score / (roll % ((divisor >> 1) + 1) + divisor) + least;
		var asked = (uint)fee;
		if ( worth <= least && asked <= least )
			return AdmissionVerdict.Fair;

		if ( (double)worth * settings.AveragePriceMultiplier <= asked )
			return asked < (double)worth * settings.ExpensivePriceMultiplier
				? AdmissionVerdict.Expensive : AdmissionVerdict.FarTooExpensive;

		return asked <= (double)worth * settings.CheapPriceMultiplier
			? AdmissionVerdict.Cheap : AdmissionVerdict.Fair;
	}

	// 00615b40.
	private void Admitted( NativeVisitor visitor )
	{
		if ( !_park.Closed && _park.GatesOpen )
		{
			if ( !visitor.Paid )
			{
				var count = _layout.Booths.Count;
				var booth = visitor.Id % count;
				for ( var tried = 0; tried < count; tried++ )
				{
					if ( At( visitor, _layout.Booths[booth] ) )
					{
						Route( visitor, _layout.Booths[booth] );
						break;
					}

					booth ^= 1;
				}

				visitor.Wait = 0;
				Enter( visitor, NativeVisitorState.ToBooth );
			}
			else if ( Head( Cell( visitor ) ) == visitor )
			{
				Route( visitor, _layout.Entrances[(int)(_random.Next() & 1)] );
				Enter( visitor, NativeVisitorState.Entering );
			}
		}
		else if ( visitor.Wait == 0 )
			GiveUp( visitor );
		else
			visitor.Wait--;
	}

	// 00616790.
	private void Entering( NativeVisitor visitor )
	{
		if ( _park.Closed || !_park.GatesOpen )
		{
			var booth = visitor.Id % _layout.Booths.Count;
			for ( var index = 0; index < _layout.Booths.Count; index++ )
			{
				if ( !At( visitor, _layout.Booths[index] ) )
					continue;
				if ( Route( visitor, _layout.Booths[booth] ) )
					break;
				booth ^= 1;
			}

			Enter( visitor, NativeVisitorState.Admitted );
		}
		else if ( Walk( visitor ) == 0 )
			Enter( visitor, NativeVisitorState.Deciding );
	}

	// 00614a40.
	private void Deciding( NativeVisitor visitor )
	{
		var roll = _random.Next();
		if ( BeSickOrDropLitter( visitor, roll ) )
			return;

		if ( _turn - visitor.LastEmote > 100 && (int)visitor.Happiness > 80 )
		{
			Emote( visitor, CheerAct( visitor ) );
			return;
		}

		if ( (int)visitor.Happiness == 0 || visitor.ExitLevel < 1 || _park.Closed )
		{
			Cheer( visitor, -_settings.BigHappinessChange );
			Leave( visitor );
			visitor.State = NativeVisitorState.Leaving;
		}

		// 00614e56 and 0061523f reuse the same decision draw.
		if ( visitor.Prank != 0 && _settings.Pranks is { } pranks && PrankDecision( visitor, roll, pranks ) )
			return;

		switch ( roll & 3 )
		{
			case 0 or 2:
				if ( visitor.LastChoice + 30 >= _turn )
					break;
				ChooseRide( visitor );
				if ( visitor.RideId != 0 )
				{
					Enter( visitor, NativeVisitorState.ToRide );
					break;
				}

				// Nothing to ride: the visitor is bored.
				Emote( visitor, UpsetAct );
				Cheer( visitor, -_settings.SmallHappinessChange );
				visitor.LastChoice = _turn;
				break;
			case 1:
				if ( RandomDestination( visitor.Walker ) )
					Enter( visitor, NativeVisitorState.Wandering );
				else
				{
					Think( visitor, NativeThought.Lost );
					visitor.LastChoice = _turn;
				}

				break;
		}
	}

	private const int UpsetAct = 4, SadAct = 10, SickAct = 12;

	// 0060cdd0: the cheer of each kind of person (acts 5 to 9).
	private static int CheerAct( NativeVisitor visitor )
		=> visitor.Generation == 0 ? 5 : visitor.Generation == 1 ? 6 : 8;

	private void Think( NativeVisitor visitor, int thought ) => NativeThought.Think( visitor, thought, _turn );

	// 0060fb30: one person in three is heard.
	private void Say( NativeVisitor visitor, int act )
	{
		var sound = act switch { UpsetAct => 0x7e, >= 5 and <= 9 => 0x4d, SadAct => 0xd5, _ => 0 };
		if ( sound != 0 && visitor.Id % 3 == 0 )
			_park.Voice( visitor, sound );
	}

	private void Emote( NativeVisitor visitor, int act = 0 )
	{
		Say( visitor, act );
		visitor.BeforeEmote = visitor.State;
		visitor.LastEmote = _turn;
		visitor.State = NativeVisitorState.Emote;
	}

	// 00618620.
	private void Leaving( NativeVisitor visitor )
	{
		if ( visitor.ExitLevel > 0 && (int)visitor.Happiness != 0 && !_park.Closed && OnWalkway( visitor ) )
		{
			visitor.Walker.Mode = 0;
			Enter( visitor, NativeVisitorState.Deciding );
			return;
		}

		var walk = Walk( visitor );
		if ( walk == 0 )
			visitor.State = NativeVisitorState.AtBusStop;
		else if ( walk == 2 )
			Leave( visitor );
	}

	// 00618790.
	private void AtBusStop( NativeVisitor visitor )
	{
		var phase = _park.TransportPhase;
		if ( phase == 4 )
		{
			Remove( visitor );
			return;
		}

		if ( phase is not (1 or 2 or 3) )
			return;

		var drop = _layout.BusStops[0];
		var beside = new NativeCell( (byte)(drop.X + 1), drop.Y );
		if ( At( visitor, drop ) || At( visitor, beside ) )
			return;

		var tile = (_random.Next() & 1) == 0 ? drop : beside;
		RouteWithin( visitor, tile );
		visitor.State = NativeVisitorState.Leaving;
	}

	private void Remove( NativeVisitor visitor )
	{
		foreach ( var ride in _park.Rides )
			ride.Queue.Remove( visitor.Id );
		visitor.Walker.Leave();
		_byWalker.Remove( visitor.Walker );
		_visitors.Remove( visitor );
		// 005d3493..005d34af. A deleted visitor no longer has a chase target.
		foreach ( var guard in _staff )
			if ( guard.Suspect == visitor.Id ) guard.Suspect = 0;
	}

	private void GiveUp( NativeVisitor visitor )
	{
		Leave( visitor );
		visitor.State = NativeVisitorState.Leaving;
		visitor.ExitLevel = 0;
	}

	// 00615d50 and the retry of its callers: home, ignoring the park rules if need be.
	private void Leave( NativeVisitor visitor )
	{
		if ( RouteWithin( visitor, _layout.BusStops[0] ) )
			return;
		visitor.Walker.Mode = 1;
		RouteWithin( visitor, _layout.BusStops[0] );
	}

	private bool RouteWithin( NativeVisitor visitor, NativeCell tile )
	{
		var x = (int)(_random.Next() & 0xff);
		var y = (int)(_random.Next() & 0xff);
		return visitor.Walker.SetDestination( new NativeVector( (tile.X << 8 | x) << 8, (tile.Y << 8 | y) << 8 ) );
	}

	private static bool Route( NativeVisitor visitor, NativeCell tile )
		=> visitor.Walker.SetDestination( NativeVector.TileCentre( tile.X, tile.Y ) );

	// 0060b460: 2 the route failed, 0 arrived, 1 walking.
	private static int Walk( NativeVisitor visitor )
	{
		visitor.Walker.Step();
		if ( visitor.Walker.Failed )
			return 2;
		return visitor.Walker.Progress() == 0x10000 ? 0 : 1;
	}

	private static void Cheer( NativeVisitor visitor, int change )
		=> visitor.Happiness = Math.Clamp( visitor.Happiness + change, 0, 100 );

	private static NativeCell Cell( NativeVisitor visitor )
		=> new( (byte)(visitor.Walker.Position.X >> 16), (byte)(visitor.Walker.Position.Y >> 16) );

	private static NativeCell CellOf( NativeWalker walker )
		=> new( (byte)(walker.Position.X >> 16), (byte)(walker.Position.Y >> 16) );

	private static NativeVector Centre( NativeCell cell ) => NativeVector.TileCentre( cell.X, cell.Y );

	private static bool At( NativeVisitor visitor, NativeCell tile ) => Cell( visitor ) == tile;

	private NativeVisitor? Head( NativeCell tile )
	{
		var chain = _crowd.At( tile.X, tile.Y );
		return chain.Count == 0 ? null : _byWalker[chain[0]];
	}

	// 0060be00.
	private bool OnWalkway( NativeVisitor visitor )
	{
		var cell = Cell( visitor );
		return _map.TileAt( cell.X, cell.Y ).Type is 1 or 3 or 9 or 10;
	}

	/// <summary>Game.exe:00609f70: a few junctions along the paths, or the nearest path.</summary>
	private bool RandomDestination( NativeWalker walker )
	{
		var steps = (int)(_random.Next() % 5);
		var home = CellOf( walker );
		if ( (_map.TileAt( home.X, home.Y ).Connections & 0x55) == 0 )
			return FindPath( walker, home );

		var here = home;
		var back = -1;
		var neighbours = new NativeCell?[4];
		bool again;
		do
		{
			var tile = _map.TileAt( here.X, here.Y );
			// Order of the original: south, east, north, west.
			for ( var side = 0; side < 4; side++ )
			{
				var direction = (6 - side) % 4;
				var x = here.X + NativeTileEdges.DeltaX( direction );
				var y = here.Y + NativeTileEdges.DeltaY( direction );
				NativeCell? next = (tile.Connections & 1 << direction * 2) != 0 && x is >= 0 and < Size && y is >= 0 and < Size
					? new NativeCell( (byte)x, (byte)y ) : null;
				if ( next is { } cell )
				{
					var type = _map.TileAt( cell.X, cell.Y ).Type;
					// A path does not lead into a queue, and no one walks into an exit.
					if ( tile.Type == 1 && type is 3 or 9 || type == 10 )
						next = null;
				}

				neighbours[side] = next;
			}

			if ( tile.Type == 3 )
			{
				var side = tile.ExitDirection switch { 0x01 => 2, 0x10 => 0, 0x04 => 1, 0x40 => 3, _ => -1 };
				if ( side >= 0 )
					neighbours[side] = null;
			}

			var open = 0;
			var chosen = -1;
			for ( var side = 0; side < 4; side++ )
			{
				if ( neighbours[side] == null )
					continue;
				open++;
				if ( chosen < 0 )
					chosen = side;
			}

			if ( open == 0 )
				return false;
			if ( open > 1 )
			{
				var first = (int)(_random.Next() & 3);
				var turns = first;
				chosen = first;
				while ( turns < first + 4 && (neighbours[chosen] == null || chosen == back) )
					chosen = ++turns & 3;
			}

			back = (chosen - 2) & 3;
			here = neighbours[chosen]!.Value;
			if ( here == home && steps == 0 )
				steps = 1;
			again = steps != 0;
			steps--;
		}
		while ( again );

		var fineX = Math.Clamp( (int)(_random.Next() & 0x7f), 5, 0x7b );
		var fineY = Math.Clamp( (int)(_random.Next() & 0x7f), 5, 0x7b );
		return walker.SetDestination(
			new NativeVector( (here.X << 8 | fineX) << 8, (here.Y << 8 | fineY) << 8 ) );
	}

	// Off the paths: eight rays of four tiles, then five tiles near by.
	private bool FindPath( NativeWalker walker, NativeCell home )
	{
		ReadOnlySpan<(int X, int Y)> rays = [(0, 0), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0), (-1, 1)];
		foreach ( var (dx, dy) in rays )
		for ( var reach = 0; reach < 4; reach++ )
		{
			int x = home.X + dx * reach, y = home.Y + dy * reach;
			if ( x is >= 0 and < Size && y is >= 0 and < Size && _map.TileAt( x, y ).Type == 1 &&
				 walker.SetDestination( Centre( new NativeCell( (byte)x, (byte)y ) ) ) )
				return true;
		}

		for ( var tried = 0; tried < 5; tried++ )
		{
			var x = home.X + (int)(_random.Next() % 11) - 5;
			var y = home.Y + (int)(_random.Next() % 11) - 5;
			if ( x is >= 0 and < Size && y is >= 0 and < Size && walker.SetDestination( Centre( new NativeCell( (byte)x, (byte)y ) ) ) )
				return true;
		}

		return false;
	}
}

/// <summary>What 006157d0 returns.</summary>
public enum AdmissionVerdict
{
	FarTooExpensive = 0,
	Expensive = 1,
	Cheap = 2,
	Fair = 3,
}
