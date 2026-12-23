using Godot;

/// <summary>
/// The ticket price of the park, opened from the entrance gate. A working stand-in: the
/// original entrance screen is not reproduced.
/// </summary>
public sealed partial class EntranceDialog : PopupPanel
{
	public static void Open( Node host, ParkFinance finance )
	{
		var dialog = new EntranceDialog { Name = "Entrance" };
		var rows = new VBoxContainer();
		rows.AddThemeConstantOverride( "separation", 8 );
		rows.AddChild( new Label { Text = "Park entrance" } );
		var line = new HBoxContainer();
		line.AddChild( new Label { Text = "Ticket price  $" } );
		var price = new SpinBox
		{
			Name = "Price", MinValue = 0, MaxValue = 999, Step = 1, Value = finance.Account.AdmissionFee,
			CustomMinimumSize = new Vector2( 100, 0 ),
		};
		price.ValueChanged += value => finance.Account.SetAdmissionFee( (int)value );
		line.AddChild( price );
		rows.AddChild( line );
		var close = new Button { Name = "Close", Text = "Close" };
		close.Pressed += dialog.Hide;
		rows.AddChild( close );
		dialog.AddChild( rows );
		dialog.PopupHide += dialog.QueueFree;
		host.AddChild( dialog );
		dialog.PopupCentered( new Vector2I( 260, 0 ) );
	}
}
