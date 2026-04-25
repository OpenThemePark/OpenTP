using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Plays the wIntro camera flyover sequence.
/// Reads Camera.mD2 / Camera.hmp for the lobby landmarks and park extents, loads
/// picture1-6.fsh as fullscreen overlays, then animates the Camera3D along the
/// intro room → door → park flyover path.
/// When present, the Camera.wad RSE VM is triggered via VAR_OBSTACLETRIG / VAR_COMMAND
/// so the script timing stays aligned with the intro flow.
/// When done, frees itself and re-enables ParkCamera input.
/// </summary>
public partial class CameraIntro : Node
{
	private const string CameraWadBase = "levels/wIntro/obstacles/Camera.wad";
	private const string CameraModelPath = $"{CameraWadBase}/camera.MD2";
	private const float  IntroDuration = 22f;
	private const float  PicDuration   = IntroDuration / 6f;

	private Camera3D  _camera   = null!;
	private GodotRideVM? _cameraVm;

	// CanvasLayer overlay
	private CanvasLayer  _canvas  = null!;
	private ColorRect    _bg      = null!;
	private TextureRect  _picRect = null!;

	private readonly List<ImageTexture> _pictures = new();
	private readonly List<Vector3> _pathPoints = new();
	private int _picIndex = 0;
	private double _picTimer = 0;
	private double _elapsed = 0;
	private bool _finished;

	public void Play( Camera3D camera )
	{
		_camera = camera;

		// Parse Camera assets ─────────────────────────────────────────────────
		_pathPoints.Clear();
		_pathPoints.AddRange( ReadCameraPathPoints() );
		if ( _pathPoints.Count < 2 )
			return;
		GD.Print( $"[CameraIntro] Path start={_pathPoints[0]}  end={_pathPoints[^1]}  points={_pathPoints.Count}" );

		// Load pictures ───────────────────────────────────────────────────────
		for ( int i = 1; i <= 6; i++ )
		{
			var path = $"/textures/picture{i}.fsh";
			var tex  = TpiLoader.LoadTexture( path );
			if ( tex != null )
				_pictures.Add( tex );
			else
				GD.PrintErr( $"[CameraIntro] Missing {path}" );
		}
		GD.Print( $"[CameraIntro] Loaded {_pictures.Count}/6 pictures" );

		// Build overlay UI ────────────────────────────────────────────────────
		_canvas = new CanvasLayer { Layer = 10 };
		AddChild( _canvas );

		_bg = new ColorRect
		{
			Color            = new Color( 0, 0, 0, 0 ),
			AnchorsPreset    = (int)Control.LayoutPreset.FullRect,
			MouseFilter      = Control.MouseFilterEnum.Ignore,
		};
		_canvas.AddChild( _bg );

		_picRect = new TextureRect
		{
			AnchorsPreset    = (int)Control.LayoutPreset.FullRect,
			ExpandMode       = TextureRect.ExpandModeEnum.FitWidthProportional,
			StretchMode      = TextureRect.StretchModeEnum.KeepAspectCentered,
			MouseFilter      = Control.MouseFilterEnum.Ignore,
			Modulate         = new Color( 1, 1, 1, 0 ),
		};
		_canvas.AddChild( _picRect );

		// Position / orient camera ────────────────────────────────────────────
		// Disable ParkCamera controls for the duration
		_camera.ProcessMode = ProcessModeEnum.Disabled;

		_camera.Position = _pathPoints[0];
		ApplyCameraPose( 0f );

		TryTriggerCameraScript();

		// Show first picture immediately
		ShowPicture( 0 );
	}

	public override void _Process( double delta )
	{
		if ( _finished )
			return;

		_elapsed += delta;
		float t = Mathf.Clamp( (float)( _elapsed / IntroDuration ), 0f, 1f );
		ApplyCameraPose( t );

		// Allow Skip with Space or Enter
		if ( Input.IsActionJustPressed( "ui_accept" ) )
			OnIntroFinished();

		if ( _cameraVm != null && _cameraVm.GetVar( "VAR_OBSTACLEFLAG", 0 ) != 0 && t >= 0.98f )
			OnIntroFinished();

		if ( _pictures.Count == 0 ) return;

		_picTimer += delta;
		int newIdx = (int)( _picTimer / PicDuration );
		if ( newIdx != _picIndex && newIdx < _pictures.Count )
			ShowPicture( newIdx );
	}

	private void ShowPicture( int index )
	{
		_picIndex    = index;
		_picRect.Texture = _pictures[index];

		// Fade picture in
		var t = CreateTween();
		t.TweenProperty( _picRect, "modulate:a", 1.0f, 0.5f );
		// Also fade out black bg so terrain is visible behind later pictures
		t.Parallel().TweenProperty( _bg, "color:a", 0.0f, 1.0f );
	}

