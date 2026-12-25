using Godot;

public partial class DebugMenu
{
	private void BuildVisitorsTab()
	{
		var tab = new VBoxContainer { Name = "Visitors" };
		_tabs.AddChild( tab );
		var report = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };

		var row = new HBoxContainer();
		row.AddChild( new Label { Text = "How many" } );
		var count = new SpinBox { Name = "DebugCount", MinValue = 1, MaxValue = 200, Value = 10 };
		row.AddChild( count );
		tab.AddChild( row );

		void Add( string name, string text, System.Func<ParkVisitors, string> action )
		{
			var button = new Button { Name = name, Text = text };
			button.Pressed += () => report.Text = _loader.Visitors is { } visitors
				? action( visitors ) : "No visitors in this level.";
			tab.AddChild( button );
		}

		Add( "DebugSpawnStop", "Visitors at the bus stop",
			visitors => visitors.DebugSpawn( (int)count.Value ) );
		Add( "DebugSpawnView", "Visitors in the middle of the view (already paid)", visitors =>
		{
			var view = GetViewport().GetCamera3D();
			var middle = GetViewport().GetVisibleRect().Size / 2;
			var from = view.ProjectRayOrigin( middle );
			var along = view.ProjectRayNormal( middle );
			var ground = along.Y < -0.01f ? from - along * (from.Y / along.Y) : from;
			return visitors.DebugSpawnAt( _loader.MapTileAt( ground ), (int)count.Value );
		} );
		for ( int kind = 1; kind <= 3; kind++ )
		{
			var vehicle = kind;
			var label = kind switch { 1 => "Bus", 2 => "Helicopter / seaplane", _ => "Monorail / ferry" };
			Add( $"DebugVehicle{kind}", $"{label} with that many aboard",
				visitors => visitors.DebugCall( vehicle, (int)count.Value ) );
		}

		tab.AddChild( report );
	}
}
