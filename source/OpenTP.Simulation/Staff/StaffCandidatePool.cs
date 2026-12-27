namespace OpenTP.Simulation.Staff;

/// <summary>The StaffPoolInfo counts of Standard.sam. Gardeners share the handyman figures except for the park cap.</summary>
public sealed record StaffPoolTuning(
	IReadOnlyDictionary<SimulationStaffRole, int> OpeningCount,
	IReadOnlyDictionary<SimulationStaffRole, int> MaximumInPool,
	IReadOnlyDictionary<SimulationStaffRole, int> MinimumInPool,
	IReadOnlyDictionary<SimulationStaffRole, int> MaximumInPark,
	int TimeBetweenStaffUpdates,
	int MaximumNewPerUpdate );

/// <summary>What the pool reads from the park around it.</summary>
public interface IStaffPoolPark
{
	/// <summary>Employees of this role already in the park.</summary>
	int HiredCount( SimulationStaffRole role );

	/// <summary>Sprite sheets loaded for this role (table 009d7008).</summary>
	int SpriteVariantCount( SimulationStaffRole role );

	/// <summary>Entry of the role's *_NAMES.str table.</summary>
	string Name( SimulationStaffRole role, int index );

	bool IsHiredName( string name );
}

/// <summary>One of the 32 candidate records, 0x20 bytes in the original.</summary>
public sealed class StaffPoolSlot
{
	public bool Active { get; internal set; }
	/// <summary>+0x12: the candidate is attached to the placement cursor.</summary>
	public bool Held { get; internal set; }
	public int NameIndex { get; internal set; }
	public uint CreatedTurn { get; internal set; }
	public StaffCandidate Candidate { get; internal set; } = null!;
}

/// <summary>
/// The hiring pool: Staff_GenerateOpeningPool (Game.exe:00631f30), the per-turn update
/// 00631b40 with its blocks (00631490) and minimums (00631690), Staff_InitSlot (006302c0),
/// Staff_GenerateUniqueName (006300f0), Staff_SelectHiringCandidate (00630d10) and
/// Staff_ClearCandidateSelection (006319e0).
/// </summary>
public sealed class StaffCandidatePool
{
	public const int SlotCount = 32;
	public const int NameCount = 35;
	private const int NameAttempts = 15;

	// Native role identifiers 0..5, the order of the refill draw.
	private static readonly SimulationStaffRole[] NativeOrder =
	{
		SimulationStaffRole.Handyman, SimulationStaffRole.Mechanic, SimulationStaffRole.Entertainer,
		SimulationStaffRole.Guard, SimulationStaffRole.Researcher, SimulationStaffRole.Gardener,
	};

	private static readonly SimulationStaffRole[] OpeningOrder =
	{
		SimulationStaffRole.Handyman, SimulationStaffRole.Mechanic, SimulationStaffRole.Gardener,
		SimulationStaffRole.Entertainer, SimulationStaffRole.Guard, SimulationStaffRole.Researcher,
	};

	private static readonly SimulationStaffRole[] MinimumOrder =
	{
		SimulationStaffRole.Mechanic, SimulationStaffRole.Handyman, SimulationStaffRole.Gardener,
		SimulationStaffRole.Entertainer, SimulationStaffRole.Guard, SimulationStaffRole.Researcher,
	};

	private readonly StaffCandidateTuning _candidateTuning;
	private readonly StaffPoolTuning _tuning;
	private readonly StaffCandidateGenerator _generator;
	private readonly IStaffPoolPark _park;
	private readonly ICrtRandom _crtRandom;
	private readonly IParkMapRandom _parkRandom;
	private readonly StaffPoolSlot[] _slots = Enumerable.Range( 0, SlotCount ).Select( _ => new StaffPoolSlot() ).ToArray();
	private readonly HashSet<SimulationStaffRole> _blocked = new();
	private uint _lastRefillTurn;

	public StaffCandidatePool( StaffCandidateTuning candidateTuning, StaffPoolTuning tuning,
		IStaffPoolPark park, ICrtRandom crtRandom, IParkMapRandom parkRandom )
	{
		_candidateTuning = candidateTuning;
		_tuning = tuning;
		_generator = new StaffCandidateGenerator( candidateTuning );
		_park = park;
		_crtRandom = crtRandom;
		_parkRandom = parkRandom;
	}

	public IReadOnlyList<StaffPoolSlot> Slots => _slots;

	/// <summary>Promotion level of the player, which unlocks agencies. A new game is level 0.</summary>
	public int PromotionLevel { get; set; }

	/// <summary>Raised when a candidate appears or leaves.</summary>
	public event Action? Changed;

	// World has no gardener. A zero park cap applies before the first refill too.
	public bool IsBlocked( SimulationStaffRole role ) => _tuning.MaximumInPark[role] == 0 || _blocked.Contains( role );

	public string NameOf( StaffPoolSlot slot ) => _park.Name( slot.Candidate.Role, slot.NameIndex );

	/// <summary>Runs once while the park loads.</summary>
	public void GenerateOpeningPool( uint turn )
	{
		foreach ( var role in OpeningOrder )
		{
			var countRole = role == SimulationStaffRole.Gardener ? SimulationStaffRole.Handyman : role;
			for ( int i = 0; i < _tuning.OpeningCount[countRole]; i++ )
				if ( !IsBlocked( role ) && FreeSlot() is { } slot )
					Initialise( slot, role, turn );
		}
		_lastRefillTurn = turn;
		Changed?.Invoke();
	}

