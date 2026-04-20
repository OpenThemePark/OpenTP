using Godot;
using System;

/// <summary>
/// Bottom-centre gizmo button bar: Attractions, Staff, Visitors, Finance, Park, Maps.
/// Positioned directly like the original _bar PanelContainer — no FullRect wrapper.
/// </summary>
public sealed partial class IncBottomBar : Control
{
	private static readonly Theme TooltipTheme = BuildTooltipTheme();

	private GameUiScale _scale;

	public void Init( GameUiScale scale, Action onAttractPressed )
	{
		_scale = scale;
		Build( onAttractPressed );
	}

	/// <summary>Show or hide the bottom bar (e.g. hidden during first-person camera).</summary>
	public new void SetVisible( bool visible ) => Visible = visible;

	private void Build( Action onAttractPressed )
	{
		// Mirror the original _bar PanelContainer's anchors exactly.
		AnchorLeft   = 0.5f; AnchorRight  = 0.5f;
		AnchorTop    = 1f;   AnchorBottom = 1f;
		OffsetLeft   = -_scale.F( 280 );
		OffsetRight  =  _scale.F( 280 );
		OffsetTop    = -_scale.F( 74 );
		OffsetBottom = -_scale.F( 2 );

		var panel = new CenterContainer();
		panel.SetAnchorsPreset( LayoutPreset.FullRect );
		AddChild( panel );

		var buttons = new HBoxContainer();
		buttons.Alignment = BoxContainer.AlignmentMode.Center;
		buttons.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		panel.AddChild( buttons );

		buttons.AddChild( CreateGizmoButton( "giz_attract",  "Attract",  onAttractPressed ) );
		buttons.AddChild( CreateGizmoButton( "giz_staff",    "Staff",    null ) );
		buttons.AddChild( CreateGizmoButton( "giz_visitors", "Visitors", null ) );
		buttons.AddChild( CreateGizmoButton( "giz_finance",  "Finance",  null ) );
		buttons.AddChild( CreateGizmoButton( "giz_park",     "Park",     null ) );
		buttons.AddChild( CreateGizmoButton( "giz_maps",     "Maps",     null ) );
	}

	private TextureButton CreateGizmoButton( string baseName, string tooltip, Action? onPressed )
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
		};
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		if ( onPressed != null )
			button.Pressed += onPressed;
		return button;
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
