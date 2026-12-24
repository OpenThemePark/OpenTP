using Godot;
using OpenTP.Simulation.Missions;
using OpenTP.Simulation.Staff;
using System;

/// <summary>
/// The mission window: the operation's name, the director's words, and what remains to be done.
/// </summary>
public sealed partial class IncMissionDialog : Control
{
	private static readonly Color Header = new( "4a9bd4" ), Sheet = new( "e6e7e9" ), Footer = new( "c9cbce" ),
		Accent = new( "2f7fbd" ), Ink = new( "333a40" );

	private ParkMissions _missions = null!;
	private Action _close = null!;
	private Label _title = null!, _subtitle = null!, _words = null!;
	private VBoxContainer _requirements = null!;
	private Button _next = null!, _test = null!;

	private static bool French => GameOptions.Language == GameLanguage.French;
	private static string T( string english, string french ) => French ? french : english;

	public void Init( ParkMissions missions )
	{
		_missions = missions;
		_close = Close;
		Name = "MissionDialog";
		MouseFilter = MouseFilterEnum.Stop;
		ProcessMode = ProcessModeEnum.Always;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Visible = false;
	}

	public void Open()
	{
		Build();
		if ( !Visible )
			UiWindowStack.Push( _close );
		Visible = true;
	}

	public void Close()
	{
		UiWindowStack.Remove( _close );
		Visible = false;
	}

	private void Build()
	{
		if ( _title == null )
			BuildFrame();

		int number = _missions.Number;
		var mission = _missions.Mission;
		var operation = UiText.Personnel( "OPERATION", number );
		_title!.Text = operation.Length > 0 ? operation : T( "Mission", "Mission" );
		var park = mission == null ? "" : ParkName( ParkMissions.ParkOf( mission ) );
		_subtitle.Text = $"Mission {number + 1} / {ParkMissions.Count}   ·   {park}";
		// The texts leave room for the mission's numbers, in the order of its ExitStatistic lines.
		_words.Text = System.Text.RegularExpressions.Regex.Replace(
			UiText.Personnel( _missions.Completed ? "OBJECTIVE_COMPLETE" : "MISSION_DESC", number ), @"\{(\d+)\}",
			match => mission != null && int.Parse( match.Groups[1].Value ) is var i && i < mission.ExitStatistics.Length
				? mission.ExitStatistics[i].TargetValue.ToString() : match.Value );

		foreach ( var child in _requirements.GetChildren() )
			child.QueueFree();
		if ( !_missions.Here )
			_requirements.AddChild( Text( T( $"Played in: {park}.", $"Se joue dans : {park}." ), 26, Accent ) );
		else
			foreach ( var requirement in _missions.Requirements() )
				_requirements.AddChild( Line( requirement ) );

		_next.Visible = _missions.Completed && number < ParkMissions.Count - 1;
		// Most conditions are not simulated yet: debug builds can pass a mission to try the rest.
		_test.Visible = OS.IsDebugBuild() && !_missions.Completed;
	}

