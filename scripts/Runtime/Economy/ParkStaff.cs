using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Timing;

/// <summary>A hired employee and the node drawn by ParkVisitors.</summary>
public sealed record StaffMember(
	ushort EntityId,
	SimulationStaffRole Role,
	string Name,
	int MonthlyWage,
	int Experience,
	int AgencyTier,
	int SpriteVariant,
	Vector2I Tile,
	Node3D Node )
{
	// Payroll and ParkVisitors retain this instance when training changes +0x210.
	public int Experience { get; internal set; } = Experience;
	public int? WorldGrade { get; init; }
	public StaffMotivation Morale { get; } = new();
	public StaffCondition? Condition => Morale.Condition;
}

/// <summary>The hiring pool and the employees of the loaded park.</summary>
public sealed partial class ParkStaff : IStaffPoolPark
{
	private readonly List<StaffMember> _members = new();
	private readonly Dictionary<SimulationStaffRole, string[]> _sprites = new();
	private readonly StaffCandidateTuning _settings;
	private ushort _nextEntityId = ParkFinance.FirstStaffEntityId;
	private readonly ParkFinance _finance;
	private readonly ParkMessageBus _messages;

	public ParkStaff( string parkName, StaffCandidateTuning candidates, StaffPoolTuning pool, uint seed,
		ParkFinance finance, ParkMessageBus messages )
	{
		_finance = finance;
		_messages = messages;
		_settings = candidates;
		foreach ( var role in System.Enum.GetValues<SimulationStaffRole>() )
			_sprites[role] = SpriteSheets( parkName, role );
		// Both native seeds come from the clock of the machine.
		Pool = new StaffCandidatePool( candidates, pool, this, new MsvcRandom( seed ), new ParkMapRandom( seed ) );
		Pool.GenerateOpeningPool( 0 );
	}

	internal StaffCandidateTuning Settings => _settings;
	internal WorldMechanicSettings? WorldMechanics => _settings.WorldMechanics;
	internal OpenTP.Simulation.Research.WorldResearchSettings? WorldResearch => _settings.WorldResearch;

	public StaffCandidatePool Pool { get; }
	public IReadOnlyList<StaffMember> Members => _members;

	/// <summary>Candidate highlighted by the open hire screen, or -1.</summary>
	public int HighlightedSlot { get; set; } = -1;

	/// <summary>ParkMap statistic +0x1fa58: wages paid since the park opened.</summary>
	public StaffMonthlyPayrollState Payroll { get; } = new();

	/// <summary>00630220: experience as a whole percentage of AllStaffConstants.MaxExperience.</summary>
	public int ExperiencePercent( int experience ) => (int)( experience * 100L / _settings.MaximumExperience );

	public void Update( uint turn ) => Pool.Update( turn, HighlightedSlot );

	/// <summary>The sprite sheet of a candidate, or null when the park ships none for this role.</summary>
	public string? SpritePath( StaffCandidate candidate )
	{
		var sheets = _sprites[candidate.Role];
		return candidate.SpriteVariant < sheets.Length ? sheets[candidate.SpriteVariant] : null;
	}

	internal event System.Action? Hired;

	public StaffMember Hire( StaffPoolSlot slot, Vector2I tile, Node3D node )
	{
		var candidate = slot.Candidate;
		var member = new StaffMember( _nextEntityId++, candidate.Role, Pool.NameOf( slot ),
			candidate.MonthlyWage, candidate.Experience, candidate.AgencyTier, candidate.SpriteVariant, tile, node )
			{ WorldGrade = candidate.WorldGrade };
		member.Morale.Condition = StaffCondition.Hire( _settings );
		_members.Add( member );
		_messages.Register( new Wage( this, member ) );
		Pool.ClearSelection( placed: true );
		Hired?.Invoke();
		return member;
	}

	/// <summary>Puts a saved employee back without going through the hiring pool.</summary>
	public StaffMember Restore( SimulationStaffRole role, string name, int wage, int experience, int agencyTier,
		int spriteVariant, Vector2I tile, Node3D node, int? worldGrade = null, float? happiness = null, float? energy = null )
	{
		var member = new StaffMember( _nextEntityId++, role, name, wage, experience, agencyTier, spriteVariant, tile, node )
			{ WorldGrade = worldGrade };
		member.Morale.Condition = StaffCondition.Restore( _settings, happiness, energy );
		_members.Add( member );
		_messages.Register( new Wage( this, member ) );
		return member;
	}

