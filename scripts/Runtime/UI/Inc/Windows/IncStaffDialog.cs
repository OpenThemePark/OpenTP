using OpenTP.Simulation.Visitors;
using Godot;
using OpenTP.Simulation.Staff;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// List All Staff: a tab for everyone and one per role (b_allstaff, tab_s*), the roster, and the
/// card of the chosen employee with the actions of the original's employee menu (UITEXT 603-611).
/// Older saves do not report the employee's condition.
/// </summary>
internal sealed partial class IncStaffDialog : IncParkWindow
{
	private static readonly (SimulationStaffRole Role, string Model, int All, int Type, int Another)[] Roles =
	{
		(SimulationStaffRole.Handyman,    "tab_scleaner.MD2",  245, 0, 611),
		(SimulationStaffRole.Gardener,    "tab_sgardenr.MD2",  248, 10, 648),
		(SimulationStaffRole.Mechanic,    "tab_sengnr.MD2",    250, 2, 621),
		(SimulationStaffRole.Entertainer, "tab_sentertnr.MD2", 247, 4, 630),
		(SimulationStaffRole.Guard,       "tab_sguard.MD2",    246, 6, 639),
		(SimulationStaffRole.Researcher,  "tab_sscientst.MD2", 249, 8, 657),
	};
	/// <summary>UITEXT of agencies 0..3, table 009d2cd8.</summary>
	private const int FirstAgencyName = 0x6e;

	private ushort? _selected;
	private VBoxContainer _card = null!;
	private Action? _refreshCard;

	/// <summary>Opens the hiring screen.</summary>
	public Action? Hire;
	/// <summary>Opens the training room for an employee.</summary>
	public Action<StaffMember>? Train;
	/// <summary>Defines the employee's patrol area in the park.</summary>
	public Action<StaffMember>? Patrol;

	protected override IReadOnlyList<TabDef> Tabs => new[] { new TabDef( "AllStaff", T( "All staff", "Tout le personnel" ), "b_allstaff.MD2" ) }
		.Concat( Roles.Select( role => new TabDef( role.Role.ToString(), S( role.All ), role.Model ) ) ).ToArray();

	// Room for the employee card above the footer.
	protected override Vector2 WindowSize => new( 1500, 960 );

	protected override string Caption => Tab == 0 ? S( 829 ) : S( Roles[Tab - 1].All );

	protected override string Explanation => T(
		"Choose an employee to see their file. To set a patrol area, click two opposite corners in the park. Older saves may lack some readings.",
		"Choisissez un employé pour voir sa fiche. Pour définir sa zone de patrouille, cliquez sur deux coins opposés dans le parc. Certaines valeurs peuvent manquer dans les anciennes sauvegardes." );

	private IEnumerable<StaffMember> Shown => Level.Staff is not { } staff ? Enumerable.Empty<StaffMember>()
		: staff.Members.Where( member => Tab == 0 || member.Role == Roles[Tab - 1].Role );

	private StaffMember? Selected => Level.Staff?.Members.FirstOrDefault( member => member.EntityId == _selected );

	/// <summary>Opens on one employee.</summary>
	public void Show( StaffMember member )
	{
		_selected = member.EntityId;
		Open();
	}

