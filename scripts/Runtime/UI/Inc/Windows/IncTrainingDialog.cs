using Godot;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Visitors;
using System.Linq;

/// <summary>
/// The Training Room (title UITEXT 226), laid out as the original's: one row per employee with
/// name, type, the ability taught (a drop down of ABILITIES) and the progress, and a cross that
/// stops the training. It needs a built train_rm.
/// </summary>
internal sealed partial class IncTrainingDialog : IncParkWindow
{
	private ushort? _selected;

	/// <summary>Opens the staff list, the button at the bottom left.</summary>
	public System.Action? ShowStaff;

	protected override Vector2 WindowSize => new( 1500, 760 );

	protected override string Caption => S( 226 );

	protected override string Explanation => T(
		"Build a Training Room, then pick the ability to teach in an employee's row. It takes 10 % experience.",
		"Construisez une salle de formation, puis choisissez l'aptitude à enseigner sur la ligne d'un employé. Il faut 10 % d'expérience." );

	public void Show( StaffMember? member )
	{
		_selected = member?.EntityId;
		Open();
	}

	private bool HasTrainingRoom => Level.PlacedAttractions().Any( root =>
		Level.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.WadName
			.StartsWith( "train_rm", System.StringComparison.OrdinalIgnoreCase ) == true );

	private static readonly (string English, string French, int Width)[] Headings =
	{
		("Name", "Nom", 350), ("Type", "Type", 330), ("Ability taught", "Aptitude enseignée", 430), ("Progress", "Progression", 200),
	};

	protected override void Fill( VBoxContainer content )
	{
		var header = Row( 14 );
		content.AddChild( header );
		foreach ( var (english, french, width) in Headings )
		{
			var title = Text( T( english, french ), 26, Colors.White );
			title.HorizontalAlignment = HorizontalAlignment.Center;
			title.CustomMinimumSize = new Vector2( width, 0 );
			header.AddChild( title );
		}

		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		content.AddChild( scroll );
		var rows = Column( 10 );
		rows.Name = "Trainees";
		rows.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		scroll.AddChild( rows );

		// Scientists and entertainers learn nothing.
		var members = (Level.Staff?.Members ?? System.Array.Empty<StaffMember>())
			.Where( member => member.Role is not (SimulationStaffRole.Researcher or SimulationStaffRole.Entertainer) )
			.OrderByDescending( member => member.EntityId == _selected )
			.ToList();
		foreach ( var member in members )
			rows.AddChild( Trainee( member ) );

		var footer = Row( 16 );
		content.AddChild( footer );
		var list = IconButton( "TrainingStaffList", "b_goto.MD2", "≡", () => { Close(); ShowStaff?.Invoke(); } );
		footer.AddChild( list );
		var note = Text( "", 24, Yellow );
		note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		note.HorizontalAlignment = HorizontalAlignment.Center;
		footer.AddChild( note );
		Live( () => note.Text = !HasTrainingRoom ? S( 233 ) : members.Count == 0 ? S( 578 ) : "" );
	}

	private Control Trainee( StaffMember member )
	{
		var row = Row( 14 );
		row.AddChild( Field( member.Name.Replace( '\n', ' ' ), Headings[0].Width, HorizontalAlignment.Left ) );
		row.AddChild( Field( UiText.Personnel( "STAFF_TYPES", TypeOf( member.Role ) ), Headings[1].Width, HorizontalAlignment.Center ) );

		var ability = new OptionButton { Name = "Ability", CustomMinimumSize = new Vector2( Headings[2].Width, 56 ),
			FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Center };
		ability.AddThemeFontSizeOverride( "font_size", 24 );
		ability.GetPopup().AddThemeFontSizeOverride( "font_size", 24 );
		var (first, last) = Level.Visitors?.Employee( member.EntityId ) is { } known ? NativeVisitors.AbilitiesOf( known.Job ) : (1, 0);
		for ( int i = first; i <= last; i++ )
			ability.AddItem( UiText.Personnel( "ABILITIES", i ), i );
		ability.Selected = -1;
		ability.ItemSelected += index => Level.Visitors?.Train( member.EntityId, ability.GetItemId( (int)index ) );
		row.AddChild( ability );

		var progress = new ProgressBar { CustomMinimumSize = new Vector2( Headings[3].Width, 56 ), MaxValue = 100 };
		progress.AddThemeFontSizeOverride( "font_size", 22 );
		row.AddChild( progress );
		var cancel = IconButton( "CancelTraining", "b_cancel.MD2", "✘", () => Level.Visitors?.CancelTraining( member.EntityId ) );
		row.AddChild( cancel );

		Live( () =>
		{
			var person = Level.Visitors?.Employee( member.EntityId );
			int learning = person?.Learning ?? 0;
			int shown = learning != 0 ? learning : Level.Staff?.AbilityOf( member.EntityId ) ?? 0;
			int index = shown == 0 ? -1 : ability.GetItemIndex( shown );
			if ( ability.Selected != index && !ability.GetPopup().Visible )
				ability.Selected = index;
			bool experienced = person?.Experience >= NativeVisitors.TrainingWindowExperience;
			ability.Disabled = learning != 0 || !experienced || !HasTrainingRoom;
			ability.TooltipText = experienced ? "" : T( "Needs 10 % experience.", "Il faut 10 % d'expérience." );
			if ( index < 0 )
				ability.Text = experienced ? "—" : T( "Needs 10 % experience", "Il faut 10 % d'expérience" );
			progress.Value = learning == 0 ? 0 : person!.TrainingProgress * 100.0 / NativeVisitors.TrainingLength;
			progress.ShowPercentage = learning != 0;
			cancel.Disabled = learning == 0;
			cancel.Modulate = new Color( 1, 1, 1, learning == 0 ? 0.4f : 1 );
		} );
		return row;
	}

	private static Control Field( string text, int width, HorizontalAlignment alignment )
	{
		var box = new PanelContainer { CustomMinimumSize = new Vector2( width, 56 ) };
		box.AddThemeStyleboxOverride( "panel", IncWindowSkin.Screen() );
		var label = Text( text, 24, Colors.White );
		label.HorizontalAlignment = alignment;
		label.VerticalAlignment = VerticalAlignment.Center;
		box.AddChild( label );
		return box;
	}

	private static int TypeOf( SimulationStaffRole role ) => role switch
	{
		SimulationStaffRole.Handyman => 0,
		SimulationStaffRole.Mechanic => 2,
		SimulationStaffRole.Guard => 6,
		_ => 10,
	};
}
