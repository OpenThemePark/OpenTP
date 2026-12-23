using Godot;
using System.Collections.Generic;

/// <summary>
/// Handles hover and context-menu interaction for spawned park objects.
/// </summary>
public partial class ObjectInteractor : Node3D
{
	private const float HoverBrightnessMultiplier = 1.0f;
	private const float RayParallelThreshold = 0.0001f;
	private const float ContextMenuDragThresholdPx = 14.0f;
	private const int MenuCallEngineerId = 100;
	private const int MenuOpenCloseId = 101;
	private const int MenuEditEntranceId = 102;
	private const int MenuShowAnimationsId = 103;
	private const int MenuTriggerObstacleAnimationId = 104;
	private const int MenuDestroyId = 105;
	private const int MenuRideSettingsId = 106;

	private readonly Dictionary<(MeshInstance3D Mesh, int SurfaceIndex, string ParamName), Variant> _originalShaderParams = new();
	private readonly Dictionary<(MeshInstance3D Mesh, int SurfaceIndex), Color> _originalStandardAlbedoColors = new();
	private readonly List<MeshInstance3D> _meshes = new();

	private Camera3D? _camera;
	private ILevelAnimationService? _animations;
	private bool _isHovering;
	private bool _isInitialized;
	private bool _hoverHighlightEnabled = true;
	private bool _pendingContextMenu;
	private int _whichUiType = -1;
	private bool _isMouseInteractionEnabled = true;
	private Vector3 _objectCenter = Vector3.Zero;
	private Vector2 _contextMenuPressPosition = Vector2.Zero;
	private float _contextMenuMaxDragDistanceSq;
	private bool _hasLastHoverProbe;
	private Vector2 _lastHoverMousePosition;
	private Vector3 _lastHoverCameraPosition;
	private Vector3 _lastHoverCameraRotation;

	public Camera3D? Camera
	{
		get => _camera;
		set => _camera = value;
	}

	public Control? ContextMenuParent { get; set; }
	public AnimationDebugWindow? AnimationWindow { get; set; }

	public ILevelAnimationService? Animations
	{
		get => _animations;
		set => _animations = value;
	}

	private Node3D? ParentObject => GetParent() as Node3D;

	public override void _Ready()
	{
		CacheMeshes();
	}

	public override void _Process( double delta )
	{
		if ( !_isInitialized )
		{
			if ( _camera == null )
				return;

			Initialize();
		}

		if ( _camera == null || !_isMouseInteractionEnabled )
			return;

		var viewport = GetViewport();
		if ( viewport == null )
			return;

		var mousePosition = viewport.GetMousePosition();
		var cameraPosition = _camera.GlobalPosition;
		var cameraRotation = _camera.GlobalRotation;
		if ( _hasLastHoverProbe &&
			 mousePosition.IsEqualApprox( _lastHoverMousePosition ) &&
			 cameraPosition.IsEqualApprox( _lastHoverCameraPosition ) &&
			 cameraRotation.IsEqualApprox( _lastHoverCameraRotation ) )
		{
			return;
		}

		_hasLastHoverProbe = true;
		_lastHoverMousePosition = mousePosition;
		_lastHoverCameraPosition = cameraPosition;
		_lastHoverCameraRotation = cameraRotation;
		UpdateHoverState( IsMouseOver( mousePosition ) );
	}

	public override void _Input( InputEvent ev )
	{
		if ( !_isInitialized || _camera == null || !_isMouseInteractionEnabled )
			return;

		var viewport = GetViewport();
		if ( viewport == null )
			return;

		if ( ev is InputEventMouseMotion motion && _pendingContextMenu )
		{
			var currentPos = motion.Position;
			float dragDistanceSq = currentPos.DistanceSquaredTo( _contextMenuPressPosition );
			if ( dragDistanceSq > _contextMenuMaxDragDistanceSq )
				_contextMenuMaxDragDistanceSq = dragDistanceSq;
			return;
		}

		if ( ev is not InputEventMouseButton mouseEv || mouseEv.ButtonIndex != MouseButton.Right )
			return;

		if ( mouseEv.Pressed )
		{
			if ( IsMouseOver( mouseEv.Position ) )
			{
				_pendingContextMenu = true;
				_contextMenuPressPosition = mouseEv.Position;
				_contextMenuMaxDragDistanceSq = 0.0f;
			}
			else
			{
				CancelPendingContextMenu();
			}
			return;
		}

		if ( !_pendingContextMenu )
			return;

		float releaseDistanceSq = mouseEv.Position.DistanceSquaredTo( _contextMenuPressPosition );
		if ( releaseDistanceSq > _contextMenuMaxDragDistanceSq )
			_contextMenuMaxDragDistanceSq = releaseDistanceSq;

		bool allowPopup = _contextMenuMaxDragDistanceSq <= ContextMenuDragThresholdPx * ContextMenuDragThresholdPx
			&& IsMouseOver( mouseEv.Position );
		CancelPendingContextMenu();
		if ( !allowPopup )
			return;

		ShowContextMenu( mouseEv.Position );
		GetTree().Root.SetInputAsHandled();
	}