	protected override void Fill( VBoxContainer content )
	{
		var columns = Row( 16 );
		columns.SizeFlagsVertical = SizeFlags.ExpandFill;
		content.AddChild( columns );

		var left = Column( 8 );
		left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		columns.AddChild( left );
		var list = Table( left, "Staff",
			new[] { (S( 696 ), 0), (S( 228 ), 150), (S( 235 ), 150), (S( 698 ), 150), (S( 700 ), 120) },
			() => Shown.Select( member => ((int)member.EntityId, new[]
			{
				member.Name.Replace( '\n', ' ' ),
				UiText.Personnel( "STAFF_TYPES", Role( member.Role ).Type ),
				$"$ {member.MonthlyWage}",
				$"{member.WorldGrade * 20 ?? Level.Staff!.ExperiencePercent( member.Experience )} %",
				Status( member ),
			}) ).ToList(),
			key =>
			{
				_selected = (ushort?)key;
				ShowCard();
			} );

		var empty = Text( "", 24, Colors.White );
		empty.HorizontalAlignment = HorizontalAlignment.Center;
		left.AddChild( empty );
		Live( () => empty.Text = Shown.Any() ? "" : T( "No employees yet.", "Aucun employé pour l'instant." ) );

		_card = Screen( columns, expand: false, width: 500 );
		_card.AddThemeConstantOverride( "separation", 6 );
		ShowCard();
		Live( () => _refreshCard?.Invoke() );
		foreach ( var item in list.GetRoot().GetChildren() )
			if ( item.GetMetadata( 0 ).AsInt32() == _selected )
				item.Select( 0 );

		var footer = Row( 16 );
		content.AddChild( footer );
		footer.AddChild( Push( "HireStaffButton", S( 827 ), () => { Close(); Hire?.Invoke(); } ) );
		var total = Text( "", 24, Colors.White );
		total.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		total.HorizontalAlignment = HorizontalAlignment.Right;
		total.VerticalAlignment = VerticalAlignment.Center;
		footer.AddChild( total );
		Live( () => total.Text = $"{S( 398 )} ({S( 220 )}) : $ {Shown.Sum( member => member.MonthlyWage )}" );
	}

	private static (SimulationStaffRole Role, string Model, int All, int Type, int Another) Role( SimulationStaffRole role )
		=> Roles.First( entry => entry.Role == role );

	// Which STAFFSTATES entry matches each state is not traced: only idle uses the original.
	private string Status( StaffMember member ) => Level.Visitors?.StateOf( member.EntityId ) switch
	{
		NativeStaffState.ToRest => T( "Going to the staff room", "Vers la salle du personnel" ),
		NativeStaffState.Resting => T( "Resting", "En pause" ),
		NativeStaffState.WaitingToRest => T( "Waiting for a place", "En attente d’une place" ),
		NativeStaffState.Working => T( "Working", "Au travail" ),
		NativeStaffState.Going => T( "On the way to a job", "Part travailler" ),
		NativeStaffState.Walking => T( "Patrolling", "En ronde" ),
		NativeStaffState.Chasing => T( "Chasing a troublemaker", "Poursuit un farceur" ),
		NativeStaffState.Escorting => T( "Escorting a troublemaker out", "Raccompagne un farceur" ),
		NativeStaffState.Returning => T( "Returning to patrol", "Reprend sa ronde" ),
		NativeStaffState.Upset => T( "Listening to a complaint", "Écoute une plainte" ),
		_ => UiText.Personnel( "STAFFSTATES", 0 ),
	};

	public override void Close()
	{
		_refreshCard = null;
		base.Close();
	}

