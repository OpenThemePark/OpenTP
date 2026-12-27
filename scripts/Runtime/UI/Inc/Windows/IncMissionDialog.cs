using Godot;
using OpenTP.Simulation.Missions;
using OpenTP.Simulation.Staff;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The "current objective" window, laid out as the original's: a mail from the company beside
/// a picture of what it asks for, with one tab for the mission and one for the challenges.
/// </summary>
public sealed partial class IncMissionDialog : Control
{
	private static Color Ink => Colors.White;
	private static Color Label_ => UiTheme.Color( "objectives/label" );
	private static Color Accent => UiTheme.Color( "objectives/accent" );
	private static Color Title => UiTheme.Color( "objectives/title" );
	private static Color Arrow => UiTheme.Color( "objectives/arrow" );

	// ui.wad/objectim.MD2 picture of each mission, matched on what the pictures show.
	private static readonly int[] MissionPictures = { 9, 11, 2, 14, 3, 7, 5, 4, 10, 12, 4, 16, 13, 15, 4, 6, 8, 3 };

	private enum Page { Mail, Details, Help }

	private ParkMissions _missions = null!;
	private LevelLoader _loader = null!;
	private Action _close = null!;
	private IReadOnlyList<ParkChallenge> _challenges = Array.Empty<ParkChallenge>();
	private readonly Dictionary<(string, int), Texture2D?> _images = new();

	private Label _window = null!, _heading = null!, _from = null!, _to = null!, _subject = null!, _words = null!;
	private TextureRect _picture = null!, _portrait = null!;
	private VBoxContainer _objective = null!, _offers = null!;
	private Tree _list = null!;
	private VBoxContainer _requirements = null!;
	private ScrollContainer _scroll = null!;
	private Button _objectivesTab = null!, _challengesTab = null!, _details = null!,
		_voice = null!, _proceed = null!, _test = null!, _accept = null!;
	private TextureRect _previousTab = null!, _nextTab = null!;

	private bool _onChallenges;
	private int _spoken;
	private int _challenge;
	private Page _page;

	private static bool French => GameOptions.Language == GameLanguage.French;
	private static string T( string english, string french ) => French ? french : english;

	public void Init( ParkMissions missions, LevelLoader loader )
	{
		_missions = missions;
		_loader = loader;
		_close = Close;
		Name = "MissionDialog";
		AddToGroup( "mission_dialog" );
		MouseFilter = MouseFilterEnum.Stop;
		ProcessMode = ProcessModeEnum.Always;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Visible = false;
	}

	public void Open()
	{
		_spoken = 0;
		_onChallenges = false;
		_page = Page.Mail;
		Build();
		if ( !Visible )
			UiWindowStack.Push( _close );
		Visible = true;
	}

	public void OpenChallenges()
	{
		Open();
		Tab( true );
	}

	public void Close()
	{
		UiWindowStack.Remove( _close );
		_loader.StopSpeech();
		Visible = false;
	}

	/// <summary>The challenges offered so far: unlocked by the campaign, and playable in this park.</summary>
	private List<ParkChallenge> Offered()
		=> _challenges.Where( c => c.Mission <= _missions.Number &&
			(c.Park == null || c.Park.Equals( _loader.CurrentLevel, StringComparison.OrdinalIgnoreCase )) ).ToList();

