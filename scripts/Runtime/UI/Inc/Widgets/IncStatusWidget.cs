using Godot;

/// <summary>Top-left status area: happiness gauge + money label.</summary>
public sealed partial class IncStatusWidget : Control
{
	private GameUiScale _scale;

	public void Init( GameUiScale scale )
	{
		_scale      = scale;
		MouseFilter = MouseFilterEnum.Ignore;
		Build();
	}

	private void Build()
	{
		AnchorLeft   = 0f; AnchorRight  = 0f;
		AnchorTop    = 0f; AnchorBottom = 0f;
		OffsetLeft   =  _scale.F( 8 );
		OffsetRight  =  _scale.F( 220 );
		OffsetTop    =  _scale.F( 6 );

		var hbox = new HBoxContainer();
		hbox.SetAnchorsPreset( LayoutPreset.FullRect );
		hbox.AddThemeConstantOverride( "separation", _scale.I( 10 ) );
		AddChild( hbox );

		// Happiness gauge — left 64×128 half of the 128×128 sprite sheet.
		Texture2D? gaugeTex = null;
		var fullTex = GameUiTextures.Load( "happyguage" );
		if ( fullTex != null )
			gaugeTex = new AtlasTexture { Atlas = fullTex, Region = new Rect2( 0, 0, 64, 128 ) };

		var gauge = new TextureRect
		{
			Texture           = gaugeTex,
			CustomMinimumSize = _scale.V( 48, 96 ),
			StretchMode       = TextureRect.StretchModeEnum.KeepAspectCentered,
			ExpandMode        = TextureRect.ExpandModeEnum.IgnoreSize,
		};
		hbox.AddChild( gauge );

		var money = new Label
		{
			Text              = "§ 36187",
			SizeFlagsVertical = SizeFlags.ExpandFill,
			VerticalAlignment = VerticalAlignment.Top,
			AutowrapMode      = TextServer.AutowrapMode.Off,
		};
		money.AddThemeFontSizeOverride( "font_size", _scale.I( 46 ) );
		money.AddThemeColorOverride( "font_color",         Colors.White );
		money.AddThemeColorOverride( "font_shadow_color",  new Color( 0, 0, 0, 0.5f ) );
		money.AddThemeConstantOverride( "shadow_offset_x",    -4 );
		money.AddThemeConstantOverride( "shadow_offset_y",     4 );
		money.AddThemeConstantOverride( "shadow_outline_size",  4 );
		hbox.AddChild( money );
	}
}
