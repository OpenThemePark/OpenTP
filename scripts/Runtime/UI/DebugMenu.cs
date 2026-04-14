using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Text;

/// <summary>
/// In-game debug overlay.  Press F1 to toggle.
///
/// Tabs:
///   Level    — switch levels without restarting; shows texture-cache priority and level SAM data.
///   SAM      — browse all object SAM files for the current level by category, in load order.
///   Inspector — click any 3-D object to see its model name, textures, and SAM properties.
///
/// Attach to any Node.  Call Init() from Main after TpiLoader and LevelLoader are ready.
/// </summary>
public partial class DebugMenu : CanvasLayer
{
	private static readonly Color EntityBoundsColor = new( 0.35f, 0.85f, 1.0f, 0.9f );

	private LevelLoader _loader  = null!;
	private Camera3D    _camera  = null!;
	private Control     _panel   = null!;
	private TabContainer _tabs   = null!;
	private MeshInstance3D? _entityBoundsMeshInstance;
	private Label? _cameraPositionLabel;

	// Level tab widgets
	private Label?         _currentLevelLabel;
	private RichTextLabel? _levelSamLabel;
	private CheckBox?      _parkOpenCheck;

	// SAM tab state
	private readonly List<TpiObjectInfo> _allSamObjects = new();
	private TpiLevelInfo? _levelSam;
	private OptionButton? _samCategoryOption;
	private ItemList?     _samList;
	private RichTextLabel? _samDetail;

	// Inspector tab
	private RichTextLabel? _inspectorLabel;
	private VBoxContainer? _animContainer;
	private RichTextLabel? _audioStatusLabel;
	private ItemList? _audioTrackList;
	private Button? _audioPlayButton;
	private Button? _audioPauseButton;
	private Button? _audioResumeButton;
	private Button? _audioStopButton;
	private Button? _audioNextButton;

	private static readonly string[] LevelNames =
		{ "science", "water", "arabian", "jungle", "hallow", "fantasy", "space", "wIntro", "demo" };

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

	public void Init( LevelLoader loader, Camera3D camera )
	{
		_loader = loader;
		_camera = camera;
		Layer   = 200;
		BuildUI();
		EnsureEntityBoundsOverlay();
		_panel.Visible = false;
		UpdateEntityBoundsVisibility();
	}

	// ── Input ─────────────────────────────────────────────────────────────────

	public override void _UnhandledInput( InputEvent ev )
	{
		// F1 toggles the panel regardless of what's focused.
		if ( ev is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.F1 )
		{
			_panel.Visible = !_panel.Visible;
			if ( _panel.Visible )
				RefreshAll();
			UpdateEntityBoundsVisibility();
			GetViewport().SetInputAsHandled();
			return;
		}

	}

	public override void _Process( double delta )
	{
		if ( _panel.Visible )
		{
			UpdateCameraPositionLabel();
			RefreshAudioTab();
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

		var style = new StyleBoxFlat
		{
			BgColor         = new Color( 0.04f, 0.04f, 0.07f, 0.90f ),
			BorderColor     = new Color( 0.3f, 0.55f, 1.0f, 0.6f ),
			BorderWidthLeft = 2,
		};
		_panel.AddThemeStyleboxOverride( "panel", style );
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
			Text = "Cam: (0.0, 0.0, 0.0)",
			HorizontalAlignment = HorizontalAlignment.Right,
		};
		_cameraPositionLabel.AddThemeColorOverride( "font_color", new Color( 0.85f, 0.9f, 1.0f ) );
		_cameraPositionLabel.AddThemeFontSizeOverride( "font_size", 11 );
		headerRow.AddChild( _cameraPositionLabel );

		_tabs = new TabContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		vbox.AddChild( _tabs );

		BuildLevelTab();
		BuildSamTab();
		BuildInspectorTab();
		BuildAudioTab();
	}

	// ── Level tab ─────────────────────────────────────────────────────────────