	/// <summary>The sprite sheet of an employee, or null when the park ships none for this role.</summary>
	public string? SpritePath( SimulationStaffRole role, int variant )
	{
		var sheets = _sprites[role];
		return sheets.Length == 0 ? null : sheets[(uint)variant % sheets.Length];
	}

	public int HiredCount( SimulationStaffRole role ) => _members.Count( member => member.Role == role );

	public int SpriteVariantCount( SimulationStaffRole role ) => _sprites[role].Length;

	public string Name( SimulationStaffRole role, int index ) => UiText.StaffName( role.ToString().ToUpperInvariant(), index );

	public bool IsHiredName( string name ) => _members.Any( member => member.Name == name );

	// Every employee subscribes to the month change (00626390) and pays itself (006265c0).
	private sealed class Wage( ParkStaff staff, StaffMember member ) : IParkMessageReceiver, IStaffMonthlyPayrollEnvironment
	{
		public ushort EntityId => member.EntityId;

		public void ReceiveParkMessage( int messageCode, GameTimeCalendarFields date )
		{
			// A dismissed employee is no longer paid.
			if ( messageCode == 0x0c && staff._members.Contains( member ) )
				StaffMonthlyPayrollCore.ProcessMonthChanged( staff.Payroll, member.MonthlyWage, this );
		}

		// 0064ebe0 only fetches the bank account.
		public void Call0064ebe0( int monthlyWage ) { }

		public void FinanceWithdraw( int monthlyWage ) => staff._finance.Withdraw( monthlyWage );

		public void ApplyMonthlySalaryEffects0062cda0()
		{
			if ( member.Condition != null || member.Role == SimulationStaffRole.Mechanic )
				member.Morale.ApplySalary( staff._settings, member.Role, member.AgencyTier, member.Experience, member.MonthlyWage );
		}
	}

	private static string[] SpriteSheets( string parkName, SimulationStaffRole role )
	{
		const string root = "esprites.wad";
		string? generic = role switch
		{
			SimulationStaffRole.Handyman => "Handymen/Spr_ha",
			SimulationStaffRole.Mechanic => "Mechanics/Spr_om",
			SimulationStaffRole.Guard => "Guards/Spr_gu",
			SimulationStaffRole.Researcher => "Researchers/Spr_re",
			SimulationStaffRole.Gardener => "Gardeners/Spr_gd",
			_ => null,
		};
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		if ( role == SimulationStaffRole.Mechanic && fs.FileExists( $"{root}/Generic/Mechanics/Spr_fa.tpc" ) )
			return new[] { "Spr_om", "Spr_fa" }.Select( name => $"{root}/Generic/Mechanics/{name}.tpc" )
				.Where( fs.FileExists ).ToArray();
		if ( generic != null )
			return fs.FileExists( $"{root}/Generic/{generic}.tpc" ) ? new[] { $"{root}/Generic/{generic}.tpc" } : System.Array.Empty<string>();

		// Entertainers are dressed for their park; esprites.wad has none for some parks.
		var names = parkName.ToLowerInvariant() switch
		{
			"arabian" => new[] { "Arabian/Entertainers/Spr_ge", "Arabian/Entertainers/SPR_PH" },
			"science" => new[] { "Science/Entertainers/SPR_BU", "Science/Entertainers/SPR_SP" },
			"water" => new[] { "Water/Entertainers/SPR_FS", "Water/Entertainers/SPR_PG" },
			"jungle" => new[] { "Jungle/Entertainers/SPR_DI", "Jungle/Entertainers/SPR_EX", "Jungle/Entertainers/SPR_NA" },
			"fantasy" => new[] { "Fantasy/Entertainers/SPR_FL", "Fantasy/Entertainers/SPR_GN", "Fantasy/Entertainers/SPR_LA" },
			"hallow" => new[] { "Hallow/Entertainers/SPR_DR", "Hallow/Entertainers/SPR_FK", "Hallow/Entertainers/SPR_HU" },
			"space" => new[] { "Space/Entertainers/SPR_MO", "Space/Entertainers/SPR_SM", "Space/Entertainers/SPR_SP" },
			"wintro" => new[] { "wIntro/Entertainers/SPR_BU", "wIntro/Entertainers/SPR_SP" },
			_ => System.Array.Empty<string>(),
		};
		return names.Select( name => $"{root}/{name}.tpc" ).Where( fs.FileExists ).ToArray();
	}
}
