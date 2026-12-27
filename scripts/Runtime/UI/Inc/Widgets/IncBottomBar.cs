using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Bottom-centre gizmo button bar: Attractions, Staff, Visitors, Finance, Park, Maps.
/// Positioned directly like the original _bar PanelContainer — no FullRect wrapper.
/// </summary>
public sealed partial class IncBottomBar : Control
{
	private sealed record MenuItemDef( string Label, string? CommandId = null, bool IncOnly = false );
	private sealed record GizmoMenuDef( string Title, string TextureStem, MenuItemDef[] Items );

	private sealed partial class BubbleTail : Control
	{
		private readonly Color _fillColor;

		public BubbleTail( Color fillColor )
		{
			_fillColor = fillColor;
			MouseFilter = MouseFilterEnum.Ignore;
			CustomMinimumSize = new Vector2( 28f, 20f );
		}

		public override void _Draw()
		{
			var width = Size.X;
			var height = Size.Y;
			var points = new[]
			{
				new Vector2( width * 0.15f, 0f ),
				new Vector2( width * 0.85f, 0f ),
				new Vector2( width * 0.50f, height ),
			};
			DrawColoredPolygon( points, _fillColor );
		}
	}

	private static bool French => GameOptions.Language == GameLanguage.French;
	private static readonly GizmoMenuDef[] GizmoMenus =
	{
		new( "Attractions", "giz_attract", new[]
		{
			new MenuItemDef( "Build Attractions", "attract_build" ),
			new MenuItemDef( "List All Attractions", "attract_list" ),
			new MenuItemDef( "Research Lab", "research_lab" ),
			new MenuItemDef( "Attraction Finance Controls", "attract_finance" ),
		}),
		new( "Staff", "giz_staff", new[]
		{
			new MenuItemDef( "Hire Staff", "staff_hire" ),
			new MenuItemDef( "List All Staff", "staff_list" ),
			new MenuItemDef( "Train Staff", "staff_train", IncOnly: true ),
			new MenuItemDef( "Locate Staff", "staff_locate" ),
			new MenuItemDef( "Staff Finance Controls", "staff_wages" ),
		}),
		new( "Visitors", "giz_visitors", new[]
		{
			new MenuItemDef( "Visitor Statistics", "visitor_stats" ),
			new MenuItemDef( "List All Visitors", "visitor_list" ),
			new MenuItemDef( "Locate Visitors", "visitor_locate" ),
		}),
		new( "Finance", "giz_finance", new[]
		{
			new MenuItemDef( "Financial Statistics", "finance_stats" ),
			new MenuItemDef( "Loans", "finance_loans" ),
			new MenuItemDef( "Share Portfolio", "finance_shares" ),
		}),
		new( "Park", "giz_park", new[]
		{
			new MenuItemDef( "Park Gates", "park_gates" ),
			new MenuItemDef( "Park Awards", "park_awards" ),
			new MenuItemDef( "Park Statistics", "park_stats" ),
			new MenuItemDef( "Objectives", "objectives", IncOnly: true ),
			new MenuItemDef( "Challenges", "challenges", IncOnly: true ),
			new MenuItemDef( "Close Park", "park_gates" ),
		}),
		new( "Maps", "giz_maps", new[]
		{
			new MenuItemDef( "Overview Map", "map_overview" ),
			new MenuItemDef( "Park Map", "map_park" ),
		}),
	};

	private LevelLoader _level = null!;
	private GameUiScale _scale;
	private Action<string> _onMenuCommand = null!;
	private readonly Dictionary<string, Button> _gizmoButtons = new();
	private readonly Dictionary<string, GizmoMenuDef> _menuByStem = new( StringComparer.OrdinalIgnoreCase );
	private Control _menuPopup = null!;
	private PanelContainer _menuPanel = null!;
	private VBoxContainer _menuContent = null!;
	private VBoxContainer _menuItems = null!;
	private Control _menuAnchor = null!;
	private Label _menuTitle = null!;
	private string? _activeStem;

	public void Init( LevelLoader level, GameUiScale scale, Action<string> onMenuCommand )
	{
		_level = level;
		_scale = scale;
		_onMenuCommand = onMenuCommand;
		foreach ( var menu in GizmoMenus )
			_menuByStem[menu.TextureStem] = menu;
		Build();
	}