	private void OnIntroFinished()
	{
		// Prevent double-call (skip vs tween end)
		if ( !IsInsideTree() || _finished ) return;
		_finished = true;

		if ( _cameraVm != null && GodotObject.IsInstanceValid( _cameraVm ) )
			_cameraVm.ScriptEvent -= OnCameraScriptEvent;

		// Fade out overlay
		var t = CreateTween();
		t.TweenProperty( _picRect, "modulate:a", 0.0f, 0.5f );
		t.Parallel().TweenProperty( _bg, "color:a", 0.0f, 0.5f );
		t.TweenCallback( Callable.From( () =>
		{
			// Re-enable ParkCamera
			_camera.ProcessMode = ProcessModeEnum.Inherit;
			QueueFree();
		} ) );
	}

	private void TryTriggerCameraScript()
	{
		var loader = GetParent().GetNodeOrNull<LevelLoader>( "LevelLoader" );
		if ( loader == null )
			return;

		var cameraNode = loader.GetNodeOrNull<Node3D>( "obstacles/Camera" );
		if ( cameraNode == null )
			return;

		var hmpAnim = cameraNode.GetNodeOrNull<HmpAnimator>( "Camera_hmp" );
		hmpAnim?.TriggerOpen();

		_cameraVm = cameraNode.GetNodeOrNull<GodotRideVM>( "Camera_rse" );
		if ( _cameraVm == null )
			return;

		_cameraVm.ScriptEvent += OnCameraScriptEvent;
		if ( !_cameraVm.SetVar( "VAR_OBSTACLETRIG", 1 ) )
			_cameraVm.SetVar( 0, 1 );
		_cameraVm.SetVar( "VAR_OBSTACLEFLAG", 0 );
		_cameraVm.SetVar( "VAR_COMMAND", 1 );
	}

	private void OnCameraScriptEvent( int eventType, int param, int value )
	{
		// RSE EVENT is a positioned-sound trigger (RSE_EVENT_Dispatch @ 006ad3c0), not a control signal.
		// eventType 5 = cat_rides primary bank; param = spline node; value = sound asset index.
		// We piggyback on the timing of these cues to advance pictures, since no explicit picture-change
		// opcode exists in the script and the sound cues happen to align with the intended transitions.
		if ( eventType == 5 && param == 1 )
		{
			if ( value is 224 or 242 )
			{
				int nextIndex = Mathf.Clamp( _picIndex + 1, 0, _pictures.Count - 1 );
				if ( nextIndex != _picIndex )
					ShowPicture( nextIndex );
			}
		}
	}

	private void ApplyCameraPose( float t )
	{
		if ( _pathPoints.Count < 2 )
			return;

		float eased = SmootherStep( t ) * ( _pathPoints.Count - 1 );
		int segment = Mathf.Clamp( Mathf.FloorToInt( eased ), 0, _pathPoints.Count - 2 );
		float localT = eased - segment;
		var position = SampleCatmullRom( segment, localT );
		var tangent = SampleCatmullRomDerivative( segment, localT );
		if ( tangent.LengthSquared() < 0.001f )
			tangent = _pathPoints[^1] - _pathPoints[0];

		_camera.Position = position;

		var lookTarget = position + tangent.Normalized() * 90f + Vector3.Down * 10f;
		if ( lookTarget.DistanceSquaredTo( position ) > 0.001f )
			_camera.LookAt( lookTarget, Vector3.Up );
	}

	private Vector3 SampleCatmullRom( int segment, float t )
	{
		var p0 = _pathPoints[Mathf.Max( 0, segment - 1 )];
		var p1 = _pathPoints[segment];
		var p2 = _pathPoints[Mathf.Min( _pathPoints.Count - 1, segment + 1 )];
		var p3 = _pathPoints[Mathf.Min( _pathPoints.Count - 1, segment + 2 )];
		float t2 = t * t;
		float t3 = t2 * t;
		return 0.5f * (
			( 2f * p1 ) +
			( -p0 + p2 ) * t +
			( 2f * p0 - 5f * p1 + 4f * p2 - p3 ) * t2 +
			( -p0 + 3f * p1 - 3f * p2 + p3 ) * t3 );
	}

	private Vector3 SampleCatmullRomDerivative( int segment, float t )
	{
		var p0 = _pathPoints[Mathf.Max( 0, segment - 1 )];
		var p1 = _pathPoints[segment];
		var p2 = _pathPoints[Mathf.Min( _pathPoints.Count - 1, segment + 1 )];
		var p3 = _pathPoints[Mathf.Min( _pathPoints.Count - 1, segment + 2 )];
		float t2 = t * t;
		return 0.5f * (
			( -p0 + p2 ) +
			2f * ( 2f * p0 - 5f * p1 + 4f * p2 - p3 ) * t +
			3f * ( -p0 + 3f * p1 - 3f * p2 + p3 ) * t2 );
	}

