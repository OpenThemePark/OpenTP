using System;

namespace OpenTP.Simulation.Visitors;

/// <summary>The PeepInfo settings of the attraction choice and of the way out of a ride.</summary>
public sealed record RideChoiceSettings(
	PersonCosWeights Weights,
	int NewRideDays,
	int NewRideMultiplier,
	int PerfectMatch,
	int GoodMatch,
	int OkMatch,
	int PerfectRide,
	int GoodRide,
	int OkRide );

/// <summary>What the settings files say of one attraction with a queue.</summary>
/// <param name="Kind">+0x16, the object type: nobody rides the same type twice running.</param>
public sealed record RideSettings(
	int Kind,
	int Excitement,
	int QueueWaitTimeConstant,
	bool RunsContinuously,
	int KidScorePercentage,
	int ParentScorePercentage,
	int GrandparentScorePercentage,
	int HappinessEffect,
	int InitDuration = 0,
	int InitSpeed = 0,
	float EntryX = 0.5f,
	float EntryY = 0.5f,
	float ExitX = 0.5f,
	float ExitY = 0.5f,
	RideWear? Wear = null,
	StallSettings? Stall = null,
	int Price = 0 )
{
	/// <summary>Info.IsPhotoBooth, tested at 0061a8a3 even when no parent is available.</summary>
	public bool IsPhotoBooth { get; init; }

	/// <summary>Inc object definition +0x21c, UsageInfo.AppearanceEffect.</summary>
	public int IncAppearanceEffect { get; init; }
}

/// <summary>Info.WhichUIType of what is not a ride, and the UsageInfo settings it has.</summary>
public enum StallKind
{
	Shop = 1,
	Sideshow = 2,
	Toilet = 5,
}

/// <param name="WinChance">The out of 100 byte a side show draws against (+0x90).</param>
public sealed record StallSettings(
	StallKind Kind,
	int Price,
	int CostOfGoods,
	int Thirst,
	int Hunger,
	int Vomit,
	int ToiletNeed,
	int Litter,
	int Prize = 0,
	int WinChance = 0 );

/// <summary>What wears a ride down: its built speed limits and the RideBreakDown settings.</summary>
/// <param name="Rate">Upgrades.WearRate.</param>
/// <param name="BreakBelow">RideBreakDown.WarnPlayer: under this condition VAR_WORN is set.</param>
/// <param name="Special">Info.IsSpecial: its life never runs down.</param>
public sealed record RideWear(
	int Rate,
	int MaxSpeed,
	int RedLineSpeed,
	int MaxCapacity,
	int RedLineCapacity,
	int BreakBelow,
	bool Special )
{
	public float? Imminent { get; init; }

	// Game.exe:005e276e..005e27a0. Reload the stored condition, truncate it
	// to a byte and add the wear back in x87 precision for the second test.
	public bool WarnAdvisor( float condition, float worn ) => Imminent is float threshold &&
		(byte)condition < threshold && (byte)condition + (double)worn >= threshold;
}

/// <summary>The variables of an attraction's script.</summary>
public interface INativeRideScript
{
	/// <summary>Game.exe 005e5716 and 005e5737. Bumper.WhichTrackType for an RSE.
	/// Counter and single-train stand-ins still load at most one vehicle.</summary>
	int WhichTrackType => 0;

	int Get( string name );

	void Set( string name, int value );
}

/// <summary>One placed attraction with a queue, as the person and ride ticks read it.</summary>
public sealed class NativeRide
{
	public NativeRide( int id, RideSettings settings, NativeRideQueue queue, INativeRideScript script )
	{
		Id = id;
		Settings = settings;
		Queue = queue;
		Script = script;
	}

