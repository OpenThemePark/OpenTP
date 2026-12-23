using Godot;

public partial class DebugMenu
{
	private Label? _weatherDebugStatus;

	private void BuildWeatherTab()
	{
		var tab = new VBoxContainer { Name = "Weather" };
		_tabs.AddChild( tab );

		var title = new Label { Text = "Weather effects" };
		title.AddThemeColorOverride( "font_color", new Color( 0.55f, 0.85f, 1.0f ) );
		tab.AddChild( title );
		tab.AddChild( new Label
		{
			Text = "Sets the weather of the current park. Nothing in the game changes it on its own yet.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		} );

		var controls = new GridContainer { Columns = 2 };
		foreach ( var (label, kind) in new[] { ("Rain", ParkWeather.Kind.Rain), ("Storm + lightning", ParkWeather.Kind.Storm),
			("Snow", ParkWeather.Kind.Snow), ("Clear weather", ParkWeather.Kind.Clear) } )
		{
			var button = new Button { Name = "Weather" + kind, Text = label };
			var value = kind;
			button.Pressed += () => SetDebugWeather( value );
			controls.AddChild( button );
		}
		tab.AddChild( controls );

		var trigger = new Button { Text = "Trigger lightning near camera" };
		trigger.Pressed += TriggerDebugLightning;
		tab.AddChild( trigger );

		_weatherDebugStatus = new Label { Text = "Ready" };
		_weatherDebugStatus.AddThemeColorOverride( "font_color", new Color( 0.85f, 0.9f, 1.0f ) );
		tab.AddChild( _weatherDebugStatus );
	}

	private void SetDebugWeather( ParkWeather.Kind kind )
	{
		_loader.SetWeather( kind, _camera );
		if ( _weatherDebugStatus != null )
			_weatherDebugStatus.Text = $"Weather: {kind}";
	}

	private void TriggerDebugLightning()
	{
		if ( _loader.CurrentLevel is "lobby" or "menu" )
			return;
		_loader.Weather.Strike( _camera );
		if ( _weatherDebugStatus != null )
			_weatherDebugStatus.Text = "Lightning struck ahead of the camera.";
	}
}
