using Godot;
using System.Collections.Generic;

/// <summary>
/// Shared helpers for MD2-backed UI SubViewport construction.
/// Both IncAttractDialog and any other window using !window.MD2 or !frame.MD2 use these.
/// </summary>
internal static class UiViewportHelper
{
	public static readonly Color WindowColour = new( 0.24f, 0.48f, 0.68f );
	public static readonly Color FrameColour = new( 0.16f, 0.34f, 0.50f );
	public static readonly Color HeaderColour = new( 0.10f, 0.38f, 0.70f );

	/// <summary>An opaque panel behind a control's content. It takes the clicks meant for what it covers.</summary>
	public static void AddFlatBackdrop( Control control, Color colour, bool rim = false )
	{
		var panel = new Panel();
		panel.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		var style = new StyleBoxFlat { BgColor = colour };
		style.SetCornerRadiusAll( 6 );
		panel.AddThemeStyleboxOverride( "panel", rim ? IncWindowSkin.Rim( style ) : style );
		control.AddChild( panel );
	}

	/// <summary>
	/// Adds a SubViewportContainer (FullRect, TransparentBg) to parent,
	/// mounts contentNode in a scene with full-ambient lighting and a camera,
	/// and returns the viewport and camera for later auto-framing.
	/// The SubViewportContainer is added as the first child, so it renders behind
	/// any siblings added afterward.
	/// </summary>
	public static (SubViewport Viewport, Camera3D Camera) AddMd2Backdrop(
		Control parent,
		Node3D contentNode )
	{
		var container = new SubViewportContainer
		{
			Stretch     = true,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		container.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		parent.AddChild( container );

		var viewport = new SubViewport
		{
			Size                   = new Vector2I( 1024, 768 ),
			TransparentBg          = true,
			HandleInputLocally     = false,
			Disable3D              = false,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
			OwnWorld3D             = true,
		};
		container.AddChild( viewport );

		var sceneRoot = new Node3D();
		viewport.AddChild( sceneRoot );

		sceneRoot.AddChild( new WorldEnvironment
		{
			Environment = new Godot.Environment
			{
				BackgroundMode     = Godot.Environment.BGMode.Color,
				BackgroundColor    = new Color( 0f, 0f, 0f, 0f ),
				AmbientLightSource = Godot.Environment.AmbientSource.Color,
				AmbientLightColor  = new Color( 1f, 1f, 1f ),
				AmbientLightEnergy = 1.0f,
			}
		} );

		var camera = new Camera3D { Current = true, Fov = 28f };
		sceneRoot.AddChild( camera );

		var pivot = new Node3D();
		sceneRoot.AddChild( pivot );
		pivot.AddChild( contentNode );

		return (viewport, camera);
	}

	/// <summary>
	/// Auto-fits camera distance so the full mesh bounds of backdropNode fill the viewport.
	/// Centers the model on the world origin so the camera can aim at (0,0,0).
	/// Safe to call multiple times — resets backdropNode.Position first so results are idempotent.
	/// Returns the natural W/H aspect ratio of the mesh (use to lock UI control proportions).
	/// </summary>
	public static float FrameToMeshBounds( SubViewport viewport, Camera3D camera, Node3D backdropNode )
	{
		// Reset position first so repeated calls are idempotent.
		// Without this, the rootInv in TryGetMergedMeshBounds accumulates the previous offset
		// and each call shifts the node further from origin.
		backdropNode.Position = Vector3.Zero;

		if ( !TryGetMergedMeshBounds( backdropNode, out var merged ) )
			return 1f;

		var center = merged.Position + merged.Size * 0.5f;
		backdropNode.Position = -center;

		// Use longest of X/Z as "width" (game UI meshes lie in the XZ plane) and Y as height.
		// If the mesh is primarily flat in XZ, halfH is small so we use the XZ extents.
		float halfX = merged.Size.X * 0.5f;
		float halfY = merged.Size.Y * 0.5f;
		float halfZ = merged.Size.Z * 0.5f;

		// The dominant face could be XY or XZ depending on the mesh convention.
		// Compute camera distance assuming the camera looks from +Z (onto the XY face).
		float halfScreenW = Mathf.Max( halfX, 0.5f );
		float halfScreenH = Mathf.Max( halfY, 0.5f );

		// If Y extent is negligible compared to Z, the mesh lies in XZ → camera from +Y.
		bool useTopDown = halfY < halfX * 0.1f && halfZ > halfX * 0.1f;
		if ( useTopDown )
		{
			halfScreenW = Mathf.Max( halfX, 0.5f );
			halfScreenH = Mathf.Max( halfZ, 0.5f );
		}

		float aspect = viewport.Size.Y > 0
			? (float)viewport.Size.X / viewport.Size.Y
			: 1f;
		float vFov = Mathf.DegToRad( camera.Fov );
		float hFov = 2f * Mathf.Atan( Mathf.Tan( vFov * 0.5f ) * aspect );

		// Distance so the mesh fits with 15% breathing room.
		float dH       = halfScreenH / Mathf.Tan( vFov * 0.5f );
		float dW       = halfScreenW / Mathf.Tan( hFov * 0.5f );
		float halfDepth = useTopDown ? halfY : halfZ;
		float distance  = (Mathf.Max( dH, dW ) + Mathf.Max( halfDepth, 0.5f )) * 1.15f;

		if ( useTopDown )
		{
			camera.LookAtFromPosition( new Vector3( 0f, distance, 0f ), Vector3.Zero, Vector3.Back );
		}
		else
		{
			camera.LookAtFromPosition( new Vector3( 0f, 0f, distance ), Vector3.Zero, Vector3.Up );
		}

		QueueViewportRender( viewport );

		// Natural W/H aspect ratio from un-clamped mesh extents.
		float rawW = useTopDown ? halfX : halfX;
		float rawH = useTopDown ? halfZ : halfY;
		return rawH > 0.001f ? rawW / rawH : 1f;
	}

	/// <summary>
	/// Resizes viewport to match control's current pixel size, then re-frames the backdrop.
	/// Call deferred after layout, and again on resize notifications.
	/// </summary>
	public static void SyncViewportToControl(
		Control control,
		SubViewport viewport,
		Camera3D camera,
		Node3D backdropNode )
	{
			if ( control == null || viewport == null ) return;
			if ( viewport.GetParent() is not SubViewportContainer { Stretch: true } )
			{
				var size = control.Size;
				viewport.Size = new Vector2I( Mathf.Max( 1, Mathf.RoundToInt( size.X ) ),
				                              Mathf.Max( 1, Mathf.RoundToInt( size.Y ) ) );
			}
			if ( backdropNode != null && GodotObject.IsInstanceValid( backdropNode ) )
				FrameToMeshBounds( viewport, camera, backdropNode );
		}

	public static void QueueViewportRender( SubViewport? viewport )
	{
		if ( viewport == null || !GodotObject.IsInstanceValid( viewport ) )
			return;

			viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
			viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
		}

	// ── Bounds helpers ────────────────────────────────────────────────────────

	internal static bool TryGetMergedMeshBounds( Node3D root, out Aabb merged )
	{
		bool found = false;
		merged = default;
		var rootInv = root.Transform.AffineInverse();
		foreach ( var mesh in EnumerateMeshInstances( root ) )
		{
			var aabb = TransformAabb( rootInv * mesh.Transform, mesh.GetAabb() );
			merged = found ? merged.Merge( aabb ) : aabb;
			found = true;
		}
		return found;
	}

	private static Aabb TransformAabb( Transform3D t, Aabb local )
	{
		var min = local.Position;
		var max = local.End;
		var corners = new[]
		{
			t * new Vector3( min.X, min.Y, min.Z ), t * new Vector3( max.X, min.Y, min.Z ),
			t * new Vector3( min.X, max.Y, min.Z ), t * new Vector3( max.X, max.Y, min.Z ),
			t * new Vector3( min.X, min.Y, max.Z ), t * new Vector3( max.X, min.Y, max.Z ),
			t * new Vector3( min.X, max.Y, max.Z ), t * new Vector3( max.X, max.Y, max.Z ),
		};
		var wMin = corners[0]; var wMax = corners[0];
		for ( int i = 1; i < corners.Length; i++ )
		{
			wMin = wMin.Min( corners[i] );
			wMax = wMax.Max( corners[i] );
		}
		return new Aabb( wMin, wMax - wMin );
	}

	internal static IEnumerable<MeshInstance3D> EnumerateMeshInstances( Node node )
	{
		foreach ( var child in node.GetChildren() )
		{
			if ( child is MeshInstance3D m ) yield return m;
			foreach ( var nested in EnumerateMeshInstances( child ) ) yield return nested;
		}
	}
}
