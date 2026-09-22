using Godot;

public partial class DebugMenu
{
	private DebugLightningSimulator _lightningSimulator = null!;
	private DebugPrecipitationSimulator _precipitationSimulator = null!;
	private Label? _weatherDebugStatus;

	private void BuildWeatherTab()
	{
		var tab = new VBoxContainer { Name = "Weather" };
		_tabs.AddChild( tab );

		var title = new Label { Text = "Lightning renderer simulation" };
		title.AddThemeColorOverride( "font_color", new Color( 0.55f, 0.85f, 1.0f ) );
		tab.AddChild( title );
		tab.AddChild( new Label
		{
			Text = "Uses the isolated Game.exe lightning queue, visual RNG, branch generator and ribbon path. This does not change gameplay weather.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		} );

		var controls = new GridContainer { Columns = 2 };
		var rain = new Button { Text = "Rain" };
		rain.Pressed += () => SetDebugPrecipitation( DebugPrecipitationSimulator.Mode.Rain, "Rain enabled." );
		controls.AddChild( rain );
		var storm = new Button { Text = "Storm + lightning" };
		storm.Pressed += TriggerDebugStorm;
		controls.AddChild( storm );
		var snow = new Button { Text = "Snow" };
		snow.Pressed += () => SetDebugPrecipitation( DebugPrecipitationSimulator.Mode.Snow, "Snow enabled." );
		controls.AddChild( snow );
		var clear = new Button { Text = "Clear weather" };
		clear.Pressed += () => SetDebugPrecipitation( DebugPrecipitationSimulator.Mode.None, "Precipitation disabled." );
		controls.AddChild( clear );
		tab.AddChild( controls );

		var trigger = new Button { Text = "Trigger lightning near camera" };
		trigger.Pressed += TriggerDebugLightning;
		tab.AddChild( trigger );

		_weatherDebugStatus = new Label { Text = "Ready" };
		_weatherDebugStatus.AddThemeColorOverride( "font_color", new Color( 0.85f, 0.9f, 1.0f ) );
		tab.AddChild( _weatherDebugStatus );
	}

	private void TriggerDebugStorm()
	{
		SetDebugPrecipitation( DebugPrecipitationSimulator.Mode.Rain, "Storm enabled; lightning queued." );
		_lightningSimulator.TriggerNearCamera( _camera );
	}

	private void SetDebugPrecipitation( DebugPrecipitationSimulator.Mode mode, string status )
	{
		_precipitationSimulator.SetMode( mode, _camera );
		if ( _weatherDebugStatus != null )
			_weatherDebugStatus.Text = status;
	}

	private void TriggerDebugLightning()
	{
		_lightningSimulator.TriggerNearCamera( _camera );
		if ( _weatherDebugStatus != null )
			_weatherDebugStatus.Text = "Lightning queued at the camera target.";
	}
}
