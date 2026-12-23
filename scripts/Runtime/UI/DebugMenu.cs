using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

/// <summary>
/// In-game debug overlay.  Press F1 to toggle.
///
/// Tabs:
///   Level    — switch levels without restarting; shows texture-cache priority and level SAM data.
///   SAM      — browse all object SAM files for the current level by category, in load order.
///   Advisor  — click a speech entry to call the advisor.
///
/// Attach to any Node.  Call Init() from Main after TpiLoader and LevelLoader are ready.
/// </summary>
public partial class DebugMenu : CanvasLayer
{
	private LevelLoader _loader  = null!;
	private Camera3D    _camera  = null!;
	private Control     _panel   = null!;
	private TabContainer _tabs   = null!;
	private Label? _cameraPositionLabel;
	private double _cameraPositionRefreshTimer;
	private double _audioRefreshTimer;

	// Level tab widgets
	private Label?         _currentLevelLabel;
	private OptionButton _missionPicker = null!;
	private Label _perimeter = null!;
	private RichTextLabel? _levelSamLabel;
	private CheckBox?      _parkOpenCheck;
	private CheckBox?      _tileGridDebugCheck;

	// SAM tab state
	private readonly List<TpiObjectInfo> _allSamObjects = new();
	private TpiLevelInfo? _levelSam;
	private OptionButton? _samCategoryOption;
	private ItemList?     _samList;
	private RichTextLabel? _samDetail;

	private RichTextLabel? _audioStatusLabel;
	private ItemList? _audioTrackList;
	private Button? _audioPlayButton;
	private Button? _audioPauseButton;
	private Button? _audioResumeButton;
	private Button? _audioStopButton;
	private Button? _audioNextButton;
	private DebugSoundEffectPlayer? _debugSfxPlayer;
	private RichTextLabel? _audioSfxStatusLabel;
	private OptionButton? _audioSfxBankOption;
	private ItemList? _audioSfxList;
	private Button? _audioSfxPlayButton;
	private Button? _audioSfxStopButton;
	private string _audioSfxBankLevel = "";

	private static readonly string[] LevelNames =
		{ "science", "water", "arabian", "jungle", "hallow", "fantasy", "space", "wIntro", "lobby" };

	private static readonly (string dir, string cat)[] SamCategories =
	{
		("rides",      "ride"),
		("shops",      "shop"),
		("features",   "feature"),
		("obstacles",  "obstacle"),
		("sideshows",  "sideshow"),
		("Facilities", "facility"),
		("upgrades",   "upgrade"),
	};

	// ── Public API ────────────────────────────────────────────────────────────

	public void Init(
		LevelLoader loader,
		Camera3D camera )
	{
		_loader = loader;
		_camera = camera;
		Layer   = 200;
		_debugSfxPlayer = new DebugSoundEffectPlayer();
		AddChild( _debugSfxPlayer );
		BuildUI();
		PopulateUiBuilderPalette();
		_panel.Visible = false;
	}

	// ── Input ─────────────────────────────────────────────────────────────────

	public override void _UnhandledInput( InputEvent ev )
	{
		if ( ev is not InputEventKey key || !key.Pressed || key.Echo )
			return;

		if ( key.Keycode == Key.F1 )
		{
			_panel.Visible = !_panel.Visible;
			if ( _panel.Visible )
			{
				RefreshAll();
				SyncDebugTileGridVisibility();
			}
			else
			{
				HideDebugTileGrid();
			}
			GetViewport().SetInputAsHandled();
			return;
		}

		if ( key.Keycode == Key.F2 && _panel.Visible )
		{
			ToggleUiBuilderFullscreen();
			GetViewport().SetInputAsHandled();
			return;
		}

		if ( key.Keycode == Key.Delete && _panel.Visible && IsUiBuilderTabActive() )
		{
			DeleteSelectedUiBuilderItem();
			GetViewport().SetInputAsHandled();
		}
	}

	public override void _Process( double delta )
	{
		if ( _panel.Visible )
		{
			_cameraPositionRefreshTimer -= delta;
			if ( _cameraPositionRefreshTimer <= 0.0 )
			{
				_cameraPositionRefreshTimer = 0.1;
				UpdateCameraPositionLabel();
			}

			if ( IsDebugTabActive( "Audio" ) )
			{
				_audioRefreshTimer -= delta;
				if ( _audioRefreshTimer <= 0.0 )
				{
					_audioRefreshTimer = 0.25;
					RefreshAudioTab();
				}
			}

		}
	}

	// ── UI construction ───────────────────────────────────────────────────────

