using System.Collections.Generic;
using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

/// <summary>The person state at +0x2c0, as the dispatcher at 00619ff0 reads it.</summary>
public enum NativeVisitorState
{
	ToBooth = 2,
	Admitted = 3,
	AtBooth = 4,
	Entering = 5,
	Deciding = 6,
	Wandering = 7,
	Emote = 8,
	ToRide = 0xd,
	InQueue = 0xe,
	MovingUp = 0xf,
	Boarding = 0x10,
	Admitting = 0x11,
	ToBin = 9,
	ToBinFire = 10,
	ToPlantFire = 11,
	LeavingRide = 0x13,
	Riding = 0x14,
	Escorted = 0x15,
	Leaving = 0x16,
	Whingeing = 0x18,
	SpreadingRumours = 0x19,
	Upset = 0x1a,
	AtBusStop = 0x1e,
}

/// <summary>One of the PeepTypes rows of Standard.sam; eight per generation.</summary>
public readonly record struct VisitorType( int Excitement, int StartingCash, int BoredomThreshold );

/// <summary>The PeepInfo and PeepTypes settings the ported states read.</summary>
public sealed record VisitorSettings(
	int ExitLevel,
	int ExitLevelVar,
	int StartingCashVarPc,
	int PrankeryLikelihood,
	int ExcitementToCostDivisor,
	int MinimumEntryFee,
	float CheapPriceMultiplier,
	float AveragePriceMultiplier,
	float ExpensivePriceMultiplier,
	int SmallHappinessChange,
	int MediumHappinessChange,
	int BigHappinessChange,
	int PercentageOfKids,
	int PercentageOfParents,
	int PercentageOfGrandparents,
	IReadOnlyList<VisitorType> Types,
	RideChoiceSettings Choice )
{
	public IncPrankSettings? Pranks { get; init; }

	public ThoughtSettings Thoughts { get; init; } = new();

	// PeepInfo, levels/Standard.sam.
	public int DistanceWeightForPhoto { get; init; } = 1;
	public int SatisfactionWeightForPhoto { get; init; } = 2;
	public int PhotoThreshold { get; init; } = 115;

	/// <summary>00613448..0061354d: distance from the exit door and the unclamped reward.</summary>
	public int PhotoScore( NativeCell at, NativeCell access, float satisfaction )
	{
		int dx = at.X - access.X, dy = at.Y - access.Y;
		int near = 100 - System.Math.Min( 100, 100 * (dx * dx + dy * dy) / 450 );
		// 0061351d..00613542 zero-extends the distance product before FILD.
		return (int)(unchecked((uint)(near * DistanceWeightForPhoto)) + (double)SatisfactionWeightForPhoto * satisfaction);
	}
}

/// <summary>The fixed tiles of a park from FixedItemInfo and TicketBooth.</summary>
public sealed record VisitorLayout(
	IReadOnlyList<NativeCell> Booths,
	IReadOnlyList<NativeCell> Entrances,
	IReadOnlyList<NativeCell> BusStops );

/// <summary>What a visitor reads and changes of the park.</summary>
public interface INativeVisitorPark
{
	/// <summary>0064fa30: ParkMap +0x1eab44.</summary>
	bool Closed { get; }

	/// <summary>0064fa50 returned 1: the gate script reports open.</summary>
	bool GatesOpen { get; }

	int AdmissionFee { get; }

	/// <summary>005b05d0, the attraction score of the rides.</summary>
	int Score { get; }

	/// <summary>00650130: -1 without a vehicle, else variable 1 of its script.</summary>
	int TransportPhase { get; }

	/// <summary>00650530: a vehicle other than the first kind is running.</summary>
	bool OtherTransportRunning { get; }

	/// <summary>AdmissionFee_Collect.</summary>
	void CollectAdmission();

	/// <summary>The attractions with a queue, in placement order.</summary>
	IReadOnlyList<NativeRide> Rides { get; }

	/// <summary>The tiles beside which a litter bin stands.</summary>
	IReadOnlyList<NativeCell> Bins { get; }

	IEnumerable<NativeCell> SecurityCameras => Array.Empty<NativeCell>();

	/// <summary>Bins (+42 bit 0x40) and plants (+43 bit 0x10) a child can set alight.</summary>
	IEnumerable<NativeFlammable> Flammables => Array.Empty<NativeFlammable>();

	/// <summary>A use was paid: the price comes in, the goods go out.</summary>
	void CollectSale( int price, int costOfGoods );

	/// <summary>0061a89c: type 57 counts the ride, or its photo booth against that same ride.</summary>
	void Boarded( NativeRide ride, bool photo ) { }

	void PayPrize( int amount );

	/// <summary>00619ae2: a blocked disembarkation shuts an open ride.</summary>
	void ExitBlocked( NativeRide ride ) { }

	/// <summary>A mechanic has put the attraction right.</summary>
	void Repaired( NativeRide ride );
	void Upgraded( NativeRide ride, NativeRideUpgrade.Completion work ) { }

	/// <summary>Only Inc exposes agency rates and staff rooms.</summary>
	OpenTP.Simulation.Staff.StaffCandidateTuning? EmployeeTuning => null;
	IReadOnlyList<NativeStaffRoom> RestRooms => [];

	/// <summary>The tiles beside which a training room stands.</summary>
	IReadOnlyList<NativeCell> TrainingRooms { get; }

	/// <summary>The tiles beside which a research lab stands.</summary>
	IReadOnlyList<NativeCell> ResearchRooms { get; }

	/// <summary>An employee has finished learning.</summary>
	void Trained( NativeStaff staff );

	/// <summary>A person makes themselves heard: a sound of cat_kids at their place.</summary>
	void Voice( NativeVisitor person, int sound ) { }
}