	/// <summary>Show or hide the bottom bar (e.g. hidden during first-person camera).</summary>
	public new void SetVisible( bool visible )
	{
		Visible = visible;
		if ( !visible )
			CloseMenu();
	}

	public override void _UnhandledInput( InputEvent @event )
	{
		if ( !Visible || _activeStem == null || @event is not InputEventMouseButton mouseButton ||
			!mouseButton.Pressed || mouseButton.ButtonIndex != MouseButton.Left )
			return;

		var mousePosition = GetViewport().GetMousePosition();
		if ( _menuPopup.GetGlobalRect().HasPoint( mousePosition ) )
			return;

		foreach ( var button in _gizmoButtons.Values )
		{
			if ( button.GetGlobalRect().HasPoint( mousePosition ) )
				return;
		}

		CloseMenu();
	}

	/// <summary>Height of the categories and of the tool row on the lower screen.</summary>
	internal const float LowerHeight = 160;
	private bool _lower;

	/// <summary>On the lower screen the categories are large, along the top, left of the menu button.</summary>
	internal void SetLower( bool lower )
	{
		_lower = lower;
		CloseMenu();
		AnchorLeft = lower ? 0 : 0.42f;
		AnchorTop = AnchorBottom = lower ? 0 : 1;
		OffsetLeft = lower ? 8 : 0;
		OffsetRight = lower ? -8 : -_scale.F( 6 );
		OffsetTop = lower ? 0 : -_scale.F( IncHudOverlay.BarHeight );
		OffsetBottom = lower ? 8 + LowerHeight : 0;
		foreach ( var button in _gizmoButtons.Values )
		{
			button.IconAlignment = lower ? HorizontalAlignment.Center : HorizontalAlignment.Left;
			button.VerticalIconAlignment = lower ? VerticalAlignment.Top : VerticalAlignment.Center;
			int font = lower ? 28 : _scale.I( 13 );
			button.AddThemeFontSizeOverride( "font_size", font );
			button.AddThemeConstantOverride( "icon_max_width", lower ? 90 : _scale.I( 24 ) );
			float width = button.GetThemeFont( "font" ).GetStringSize( button.Text, fontSize: font ).X;
			// Flush with the top edge of the screen: no rounding up there.
			foreach ( string state in new[] { "normal", "hover", "pressed", "hover_pressed" } )
				if ( button.GetThemeStylebox( state ) is StyleBoxFlat box )
					box.CornerRadiusTopLeft = box.CornerRadiusTopRight = lower ? 0 : _scale.I( 7 );
			button.CustomMinimumSize = lower ? new Vector2( width + 16, LowerHeight + 8 ) : new Vector2( width + _scale.F( 39 ), _scale.F( 34 ) );
		}
	}

	private void Build()
	{
		AnchorLeft = 0.42f;
		AnchorRight = AnchorTop = AnchorBottom = 1f;
		OffsetTop = -_scale.F( IncHudOverlay.BarHeight );
		OffsetRight = -_scale.F( 6 );
		MouseFilter = MouseFilterEnum.Ignore;
		var buttons = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		buttons.AddThemeConstantOverride( "separation", _scale.I( 4 ) );
		AddChild( buttons );
		string[] labels = French
			? new[] { "Attractions", "Personnel", "Visiteurs", "Finances", "Parc", "Carte" }
			: new[] { "Attractions", "Staff", "Visitors", "Finances", "Park", "Map" };
		for ( int i = 0; i < GizmoMenus.Length; i++ )
			buttons.AddChild( CreateGizmoButton( GizmoMenus[i].TextureStem, labels[i] ) );

		void Fit()
		{
			var minimum = buttons.GetCombinedMinimumSize();
			if ( minimum.X <= 0 || Size.X <= 0 ) return;
			float factor = Mathf.Min( 1, Size.X / minimum.X );
			buttons.Size = new Vector2( Size.X / factor, minimum.Y );
			buttons.Scale = Vector2.One * factor;
			buttons.Position = new Vector2( 0, (Size.Y - minimum.Y * factor) / 2 );
		}
		Resized += Fit;
		buttons.MinimumSizeChanged += Fit;
		Fit();
		BuildMenuPopup();
	}

