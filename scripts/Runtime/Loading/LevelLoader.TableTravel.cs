using Godot;
using System;
using System.Linq;

public partial class LevelLoader
{
	private const float TableTurnSeconds = 1.8f, FadeSeconds = 0.35f;
	private bool _travelling;

	// Where each park of the miniature faces the intro camera, in degrees of its turn.
	private static float TableHeading( string park ) => park.ToLowerInvariant() switch
	{
		"water" => 120, "arabian" => 240, _ => 0,
	};

	/// <summary>Turns the intro's miniature to a heading, in degrees; false without one.</summary>
	public bool TurnTableTo( float degrees, float seconds )
	{
		var loops = _compactTerrainAnimations.Select( anim => anim.Tabletop ).Where( loop => loop != null ).ToList();
		foreach ( var loop in loops )
		{
			loop!.From = loop.Angle;
			loop.Since = loop.Seconds;
			loop.Duration = Mathf.Max( 0.01f, seconds );
			loop.Heading = Mathf.DegToRad( degrees );
		}
		return loops.Count > 0;
	}

	/// <summary>
	/// From the intro room into a park: the miniature turns it to the front, then a short fade.
	/// Anywhere else the park is entered at once.
	/// </summary>
	internal async void TravelFromTable( string park, Action enter )
	{
		if ( _travelling )
			return;
		if ( !TurnTableTo( TableHeading( park ), TableTurnSeconds ) )
		{
			Callable.From( enter ).CallDeferred();
			return;
		}
		_travelling = true;
		var hidden = GetParent().GetNodeOrNull( "GameUiRoot" )?.FindChildren( "*", "CanvasLayer", true, false )
			.OfType<CanvasLayer>().Where( layer => layer.Visible ).ToList() ?? [];
		foreach ( var layer in hidden )
			layer.Hide();

		var cover = new CanvasLayer { Name = "TravelFade", Layer = 200, ProcessMode = ProcessModeEnum.Always };
		var black = new ColorRect { Color = Colors.Black, Modulate = new Color( 1, 1, 1, 0 ), MouseFilter = Control.MouseFilterEnum.Stop };
		cover.AddChild( black );
		GetParent().AddChild( cover );
		black.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );

		DiveOntoTable( TableTurnSeconds * 0.35f, TableTurnSeconds * 0.65f + FadeSeconds );
		var fade = cover.CreateTween();
		fade.TweenInterval( TableTurnSeconds );
		fade.TweenProperty( black, "modulate:a", 1f, FadeSeconds );
		await ToSignal( fade, Tween.SignalName.Finished );

		foreach ( var layer in hidden )
			if ( IsInstanceValid( layer ) )
				layer.Show();
		EndTableDive();
		enter();
		// The first frames of a park settle behind the black.
		await ToSignal( GetTree(), SceneTree.SignalName.ProcessFrame );
		await ToSignal( GetTree(), SceneTree.SignalName.ProcessFrame );
		var back = cover.CreateTween();
		back.TweenProperty( black, "modulate:a", 0f, FadeSeconds );
		await ToSignal( back, Tween.SignalName.Finished );
		cover.QueueFree();
		_travelling = false;
	}
}
