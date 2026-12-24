using Godot;
using OpenTP.Simulation.Staff;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The Training Room (title UITEXT 226): the employees, the one to send and the ability to learn
/// (ABILITIES). It needs a built train_rm. Training itself is not simulated, so nobody can be sent.
/// </summary>
internal sealed partial class IncTrainingDialog : IncParkWindow
{
	private ushort? _selected;

	protected override string Caption => S( 226 );

	protected override string Explanation => T(
		"Build a Training Room, then choose the employee to train. Training is not simulated yet.",
		"Construisez une salle de formation, puis choisissez l'employé à former. La formation n'est pas encore simulée." );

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
					NotAvailable,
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
		// 1..14 of ABILITIES.str; 0 is "None". Which role learns which is not read from the game.
		for ( int i = 1; i <= 14; i++ )
			abilities.AddItem( UiText.Personnel( "ABILITIES", i ), selectable: false );
		side.AddChild( abilities );
		side.AddChild( note );
		var send = Push( "SendToTraining", S( 606 ), null );
		send.Disabled = true;
		side.AddChild( send );

		Live( () =>
		{
			var member = Level.Staff?.Members.FirstOrDefault( entry => entry.EntityId == _selected );
			chosen.Text = member?.Name.Replace( '\n', ' ' ) ?? S( 695 );
			abilities.Visible = member?.Role is not (SimulationStaffRole.Researcher or SimulationStaffRole.Entertainer);
			note.Text = !HasTrainingRoom ? S( 233 )
				: member?.Role == SimulationStaffRole.Researcher ? S( 701 )
				: member?.Role == SimulationStaffRole.Entertainer ? S( 702 )
				: T( "Training is not available yet.", "La formation n'est pas encore disponible." );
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
