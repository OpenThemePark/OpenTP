using Godot;
using System.Collections.Generic;

/// <summary>
/// Handles hover and context-menu interaction for spawned park objects. A left click is the
/// cursor controller's, which picks the object here and opens its window.
/// </summary>
public partial class ObjectInteractor : Node3D
{
	internal const string Group = "object_interactors";
	// OpenTPI's own figure: the original's hover brightness has not been read.
	private const float HoverBrightnessMultiplier = 2.0f;
	private const float RayParallelThreshold = 0.0001f;
	private const float ContextMenuDragThresholdPx = 14.0f;
	internal const int MenuCallEngineerId = 100;
	internal const int MenuOpenCloseId = 101;
	internal const int MenuEditEntranceId = 102;
	private const int MenuShowAnimationsId = 103;
	private const int MenuTriggerObstacleAnimationId = 104;
	internal const int MenuDestroyId = 105;
	internal const int MenuRideSettingsId = 106;
	private const int MenuResolveObstacleId = 111;
	private const int MenuObjectivesId = 112;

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
		AddToGroup( Group );
		CacheMeshes();
	}

	/// <summary>The nearest object under the pointer that passes the filter.</summary>
	internal static ObjectInteractor? Pick( SceneTree tree, Vector2 mousePos, System.Func<ObjectInteractor, bool> wanted )
	{
		ObjectInteractor? nearest = null;
		float best = float.MaxValue;
		foreach ( var node in tree.GetNodesInGroup( Group ) )
			if ( node is ObjectInteractor { _isInitialized: true } interactor && wanted( interactor ) &&
				 interactor.HitDistance( mousePos ) is { } distance && distance < best )
				(nearest, best) = (interactor, distance);
		return nearest;
	}

	internal Node3D? Target => ParentObject;

	private enum FacilityWindow { None, Research, Training }

	private FacilityWindow Facility
	{
		get
		{
			if ( ParentObject is not { } root || OwningLevel is not { } level ||
				 level.CatalogObject( root.GetMeta( "dbg_catalog_id", "" ).AsString() ) is not { } definition )
				return FacilityWindow.None;

			if ( definition.Metadata?.Usage.ThinkingSpace == true )
				return FacilityWindow.Research;

			return !level.IsWorldPark && LevelLoader.IsTrainingRoom( definition.WadName )
				? FacilityWindow.Training : FacilityWindow.None;
		}
	}

	internal bool HasWindow => EntranceGate != null ||
		(Facility != FacilityWindow.None && ParkUi != null) || AttractionStatus != null;

	/// <summary>Opens the park gate, facility or attraction window for the selected object.</summary>
	internal void OpenWindow()
	{
		if ( EntranceGate != null )
		{
			if ( OwningLevel?.Finance is { } finance )
				EntranceDialog.Open( GetTree().Root, finance );
		}
		else
		{
			switch ( Facility )
			{
				case FacilityWindow.Research when ParkUi is { } researchUi:
					researchUi.Build.OpenResearchLab();
					break;
				case FacilityWindow.Training when ParkUi is { } trainingUi:
					trainingUi.Build.OpenTraining();
					break;
				default:
					if ( OwningLevel is { } level && ParentObject != null )
						RideDialog.Open( GetTree().Root, level, ParentObject );
					break;
			}
		}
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

		if ( UiWindowStack.BlocksCamera )
		{
			CancelPendingContextMenu();
			return;
		}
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

		// Meshes can overlap. Use the same nearest hit as Triangle.
		Pick( GetTree(), mouseEv.Position, obj => obj.IsVisibleInTree() )?.ShowContextMenu( mouseEv.Position );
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
			_isMouseInteractionEnabled = _whichUiType != 4 || isObstacle || isGateLike || Facility != FacilityWindow.None;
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

	private bool IsMouseOver( Vector2 mousePos ) => HitDistance( mousePos ) != null;

	private float? HitDistance( Vector2 mousePos )
	{
		if ( !_isMouseInteractionEnabled || _camera == null || _meshes.Count == 0 )
			return null;

		Vector3 rayOrigin = _camera.ProjectRayOrigin( mousePos );
		Vector3 rayDirection = _camera.ProjectRayNormal( mousePos );

		float? nearest = null;
		foreach ( var mesh in _meshes )
			if ( CheckRayMeshIntersection( rayOrigin, rayDirection, mesh, out float distance ) &&
				 !(distance >= nearest) )
				nearest = distance;

		return nearest;
	}

	private static bool CheckRayMeshIntersection( Vector3 rayOrigin, Vector3 rayDirection, MeshInstance3D mesh, out float distance )
	{
		distance = 0f;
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

		distance = Mathf.Max( tMin, 0f );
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

	internal const int MenuQueueId = 107, MenuFinanceId = 108, MenuTryId = 109, MenuOpinionsId = 110;
	private IncUi? ParkUi => OwningLevel?.GetParent().FindChild( "IncUi", true, false ) as IncUi;
	private static bool French => GameOptions.Language == GameLanguage.French;

	private int MissionObstacleId => IsObstacleObject() && ParentObject is { } root
		? root.GetMeta( "dbg_sam_id", 0 ).AsInt32() : 0;

	internal string? ObstacleOperation => MissionObstacleId is > 0 and var id
		? ParkUi?.Build.Missions.ObstacleOperation( id )?.Replace( '\n', ' ' ) : null;

	internal readonly record struct WheelItem( int Id, string Label, bool Disabled = false,
		bool Destructive = false, string? ShortLabel = null );

	internal List<WheelItem> WheelItems()
	{
		var items = new List<WheelItem>( 8 );
		if ( ParentObject is not {} root || OwningLevel is not {} level ) return items;
		var terrain = level.TerrainRuntime as ParkTerrainRuntime;
		var ui = ParkUi;
		int obstacleId = MissionObstacleId;
		if ( obstacleId > 0 && ui?.Build.Missions is { } missions && missions.ObstacleOperation( obstacleId ) != null )
		{
			if ( missions.CanResolveObstacle( obstacleId ) )
				items.Add( new( MenuResolveObstacleId, French ? "Résoudre" : "Resolve" ) );
			items.Add( new( MenuObjectivesId, French ? "Ouvrir les objectifs" : "Open objectives",
				ShortLabel: French ? "Objectifs" : "Objectives" ) );
			return items;
		}
		var info = RideDialog.Settings( level, root );
		var status = AttractionStatus;
		var gate = EntranceGate;
		bool special = RideVm?.IsUnbuiltSpecial == true;
		if ( info != null && !special && gate == null )
		{
			var ride = level.Visitors?.RideAt( root );
			bool called = ride?.MechanicRequested == true;
			items.Add( new( MenuCallEngineerId, UiText.Line( called ? UiString.CtxCancelEngineer : UiString.CtxCallEngineer ),
				ride == null || (!called && (byte)ride.Life == 0), ShortLabel: called ? (French ? "Annuler appel" : "Cancel call") : (French ? "Ingénieur" : "Engineer") ) );
			if ( info.HasQueue )
				items.Add( new( MenuQueueId, UiText.Line( UiString.CtxBuildQueue ), ui == null ||
					terrain?.PlacedAnchor( root ) is not {} anchor || terrain.QueueEnd( anchor ) == null,
					ShortLabel: French ? "File" : "Queue" ) );
			items.Add( new( MenuRideSettingsId, French ? "Réglages" : "Ride settings", ShortLabel: French ? "Réglages" : "Settings" ) );
		}
		if ( gate != null || status != null || special )
		{
			bool open = gate?.GateOpen ?? (!special && status == RideStatus.Open);
			bool disabled = gate?.GateBusy ?? (special ? level.OnClosedLand( root ) : status is not { } current || !level.CanToggleRide( root, current ));
			string label = UiText.Line( open ? UiString.CtxClose : UiString.CtxOpen );
			if ( special && level.IsFixedQueueRide( root ) )
			{
				disabled = !level.CanOpenFixedQueueRide( root, ui?.Build.Missions );
				if ( !level.OnClosedLand( root ) && level.Campaign && level.FixedQueueInfo( root ) is { } fixedRide )
				{
					var requirements = new List<string>();
					if ( fixedRide.Usage.GoldenTicketCost > 0 )
						requirements.Add( $"{fixedRide.Usage.GoldenTicketCost} ticket(s)" );
					if ( disabled )
						for ( int i = 0; i < fixedRide.SpecialSkills.Length; ++i )
							if ( fixedRide.SpecialSkills[i] > 0 )
								requirements.Add( $"{fixedRide.SpecialSkills[i]} × {UiText.Personnel( "ABILITIES", i + 1 )}" );
					if ( requirements.Count != 0 ) label += $" ({string.Join( ", ", requirements )})";
				}
			}
			items.Add( new( MenuOpenCloseId, label, disabled ) );
		}
		if ( gate != null )
			items.Add( new( MenuEditEntranceId, French ? "Modifier l’entrée" : "Edit entrance", level.Finance == null,
				ShortLabel: French ? "Entrée" : "Entrance" ) );
		if ( gate == null && !special && !level.IsFixedQueueRide( root ) && terrain?.DemolitionTile( root ) != null )
		{
			string remove = French ? "Supprimer" : "Delete";
			string label = remove;
			if ( info != null && level.Finance is {} finance )
			{
				long built = root.GetMeta( "built_at_ticks", 0L ).AsInt64();
				int value = finance.ScrapValue( info, level.ParkTimeTicks - built, status == RideStatus.Condemned );
				string format = UiText.Line( UiString.CtxDelete );
				label = format.Contains( "{27}" ) ? format.Replace( "{27}", value.ToString() ) : $"{format}{value})";
			}
			items.Add( new( MenuDestroyId, label, ui == null, true, remove ) );
		}
		if ( info != null && !special && gate == null )
		{
			if ( info.Category.Equals( "rides", System.StringComparison.OrdinalIgnoreCase ) )
				items.Add( new( MenuTryId, UiText.Line( UiString.CtxRide ), true ) );
			items.Add( new( MenuFinanceId, UiText.Line( UiString.CtxViewFinancial ), ui == null || level.Finance == null, ShortLabel: "Finances" ) );
			items.Add( new( MenuOpinionsId, UiText.Line( UiString.CtxViewOpinion ), true, ShortLabel: French ? "Avis" : "Opinions" ) );
		}
		else if ( gate == null && !special )
		{
			if ( IsObstacleObject() || IsGateLikeObject() )
				items.Add( new( MenuTriggerObstacleAnimationId, French ? "Activer" : "Activate", _animations == null ) );
			if ( AnimationWindow != null && AnimationDebugInfo.GetAnimationNodes( root ).Count > 0 )
				items.Add( new( MenuShowAnimationsId, "Animations" ) );
		}
		return items;
	}

	private PopupMenu BuildContextMenu()
	{
		var menu = new PopupMenu { Name = "ObjectMenu" };
		var panel = new StyleBoxFlat { BgColor = new Color( "588eb8" ), BorderColor = new Color( "396681" ),
			ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 62, ContentMarginBottom = 10 };
		panel.SetCornerRadiusAll( 12 );
		panel.SetBorderWidthAll( 2 );
		menu.AddThemeStyleboxOverride( "panel", panel );
		menu.AddThemeStyleboxOverride( "hover", new StyleBoxFlat { BgColor = new Color( "32658f" ) } );
		menu.AddThemeColorOverride( "font_color", Colors.White );
		menu.AddThemeColorOverride( "font_disabled_color", new Color( "263e53" ) );
		menu.AddThemeColorOverride( "font_hover_color", Colors.White );
		menu.AddThemeConstantOverride( "v_separation", 10 );
		menu.AddThemeFontSizeOverride( "font_size", 22 );
		var level = OwningLevel!;
		var root = ParentObject!;
		var info = level.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata;
		string title = ObstacleOperation ??
			(info == null ? root.Name.ToString() : UiText.ObjectSign( info.Id )?.Replace( '\n', ' ' ) ?? info.Name);
		var heading = new Label { Text = title, Position = new Vector2( 14, 12 ), MouseFilter = Control.MouseFilterEnum.Ignore };
		heading.AddThemeColorOverride( "font_color", Colors.White );
		heading.AddThemeFontSizeOverride( "font_size", 27 );
		if ( level.GetFontPath( "UTAHMRG_" ) is {} path ) menu.AddThemeFontOverride( "font", ResourceLoader.Load<FontFile>( path ) );
		menu.AddChild( heading );
		menu.MinSize = new Vector2I( Mathf.CeilToInt( heading.GetMinimumSize().X ) + 32, 0 );
		foreach ( var item in WheelItems() )
		{
			menu.AddItem( item.Label, item.Id );
			menu.SetItemDisabled( menu.ItemCount - 1, item.Disabled );
		}
		return menu;
	}

	private void ShowContextMenu( Vector2 screenPos )
	{
		if ( GameOptions.RadialMouseMenu && OwningLevel?.GetParent().GetNodeOrNull<GamepadControls>( "GamepadControls" ) is {} controls )
		{
			controls.OpenMouseWheel( this, screenPos );
			return;
		}
		var contextMenu = BuildContextMenu();
		if ( contextMenu.ItemCount == 0 ) { contextMenu.Free(); return; }
		contextMenu.IdPressed += HandleContextMenuAction;
		contextMenu.PopupHide += contextMenu.QueueFree;
		Node parent = ContextMenuParent != null ? ContextMenuParent : GetTree().Root;
		parent.AddChild( contextMenu );
		contextMenu.Popup( new Rect2I( (Vector2I)screenPos, Vector2I.One ) );
	}

	internal void HandleContextMenuAction( long idx )
	{
		if ( ParentObject is not {} root || root.IsQueuedForDeletion() || OwningLevel is not {} owner ) return;
		var parentName = root.Name;
		var terrain = owner.TerrainRuntime as ParkTerrainRuntime;
		switch ( idx )
		{
			case MenuCallEngineerId:
				owner.Visitors?.ToggleMechanic( root );
				break;
			case MenuQueueId:
				if ( terrain?.PlacedAnchor( root ) is {} anchor && terrain.QueueEnd( anchor ) != null )
					ParkUi?.Cursor.BeginQueue( anchor, edit: true );
				break;
			case MenuFinanceId:
				ParkUi?.Build.ShowFinances( root );
				break;
			case MenuOpenCloseId:
				if ( EntranceGate is {} gate )
				{
					if ( !gate.GateBusy ) gate.SetGateOpen( !gate.GateOpen );
				}
				else if ( RideVm is { IsUnbuiltSpecial: true } ride )
				{
					if ( owner.IsFixedQueueRide( root ) )
						owner.OpenFixedQueueRide( root, ParkUi?.Build.Missions, ParkUi?.Cursor );
					else
						ride.BuildSpecial();
				}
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
			case MenuResolveObstacleId:
				ParkUi?.Build.Missions.ResolveObstacle( MissionObstacleId );
				break;
			case MenuObjectivesId:
				if ( ObstacleOperation != null )
					ParkUi?.Build.OpenObjectives();
				break;
			case MenuTriggerObstacleAnimationId:
				TriggerInteractiveDebugAnimation();
				break;
			case MenuDestroyId:
				if ( terrain?.DemolitionTile( root ) is {} tile )
					ParkUi?.Cursor.Demolish( tile, tile );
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
