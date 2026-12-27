using Godot;
using System.Linq;

public partial class LevelLoader
{
	/// <summary>
	/// Flies the park's "Camera Path" object (Info.IsCameraPath). The native park
	/// opening plays it (005D0400, ids 1798, 2798, 3798, 4798).
	/// </summary>
	public bool PlayArrivalCamera()
	{
		var controller = GetNodeOrNull( "obstacles" )?.GetChildren()
			.Where( item => item.GetMeta( "dbg_is_camera_path", false ).AsBool() )
			.SelectMany( item => item.GetChildren().OfType<GodotRideVM>() )
			.FirstOrDefault();
		if ( controller == null )
		{
			GD.Print( $"[LevelLoader] {CurrentLevel}: no arrival camera path" );
			return false;
		}
		return controller.RequestOpen();
	}

	private const float GateShotSeconds = 8;
	private Camera3D? _gateCamera;

	/// <summary>A scripted camera is showing something.</summary>
	internal bool CinematicPlaying => IsInstanceValid( _clipCamera ) || IsInstanceValid( _gateCamera );

	private GodotRideVM? GateTo( int park, out Node3D? gate )
	{
		gate = GetNodeOrNull( "obstacles" )?.GetChildren().OfType<Node3D>()
			.FirstOrDefault( item => item.GetMeta( "gate_to", 0 ).AsInt32() == park );
		return gate?.GetChildren().OfType<GodotRideVM>().FirstOrDefault();
	}

	/// <summary>A gate the campaign has already shown opening stands open.</summary>
	internal bool ShowGateOpened( int park ) => GateTo( park, out _ )?.ShowOpened() == true;

	/// <summary>
	/// Opens the park's gate to another park and watches it. The gate's clip carries no camera of
	/// its own; this framing is OpenTPI's.
	/// </summary>
	internal bool PlayGate( int park )
	{
		var controller = GateTo( park, out var gate );
		var camera = GetViewport().GetCamera3D();
		if ( controller == null || camera == null || !controller.RequestOpen() )
			return false;

		// Seen from the side the park camera was on.
		var meshes = gate!.FindChildren( "*", nameof(MeshInstance3D), true, false ).OfType<MeshInstance3D>().ToList();
		if ( meshes.Count == 0 )
			return true;
		// Frame the emergence at ground level. The closed mesh is buried and its
		// animated bounds rise past the final pose before settling.
		var box = meshes.Select( mesh => mesh.GlobalTransform * mesh.GetAabb() )
			.Aggregate( ( all, next ) => all.Merge( next ) );
		var centre = box.GetCenter();
		float ground = TryGetTerrainHeightAtWorldXZ( centre.X, centre.Z, out float terrainY )
			? terrainY : gate.GlobalPosition.Y;
		centre.Y = ground + box.Size.Y * 0.65f;
		float size = Mathf.Clamp( box.Size.Length(), 20, 60 );
		var back = camera.GlobalPosition - centre;
		back.Y = 0;
		back = back.LengthSquared() > 1 ? back.Normalized() : Vector3.Back;

		var mode = camera.ProcessMode;
		camera.ProcessMode = ProcessModeEnum.Disabled;
		var layers = GetParent().GetNodeOrNull<Node>( "GameUiRoot" )?.FindChildren( "*", "CanvasLayer", true, false )
			.OfType<CanvasLayer>().Where( layer => layer.Visible ).ToList() ?? new();
		foreach ( var layer in layers )
			layer.Hide();
		_gateCamera = new Camera3D { Name = "ClipCamera", Fov = 55, Near = camera.Near, Far = camera.Far };
		CinematicView.Apply( _gateCamera, GetParent() );
		AddChild( _gateCamera );
		// Leave room for the sign’s overshoot while holding the same viewing angle.
		_gateCamera.LookAtFromPosition( centre + (back + Vector3.Up * 0.5f) * (size * 1.7f), centre );
		_gateCamera.MakeCurrent();
		PlayCinematicStatic();

		var shot = _gateCamera;
		GetTree().CreateTimer( GateShotSeconds, processAlways: false ).Timeout += () =>
		{
			foreach ( var layer in layers )
				if ( IsInstanceValid( layer ) )
					layer.Show();
			if ( IsInstanceValid( camera ) )
			{
				camera.ProcessMode = mode;
				camera.MakeCurrent();
			}
			if ( IsInstanceValid( shot ) )
			{
				shot.QueueFree();
				PlayCinematicStatic();
			}
		};
		return true;
	}

	private static Node3D? FindNodeBySamId( Node root, int tileId )
	{
		foreach ( var child in root.GetChildren() )
		{
			if ( child is Node3D node3D &&
			     node3D.HasMeta( "dbg_sam_id" ) &&
			     TryGetMetadataInt( node3D, "dbg_sam_id", out int samId ) &&
			     samId == tileId )
				return node3D;

			var nested = FindNodeBySamId( child, tileId );
			if ( nested != null )
				return nested;
		}

		return null;
	}

	private static bool TryGetMetadataInt( GodotObject obj, string key, out int value )
	{
		value = 0;
		if ( !obj.HasMeta( key ) )
			return false;

		var meta = obj.GetMeta( key );
		switch ( meta.VariantType )
		{
			case Variant.Type.Int:
				value = (int)(long)meta;
				return true;
			case Variant.Type.Float:
				value = (int)(double)meta;
				return true;
			default:
				return false;
		}
	}
}