	private static float SmootherStep( float t )
	{
		t = Mathf.Clamp( t, 0f, 1f );
		return t * t * t * ( t * ( t * 6f - 15f ) + 10f );
	}

	// ── Camera asset parser ───────────────────────────────────────────────────
	private static Vector3[] ReadCameraPathPoints()
	{
		var fallbackStart = new Vector3( 499.8f, 145.0f, -478.0f );
		var fallbackRoom  = new Vector3( 499.8f, 132.0f, -441.0f );
		var fallbackDoor  = new Vector3( 499.8f, 130.0f, -384.0f );
		var fallbackPark  = new Vector3( 499.8f, 194.0f, -505.0f );
		var fallbackEnd   = new Vector3( 753.8f, 276.5f, -860.6f );

		var fs = (OpenTP.BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem;
		if ( !fs.FileExists( CameraModelPath ) )
		{
			GD.PrintErr( $"[CameraIntro] {CameraModelPath} not found — using fallback path" );
			return new[] { fallbackStart, fallbackRoom, fallbackDoor, fallbackPark, fallbackEnd };
		}

		try
		{
			var model = new OpenTP.ModelFile( new System.IO.MemoryStream( fs.ReadAllBytes( CameraModelPath ) ) );
			var meshNames = OpenTP.ModelTransformComposer.GetMeshNames( model.Meshes );
			var localTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
			var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
			var meshParentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
			var worldTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms( localTransforms, meshParentIndices, inheritParentBasis, meshes: model.Meshes );

			var room = FindMeshPosition( meshNames, worldTransforms, "Room", fallbackRoom );
			var leftDoor = FindMeshPosition( meshNames, worldTransforms, "lobbyleftdoor", fallbackDoor );
			var rightDoor = FindMeshPosition( meshNames, worldTransforms, "lobbyrightdoor", fallbackDoor );
			var doorMid = ( leftDoor + rightDoor ) * 0.5f;

			var desk = FindMeshPosition( meshNames, worldTransforms, "desk", fallbackStart );
			if ( desk.LengthSquared() < 4096f && room.LengthSquared() > 10000f )
				desk += room;

			var parkBounds = ReadCameraBounds( fs, fallbackPark, fallbackEnd );
			var start = desk + new Vector3( 0f, 38f, -25f );
			var roomPivot = room + new Vector3( 0f, 24f, -12f );
			var doorPivot = doorMid + new Vector3( 0f, 20f, 10f );
			var parkPivot = parkBounds.center + new Vector3( 0f, 32f, 0f );
			var end = parkBounds.end;
			return new[] { start, roomPivot, doorPivot, parkPivot, end };
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[CameraIntro] Camera path parse error: {ex.Message}" );
			return new[] { fallbackStart, fallbackRoom, fallbackDoor, fallbackPark, fallbackEnd };
		}
	}

	private static (Vector3 center, Vector3 end) ReadCameraBounds(
		OpenTP.BaseFileSystem fs,
		Vector3 fallbackCenter,
		Vector3 fallbackEnd )
	{
		var hmpPath = $"{CameraWadBase}/Camera.hmp";
		if ( !fs.FileExists( hmpPath ) )
			return (fallbackCenter, fallbackEnd);

		try
		{
			var hmp = new OpenTP.HmpFile( new System.IO.MemoryStream( fs.ReadAllBytes( hmpPath ) ) );
			var center = ToGodot( new System.Numerics.Vector3(
				( hmp.BoundsMin.X + hmp.BoundsMax.X ) * 0.5f,
				( hmp.BoundsMin.Y + hmp.BoundsMax.Y ) * 0.5f,
				( hmp.BoundsMin.Z + hmp.BoundsMax.Z ) * 0.5f ) );
			var end = ToGodot( new System.Numerics.Vector3( hmp.BoundsMax.X, hmp.BoundsMax.Y, hmp.BoundsMax.Z ) );
			return (center, end);
		}
		catch
		{
			return (fallbackCenter, fallbackEnd);
		}
	}

	private static Vector3 FindMeshPosition(
		IReadOnlyList<string> meshNames,
		IReadOnlyList<System.Numerics.Matrix4x4> worldTransforms,
		string meshName,
		Vector3 fallback )
	{
		for ( int i = 0; i < meshNames.Count && i < worldTransforms.Count; i++ )
		{
			if ( !meshNames[i].Equals( meshName, System.StringComparison.OrdinalIgnoreCase ) )
				continue;

			return ToGodot( new System.Numerics.Vector3(
				worldTransforms[i].M41,
				worldTransforms[i].M42,
				worldTransforms[i].M43 ) );
		}

		return fallback;
	}

	private static Vector3 ToGodot( System.Numerics.Vector3 value )
		=> new( value.X, value.Y, -value.Z );
}