	private Button CreateGizmoButton( string baseName, string label )
	{
		var button = new Button
		{
			Name = baseName, Text = label, Icon = GameData.Has( OpenTP.GameTitle.Inc ) ? GameUiTextures.Load( $"{baseName}.fsh" ) : null,
			ExpandIcon = true, IconAlignment = HorizontalAlignment.Left, ToggleMode = true,
			FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand,
			SizeFlagsHorizontal = SizeFlags.ExpandFill, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
		};
		int fontSize = _scale.I( 13 );
		button.AddThemeFontSizeOverride( "font_size", fontSize );
		button.AddThemeConstantOverride( "icon_max_width", _scale.I( 24 ) );
		button.AddThemeConstantOverride( "h_separation", _scale.I( 4 ) );
		float width = button.GetThemeFont( "font" ).GetStringSize( label, fontSize: fontSize ).X;
		button.CustomMinimumSize = new Vector2( width + _scale.F( 39 ), _scale.F( 34 ) );
		StyleBoxFlat Tab( string colour, bool active )
		{
			var box = new StyleBoxFlat { BgColor = new Color( colour ), ContentMarginLeft = _scale.F( 5 ),
				ContentMarginRight = _scale.F( 5 ), BorderColor = UiTheme.Color( "bottom_bar/content_margin_right_border_color" ), BorderWidthBottom = active ? _scale.I( 2 ) : 0 };
			box.SetCornerRadiusAll( _scale.I( 7 ) );
			return box;
		}
		button.AddThemeStyleboxOverride( "normal", Tab( "17446c", false ) );
		button.AddThemeStyleboxOverride( "hover", Tab( "217eb0", true ) );
		button.AddThemeStyleboxOverride( "pressed", Tab( "086e9f", true ) );
		button.AddThemeStyleboxOverride( "hover_pressed", Tab( "086e9f", true ) );
		foreach ( string state in new[] { "font_color", "font_hover_color", "font_pressed_color" } )
			button.AddThemeColorOverride( state, Colors.White );
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		button.Pressed += () => ToggleMenu( baseName );
		button.AddToGroup( "park_toolbar" );
		_gizmoButtons[baseName] = button;
		return button;
	}

	private void BuildMenuPopup()
	{
		_menuPopup = new Control
		{
			Name = "ToolbarPopup",
			Visible = false,
			ZIndex = 50,
		};
		AddChild( _menuPopup );
		_menuPopup.AddToGroup( "park_toolbar_popup" );

		_menuPanel = new PanelContainer
		{
			MouseFilter = MouseFilterEnum.Stop,
			CustomMinimumSize = _scale.V( 140, 0 ),
		};
		_menuPanel.AddThemeStyleboxOverride( "panel", CreateMenuBubbleStylebox() );
		_menuPopup.AddChild( _menuPanel );

		var padding = new MarginContainer();
		padding.AddThemeConstantOverride( "margin_left", _scale.I( 9 ) );
		padding.AddThemeConstantOverride( "margin_top", _scale.I( 8 ) );
		padding.AddThemeConstantOverride( "margin_right", _scale.I( 9 ) );
		padding.AddThemeConstantOverride( "margin_bottom", _scale.I( 7 ) );
		_menuPanel.AddChild( padding );

		_menuContent = new VBoxContainer();
		_menuContent.AddThemeConstantOverride( "separation", _scale.I( 10 ) );
		padding.AddChild( _menuContent );

		_menuTitle = new Label();
		_menuTitle.AddThemeFontSizeOverride( "font_size", _scale.I( 16 ) );
		_menuTitle.AddThemeColorOverride( "font_color", Colors.White );
		_menuContent.AddChild( _menuTitle );

		_menuItems = new VBoxContainer();
		_menuItems.AddThemeConstantOverride( "separation", _scale.I( 6 ) );
		_menuContent.AddChild( _menuItems );

		_menuAnchor = new BubbleTail( UiTheme.Color( "bottom_bar/menu_anchor" ) )
		{
			SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
		};
		_menuPopup.AddChild( _menuAnchor );
	}

	private StyleBoxFlat CreateMenuBubbleStylebox()
	{
		return new StyleBoxFlat
		{
			BgColor = UiTheme.Color( "bottom_bar/bg_color" ),
			CornerRadiusTopLeft = _scale.I( 12 ),
			CornerRadiusTopRight = _scale.I( 12 ),
			CornerRadiusBottomLeft = _scale.I( 12 ),
			CornerRadiusBottomRight = _scale.I( 12 ),
			ShadowColor = UiTheme.Color( "bottom_bar/shadow_color" ),
			ShadowSize = _scale.I( 2 ),
		};
	}

