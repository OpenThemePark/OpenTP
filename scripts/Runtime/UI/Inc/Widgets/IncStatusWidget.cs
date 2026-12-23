using Godot;
using OpenTP.Simulation.Finance;

/// <summary>Top-left status area: happiness gauge + money label.</summary>
public sealed partial class IncStatusWidget : Control
{
	private GameUiScale _scale;
	private LevelLoader _loader = null!;
	private Bf4Label _money = null!;
	private GameLanguage _fontLanguage;
	private int? _shownBalance;

	public void Init( GameUiScale scale, LevelLoader loader )
	{
		_scale      = scale;
		_loader     = loader;
		MouseFilter = MouseFilterEnum.Ignore;
		Build();
		RefreshBalance();
	}

	private void Build()
	{
		AnchorLeft   = 0f; AnchorRight  = 0f;
		AnchorTop    = 0f; AnchorBottom = 0f;
		OffsetLeft   =  _scale.F( 8 );
		OffsetRight  =  _scale.F( 220 );
		OffsetTop    =  _scale.F( 6 );

		var hbox = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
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

		// Same art scale as the gauge. The native size variant per resolution is not proven,
		// nor is the shadow displacement; its colour and alpha are those of 0054af60.
		_money = new Bf4Label
		{
			Name              = "Money",
			PixelScale        = _scale.F( 0.75f ),
			ShadowColour      = new Color( 0, 0, 0, MoneyDisplayCore.ShadowAlpha / 255f ),
			ShadowOffset      = new Vector2( -4, 4 ),
			SizeFlagsVertical = SizeFlags.ExpandFill,
			MouseFilter       = MouseFilterEnum.Ignore,
		};
		_fontLanguage = GameOptions.Language;
		_money.SetFont( "CASHBIG", _fontLanguage );
		hbox.AddChild( _money );
	}

	public override void _Process( double delta ) => RefreshBalance();

	/// <summary>UI_RefreshBalanceLabel (0054af60): text and colour follow the account.</summary>
	private void RefreshBalance()
	{
		if ( _fontLanguage != GameOptions.Language )
		{
			_fontLanguage = GameOptions.Language;
			_money.SetFont( "CASHBIG", _fontLanguage );
		}

		int? balance = _loader.Finance?.Balance;
		if ( balance == _shownBalance )
			return;
		_shownBalance = balance;
		_money.Visible = balance != null;
		if ( balance is not { } value )
			return;

		uint colour = MoneyDisplayCore.Colour( value );
		_money.SetText( MoneyDisplayCore.Format( value ), new Color( colour << 8 | 0xff ) );
	}
}
