using Godot;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Visitors;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The Training Room (title UITEXT 226): the employees, the one to send and the ability to learn
/// (ABILITIES). It needs a built train_rm. Training takes an experienced employee to the room.
/// </summary>
internal sealed partial class IncTrainingDialog : IncParkWindow
{
	private ushort? _selected;

	protected override string Caption => S( 226 );

	protected override string Explanation => T(
		"Build a Training Room, then choose an employee with 30 % experience or more and an ability.",
		"Construisez une salle de formation, puis choisissez un employé d'au moins 30 % d'expérience et une compétence." );

	public void Show( StaffMember? member )
	{
		_selected = member?.EntityId;
		Open();
	}

	private bool HasTrainingRoom => Level.PlacedAttractions().Any( root =>
		Level.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.WadName
			.StartsWith( "train_rm", System.StringComparison.OrdinalIgnoreCase ) == true );

	protected override void Fill( VBoxContainer content )
	{
		var columns = Row( 16 );
		columns.SizeFlagsVertical = SizeFlags.ExpandFill;
		content.AddChild( columns );

		var left = Column( 8 );
		left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		columns.AddChild( left );
		left.AddChild( Text( S( 578 ), 26, Colors.White ) );
		var side = Screen( columns, expand: false, width: 520 );
		var chosen = Wrapped( "", 28, Colors.White );
		var note = Wrapped( "", 24, Yellow );

		var list = Table( left, "Trainees",
			new[] { (S( 696 ), 0), (S( 228 ), 170), (S( 697 ), 150), (S( 698 ), 150) },
			() => (Level.Staff?.Members ?? (IReadOnlyList<StaffMember>)System.Array.Empty<StaffMember>())
				.Select( member => ((int)member.EntityId, new[]
				{
					member.Name.Replace( '\n', ' ' ),
					UiText.Personnel( "STAFF_TYPES", TypeOf( member.Role ) ),
					Level.Staff!.AbilityOf( member.EntityId ) is var known and > 0
						? UiText.Personnel( "ABILITIES", known ) : UiText.Personnel( "ABILITIES", 0 ),
					$"{Level.Staff!.ExperiencePercent( member.Experience )} %",
				}) ).ToList(),
			key => _selected = (ushort?)key );
		foreach ( var item in list.GetRoot().GetChildren() )
			if ( item.GetMetadata( 0 ).AsInt32() == _selected )
				item.Select( 0 );

		side.AddChild( chosen );
		side.AddChild( Text( S( 705 ), 24, Yellow ) );
		var abilities = new ItemList { Name = "Abilities", SizeFlagsVertical = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
		abilities.AddThemeFontSizeOverride( "font_size", 22 );
		side.AddChild( abilities );
		side.AddChild( note );
		var send = Push( "SendToTraining", S( 606 ), () =>
		{
			if ( _selected is { } id && abilities.GetSelectedItems() is [var row, ..] )
				Level.Visitors?.Train( id, abilities.GetItemMetadata( row ).AsInt32() );
		} );
		side.AddChild( send );

		ushort? listed = null;
		Live( () =>
		{
			var member = Level.Staff?.Members.FirstOrDefault( entry => entry.EntityId == _selected );
			var person = member == null ? null : Level.Visitors?.Employee( member.EntityId );
			chosen.Text = member?.Name.Replace( '\n', ' ' ) ?? S( 695 );
			if ( listed != _selected )
			{
				listed = _selected;
				abilities.Clear();
				var (first, last) = person == null ? (1, 0) : NativeVisitors.AbilitiesOf( person.Job );
				for ( int i = first; i <= last; i++ )
					abilities.SetItemMetadata( abilities.AddItem( UiText.Personnel( "ABILITIES", i ) ), i );
			}

			var ready = person != null && person.Learning == 0 &&
				person.Experience >= NativeVisitors.MinExperienceForTraining && HasTrainingRoom;
			send.Disabled = !ready || abilities.GetSelectedItems().Length == 0;
			note.Text = !HasTrainingRoom ? S( 233 )
				: member?.Role == SimulationStaffRole.Researcher ? S( 701 )
				: member?.Role == SimulationStaffRole.Entertainer ? S( 702 )
				: person == null ? ""
				: person.Learning != 0 ? T( "Training", "En formation" ) +
					$" : {person.TrainingProgress * 100 / NativeVisitors.TrainingLength} %"
				: person.Experience < NativeVisitors.MinExperienceForTraining
					? T( "Needs 30 % experience.", "Il faut 30 % d'expérience." ) : "";
		} );

		var status = Text( "", 24, Colors.White );
		content.AddChild( status );
		Live( () => status.Text = HasTrainingRoom ? S( 231 ) : S( 233 ) );
	}

	private static int TypeOf( SimulationStaffRole role ) => role switch
	{
		SimulationStaffRole.Handyman => 0,
		SimulationStaffRole.Mechanic => 2,
		SimulationStaffRole.Entertainer => 4,
		SimulationStaffRole.Guard => 6,
		SimulationStaffRole.Researcher => 8,
		_ => 10,
	};
}