	private void Initialize()
	{
		if ( _meshes.Count == 0 )
			CacheMeshes();

		var parent = ParentObject;
		if ( parent != null )
		{
			if ( parent.HasMeta( "dbg_ui_type" ) )
				_whichUiType = (int)parent.GetMeta( "dbg_ui_type" );

			bool isObstacle = parent.HasMeta( "dbg_is_obstacle" ) && (bool)parent.GetMeta( "dbg_is_obstacle" );
			bool isOutsideFeature = parent.HasMeta( "dbg_is_outside_feature" ) && (bool)parent.GetMeta( "dbg_is_outside_feature" );
			bool isGateLike = IsGateLikeObject();
			_isMouseInteractionEnabled = _whichUiType != 4 || isObstacle || isGateLike;
			_hoverHighlightEnabled = !isObstacle && !isOutsideFeature;
		}

		CacheOriginalMaterials();
		_objectCenter = GetBounds().GetCenter();
		_hasLastHoverProbe = false;
		_isInitialized = true;
	}

	private void UpdateHoverState( bool isMouseOver )
	{
		if ( isMouseOver == _isHovering )
			return;

		_isHovering = isMouseOver;
		if ( !_hoverHighlightEnabled )
			return;

		if ( isMouseOver )
			ApplyHoverBrightness( HoverBrightnessMultiplier );
		else
			RestoreMaterials();
	}

	private void CacheMeshes()
	{
		_meshes.Clear();
		if ( ParentObject != null )
			CollectMeshInstances( ParentObject, _meshes );

		if ( _meshes.Count == 0 )
			GD.Print( $"[ObjectInteractor] WARNING: Found 0 mesh instances in {ParentObject?.Name ?? "unknown"} - hover detection will not work!" );
	}

	private bool IsMouseOver( Vector2 mousePos )
	{
		if ( !_isMouseInteractionEnabled || _camera == null || _meshes.Count == 0 )
			return false;

		Vector3 rayOrigin = _camera.ProjectRayOrigin( mousePos );
		Vector3 rayDirection = _camera.ProjectRayNormal( mousePos );

		foreach ( var mesh in _meshes )
		{
			if ( CheckRayMeshIntersection( rayOrigin, rayDirection, mesh ) )
				return true;
		}

		return false;
	}

	private static bool CheckRayMeshIntersection( Vector3 rayOrigin, Vector3 rayDirection, MeshInstance3D mesh )
	{
		if ( !IsInstanceValid( mesh ) )
			return false;

		GetWorldBounds( mesh, out var worldMin, out var worldMax );

		float tMin = -float.MaxValue;
		float tMax = float.MaxValue;

		for ( int axis = 0; axis < 3; axis++ )
		{
			float rayComponent = rayDirection[axis];
			float originComponent = rayOrigin[axis];
			float minComponent = worldMin[axis];
			float maxComponent = worldMax[axis];

			if ( Mathf.Abs( rayComponent ) < RayParallelThreshold )
			{
				if ( originComponent < minComponent || originComponent > maxComponent )
					return false;
				continue;
			}

			float t0 = ( minComponent - originComponent ) / rayComponent;
			float t1 = ( maxComponent - originComponent ) / rayComponent;
			if ( t0 > t1 )
				(t0, t1) = (t1, t0);

			tMin = Mathf.Max( tMin, t0 );
			tMax = Mathf.Min( tMax, t1 );
			if ( tMin > tMax )
				return false;
		}

		return tMax >= RayParallelThreshold && tMin < tMax;
	}