	private void Build()
	{
		if ( _window == null )
			BuildFrame();

		_window!.Text = Caption( _onChallenges ? 462 : 461 );
		Folder( _objectivesTab, !_onChallenges );
		Folder( _challengesTab, _onChallenges );
		_objective.Visible = !_onChallenges;
		_offers.Visible = _onChallenges;
		foreach ( var child in _requirements.GetChildren() )
			child.QueueFree();
		_to.Text = _loader.PlayerName ?? T( "Park manager", "Directeur du parc" );
		_scroll.ScrollVertical = 0;

		if ( _onChallenges )
			ShowChallenge();
		else
			ShowMission();

		if ( _page == Page.Help )
			_words.Text = T( "Objectives: the mission the company gave you. \"Details\" lists what is left to do.\n\nChallenges: offers with a prize, unlocked as the campaign goes. Use the arrows to read them.",
				"Objectifs : la mission confiée par la société. « Détails » liste ce qu'il reste à faire.\n\nDéfis : des offres avec une prime, débloquées au fil de la campagne. Les flèches permettent de les parcourir." );
		_requirements.Visible = _page == Page.Details;
		_words.Visible = _page != Page.Details;
		_details.Text = _page == Page.Mail ? Caption( 859 ) : T( "Back to the mail", "Revenir au message" );
		// The shoulder buttons switch tabs: said only with a pad at hand.
		_previousTab.Modulate = _nextTab.Modulate = new Color( 1, 1, 1, Input.GetConnectedJoypads().Count > 0 ? 1 : 0 );
		SizeTexts( this, SecondScreen.Instance?.Shows( this ) == true );
		ShowPadButtons();
	}

	// ── Pad: every action has its button, there is no cursor to move here ─────

	private Button _help = null!, _dismiss = null!;

	/// <summary>A button of the pad, already remapped.</summary>
	public void Pad( JoyButton button )
	{
		void Press( Button target )
		{
			if ( target.Visible && !target.Disabled )
				target.EmitSignal( BaseButton.SignalName.Pressed );
		}
		switch ( button )
		{
			case JoyButton.A: Press( _accept.Visible ? _accept : _proceed ); break;
			case JoyButton.B: Press( _dismiss ); break;
			case JoyButton.X: Press( _help ); break;
			case JoyButton.Y: Press( _voice ); break;
			case JoyButton.RightStick: Press( _details ); break;
			case JoyButton.LeftShoulder or JoyButton.RightShoulder:
				Press( button == JoyButton.LeftShoulder ? _objectivesTab : _challengesTab );
				break;
			case JoyButton.DpadUp or JoyButton.DpadDown:
				int by = button == JoyButton.DpadUp ? -1 : 1;
				if ( !_onChallenges )
				{
					_scroll.ScrollVertical += by * 120;
					break;
				}
				int count = Offered().Count;
				if ( count < 2 )
					break;
				_challenge = Math.Clamp( _challenge + by, 0, count - 1 );
				_page = Page.Mail;
				Build();
				break;
		}
	}

	private void ShowPadButtons()
	{
		bool pad = Input.GetConnectedJoypads().Count > 0;
		foreach ( var (button, prompt) in new[] { (_accept, "cross"), (_proceed, _accept.Visible ? "" : "cross"),
			(_voice, "triangle"), (_help, "square"), (_dismiss, "circle") } )
		{
			button.Icon = pad && prompt.Length > 0 ? GD.Load<Texture2D>( GameOptions.PadIcon( prompt ) ) : null;
			button.AddThemeConstantOverride( "icon_max_width", 40 );
		}
		if ( pad )
			_details.Text += "   (R3)";
	}


	// The lower screen is a few inches wide: its texts are written larger.
	private static void SizeTexts( Node node, bool small )
	{
		if ( node is Label or Button or Tree )
		{
			var control = (Control)node;
			if ( !control.HasMeta( "font_size" ) )
				control.SetMeta( "font_size", control.GetThemeFontSize( "font_size" ) );
			// Buttons grow less: the footer has to stay on one row.
			float factor = !small ? 1 : node is Button ? 1.15f : 1.45f;
			control.AddThemeFontSizeOverride( "font_size", Mathf.RoundToInt( control.GetMeta( "font_size" ).AsInt32() * factor ) );
		}
		foreach ( var child in node.GetChildren() )
			SizeTexts( child, small );
	}

