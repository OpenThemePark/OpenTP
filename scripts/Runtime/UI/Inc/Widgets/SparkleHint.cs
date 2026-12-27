using Godot;
using System;

/// <summary>Twinkling stars along the edge of the button to press next, as the original marks it.</summary>
public partial class SparkleHint : Control
{
	private const int Stars = 18;
	private double _time;

	/// <summary>Puts the stars on a button, or takes them off.</summary>
	public static void Set( Control on, bool shown )
	{
		var hint = on.GetNodeOrNull<SparkleHint>( "sparkle" );
		if ( shown && hint == null )
		{
			hint = new SparkleHint { Name = "sparkle", MouseFilter = MouseFilterEnum.Ignore, ProcessMode = ProcessModeEnum.Always };
			on.AddChild( hint );
			hint.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		}
		else if ( !shown && hint != null )
		{
			on.RemoveChild( hint );
			hint.QueueFree();
		}
	}

	public override void _Process( double delta )
	{
		_time += delta;
		QueueRedraw();
	}

	public override void _Draw()
	{
		float around = 2 * (Size.X + Size.Y);
		for ( int i = 0; i < Stars; i++ )
		{
			// Each star sits at its own place on the edge and fades in and out out of step.
			float at = around * ((i * 0.618034f) % 1f);
			var point = at < Size.X ? new Vector2( at, 0 )
				: at < Size.X + Size.Y ? new Vector2( Size.X, at - Size.X )
				: at < 2 * Size.X + Size.Y ? new Vector2( 2 * Size.X + Size.Y - at, Size.Y )
				: new Vector2( 0, around - at );
			float glow = (float)Math.Max( 0, Math.Sin( _time * 4 + i * 1.7 ) );
			if ( glow <= 0.05f ) continue;
			float reach = 3 + 7 * glow;
			var colour = new Color( 0.93f, 0.98f, 1f, glow );
			DrawLine( point - new Vector2( reach, 0 ), point + new Vector2( reach, 0 ), colour, 2 );
			DrawLine( point - new Vector2( 0, reach ), point + new Vector2( 0, reach ), colour, 2 );
			DrawCircle( point, 1.5f + glow, colour );
		}
	}
}