	private void BuildFrame()
	{
		var shade = new ColorRect { Color = new Color( 0, 0, 0, 0.35f ) };
		shade.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		AddChild( shade );

		var panel = new PanelContainer { Position = new Vector2( 240, 80 ), Size = new Vector2( 1200, 850 ) };
		panel.AddThemeStyleboxOverride( "panel", Box( Sheet, 28, 0 ) );
		AddChild( panel );
		var split = new VBoxContainer();
		split.AddThemeConstantOverride( "separation", 0 );
		panel.AddChild( split );

		var header = new PanelContainer();
		var headerBox = Box( Header, 0, 22 );
		headerBox.CornerRadiusTopLeft = headerBox.CornerRadiusTopRight = 28;
		header.AddThemeStyleboxOverride( "panel", headerBox );
		split.AddChild( header );
		var top = new VBoxContainer();
		header.AddChild( top );
		_title = Text( "", 42, Colors.White );
		_subtitle = Text( "", 24, new Color( 1, 1, 1, 0.8f ) );
		top.AddChild( _title );
		top.AddChild( _subtitle );

		var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		foreach ( var side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" } )
			margin.AddThemeConstantOverride( side, 30 );
		split.AddChild( margin );
		var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		margin.AddChild( scroll );
		var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		body.AddThemeConstantOverride( "separation", 24 );
		scroll.AddChild( body );
		_words = Text( "", 28, Ink );
		_words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		body.AddChild( _words );
		body.AddChild( Text( T( "OBJECTIVES", "OBJECTIFS" ), 24, Accent ) );
		_requirements = new VBoxContainer();
		_requirements.AddThemeConstantOverride( "separation", 8 );
		body.AddChild( _requirements );

		var bottom = new PanelContainer();
		var bottomBox = Box( Footer, 0, 16 );
		bottomBox.CornerRadiusBottomLeft = bottomBox.CornerRadiusBottomRight = 28;
		bottom.AddThemeStyleboxOverride( "panel", bottomBox );
		split.AddChild( bottom );
		var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
		footer.AddThemeConstantOverride( "separation", 16 );
		bottom.AddChild( footer );
		_test = Push( "mission_test", T( "Test: pass", "Test : réussir" ), _missions.Complete );
		footer.AddChild( _test );
		footer.AddChild( Push( "mission_voice", T( "Listen again", "Réécouter" ), _missions.Speak ) );
		_next = Push( "mission_next", T( "Next mission", "Mission suivante" ), () => { _missions.Next(); Close(); } );
		footer.AddChild( _next );
		footer.AddChild( Push( "mission_close", T( "Close", "Fermer" ), Close ) );
		_missions.Announce += () => { if ( Visible ) Build(); };
	}

	private static Control Line( MissionRequirement requirement )
	{
		string label = requirement.Kind switch
		{
			MissionRequirementKind.ResearchLab => T( "Build a research lab", "Construire un labo de recherche" ),
			MissionRequirementKind.Research => T( "Research how to clear the obstacle", "Faire rechercher la solution à l'obstacle" ),
			MissionRequirementKind.GoldenTickets => T( "Golden tickets", "Tickets d'or" ),
			MissionRequirementKind.Staff => T( "Trained staff", "Personnel formé" ) +
				$" : {Role( requirement.Role )} — {UiText.Personnel( "ABILITIES", requirement.Ability )}",
			MissionRequirementKind.Open => T( "Open the new area", "Ouvrir le nouvel espace" ),
			_ => requirement.Statistic switch
			{
				MissionStatisticType.BankBalance => T( "Money in the bank, loans excluded", "Argent en banque, emprunts exclus" ),
				MissionStatisticType.VisitorsInPark => T( "Visitors in the park", "Visiteurs dans le parc" ),
				MissionStatisticType.ParkAwards => T( "Park awards", "Prix du parc" ),
				MissionStatisticType.SharePercent => T( "Share of the company (%)", "Actions de la société (%)" ),
				_ => "?",
			},
		};
		bool counted = requirement.Target > 1;
		string state = requirement.Current is { } current
			? counted ? $"{Math.Min( current, requirement.Target )} / {requirement.Target}" : requirement.Met ? T( "Done", "Fait" ) : T( "To do", "À faire" )
			: (counted ? $"{requirement.Target} — " : "") + T( "not simulated yet", "pas encore simulé" );

		var row = new HBoxContainer();
		row.AddThemeConstantOverride( "separation", 16 );
		var mark = Text( requirement.Met ? "✔" : "•", 28, requirement.Met ? new Color( "1c8a50" ) : Accent );
		mark.CustomMinimumSize = new Vector2( 32, 0 );
		row.AddChild( mark );
		var name = Text( label, 26, Ink );
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		row.AddChild( name );
		row.AddChild( Text( state, 24, requirement.Current == null ? Ink with { A = 0.5f } : Accent ) );
		return row;
	}

	private static string Role( SimulationStaffRole role ) => role switch
	{
		SimulationStaffRole.Handyman => T( "handyman", "balayeur" ),
		SimulationStaffRole.Mechanic => T( "mechanic", "ingénieur" ),
		SimulationStaffRole.Entertainer => T( "entertainer", "animateur" ),
		SimulationStaffRole.Guard => T( "guard", "gardien" ),
		SimulationStaffRole.Researcher => T( "researcher", "chercheur" ),
		_ => T( "gardener", "jardinier" ),
	};

	private static string ParkName( string park )
	{
		// THEMENAMES: 0 Land of Invention, 1 Arctic zone, 3 Arabian Nights.
		var name = UiText.Personnel( "THEMENAMES", park switch { "science" => 0, "water" => 1, _ => 3 } );
		return name.Length > 0 ? name : park;
	}

	private static Label Text( string text, int size, Color colour )
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride( "font_size", size );
		label.AddThemeColorOverride( "font_color", colour );
		return label;
	}

	private static StyleBoxFlat Box( Color colour, int radius, int margin )
	{
		var box = new StyleBoxFlat { BgColor = colour };
		box.SetCornerRadiusAll( radius );
		box.SetContentMarginAll( margin );
		return box;
	}

	private static Button Push( string name, string text, Action pressed )
	{
		var button = new Button { Name = name, Text = text, CustomMinimumSize = new Vector2( 220, 62 ),
			FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
		button.AddThemeFontSizeOverride( "font_size", 28 );
		foreach ( var (state, colour) in new[] { ("normal", Colors.White), ("hover", new Color( "d5e9f7" )), ("pressed", new Color( "c2def2" )) } )
			button.AddThemeStyleboxOverride( state, Box( colour, 14, 14 ) );
		foreach ( var state in new[] { "font_color", "font_hover_color", "font_pressed_color" } )
			button.AddThemeColorOverride( state, Accent );
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		button.Pressed += pressed;
		return button;
	}
}