	// Restore the queue in its linked-list order (005dff50), without running
	// admission, charging the rider or requesting a second seat (005e4cb0).
	public sealed record Snapshot( int Id, int? Price, float Cleanliness, int Customers, int ThisMonth, int LastMonth,
		int Takings, float Happiness, float Condition, float Life, int Called, int[] Queue,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		bool MechanicRequested = false,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
		NativeRideSatisfaction.Snapshot? Ratings = null,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		int PhotoBoothId = 0,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		int PhotoParentId = 0,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		NativeRideUpgrade Upgrade = default,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		int PrankedBy = 0 );

	public Snapshot Capture() => new( Id, _price, Cleanliness, Customers, CustomersThisMonth, CustomersLastMonth,
		Takings, _happiness, Condition, Life, Called, [.. Queue.People], MechanicRequested,
		Ratings.IsEmpty ? null : Ratings.Capture(), PhotoBoothId, PhotoParentId, Upgrade, PrankedBy );

	public void Restore( Snapshot s )
	{
		if ( Queue.People.Count != 0 ) throw new InvalidOperationException( "Expected a new queue." );
		(Id, _price, Cleanliness, Customers) = (s.Id, s.Price, s.Cleanliness, s.Customers);
		(CustomersThisMonth, CustomersLastMonth, Takings) = (s.ThisMonth, s.LastMonth, s.Takings);
		(_happiness, Condition, Life, Called) = (s.Happiness, s.Condition, s.Life, s.Called);
		if ( s.Upgrade.Level > 2 || s.Upgrade.Requested && s.Upgrade.Level == 2 ||
			s.Upgrade != default && s.Upgrade.Level + (s.Upgrade.Requested ? 1 : 0) >= UpgradeTiers.Count )
			throw new InvalidDataException( "Unavailable ride upgrade." );
		Upgrade = s.Upgrade;
		MechanicRequested = s.MechanicRequested;
		(PhotoBoothId, PhotoParentId) = (s.PhotoBoothId, s.PhotoParentId);
		PrankedBy = s.PrankedBy;
		Ratings.Restore( s.Ratings );
		foreach ( int person in s.Queue ) Queue.Add( person );
	}

	public int Id { get; private set; }

	public RideSettings Settings { get; private set; }

	public NativeRideUpgrade Upgrade { get; private set; }
	public IReadOnlyList<NativeRideUpgrade.Tier> UpgradeTiers { get; init; } = [];
	public NativeRideUpgrade.Limits UpgradeLimits { get; init; }

	public bool RequestUpgrade( int command, int researchedLevel, bool choosable, int balance )
	{
		if ( Upgrade.Requested || Upgrade.Level + 1 >= UpgradeTiers.Count || (byte)Life == 0 ||
			MechanicRequested || Script.Get( "VAR_BREAKSTAT" ) != 0 || Script.Get( "VAR_WORN" ) != 0 )
			return false;
		Upgrade = Upgrade.Request( command, researchedLevel, choosable, balance, UpgradeTiers );
		if ( Upgrade.Requested ) Open = false;
		return Upgrade.Requested;
	}

	internal void CancelUpgrade() => Upgrade = Upgrade.Cancel();

	internal NativeRideUpgrade.Completion? FinishUpgrade()
	{
		if ( Upgrade.Finish( UpgradeTiers, UpgradeLimits ) is not { } done ) return null;
		Upgrade = done.State;
		if ( done.Capacity is int seats ) Script.Set( "VAR_CAPACITY", seats );
		if ( done.Duration is int duration ) Script.Set( "VAR_DURATION", duration );
		return done;
	}

	public void ApplyLevelSettings( RideSettings settings ) => Settings = settings;

	/// <summary>005e8ee0, +0x3a: the attached booth's instance id, or zero.</summary>
	public int PhotoBoothId { get; set; }

	/// <summary>005e4c90, +0x38: the attraction this booth photographs, or zero.</summary>
	public int PhotoParentId { get; set; }

	internal bool IsPhotoBooth => Settings.IsPhotoBooth || PhotoParentId != 0;

	/// <summary>+0x88: what one use costs; the player sets it.</summary>
	public int Price
	{
		get => _price ?? Settings.Price;
		set => _price = System.Math.Max( 0, value );
	}