	private static void GetWorldBounds( MeshInstance3D mesh, out Vector3 worldMin, out Vector3 worldMax )
	{
		var localAabb = mesh.GetAabb();
		Vector3 min = localAabb.Position;
		Vector3 max = min + localAabb.Size;
		var corners = new Vector3[]
		{
			new( min.X, min.Y, min.Z ),
			new( max.X, min.Y, min.Z ),
			new( min.X, max.Y, min.Z ),
			new( max.X, max.Y, min.Z ),
			new( min.X, min.Y, max.Z ),
			new( max.X, min.Y, max.Z ),
			new( min.X, max.Y, max.Z ),
			new( max.X, max.Y, max.Z ),
		};

		worldMin = new Vector3( float.MaxValue, float.MaxValue, float.MaxValue );
		worldMax = new Vector3( float.MinValue, float.MinValue, float.MinValue );
		foreach ( var corner in corners )
		{
			var world = mesh.GlobalTransform * corner;
			worldMin.X = Mathf.Min( worldMin.X, world.X );
			worldMin.Y = Mathf.Min( worldMin.Y, world.Y );
			worldMin.Z = Mathf.Min( worldMin.Z, world.Z );
			worldMax.X = Mathf.Max( worldMax.X, world.X );
			worldMax.Y = Mathf.Max( worldMax.Y, world.Y );
			worldMax.Z = Mathf.Max( worldMax.Z, world.Z );
		}
	}

	private void CacheOriginalMaterials()
	{
		_originalShaderParams.Clear();
		_originalStandardAlbedoColors.Clear();

		foreach ( var mesh in _meshes )
		{
			if ( !IsInstanceValid( mesh ) )
				continue;

			int surfaceCount = mesh.Mesh?.GetSurfaceCount() ?? 0;
			for ( int surfaceIndex = 0; surfaceIndex < surfaceCount; surfaceIndex++ )
				CacheSurfaceMaterialState( mesh, surfaceIndex );
		}
	}

	private void CacheSurfaceMaterialState( MeshInstance3D mesh, int surfaceIndex )
	{
		try
		{
			var material = ResolveSurfaceMaterial( mesh, surfaceIndex );
			if ( material is ShaderMaterial shaderMaterial )
			{
				CacheShaderParam( mesh, surfaceIndex, shaderMaterial, "HoverBrightness", 1.0f );
				CacheShaderParam( mesh, surfaceIndex, shaderMaterial, "HoverRim", 0.0f );
				CacheShaderColorParam( mesh, surfaceIndex, shaderMaterial, "albedo_color" );
				CacheShaderColorParam( mesh, surfaceIndex, shaderMaterial, "Color" );
			}
			else if ( material is StandardMaterial3D standardMaterial )
			{
				_originalStandardAlbedoColors[(mesh, surfaceIndex)] = standardMaterial.AlbedoColor;
			}
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[ObjectInteractor] Error caching materials: {ex.Message}" );
		}
	}

	private void CacheShaderParam( MeshInstance3D mesh, int surfaceIndex, ShaderMaterial material, string paramName, Variant fallback )
	{
		var value = material.GetShaderParameter( paramName );
		_originalShaderParams[(mesh, surfaceIndex, paramName)] =
			value.VariantType == Variant.Type.Nil ? fallback : value;
	}

	private void CacheShaderColorParam( MeshInstance3D mesh, int surfaceIndex, ShaderMaterial material, string paramName )
	{
		var value = material.GetShaderParameter( paramName );
		if ( value.VariantType == Variant.Type.Color )
			_originalShaderParams[(mesh, surfaceIndex, paramName)] = value;
	}

	private void ApplyHoverBrightness( float brightnessMultiplier )
	{
		foreach ( var mesh in _meshes )
		{
			if ( !IsInstanceValid( mesh ) )
				continue;

			int surfaceCount = mesh.Mesh?.GetSurfaceCount() ?? 0;
			for ( int surfaceIndex = 0; surfaceIndex < surfaceCount; surfaceIndex++ )
				ApplySurfaceBrightness( mesh, surfaceIndex, brightnessMultiplier );
		}
	}

	private void ApplySurfaceBrightness( MeshInstance3D mesh, int surfaceIndex, float brightnessMultiplier )
	{
		try
		{
			var material = ResolveSurfaceMaterial( mesh, surfaceIndex );
			if ( material is ShaderMaterial shaderMaterial )
			{
				shaderMaterial.SetShaderParameter( "HoverBrightness", brightnessMultiplier );
				shaderMaterial.SetShaderParameter( "HoverRim", 1.0f );
				ApplyShaderColorBrightness( shaderMaterial, "albedo_color", brightnessMultiplier );
				ApplyShaderColorBrightness( shaderMaterial, "Color", brightnessMultiplier );
			}
			else if ( material is StandardMaterial3D standardMaterial )
			{
				standardMaterial.AlbedoColor = standardMaterial.AlbedoColor * brightnessMultiplier;
			}
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[ObjectInteractor] Error brightening material: {ex.Message}" );
		}
	}