	private void ShowMission()
	{
		int number = _missions.Number;
		var mission = _missions.Mission;
		var operation = ParkMissions.OperationName( number );
		_heading.Text = operation;
		_subject.Text = operation;
		_from.Text = UiText.Personnel( "TAG_SYSTEM", 173 );
		_portrait.Texture = Image( "mugshot.MD2", 0 );
		_picture.Texture = Image( "objectim.MD2", MissionPictures[number] );

		// The texts leave room for the mission's numbers, in the order of its ExitStatistic lines.
		var words = System.Text.RegularExpressions.Regex.Replace(
			UiText.Letter( _missions.Completed ? "OBJECTIVE_COMPLETE" : "MISSION_DESC", number ), @"\{(\d+)\}",
			match => mission != null && int.Parse( match.Groups[1].Value ) is var i && i < mission.ExitStatistics.Length
				? mission.ExitStatistics[i].TargetValue.ToString() : match.Value );
		_words.Text = $"{words}\n\n{_from.Text}\n{T( "President", "Président" )}, Theme Park Inc.";

		var park = mission == null ? "" : ParkName( ParkMissions.ParkOf( mission ) );
		if ( _challenges.Count == 0 && (mission?.RequiredPromotion > _missions.PromotionLevel || mission?.RequiredChallengeCount > 0) )
			_words.Text = MissingChallenges + "\n\n" + _words.Text;

		_requirements.AddChild( Text( T( "Objective status", "Statut de l'objectif" ), 22, Accent ) );
		if ( !_missions.Here )
			_requirements.AddChild( Text( T( $"Played in: {park}.", $"Se joue dans : {park}." ), 24, Ink ) );
		else
			foreach ( var requirement in _missions.Listed() )
			{
				_requirements.AddChild( Line( requirement ) );
				if ( requirement.Kind != MissionRequirementKind.Staff )
					continue;
				var names = string.Join( ", ", _missions.Assigned( requirement ) );
				var assigned = Text( $"      {Caption( 89 )} : {(names.Length > 0 ? names : "—")}", 21, Ink );
				assigned.AutowrapMode = TextServer.AutowrapMode.WordSmart;
				_requirements.AddChild( assigned );
			}

		_voice.Visible = true;
		_accept.Visible = false;
		_proceed.Visible = true;
		_proceed.Name = _missions.AwaitingStart ? "mission_activate" : "mission_close";
		_proceed.Text = T( "Start", "Commencer" );
		_proceed.Disabled = !_missions.AwaitingStart;
		SparkleHint.Set( _proceed, _proceed.Name == "mission_activate" );
		// Most conditions are not simulated yet: debug builds can pass a mission to try the rest.
		_test.Visible = OS.IsDebugBuild() && !_missions.Completed;
	}

	private static string MissingChallenges => T(
		"Challenges.sam is missing or unreadable. Promotions require this file. Put your original Challenges.sam in mods/Challenges/ and restart the game.",
		"Challenges.sam est absent ou illisible. Les promotions nécessitent ce fichier. Placez votre fichier original Challenges.sam dans mods/Challenges/ puis relancez le jeu." );