	private int? _price;

	/// <summary>+0x54 of a toilet: below 25 it is dirty.</summary>
	public float Cleanliness { get; internal set; } = 100;

	/// <summary>Inc +3c: the child whose prank awaits the next user of this toilet, or zero.</summary>
	public int PrankedBy { get; internal set; }

	public bool Dirty => Settings.Stall?.Kind == StallKind.Toilet && Cleanliness < 25;

	public int Customers { get; internal set; }

	/// <summary>Customers since the month began, and in the month before.</summary>
	public int CustomersThisMonth { get; private set; }

	public int CustomersLastMonth { get; private set; }

	public int Takings { get; internal set; }

	// Preserve the historical sum for old files and shops. A ride's public
	// score uses the change at disembarkation over completed days (005e6d80).
	public NativeRideSatisfaction Ratings { get; } = new();
	public int Satisfaction => Settings.Stall == null ? Ratings.Score : Customers == 0 ? 0 : (int)(_happiness / Customers);

	private float _happiness;

	internal void Served( float happiness )
	{
		Customers++;
		CustomersThisMonth++;
		_happiness += happiness;
	}

	public void CloseMonth() => (CustomersLastMonth, CustomersThisMonth) = (CustomersThisMonth, 0);

	/// <summary>A handyman has been.</summary>
	public void Clean() => Cleanliness = 100;

	public NativeRideQueue Queue { get; }

	public INativeRideScript Script { get; }

	/// <summary>+0xa0 operating and +0x7c set: open and in one piece.</summary>
	public bool Open { get; set; }

	/// <summary>Days of park time since it was built.</summary>
	public int AgeDays { get; set; }

	/// <summary>The path the exit leads to, or null while the player has laid none.</summary>
	public World.NativeCell? Exit { get; set; }

	/// <summary>+0x48: the footprint tile beside the exit path, where riders come out.</summary>
	public World.NativeCell? ExitDoor { get; set; }

	/// <summary>Where a person stands to get on: the entrance tile +0x46, at UsageInfo.EntryCellStandPos.</summary>
	public World.NativeVector Stand => Spot( Queue.Entrance, Settings.EntryX, Settings.EntryY );

	/// <summary>Where a rider reappears: the exit tile +0x48, at UsageInfo.ExitCellAppearPos.</summary>
	public World.NativeVector? Appear
		=> ExitDoor is { } door ? Spot( door, Settings.ExitX, Settings.ExitY ) : null;

	/// <summary>
	/// 005e1440: a point of a ride tile, turned with the ride. The settings describe a ride whose
	/// queue comes from the -y side; the fraction of a tile is kept in 255ths.
	/// </summary>
	public World.NativeVector Spot( World.NativeCell cell, float x, float y )
	{
		var first = Queue.Tiles[0];
		(x, y) = (first.X - Queue.Entrance.X, first.Y - Queue.Entrance.Y) switch
		{
			(< 0, _) => (y, 1 - x),
			(> 0, _) => (1 - y, x),
			(_, > 0) => (1 - x, 1 - y),
			_ => (x, y),
		};
		return new( (cell.X << 16) + ((int)(x * 255.0) << 8), (cell.Y << 16) + ((int)(y * 255.0) << 8) );
	}

	/// <summary>+0x54: 100 when built or repaired; at 0 the ride breaks down.</summary>
	public float Condition { get; private set; } = 100;

	/// <summary>+0x58: what repairs do not give back; a ride that has none left is condemned.</summary>
	public float Life { get; private set; } = 100;

	/// <summary>005e4790: the wear and breakdown part of an open ride's turn.</summary>
	public void Age( uint turn, int speed ) => Age( turn, speed, out _ );