	/// <summary>
	/// One turn. <paramref name="highlightedSlot"/> is the candidate shown by the open hire
	/// screen, which does not expire, or -1.
	/// </summary>
	public void Update( uint turn, int highlightedSlot = -1 )
	{
		bool changed = false;
		for ( int i = 0; i < SlotCount; i++ )
		{
			var slot = _slots[i];
			if ( slot.Active && !slot.Held && i != highlightedSlot &&
				(uint)(slot.Candidate.Timeout * 4) < unchecked(turn - slot.CreatedTurn) )
			{
				slot.Active = false;
				changed = true;
			}
		}

		if ( (uint)(_tuning.TimeBetweenStaffUpdates * 4) < unchecked(turn - _lastRefillTurn) )
		{
			changed |= Refill( turn );
			_lastRefillTurn = turn;
		}

		if ( changed )
			Changed?.Invoke();
	}

	/// <summary>Attaches a candidate to the placement cursor.</summary>
	public bool Select( int index )
	{
		if ( (uint)index >= SlotCount || !_slots[index].Active )
			return false;
		ClearSelection( placed: false );
		_slots[index].Held = true;
		return true;
	}

	/// <summary>The held candidate leaves the pool when placed and stays when the placement is cancelled.</summary>
	public void ClearSelection( bool placed )
	{
		bool changed = false;
		foreach ( var slot in _slots )
		{
			if ( slot.Held && placed )
			{
				slot.Active = false;
				changed = true;
			}
			slot.Held = false;
		}
		if ( changed )
			Changed?.Invoke();
	}

	private bool Refill( uint turn )
	{
		bool changed = false;
		int used = _slots.Count( slot => slot.Active );
		int budget = Math.Min( _tuning.MaximumNewPerUpdate, SlotCount - used );
		RefreshBlocks();

		var wanted = new int[NativeOrder.Length];
		for ( int i = 0; i < wanted.Length; i++ )
		{
			var role = NativeOrder[i];
			var maximumRole = role == SimulationStaffRole.Gardener ? SimulationStaffRole.Handyman : role;
			wanted[i] = IsBlocked( role ) ? 0 : _tuning.MaximumInPool[maximumRole] - PoolCount( role );
		}

		int total = wanted.Sum();
		int previous = 0;
		while ( budget > 0 && total > 0 )
		{
			// Same walk as the original, negative entries included.
			int draw = (int)(_parkRandom.Next() % (uint)total);
			int picked = previous;
			for ( int i = 0; i < wanted.Length; i++ )
			{
				if ( draw < wanted[i] )
				{
					picked = i;
					break;
				}
				draw -= wanted[i];
			}
			previous = picked;

			if ( IsBlocked( NativeOrder[picked] ) || FreeSlot() is not { } slot )
				break;
			Initialise( slot, NativeOrder[picked], turn );
			changed = true;
			budget--;
			total--;
			wanted[picked]--;
		}

		return EnforceMinimums( turn ) || changed;
	}

	private bool EnforceMinimums( uint turn )
	{
		bool changed = false, again;
		do
		{
			again = false;
			foreach ( var role in MinimumOrder )
			{
				var minimumRole = role == SimulationStaffRole.Gardener ? SimulationStaffRole.Handyman : role;
				if ( _park.HiredCount( role ) + PoolCount( role ) >= _tuning.MinimumInPool[minimumRole] )
					continue;
				if ( IsBlocked( role ) || FreeSlot() is not { } slot )
					continue;
				Initialise( slot, role, turn );
				changed = again = true;
			}
		} while ( again );
		return changed;
	}

	private void RefreshBlocks()
	{
		_blocked.Clear();
		foreach ( var role in NativeOrder )
			if ( _park.HiredCount( role ) >= _tuning.MaximumInPark[role] )
				_blocked.Add( role );
	}

	private int PoolCount( SimulationStaffRole role )
		=> _slots.Count( slot => slot.Active && slot.Candidate.Role == role );

	private StaffPoolSlot? FreeSlot() => _slots.FirstOrDefault( slot => !slot.Active );

	private void Initialise( StaffPoolSlot slot, SimulationStaffRole role, uint turn )
	{
		int agencies = _generator.CountUnlockedAgencies( PromotionLevel );
		int agencyRoll = _crtRandom.Next() % agencies;
		uint spriteRoll = _parkRandom.Next();
		// World 0050766a/00507675 and 0050771e/00507729 draw twice after the sprite.
		if ( _candidateTuning.PayScale( role ) != null ) _parkRandom.Next();
		uint experienceRoll = _parkRandom.Next();

		int nameIndex;
		int attempts = 0;
		do
			nameIndex = (int)(_parkRandom.Next() % NameCount);
		while ( IsNameInUse( role, nameIndex ) && ++attempts < NameAttempts );

		uint timeoutRoll = _parkRandom.Next();
		slot.Candidate = _generator.Generate( role, PromotionLevel,
			(uint)Math.Max( 1, _park.SpriteVariantCount( role ) ),
			new StaffInitRandomValues( agencyRoll, spriteRoll, experienceRoll, timeoutRoll ) );
		slot.NameIndex = nameIndex;
		slot.CreatedTurn = turn;
		slot.Held = false;
		slot.Active = true;
	}

	private bool IsNameInUse( SimulationStaffRole role, int index )
	{
		string name = _park.Name( role, index );
		return _park.IsHiredName( name ) || _slots.Any( slot => slot.Active && NameOf( slot ) == name );
	}
}
