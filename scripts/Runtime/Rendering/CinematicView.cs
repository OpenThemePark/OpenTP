using Godot;

// Camera-local override. ParkCamera is paused during a clip, so its
// current-camera transition cannot be relied on to reset global fog.
internal sealed class CinematicView
{
	private readonly Camera3D _camera;
	private readonly Godot.Environment? _environment;
	private readonly float _near, _far;
	private readonly uint _layers;

	private CinematicView( Camera3D camera )
	{
		_camera = camera;
		_environment = camera.Environment;
		_near = camera.Near;
		_far = camera.Far;
		_layers = camera.CullMask;
	}

	public static CinematicView Apply( Camera3D camera, Node scene, bool fogEnabled = true )
	{
		var previous = new CinematicView( camera );
		var ground = scene.GetNodeOrNull<CamcorderCamera>( "CamcorderCamera" );
		if ( ground != null )
		{
			camera.Near = ground.Near;
			camera.Far = ground.Far;
			camera.CullMask = ground.CullMask;
		}
		var environment = ground?.Environment ?? scene.GetNodeOrNull<WorldEnvironment>( "WorldEnvironment" )?.Environment;
		if ( environment?.Duplicate() is Godot.Environment local )
		{
			local.FogEnabled = fogEnabled;
			if ( !fogEnabled ) local.VolumetricFogEnabled = false;
			camera.Environment = local;
		}
		return previous;
	}

	public void Restore()
	{
		if ( !GodotObject.IsInstanceValid( _camera ) ) return;
		_camera.Environment = _environment;
		_camera.Near = _near;
		_camera.Far = _far;
		_camera.CullMask = _layers;
	}
}