	public void Age( uint turn, int speed, out bool imminent )
	{
		imminent = false;
		if ( Settings.Wear is not { } wear || !Open || (turn & 7) != 0 )
			return;

		// 005e25b0.
		if ( wear.Rate != 0 && (turn & 63) == 0 && (Settings.RunsContinuously || Script.Get( "VAR_RUNNING" ) > 0) )
		{
			var riders = Script.Get( "VAR_ONRIDE" );
			var worn = riders == 0 ? 0f : WearStep( wear, speed, riders );
			Condition = Math.Clamp( Condition - worn, 0, 100 );
			if ( !wear.Special )
				Life = Math.Clamp( Life - (float)(worn * (double)0.02f), 0, 100 );
			if ( (byte)Condition < wear.BreakBelow )
				Script.Set( "VAR_WORN", 1 );
			imminent = wear.WarnAdvisor( Condition, worn );
		}

		if ( (byte)Life != 0 && (byte)Condition != 0 || Script.Get( "VAR_BREAKSTAT" ) != 0 )
			return;
		if ( (byte)Life != 0 && !wear.Special )
			Life = Math.Clamp( Life - 5, 0, 100 );
		Script.Set( "VAR_BREAKSTAT", 1 );
	}

	/// <summary>005e21a0: the condition one wear turn takes from a ride with riders.</summary>
	public static float WearStep( RideWear wear, int speed, int riders )
	{
		riders = Math.Clamp( riders, 0, wear.MaxCapacity );
		var bySpeed = (float)((float)speed / Math.Max( 1, wear.MaxSpeed ) * (double)0.9f);
		bySpeed = wear.RedLineSpeed <= speed ? (float)((bySpeed + (double)1.1f) * 0.5) : bySpeed + 0.1f;
		var byLoad = (float)riders / Math.Max( 1, wear.MaxCapacity );
		byLoad = wear.RedLineCapacity <= riders * (double)0.1f
			? (float)((byLoad * (double)0.9f + 1.1f) * 0.5)
			: (float)(byLoad * (double)0.9f + 0.1f);
		return (float)(((double)byLoad + bySpeed) * wear.Rate * 0.5);
	}

	public bool MechanicRequested { get; internal set; }

	/// <summary>005e2910: an engineer has been.</summary>
	public void Repair()
	{
		MechanicRequested = false;
		Condition = 100;
		Script.Set( "VAR_WORN", 0 );
		Script.Set( "VAR_BREAKSTAT", 0 );
	}

	/// <summary>+0x80: the person called onto the ride.</summary>
	public int Called { get; internal set; }

	/// <summary>
	/// 005e3df0 for a ride without a track, at the speed it is built with: the excitement level,
	/// scaled by how long a ride lasts against the duration it is built with.
	/// </summary>
	// 005e41d0 reads the current setting for the kart circuit. Only supplied
	// when the ride has an actual traced route. Rebound on loading the ride.
	public int? KartSpeed { get; set; }
	public int Excitement => Settings.InitDuration <= 0
		? Settings.Excitement
		: Rate( Settings.Excitement, KartSpeed ?? Settings.InitSpeed, Settings.InitSpeed,
			Script.Get( "VAR_DURATION" ), Settings.InitDuration );

	/// <summary>Speed and duration each count from three quarters to five quarters of the excitement.</summary>
	public static int Rate( int excitement, int speed, int initSpeed, int duration, int initDuration )
	{
		var bySpeed = initSpeed <= 0 ? 1.0 : Math.Clamp( (double)speed / initSpeed, 0.75, 1.25 );
		var byDuration = Math.Clamp( (double)((float)duration / initDuration), 0.75, 1.25 );
		return (int)(byDuration * bySpeed * excitement);
	}

	/// <summary>005dfe00: the longest queue a person still joins or stays in.</summary>
	public int Tolerance
	{
		get
		{
			var duration = Script.Get( "VAR_DURATION" );
			if ( duration <= 0 )
				return 4;
			var patience = (float)Settings.QueueWaitTimeConstant * Script.Get( "VAR_CAPACITY" ) / duration;
			return patience < 4 ? 4 : (int)patience;
		}
	}
}
