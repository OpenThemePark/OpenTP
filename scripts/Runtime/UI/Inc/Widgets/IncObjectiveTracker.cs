using Godot;
using System.Linq;

/// <summary>
/// The current objective and its progress in the top right corner, folding to its title.
/// An OpenTPI addition, off in the game options. It also marks the Park button once the
/// objective is ready, which the original does.
/// </summary>
public partial class IncObjectiveTracker : PanelContainer
{
	private ParkMissions _missions = null!;
	private LevelLoader _loader = null!;
	private Button _title = null!, _fold = null!;
	private VBoxContainer _lines = null!;
	private double _wait;
	private string _shown = "";

	public void Init( ParkMissions missions, LevelLoader loader, System.Action open )
	{
		_missions = missions;
		_loader = loader;
		Name = "ObjectiveTracker";
		ProcessMode = ProcessModeEnum.Always;
		AnchorLeft = AnchorRight = 1;
		AnchorTop = AnchorBottom = 0;
		GrowHorizontal = GrowDirection.Begin;
		OffsetRight = -16;
		OffsetLeft = -376;
		OffsetTop = 120;
		var back = new StyleBoxFlat { BgColor = new Color( 0.05f, 0.14f, 0.26f, 0.82f ) };
		back.SetCornerRadiusAll( 12 );
		back.SetContentMarginAll( 10 );
		AddThemeStyleboxOverride( "panel", back );

		var rows = new VBoxContainer();
		AddChild( rows );
		var head = new HBoxContainer();
		rows.AddChild( head );
		_title = Flat( "objective_title", "", open );
		_title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_title.ClipText = true;
		_title.Alignment = HorizontalAlignment.Left;
		head.AddChild( _title );
		head.AddChild( _fold = Flat( "objective_fold", "▾", () =>
		{
			GameOptions.ObjectiveTrackerFolded = !GameOptions.ObjectiveTrackerFolded;
			GameOptions.Save();
			_shown = "";
			_wait = 0;
		} ) );
		_lines = new VBoxContainer();
		rows.AddChild( _lines );
		Visible = false;
	}

	private static Button Flat( string name, string text, System.Action pressed )
	{
		var button = new Button { Name = name, Text = text, Flat = true, FocusMode = FocusModeEnum.None,
			MouseDefaultCursorShape = CursorShape.PointingHand };
		button.AddThemeFontSizeOverride( "font_size", 22 );
		button.Pressed += pressed;
		return button;
	}

	public override void _Process( double delta )
	{
		_wait -= delta;
		if ( _wait > 0 ) return;
		_wait = 0.5;

		foreach ( var park in GetTree().GetNodesInGroup( "park_toolbar" ).OfType<Button>().Where( b => b.Name == "giz_park" ) )
			SparkleHint.Set( park, _missions.AwaitingStart );

		Visible = GameOptions.ShowObjectiveTracker && _missions.Here && !_missions.Completed &&
			!_loader.CinematicPlaying && !UiWindowStack.HasAny;
		if ( !Visible ) return;

		var requirements = _missions.Requirements().Where( r => r.Kind != OpenTP.Simulation.Missions.MissionRequirementKind.Open ).ToList();
		bool folded = GameOptions.ObjectiveTrackerFolded;
		var words = requirements.Select( IncMissionDialog.Describe ).ToList();
		string now = $"{_missions.Number} {folded} {_missions.AwaitingStart} " +
			string.Join( "|", words.Select( w => w.Label + w.State ) );
		if ( now == _shown ) return;
		_shown = now;

		string name = UiText.Personnel( "OPERATION", _missions.Number ).Replace( '\n', ' ' );
		_title.Text = name.Length > 0 ? name : $"Mission {_missions.Number + 1}";
		_fold.Text = folded ? "▸" : "▾";
		foreach ( var child in _lines.GetChildren() )
		{
			_lines.RemoveChild( child );
			child.QueueFree();
		}
		for ( int i = 0; !folded && i < words.Count; i++ )
			Line( $"{(requirements[i].Met ? "✔" : "•")} {words[i].Label} : {words[i].State}",
				requirements[i].Met ? new Color( "9dffa0" ) : Colors.White );
		if ( !folded && _missions.AwaitingStart )
			Line( GameOptions.Language == GameLanguage.French ? "Tout est prêt : menu Parc, Objectifs."
				: "All set: Park menu, Objectives.", new Color( "ffe56b" ) );
		ResetSize();
	}

	private void Line( string text, Color colour )
	{
		var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart,
			CustomMinimumSize = new Vector2( 340, 0 ) };
		label.AddThemeFontSizeOverride( "font_size", 19 );
		label.AddThemeColorOverride( "font_color", colour );
		_lines.AddChild( label );
	}
}
