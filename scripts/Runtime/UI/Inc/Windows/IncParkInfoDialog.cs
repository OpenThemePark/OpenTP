using Godot;
using System.Collections.Generic;

/// <summary>
/// Park Statistics (UITEXT 422-426) and Park Gates (427-428, 597-600): the ticket price and the
/// entrance gate, which decide whether visitors come in.
/// </summary>
internal sealed partial class IncParkInfoDialog : IncParkWindow
{
	private bool _gates;

	public void Open( bool gates )
	{
		_gates = gates;
		Open();
	}

	protected override Vector2 WindowSize => new( 1000, _gates ? 620 : 700 );

	protected override string Caption => S( _gates ? 427 : 422 );

	protected override string Explanation => _gates
		? T( "Set the price of a ticket. Visitors only come in while the park is open.",
			"Fixez le prix du billet. Les visiteurs n'entrent que si le parc est ouvert." )
		: T( "Figures marked n/a are not recorded yet.", "Les chiffres marqués n/a ne sont pas encore comptabilisés." );

	protected override void Fill( VBoxContainer content )
	{
		if ( _gates )
			Gates( content );
		else
			Statistics( content );
	}

	private void Statistics( VBoxContainer content )
	{
		var grid = Figures( Screen( content ) );
		Figure( grid, S( 423 ), () => Level.Visitors is { } visitors ? $"{visitors.All.Count}" : NotAvailable, 30 );
		Figure( grid, S( 424 ), () => NotAvailable, 30 );
		Figure( grid, S( 425 ), () => Level.Visitors is { } visitors ? $"{visitors.Score}" : NotAvailable, 30 );
		Figure( grid, S( 426 ), () => NotAvailable, 30 );
		Figure( grid, S( 387 ), () => Money( Level.Finance!.Balance ), 30 );
		Figure( grid, S( 388 ), () => NotAvailable, 30 );
		Figure( grid, S( 389 ), () => NotAvailable, 30 );
	}

	private void Gates( VBoxContainer content )
	{
		var account = Level.Finance!.Account;
		var screen = Screen( content );
		var line = Row( 20 );
		line.Alignment = BoxContainer.AlignmentMode.Center;
		screen.AddChild( line );
		line.AddChild( Text( $"{S( 189 )}  $", 34, Yellow ) );
		var price = new SpinBox { Name = "Price", MinValue = 0, MaxValue = 999, Step = 1, Value = account.AdmissionFee,
			CustomMinimumSize = new Vector2( 180, 60 ) };
		price.GetLineEdit().AddThemeFontSizeOverride( "font_size", 34 );
		line.AddChild( price );
		var slider = new HSlider { Name = "PriceSlider", MinValue = 0, MaxValue = 200, Step = 1, Value = account.AdmissionFee,
			CustomMinimumSize = new Vector2( 0, 50 ), FocusMode = FocusModeEnum.None };
		screen.AddChild( slider );
		price.ValueChanged += value =>
		{
			account.SetAdmissionFee( (int)value );
			slider.SetValueNoSignal( value );
		};
		slider.ValueChanged += value => price.Value = value;

		var state = Wrapped( "", 30, Colors.White );
		screen.AddChild( state );
		var toggle = Push( "OpenPark", "", () =>
		{
			if ( Level.EntranceGate is { GateBusy: false } gate )
				gate.SetGateOpen( !gate.GateOpen );
		} );
		toggle.CustomMinimumSize = new Vector2( 360, 70 );
		toggle.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		toggle.Icon = IncWindowSkin.Picture( Level, "b_door.MD2" );
		toggle.ExpandIcon = true;
		screen.AddChild( toggle );
		Live( () =>
		{
			var gate = Level.EntranceGate;
			toggle.Disabled = gate == null || gate.GateBusy;
			toggle.Text = S( gate?.GateOpen == true ? 600 : 599 );
			state.Text = gate == null ? NotAvailable
				: gate.GateBusy ? "…" : gate.GateOpen ? T( "The park is open.", "Le parc est ouvert." ) : S( 979 );
		} );
	}
}
