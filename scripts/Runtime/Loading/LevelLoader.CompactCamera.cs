using Godot;
using System.Collections.Generic;
using System.Linq;
using Model = OpenTP.ModelFile;

public partial class LevelLoader
{
	// Position is in model coordinates, relative to Parent.
	private sealed record CompactCameraPath( System.Func<float, System.Numerics.Vector3> Position, int Samples,
		Model.CompactTransformTrack Rotation )
	{
		private Transform3D Parent { get; init; } = Transform3D.Identity;

		public static CompactCameraPath? Find( IReadOnlyList<Model.HierarchyNodeInfo> hierarchy, Model.CompactAnimationData clip,
			IReadOnlyDictionary<int, (Model.PathSpline Route, System.Numerics.Matrix4x4 Frame)> routes,
			System.Numerics.Matrix4x4[] meshTransforms )
		{
			if ( clip.TransformPlayback == null ) return null;
			CompactCameraPath? result = null;
			foreach ( var p in clip.PositionTracks )
			{
				if ( !p.Cubic || p.NodeIndex >= hierarchy.Count || hierarchy[p.NodeIndex].IsRenderable ||
					p.Times.Length < 3 || p.Times[0] != 0 ) continue;
				foreach ( var r in clip.TransformPlayback.Tracks )
				{
					if ( (r.SourceTargetMeshIndex & 0xffff) != p.NodeIndex || r.RotationKeyframes.Length != p.Times.Length ||
						r.RotationKeyframes.Where( (k,i) => k.TimeMs != p.Times[i] ).Any() ) continue;
					// Some paths hold a pose for several ticks. The position and rotation
					// timestamps still match. Ignore ordinary helper joints with fewer keys.
					if ( result != null && result.Samples > p.Times.Length ) continue;
					if ( result != null && result.Samples == p.Times.Length ) return null;
					result = new( p.Sample, p.Times.Length, r ) { Parent = ParentFrame( hierarchy, p.NodeIndex, meshTransforms ) };
				}
			}
			if ( result != null ) return result;

			// The park arrival flights move an invisible node along a spline instead.
			foreach ( var track in clip.PathTracks )
			{
				if ( !routes.TryGetValue( track.NodeIndex, out var route ) ) continue;
				var rotation = clip.TransformPlayback.Tracks.FirstOrDefault( r => (r.SourceTargetMeshIndex & 0xffff) == track.NodeIndex );
				if ( rotation == null ) continue;
				float last = track.Start + track.Percent.Length - 1;
				return new( tick =>
				{
					var point = route.Route.Sample( track.Sample( System.Math.Clamp( tick, track.Start, last ) ) ?? 0f );
					return System.Numerics.Vector3.Transform( new System.Numerics.Vector3( point.X, point.Y, point.Z ), route.Frame );
				}, track.Percent.Length, rotation );
			}
			return result;
		}

		// The water swamp camera hangs under a mesh turned -90 degrees about X.
		private static Transform3D ParentFrame( IReadOnlyList<Model.HierarchyNodeInfo> hierarchy, int node,
			System.Numerics.Matrix4x4[] meshTransforms )
		{
			for ( int parent = hierarchy[node].ParentIndex; parent >= 0; parent = hierarchy[parent].ParentIndex )
			{
				int mesh = hierarchy[parent].VisibleMeshIndex;
				if ( (uint)mesh >= meshTransforms.Length ) continue;
				var m = meshTransforms[mesh];
				// Model to Godot space mirrors Z on both sides.
				return new Transform3D(
					new Vector3( m.M11, m.M12, -m.M13 ), new Vector3( m.M21, m.M22, -m.M23 ),
					new Vector3( -m.M31, -m.M32, m.M33 ), new Vector3( m.M41, m.M42, -m.M43 ) );
			}
			return Transform3D.Identity;
		}

		public Transform3D Sample( float tick )
		{
			var p = Position( tick );
			var q = SampleRotationTrack( Rotation, tick )!.Value;
			return Parent * new Transform3D( new Basis( new Quaternion( -q.X, -q.Y, q.Z, q.W ).Normalized() ),
				new Vector3( p.X, p.Y, -p.Z ) );
		}
	}

	private CompactTerrainAnimationState? _cameraClip;
	private Camera3D? _clipCamera;
	private GodotRideVM? _clipController;
	private bool HoldObstacleCamera => GodotObject.IsInstanceValid( _clipController ) && _clipController!.HoldingObstacleCamera;
	private Camera3D? _parkCamera;
	private ProcessModeEnum _parkMode;
	private readonly List<CanvasLayer> _clipLayers = new();

	internal void FinishObstacleClips( IReadOnlyList<Node> clips )
	{
		foreach ( var state in _compactTerrainAnimations )
		{
			if ( !clips.Contains( state.MetadataNode ) ) continue;
			if ( state == _cameraClip && !HoldObstacleCamera ) EndClipCamera();
			if ( !state.IsPlaying ) continue;
			state.IsPlaying = false;
			state.HasCompleted = true;
			SeekAnimationInternal( state, 1f );
		}
	}