	private void ShowCard()
	{
		_refreshCard = null;
		foreach ( var child in _card.GetChildren() )
		{
			_card.RemoveChild( child );
			child.QueueFree();
		}

		if ( Selected is not { } member || Level.Staff is not { } staff )
		{
			var hint = Wrapped( S( 695 ), 28, Colors.White );
			hint.SizeFlagsVertical = SizeFlags.ExpandFill;
			hint.VerticalAlignment = VerticalAlignment.Center;
			_card.AddChild( hint );
			return;
		}

		var head = Row( 16 );
		_card.AddChild( head );
		var portrait = new PanelContainer();
		portrait.AddThemeStyleboxOverride( "panel", IncWindowSkin.Screen() );
		head.AddChild( portrait );
		portrait.AddChild( new TextureRect
		{
			Texture = staff.SpritePath( member.Role, member.SpriteVariant ) is { } sprite ? TpiLoader.LoadTpcFrame( sprite ) : null,
			CustomMinimumSize = new Vector2( 110, 120 ),
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			TextureFilter = TextureFilterEnum.Nearest,
		} );
		var name = Wrapped( member.Name.Replace( '\n', ' ' ), 32, Colors.White );
		name.Name = "StaffName";
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		name.VerticalAlignment = VerticalAlignment.Center;
		head.AddChild( name );

		// Only the active card participates in the window's regular refresh.
		var grid = Figures( _card );
		grid.AddThemeConstantOverride( "v_separation", 2 );
		Label Line( string caption, string value )
		{
			grid.AddChild( Text( caption, 21, Yellow ) );
			var label = Text( value, 21, Colors.White );
			label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			label.HorizontalAlignment = HorizontalAlignment.Right;
			grid.AddChild( label );
			return label;
		}

		Line( S( 191 ), $"$ {member.MonthlyWage}" );
		Line( S( 190 ), NotAvailable );
		var status = Line( S( 192 ), Status( member ) );
		Line( S( 193 ), $"{member.WorldGrade * 20 ?? staff.ExperiencePercent( member.Experience )} %" );
		var energy = Line( S( 194 ), NotAvailable );
		var happiness = Line( S( 195 ), NotAvailable );
		var motivation = Line( S( 196 ), NotAvailable );
		energy.Name = "StaffEnergy";
		happiness.Name = "StaffHappiness";
		motivation.Name = "StaffMotivation";
		_refreshCard = () =>
		{
			status.Text = Status( member );
			if ( member.Condition is not { } condition ) return;
			energy.Text = $"{condition.EnergyPercent} %";
			happiness.Text = $"{condition.HappinessPercent} %";
			motivation.Text = $"{(byte)member.Morale.Value} %";
		};
		_refreshCard();
		if ( member.WorldGrade is { } grade ) Line( T( "Grade", "Grade" ), grade.ToString() );
		else Line( S( 197 ), S( FirstAgencyName + member.AgencyTier ) );
		Line( S( 198 ), NotAvailable );
		Line( T( "Patrol area", "Zone de patrouille" ),
			staff.PatrolOf( member.EntityId ) is { } area ? $"{area.Size.X} × {area.Size.Y}" : S( 284 ) );

		var spacer = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
		_card.AddChild( spacer );

		var patrol = Row( 10 );
		_card.AddChild( patrol );
		var set = Push( "SetPatrol", S( staff.PatrolOf( member.EntityId ) == null ? 603 : 604 ), () => { Close(); Patrol?.Invoke( member ); } );
		set.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		patrol.AddChild( set );
		var clear = Push( "ClearPatrol", S( 605 ), () => { staff.SetPatrol( member.EntityId, null ); ShowCard(); } );
		clear.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		clear.Disabled = staff.PatrolOf( member.EntityId ) == null;
		patrol.AddChild( clear );

		var buttons = Row( 18 );
		buttons.Alignment = BoxContainer.AlignmentMode.Center;
		_card.AddChild( buttons );
		buttons.AddChild( IconButton( "Follow", "b_goto.MD2", "→", () =>
		{
			var where = member.Node.GlobalPosition;
			Close();
			LookAt( where );
		}, S( 610 ) ) );
		if ( !Level.IsWorldPark )
			buttons.AddChild( IconButton( "Train", "b_train.MD2", "T", () => { Close(); Train?.Invoke( member ); }, S( 606 ) ) );
		buttons.AddChild( IconButton( "Fire", "b_fire.MD2", "✘", () => Confirm( UiText.Flow( UiText.Get( 914 ) ), () =>
		{
			staff.Fire( member.EntityId );
			_selected = null;
			ShowCard();
			Refresh();
		} ), S( 608 ) ) );

		var another = Push( "HireAnother", S( Role( member.Role ).Another ), () => { Close(); Hire?.Invoke(); } );
		_card.AddChild( another );
	}
}