	private void BuildUI()
	{
		// Full-height panel anchored to the right edge, 840 px wide.
		_panel = new Panel { Name = "DebugPanel" };
		_panel.AnchorLeft   = 1.0f;  _panel.AnchorRight  = 1.0f;
		_panel.AnchorTop    = 0.0f;  _panel.AnchorBottom = 1.0f;
		_panel.OffsetLeft   = -840;  _panel.OffsetRight  = 0;
		_panel.OffsetTop    = 0;     _panel.OffsetBottom = 0;
		_panel.AddToGroup( "debug_menu_panels" );

		var style = new StyleBoxFlat
		{
			BgColor         = new Color( 0.025f, 0.03f, 0.045f, 0.68f ),
			BorderColor     = new Color( 0.58f, 0.82f, 1.0f, 0.45f ),
			BorderWidthLeft = 2,
			CornerRadiusTopLeft = 8,
			CornerRadiusBottomLeft = 8,
		};
		_panel.AddThemeStyleboxOverride( "panel", style );
		_panel.Theme = BuildDebugMenuTheme();
		AddChild( _panel );

		// Margin + vbox inside the panel
		var margin = new MarginContainer();
		margin.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		margin.AddThemeConstantOverride( "margin_left",   8 );
		margin.AddThemeConstantOverride( "margin_right",  8 );
		margin.AddThemeConstantOverride( "margin_top",    8 );
		margin.AddThemeConstantOverride( "margin_bottom", 8 );
		_panel.AddChild( margin );

		var vbox = new VBoxContainer();
		margin.AddChild( vbox );

		var headerRow = new HBoxContainer();
		vbox.AddChild( headerRow );

		var header = new Label
		{
			Text = "DEBUG  [F1 to close]",
			HorizontalAlignment = HorizontalAlignment.Center,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		header.AddThemeColorOverride( "font_color", new Color( 0.55f, 0.85f, 1.0f ) );
		headerRow.AddChild( header );

		_cameraPositionLabel = new Label
		{
			Text = "Cam: 0.0, 0.0, 0.0  FPS: 0",
			HorizontalAlignment = HorizontalAlignment.Right,
		};
		_cameraPositionLabel.AddThemeColorOverride( "font_color", new Color( 0.85f, 0.9f, 1.0f ) );
		_cameraPositionLabel.AddThemeFontSizeOverride( "font_size", 11 );
		headerRow.AddChild( _cameraPositionLabel );

		_tabs = new TabContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		vbox.AddChild( _tabs );

		BuildLevelTab();
		BuildSamTab();
		BuildAdvisorTab();
		BuildAudioTab();
		BuildWeatherTab();
		BuildAttractionsTab();
		var particles = new VBoxContainer { Name = "Particules" };
		particles.SetScript( GD.Load<GDScript>("res://scripts/Runtime/UI/ParticleBrowser.gd") );
		_tabs.AddChild( particles );
		BuildUiBuilderTab();
	}

	private static Theme BuildDebugMenuTheme()
	{
		var theme = new Theme();

		theme.SetStylebox( "normal", "Button", MakePillStyle( new Color( 0.12f, 0.23f, 0.34f, 0.72f ), new Color( 0.48f, 0.76f, 1f, 0.50f ) ) );
		theme.SetStylebox( "hover", "Button", MakePillStyle( new Color( 0.17f, 0.34f, 0.50f, 0.86f ), new Color( 0.66f, 0.88f, 1f, 0.75f ) ) );
		theme.SetStylebox( "pressed", "Button", MakePillStyle( new Color( 0.08f, 0.18f, 0.27f, 0.92f ), new Color( 0.92f, 0.78f, 0.30f, 0.82f ) ) );
		theme.SetStylebox( "disabled", "Button", MakePillStyle( new Color( 0.08f, 0.10f, 0.13f, 0.42f ), new Color( 0.35f, 0.42f, 0.50f, 0.28f ) ) );
		theme.SetColor( "font_color", "Button", new Color( 0.90f, 0.96f, 1f ) );
		theme.SetColor( "font_hover_color", "Button", Colors.White );
		theme.SetColor( "font_pressed_color", "Button", new Color( 1f, 0.90f, 0.48f ) );
		theme.SetColor( "font_disabled_color", "Button", new Color( 0.58f, 0.66f, 0.74f, 0.70f ) );
		theme.SetConstant( "h_separation", "Button", 7 );

		theme.SetStylebox( "tab_selected", "TabContainer", MakePillStyle( new Color( 0.14f, 0.30f, 0.44f, 0.88f ), new Color( 0.68f, 0.88f, 1f, 0.72f ) ) );
		theme.SetStylebox( "tab_unselected", "TabContainer", MakePillStyle( new Color( 0.07f, 0.10f, 0.15f, 0.52f ), new Color( 0.36f, 0.52f, 0.68f, 0.34f ) ) );
		theme.SetStylebox( "tab_hovered", "TabContainer", MakePillStyle( new Color( 0.11f, 0.22f, 0.32f, 0.72f ), new Color( 0.55f, 0.78f, 1f, 0.58f ) ) );
		theme.SetStylebox( "panel", "TabContainer", MakeRoundedPanel( new Color( 0.025f, 0.03f, 0.045f, 0.28f ), new Color( 0.35f, 0.55f, 0.75f, 0.18f ), 8 ) );
		theme.SetColor( "font_selected_color", "TabContainer", Colors.White );
		theme.SetColor( "font_unselected_color", "TabContainer", new Color( 0.74f, 0.84f, 0.94f ) );
		theme.SetConstant( "side_margin", "TabContainer", 4 );

		var listNormal = MakeRoundedPanel( new Color( 0.02f, 0.025f, 0.035f, 0.48f ), new Color( 0.42f, 0.62f, 0.82f, 0.28f ), 8 );
		theme.SetStylebox( "panel", "ItemList", listNormal );
		theme.SetStylebox( "selected", "ItemList", MakeRoundedPanel( new Color( 0.12f, 0.32f, 0.48f, 0.86f ), new Color( 0.70f, 0.90f, 1f, 0.60f ), 8 ) );
		theme.SetStylebox( "selected_focus", "ItemList", MakeRoundedPanel( new Color( 0.14f, 0.38f, 0.56f, 0.94f ), new Color( 1f, 0.82f, 0.25f, 0.80f ), 8 ) );
		theme.SetColor( "font_color", "ItemList", new Color( 0.88f, 0.94f, 1f ) );
		theme.SetColor( "font_selected_color", "ItemList", Colors.White );

		theme.SetStylebox( "normal", "LineEdit", MakeRoundedPanel( new Color( 0.02f, 0.025f, 0.035f, 0.55f ), new Color( 0.42f, 0.62f, 0.82f, 0.30f ), 8 ) );
		theme.SetStylebox( "focus", "LineEdit", MakeRoundedPanel( new Color( 0.04f, 0.08f, 0.12f, 0.78f ), new Color( 0.78f, 0.92f, 1f, 0.70f ), 8 ) );
		theme.SetColor( "font_color", "LineEdit", new Color( 0.90f, 0.96f, 1f ) );

		theme.SetStylebox( "normal", "TextEdit", MakeRoundedPanel( new Color( 0.02f, 0.025f, 0.035f, 0.50f ), new Color( 0.42f, 0.62f, 0.82f, 0.28f ), 8 ) );
		theme.SetStylebox( "focus", "TextEdit", MakeRoundedPanel( new Color( 0.04f, 0.08f, 0.12f, 0.72f ), new Color( 0.78f, 0.92f, 1f, 0.58f ), 8 ) );
		theme.SetColor( "font_color", "TextEdit", new Color( 0.90f, 0.96f, 1f ) );

		theme.SetStylebox( "normal", "OptionButton", MakePillStyle( new Color( 0.10f, 0.20f, 0.30f, 0.72f ), new Color( 0.48f, 0.76f, 1f, 0.48f ) ) );
		theme.SetStylebox( "hover", "OptionButton", MakePillStyle( new Color( 0.15f, 0.30f, 0.44f, 0.86f ), new Color( 0.66f, 0.88f, 1f, 0.70f ) ) );
		theme.SetStylebox( "pressed", "OptionButton", MakePillStyle( new Color( 0.08f, 0.18f, 0.27f, 0.92f ), new Color( 0.92f, 0.78f, 0.30f, 0.82f ) ) );
		theme.SetColor( "font_color", "OptionButton", new Color( 0.90f, 0.96f, 1f ) );

		return theme;
	}

	private static StyleBoxFlat MakePillStyle( Color bg, Color border )
	{
		var style = MakeRoundedPanel( bg, border, 16 );
		style.ContentMarginLeft = 12;
		style.ContentMarginRight = 12;
		style.ContentMarginTop = 5;
		style.ContentMarginBottom = 5;
		return style;
	}

	private static StyleBoxFlat MakeRoundedPanel( Color bg, Color border, int radius )
	{
		return new StyleBoxFlat
		{
			BgColor = bg,
			BorderColor = border,
			BorderWidthLeft = 1,
			BorderWidthTop = 1,
			BorderWidthRight = 1,
			BorderWidthBottom = 1,
			CornerRadiusTopLeft = radius,
			CornerRadiusTopRight = radius,
			CornerRadiusBottomLeft = radius,
			CornerRadiusBottomRight = radius,
			ContentMarginLeft = 8,
			ContentMarginRight = 8,
			ContentMarginTop = 4,
			ContentMarginBottom = 4,
		};
	}

	// ── Level tab ─────────────────────────────────────────────────────────────

	private void BuildLevelTab()
	{
		var tab = new VBoxContainer { Name = "Level" };
		_tabs.AddChild( tab );

		_currentLevelLabel = new Label { Text = "Current: —" };
		_currentLevelLabel.AddThemeColorOverride( "font_color", new Color( 1.0f, 0.9f, 0.4f ) );
		tab.AddChild( _currentLevelLabel );
		var rename = new HBoxContainer();
		var parkName = new LineEdit { Name = "ParkName", PlaceholderText = "Nom du parc sur Gates", MaxLength = 64, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		var apply = new Button { Text = "Appliquer" };
		parkName.TextSubmitted += name => _loader.ParkName = name;
		apply.Pressed += () => _loader.ParkName = parkName.Text;
		rename.AddChild(parkName);
		rename.AddChild(apply);
		tab.AddChild(rename);

		var missionRow = new HBoxContainer();
		tab.AddChild( missionRow );
		missionRow.AddChild( new Label { Text = "Current mission (preview)" } );
		_missionPicker = new OptionButton { Name = "MissionPreview" };
		missionRow.AddChild( _missionPicker );
		for ( int i = 0; i < LevelLoader.MissionCount; i++ )
			_missionPicker.AddItem( $"Miss{i:00}", i );
		_missionPicker.TooltipText = "Park limits at the start of this mission. Selecting a mission resets manual obstacle previews.";
		_missionPicker.AllowReselect = true;
		_missionPicker.ItemSelected += index => _loader.SelectPreviewMission( (int)index );
		_perimeter = new Label();
		missionRow.AddChild( _perimeter );
		_loader.PreviewChanged += RefreshMission;

		tab.AddChild( new HSeparator() );

		// Level buttons — 3 columns
		var grid = new GridContainer { Columns = 3 };
		grid.AddThemeConstantOverride( "h_separation", 4 );
		grid.AddThemeConstantOverride( "v_separation", 4 );
		tab.AddChild( grid );

		foreach ( var lvl in LevelNames )
		{
			var btn      = new Button { Text = lvl };
			var captured = lvl;
			btn.Pressed += () =>
			{
				_loader.Reload( captured );
				if ( _currentLevelLabel != null )
					_currentLevelLabel.Text = $"Current: {_loader.CurrentLevel}";
				if ( _parkOpenCheck != null )
					_parkOpenCheck.SetPressedNoSignal( false );
				RefreshAll();
			};
			grid.AddChild( btn );
		}

		tab.AddChild( new HSeparator() );

		// Park open/close toggle
		_parkOpenCheck = new CheckBox { Text = "Park Open" };
		_parkOpenCheck.Toggled += on =>
		{
			_loader.EntranceGate?.SetGateOpen( on );
			foreach ( var node in GetTree().GetNodesInGroup( "obstacle_controllers" ) )
			{
				if ( node is ObstacleController oc )
					oc.ParkOpen = on;
			}
		};
		tab.AddChild( _parkOpenCheck );

		var ticket = new Button { Name = "AddGoldenTicket", Text = "+1 Golden Ticket" };
		ticket.Pressed += LobbyProgress.AddDebugTicket;
		tab.AddChild( ticket );

		var ending = new HBoxContainer();
		ending.AddChild( new Label { Text = "End of park" } );
		// The buttons read like the screens they open, in the game's language.
		foreach ( var (text, outcome) in new[] { (UiString.SystemBankrupt, ParkOutcome.Bankrupt),
			(UiString.SystemFired, ParkOutcome.Dismissed), (UiString.SystemCongrats, ParkOutcome.Won) } )
		{
			var button = new Button { Name = "End" + outcome, Text = UiText.Get( text ).Replace( '\n', ' ' ) };
			var value = outcome;
			button.Pressed += () => _loader.EndPark( value );
			ending.AddChild( button );
		}
		tab.AddChild( ending );

		_tileGridDebugCheck = new CheckBox { Text = "Show tile grid", ButtonPressed = true };
		_tileGridDebugCheck.Toggled += _ => SyncDebugTileGridVisibility();
		tab.AddChild( _tileGridDebugCheck );

		tab.AddChild( new HSeparator() );

		// Texture priority info (static, always shown)
		var priorityLabel = new RichTextLabel { BbcodeEnabled = true, FitContent = true };
		priorityLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		priorityLabel.Text =
			"[color=#88ccff][b]Texture cache priority (lowest → highest)[/b][/color]\n" +
			"  sharetex.wad  (root + textures/ pathtex/ spathtex/)\n" +
			"  miscmesh.wad  (same subdirs)\n" +
			"[color=#ffcc66]  terrain.wad   (overrides all above)[/color]\n" +
			"Within each WAD: root < textures/ < pathtex/ < spathtex/ (last-write-wins)";
		tab.AddChild( priorityLabel );

		tab.AddChild( new HSeparator() );

		// Level SAM summary (filled by RefreshLevelSam)
		var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
		_levelSamLabel = new RichTextLabel { BbcodeEnabled = true, FitContent = true };
		_levelSamLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		_levelSamLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		scroll.AddChild( _levelSamLabel );
		tab.AddChild( scroll );
	}

	private void RefreshLevelSam()
	{
		if ( _levelSamLabel == null ) return;
		if ( _levelSam == null ) { _levelSamLabel.Text = "(no level SAM loaded)"; return; }

		var sb = new StringBuilder();
		var li = _levelSam;

		TblHdr( sb, "global.sam / Standard.sam" );
		TblR( sb, "CanEarnTickets",    B( li.CanEarnTickets ) );
		TblR( sb, "CanSpendTickets",   B( li.CanSpendTickets ) );
		TblR( sb, "AvailableFromStart", B( li.AvailableFromStart ) );
		TblR( sb, "GateObjectId",      $"{li.GateObjectId}" );
		TblR( sb, "HeightfieldX",      $"{li.HeightfieldXStart} + {li.HeightfieldWidth}" );
		TblR( sb, "HeightfieldY",      $"{li.HeightfieldYStart} + {li.HeightfieldHeight}" );
		TblR( sb, "FixedItemOrigin",   $"({li.FixedItemOriginX}, {li.FixedItemOriginY})" );
		TblR( sb, "FogColour",         $"0x{li.FogColour:X6}" );
		TblR( sb, "AmbientLight",      $"{li.AmbientLightLevel}" );
		TblR( sb, "DirectionalLight",  $"{li.DirectionalLightLevel}" );
		TblR( sb, "WaterStart",        $"({li.WaterStartX:F1}, {li.WaterStartY:F1}, {li.WaterStartZ:F1})" );
		TblR( sb, "LightNormal",       $"({li.LightNormalX:F2}, {li.LightNormalY:F2}, {li.LightNormalZ:F2})" );
		TblR( sb, "ProcTexOffset",     $"({li.ProceduralTexturingXOffset}, {li.ProceduralTexturingYOffset})" );
		TblEnd( sb );

		TblHdr( sb, "Staff pool grades" );
		TblR( sb, "Handymen",     $"{li.AvgGradeHandymen}" );
		TblR( sb, "Mechanics",    $"{li.AvgGradeMechanics}" );
		TblR( sb, "Entertainers", $"{li.AvgGradeEntertainers}" );
		TblR( sb, "Guards",       $"{li.AvgGradeGuards}" );
		TblR( sb, "Researchers",  $"{li.AvgGradeResearchers}" );
		TblEnd( sb );

		if ( li.Seasons?.Length > 0 )
		{
			string[] snames = { "Spring", "Summer", "Autumn", "Winter" };
			TblHdr( sb, "Seasons" );
			for ( int i = 0; i < li.Seasons.Length; i++ )
			{
				var s     = li.Seasons[i];
				var sname = i < snames.Length ? snames[i] : $"[{i}]";
				TblR( sb, sname, $"Rain {s.RainPct}%  Storm {s.StormPct}%  Snow {s.SnowPct}%  Heat {s.HeatwavePct}%" );
			}
			TblEnd( sb );
		}

		if ( li.TicketBooths?.Length > 0 )
		{
			TblHdr( sb, $"Ticket Booths ({li.TicketBooths.Length})" );
			foreach ( var b in li.TicketBooths )
				TblR( sb, $"({b.PosX},{b.PosY})", $"angle {b.Angle}" );
			TblEnd( sb );
		}

		var fi = li.FixedItems;
		TblHdr( sb, "Fixed Item Positions" );
		TblR( sb, "BusStop A",    $"({fi.BusStopAX}, {fi.BusStopAY})" );
		TblR( sb, "BusStop B",    $"({fi.BusStopBX}, {fi.BusStopBY})" );
		TblR( sb, "BusStop C",    $"({fi.BusStopCX}, {fi.BusStopCY})" );
		TblR( sb, "Entrance A",   $"({fi.EntranceAX}, {fi.EntranceAY})" );
		TblR( sb, "Entrance B",   $"({fi.EntranceBX}, {fi.EntranceBY})" );
		TblR( sb, "StrikeArea",   $"start ({fi.StrikeAreaStartX},{fi.StrikeAreaStartY})  size ({fi.StrikeAreaSizeX},{fi.StrikeAreaSizeY})" );
		TblEnd( sb );

		if ( li.ChallengeTypes?.Length > 0 )
		{
			TblHdr( sb, "Challenge Types" );
			for ( int i = 0; i < li.ChallengeTypes.Length; i++ )
				TblR( sb, $"[{i}]", $"{li.ChallengeTypes[i]}" );
			TblEnd( sb );
		}

		if ( li.Loans?.Length > 0 )
		{
			TblHdr( sb, $"Loans ({li.Loans.Length})" );
			foreach ( var loan in li.Loans )
				TblR( sb, $"[{loan.Index}]", $"LenderName {loan.LenderName}" );
			TblEnd( sb );
		}

		_levelSamLabel.Text = sb.ToString();
	}

	// ── SAM tab ───────────────────────────────────────────────────────────────

	private void BuildSamTab()
	{
		var tab = new VBoxContainer { Name = "SAM" };
		_tabs.AddChild( tab );

		// Category filter row
		var filterRow = new HBoxContainer();
		filterRow.AddChild( new Label { Text = "Category: " } );

		_samCategoryOption = new OptionButton { CustomMinimumSize = new Vector2( 130, 0 ) };
		_samCategoryOption.ItemSelected += _ => RefreshSamList();
		filterRow.AddChild( _samCategoryOption );

		filterRow.AddChild( new Label { Text = "  (load order = SAM priority; select a loaded item to focus)" } );
		tab.AddChild( filterRow );

		// Horizontal split: list | detail
		var split = new HSplitContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		split.SplitOffsets = new int[] { 145 };
		tab.AddChild( split );

		// Left: item list
		_samList = new ItemList { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		_samList.CustomMinimumSize = new Vector2( 140, 0 );
		_samList.AddThemeFontSizeOverride( "font_size", 11 );
		_samList.ItemSelected += idx =>
		{
			int selectedIndex = (int)idx;
			ShowSamDetail( selectedIndex );
			var filtered = GetFilteredSamObjects();
			if ( selectedIndex >= 0 && selectedIndex < filtered.Count && !FocusSamObject( filtered[selectedIndex].Id ) && _samDetail != null )
				_samDetail.Text += "\n[color=#ccaa55]No visible instance of this SAM object is loaded in the current level.[/color]";
		};
		split.AddChild( _samList );

		// Right: detail scroll
		var detailScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		detailScroll.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		detailScroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
		_samDetail = new RichTextLabel { BbcodeEnabled = true, FitContent = true };
		_samDetail.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		_samDetail.AddThemeFontSizeOverride( "normal_font_size", 11 );
		detailScroll.AddChild( _samDetail );
		split.AddChild( detailScroll );
	}

	private void RefreshSamList()
	{
		if ( _samCategoryOption == null || _samList == null ) return;

		// Populate the OptionButton with "All" + discovered categories
		string prevSelection = _samCategoryOption.ItemCount > 0
			? _samCategoryOption.GetItemText( _samCategoryOption.Selected )
			: "All";

		_samCategoryOption.Clear();
		_samCategoryOption.AddItem( $"All  ({_allSamObjects.Count})" );
		var cats = _allSamObjects.Select( o => o.Category )
			.Where( c => !string.IsNullOrEmpty( c ) )
			.Distinct().OrderBy( c => c ).ToList();
		foreach ( var cat in cats )
		{
			int count = _allSamObjects.Count( o => o.Category == cat );
			_samCategoryOption.AddItem( $"{cat}  ({count})" );
		}

		// Try to restore previous selection
		for ( int i = 0; i < _samCategoryOption.ItemCount; i++ )
		{
			if ( _samCategoryOption.GetItemText( i ).StartsWith( prevSelection.Split( ' ' )[0] ) )
			{
				_samCategoryOption.Select( i );
				break;
			}
		}

		// Filter objects
		string selectedText = _samCategoryOption.GetItemText( _samCategoryOption.Selected );
		string catFilter = selectedText.StartsWith( "All" )
			? ""
			: selectedText.Split( ' ' )[0];

		var filtered = string.IsNullOrEmpty( catFilter )
			? _allSamObjects
			: _allSamObjects.Where( o => o.Category == catFilter ).ToList();

		_samList.Clear();
		foreach ( var obj in filtered )
			_samList.AddItem( $"[{obj.Id:D3}] {obj.Name}" );

		if ( _samDetail != null )
			_samDetail.Text = "";
	}

	private List<TpiObjectInfo> GetFilteredSamObjects()
	{
		if ( _samCategoryOption == null || _samCategoryOption.ItemCount == 0 )
			return _allSamObjects;

		string selectedText = _samCategoryOption.GetItemText( _samCategoryOption.Selected );
		string catFilter = selectedText.StartsWith( "All" ) ? "" : selectedText.Split( ' ' )[0];
		return string.IsNullOrEmpty( catFilter )
			? _allSamObjects
			: _allSamObjects.Where( o => o.Category == catFilter ).ToList();
	}

	/// <summary>Focus the park camera on the first visible loaded instance with this SAM id.</summary>
	public bool FocusSamObject( int samId )
	{
		if ( _camera is not ParkCamera parkCamera )
			return false;

		var target = FindVisibleSamInstance( _loader, samId );
		if ( target == null )
			return false;

		parkCamera.FocusOn( target.GlobalPosition );
		return true;
	}

	private static Node3D? FindVisibleSamInstance( Node parent, int samId )
	{
		foreach ( var child in parent.GetChildren() )
		{
			if ( child is Node3D instance &&
				instance.IsVisibleInTree() &&
				instance.HasMeta( "dbg_sam_id" ) &&
				instance.GetMeta( "dbg_sam_id" ).AsInt32() == samId )
				return instance;

			var nested = FindVisibleSamInstance( child, samId );
			if ( nested != null )
				return nested;
		}

		return null;
	}

	private void ShowSamDetail( int listIndex )
	{
		if ( _samDetail == null || _samCategoryOption == null ) return;

		string selectedText = _samCategoryOption.GetItemText( _samCategoryOption.Selected );
		string catFilter = selectedText.StartsWith( "All" )
			? ""
			: selectedText.Split( ' ' )[0];

		var filtered = string.IsNullOrEmpty( catFilter )
			? _allSamObjects
			: _allSamObjects.Where( o => o.Category == catFilter ).ToList();

		if ( listIndex < 0 || listIndex >= filtered.Count ) return;
		_samDetail.Text = FormatSamObject( filtered[listIndex] );
	}

	private void BuildAudioTab()
	{
		var tab = new VBoxContainer { Name = "Audio" };
		_tabs.AddChild( tab );

		var audioTabs = new TabContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		tab.AddChild( audioTabs );

		var musicTab = new VBoxContainer { Name = "Level Music" };
		audioTabs.AddChild( musicTab );

		_audioStatusLabel = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
		};
		_audioStatusLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		musicTab.AddChild( _audioStatusLabel );

		var controls = new HBoxContainer();
		controls.AddThemeConstantOverride( "separation", 6 );
		musicTab.AddChild( controls );

		_audioPlayButton = new Button { Text = "Play Selected" };
		_audioPlayButton.Pressed += () =>
		{
			var player = FindMusicPlayer();
			if ( player == null || _audioTrackList == null )
				return;

			var selected = _audioTrackList.GetSelectedItems();
			if ( selected.Length == 0 )
				return;

			player.PlayTrack( selected[0] );
			RefreshAudioTab();
		};
		controls.AddChild( _audioPlayButton );

		_audioPauseButton = new Button { Text = "Pause" };
		_audioPauseButton.Pressed += () =>
		{
			FindMusicPlayer()?.Pause();
			RefreshAudioTab();
		};
		controls.AddChild( _audioPauseButton );

		_audioResumeButton = new Button { Text = "Resume" };
		_audioResumeButton.Pressed += () =>
		{
			FindMusicPlayer()?.Resume();
			RefreshAudioTab();
		};
		controls.AddChild( _audioResumeButton );

		_audioStopButton = new Button { Text = "Stop" };
		_audioStopButton.Pressed += () =>
		{
			FindMusicPlayer()?.Stop();
			RefreshAudioTab();
		};
		controls.AddChild( _audioStopButton );

		_audioNextButton = new Button { Text = "Next" };
		_audioNextButton.Pressed += () =>
		{
			FindMusicPlayer()?.NextTrack();
			RefreshAudioTab();
		};
		controls.AddChild( _audioNextButton );

		_audioTrackList = new ItemList
		{
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		_audioTrackList.AddThemeFontSizeOverride( "font_size", 11 );
		_audioTrackList.ItemActivated += index =>
		{
			var player = FindMusicPlayer();
			if ( player == null )
				return;

			player.PlayTrack( (int)index );
			RefreshAudioTab();
		};
		musicTab.AddChild( _audioTrackList );

		var sfxTab = new VBoxContainer { Name = "Sound Effects" };
		audioTabs.AddChild( sfxTab );

		var bankRow = new HBoxContainer();
		bankRow.AddThemeConstantOverride( "separation", 6 );
		bankRow.AddChild( new Label { Text = "Bank:" } );
		_audioSfxBankOption = new OptionButton { CustomMinimumSize = new Vector2( 230, 0 ) };
		_audioSfxBankOption.ItemSelected += _ => RefreshAudioSfxList();
		bankRow.AddChild( _audioSfxBankOption );
		sfxTab.AddChild( bankRow );

		_audioSfxStatusLabel = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
		};
		_audioSfxStatusLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		sfxTab.AddChild( _audioSfxStatusLabel );

		var sfxControls = new HBoxContainer();
		sfxControls.AddThemeConstantOverride( "separation", 6 );
		sfxTab.AddChild( sfxControls );

		_audioSfxPlayButton = new Button { Text = "Play Selected" };
		_audioSfxPlayButton.Pressed += PlaySelectedSfx;
		sfxControls.AddChild( _audioSfxPlayButton );

		_audioSfxStopButton = new Button { Text = "Stop SFX" };
		_audioSfxStopButton.Pressed += () => _debugSfxPlayer?.StopAll();
		sfxControls.AddChild( _audioSfxStopButton );

		_audioSfxList = new ItemList
		{
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		_audioSfxList.AddThemeFontSizeOverride( "font_size", 11 );
		_audioSfxList.ItemActivated += _ => PlaySelectedSfx();
		sfxTab.AddChild( _audioSfxList );
	}

	// ── Shared SAM formatter ──────────────────────────────────────────────────

	private static string FormatSamObject( TpiObjectInfo obj )
	{
		var sb = new StringBuilder();

		sb.Append( $"[color=#ffdd88][b]{obj.Name}[/b][/color]  [color=#666666]id={obj.Id}  category={obj.Category}[/color]\n" );

		TblHdr( sb, "Placement" );
		TblR( sb, "MapOffset",         $"({obj.MapOffsetX}, {obj.MapOffsetY})" );
		TblR( sb, "EngineMapOffset",   $"({obj.EngineMapOffsetX}, {obj.EngineMapOffsetY})" );
		TblR( sb, "Footprint",         $"{obj.FootprintWidth} × {obj.FootprintHeight}" );
		TblR( sb, "OverwritePriority", $"{obj.OverwritePriority}" );
		TblR( sb, "WhichUIType",       $"{obj.WhichUiType} ({obj.WhichUiTypeLabel})" );
		TblR( sb, "RideTypeStringIdx", $"{obj.RideTypeStringIndex}" );
		TblR( sb, "PreviewAnimType",   obj.PreviewAnimTypeDisplay );
		TblR( sb, "PreviewAnimNum",    $"{obj.PreviewAnimNum}" );
		TblR( sb, "DurationUnit",      $"{obj.DurationUnit}" );
		TblEnd( sb );

		if ( !string.IsNullOrWhiteSpace( obj.Shape ) )
			sb.Append( $"[color=#7799bb]Shape:[/color] [color=#444444]{obj.Shape.Replace( "\n", "↵" ).Trim()}[/color]\n" );

		TblHdr( sb, "Flags" );
		TblR( sb, "IsChoosable",      B( obj.IsChoosable ) );
		TblR( sb, "HasQueue",         B( obj.HasQueue ) );
		TblR( sb, "IsObstacle",       B( obj.IsObstacle ) );
		TblR( sb, "IsOutsideFeature", B( obj.IsOutsideFeature ) );
		TblR( sb, "IsSpecial",        B( obj.IsSpecial ) );
		TblR( sb, "IsPhotoBooth",     B( obj.IsPhotoBooth ) );
		TblR( sb, "IsUsable",         B( obj.IsUsable ) );
		TblR( sb, "IsFoodAndDrink",   B( obj.IsFoodAndDrinkShop ) );
		TblR( sb, "DontApplyOffset",  B( obj.DontApplyOffset ) );
		TblR( sb, "GotoExitMode",     B( obj.GotoExitMode ) );
		TblR( sb, "RunsContinuously", B( obj.RunsContinuously ) );
		TblEnd( sb );

		TblHdr( sb, "Economy" );
		TblR( sb, "ExpectedPrice",   $"{obj.ExpectedPrice}" );
		TblR( sb, "AttractionValue", $"{obj.AttractionValue}" );
		TblR( sb, "WorkingLife",     $"{obj.WorkingLife}" );
		TblEnd( sb );

		TblHdr( sb, "Research" );
		TblR( sb, "Group",    $"{obj.ResearchGroup}" );
		TblR( sb, "Type",     $"{obj.ResearchType}" );
		TblR( sb, "Category", $"{obj.ResearchCategory}" );
		TblEnd( sb );

		var u = obj.Usage;
		TblHdr( sb, "Usage" );
		TblR( sb, "PricePerUse",     $"{u.InitPricePerUse}" );
		TblR( sb, "CostOfGoods",     $"{u.InitCostOfGoods}" );
		TblR( sb, "Capacity",        $"{u.MinCapacity} – {u.MaxCapacity}" );
		TblR( sb, "Duration",        $"{u.MinDuration} – {u.MaxDuration}" );
		TblR( sb, "ExcitementLevel", $"{u.ExcitementLevel}" );
		TblR( sb, "NumSimultAnims",  $"{u.NumSimultAnims}" );
		TblR( sb, "GoldenTicketCost",$"{u.GoldenTicketCost}" );
		TblR( sb, "Entry cell",      $"({u.EntryCellX:F2}, {u.EntryCellY:F2})" );
		TblR( sb, "Exit cell",       $"({u.ExitCellX:F2}, {u.ExitCellY:F2})" );
		TblR( sb, "RideHandlesSprite",B( u.RideHandlesSprite ) );
		TblR( sb, "RequiresTeleport", B( u.RequiresTeleport ) );
		TblR( sb, "IsIndoors",        B( u.IsIndoors ) );
		TblR( sb, "ConstrainCamera",  B( u.ConstrainCamera ) );
		TblR( sb, "SingleInstance",   B( u.SingleInstance ) );
		TblR( sb, "ProvidesRelief",   B( u.ProvidesRelief ) );
		TblR( sb, "HoldsLitter",      B( u.HoldsLitter ) );
		TblR( sb, "ProvidesSecurity", B( u.ProvidesSecurity ) );
		TblR( sb, "IsInfoDesk",       B( u.IsInfoDesk ) );
		if ( u.ShopType != 0 )          TblR( sb, "ShopType",        $"{u.ShopType}" );
		if ( u.ThirstEffect != 0 )      TblR( sb, "ThirstEffect",    $"{u.ThirstEffect}" );
		if ( u.HungerEffect != 0 )      TblR( sb, "HungerEffect",    $"{u.HungerEffect}" );
		if ( u.VomitEffect != 0 )       TblR( sb, "VomitEffect",     $"{u.VomitEffect}" );
		if ( u.HappinessEffect != 0 )   TblR( sb, "HappinessEffect", $"{u.HappinessEffect}" );
		if ( u.LitterEffect != 0 )      TblR( sb, "LitterEffect",    $"{u.LitterEffect}" );
		if ( u.ToiletEffect != 0 )      TblR( sb, "ToiletEffect",    $"{u.ToiletEffect}" );
		if ( u.AppearanceEffect != 0 )  TblR( sb, "AppearanceEffect",$"{u.AppearanceEffect}" );
		if ( u.InitChanceOfLosing != 0 )TblR( sb, "ChanceOfLosing",  $"{u.InitChanceOfLosing}" );
		if ( u.RipOffOK != 0 )          TblR( sb, "RipOffOK",        $"{u.RipOffOK}" );
		TblEnd( sb );

		var w = obj.Weather;
		TblHdr( sb, "Weather" );
		TblR( sb, "Rain",            $"{w.RainPercentage}%" );
		TblR( sb, "Snow",            $"{w.SnowPercentage}%" );
		TblR( sb, "Storm",           $"{w.StormPercentage}%" );
		TblR( sb, "HeatWave",        $"{w.HeatWavePercentage}%" );
		TblR( sb, "ClosedDuringRain",B( w.ClosedDuringRain ) );
		TblR( sb, "ClosedDuringSnow",B( w.ClosedDuringSnow ) );
		TblEnd( sb );

		TblHdr( sb, "Visitor Generation" );
		TblR( sb, "KidScore",         $"{obj.KidScorePct}%" );
		TblR( sb, "ParentScore",      $"{obj.ParentScorePct}%" );
		TblR( sb, "GrandparentScore", $"{obj.GrandparentScorePct}%" );
		TblR( sb, "GenderSpecific",   $"{obj.GenderSpecific}" );
		TblEnd( sb );

		if ( obj.Upgrades.Length > 0 )
		{
			for ( int i = 0; i < obj.Upgrades.Length; i++ )
			{
				var up = obj.Upgrades[i];
				TblHdr( sb, $"Upgrade level {i}" );
				TblR( sb, "Cost",       $"{up.CostOfUpgrade}" );
				TblR( sb, "Research",   $"{up.CostOfResearch}" );
				TblR( sb, "Capacity",   $"{up.InitCapacity} – {up.RedLineCapacity}" );
				TblR( sb, "Duration",   $"{up.InitDuration} – {up.RedLineDuration}" );
				TblR( sb, "WearRate",   $"{up.WearRate}" );
				TblR( sb, "RunningCost",$"{up.RunningCost}" );
				TblEnd( sb );
			}
		}

		if ( obj.AttractionBonus.Length > 0 )
		{
			TblHdr( sb, "Attraction Bonus" );
			for ( int i = 0; i < obj.AttractionBonus.Length; i++ )
				TblR( sb, $"Level {i}", $"{obj.AttractionBonus[i]}" );
			TblEnd( sb );
		}

		if ( obj.SupplementalMeshes.Length > 0 )
		{
			TblHdr( sb, "Supplemental Meshes" );
			for ( int i = 0; i < obj.SupplementalMeshes.Length; i++ )
				TblR( sb, $"[{i}]", obj.SupplementalMeshes[i] );
			TblEnd( sb );
		}

		if ( obj.RequiredStaff.Length > 0 )
		{
			TblHdr( sb, "Required Staff" );
			foreach ( var s in obj.RequiredStaff )
			{
				TblR( sb, "Type",    $"{s.StaffType}" );
				TblR( sb, "Ability", $"{s.Ability}" );
			}
			TblEnd( sb );
		}

		if ( obj.IsObstacle && obj.Obstacle != null )
		{
			var ob = obj.Obstacle;
			TblHdr( sb, "Obstacle" );
			TblR( sb, "ShapeOffset",   $"({ob.ShapeOffsetX}, {ob.ShapeOffsetY})" );
			TblR( sb, "Entrance",      $"({ob.EntranceX}, {ob.EntranceY})" );
			TblR( sb, "DeleteAfterUse",B( ob.DeleteAfterUse ) );
			TblEnd( sb );
		}

		if ( obj.Bumper != null )
		{
			var bmp = obj.Bumper;
			TblHdr( sb, "Bumper" );
			TblR( sb, "TrackType",  $"{bmp.WhichTrackType}" );
			TblR( sb, "BumperType", $"{bmp.BumperType}" );
			TblR( sb, "North",      $"({bmp.NorthXAdjust}, {bmp.NorthYAdjust})" );
			TblR( sb, "East",       $"({bmp.EastXAdjust}, {bmp.EastYAdjust})" );
			TblR( sb, "South",      $"({bmp.SouthXAdjust}, {bmp.SouthYAdjust})" );
			TblR( sb, "West",       $"({bmp.WestXAdjust}, {bmp.WestYAdjust})" );
			TblEnd( sb );
		}

		if ( obj.Addon != null )
		{
			TblHdr( sb, "Addon" );
			TblR( sb, "UpgradesId",      $"{obj.Addon.UpgradesId}" );
			TblR( sb, "UpgradesAnyRide", B( obj.Addon.UpgradesAnyRide ) );
			TblR( sb, "UpgradeType",     $"{obj.Addon.UpgradeType}" );
			TblR( sb, "UpgradeDistance", $"{obj.Addon.UpgradeDistance}" );
			TblEnd( sb );
		}

		return sb.ToString();
	}

	// ── BBCode table helpers ──────────────────────────────────────────────────

	// Emits a section header then opens a 2-column table.
	private static void TblHdr( StringBuilder sb, string title )
		=> sb.Append( $"\n[color=#aaaaff][b]{title}[/b][/color]\n[table=2]" );

	// Emits a key/value row. Key cell has a tinted background for visual separation.
	private static void TblR( StringBuilder sb, string key, string value )
		=> sb.Append( $"[cell bgcolor=#0d1825 padding=3,2,3,2][color=#8899cc]{key}[/color][/cell][cell bgcolor=#090d14 padding=3,2,3,2]{value}[/cell]" );

	// Closes the current table.
	private static void TblEnd( StringBuilder sb )
		=> sb.Append( "[/table]" );

	// Bool → coloured ✓ / — indicator.
	private static string B( bool v )
		=> v ? "[color=#77dd77]✓[/color]" : "[color=#555555]—[/color]";

	private static string GetAnimationStatusColor( string status ) => status switch
	{
		"bound" => "#88cc66",
		"disabled" => "#ccaa55",
		"skipped-existing" => "#ffaa55",
		"bind-failed" => "#ff7777",
		"unresolved" => "#ff6666",
		_ => "#aaaaaa",
	};

	// ── Refresh after level load / switch ─────────────────────────────────────

	private void RefreshMission()
	{
		_missionPicker.GetParent<Control>().Visible = _loader.PreviewRegionCount > 0;
		_missionPicker.Select( _loader.PreviewMission );
		_perimeter.Text = $"  Expansions {_loader.OpenRegionCount}/{_loader.PreviewRegionCount}";
		_perimeter.TooltipText = _loader.PreviewDetails;
	}

	private void RefreshAll()
	{
		RefreshMission();
		if ( _loader.EntranceGate is {} gate )
			_parkOpenCheck?.SetPressedNoSignal( gate.GetVar( "VAR_COMMAND" ) == 1 );
		string levelName = _loader.CurrentLevel;

		if ( _currentLevelLabel != null )
			_currentLevelLabel.Text = $"Current: {levelName}";

		// Reload all SAM objects for the new level.
		_allSamObjects.Clear();
		if ( levelName != "lobby" )
		{
			foreach ( var (dir, cat) in SamCategories )
			{
				var objs = SamLoader.LoadObjectDirectory( $"levels/{levelName}", dir, cat );
				_allSamObjects.AddRange( objs );
			}
		}

		_levelSam = levelName == "lobby" ? null : SamLoader.LoadLevel( $"levels/{levelName}" );

		RefreshSamList();
		RefreshLevelSam();
		RefreshAudioTab();
	}

	private void RefreshAudioTab()
	{
		RefreshAudioMusicTab();
		RefreshAudioSfxTab();
	}

	private void RefreshAudioMusicTab()
	{
		if ( _audioStatusLabel == null || _audioTrackList == null )
			return;

		var player = FindMusicPlayer();
		if ( player == null )
		{
			_audioStatusLabel.Text =
				"[color=#cc8866][b]Music player not initialized[/b][/color]\n" +
				"Level music is created lazily after load. Re-open or press Refresh once the level has started processing.";
			_audioTrackList.Clear();
			UpdateAudioButtons( hasPlayer: false, hasTrackSelection: false, isPlaying: false, isPaused: false );
			return;
		}

		string state = player.IsPaused ? "paused" : player.IsPlaying ? "playing" : "stopped";
		string currentTrack = string.IsNullOrEmpty( player.CurrentTrackName ) ? "—" : player.CurrentTrackName;
		_audioStatusLabel.Text =
			$"[color=#88ccff][b]Level music[/b][/color]\n" +
			$"State: [color=#ffdd88]{state}[/color]\n" +
			$"Track: [color=#aaddff]{currentTrack}[/color]\n" +
			$"Index: {player.CurrentTrackIndex + 1}/{System.Math.Max( player.TrackCount, 1 )}\n" +
			$"Position: {player.PlaybackPositionSeconds:F1}s\n" +
			$"ffmpeg: {( player.FfmpegAvailable ? "[color=#77dd77]available[/color]" : "[color=#dd7777]missing[/color]" )}";

		int[] selected = _audioTrackList.GetSelectedItems();
		int selectedIndex = selected.Length > 0 ? selected[0] : -1;
		_audioTrackList.Clear();

		for ( int i = 0; i < player.TrackNames.Count; i++ )
		{
			string prefix = i == player.CurrentTrackIndex ? "▶ " : "  ";
			_audioTrackList.AddItem( $"{prefix}{player.TrackNames[i]}" );
		}

		if ( player.CurrentTrackIndex >= 0 && player.CurrentTrackIndex < _audioTrackList.ItemCount )
			_audioTrackList.Select( player.CurrentTrackIndex );
		else if ( selectedIndex >= 0 && selectedIndex < _audioTrackList.ItemCount )
			_audioTrackList.Select( selectedIndex );

		bool hasTrackSelection = _audioTrackList.GetSelectedItems().Length > 0;
		UpdateAudioButtons( hasPlayer: true, hasTrackSelection: hasTrackSelection, isPlaying: player.IsPlaying, isPaused: player.IsPaused );
	}

	private void RefreshAudioSfxTab()
	{
		if ( _audioSfxBankOption == null || _audioSfxStatusLabel == null || _audioSfxList == null )
			return;

		if ( _audioSfxBankLevel != _loader.CurrentLevel || _audioSfxBankOption.ItemCount == 0 )
			PopulateAudioSfxBanks();

		RefreshAudioSfxList( preserveSelection: true );
	}

	private void PopulateAudioSfxBanks()
	{
		if ( _audioSfxBankOption == null )
			return;

		int selected = _audioSfxBankOption.Selected;
		_audioSfxBankOption.Clear();
		foreach ( var bank in GetAudioSfxBanks() )
			_audioSfxBankOption.AddItem( bank.Label );

		if ( _audioSfxBankOption.ItemCount > 0 )
			_audioSfxBankOption.Select( Mathf.Clamp( selected, 0, _audioSfxBankOption.ItemCount - 1 ) );

		_audioSfxBankLevel = _loader.CurrentLevel;
	}

	private void RefreshAudioSfxList( bool preserveSelection = false )
	{
		if ( _audioSfxBankOption == null || _audioSfxStatusLabel == null || _audioSfxList == null )
			return;

		var banks = GetAudioSfxBanks();
		int bankIndex = _audioSfxBankOption.Selected;
		if ( bankIndex < 0 || bankIndex >= banks.Count )
		{
			_audioSfxStatusLabel.Text = "[color=#cc8866][b]No sound effect bank selected[/b][/color]";
			_audioSfxList.Clear();
			UpdateAudioSfxButtons( false );
			return;
		}

		var bank = banks[bankIndex];
		int[] selected = preserveSelection ? _audioSfxList.GetSelectedItems() : Array.Empty<int>();
		int selectedIndex = selected.Length > 0 ? selected[0] : -1;
		_audioSfxList.Clear();

		IReadOnlyList<OpenTP.MP2File> files = _debugSfxPlayer?.GetFiles( bank.Path ) ?? Array.Empty<OpenTP.MP2File>();
		for ( int i = 0; i < files.Count; i++ )
			_audioSfxList.AddItem( $"{i:D3}  {files[i].Name}" );

		if ( selectedIndex >= 0 && selectedIndex < _audioSfxList.ItemCount )
			_audioSfxList.Select( selectedIndex );

		_audioSfxStatusLabel.Text =
			$"[color=#88ccff][b]Sound effects[/b][/color]\n" +
			$"Bank: [color=#aaddff]{bank.Path}[/color]\n" +
			$"Entries: {files.Count}\n" +
			$"ffmpeg: {( _debugSfxPlayer?.FfmpegAvailable == true ? "[color=#77dd77]available[/color]" : "[color=#dd7777]missing[/color]" )}\n" +
			"[color=#8899cc]SFX playback uses a separate one-shot pool and does not control level music.[/color]";

		UpdateAudioSfxButtons( files.Count > 0 && _audioSfxList.GetSelectedItems().Length > 0 );
	}

	private void PlaySelectedSfx()
	{
		if ( _audioSfxBankOption == null || _audioSfxList == null || _debugSfxPlayer == null )
			return;

		var banks = GetAudioSfxBanks();
		int bankIndex = _audioSfxBankOption.Selected;
		var selected = _audioSfxList.GetSelectedItems();
		if ( bankIndex < 0 || bankIndex >= banks.Count || selected.Length == 0 )
			return;

		_debugSfxPlayer.Play( banks[bankIndex].Path, selected[0] );
	}

	private void UpdateAudioSfxButtons( bool hasSelection )
	{
		if ( _audioSfxPlayButton != null )
			_audioSfxPlayButton.Disabled = !hasSelection;
		if ( _audioSfxStopButton != null )
			_audioSfxStopButton.Disabled = _debugSfxPlayer == null;
	}

	private IReadOnlyList<(string Label, string Path)> GetAudioSfxBanks()
	{
		var fs = (OpenTP.BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem;
		var candidates = new List<(string Label, string Path)>
		{
			( "Global UI", "global/sound/UIHD.sdt" ),
			( "Global Small UI", "global/sound/sUiHD.sdt" ),
			( "Global Final UI", "global/sound/sfUiHD.sdt" ),
			( "Global Kids", "global/sound/KidsHD.sdt" ),
			( "Global Extra Kids", "global/sound/xKidsHD.sdt" ),
			( "Global Rides", "global/sound/RideHD.sdt" ),
			( "Global Staff", "global/sound/StaffHD.sdt" ),
			( "Global SFX", "global/sound/SfxHD.sdt" ),
			( "Global Small SFX", "global/sound/sSfxHD.sdt" ),
			( "Global Ambient", "global/sound/AmbientHD.sdt" ),
			( "Level Rides", $"levels/{_loader.CurrentLevel}/Sound/RideHD.sdt" ),
			( "Level Small Rides", $"levels/{_loader.CurrentLevel}/Sound/sRideHD.sdt" ),
			( "Level Extra Rides", $"levels/{_loader.CurrentLevel}/Sound/xRideHD.sdt" ),
			( "Level Ambient", $"levels/{_loader.CurrentLevel}/Sound/AmbientHD.sdt" ),
			( "Level Lobby SFX", $"levels/{_loader.CurrentLevel}/Sound/LobbySfxHD.sdt" ),
			( "Level Small Lobby SFX", $"levels/{_loader.CurrentLevel}/Sound/sLobbySfxHD.sdt" ),
		};

		var result = new List<(string Label, string Path)>();
		foreach ( var candidate in candidates )
			if ( fs.FileExists( candidate.Path ) )
				result.Add( candidate );

		return result;
	}

	private void UpdateAudioButtons( bool hasPlayer, bool hasTrackSelection, bool isPlaying, bool isPaused )
	{
		if ( _audioPlayButton != null )
			_audioPlayButton.Disabled = !hasPlayer || !hasTrackSelection;
		if ( _audioPauseButton != null )
			_audioPauseButton.Disabled = !hasPlayer || !isPlaying || isPaused;
		if ( _audioResumeButton != null )
			_audioResumeButton.Disabled = !hasPlayer || !isPaused;
		if ( _audioStopButton != null )
			_audioStopButton.Disabled = !hasPlayer || ( !isPlaying && !isPaused );
		if ( _audioNextButton != null )
			_audioNextButton.Disabled = !hasPlayer || !hasTrackSelection;
	}

	private MusicPlayer? FindMusicPlayer()
	{
		foreach ( var child in _loader.GetChildren() )
		{
			if ( child is MusicPlayer player )
				return player;
		}

		return null;
	}

	private void UpdateCameraPositionLabel()
	{
		if ( _cameraPositionLabel == null || _camera == null )
			return;

		Vector3 p = _camera.GlobalPosition;
		_cameraPositionLabel.Text = $"Cam: {p.X:F1}, {p.Y:F1}, {p.Z:F1}  FPS: {Engine.GetFramesPerSecond():F0}";
	}

	private bool IsDebugTabActive( string tabName )
	{
		if ( _tabs == null )
			return false;

		var current = _tabs.GetCurrentTabControl();
		return current != null && string.Equals( current.Name, tabName, System.StringComparison.OrdinalIgnoreCase );
	}

}