	// The park HUD (including its first-person overlay) is hidden during clips.
	private IncCameraStaticOverlay? _cinematicStatic;
	internal bool WaitingForObstacleExit(GodotRideVM vm)
		=> _clipController == vm && _cameraClip is { IsPlaying: false };

	internal void ReturnFromObstacle(GodotRideVM vm)
	{
		if (_clipController != vm) return;
		EndClipCamera();
		PlayCinematicStatic();
	}

	private void PlayCinematicStatic()
	{
		if ( CurrentLevel.Equals( "wIntro", System.StringComparison.OrdinalIgnoreCase ) ) return;
		if ( !GodotObject.IsInstanceValid( _cinematicStatic ) )
		{
			var layer = new CanvasLayer { Name = "CinematicTransition", Layer = 110 };
			AddChild( layer );
			_cinematicStatic = new IncCameraStaticOverlay { Name = "Static" };
			layer.AddChild( _cinematicStatic );
		}
		_cinematicStatic!.Play();
	}

	private void StartClipCamera( CompactTerrainAnimationState anim )
	{
		// In wIntro the camera is CameraIntro's: it follows cameram.MD2 and then stays
		// on the tabletop, so a clip the room script starts later must not take over.
		if ( anim.CameraPath == null || CurrentLevel.Equals( "wIntro", System.StringComparison.OrdinalIgnoreCase ) ) return;
		if ( _cameraClip?.Instance == anim.Instance && GodotObject.IsInstanceValid( _clipCamera ) && _clipCamera!.Current )
		{
			_cameraClip = anim;
			UpdateClipCamera( anim );
			return;
		}
		EndClipCamera();
		var camera = GetViewport().GetCamera3D();
		if ( camera == null ) return;
		_parkCamera = camera;
		_parkMode = camera.ProcessMode;
		camera.ProcessMode = ProcessModeEnum.Disabled;
		if ( GetParent().GetNodeOrNull<Node>( "GameUiRoot" ) is {} ui )
			foreach ( var layer in ui.FindChildren( "*", "CanvasLayer", true, false ).OfType<CanvasLayer>() )
				if ( layer.Visible ) { _clipLayers.Add( layer ); layer.Hide(); }
		_cameraClip = anim;
		_clipController = anim.Instance.GetParent().GetChildren().OfType<GodotRideVM>().FirstOrDefault();
		_clipCamera = new Camera3D {
			Name = "ClipCamera", KeepAspect = Camera3D.KeepAspectEnum.Width,
			Fov = camera.KeepAspect == Camera3D.KeepAspectEnum.Width ? camera.Fov :
				Mathf.RadToDeg( 2 * Mathf.Atan( 4f / 3 * Mathf.Tan( Mathf.DegToRad( camera.Fov / 2 ) ) ) ),
			Near = camera.Near, Far = camera.Far
		};
		// wIntro is an indoor scene: the park fog must not apply to its clip camera.
		CinematicView.Apply( _clipCamera, GetParent(), fogEnabled: !CurrentLevel.Equals( "wIntro", System.StringComparison.OrdinalIgnoreCase ) );
		AddChild( _clipCamera );
		UpdateClipCamera( anim );
		_clipCamera.MakeCurrent();
		PlayCinematicStatic();
	}

	private void UpdateClipCamera( CompactTerrainAnimationState anim )
	{
		if ( anim != _cameraClip || _clipCamera == null ) return;
		// Keep the final shot until the script has committed the obstacle and terrain.
		if ( !anim.IsPlaying && !HoldObstacleCamera ) { EndClipCamera(); return; }
		_clipCamera.GlobalTransform = anim.Instance.GlobalTransform * anim.CameraPath!.Sample( (float)OpenTP.Simulation.Animation.CompactTransformTimebase.ElapsedMillisecondsToTicks( anim.ElapsedMs, AnimationTickMs ) );
	}

	private void CheckClipCamera()
	{
		if ( _cameraClip != null && ( (!_cameraClip.IsPlaying && !HoldObstacleCamera) || !EnableAnimations ||
			!GodotObject.IsInstanceValid( _cameraClip.Instance ) || !_cameraClip.Instance.IsInsideTree() ||
			!GodotObject.IsInstanceValid( _clipCamera ) || !_clipCamera!.Current ) )
			EndClipCamera();
	}

	private void EndClipCamera()
	{
		foreach ( var layer in _clipLayers )
			if ( GodotObject.IsInstanceValid( layer ) ) layer.Show();
		_clipLayers.Clear();
		if ( GodotObject.IsInstanceValid( _parkCamera ) )
		{
			// The intro also holds this camera and may have given it back already:
			// putting our remembered "disabled" on it would freeze it for good.
			if ( _parkCamera!.ProcessMode == ProcessModeEnum.Disabled )
				_parkCamera.ProcessMode = _parkMode;
			if ( GodotObject.IsInstanceValid( _clipCamera ) && _clipCamera!.Current && _parkCamera.IsInsideTree() )
				_parkCamera.MakeCurrent();
		}
		if ( GodotObject.IsInstanceValid( _clipCamera ) ) _clipCamera!.QueueFree();
		_clipCamera = _parkCamera = null;
		_cameraClip = null;
		_clipController = null;
	}
}
