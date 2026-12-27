using Godot;

// The camera's share of the way into a park: it closes on the park turned towards it and
// looks down on it, under the fade. Not traced in Game.exe: added to match the lobby's dive.
public partial class LevelLoader
{
	// Where the facing park sits on screen in the intro's last view, and the height of its
	// ground on the table.
	private static readonly Vector2 DiveAim = new( 0.5f, 0.74f );
	private const float TableGround = 85f, DiveTiltDegrees = 14f, DiveDistance = 0.77f;

	private void DiveOntoTable( float delay, float seconds )
	{
		if ( GetViewport().GetCamera3D() is not { } camera )
			return;
		var start = camera.GlobalTransform;
		var aim = GetViewport().GetVisibleRect().Size * DiveAim;
		var ray = camera.ProjectRayNormal( aim );
		if ( ray.Y > -0.05f )
			return;
		float depth = (start.Origin.Y - TableGround) / -ray.Y;
		var target = start.Origin + ray * depth;
		var ahead = start.Origin - start.Basis.Z * depth;
		var away = start.Origin - target;
		// The intro holds its last pose every frame unless told the camera is taken.
		camera.SetMeta( "diving", true );
		var tween = camera.CreateTween();
		tween.SetPauseMode( Tween.TweenPauseMode.Process );
		tween.TweenInterval( delay );
		tween.TweenMethod( Callable.From<float>( t =>
		{
			// Pitching the offset up about the camera's right axis looks further down.
			var offset = away.Rotated( start.Basis.X.Normalized(), -Mathf.DegToRad( DiveTiltDegrees ) * t ) *
				Mathf.Lerp( 1f, DiveDistance, t );
			camera.GlobalPosition = target + offset;
			camera.LookAt( ahead.Lerp( target, t ), Vector3.Up );
		} ), 0f, 1f, seconds ).SetTrans( Tween.TransitionType.Sine ).SetEase( Tween.EaseType.InOut );
	}

	private void EndTableDive()
		=> GetViewport().GetCamera3D()?.RemoveMeta( "diving" );
}