	private static void ApplyShaderColorBrightness( ShaderMaterial material, string paramName, float brightnessMultiplier )
	{
		var value = material.GetShaderParameter( paramName );
		if ( value.VariantType != Variant.Type.Color )
			return;

		Color color = (Color)value;
		color.A = 1f;
		material.SetShaderParameter( paramName, color * brightnessMultiplier );
	}

	private void RestoreMaterials()
	{
		foreach ( var ((mesh, surfaceIndex, paramName), value) in _originalShaderParams )
		{
			if ( IsInstanceValid( mesh ) && ResolveSurfaceShaderMaterial( mesh, surfaceIndex ) is ShaderMaterial material )
				material.SetShaderParameter( paramName, value );
		}

		foreach ( var ((mesh, surfaceIndex), color) in _originalStandardAlbedoColors )
		{
			if ( IsInstanceValid( mesh ) && ResolveSurfaceMaterial( mesh, surfaceIndex ) is StandardMaterial3D material )
				material.AlbedoColor = color;
		}
	}

	private Aabb GetBounds()
	{
		var bounds = new Aabb();

		foreach ( var mesh in _meshes )
		{
			var localBounds = mesh.GetAabb();
			var globalBounds = new Aabb( mesh.GlobalPosition + localBounds.Position, localBounds.Size );
			bounds = bounds.Size == Vector3.Zero ? globalBounds : bounds.Merge( globalBounds );
		}

		return bounds;
	}

	private static void CollectMeshInstances( Node node, List<MeshInstance3D> results )
	{
		if ( node is MeshInstance3D mesh && mesh.Mesh != null )
			results.Add( mesh );

		foreach ( var child in node.GetChildren() )
			CollectMeshInstances( child, results );
	}

	private static Material? ResolveSurfaceMaterial( MeshInstance3D mesh, int surfaceIndex )
		=> mesh.GetSurfaceOverrideMaterial( surfaceIndex ) ?? mesh.GetActiveMaterial( surfaceIndex );

	private static ShaderMaterial? ResolveSurfaceShaderMaterial( MeshInstance3D mesh, int surfaceIndex )
		=> ResolveSurfaceMaterial( mesh, surfaceIndex ) as ShaderMaterial;

	private void ShowContextMenu( Vector2 screenPos )
	{
		bool isObstacle = IsObstacleObject();
		bool isGateLike = IsGateLikeObject();
		bool hasAnimations = ParentObject != null && AnimationDebugInfo.GetAnimationNodes( ParentObject ).Count > 0;
		var contextMenu = new PopupMenu();
		contextMenu.AddThemeStyleboxOverride( "panel", new StyleBoxFlat
		{
			BgColor = new Color( "#5a9ccd" ),
			CornerRadiusTopLeft = 8,
			CornerRadiusTopRight = 8,
			CornerRadiusBottomLeft = 8,
			CornerRadiusBottomRight = 8,
		} );
		contextMenu.AddItem( "Call an engineer", MenuCallEngineerId );
		var gate = EntranceGate;
		string openLabel = gate != null ? gate.GateOpen ? "Close" : "Open"
			: RideVm?.IsUnbuiltSpecial == true ? "Open"
			: AttractionStatus is {} status ? status == RideStatus.Open ? "Close" : "Open"
			: "Open/Close";
		contextMenu.AddItem( openLabel, MenuOpenCloseId );
		if ( gate != null ) contextMenu.SetItemDisabled( contextMenu.ItemCount - 1, gate.GateBusy );
		if ( AttractionStatus != null )
			contextMenu.AddItem( "Ride settings", MenuRideSettingsId );
		contextMenu.AddItem( "Edit entrance", MenuEditEntranceId );
		contextMenu.AddSeparator();
		contextMenu.AddItem( "[DEBUG] Animations", MenuShowAnimationsId );
		contextMenu.SetItemDisabled( contextMenu.ItemCount - 1, !hasAnimations || AnimationWindow == null );
		if ( isObstacle || (isGateLike && gate == null) )
		{
			contextMenu.AddItem( isObstacle ? "Trigger obstacle" : "[DEBUG] Trigger gate animation", MenuTriggerObstacleAnimationId );
			contextMenu.SetItemDisabled( contextMenu.ItemCount - 1, ParentObject == null || _animations == null );
		}
		contextMenu.AddSeparator();
		contextMenu.AddItem( "Destroy", MenuDestroyId );
		contextMenu.IdPressed += HandleContextMenuAction;
		contextMenu.PopupHide += () => contextMenu.QueueFree();

		Node parent = ContextMenuParent != null ? ContextMenuParent : GetTree().Root;
		parent.AddChild( contextMenu );
		contextMenu.Popup( new Rect2I( (Vector2I)screenPos, Vector2I.One * 150 ) );
	}

