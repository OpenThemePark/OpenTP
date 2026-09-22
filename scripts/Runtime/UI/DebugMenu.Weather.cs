using Godot;

public partial class DebugMenu
{
	private DebugLightningSimulator _lightningSimulator = null!;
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

		var trigger = new Button { Text = "Trigger lightning near camera" };
		trigger.Pressed += TriggerDebugLightning;
		tab.AddChild( trigger );

		_weatherDebugStatus = new Label { Text = "Ready" };
		_weatherDebugStatus.AddThemeColorOverride( "font_color", new Color( 0.85f, 0.9f, 1.0f ) );
		tab.AddChild( _weatherDebugStatus );
	}

	private void TriggerDebugLightning()
	{
		_lightningSimulator.TriggerNearCamera( _camera );
		if ( _weatherDebugStatus != null )
			_weatherDebugStatus.Text = "Lightning queued at the camera target.";
	}
}