	private void ShowChallenge()
	{
		var offered = Offered();
		_list.Clear();
		var tree = _list.CreateItem();
		_challenge = Math.Clamp( _challenge, 0, Math.Max( 0, offered.Count - 1 ) );
		for ( int i = 0; i < offered.Count; i++ )
		{
			var line = _list.CreateItem( tree );
			line.SetText( 0, UiText.Personnel( "CHALLENGE_TITLES", offered[i].Id ) );
			// A loss is a past result. A review available again must agree with the Accept button.
			var state = _missions.ChallengeStateOf( offered[i].Id );
			var result = _missions.ChallengeWon( offered[i].Id );
			line.SetText( 1, state switch
			{
				ChallengeState.Offered => T( "Offered", "Proposé" ),
				ChallengeState.Preparing => T( "Preparing", "Préparation" ),
				ChallengeState.Running => T( "Running", "En cours" ),
				_ => result switch
				{
					true => T( "Won", "Réussi" ),
					false => T( "Lost", "Échoué" ),
					null => Caption( 65 ),
				},
			} );
			if ( state == ChallengeState.Offered && result == false )
				line.SetTooltipText( 1, T( "Last attempt failed. You can try again.", "Dernière tentative échouée. Vous pouvez réessayer." ) );
			line.SetTextAlignment( 1, HorizontalAlignment.Center );
			line.SetMetadata( 0, i );
			if ( i == _challenge )
				line.Select( 0 );
		}
		_voice.Visible = _test.Visible = _accept.Visible = false;
		// A challenge is accepted with its own button; the cross closes the window.
		_proceed.Name = "mission_close";
		_proceed.Visible = false;
		SparkleHint.Set( _proceed, false );
		if ( offered.Count == 0 )
		{
			_subject.Text = _from.Text = "—";
			_portrait.Texture = null;
			_words.Text = _challenges.Count == 0 ? MissingChallenges : Caption( 465 );
			return;
		}

		var challenge = offered[_challenge];
		// 0052bcd0..0052bdb2 reads a selected active offer once, with its ScriptIndex.
		if ( _spoken != challenge.Id )
		{
			_spoken = challenge.Id;
			if ( _missions.ChallengeStateOf( challenge.Id ) is ChallengeState.Offered or ChallengeState.Preparing or ChallengeState.Running )
				_loader.PlayChallengeSpeech( challenge );
			else
				_loader.StopSpeech();
		}
		_voice.Visible = true;
		_test.Visible = OS.IsDebugBuild();
		_accept.Visible = _missions.ChallengeStateOf( challenge.Id ) == OpenTP.Simulation.Missions.ChallengeState.Offered;
		var title = UiText.Personnel( "CHALLENGE_TITLES", challenge.Id );
		_subject.Text = title;
		// TAG_SYSTEM: 173 the president, then the five directors every other line from 178.
		int sender = Math.Clamp( challenge.Sender, 1, 6 );
		_from.Text = UiText.Personnel( "TAG_SYSTEM", sender == 1 ? 173 : 178 + 2 * (sender - 2) );
		_portrait.Texture = Image( "mugshot.MD2", sender - 1 );
		_portrait.SetMeta( "sender", sender );

		var numbers = new Dictionary<string, int>
		{
			["0"] = challenge.Preparation, ["1"] = challenge.Days, ["2"] = challenge.Target, ["5"] = challenge.SecondTarget,
		};
		var words = System.Text.RegularExpressions.Regex.Replace(
			UiText.Letter( "CHALLENGE_SPECIFIC", (challenge.Id - 1) * 3 ), @"\{(\d+)\}",
			match => numbers.TryGetValue( match.Groups[1].Value, out int n ) ? n.ToString() : match.Value );
		_words.Text = $"{words}\n\n{_from.Text}";

		_requirements.AddChild( Text( T( $"Time limit: {challenge.Days} days", $"Durée : {challenge.Days} jours" ), 26, Ink ) );
		if ( challenge.GoldenTickets > 0 )
			_requirements.AddChild( Text( T( "Golden tickets", "Tickets d'or" ) + $" : {challenge.GoldenTickets}", 26, Ink ) );
		if ( challenge.Cash > 0 )
			_requirements.AddChild( Text( T( "Cash prize", "Prime" ) + $" : ${challenge.Cash}", 26, Ink ) );
	}

	/// <summary>The texture of one state of an interface model.</summary>
	private Texture2D? Image( string model, int state )
	{
		if ( _images.TryGetValue( (model, state), out var known ) )
			return known;

		var node = _loader.BuildUiMd2DefaultPreviewNode( model, state );
		var mesh = node.FindChildren( "*", nameof(MeshInstance3D), true, false ).OfType<MeshInstance3D>().FirstOrDefault();
		var texture = (mesh?.GetActiveMaterial( 0 ) as BaseMaterial3D)?.AlbedoTexture;
		node.Free();
		return _images[(model, state)] = texture;
	}

