using Godot;
using OpenTP.Simulation.Finance;

/// <summary>Park balance and date above the play area.</summary>
public sealed partial class IncStatusWidget : Control
{
	private GameUiScale _scale;
	private GameUiContext _context = null!;
	private Bf4Label _money = null!, _date = null!;
	private GameLanguage _fontLanguage;
	private int? _shownBalance;

	public void Init( GameUiScale scale, GameUiContext context )
	{
		_scale      = scale;
		_context    = context;
		MouseFilter = MouseFilterEnum.Ignore;
		Build();
		RefreshBalance();
		RefreshDate();
	}

	private void Build()
	{
		Position = _scale.V( 17, 10 );
		Size = _scale.V( 126, 46 );
		var plate = new Panel { MouseFilter = MouseFilterEnum.Ignore, Position = _scale.V( -8, -3 ), Size = _scale.V( 142, 52 ) };
		var style = new StyleBoxFlat { BgColor = IncHudOverlay.BarColour };
		style.SetCornerRadiusAll( _scale.I( 9 ) );
		plate.AddThemeStyleboxOverride( "panel", style );
		AddChild( plate );

		var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
		column.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		AddChild( column );

		_money = new Bf4Label
		{
			Name         = "Money",
			PixelScale   = _scale.F( 0.42f ),
			ShadowColour = new Color( 0, 0, 0, MoneyDisplayCore.ShadowAlpha / 255f ),
			ShadowOffset = new Vector2( -3, 3 ),
			MouseFilter  = MouseFilterEnum.Ignore,
		};
		// Colour and (1,1) shadow of UI_RefreshDate (0054b410); the shadow colour is not read.
		_date = new Bf4Label
		{
			Name         = "Date",
			PixelScale   = _scale.F( 0.58f ),
			ShadowColour = new Color( 0, 0, 0, MoneyDisplayCore.ShadowAlpha / 255f ),
			ShadowOffset = new Vector2( 2, 2 ),
			MouseFilter  = MouseFilterEnum.Ignore,
		};
		_fontLanguage = GameOptions.Language;
		SetFonts();
		column.AddChild( _money );
		column.AddChild( _date );
	}

	private void SetFonts()
	{
		_money.SetFont( "CASHBIG", _fontLanguage );
		_date.SetFont( "DATEBIG", _fontLanguage );
	}

	public override void _Process( double delta )
	{
		if ( _fontLanguage != GameOptions.Language )
		{
			_fontLanguage = GameOptions.Language;
			SetFonts();
			_shownBalance = null;
		}
		RefreshBalance();
		RefreshDate();
	}

	/// <summary>UI_RefreshBalanceLabel (0054af60): text and colour follow the account.</summary>
	private void RefreshBalance()
	{
		int? balance = _context.Loader.Finance?.Balance;
		if ( balance == _shownBalance )
			return;
		_shownBalance = balance;
		_money.Visible = balance != null;
		if ( balance is not { } value )
			return;

		uint colour = MoneyDisplayCore.Colour( value );
		_money.SetText( MoneyDisplayCore.Format( value ), new Color( colour << 8 | 0xff ) );
	}

	private void RefreshDate() => _date.SetText( _context.Clock.CurrentDateString, new Color( "e6e6ff" ) );
}