	private void ToggleMenu( string stem )
	{
		if ( _activeStem == stem )
		{
			CloseMenu();
			return;
		}

		ShowMenu( stem );
	}

	private void ShowMenu( string stem )
	{
		if ( !_menuByStem.TryGetValue( stem, out var menu ) || !_gizmoButtons.TryGetValue( stem, out var button ) )
			return;

		ClearMenuItems();

		_menuTitle.Text = button.Text;
		_menuTitle.AddThemeFontSizeOverride( "font_size", _lower ? 38 : _scale.I( 16 ) );
		foreach ( var item in menu.Items )
			if ( !item.IncOnly || !_level.IsWorldPark )
				_menuItems.AddChild( CreateMenuItemButton( item ) );

		_activeStem = stem;
		SyncGizmoPressedState();
		_menuPopup.Visible = true;
		// Escape (and a pad's circle) closes the bubble like any window.
		UiWindowStack.Remove( CloseMenu );
		UiWindowStack.Push( CloseMenu );
		CallDeferred( nameof(PositionActiveMenu) );
	}

	private void ClearMenuItems()
	{
		foreach ( Node child in _menuItems.GetChildren() )
		{
			_menuItems.RemoveChild( child );
			child.Free();
		}
	}

	private Button CreateMenuItemButton( MenuItemDef item )
	{
		var button = new Button
		{
			Text = item.CommandId == "map_park" && GameOptions.Language == GameLanguage.French ? UiText.Line( 853 ) : item.Label,
			Alignment = HorizontalAlignment.Left,
			Flat = true,
			Disabled = string.IsNullOrEmpty( item.CommandId ),
			FocusMode = FocusModeEnum.None,
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		button.AddThemeFontSizeOverride( "font_size", _lower ? 40 : _scale.I( 15 ) );
		if ( _lower ) button.CustomMinimumSize = new Vector2( 560, 90 );
		button.AddThemeColorOverride( "font_color", UiTheme.Color( "bottom_bar/button_font_color" ) );
		button.AddThemeColorOverride( "font_hover_color", Colors.White );
		button.AddThemeColorOverride( "font_disabled_color", UiTheme.Color( "bottom_bar/button_font_disabled_color" ) );
		button.AddThemeStyleboxOverride( "focus", new StyleBoxEmpty() );
		button.Pressed += () =>
		{
			if ( string.IsNullOrEmpty( item.CommandId ) )
				return;

			CloseMenu();
			_onMenuCommand( item.CommandId );
		};
		return button;
	}

	private void PositionActiveMenu()
	{
		if ( _activeStem == null || !_gizmoButtons.TryGetValue( _activeStem, out var button ) )
			return;

		var panelSize = _menuPanel.GetCombinedMinimumSize();
		_menuPanel.Size = panelSize;
		_menuAnchor.Position = new Vector2(
			panelSize.X * 0.5f - _menuAnchor.CustomMinimumSize.X * 0.5f,
			panelSize.Y - _scale.F( 1 ) );

		var popupSize = new Vector2(
			panelSize.X,
			panelSize.Y + _menuAnchor.CustomMinimumSize.Y );
		_menuPopup.Size = popupSize;

		var buttonRect = button.GetGlobalRect();
		var localOrigin = GetGlobalRect().Position;
		var buttonCenter = buttonRect.GetCenter() - localOrigin;
		float x = Mathf.Clamp( buttonCenter.X - popupSize.X * 0.5f, -localOrigin.X + 8, Size.X - popupSize.X );
		_menuAnchor.Position = new Vector2( buttonCenter.X - x - _menuAnchor.Size.X / 2, _menuAnchor.Position.Y );
		float y = _lower ? Size.Y + 8 : buttonRect.Position.Y - localOrigin.Y - popupSize.Y - _scale.F( 6 );
		_menuAnchor.Visible = !_lower; // The tail points down.

		_menuPopup.Position = new Vector2( x, y );
	}

	private void CloseMenu()
	{
		UiWindowStack.Remove( CloseMenu );
		_activeStem = null;
		_menuPopup.Visible = false;
		SyncGizmoPressedState();
	}

	private void SyncGizmoPressedState()
	{
		foreach ( var pair in _gizmoButtons )
			pair.Value.ButtonPressed = pair.Key == _activeStem;
	}
}