	private void HandleContextMenuAction( long idx )
	{
		var parentName = ParentObject?.Name ?? "unknown";
		switch ( idx )
		{
			case MenuCallEngineerId:
				GD.Print( $"[{parentName}] Calling engineer..." );
				break;
			case MenuOpenCloseId:
				if ( EntranceGate is {} gate )
				{
					if ( !gate.GateBusy ) gate.SetGateOpen( !gate.GateOpen );
				}
				else if ( RideVm is { IsUnbuiltSpecial: true } ride )
					ride.BuildSpecial();
				else if ( AttractionStatus is {} status )
					RideDialog.Toggle( OwningLevel!, ParentObject!, status );
				else if ( IsObstacleObject() || IsGateLikeObject() )
					TriggerInteractiveDebugAnimation();
				else
					GD.Print( $"[{parentName}] Opening/Closing..." );
				break;
			case MenuEditEntranceId:
				if ( EntranceGate != null && OwningLevel?.Finance is { } finance )
					EntranceDialog.Open( GetTree().Root, finance );
				else
					GD.Print( $"[{parentName}] Editing entrance..." );
				break;
			case MenuRideSettingsId:
				if ( OwningLevel is {} level && ParentObject != null )
					RideDialog.Open( GetTree().Root, level, ParentObject );
				break;
			case MenuShowAnimationsId:
				if ( ParentObject != null && AnimationWindow != null )
					AnimationWindow.OpenForTarget( ParentObject );
				else
					GD.PrintErr( $"[{parentName}] Animation debug window is not available" );
				break;
			case MenuTriggerObstacleAnimationId:
				TriggerInteractiveDebugAnimation();
				break;
			case MenuDestroyId:
				GD.Print( $"[{parentName}] Destroying..." );
				ParentObject?.QueueFree();
				break;
		}
	}

	private LevelLoader? OwningLevel
	{
		get
		{
			Node? node = ParentObject;
			while ( node is not null and not LevelLoader )
				node = node.GetParent();
			return node as LevelLoader;
		}
	}

	// The status of a placed ride, or null for anything a player cannot open or close.
	private RideStatus? AttractionStatus
		=> ParentObject is {} root && OwningLevel is {} level && RideDialog.Settings( level, root ) != null
			? level.GetRideStatus( root ) : null;

	private GodotRideVM? RideVm => ParentObject is {} parent
		? parent.GetNodeOrNull<GodotRideVM>( $"{parent.Name}_rse" ) : null;

	private GodotRideVM? EntranceGate => RideVm is { IsEntranceGate: true } vm ? vm : null;

	private bool IsObstacleObject()
		=> ParentObject != null
		&& ParentObject.HasMeta( "dbg_is_obstacle" )
		&& (bool)ParentObject.GetMeta( "dbg_is_obstacle" );

	private bool IsGateLikeObject()
	{
		var parent = ParentObject;
		if ( parent == null )
			return false;

		string nodeName = parent.Name ?? string.Empty;
		if ( nodeName.Contains( "gate", System.StringComparison.OrdinalIgnoreCase ) )
			return true;

		if ( parent.HasMeta( "dbg_sam_name" ) )
		{
			var samName = parent.GetMeta( "dbg_sam_name" ).AsString();
			if ( samName.Contains( "gate", System.StringComparison.OrdinalIgnoreCase ) )
				return true;
		}

		return false;
	}

	private void TriggerInteractiveDebugAnimation()
	{
		if ( ParentObject == null )
			return;

		var parentName = ParentObject.Name;
		var controller = ParentObject.GetNodeOrNull<ObstacleController>( "ObstacleController" );
		if ( controller != null )
		{
			controller.Reset();
			controller.ParkOpen = false;
			controller.ParkOpen = true;
			GD.Print( $"[{parentName}] Triggered obstacle animation through ObstacleController." );
			return;
		}

		if ( _animations != null )
		{
			_animations.TriggerObstacleAnimation( ParentObject );
			GD.Print( $"[{parentName}] Triggered obstacle animation through animation service." );
			return;
		}

		GD.PrintErr( $"[{parentName}] No obstacle/gate animation service is available." );
	}

	private void CancelPendingContextMenu()
	{
		_pendingContextMenu = false;
		_contextMenuMaxDragDistanceSq = 0.0f;
	}
}
