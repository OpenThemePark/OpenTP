using System.Linq;
using Godot;

/// <summary>
/// Opening, capacity and duration of one ride. A working stand-in: the original ride screen
/// is not reproduced. Capacity and duration stay inside the ride's UsageInfo limits, as
/// Game.exe keeps them (005dfb10, 005dfa00).
/// </summary>
public sealed partial class RideDialog : PopupPanel
{
	private LevelLoader _level = null!;
	private Node3D _ride = null!;
	private Button _open = null!;
	private Label _state = null!;

	/// <summary>The settings of a placed ride, or null for any other object.</summary>
	internal static TpiObjectInfo? Settings( LevelLoader level, Node3D root )
		=> level.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata is { } info &&
		   info.Category.Equals( "rides", System.StringComparison.OrdinalIgnoreCase ) &&
		   root.GetChildren().OfType<GodotRideVM>().Any()
			? info : null;

	/// <summary>Closes an open ride and opens a closed one; a broken or condemned ride keeps its state.</summary>
	internal static void Toggle( LevelLoader level, Node3D root, RideStatus status )
	{
		if ( status is RideStatus.Open or RideStatus.Closed )
			level.SetRideStatus( root, status == RideStatus.Open ? RideStatus.Closed : RideStatus.Open );
	}

	public static void Open( Node host, LevelLoader level, Node3D root )
	{
		if ( Settings( level, root ) is not { } info )
			return;
		var vm = root.GetChildren().OfType<GodotRideVM>().First();
		var dialog = new RideDialog { Name = "Ride", _level = level, _ride = root };
		var rows = new VBoxContainer();
		rows.AddThemeConstantOverride( "separation", 8 );
		rows.AddChild( new Label { Text = info.Name } );

		dialog._open = new Button { Name = "Open" };
		dialog._open.Pressed += () => Toggle( level, root, level.GetRideStatus( root ) );
		rows.AddChild( dialog._open );
		rows.AddChild( Setting( vm, "Capacity", "VAR_CAPACITY", info.Usage.MinCapacity, info.Usage.MaxCapacity ) );
		rows.AddChild( Setting( vm, "Duration", "VAR_DURATION", info.Usage.MinDuration, info.Usage.MaxDuration ) );

		dialog._state = new Label { Name = "State" };
		rows.AddChild( dialog._state );
		var close = new Button { Name = "Done", Text = "Done" };
		close.Pressed += dialog.Hide;
		rows.AddChild( close );
		dialog.AddChild( rows );
		dialog.PopupHide += dialog.QueueFree;
		host.AddChild( dialog );
		dialog.Refresh();
		dialog.PopupCentered( new Vector2I( 320, 0 ) );
	}

	private static Control Setting( GodotRideVM vm, string label, string variable, int minimum, int maximum )
	{
		var line = new HBoxContainer();
		line.AddChild( new Label { Text = label, CustomMinimumSize = new Vector2( 100, 0 ) } );
		var box = new SpinBox
		{
			Name = label, MinValue = minimum, MaxValue = System.Math.Max( minimum, maximum ), Step = 1,
			Value = vm.GetVarByName( variable ), CustomMinimumSize = new Vector2( 100, 0 ),
		};
		box.ValueChanged += value => vm.SetVar( variable, (int)value );
		line.AddChild( box );
		return line;
	}

	public override void _Process( double delta ) => Refresh();

	private void Refresh()
	{
		if ( !IsInstanceValid( _ride ) )
		{
			Hide();
			return;
		}

		var status = _level.GetRideStatus( _ride );
		_open.Text = status == RideStatus.Open ? "Close the ride" : "Open the ride";
		_open.Disabled = status is not (RideStatus.Open or RideStatus.Closed);
		_state.Text = _level.Visitors?.RideAt( _ride ) is { } ride
			? $"{status}. Queue {ride.Queue.People.Count}/{ride.Queue.Length}, excitement {ride.Excitement}, " +
			  $"condition {(int)ride.Condition}"
			: $"{status}. No queue reaches a path";
	}
}
