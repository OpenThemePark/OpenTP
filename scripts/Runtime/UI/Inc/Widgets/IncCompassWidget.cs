using Godot;

/// <summary>Top-right compass rose with rotate / zoom buttons and the date box below it.</summary>
public sealed partial class IncCompassWidget : Control
{
	private TextureRect _compassDisplay = null!;
	private TextureRect _compassDirectionIndicator = null!;
	private Label _dateLabel = null!;
	private GameUiContext _context = null!;
	private GameUiScale _scale;

	public void Init( GameUiScale scale, GameUiContext context )
	{
		_scale   = scale;
		_context = context;
		MouseFilter = MouseFilterEnum.Ignore;
		Build();
	}

	public override void _Process( double delta )
	{
		if ( _compassDirectionIndicator != null && _context.ParkCamera != null )
			_compassDirectionIndicator.Rotation = -_context.ParkCamera.OrbitYaw;
		if ( _dateLabel != null )
			_dateLabel.Text = _context.Clock.CurrentDateString;
	}

	private void Build()
	{
		AnchorLeft   = 1f; AnchorRight  = 1f;
		AnchorTop    = 0f; AnchorBottom = 0f;
		OffsetLeft   = -_scale.F( 158 );
		OffsetRight  = -_scale.F( 8 );
		OffsetTop    =  _scale.F( 8 );

		BuildCompassRose();
		BuildDateBox();
	}

	private void BuildCompassRose()
	{
		var compassArea = new Control();
		compassArea.SetAnchorsPreset( LayoutPreset.TopWide );
		compassArea.OffsetBottom = _scale.F( 108 );
		AddChild( compassArea );

		_compassDisplay = new TextureRect
		{
			Texture     = GameUiTextures.Load( "compgiz0" ),
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			ExpandMode  = TextureRect.ExpandModeEnum.FitWidthProportional,
		};
		_compassDisplay.SetAnchorsPreset( LayoutPreset.FullRect );
		compassArea.AddChild( _compassDisplay );

		var indicatorSize = _scale.V( 64, 64 );
		_compassDirectionIndicator = new TextureRect
		{
			Texture     = GameUiTextures.Load( "compgizn" ),
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			ExpandMode  = TextureRect.ExpandModeEnum.FitWidthProportional,
		};
		_compassDirectionIndicator.AnchorLeft   = 0.5f; _compassDirectionIndicator.AnchorRight  = 0.5f;
		_compassDirectionIndicator.AnchorTop    = 0.5f; _compassDirectionIndicator.AnchorBottom = 0.5f;
		_compassDirectionIndicator.OffsetLeft   = -indicatorSize.X * 0.5f;
		_compassDirectionIndicator.OffsetTop    = -indicatorSize.Y * 0.5f;
		_compassDirectionIndicator.OffsetRight  = indicatorSize.X * 0.5f;
		_compassDirectionIndicator.OffsetBottom = indicatorSize.Y * 0.5f;
		_compassDirectionIndicator.PivotOffset  = indicatorSize * 0.5f;
		compassArea.AddChild( _compassDirectionIndicator );

		AddCompassButton( compassArea, _scale.F(  0 ), _scale.F(  0 ), "compgiz1", () => _context.ParkCamera?.RotateLeft90() );
		AddCompassButton( compassArea, _scale.F( 50 ), _scale.F(  0 ), "compgiz2", () => _context.ParkCamera?.RotateRight90() );
		AddCompassButton( compassArea, _scale.F(  0 ), _scale.F( 50 ), "compgiz3", () => _context.ParkCamera?.ZoomInStep() );
		AddCompassButton( compassArea, _scale.F( 50 ), _scale.F( 50 ), "compgiz4", () => _context.ParkCamera?.ZoomOutStep() );
	}

	private void AddCompassButton( Control parent, float x, float y, string pressedStem, System.Action action )
	{
		var size = _scale.V( 64, 58 );
		var btn  = new Button
		{
			Flat  = true, Text = "",
			FocusMode = FocusModeEnum.None,
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		btn.AnchorLeft   = 0f; btn.AnchorRight  = 0f;
		btn.AnchorTop    = 0f; btn.AnchorBottom = 0f;
		btn.OffsetLeft   = x;         btn.OffsetTop    = y;
		btn.OffsetRight  = x + size.X; btn.OffsetBottom = y + size.Y;
		btn.PivotOffset  = size * 0.5f;
		btn.Modulate     = new Color( 1f, 1f, 1f, 0f );

		var invisible = new StyleBoxFlat { BgColor = new Color( 1f, 1f, 1f, 0f ), DrawCenter = false };
		btn.AddThemeStyleboxOverride( "normal",   invisible );
		btn.AddThemeStyleboxOverride( "hover",    invisible );
		btn.AddThemeStyleboxOverride( "pressed",  invisible );
		btn.AddThemeStyleboxOverride( "focus",    invisible );
		btn.AddThemeStyleboxOverride( "disabled", invisible );

		btn.ButtonDown  += () => { SetCompassTexture( pressedStem ); UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button ); action(); };
		btn.ButtonUp    += () => SetCompassTexture( "compgiz0" );
		btn.MouseExited += () => { if ( !btn.ButtonPressed ) SetCompassTexture( "compgiz0" ); };
		parent.AddChild( btn );
	}


	private void BuildDateBox()
	{
		var dateArea = new Control();
		dateArea.AnchorLeft   = 0f; dateArea.AnchorRight  = 1f;
		dateArea.AnchorTop    = 0f; dateArea.AnchorBottom = 0f;
		dateArea.OffsetLeft   =  _scale.F( 16 );
		dateArea.OffsetRight  = -_scale.F( 12 );
		dateArea.OffsetTop    =  _scale.F( 146 );
		dateArea.OffsetBottom =  _scale.F( 190 );
		AddChild( dateArea );

		var box = new TextureRect
		{
			Texture     = GameUiTextures.Load( "datebox" ),
			StretchMode = TextureRect.StretchModeEnum.Scale,
		};
		box.SetAnchorsPreset( LayoutPreset.FullRect );
		dateArea.AddChild( box );

		_dateLabel = new Label
		{
			Text = _context.Clock.CurrentDateString,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment   = VerticalAlignment.Top,
			OffsetLeft          = _scale.F( 8 ),
		};
		_dateLabel.SetAnchorsPreset( LayoutPreset.FullRect );
		_dateLabel.AddThemeFontSizeOverride( "font_size", _scale.I( 12 ) );
		_dateLabel.AddThemeColorOverride( "font_color", Colors.White );
		dateArea.AddChild( _dateLabel );
	}

	private void SetCompassTexture( string stem )
		=> _compassDisplay.Texture = GameUiTextures.Load( stem );
}
