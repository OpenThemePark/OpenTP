using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Bottom-centre gizmo button bar: Attractions, Staff, Visitors, Finance, Park, Maps.
/// Positioned directly like the original _bar PanelContainer — no FullRect wrapper.
/// </summary>
public sealed partial class IncBottomBar : Control
{
	private sealed record MenuItemDef( string Label, string? CommandId = null );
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

	private static readonly Theme TooltipTheme = BuildTooltipTheme();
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
			new MenuItemDef( "Train Staff", "staff_train" ),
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
			new MenuItemDef( "Objectives", "objectives" ),
			new MenuItemDef( "Challenges", "challenges" ),
			new MenuItemDef( "Close Park", "park_gates" ),
		}),
		new( "Maps", "giz_maps", new[]
		{
			new MenuItemDef( "Overview Map", "map_overview" ),
			new MenuItemDef( "Park Map", "map_park" ),
		}),
	};

	private GameUiScale _scale;
	private Action<string> _onMenuCommand = null!;
	private readonly Dictionary<string, TextureButton> _gizmoButtons = new();
	private readonly Dictionary<string, GizmoMenuDef> _menuByStem = new( StringComparer.OrdinalIgnoreCase );
	private Control _menuPopup = null!;
	private PanelContainer _menuPanel = null!;
	private VBoxContainer _menuContent = null!;
	private VBoxContainer _menuItems = null!;
	private Control _menuAnchor = null!;
	private Label _menuTitle = null!;
	private string? _activeStem;

	public void Init( GameUiScale scale, Action<string> onMenuCommand )
	{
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

	private void Build()
	{
		// Mirror the original _bar PanelContainer's anchors exactly.
		AnchorLeft   = 0.5f; AnchorRight  = 0.5f;
		AnchorTop    = 1f;   AnchorBottom = 1f;
		OffsetLeft   = -_scale.F( 280 );
		OffsetRight  =  _scale.F( 280 );
		OffsetTop    = -_scale.F( IncHudOverlay.BarHeight );
		OffsetBottom = 0;

		var panel = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
		panel.SetAnchorsPreset( LayoutPreset.FullRect );
		AddChild( panel );

		var buttons = new HBoxContainer();
		buttons.Alignment = BoxContainer.AlignmentMode.Center;
		buttons.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		panel.AddChild( buttons );

		buttons.AddChild( CreateGizmoButton( "giz_attract",  "Attract" ) );
		buttons.AddChild( CreateGizmoButton( "giz_staff",    "Staff" ) );
		buttons.AddChild( CreateGizmoButton( "giz_visitors", "Visitors" ) );
		buttons.AddChild( CreateGizmoButton( "giz_finance",  "Finance" ) );
		buttons.AddChild( CreateGizmoButton( "giz_park",     "Park" ) );
		buttons.AddChild( CreateGizmoButton( "giz_maps",     "Maps" ) );

		BuildMenuPopup();
	}

	private TextureButton CreateGizmoButton( string baseName, string tooltip )
	{
		var button = new TextureButton
		{
			CustomMinimumSize = _scale.V( 48, 48 ),
			StretchMode       = TextureButton.StretchModeEnum.KeepAspectCentered,
			TextureNormal     = GameUiTextures.Load( $"{baseName}.fsh" ),
			TextureHover      = GameUiTextures.LoadOptional( $"{baseName}h.fsh" ) ?? GameUiTextures.Load( $"{baseName}.fsh" ),
			TexturePressed    = GameUiTextures.LoadOptional( $"{baseName}hd.fsh" ) ?? GameUiTextures.Load( $"{baseName}.fsh" ),
			TextureDisabled   = GameUiTextures.LoadOptional( $"{baseName}d.fsh" ) ?? GameUiTextures.Load( $"{baseName}.fsh" ),
			IgnoreTextureSize = true,
			Theme             = TooltipTheme,
			TooltipText       = tooltip,
			ToggleMode        = true,
		};
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		button.Pressed += () => ToggleMenu( baseName );
		button.Name = baseName;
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

		_menuAnchor = new BubbleTail( new Color( "578dbb" ) )
		{
			SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
		};
		_menuPopup.AddChild( _menuAnchor );
	}

	private StyleBoxFlat CreateMenuBubbleStylebox()
	{
		return new StyleBoxFlat
		{
			BgColor = new Color( "578dbb" ),
			CornerRadiusTopLeft = _scale.I( 12 ),
			CornerRadiusTopRight = _scale.I( 12 ),
			CornerRadiusBottomLeft = _scale.I( 12 ),
			CornerRadiusBottomRight = _scale.I( 12 ),
			ShadowColor = new Color( 0f, 0f, 0f, 0.18f ),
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

		_menuTitle.Text = menu.Title;
		foreach ( var item in menu.Items )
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
			Text = item.Label,
			Alignment = HorizontalAlignment.Left,
			Flat = true,
			Disabled = string.IsNullOrEmpty( item.CommandId ),
			FocusMode = FocusModeEnum.None,
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		button.AddThemeFontSizeOverride( "font_size", _scale.I( 15 ) );
		button.AddThemeColorOverride( "font_color", new Color( "e6eef5" ) );
		button.AddThemeColorOverride( "font_hover_color", Colors.White );
		button.AddThemeColorOverride( "font_disabled_color", new Color( 1f, 1f, 1f, 0.45f ) );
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
		float x = buttonCenter.X - popupSize.X * 0.5f;
		float y = buttonRect.Position.Y - localOrigin.Y - popupSize.Y - _scale.F( 6 );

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

	private static Theme BuildTooltipTheme()
	{
		var theme = new Theme();
		var panel = new StyleBoxFlat
		{
			BgColor                = new Color( "0ec0bb" ),
			CornerRadiusTopLeft    = 8, CornerRadiusTopRight    = 8,
			CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
			ContentMarginLeft      = 10, ContentMarginRight     = 10,
			ContentMarginTop       = 6,  ContentMarginBottom    = 6,
		};
		theme.SetStylebox( "panel", "TooltipPanel", panel );
		theme.SetColor( "font_color", "TooltipLabel", Colors.White );
		return theme;
	}
}