	private void BuildFrame()
	{
		_challenges = ParkChallenges.Load();

		var shade = new ColorRect { Color = UiTheme.Color( "objectives/shade_color" ) };
		shade.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		AddChild( shade );

		var panel = IncWindowSkin.CenteredPanel( new Vector2( 1280, 880 ) );
		AddChild( panel );
		IncWindowSkin.Backdrop( panel );
		var frameRows = Column( 0 );
		frameRows.Size = panel.Size;
		panel.AddChild( frameRows );
		var titleBar = new PanelContainer();
		var plain = IncWindowSkin.Box( new Color( GameData.Active == OpenTP.GameTitle.World ? "1f5a2c" : "1f4e80" ), 32, 12 );
		plain.CornerRadiusBottomLeft = plain.CornerRadiusBottomRight = 0;
		plain.ContentMarginLeft = plain.ContentMarginRight = 40;
		titleBar.AddThemeStyleboxOverride( "panel", plain );
		frameRows.AddChild( titleBar );
		var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		foreach ( var (side, space) in new[] { ("margin_left", 40), ("margin_right", 40), ("margin_top", 18), ("margin_bottom", 30) } )
			margin.AddThemeConstantOverride( side, space );
		frameRows.AddChild( margin );
		var rows = Column( 14 );
		margin.AddChild( rows );

		var header = Row( 12 );
		titleBar.AddChild( header );
		_window = IncWindowSkin.Title( "", 1, 40 );
		header.AddChild( _window );
		var help = _help = IncWindowSkin.Help( 60, () => { _page = _page == Page.Help ? Page.Mail : Page.Help; Build(); } );
		help.Name = "mission_help";
		header.AddChild( help );
		var dismiss = _dismiss = IncWindowSkin.Close( 60, Close );
		dismiss.Name = "mission_dismiss";
		header.AddChild( dismiss );

		// Tabs resting on a plain sheet: the open one is part of it.
		var folder = Column( 0 );
		folder.SizeFlagsVertical = SizeFlags.ExpandFill;
		rows.AddChild( folder );
		var tabs = Row( 6 );
		folder.AddChild( tabs );
		_objectivesTab = Push( "mission_objectives", Caption( 463 ), () => Tab( false ) );
		_challengesTab = Push( "mission_challenges", Caption( 464 ), () => Tab( true ) );
		// The pad pictures the other windows use.
		TextureRect Shoulder( string name ) => new()
		{
			Texture = GD.Load<Texture2D>( $"res://content/input/ps_{name}.png" ), CustomMinimumSize = new Vector2( 52, 52 ),
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
		};
		tabs.AddChild( _previousTab = Shoulder( "l1" ) );
		tabs.AddChild( _objectivesTab );
		tabs.AddChild( _challengesTab );
		tabs.AddChild( _nextTab = Shoulder( "r1" ) );

		var sheet = IncWindowSkin.Sheet();
		folder.AddChild( sheet );
		var columns = Row( 26 );
		sheet.AddChild( columns );

		var sides = Column( 0 );
		sides.CustomMinimumSize = new Vector2( 390, 0 );
		columns.AddChild( sides );
		var left = _objective = Column( 24 );
		sides.AddChild( left );
		BuildOffers( sides );
		_heading = Text( "", 36, Title );
		_heading.HorizontalAlignment = HorizontalAlignment.Center;
		_heading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_heading.CustomMinimumSize = new Vector2( 0, 100 );
		_heading.VerticalAlignment = VerticalAlignment.Center;
		left.AddChild( _heading );
		var frame = new PanelContainer();
		frame.AddThemeStyleboxOverride( "panel", Screen() );
		left.AddChild( frame );
		_picture = Picture( new Vector2( 370, 370 ) );
		frame.AddChild( _picture );

		var screen = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		screen.AddThemeStyleboxOverride( "panel", Screen() );
		columns.AddChild( screen );
		var mail = Column( 14 );
		screen.AddChild( mail );

		// The head of the mail, as the original: sender, recipient, subject, the portrait to the right.
		var envelope = Row( 20 );
		mail.AddChild( envelope );
		var fields = Column( 4 );
		fields.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		envelope.AddChild( fields );
		_from = Text( "", 28, Ink );
		_from.AddThemeFontOverride( "font", new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.8f } );
		_from.ClipText = true;
		fields.AddChild( _from );
		Label Field( int caption )
		{
			var line = Row( 10 );
			fields.AddChild( line );
			line.AddChild( Text( Caption( caption ), 21, Label_ ) );
			var value = Text( "", 21, Ink );
			value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			value.ClipText = true;
			line.AddChild( value );
			return value;
		}
		_to = Field( 855 );
		_subject = Field( 857 );
		// A square picture on the right, as in the original.
		_portrait = Picture( new Vector2( 128, 128 ) );
		_portrait.Name = "mission_portrait";
		envelope.AddChild( _portrait );

