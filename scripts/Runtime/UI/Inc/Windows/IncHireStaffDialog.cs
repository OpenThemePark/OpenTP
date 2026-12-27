using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTP.Simulation.Staff;

/// <summary>
/// The Hire Staff screen: one tab per role and a row per candidate of the pool with name and
/// monthly wage (Game.exe:00540940 / 00540180). Highlighting a row shows the candidate's sprite
/// (00540c60) and experience; hiring attaches the candidate to the cursor
/// (Staff_SelectHiringCandidate, 00630d10). The layout follows the original's screen as played,
/// not its widget file, and what its four money lines count has not been read from the exe.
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

	private static readonly int[] ColUiStrings = { UiString.ColCandidateName, UiString.ColMonthlyWage };
	private const int WageColumnWidth = 130;

	private LevelLoader _loader = null!;
	private GameUiScale _scale;
	private Control _panel = null!;
	private Label _title = null!;
	private Label _empty = null!;
	private Tree _tree = null!;
	private TextureRect _portrait = null!;
	private Label _cash = null!;
	private Label _income = null!, _wages = null!, _costs = null!, _result = null!;
	private Control _skill = null!;
	private float _skillValue;
	private static string T( string english, string french )
		=> GameOptions.Language == GameLanguage.French ? french : english;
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
		MoveToFront();
		_panel.Visible = true;
		bool world = GameData.Active == OpenTP.GameTitle.World;
		foreach ( var (index, button) in _tabButtons )
			if ( Tabs[index].Role == SimulationStaffRole.Gardener )
				button.GetParent<Control>().Visible = !world;
		SelectTab( world && Tabs[_activeTab].Role == SimulationStaffRole.Gardener ? 0 : _activeTab );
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
		else if ( _panel.Visible )
			RefreshMoney();
	}

	private void RefreshMoney()
	{
		if ( _loader.Finance is not { } finance )
			return;
		var (taken, spent) = finance.MonthFigures;
		int wages = _staff?.Members.Sum( member => member.MonthlyWage ) ?? 0;
		int other = Math.Max( spent - wages, 0 );
		_cash.Text = $"{finance.Balance} $";
		_income.Text = $"{taken}$";
		_wages.Text = $"{wages}$";
		_costs.Text = $"{other}$";
		_result.Text = $"{taken - wages - other}$";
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
		IncWindowSkin.Backdrop( _panel );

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
		var balance = new Control { CustomMinimumSize = new Vector2( _scale.I( 110 ), 0 ) };
		titleRow.AddChild( balance );
		_title = IncWindowSkin.Title( "", _scale.F( 1 ) );
		_title.HorizontalAlignment = HorizontalAlignment.Center;
		titleRow.AddChild( _title );
		_cash = IncWindowSkin.Title( "", _scale.F( 1 ), 20 );
		_cash.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
		_cash.CustomMinimumSize = balance.CustomMinimumSize;
		_cash.HorizontalAlignment = HorizontalAlignment.Right;
		titleRow.AddChild( _cash );
		titleRow.AddChild( IncWindowSkin.Close( _scale.F( 32 ), CloseDialog ) );

		var middle = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		middle.AddThemeConstantOverride( "separation", _scale.I( 16 ) );
		outer.AddChild( middle );
		BuildCandidate( middle );

		var folder = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.3f };
		folder.AddThemeConstantOverride( "separation", 0 );
		middle.AddChild( folder );
		var strip = new HBoxContainer();
		strip.AddThemeConstantOverride( "separation", _scale.I( 2 ) );
		folder.AddChild( strip );
		for ( int i = 0; i < Tabs.Length; i++ )
		{
			int captured = i;
			var button = IncMd2Button.CreateFromMd2( _loader, md2File: $"{Tabs[i].Texture}.MD2", size: _scale.V( 48, 48 ),
				tooltip: Tabs[i].Role.ToString(), toggle: true, sound: UiSoundPlayer.UiSound.Select );
			button.Name = Tabs[i].Role.ToString();
			button.Pressed += () => SelectTab( captured );
			_tabButtons[i] = button;
			strip.AddChild( IncWindowSkin.Folder( button, _scale.F( 1 ) ) );
		}

		var sheet = IncWindowSkin.Sheet( _scale.F( 1 ) );
		folder.AddChild( sheet );
		var column = new VBoxContainer();
		sheet.AddChild( column );
		BuildList( column );
		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
		column.AddChild( buttons );
		var okay = IncButton.Create( _loader, "okay", _scale.V( 32, 32 ), "OK" );
		okay.Name = "Hire";
		okay.Pressed += Hire;
		buttons.AddChild( okay );
	}

	// The left side: the candidate's figure, their experience and the month's money.
	private void BuildCandidate( HBoxContainer middle )
	{
		var side = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		side.AddThemeConstantOverride( "separation", _scale.I( 12 ) );
		middle.AddChild( side );

		var box = Panel( side );
		box.SizeFlagsVertical = SizeFlags.ExpandFill;
		box.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		box.CustomMinimumSize = _scale.V( 170, 0 );
		_portrait = new TextureRect
		{
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			TextureFilter = TextureFilterEnum.Nearest,
		};
		box.AddChild( _portrait );

		var skill = new HBoxContainer();
		Panel( side ).AddChild( skill );
		var caption = Text( 12 );
		caption.Text = T( "Ability", "Compétence" );
		caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		skill.AddChild( caption );
		_skill = new Control { CustomMinimumSize = _scale.V( 130, 12 ), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		_skill.Draw += () => IncWindowSkin.DrawGauge( _skill, new Rect2( Vector2.Zero, _skill.Size ), _skillValue );
		skill.AddChild( _skill );

		var money = new GridContainer { Columns = 2 };
		Panel( side ).AddChild( money );
		var red = UiTheme.Color( "hire_staff/red" );
		Label Line( string name, Color colour )
		{
			var left = Text( 12 );
			left.Text = name;
			left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			left.AddThemeColorOverride( "font_color", colour );
			money.AddChild( left );
			var right = Text( 12 );
			right.HorizontalAlignment = HorizontalAlignment.Right;
			right.AddThemeColorOverride( "font_color", colour );
			money.AddChild( right );
			return right;
		}
		_income = Line( T( "Money coming in", "Rentrées d'argent" ), Colors.White );
		_wages = Line( T( "- Staff costs", "- Coûts du personnel" ), red );
		_costs = Line( T( "- Other costs", "- Autres coûts" ), red );
		_result = Line( UiText.Get( UiString.Balance ).Replace( '\n', ' ' ), Colors.White );
	}

	private PanelContainer Panel( Control parent )
	{
		var panel = new PanelContainer();
		var style = IncWindowSkin.Box( UiTheme.Color( "hire_staff/style" ), _scale.I( 8 ), _scale.I( 8 ) );
		style.BorderColor = UiTheme.Color( "hire_staff/border_color" );
		style.SetBorderWidthAll( UiTheme.Size( "screen_rim" ) );
		panel.AddThemeStyleboxOverride( "panel", style );
		parent.AddChild( panel );
		return panel;
	}

	private void BuildList( VBoxContainer parent )
	{
		var frame = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		parent.AddChild( frame );
		UiViewportHelper.AddFlatBackdrop( frame, UiViewportHelper.FrameColour, rim: true );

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
				CustomMinimumSize = new Vector2( col == 0 ? 0 : _scale.I( WageColumnWidth ), _scale.I( 36 ) ),
				SizeFlagsHorizontal = col == 0 ? SizeFlags.ExpandFill : SizeFlags.ShrinkCenter,
			};
			headers.AddChild( cell );
			UiViewportHelper.AddFlatBackdrop( cell, UiViewportHelper.HeaderColour );
			var label = Text( 11 );
			label.Text = UiText.Get( ColUiStrings[col] ).Replace( '\n', ' ' );
			label.HorizontalAlignment = HorizontalAlignment.Center;
			label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			label.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
			cell.AddChild( label );
		}

		var dark = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		dark.AddThemeStyleboxOverride( "panel", new StyleBoxFlat { BgColor = UiTheme.Color( "hire_staff/dark_panel" ) } );
		column.AddChild( dark );

		_tree = new Tree
		{
			Name = "Candidates",
			HideRoot = true,
			SelectMode = Tree.SelectModeEnum.Row,
			Columns = ColUiStrings.Length,
		};
		_tree.AddThemeFontSizeOverride( "font_size", _scale.I( 13 ) );
		_tree.AddThemeColorOverride( "font_color", Colors.White );
		for ( int col = 0; col < ColUiStrings.Length; col++ )
		{
			_tree.SetColumnExpand( col, col == 0 );
			if ( col > 0 )
				_tree.SetColumnCustomMinimumWidth( col, _scale.I( WageColumnWidth ) );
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
		foreach (var pair in _tabButtons)
		{
			pair.Value.SetActive(pair.Key == index);
			IncWindowSkin.Select(pair.Value, pair.Key == index, _scale.F(1));
		}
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
		bool needsLab = role == SimulationStaffRole.Researcher &&
			(_loader.IsWorldPark ? _staff.WorldResearch == null : !_loader.HasResearchRoom());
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
			item.SetText( 1, $"{slot.Candidate.MonthlyWage}$" );
			item.SetTextAlignment( 1, HorizontalAlignment.Right );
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
			ShowSkill( 0 );
		}
	}

	private void ShowSkill( int percent )
	{
		_skillValue = percent / 100f;
		_skill.TooltipText = $"{percent} %";
		_skill.QueueRedraw();
	}

	private void Highlight()
	{
		if ( _staff == null || _tree.GetSelected() is not { } item )
			return;
		int index = (int)item.GetMetadata( 0 );
		_staff.HighlightedSlot = index;
		var candidate = _staff.Pool.Slots[index].Candidate;
		// World 00506550 starts the skill display at grade * 20.
		ShowSkill( candidate.WorldGrade * 20 ?? _staff.ExperiencePercent( candidate.Experience ) );
		var path = _staff.SpritePath( candidate );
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
}
