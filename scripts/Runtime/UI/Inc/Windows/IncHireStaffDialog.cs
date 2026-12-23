using Godot;
using System;
using System.Collections.Generic;
using OpenTP.Simulation.Staff;

/// <summary>
/// The Hire Staff screen: one tab per role, a row per candidate of the pool with name,
/// experience bar, monthly wage and agency (Game.exe:00540940 / 00540180). Highlighting a row
/// shows the candidate's sprite (00540c60); hiring attaches the candidate to the cursor
/// (Staff_SelectHiringCandidate, 00630d10). The layout follows the other management screens of
/// the runtime, not the native widget file.
/// </summary>
public sealed partial class IncHireStaffDialog : Control
{
	private sealed record TabDef( SimulationStaffRole Role, string Texture, int TitleUiText );

	private static readonly TabDef[] Tabs =
	{
		new( SimulationStaffRole.Handyman,    "tab_scleaner",   UiString.HireCleaners ),
		new( SimulationStaffRole.Gardener,    "tab_sgardenr",   UiString.HireGardeners ),
		new( SimulationStaffRole.Mechanic,    "tab_sengnr",     UiString.HireEngineers ),
		new( SimulationStaffRole.Entertainer, "tab_sentertnr",  UiString.HireEntertainers ),
		new( SimulationStaffRole.Guard,       "tab_sguard",     UiString.HireGuards ),
		new( SimulationStaffRole.Researcher,  "tab_sscientst",  UiString.HireScientists ),
	};

	private static readonly int[] ColUiStrings =
		{ UiString.ColCandidateName, UiString.ColExperienceLevel, UiString.ColMonthlyWage, UiString.ColSupplyingAgency };
	private static readonly int[] ColMinWidths = { 0, 110, 90, 150 };
	/// <summary>UITEXT of agencies 0..3, table 009d2cd8.</summary>
	private const int FirstAgencyName = 0x6e;

	private LevelLoader _loader = null!;
	private GameUiScale _scale;
	private Control _panel = null!;
	private Label _title = null!;
	private Label _empty = null!;
	private Tree _tree = null!;
	private TextureRect _portrait = null!;
	private readonly List<(Control Root, SubViewport Vp, Camera3D Cam, Node3D Node)> _backdrops = new();
	private readonly Dictionary<int, IncMd2Button> _tabButtons = new();
	private int _activeTab;
	private ParkStaff? _staff;

	/// <summary>Raised when a candidate is to be placed in the park.</summary>
	public Action<int>? HireRequested;

	public void Init( LevelLoader loader, GameUiScale scale )
	{
		_loader = loader;
		_scale = scale;
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Build();
	}

	public void Open()
	{
		if ( _loader.Staff is not { } staff )
			return;
		if ( !_panel.Visible )
			UiWindowStack.Push( CloseDialog );
		Follow( staff );
		_panel.Visible = true;
		SelectTab( _activeTab );
		CallDeferred( nameof( SyncBackdrops ) );
	}

	public void CloseDialog()
	{
		UiWindowStack.Remove( CloseDialog );
		Follow( null );
		_panel.Visible = false;
	}

	public override void _ExitTree() => Follow( null );

	public override void _Process( double delta )
	{
		// A reload replaces the park and its pool.
		if ( _panel.Visible && _loader.Staff != _staff )
			CloseDialog();
	}

	private void Follow( ParkStaff? staff )
	{
		if ( _staff != null )
		{
			_staff.Pool.Changed -= Populate;
			_staff.HighlightedSlot = -1;
		}
		_staff = staff;
		if ( _staff != null )
			_staff.Pool.Changed += Populate;
	}