		_scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill };
		mail.AddChild( _scroll );
		var body = Column( 10 );
		body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_scroll.AddChild( body );
		_words = Text( "", 22, Ink );
		_words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		body.AddChild( _words );
		_requirements = Column( 10 );
		body.AddChild( _requirements );

		var bar = Row( 12 );
		mail.AddChild( bar );
		_details = Push( "mission_details", "", () => { _page = _page == Page.Mail ? Page.Details : Page.Mail; Build(); } );
		_details.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		bar.AddChild( _details );

		var footer = Row( 16 );
		footer.Alignment = BoxContainer.AlignmentMode.End;
		rows.AddChild( footer );
		// Debug builds only: the result of the mission, or of the challenge on screen.
		_test = Push( "mission_test", T( "Test: pass", "Test : réussir" ), () => Decide( true ) );
		footer.AddChild( _test );
		_accept = Push( "mission_accept", T( "Accept", "Accepter" ), () =>
		{
			if ( Offered() is var offered && _challenge < offered.Count && _missions.AcceptChallenge( offered[_challenge].Id ) )
				Build();
		} );
		footer.AddChild( _accept );
		_voice = Push( "mission_voice", T( "Listen again", "Réécouter" ), () =>
		{
			if ( !_onChallenges )
				_missions.Speak();
			else if ( Offered() is var offered && _challenge < offered.Count )
				_loader.PlayChallengeSpeech( offered[_challenge] );
		} );
		footer.AddChild( _voice );
		_proceed = Push( "mission_close", "", () =>
		{
			bool clear = _proceed.Name == "mission_activate";
			Close();
			if ( clear )
				_missions.Complete();
		} );
		_proceed.CustomMinimumSize = new Vector2( 360, 68 );
		_proceed.AddThemeStyleboxOverride( "disabled", IncWindowSkin.Box( UiTheme.Color( "objectives/proceed_disabled" ), 14, 12 ) );
		_proceed.AddThemeColorOverride( "font_disabled_color", UiTheme.Color( "objectives/proceed_font_disabled_color" ) );
		footer.AddChild( _proceed );

		_missions.Announce += () => { if ( Visible ) Build(); };
	}

	private const float ScrollSpeed = 900;

	// The right stick scrolls the mail.
	public override void _Process( double delta )
	{
		if ( !IsVisibleInTree() )
			return;
		foreach ( int pad in Input.GetConnectedJoypads() )
		{
			float push = Input.GetJoyAxis( pad, JoyAxis.RightY );
			if ( Mathf.Abs( push ) > 0.2f )
				_scroll.ScrollVertical += (int)Math.Round( push * ScrollSpeed * delta );
		}
	}

	// Shoulder buttons switch tabs.
	public override void _Input( InputEvent input )
	{
		if ( !IsVisibleInTree() ||
			 input is not InputEventJoypadButton { ButtonIndex: JoyButton.LeftShoulder or JoyButton.RightShoulder } shoulder )
			return;
		bool challenges = shoulder.ButtonIndex == JoyButton.RightShoulder;
		if ( shoulder.Pressed && challenges != _onChallenges )
			Tab( challenges );
		GetViewport().SetInputAsHandled();
	}

	/// <summary>The challenges side: every offer with its status, and a note under them.</summary>
	private void BuildOffers( VBoxContainer side )
	{
		_offers = Column( 14 );
		_offers.SizeFlagsVertical = SizeFlags.ExpandFill;
		side.AddChild( _offers );

		var headers = Row( 8 );
		_offers.AddChild( headers );
		foreach ( var (caption, width) in new[] { (Caption( 757 ), 0), (T( "Status", "État" ), 130) } )
		{
			var header = new PanelContainer { CustomMinimumSize = new Vector2( width, 56 ),
				SizeFlagsHorizontal = width == 0 ? SizeFlags.ExpandFill : SizeFlags.Fill };
			header.AddThemeStyleboxOverride( "panel", IncWindowSkin.Box( UiTheme.Color( "objectives/header_panel" ), 10, 8 ) );
			var label = Text( caption, 25, Colors.White );
			label.HorizontalAlignment = HorizontalAlignment.Center;
			header.AddChild( label );
			headers.AddChild( header );
		}

		_list = new Tree { Name = "mission_offers", Columns = 2, HideRoot = true, SelectMode = Tree.SelectModeEnum.Row,
			SizeFlagsVertical = SizeFlags.ExpandFill };
		_list.SetColumnExpand( 0, true );
		_list.SetColumnExpand( 1, false );
		_list.SetColumnCustomMinimumWidth( 1, 130 );
		_list.AddThemeFontSizeOverride( "font_size", 23 );
		_list.AddThemeStyleboxOverride( "panel", Screen() );
		_list.ItemSelected += () =>
		{
			int chosen = _list.GetSelected().GetMetadata( 0 ).AsInt32();
			if ( chosen == _challenge )
				return;
			_challenge = chosen;
			_page = Page.Mail;
			// The list is rebuilt, which it refuses while it is still reporting the click.
			Callable.From( Build ).CallDeferred();
		};
		_offers.AddChild( _list );

		var note = new PanelContainer { CustomMinimumSize = new Vector2( 0, 130 ) };
		note.AddThemeStyleboxOverride( "panel", Screen() );
		var words = Text( T( "Each park offers its own challenges, once its mission and conditions are met.",
			"Chaque parc propose ses propres défis, une fois la mission et les conditions atteintes." ), 23, Label_ );
		words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		words.VerticalAlignment = VerticalAlignment.Center;
		note.AddChild( words );
		_offers.AddChild( note );
	}

	private void Decide( bool won )
	{
		if ( _onChallenges )
		{
			if ( Offered() is var offered && _challenge < offered.Count )
			{
				_missions.Resolve( offered[_challenge], won );
				Build();
				_loader.PlayChallengeNotice( offered[_challenge], won );
			}
		}
		else if ( won )
		{
			Close();
			_missions.Complete();
		}
		else
		{
			// A failed mission gets its manager dismissed.
			Close();
			_loader.EndPark( ParkOutcome.Dismissed );
		}
	}

	private void Tab( bool challenges )
	{
		_loader.StopSpeech();
		_spoken = 0;
		_onChallenges = challenges;
		_page = Page.Mail;
		Build();
	}

	/// <summary>A condition and where it stands, in words.</summary>
	internal static (string Label, string State) Describe( MissionRequirement requirement )
	{
		string label = requirement.Kind switch
		{
			MissionRequirementKind.ResearchLab => T( "Build a research lab", "Construire un labo de recherche" ),
			MissionRequirementKind.Research => T( "Research how to clear the obstacle", "Faire rechercher la solution à l'obstacle" ),
			MissionRequirementKind.GoldenTickets => T( "Golden tickets", "Tickets d'or" ),
			MissionRequirementKind.Staff => T( "Trained staff", "Personnel formé" ) +
				$" : {Role( requirement.Role )} — {UiText.Personnel( "ABILITIES", requirement.Ability )}",
			MissionRequirementKind.Open => T( "Open the new area", "Ouvrir le nouvel espace" ),
			MissionRequirementKind.Promotion => T( "Promotion level", "Niveau de promotion" ),
			MissionRequirementKind.Challenges => T( "Challenges won in the other park", "Défis réussis dans le parc demandé" ),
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
		return (label, state);
	}

	private static Control Line( MissionRequirement requirement )
	{
		var (label, state) = Describe( requirement );
		bool counted = requirement.Target > 1;

		var row = Row( 12 );
		var mark = Text( requirement.Met ? "✔" : "", 24, UiTheme.Color( "objectives/mark" ) );
		mark.CustomMinimumSize = new Vector2( 24, 0 );
		row.AddChild( mark );
		var lines = Column( 0 );
		lines.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild( lines );
		var name = Text( label, 22, Ink );
		name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		lines.AddChild( name );
		if ( counted || requirement.Current == null )
			lines.AddChild( Text( state, 19, requirement.Current == null ? Ink with { A = 0.5f } : Accent ) );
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

	/// <summary>An interface string on one line.</summary>
	private static string Caption( int id ) => UiText.Get( id ).Replace( '\n', ' ' );

	private static string ParkName( string park )
	{
		// THEMENAMES: 0 Land of Invention, 1 Arctic zone, 3 Arabian Nights.
		var name = UiText.Personnel( "THEMENAMES", park switch { "science" => 0, "water" => 1, _ => 3 } );
		return name.Length > 0 ? name : park;
	}

	private static HBoxContainer Row( int separation )
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride( "separation", separation );
		return row;
	}

	private static VBoxContainer Column( int separation )
	{
		var column = new VBoxContainer();
		column.AddThemeConstantOverride( "separation", separation );
		return column;
	}

	private static Label Text( string text, int size, Color colour )
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride( "font_size", size );
		label.AddThemeColorOverride( "font_color", colour );
		return label;
	}

	private static TextureRect Picture( Vector2 size ) => new()
	{
		CustomMinimumSize = size,
		ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
		StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
		TextureFilter = TextureFilterEnum.Linear,
		SizeFlagsVertical = SizeFlags.ShrinkBegin,
	};

	/// <summary>The black, blue-rimmed screen of the mail and of the picture.</summary>
	private static StyleBoxFlat Screen()
	{
		var box = Box( Colors.Black, 16, 14 );
		box.BorderColor = UiTheme.Color( "objectives/border_color" );
		box.SetBorderWidthAll( UiTheme.Size( "screen_rim" ) );
		return box;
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
		var button = new Button { Name = name, Text = text, CustomMinimumSize = new Vector2( 240, 58 ),
			FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
		button.AddThemeFontSizeOverride( "font_size", 27 );
		Look( button );
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		button.Pressed += pressed;
		return button;
	}

	/// <summary>A folder tab: the open one takes the content's colour, the others stay dimmed.</summary>
	private void Folder( Button tab, bool open )
	{
		foreach ( var state in new[] { "normal", "hover", "pressed" } )
		{
			var box = Box( open ? IncWindowSkin.SheetColour : state == "normal" ? UiTheme.Color( "objectives/box_normal" ) : UiTheme.Color( "objectives/box_normal_2" ), 14, 12 );
			box.CornerRadiusBottomLeft = box.CornerRadiusBottomRight = 0;
			tab.AddThemeStyleboxOverride( state, box );
		}
		foreach ( var state in new[] { "font_color", "font_hover_color", "font_pressed_color" } )
			tab.AddThemeColorOverride( state, Colors.White );
	}

	/// <summary>Blue button.</summary>
	private static void Look( Button button )
	{
		foreach ( var (state, colour) in new[] { ("normal", "1d4f86"), ("hover", "3f9bea"), ("pressed", "256bb0") } )
		{
			var box = Box( new Color( colour ), 10, 10 );
			box.BorderColor = UiTheme.Color( "objectives/border_color_2" );
			box.SetBorderWidthAll( UiTheme.Size( "button_border" ) );
			button.AddThemeStyleboxOverride( state, box );
		}
		foreach ( var state in new[] { "font_color", "font_hover_color", "font_pressed_color" } )
			button.AddThemeColorOverride( state, Colors.White );
	}
}