/// <summary>One person of type 1.</summary>
public sealed class NativeVisitor
{
	internal NativeVisitor( int id, NativeWalker walker )
	{
		Id = id;
		Walker = walker;
		PreviousPosition = walker.Position;
	}

	public int Id { get; }

	public NativeWalker Walker { get; }

	/// <summary>Where the person stood before the last turn, for drawing between turns.</summary>
	public NativeVector PreviousPosition { get; internal set; }

	public NativeVisitorState State { get; internal set; }

	/// <summary>The state a card names: a gesture is part of what it interrupts.</summary>
	public NativeVisitorState ShownState => State == NativeVisitorState.Emote ? BeforeEmote : State;

	/// <summary>+0x34: 0 kid, 1 parent, 2 grandparent.</summary>
	public int Generation { get; internal set; }

	/// <summary>Inc +1e4. Assigned once on arrival, independently of any costume.</summary>
	public int Prank { get; internal set; }

	/// <summary>Inc +29c: a toilet prank is planned, and no other prank may start.</summary>
	public bool ToiletPrank { get; internal set; }

	/// <summary>Inc +1e8: turns of whingeing or rumour left.</summary>
	public int ComplaintTurns { get; internal set; }

	/// <summary>Inc +2b0: this complaint has already called the guards.</summary>
	internal bool ComplaintReported { get; set; }

	/// <summary>Inc +e0 in state 26: turns before a rumour is forgotten.</summary>
	internal int UpsetTurns { get; set; }

	/// <summary>Inc +204 in states 10 and 11: the bin or plant to set alight.</summary>
	internal NativeCell? FireTarget { get; set; }

	/// <summary>+0x200: the number the lists call the person by.</summary>
	public int Number => Id;

	/// <summary>The last thought (thoughts object +0x80), zero before the first.</summary>
	public int Thought { get; internal set; }

	/// <summary>Whether its bubble is up (+0x84).</summary>
	public bool ThoughtShown { get; internal set; }

	/// <summary>+0x8c of the thoughts object: the turn of the last bubble.</summary>
	internal uint ThoughtTurn { get; set; }

	/// <summary>+0x1ec, +0x1f4, +0x1f8 and +0x1f0: what the visitor card counts.</summary>
	public int RidesTried { get; internal set; }

	public int SideshowsTried { get; internal set; }

	public int PrizesWon { get; internal set; }

	public int Purchases { get; internal set; }

	/// <summary>Inc +0x298 and +0x2a0. Riding hides the sprite without losing its colour or life.</summary>
	public NativeBalloon? Balloon { get; internal set; }

	/// <summary>+0x2a8: the excitement this person likes.</summary>
	public int PreferredExcitement { get; internal set; }

	/// <summary>+0x21a: index in PeepTypes.</summary>
	public int Type { get; internal set; }

	public int SpriteVariant { get; internal set; }

	/// <summary>Inc sprite group +34h is 6 while the visitor is dressed up.</summary>
	public bool WearingCostume { get; internal set; }

	/// <summary>+0x1bc, 0 to 100.</summary>
	public float Happiness { get; internal set; }

	/// <summary>+0x1c8, 0 to 100.</summary>
	public float Thirst { get; internal set; }

	/// <summary>+0x1cc, 0 to 100.</summary>
	public float Hunger { get; internal set; }

	/// <summary>+0x1d0, 0 to 100.</summary>
	public float Toilet { get; internal set; }

	/// <summary>+0x1d4, 0 to 100.</summary>
	public float Nausea { get; internal set; }

	/// <summary>+0x1d8: the litter in hand, from what was bought.</summary>
	public float Litter { get; internal set; }

	/// <summary>+0x1b4: the price to pay when the attraction lets the person go.</summary>
	internal int Owed { get; set; }

	/// <summary>+0x21b: a side show was won.</summary>
	internal bool Won { get; set; }

	/// <summary>+0x1c0.</summary>
	public int Cash { get; internal set; }

	/// <summary>+0x1c4.</summary>
	public int Spent { get; internal set; }

	/// <summary>+0x1e0: the visit ends below 1.</summary>
	public int ExitLevel { get; internal set; }

	/// <summary>+0x22c.</summary>
	public bool Paid { get; internal set; }

	/// <summary>+0x228, turns still to wait.</summary>
	public int Wait { get; internal set; }

	/// <summary>+0xd6 above zero: the person runs.</summary>
	public bool Running { get; internal set; }

	/// <summary>The path tile a person leaving a ride walks to.</summary>
	public World.NativeCell Landing { get; internal set; }

	/// <summary>+0x204: the attraction on their mind, or zero.</summary>
	public int RideId { get; internal set; }

	/// <summary>+0x208: the booth to seek once the exit walk finishes.</summary>
	public int PhotoTargetId { get; internal set; }

	/// <summary>+0x21b: people in front in the queue.</summary>
	public int QueueIndex { get; internal set; }

	/// <summary>+0x220: the attraction called this person.</summary>
	internal bool Called { get; set; }

	/// <summary>+0x21c: turns before closing a small gap.</summary>
	internal int Shuffle { get; set; }

	/// <summary>+0x20a to +0x210: attractions ridden, the latest first.</summary>
	internal int[] Ridden { get; } = new int[4];

	/// <summary>+0x212 to +0x218: attractions turned down.</summary>
	internal int[] Refused { get; } = new int[4];

	/// <summary>+0x224: the last attraction choice, or when the queue place was taken.</summary>
	internal uint LastChoice { get; set; }

	internal uint LastEmote { get; set; }

	internal NativeVisitorState BeforeEmote { get; set; }
}