	private void Build()
	{
		_panel = new Control { Name = "HireStaff", Visible = false, ClipContents = true };
		_panel.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		_panel.OffsetLeft = _scale.I( 8 );
		_panel.OffsetTop = _scale.I( 8 );
		_panel.OffsetRight = -_scale.I( 8 );
		_panel.OffsetBottom = -_scale.I( 8 );
		AddChild( _panel );
		AddBackdrop( _panel, _loader.BuildUiWindowPreviewNode() );

		var padding = new MarginContainer();
		padding.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		foreach ( var (side, size) in new[] { ("margin_left", 12), ("margin_top", 8), ("margin_right", 12), ("margin_bottom", 8) } )
			padding.AddThemeConstantOverride( side, _scale.I( size ) );
		_panel.AddChild( padding );

		var outer = new VBoxContainer();
		outer.AddThemeConstantOverride( "separation", _scale.I( 4 ) );
		padding.AddChild( outer );

		var titleRow = new HBoxContainer { CustomMinimumSize = new Vector2( 0, _scale.I( 40 ) ) };
		outer.AddChild( titleRow );
		_title = Text( 20 );
		_title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		titleRow.AddChild( _title );
		var close = IncButton.Create( _loader, "close", _scale.V( 32, 32 ), "Close" );
		close.Pressed += CloseDialog;
		titleRow.AddChild( close );

		var strip = new HBoxContainer();
		strip.AddThemeConstantOverride( "separation", _scale.I( 2 ) );
		outer.AddChild( strip );
		for ( int i = 0; i < Tabs.Length; i++ )
		{
			int captured = i;
			var button = IncMd2Button.CreateFromMd2( _loader, md2File: $"{Tabs[i].Texture}.MD2", size: _scale.V( 60, 60 ),
				tooltip: Tabs[i].Role.ToString(), toggle: true, sound: UiSoundPlayer.UiSound.Select );
			button.Name = Tabs[i].Role.ToString();
			button.Pressed += () => SelectTab( captured );
			_tabButtons[i] = button;
			strip.AddChild( button );
		}

		var middle = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		middle.AddThemeConstantOverride( "separation", _scale.I( 6 ) );
		outer.AddChild( middle );
		BuildList( middle );

		var side2 = new VBoxContainer { CustomMinimumSize = new Vector2( _scale.I( 120 ), 0 ) };
		middle.AddChild( side2 );
		_portrait = new TextureRect
		{
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			TextureFilter = TextureFilterEnum.Nearest,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		side2.AddChild( _portrait );
		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
		side2.AddChild( buttons );
		var okay = IncButton.Create( _loader, "okay", _scale.V( 32, 32 ), "OK" );
		okay.Name = "Hire";
		okay.Pressed += Hire;
		buttons.AddChild( okay );
		var cancel = IncButton.Create( _loader, "cancel", _scale.V( 32, 32 ), "Cancel" );
		cancel.Pressed += CloseDialog;
		buttons.AddChild( cancel );
	}

	private void BuildList( HBoxContainer middle )
	{
		var frame = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		middle.AddChild( frame );
		AddBackdrop( frame, _loader.BuildUiFramePreviewNode() );

		var margin = new MarginContainer();
		margin.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		foreach ( var side in new[] { "margin_left", "margin_top", "margin_right", "margin_bottom" } )
			margin.AddThemeConstantOverride( side, _scale.I( 8 ) );
		frame.AddChild( margin );

		var column = new VBoxContainer();
		column.AddThemeConstantOverride( "separation", 0 );
		margin.AddChild( column );

		var headers = new HBoxContainer();
		headers.AddThemeConstantOverride( "separation", 0 );
		column.AddChild( headers );
		for ( int col = 0; col < ColUiStrings.Length; col++ )
		{
			var cell = new Control
			{
				CustomMinimumSize = new Vector2( _scale.I( ColMinWidths[col] ), _scale.I( 36 ) ),
				SizeFlagsHorizontal = col == 0 ? SizeFlags.ExpandFill : SizeFlags.ShrinkCenter,
			};
			headers.AddChild( cell );
			AddBackdrop( cell, _loader.BuildUiCbutPreviewNode() );
			var label = Text( 11 );
			label.Text = UiText.Get( ColUiStrings[col] ).Replace( '\n', ' ' );
			label.HorizontalAlignment = HorizontalAlignment.Center;
			label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			label.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
			cell.AddChild( label );
		}

		var dark = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		dark.AddThemeStyleboxOverride( "panel", new StyleBoxFlat { BgColor = new Color( 0.02f, 0.02f, 0.04f ) } );
		column.AddChild( dark );

		_tree = new Tree
		{
			Name = "Candidates",
			HideRoot = true,
			SelectMode = Tree.SelectModeEnum.Row,
			Columns = ColUiStrings.Length,
		};
		_tree.AddThemeFontSizeOverride( "font_size", _scale.I( 11 ) );
		_tree.AddThemeColorOverride( "font_color", Colors.White );
		for ( int col = 0; col < ColUiStrings.Length; col++ )
		{
			_tree.SetColumnExpand( col, col == 0 );
			if ( col > 0 )
				_tree.SetColumnCustomMinimumWidth( col, _scale.I( ColMinWidths[col] ) );
		}
		_tree.ItemSelected += Highlight;
		_tree.ItemActivated += Hire;
		dark.AddChild( _tree );

		_empty = Text( 14 );
		_empty.HorizontalAlignment = HorizontalAlignment.Center;
		_empty.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_empty.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		margin.AddChild( _empty );
	}

	private void SelectTab( int index )
	{
		_activeTab = index;
		foreach ( var pair in _tabButtons )
			pair.Value.SetActive( pair.Key == index );
		_title.Text = UiText.Get( Tabs[index].TitleUiText ).Replace( '\n', ' ' );
		if ( _staff != null )
			_staff.HighlightedSlot = -1;
		Populate();
	}

	private void Populate()
	{
		if ( _staff == null )
			return;
		int highlighted = _staff.HighlightedSlot;
		_tree.Clear();
		var root = _tree.CreateItem();
		var role = Tabs[_activeTab].Role;
		bool needsLab = role == SimulationStaffRole.Researcher && !_loader.HasResearchRoom();
		TreeItem? keep = null;
		int rows = 0;
		for ( int i = 0; !needsLab && i < _staff.Pool.Slots.Count; i++ )
		{
			var slot = _staff.Pool.Slots[i];
			if ( !slot.Active || slot.Candidate.Role != role )
				continue;
			var item = _tree.CreateItem( root );
			item.SetMetadata( 0, i );
			item.SetText( 0, _staff.Pool.NameOf( slot ).Replace( '\n', ' ' ) );
			// The original passes the percentage of MaxExperience to a bar of 1024 units.
			int percent = _staff.ExperiencePercent( slot.Candidate.Experience );
			item.SetTooltipText( 1, $"{percent} %" );
			item.SetCellMode( 1, TreeItem.TreeCellMode.Custom );
			item.SetCustomDrawCallback( 1, Callable.From<TreeItem, Rect2>( ( _, cell ) => DrawBar( cell, percent ) ) );
			item.SetText( 2, $"$ {slot.Candidate.MonthlyWage}" );
			item.SetText( 3, UiText.Get( FirstAgencyName + slot.Candidate.AgencyTier ).Replace( '\n', ' ' ) );
			rows++;
			if ( i == highlighted )
				keep = item;
		}

		_empty.Text = rows > 0 ? "" : UiText.Get( needsLab ? UiString.HireNeedResearchLab : UiString.HireNoneAvailable )
			.Replace( '\n', ' ' );
		if ( keep != null )
			keep.Select( 0 );
		else
		{
			_staff.HighlightedSlot = -1;
			_portrait.Texture = null;
		}
	}

	private void DrawBar( Rect2 cell, int percent )
	{
		var bar = cell.GrowIndividual( -6, -4, -6, -4 );
		_tree.DrawRect( bar, new Color( 1f, 1f, 1f, 0.15f ) );
		_tree.DrawRect( new Rect2( bar.Position, new Vector2( bar.Size.X * percent / 100f, bar.Size.Y ) ), new Color( "ffc800" ) );
	}

	private void Highlight()
	{
		if ( _staff == null || _tree.GetSelected() is not { } item )
			return;
		int index = (int)item.GetMetadata( 0 );
		_staff.HighlightedSlot = index;
		var path = _staff.SpritePath( _staff.Pool.Slots[index].Candidate );
		_portrait.Texture = path != null ? TpiLoader.LoadTpcFrame( path ) : null;
	}

	private void Hire()
	{
		if ( _staff == null || _staff.HighlightedSlot < 0 )
			return;
		int index = _staff.HighlightedSlot;
		var slot = _staff.Pool.Slots[index];
		// Without a sprite sheet there is nothing to put in the park.
		if ( !slot.Active || _staff.SpritePath( slot.Candidate ) == null )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error );
			return;
		}
		CloseDialog();
		HireRequested?.Invoke( index );
	}

	private Label Text( int size )
	{
		var label = new Label { VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
		label.AddThemeFontSizeOverride( "font_size", _scale.I( size ) );
		label.AddThemeColorOverride( "font_color", Colors.White );
		return label;
	}

	private void AddBackdrop( Control control, Node3D node )
	{
		var (vp, cam) = UiViewportHelper.AddMd2Backdrop( control, node );
		var backdrop = (control, vp, cam, node);
		_backdrops.Add( backdrop );
		control.ItemRectChanged += () => UiViewportHelper.SyncViewportToControl( control, vp, cam, node );
	}

	private void SyncBackdrops()
	{
		foreach ( var (root, vp, cam, node) in _backdrops )
			UiViewportHelper.SyncViewportToControl( root, vp, cam, node );
	}
}