	private void BuildLevelTab()
	{
		var tab = new VBoxContainer { Name = "Level" };
		_tabs.AddChild( tab );

		_currentLevelLabel = new Label { Text = "Current: —" };
		_currentLevelLabel.AddThemeColorOverride( "font_color", new Color( 1.0f, 0.9f, 0.4f ) );
		tab.AddChild( _currentLevelLabel );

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
					_parkOpenCheck.ButtonPressed = false;
				RefreshAll();
			};
			grid.AddChild( btn );
		}

		tab.AddChild( new HSeparator() );

		// Park open/close toggle
		_parkOpenCheck = new CheckBox { Text = "Park Open" };
		_parkOpenCheck.Toggled += on =>
		{
			foreach ( var node in GetTree().GetNodesInGroup( "obstacle_controllers" ) )
			{
				if ( node is ObstacleController oc )
					oc.ParkOpen = on;
			}
		};
		tab.AddChild( _parkOpenCheck );

		tab.AddChild( new HSeparator() );

		// Texture priority info (static, always shown)
		var priorityLabel = new RichTextLabel { BbcodeEnabled = true, FitContent = true };
		priorityLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		priorityLabel.Text =
			"[color=#88ccff][b]Texture cache priority (lowest → highest)[/b][/color]\n" +
			"  sharetex.wad  (root + stexture/ textures/ pathtex/ spathtex/)\n" +
			"  miscmesh.wad  (same subdirs)\n" +
			"[color=#ffcc66]  terrain.wad   (overrides all above)[/color]\n" +
			"Within each WAD: stexture/ < textures/ (last-write-wins)";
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

		filterRow.AddChild( new Label { Text = "  (load order = SAM priority)" } );
		tab.AddChild( filterRow );

		// Horizontal split: list | detail
		var split = new HSplitContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		split.SplitOffsets = new int[] { 145 };
		tab.AddChild( split );

		// Left: item list
		_samList = new ItemList { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		_samList.CustomMinimumSize = new Vector2( 140, 0 );
		_samList.AddThemeFontSizeOverride( "font_size", 11 );
		_samList.ItemSelected += idx => ShowSamDetail( (int)idx );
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

	// ── Inspector tab ─────────────────────────────────────────────────────────

	private ItemList?      _inspectorList;
	private Control?       _inspectorListView;
	private Control?       _inspectorDetailView;

	private void BuildInspectorTab()
	{
		var tab = new VBoxContainer { Name = "Inspector" };
		_tabs.AddChild( tab );

		// ── Top: list (fixed height) ──────────────────────────────────────────
		_inspectorListView = new VBoxContainer { Name = "ListView" };

		var listHint = new Label { Text = "Select an object:" };
		listHint.AddThemeColorOverride( "font_color", new Color( 0.6f, 0.6f, 0.6f ) );
		((VBoxContainer)_inspectorListView).AddChild( listHint );

		_inspectorList = new ItemList();
		_inspectorList.CustomMinimumSize = new Vector2( 0, 180 );
		_inspectorList.AddThemeFontSizeOverride( "font_size", 11 );
		_inspectorList.ItemSelected += idx => OnInspectorListSelect( (int)idx );
		((VBoxContainer)_inspectorListView).AddChild( _inspectorList );

		tab.AddChild( _inspectorListView );

		tab.AddChild( new HSeparator() );

		// ── Bottom: detail (expands to fill) ─────────────────────────────────
		_inspectorDetailView = new VBoxContainer { Name = "DetailView" };
		((VBoxContainer)_inspectorDetailView).SizeFlagsVertical = Control.SizeFlags.ExpandFill;

		var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;

		var inner = new VBoxContainer();
		inner.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		scroll.AddChild( inner );

		_inspectorLabel = new RichTextLabel { BbcodeEnabled = true, FitContent = true };
		_inspectorLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		_inspectorLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		_inspectorLabel.Text = "[color=#555555](select an object from the list above)[/color]";
		inner.AddChild( _inspectorLabel );

		_animContainer = new VBoxContainer { Name = "AnimContainer" };
		_animContainer.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		inner.AddChild( _animContainer );

		((VBoxContainer)_inspectorDetailView).AddChild( scroll );
		tab.AddChild( _inspectorDetailView );
	}

	private void BuildAudioTab()
	{
		var tab = new VBoxContainer { Name = "Audio" };
		_tabs.AddChild( tab );

		_audioStatusLabel = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
		};
		_audioStatusLabel.AddThemeFontSizeOverride( "normal_font_size", 11 );
		tab.AddChild( _audioStatusLabel );

		var controls = new HBoxContainer();
		controls.AddThemeConstantOverride( "separation", 6 );
		tab.AddChild( controls );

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

		var refreshButton = new Button { Text = "Refresh" };
		refreshButton.Pressed += RefreshAudioTab;
		controls.AddChild( refreshButton );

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
		tab.AddChild( _audioTrackList );
	}

	private void RefreshInspectorList()
	{
		if ( _inspectorList == null ) return;
		_inspectorList.Clear();
		_inspectorPickables.Clear();

		var instances = _loader.GetAllPickableInstances();

		// Determine group for each instance by walking ancestors for dbg_sam_category
		static string GetGroup( MeshInstance3D mi )
		{
			Node? n = mi.GetParent();
			while ( n != null )
			{
				if ( n.HasMeta( "dbg_sam_category" ) )
					return (string)n.GetMeta( "dbg_sam_category" );
				n = n.GetParent();
			}
			return "terrain";
		}

		// Sort: group first (predefined order), then name
		string[] groupOrder = { "obstacle", "feature", "ride", "shop", "facility", "sideshow", "upgrade", "terrain" };
		int GroupRank( string g )
		{
			int i = System.Array.IndexOf( groupOrder, g );
			return i < 0 ? groupOrder.Length : i;
		}

		var sorted = instances
			.Select( mi => (mi, group: GetGroup( mi ),
				name: System.IO.Path.GetFileNameWithoutExtension(
					mi.HasMeta( "dbg_model" ) ? (string)mi.GetMeta( "dbg_model" ) : mi.Name )) )
			.OrderBy( t => GroupRank( t.group ) )
			.ThenBy( t => t.group )
			.ThenBy( t => t.name )
			.ToList();

		string? lastGroup = null;
		foreach ( var (mi, group, name) in sorted )
		{
			if ( group != lastGroup )
			{
				// Group header — non-selectable
				_inspectorList.AddItem( $"── {group.ToUpperInvariant()} ──" );
				int headerIdx = _inspectorList.ItemCount - 1;
				_inspectorList.SetItemDisabled( headerIdx, true );
				_inspectorList.SetItemCustomFgColor( headerIdx, new Color( 0.55f, 0.85f, 1.0f ) );
				_inspectorPickables.Add( null );
				lastGroup = group;
			}

			_inspectorList.AddItem( $"  {name}" );
			_inspectorPickables.Add( mi );
		}
	}

	// Parallel list: null entries correspond to group-header rows (not selectable)
	private List<MeshInstance3D?> _inspectorPickables = new();

	private void OnInspectorListSelect( int idx )
	{
		if ( idx < 0 || idx >= _inspectorPickables.Count ) return;
		var mi = _inspectorPickables[idx];
		if ( mi == null ) return; // header row

		// Move camera to the world-space AABB centre of the mesh
		if ( _camera is ParkCamera pc )
			pc.FocusOn( mi.GlobalTransform * mi.GetAabb().GetCenter() );

		if ( _inspectorDetailView != null ) _inspectorDetailView.Visible = true;
		ShowInspector( mi );
	}

	private void ShowInspector( Node3D node )
	{
		if ( _inspectorLabel == null ) return;

		var sb = new StringBuilder();

		string model    = node.HasMeta( "dbg_model" )    ? (string)node.GetMeta( "dbg_model" )    : node.Name;
		string textures = node.HasMeta( "dbg_textures" ) ? (string)node.GetMeta( "dbg_textures" ) : "—";

		sb.AppendLine( $"[color=#ffdd88][b]{System.IO.Path.GetFileName( model )}[/b][/color]" );
		sb.AppendLine( $"[color=#555555]{model}[/color]" );
		// Use world-space AABB centre — more meaningful than the node pivot (often at origin).
		var mi3d = node as MeshInstance3D;
		var worldCenter = mi3d != null
			? mi3d.GlobalTransform * mi3d.GetAabb().GetCenter()
			: node.GlobalPosition;
		sb.AppendLine( $"WorldPos: ({worldCenter.X:F1}, {worldCenter.Y:F1}, {worldCenter.Z:F1})" );
		sb.AppendLine();
		sb.AppendLine( "[color=#aaaaff][b]Textures[/b][/color]" );
		foreach ( var t in textures.Split( ", ", System.StringSplitOptions.RemoveEmptyEntries ) )
			sb.AppendLine( $"  {t}" );

		// Walk ancestors to find SAM metadata (set on the WAD container node).
		Node? ancestor = node.GetParent();
		while ( ancestor != null && !ancestor.HasMeta( "dbg_sam_name" ) )
			ancestor = ancestor.GetParent();

		if ( ancestor != null && ancestor.HasMeta( "dbg_sam_name" ) )
		{
			string samName     = (string)ancestor.GetMeta( "dbg_sam_name" );
			string samCategory = (string)ancestor.GetMeta( "dbg_sam_category" );
			int    samId       = (int)   ancestor.GetMeta( "dbg_sam_id" );

			sb.AppendLine();
			sb.AppendLine( "[color=#aaaaff][b]SAM[/b][/color]" );
			sb.AppendLine( $"  Id={samId}  Name={samName}  Category={samCategory}" );

			var full = _allSamObjects.FirstOrDefault(
				o => string.Equals( o.Name, samName, System.StringComparison.OrdinalIgnoreCase )
				  && string.Equals( o.Category, samCategory, System.StringComparison.OrdinalIgnoreCase ) );
			if ( full != null )
				sb.Append( FormatSamObject( full ) );
		}
		else
		{
			sb.AppendLine();
			sb.AppendLine( "[color=#555555](no SAM data — terrain / floor mesh)[/color]" );
		}

		_inspectorLabel.Text = sb.ToString();
		BuildAnimButtons( node );
	}

	// ── Animation buttons ─────────────────────────────────────────────────────

	private void BuildAnimButtons( Node node )
	{
		if ( _animContainer == null ) return;

		foreach ( var child in _animContainer.GetChildren() )
			child.QueueFree();

		var animNodes = AnimationDebugInfo.GetAnimationNodes( node );

		if ( animNodes.Count == 0 ) return;

		var header = new RichTextLabel { BbcodeEnabled = true, FitContent = true };
		header.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		header.AddThemeFontSizeOverride( "normal_font_size", 11 );
		header.Text = $"\n[color=#ffaa44][b]Animations — {animNodes.Count}[/b][/color]";
		_animContainer.AddChild( header );

		foreach ( var an in animNodes )
		{
			string file    = (string)an.GetMeta( "dbg_anim_file" );
			string kind    = AnimationDebugInfo.GetKind( an );
			int    frames  = AnimationDebugInfo.GetFrames( an );
			int    frameMs = AnimationDebugInfo.GetFrameDurationMs( an );
			string status  = AnimationDebugInfo.GetStatus( an );
			string error   = AnimationDebugInfo.GetError( an );
			string baseRef = AnimationDebugInfo.GetBaseReference( an );

			var row = new HBoxContainer();
			row.AddThemeConstantOverride( "separation", 6 );

			bool canToggle = _loader.CanControlAnimation( an );
			bool playing  = canToggle && _loader.IsAnimationPlaying( an );
			var captured  = an;
			var captNode  = node;  // for rebuild

			var toggleBtn = new Button
			{
				Text              = playing ? "■" : "▶",
				CustomMinimumSize = new Vector2( 28, 0 ),
				TooltipText       = canToggle
					? ( playing ? "Stop" : $"Play {System.IO.Path.GetFileName( file )}" )
					: string.IsNullOrWhiteSpace( error ) ? $"Animation status: {status}" : error,
				Disabled          = !canToggle,
			};
			toggleBtn.Pressed += () =>
			{
				if ( _loader.IsAnimationPlaying( captured ) )
					_loader.StopAnimation( captured );
				else
					_loader.PlayAnimation( captured );
				BuildAnimButtons( captNode );
			};
			row.AddChild( toggleBtn );

			int    cycleMs = frames > 0 && frameMs > 0 ? frames * frameMs : -1;
			string dur     = cycleMs > 0 ? $"{cycleMs}ms" : "?ms";
			string lbl     = $"[b]{System.IO.Path.GetFileName( file )}[/b]  " +
			                 $"[color={GetAnimationStatusColor( status )}]{status}[/color]  " +
			                 $"[color=#888888]{kind}  {frames}f  {dur}[/color]";
			if ( !string.IsNullOrWhiteSpace( baseRef ) )
				lbl += $"  [color=#77aadd]-> {baseRef}[/color]";
			if ( !string.IsNullOrWhiteSpace( error ) )
				lbl += $"\n[color=#cc8866]{error}[/color]";

			var rtl = new RichTextLabel { BbcodeEnabled = true, FitContent = true };
			rtl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
			rtl.AddThemeFontSizeOverride( "normal_font_size", 11 );
			rtl.Text = lbl;
			row.AddChild( rtl );

			_animContainer.AddChild( row );
		}
	}

	private static string GetAnimationStatusColor( string status ) => status switch
	{
		"bound" => "#88cc66",
		"disabled" => "#ccaa55",
		"skipped-existing" => "#ffaa55",
		"bind-failed" => "#ff7777",
		"unresolved" => "#ff6666",
		_ => "#aaaaaa",
	};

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
		TblR( sb, "WhichUIType",       $"{obj.WhichUiType}" );
		TblR( sb, "RideTypeStringIdx", $"{obj.RideTypeStringIndex}" );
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

	// ── Refresh after level load / switch ─────────────────────────────────────

	private void RefreshAll()
	{
		string levelName = _loader.CurrentLevel;

		if ( _currentLevelLabel != null )
			_currentLevelLabel.Text = $"Current: {levelName}";

		// Reload all SAM objects for the new level.
		_allSamObjects.Clear();
		foreach ( var (dir, cat) in SamCategories )
		{
			var objs = SamLoader.LoadObjectDirectory( $"levels/{levelName}", dir, cat );
			_allSamObjects.AddRange( objs );
		}

		_levelSam = SamLoader.LoadLevel( $"levels/{levelName}" );

		RefreshSamList();
		RefreshLevelSam();
		RefreshInspectorList();
		RefreshAudioTab();

		// Return to list view on level change
		if ( _inspectorListView != null )   _inspectorListView.Visible   = true;
		if ( _inspectorDetailView != null ) _inspectorDetailView.Visible = false;
		RebuildEntityBoundsOverlay();
	}

	private void RefreshAudioTab()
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

	private void EnsureEntityBoundsOverlay()
	{
		if ( _entityBoundsMeshInstance != null && GodotObject.IsInstanceValid( _entityBoundsMeshInstance ) )
			return;

		var immediate = new ImmediateMesh();
		_entityBoundsMeshInstance = new MeshInstance3D
		{
			Name = "DebugEntityBounds",
			Mesh = immediate,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			Visible = false,
		};

		var material = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			AlbedoColor = EntityBoundsColor,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			NoDepthTest = true,
			VertexColorUseAsAlbedo = true,
		};
		_entityBoundsMeshInstance.MaterialOverride = material;
		_loader.AddChild( _entityBoundsMeshInstance );
	}

	private void UpdateEntityBoundsVisibility()
	{
		if ( _entityBoundsMeshInstance == null || !GodotObject.IsInstanceValid( _entityBoundsMeshInstance ) )
			return;

		_entityBoundsMeshInstance.Visible = _panel.Visible;
	}

	private void UpdateCameraPositionLabel()
	{
		if ( _cameraPositionLabel == null || _camera == null )
			return;

		Vector3 p = _camera.GlobalPosition;
		_cameraPositionLabel.Text = $"Cam: {p.X:F1}, {p.Y:F1}, {p.Z:F1}";
	}

	private void RebuildEntityBoundsOverlay()
	{
		EnsureEntityBoundsOverlay();
		if ( _entityBoundsMeshInstance?.Mesh is not ImmediateMesh immediate )
			return;

		immediate.ClearSurfaces();
		immediate.SurfaceBegin( Mesh.PrimitiveType.Lines );

		foreach ( var entity in EnumerateDebugEntityNodes() )
		{
			if ( !TryGetWorldBounds( entity, out var min, out var max ) )
				continue;

			AddBoundsLines( immediate, min, max );
		}

		immediate.SurfaceEnd();
	}

	private IEnumerable<Node3D> EnumerateDebugEntityNodes()
	{
		string[] groups = { "obstacles", "features", "rides", "shops", "hoardings" };
		foreach ( var groupName in groups )
		{
			var groupRoot = _loader.GetNodeOrNull<Node3D>( groupName );
			if ( groupRoot == null )
				continue;

			foreach ( var child in groupRoot.GetChildren() )
			{
				if ( child is Node3D entity )
					yield return entity;
			}
		}
	}

	private static bool TryGetWorldBounds( Node3D root, out Vector3 min, out Vector3 max )
	{
		min = new Vector3( float.MaxValue, float.MaxValue, float.MaxValue );
		max = new Vector3( float.MinValue, float.MinValue, float.MinValue );
		bool found = false;

		foreach ( var mesh in EnumerateMeshInstances( root ) )
		{
			if ( mesh.Mesh == null )
				continue;

			var aabb = mesh.GetAabb();
			var localMin = aabb.Position;
			var localMax = aabb.Position + aabb.Size;
			var corners = new Vector3[]
			{
				new( localMin.X, localMin.Y, localMin.Z ),
				new( localMax.X, localMin.Y, localMin.Z ),
				new( localMin.X, localMax.Y, localMin.Z ),
				new( localMax.X, localMax.Y, localMin.Z ),
				new( localMin.X, localMin.Y, localMax.Z ),
				new( localMax.X, localMin.Y, localMax.Z ),
				new( localMin.X, localMax.Y, localMax.Z ),
				new( localMax.X, localMax.Y, localMax.Z ),
			};

			foreach ( var corner in corners )
			{
				var world = mesh.GlobalTransform * corner;
				min.X = Mathf.Min( min.X, world.X );
				min.Y = Mathf.Min( min.Y, world.Y );
				min.Z = Mathf.Min( min.Z, world.Z );
				max.X = Mathf.Max( max.X, world.X );
				max.Y = Mathf.Max( max.Y, world.Y );
				max.Z = Mathf.Max( max.Z, world.Z );
				found = true;
			}
		}

		return found;
	}

	private static IEnumerable<MeshInstance3D> EnumerateMeshInstances( Node node )
	{
		foreach ( var child in node.GetChildren() )
		{
			if ( child is MeshInstance3D mesh )
				yield return mesh;

			foreach ( var nested in EnumerateMeshInstances( child ) )
				yield return nested;
		}
	}

	private static void AddBoundsLines( ImmediateMesh mesh, Vector3 min, Vector3 max )
	{
		var c000 = new Vector3( min.X, min.Y, min.Z );
		var c100 = new Vector3( max.X, min.Y, min.Z );
		var c010 = new Vector3( min.X, max.Y, min.Z );
		var c110 = new Vector3( max.X, max.Y, min.Z );
		var c001 = new Vector3( min.X, min.Y, max.Z );
		var c101 = new Vector3( max.X, min.Y, max.Z );
		var c011 = new Vector3( min.X, max.Y, max.Z );
		var c111 = new Vector3( max.X, max.Y, max.Z );

		AddLine( mesh, c000, c100 );
		AddLine( mesh, c100, c110 );
		AddLine( mesh, c110, c010 );
		AddLine( mesh, c010, c000 );
		AddLine( mesh, c001, c101 );
		AddLine( mesh, c101, c111 );
		AddLine( mesh, c111, c011 );
		AddLine( mesh, c011, c001 );
		AddLine( mesh, c000, c001 );
		AddLine( mesh, c100, c101 );
		AddLine( mesh, c110, c111 );
		AddLine( mesh, c010, c011 );
	}

	private static void AddLine( ImmediateMesh mesh, Vector3 a, Vector3 b )
	{
		mesh.SurfaceSetColor( EntityBoundsColor );
		mesh.SurfaceAddVertex( a );
		mesh.SurfaceSetColor( EntityBoundsColor );
		mesh.SurfaceAddVertex( b );
	}
}
