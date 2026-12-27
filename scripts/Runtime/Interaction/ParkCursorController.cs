using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class ParkCursorController : Node
{
	// Godot cannot load legacy .ani/.cur cursor files directly, so use the matching
	// .tga cursor atlases shipped beside them in the game data.
	private const string CURSOR_NORMAL = "ui/cursors/Cnor.tga";
	private const string CURSOR_NO_PLACE = "ui/cursors/Cnog.tga";
	private const string CURSOR_ERASE = "ui/cursors/Cera.tga";
	private const string CURSOR_CAMERA = "ui/cursors/Ccam.tga";
	private const string CURSOR_QUEUE = "ui/cursors/Cque.tga";
	private const string CURSOR_PATH = "ui/cursors/Cpat.tga";
	private const string CURSOR_PATH_END = "ui/cursors/Cend.tga";
	private const int CursorFrameCount = 4;
	private const double CursorFrameDurationSeconds = 0.2d;
	private const int CursorScale = 2;

	private enum PreviewKind
	{
		None,
		Path,
		Delete,
	}

	private enum ObjectPreviewVisual
	{
		Footprint,
		Front,
		Enter,
		Exit,
		InOut,
		TrackDirection,
	}

	private enum PlacementEdge
	{
		North,
		East,
		South,
		West,
	}

	private readonly record struct ObjectPreviewTile( Vector2I Coord, ObjectPreviewVisual Visual, int RotationTurns );
	private readonly record struct ObjectAttachmentMarker( Vector2I Coord, PlacementEdge Edge, bool HasEntrance, bool HasExit );
	private sealed class CursorAnimation
	{
		public CursorAnimation( Texture2D[] frames ) => Frames = frames;

		public Texture2D[] Frames { get; }
	}

	private const float PreviewLiftY = 1.6f;
	private ArrayMesh? _raisedPreviewMesh;

	private GameUiContext _context = null!;
	private IncBuildLayer _buildLayer = null!;
	private TerrainCursorTool _tool = TerrainCursorTool.Pointer;
	private Node3D _previewRoot = null!;
	private ShaderMaterial _pathPreviewMaterial = null!;
	private ShaderMaterial _pathJoinMaterial = null!;
	private ShaderMaterial _queueLinkMaterial = null!;
	private ShaderMaterial _pathPreviewInvalidMaterial = null!;
	private ShaderMaterial _deletePreviewMaterial = null!;
	private ShaderMaterial _objectPreviewMaterial = null!;
	private ShaderMaterial _objectPreviewInvalidMaterial = null!;
	private Texture2D? _objectPreviewFrontTexture;
	private Texture2D? _objectPreviewEnterTexture;
	private Texture2D? _objectPreviewExitTexture;
	private Texture2D? _objectPreviewInOutTexture;
	private Texture2D? _trackDirectionTexture;
	private readonly Dictionary<(ObjectPreviewVisual Visual, int RotationTurns), ShaderMaterial> _objectPreviewVariantMaterials = new();
	private readonly Dictionary<Vector2I, MeshInstance3D> _previewTiles = new();
	private readonly Dictionary<Vector2I, Mesh> _previewMeshes = new();
	private Vector2I? _pathAnchor;
	private Vector2I? _deleteAnchor;
	private IGameObject? _pendingPlacementObject;
	private Node3D? _photoParent;
	private IGameObject? _pendingLandPurchaseObject;
	private Vector2I? _landPurchaseAnchor;
	private CursorAnimation? _cursorNormal;
	private CursorAnimation? _cursorNoPlace;
	private CursorAnimation? _cursorErase;
	private CursorAnimation? _cursorCamera;
	private CursorAnimation? _cursorQueue;
	private CursorAnimation? _cursorPath;
	private CursorAnimation? _cursorPathEnd;
	// The stroke starts from an existing path or joins one.
	private bool _onPath, _lastOnPath;
	private TerrainCursorTool _lastCursorToolState = TerrainCursorTool.Pointer;
	private bool _lastPlacementValidState = true;
	private CursorAnimation? _activeCursorAnimation;
	private int _activeCursorFrame;
	private double _cursorFrameTimer;

	public void Init( GameUiContext context, IncBuildLayer buildLayer )
	{
		_context    = context;
		_buildLayer = buildLayer;
		Name = "ParkCursorController";
		ProcessMode = ProcessModeEnum.Always;

		EnsurePreviewRoot();

		LoadCursors();
		GameData.Changed += LoadCursors;

		var blueTexture = TpiLoader.LoadTexture( "generic/dynamic/textures/blue.tga" );
		_pathPreviewMaterial = BuildPreviewMaterial(
			blueTexture,
			rotate180: false,
			flipHorizontal: false );
		_pathPreviewInvalidMaterial = BuildPreviewMaterial(
			LevelLoader.MakeSolidColour( 214, 74, 74 ),
			rotate180: false,
			flipHorizontal: false );
		// The data's ground markers: m_link ties a queue to a path, m_end a path to a path.
		_queueLinkMaterial = BuildPreviewMaterial(
			TpiLoader.LoadTexture( "generic/dynamic/textures/m_link.fsh" ),
			rotate180: true,
			flipHorizontal: true );
		_pathJoinMaterial = BuildPreviewMaterial(
			TpiLoader.LoadTexture( "generic/dynamic/textures/m_end.fsh" ),
			rotate180: true,
			flipHorizontal: true );
		_deletePreviewMaterial = BuildPreviewMaterial(
			TpiLoader.LoadTexture( "generic/dynamic/textures/m_erase.fsh" ),
			rotate180: true,
			flipHorizontal: true );
		_objectPreviewMaterial = BuildPreviewMaterial( blueTexture, rotate180: false, flipHorizontal: false );
		_objectPreviewInvalidMaterial = BuildPreviewMaterial( LevelLoader.MakeSolidColour( 214, 74, 74 ), rotate180: false, flipHorizontal: false );
		_objectPreviewFrontTexture = TpiLoader.LoadTexture( "generic/dynamic/textures/m_front.tga" );
		_objectPreviewEnterTexture = TpiLoader.LoadTexture( "generic/dynamic/textures/m_enter.fsh" );
		_objectPreviewExitTexture = TpiLoader.LoadTexture( "generic/dynamic/textures/m_exit.fsh" );
		_objectPreviewInOutTexture = TpiLoader.LoadTexture( "generic/dynamic/textures/m_inout.fsh" );
	}

	private bool _repeatPlacement;
	private IGameObject? _afterConnection;
	internal bool DrawingPath => _tool == TerrainCursorTool.Path;
	internal bool ExtendingPath => DrawingPath && _pathAnchor.HasValue;

	internal void PlacePadPath()
	{
		if ( !DrawingPath || !ShouldProcessCursor() || _context.ParkCamera is not {} camera ) return;
		var centre = GetViewport().GetVisibleRect().GetCenter();
		if ( _context.Terrain.TryProjectMouseToTerrainTileWorld( camera, centre, out var tile, out _ ) )
			HandlePathClick( tile, pad: true );
	}

	internal bool Placing => _pendingPlacementObject?.Metadata != null;
	internal bool Repeating => _repeatPlacement;
	internal int PendingTurns => _pendingPlacementObject?.Metadata?.PlacementTurns ?? -1;
	internal bool Selecting => _tool == TerrainCursorTool.Pointer && !Placing &&
		_pendingLandPurchaseObject == null && _pendingStaffSlot == null && !HasNode( "PatrolEditor" );

	internal void CopyOrRepeat( Vector2 centre )
	{
		if ( Placing )
		{
			if ( _pendingPlacementObject!.Metadata!.IsSpecial || _photoParent != null ) return;
			_repeatPlacement = !_repeatPlacement;
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Toggle );
		}
		else if ( Selecting && ObjectInteractor.Pick( GetTree(), centre, o => o.IsVisibleInTree() )?.Target is {} target )
			PickUpCopy( target );
	}

	internal bool CancelPadTool()
	{
		if ( Selecting || HasNode( "PatrolEditor" ) ) return false;
		if ( ExtendingPath )
		{
			_pathAnchor = null;
			HidePreview();
			return true;
		}
		SetTool( TerrainCursorTool.Pointer );
		SelectionRestored?.Invoke();
		return true;
	}

	public void SetTool( TerrainCursorTool tool )
	{
		_repeatPlacement = false;
		if ( tool != TerrainCursorTool.ExitPath ) _afterConnection = null;
		EndRideConnection();
		_tool = tool;
		_pendingPlacementObject = null;
		_photoParent = null;
		_pendingLandPurchaseObject = null;
		CancelStaffPlacement();
		ClearAnchors();
		HidePreview();
		UpdateCursor( isPlacementValid: true );
	}

	/// <summary>Raised when the controller goes back to selection by itself, for the tool palette.</summary>
	public event System.Action? SelectionRestored;

	private bool _awayFromPark;

	// Coming back from the camcorder or the free camera always lands on the selection tool.
	private void RestoreSelectionAfterViews()
	{
		bool away = _context.CamcorderCamera?.Current == true || _context.ParkCamera?.IsFreeCam == true;
		if ( _awayFromPark && !away )
		{
			SetTool( TerrainCursorTool.Pointer );
			SelectionRestored?.Invoke();
		}
		_awayFromPark = away;
	}

	// W turns the object being placed by a quarter turn; the model, its tiles and its doors follow.
	internal void TurnPendingObject( int step = 1 )
	{
		if ( !Placing ) return;
		var pending = _pendingPlacementObject!;
		if ( IsTrackAddon ) return;
		_pendingPlacementObject = new TpiGameObject( pending.SubDir, pending.WadName, pending.WadPath,
			pending.Metadata!.Turned( pending.Metadata.PlacementTurns + step ) );
		HidePreview();
	}

	public void BeginObjectPlacement( IGameObject definition )
		=> BeginPlacement( definition, null );

	private bool IsTrackAddon => _context.Loader.IsWorldPark && _pendingPlacementObject?.Metadata?.Addon?.UpgradeType == 1;
	internal void BeginTrackAddon( Node3D ride, IGameObject definition ) => BeginPlacement( definition, ride );

	internal bool BeginPhotoBooth( Node3D ride )
	{
		if ( _context.Loader.PhotoBoothUpgrade( ride ) is not { } definition ||
			!CanSelectFromCatalogue( definition ) ) return false;
		BeginPlacement( definition, ride );
		return true;
	}

	private void BeginPlacement( IGameObject definition, Node3D? photoParent )
	{
		if ( definition.Metadata?.IsPhotoBooth == true && photoParent == null ) return;
		_repeatPlacement = false;
		_afterConnection = null;
		if ( definition.Metadata == null && !IsLandPurchaseDefinition( definition ) )
			return;

		EndRideConnection();
		CancelStaffPlacement();
		_photoParent = photoParent;
		if ( IsLandPurchaseDefinition( definition ) || _context.Loader.IsWorldPark && IsLandClearingDefinition( definition ) )
		{
			_tool = TerrainCursorTool.Pointer;
			_pendingPlacementObject = null;
			_pendingLandPurchaseObject = definition;
			ClearAnchors();
			HidePreview();
			return;
		}

		_tool = TerrainCursorTool.Pointer;
		_pendingLandPurchaseObject = null;
		_pendingPlacementObject = definition;
		ClearAnchors();
		HidePreview();
	}

	public override void _Process( double delta )
	{
		EnsurePreviewRoot();
		AdvanceCursorAnimation( delta );
		FlashUnfinishedQueues( delta );
		SyncRideOpenings();
		RestoreSelectionAfterViews();

		if ( !ShouldProcessCursor() )
		{
			HidePreview();
			return;
		}

		if ( IsPointerOverBlockingUi() )
		{
			HidePreview();
			return;
		}

		if ( !TryGetHoveredTile( out var hoveredTile, out _ ) )
		{
			HidePreview();
			return;
		}

		if ( _pendingStaffSlot != null )
		{
			bool canStand = _context.Terrain.CanStandStaff( hoveredTile );
			SyncPreview( new[] { hoveredTile }, PreviewKind.Path, canStand );
			UpdateCursor( canStand );
			return;
		}

		if ( _pendingPlacementObject?.Metadata != null )
		{
			if ( IsTrackAddon )
			{
				var offer = _context.Loader.PlanTrackAddon( _photoParent, _pendingPlacementObject, hoveredTile );
				if ( offer != null )
					SyncObjectPreview( BuildObjectFootprint( offer.Definition.Metadata!, offer.Anchor ), true );
				else
					SyncPreview( new[] { hoveredTile }, PreviewKind.Path, false );
				UpdateCursor( offer != null );
				return;
			}
			bool inRange = !_pendingPlacementObject.Metadata.IsPhotoBooth || _context.Loader.CanPlacePhotoBooth( _photoParent, hoveredTile );
			hoveredTile = CentredAnchor( _pendingPlacementObject.Metadata, hoveredTile );
			var previewTiles = BuildObjectFootprint( _pendingPlacementObject.Metadata, hoveredTile );
			var track = _context.Loader.CoasterPlan( _pendingPlacementObject.Metadata, hoveredTile );
			bool canPlace = inRange && _context.Terrain.CanPlaceObject( _pendingPlacementObject.Metadata, hoveredTile.X, hoveredTile.Y ) &&
				WorldRideDoorsFit( _pendingPlacementObject.Metadata, hoveredTile ) &&
				_context.Terrain.CanReserve( track.Cells ) &&
				CanAfford( ParkFinance.CataloguePrice( _pendingPlacementObject.Metadata ) + track.Cost );
			if ( canPlace && _context.Loader.IsWorldKart( _pendingPlacementObject.Metadata ) )
				canPlace = CanStartStationQueue( _pendingPlacementObject.Metadata, hoveredTile ) &&
					_context.Loader.CanDraftWorldKart( _pendingPlacementObject.Metadata, hoveredTile );
			previewTiles.AddRange( track.Cells.Select( cell => new ObjectPreviewTile( cell, ObjectPreviewVisual.Footprint, 0 ) ) );
			// The arrows can cover support cells. Add them last, after all reservation checks.
			if ( canPlace && !_context.Loader.IsWorldPark && _pendingPlacementObject.Metadata.Bumper?.WhichTrackType == 3 )
				foreach ( var arrow in PlacementValidator.CoasterArrows( _pendingPlacementObject.Metadata, hoveredTile.X, hoveredTile.Y ) )
					previewTiles.Add( new( new Vector2I( arrow.TileX, arrow.TileY ), ObjectPreviewVisual.TrackDirection, arrow.QuarterTurns ) );
			SyncObjectPreview( previewTiles, canPlace );
			UpdateCursor( canPlace );
			return;
		}

		if ( _pendingLandPurchaseObject != null )
		{
			var corner = _landPurchaseAnchor ?? hoveredTile;
			if ( IsLandClearingDefinition( _pendingLandPurchaseObject ) )
			{
				SyncPreview( BuildRectangleEdge( corner, hoveredTile ), PreviewKind.Delete );
				UpdateCursor( true );
				return;
			}
			// The first corner is free; the rectangle shows whether it can be bought.
			bool canPurchase = _landPurchaseAnchor == null || _context.Loader.CanBuyLand( corner, hoveredTile );
			SyncPreview( _context.Loader.LandRectangle( corner, hoveredTile ), PreviewKind.Path, canPurchase );
			UpdateCursor( canPurchase );
			return;
		}

		if ( _tool is not (TerrainCursorTool.Path or TerrainCursorTool.ExitPath) )
			_onPath = false;

		switch ( _tool )
		{
			case TerrainCursorTool.Path:
				var pathTiles =
					_pathAnchor.HasValue
						? BuildOrthogonalPath( _pathAnchor.Value, hoveredTile, disableLPositioning: true )
						: BuildOrthogonalPath( hoveredTile, hoveredTile, disableLPositioning: true );
				if ( GamepadControls.GridActive && pathTiles.Count == 1 && _pathAnchor == hoveredTile )
					HidePreview();
				else SyncPathPreview( pathTiles );
				break;
			case TerrainCursorTool.Queue:
				ProcessQueuePreview( hoveredTile );
				break;
			case TerrainCursorTool.ExitPath:
				ProcessExitPreview( hoveredTile );
				break;
			case TerrainCursorTool.Delete:
				SyncDeletePreview( _deleteAnchor ?? hoveredTile, hoveredTile );
				break;
			// With a pad there is no pointer: the square is the cursor.
			case TerrainCursorTool.Pointer when GamepadControls.GridActive:
				SyncPreview( new[] { hoveredTile }, PreviewKind.Path, true );
				break;
			default:
				HidePreview();
				break;
		}
	}

	public override void _UnhandledInput( InputEvent ev )
	{
		if ( !ShouldProcessCursor() )
			return;

		if ( ev is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape )
		{
			if ( _tool is TerrainCursorTool.Queue or TerrainCursorTool.ExitPath )
			{
				LeaveRideConnection();
				GetViewport()?.SetInputAsHandled();
				return;
			}
			// Cancelling a candidate must not also open the pause menu over the park.
			if ( _pendingStaffSlot != null || _pendingPlacementObject != null || _pendingLandPurchaseObject != null )
				GetViewport()?.SetInputAsHandled();
			_pendingPlacementObject = null;
			_photoParent = null;
			_pendingLandPurchaseObject = null;
			CancelStaffPlacement();
			ClearAnchors();
			HidePreview();
			return;
		}

		if ( ev is InputEventKey { Pressed: true, Echo: false, Keycode: Key.W } && _pendingPlacementObject?.Metadata != null )
		{
			TurnPendingObject();
			GetViewport()?.SetInputAsHandled();
			return;
		}

		if ( ev is not InputEventMouseButton mouse || !mouse.Pressed )
			return;

		if ( mouse.ButtonIndex != MouseButton.Left || IsPointerOverBlockingUi() )
			return;

		if ( _tool == TerrainCursorTool.Pointer && _pendingStaffSlot == null &&
			 _pendingPlacementObject == null && _pendingLandPurchaseObject == null &&
			 HandleSelectionClick( mouse ) )
		{
			GetViewport()?.SetInputAsHandled();
			return;
		}

		if ( !TryGetHoveredTile( out var hoveredTile, out var worldPoint ) )
			return;

		if ( _pendingStaffSlot != null )
		{
			HandleStaffPlacementClick( hoveredTile );
			GetViewport()?.SetInputAsHandled();
			return;
		}

		if ( _pendingPlacementObject != null )
		{
			HandleObjectPlacementClick( hoveredTile );
			GetViewport()?.SetInputAsHandled();
			return;
		}

		if ( _pendingLandPurchaseObject != null )
		{
			HandleLandPurchaseClick( hoveredTile );
			GetViewport()?.SetInputAsHandled();
			return;
		}

		switch ( _tool )
		{
			case TerrainCursorTool.Queue:
				HandleQueueClick( hoveredTile );
				GetViewport()?.SetInputAsHandled();
				break;
			case TerrainCursorTool.ExitPath:
				HandleExitPathClick( hoveredTile );
				GetViewport()?.SetInputAsHandled();
				break;
			case TerrainCursorTool.Path:
				HandlePathClick( hoveredTile );
				GetViewport()?.SetInputAsHandled();
				break;
			case TerrainCursorTool.Delete:
				HandleDeleteClick( hoveredTile );
				GetViewport()?.SetInputAsHandled();
				break;
			case TerrainCursorTool.Camera:
				ActivateCamcorderAt( OutsideAttraction( hoveredTile, worldPoint ) );
				SetTool( TerrainCursorTool.Pointer );
				GetViewport()?.SetInputAsHandled();
				break;
		}
	}

	// A click on the selection tool: an unfinished queue goes on, anything else opens its
	// window. With Ctrl the object is picked up to build another one.
	private bool HandleSelectionClick( InputEventMouseButton mouse )
	{
		if ( mouse.CtrlPressed )
		{
			var source = ObjectInteractor.Pick( GetTree(), mouse.Position, o => CopyOf( o.Target ) != null );
			return source != null && PickUpCopy( source.Target! );
		}

		if ( TryGetHoveredTile( out var tile, out _ ) && TryResumeQueue( tile ) )
			return true;

		// A person stands in front of whatever is behind them.
		if ( _context.Loader.Visitors?.PickAt( _context.ParkCamera!, mouse.Position ) is { } visitor &&
			 _context.Loader.GetParent().FindChild( "IncUi", true, false ) is IncUi ui )
		{
			ui.Build.ShowVisitor( visitor.Id );
			return true;
		}

		var clicked = ObjectInteractor.Pick( GetTree(), mouse.Position, o => o.HasWindow );
		clicked?.OpenWindow();
		return clicked != null;
	}

	// The catalogue object a placed one came from, turned as it stands, or null for scenery,
	// gates and anything else the park does not sell.
	private IGameObject? CopyOf( Node3D? root )
	{
		if ( root == null || _context.Loader.CatalogObject( root.GetMeta( "dbg_catalog_id", "" ).AsString() )
				is not { Metadata: { } info } definition || !LobbyProgress.InCatalogue( definition, _context.Loader ) )
			return null;
		int turns = _context.Terrain.PlacedTurns( root ) ?? info.PlacementTurns;
		return new TpiGameObject( definition.SubDir, definition.WadName, definition.WadPath, info.Turned( turns ) );
	}

	private bool PickUpCopy( Node3D root )
	{
		if ( CopyOf( root ) is not { } copy )
			return false;
		if ( CanSelectFromCatalogue( copy ) )
			BeginObjectPlacement( copy );
		else
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error );
		return true;
	}

	private bool ShouldProcessCursor()
	{
		return _context.ParkCamera != null &&
			   GodotObject.IsInstanceValid( _context.ParkCamera ) &&
			   _context.ParkCamera.Current &&
			   _context.CamcorderCamera?.Current != true;
	}

	private bool TryGetHoveredTile( out Vector2I mapCoord, out Vector3 worldCenter )
	{
		mapCoord = default;
		worldCenter = default;

		if ( _context.ParkCamera == null )
			return false;

		var viewport = GetViewport();
		if ( viewport == null )
			return false;

		var mousePos = GamepadControls.GridActive ? viewport.GetVisibleRect().GetCenter() : viewport.GetMousePosition();
		var visible = viewport.GetVisibleRect();
		if ( mousePos.X < 0f || mousePos.Y < 0f || mousePos.X > visible.Size.X || mousePos.Y > visible.Size.Y )
			return false;

		return _context.Terrain.TryProjectMouseToTerrainTileWorld( _context.ParkCamera, mousePos, out mapCoord, out worldCenter );
	}

	private bool IsPointerOverBlockingUi()
	{
		var hovered = GetViewport()?.GuiGetHoveredControl();
		if ( hovered == null )
			return false;

		return hovered.MouseFilter switch
		{
			Control.MouseFilterEnum.Stop => true,
			_ => false,
		};
	}

	private void HandlePathClick( Vector2I hoveredTile, bool pad = false )
	{
		if ( !_pathAnchor.HasValue && TryResumeQueue( hoveredTile ) ) return;
		var stroke = BuildOrthogonalPath( _pathAnchor ?? hoveredTile, hoveredTile, disableLPositioning: true );
		if ( !CanLayPath( stroke ) )
		{
			UiSoundPlayer.Play( _pathAnchor.HasValue ? UiSoundPlayer.UiSound.Error : UiSoundPlayer.UiSound.Error3 );
			SyncPathPreview( stroke );
			return;
		}
		// Mouse clicks mark the start and end. A on the pad commits immediately,
		// then continues from the last tile actually built, including snapped turns.
		if ( !pad && !_pathAnchor.HasValue )
		{
			_pathAnchor = hoveredTile;
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.LayPath );
			SyncPreview( stroke, PreviewKind.Path, true );
			return;
		}
		LayPaidPath( stroke );
		UiSoundPlayer.Play( UiSoundPlayer.UiSound.LayPath );
		_pathAnchor = pad ? stroke[^1] : null;
		HidePreview();
	}

	private void HandleDeleteClick( Vector2I hoveredTile )
	{
		if ( !_deleteAnchor.HasValue )
		{
			_deleteAnchor = hoveredTile;
			SyncDeletePreview( hoveredTile, hoveredTile );
			return;
		}

		Demolish( _deleteAnchor.Value, hoveredTile );
	}

	internal void Demolish( Vector2I start, Vector2I end )
	{
		var destroyed = _context.Terrain.DestroyPlacedContentInRect( start, end );
		if ( _context.Loader.Finance is { } finance && destroyed.Demolished is { } demolished )
			foreach ( var attraction in demolished )
				finance.RefundDemolition( attraction, _context.Loader.ParkTimeTicks );
		// An attraction going up drowns the tearing of paths: one sound only.
		if ( destroyed.RemovedAnyObjects )
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Bomb );
		else if ( destroyed.RemovedAnyPaths )
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.TearUp );
		_deleteAnchor = null;
		HidePreview();
	}

	private void HandleObjectPlacementClick( Vector2I cursor )
	{
		if ( _pendingPlacementObject?.Metadata == null )
			return;

		if ( IsTrackAddon )
		{
			if ( !_context.Loader.BuyTrackAddon( _photoParent, _pendingPlacementObject, cursor ) )
			{
				UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
				return;
			}
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.LayRide );
			SetTool( TerrainCursorTool.Pointer );
			SelectionRestored?.Invoke();
			return;
		}
		var hoveredTile = CentredAnchor( _pendingPlacementObject.Metadata, cursor );
		// A chosen track needs its pylon cells free and is paid with the ride.
		var plan = _context.Loader.CoasterPlan( _pendingPlacementObject.Metadata, hoveredTile );
		if ( (_pendingPlacementObject.Metadata.IsPhotoBooth && !_context.Loader.CanPlacePhotoBooth( _photoParent, cursor )) ||
			!_context.Terrain.CanPlaceObject( _pendingPlacementObject.Metadata, hoveredTile.X, hoveredTile.Y ) ||
			!WorldRideDoorsFit( _pendingPlacementObject.Metadata, hoveredTile ) ||
			!_context.Terrain.CanReserve( plan.Cells ) ||
			!CanAfford( ParkFinance.CataloguePrice( _pendingPlacementObject.Metadata ) + plan.Cost ) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			return;
		}
		if ( _context.Loader.IsWorldKart( _pendingPlacementObject.Metadata ) )
		{
			if ( !CanStartStationQueue( _pendingPlacementObject.Metadata, hoveredTile ) ||
				!_context.Loader.CanDraftWorldKart( _pendingPlacementObject.Metadata, hoveredTile ) ||
				!_context.Loader.DraftWorldKart( this, _pendingPlacementObject, hoveredTile ) )
			{
				UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
				return;
			}
			SetTool( TerrainCursorTool.Pointer );
			return;
		}
		var placedNode = _context.Loader.SpawnPlacedCatalogObject( _pendingPlacementObject, hoveredTile );
		if ( placedNode == null )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			return;
		}

		if ( !_context.Terrain.PlaceObjectFootprint( _pendingPlacementObject.Metadata, hoveredTile.X, hoveredTile.Y ) )
		{
			placedNode.QueueFree();
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			return;
		}

		_context.Terrain.RegisterPlacedObject( placedNode, _pendingPlacementObject.Metadata, hoveredTile.X, hoveredTile.Y );
		if ( _photoParent != null ) _context.Loader.LinkPhotoBooth( hoveredTile, _photoParent );
		var placedInfo = _pendingPlacementObject.Metadata;
		_context.Loader.Finance?.PayObject( _pendingPlacementObject.Metadata );
		if ( _context.Loader.BuildChosenCoaster( placedNode, placedInfo.Id, hoveredTile, placedInfo.PlacementTurns ) )
		{
			_context.Terrain.Reserve( hoveredTile, plan.Cells );
			_context.Loader.Finance?.Withdraw( plan.Cost );
		}
		bool queueStarted = PlaceObjectAttachmentPaths( _pendingPlacementObject.Metadata, hoveredTile );
		var (shapeWidth, shapeHeight) = PlacementValidator.GetShapeSize( _pendingPlacementObject.Metadata.Shape );
		if ( shapeWidth <= 0 )
			shapeWidth = 1;
		if ( shapeHeight <= 0 )
			shapeHeight = 1;

		if ( (shapeWidth == 1 && shapeHeight <= 2) || (shapeHeight == 1 && shapeWidth <= 2) )
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.LaySmall );
		else
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.LayRide );

		var next = _repeatPlacement && CanSelectFromCatalogue( _pendingPlacementObject ) ? _pendingPlacementObject : null;
		_pendingPlacementObject = null;
		_photoParent = null;
		HidePreview();
		void Connect()
		{
			if ( queueStarted )
			{
				BeginQueue( hoveredTile );
				_afterConnection = next;
			}
			else ResumeSeries( next );
		}

		// A track ride bought without a design has its track built before its queue.
		if ( _context.Loader.BuildOwnTrack && _context.Loader.IsTrackRide( placedInfo.Id ) )
		{
			var builder = new CoasterBuilder();
			AddChild( builder );
			builder.Start( _context.Loader, _context.Terrain, placedNode, placedInfo, hoveredTile, Connect );
		}
		else Connect();
	}

	private void ResumeSeries( IGameObject? next )
	{
		_repeatPlacement = false;
		if ( next == null || !CanSelectFromCatalogue( next ) ) return;
		BeginObjectPlacement( next );
		_repeatPlacement = true;
	}

	private bool CanAfford( int cost ) => _context.Loader.Finance?.CanAfford( cost ) ?? true;

	/// <summary>The catalogue only hands out objects the park can pay for (0057fb10).</summary>
	public bool CanSelectFromCatalogue( IGameObject definition )
		=> definition.Metadata is not { } info || CanAfford( ParkFinance.CataloguePrice( info ) );

	private int PathCost( IReadOnlyList<Vector2I> tiles )
		=> _context.Loader.Finance is { } finance
			? _context.Terrain.CountNewPathTiles( tiles ) * finance.Tuning.Costs.PathCell : 0;

	// A stroke the park cannot pay in full is refused as a whole (0065e170).
	private bool CanLayPath( IReadOnlyList<Vector2I> tiles )
		=> _context.Terrain.CanPlacePathTiles( tiles ) && CanAfford( PathCost( tiles ) );

	private void LayPaidPath( IReadOnlyList<Vector2I> tiles )
	{
		int fresh = _context.Terrain.CountNewPathTiles( tiles );
		_context.Terrain.PlacePathTiles( tiles );
		if ( _context.Loader.Finance is { } finance )
			finance.PayTiles( fresh, finance.Tuning.Costs.PathCell );
	}

	private void HandleLandPurchaseClick( Vector2I hoveredTile )
	{
		if ( _landPurchaseAnchor is not { } corner )
		{
			_landPurchaseAnchor = hoveredTile;
			return;
		}

		if ( _pendingLandPurchaseObject != null && IsLandClearingDefinition( _pendingLandPurchaseObject ) )
		{
			if ( _context.Terrain is ParkTerrainRuntime terrain )
			{
				var cleared = terrain.ClearWorldLand( corner, hoveredTile );
				if ( cleared.Objects > 0 ) UiSoundPlayer.Play( UiSoundPlayer.UiSound.Bomb );
				else if ( cleared.Paths > 0 ) UiSoundPlayer.Play( UiSoundPlayer.UiSound.TearUp );
			}
			_landPurchaseAnchor = null;
			HidePreview();
			return;
		}

		if ( !_context.Loader.BuyLand( corner, hoveredTile ) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error );
			return;
		}

		UiSoundPlayer.Play( UiSoundPlayer.UiSound.LayPath );
		_landPurchaseAnchor = null;
		HidePreview();
	}

	// The walker cannot start inside a building or in the water: take the nearest free tile.
	private Vector3 OutsideAttraction( Vector2I tile, Vector3 worldPoint )
	{
		bool Taken( Vector2I at ) => _context.Terrain.TryGetObjectTop( at, out _ ) || _context.Terrain.IsWaterOrWall( at );
		if ( !Taken( tile ) )
			return worldPoint;

		for ( int ring = 1; ring <= 8; ring++ )
		for ( int y = -ring; y <= ring; y++ )
		for ( int x = -ring; x <= ring; x++ )
		{
			var next = tile + new Vector2I( x, y );
			if ( Mathf.Max( Mathf.Abs( x ), Mathf.Abs( y ) ) == ring && !Taken( next ) &&
				 _context.Terrain.TryGetTerrainTileWorldCenter( next.X, next.Y, out var centre ) )
				return centre;
		}

		return worldPoint;
	}

	private void ActivateCamcorderAt( Vector3 worldPoint )
	{
		if ( _context.CamcorderCamera == null || _context.ParkCamera == null )
			return;

		_context.CamcorderCamera.GroundPosition = worldPoint;
		_context.CamcorderCamera.Yaw = _context.ParkCamera.GlobalRotation.Y;
		_buildLayer.PlayCameraStaticTransition();
		_context.ParkCamera.Current = false;
		_context.CamcorderCamera.Current = true;
		_context.CamcorderCamera.IsActive = true;
		_buildLayer.SetBottomBarVisible( false );
		_context.CamcorderCamera.CamcorderExited -= OnCamcorderExited;
		_context.CamcorderCamera.CamcorderExited += OnCamcorderExited;
	}

	private void OnCamcorderExited()
	{
		if ( _context.CamcorderCamera == null || _context.ParkCamera == null )
			return;

		_context.CamcorderCamera.CamcorderExited -= OnCamcorderExited;
		_buildLayer.PlayCameraStaticTransition();
		_buildLayer.SetBottomBarVisible( true );
		_context.CamcorderCamera.Current = false;
		_context.ParkCamera.Current = true;
		_context.CamcorderCamera.IsActive = false;
	}

	private void EnsurePreviewRoot()
	{
		var sceneRoot = _context.Terrain.SceneRoot;
		if ( _previewRoot != null && GodotObject.IsInstanceValid( _previewRoot ) )
		{
			if ( _previewRoot.GetParent() == sceneRoot )
				return;
			_previewRoot.QueueFree();
		}

		_previewTiles.Clear();
		_previewMeshes.Clear();
		_queueMarkers.Clear();
		_previewRoot = new Node3D { Name = "cursor_preview" };
		sceneRoot.AddChild( _previewRoot );
	}

	private void SyncPathPreview( IReadOnlyList<Vector2I> stroke )
	{
		SyncStrokePreview( stroke, length => _context.Terrain.CanPlacePathTiles( new[] { stroke[length - 1] } ) &&
			CanAfford( PathCost( System.Linq.Enumerable.ToList( System.Linq.Enumerable.Take( stroke, length ) ) ) ) );

		_onPath = JoinsPath( stroke );
		// A path drawn up to the open end of a queue ties that queue.
		if ( stroke.Count > 1 && TouchesOpenQueue( stroke[^1] ) )
			MarkTile( stroke[^1], _queueLinkMaterial );
		else if ( _onPath )
			MarkTile( stroke[^1], _pathJoinMaterial );
		UpdateCursor( _lastPlacementValidState );
	}

	private void MarkTile( Vector2I tile, ShaderMaterial marker )
	{
		if ( _previewTiles.TryGetValue( tile, out var preview ) && GodotObject.IsInstanceValid( preview ) )
			preview.SetSurfaceOverrideMaterial( 0, marker );
	}

	private bool TouchesOpenQueue( Vector2I tile )
		=> System.Linq.Enumerable.Any( _context.Terrain.UnfinishedQueues(),
			queue => System.Math.Abs( queue.Item2.X - tile.X ) + System.Math.Abs( queue.Item2.Y - tile.Y ) <= 1 );

	// The stroke ends on an existing path: laying it there connects the two. A path beside
	// the end does not count.
	private bool JoinsPath( IReadOnlyList<Vector2I> stroke )
		=> stroke.Count > 0 && _context.Terrain.IsNormalPath( stroke[^1] );

	// Blue up to the first obstacle of the stroke, red from there on.
	private void SyncStrokePreview( IReadOnlyList<Vector2I> stroke, System.Func<int, bool> isValidUpTo )
	{
		int valid = 0;
		while ( valid < stroke.Count && isValidUpTo( valid + 1 ) )
			valid++;

		SyncPreview( stroke, PreviewKind.Path );
		for ( int i = valid; i < stroke.Count; i++ )
			if ( _previewTiles.TryGetValue( stroke[i], out var tile ) && GodotObject.IsInstanceValid( tile ) )
				tile.SetSurfaceOverrideMaterial( 0, _pathPreviewInvalidMaterial );
	}

	// The outline of the dragged rectangle, plus everything it takes with it.
	private void SyncDeletePreview( Vector2I from, Vector2I to )
	{
		var tiles = BuildRectangleEdge( from, to );
		tiles.AddRange( _context.Terrain.DemolitionExtras( from, to ) );
		SyncPreview( tiles, PreviewKind.Delete );
	}

	private void SyncPreview( IReadOnlyList<Vector2I> tiles, PreviewKind kind, bool isValid = true )
	{
		EnsurePreviewRoot();
		var active = new HashSet<Vector2I>( tiles );
		foreach ( var coord in active )
		{
			if ( !TryGetPreviewCentre( coord, out var worldCenter ) )
				continue;

			if ( !_previewTiles.TryGetValue( coord, out var tile ) || !GodotObject.IsInstanceValid( tile ) )
			{
				tile = new MeshInstance3D
				{
					Name = $"preview_{coord.X}_{coord.Y}",
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				};
				tile.SetMeta( "dbg_ignore_interactor", true );
				_previewRoot.AddChild( tile );
				_previewTiles[coord] = tile;
			}

			tile.Visible = true;
			PlacePreviewTile( tile, coord, worldCenter );
			tile.SetSurfaceOverrideMaterial( 0, ResolvePreviewMaterial( kind, isValid ) );
		}

		foreach ( var (coord, tile) in _previewTiles )
		{
			if ( GodotObject.IsInstanceValid( tile ) )
				tile.Visible = active.Contains( coord );
		}
	}

	private bool TryGetPreviewCentre( Vector2I coord, out Vector3 centre )
		=> _context.Terrain.TryGetTerrainTileWorldCenter( coord.X, coord.Y, out centre )
			|| _context.Loader.TryGetTileGround( coord, out centre );

	// Over an attraction, a cliff, a bank or the fence the selector lies on top
	// instead of hiding underneath.
	private void PlacePreviewTile( MeshInstance3D tile, Vector2I coord, Vector3 worldCenter )
	{
		bool raised = _context.Terrain.TryGetObjectTop( coord, out float top );
		if ( _context.Loader.TryGetSceneryTop( coord, out float scenery ) && (!raised || scenery > top) )
		{
			raised = true;
			top = scenery;
		}

		tile.Mesh = raised ? _raisedPreviewMesh ??= BuildPreviewMesh( null ) : GetOrCreatePreviewMesh( coord, worldCenter );
		tile.GlobalPosition = raised ? new Vector3( worldCenter.X, top, worldCenter.Z ) : worldCenter;
	}

	private void SyncObjectPreview( IReadOnlyList<ObjectPreviewTile> tiles, bool canPlace )
	{
		EnsurePreviewRoot();
		var active = new HashSet<Vector2I>();
		foreach ( var preview in tiles )
		{
			active.Add( preview.Coord );
			if ( !TryGetPreviewCentre( preview.Coord, out var worldCenter ) )
				continue;

			if ( !_previewTiles.TryGetValue( preview.Coord, out var tile ) || !GodotObject.IsInstanceValid( tile ) )
			{
				tile = new MeshInstance3D
				{
					Name = $"preview_{preview.Coord.X}_{preview.Coord.Y}",
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				};
				tile.SetMeta( "dbg_ignore_interactor", true );
				_previewRoot.AddChild( tile );
				_previewTiles[preview.Coord] = tile;
			}

			tile.Visible = true;
			PlacePreviewTile( tile, preview.Coord, worldCenter );
			tile.SetSurfaceOverrideMaterial( 0, ResolveObjectPreviewMaterial( preview.Visual, preview.RotationTurns, canPlace ) );
		}

		foreach ( var (coord, tile) in _previewTiles )
		{
			if ( GodotObject.IsInstanceValid( tile ) )
				tile.Visible = active.Contains( coord );
		}
	}

	private void HidePreview()
	{
		foreach ( var tile in _previewTiles.Values )
		{
			if ( GodotObject.IsInstanceValid( tile ) )
				tile.Visible = false;
		}
	}

	private void ClearAnchors()
	{
		_landPurchaseAnchor = null;
		_pathAnchor = null;
		_deleteAnchor = null;
	}

	private ShaderMaterial ResolvePreviewMaterial( PreviewKind kind, bool isValid )
	{
		if ( !isValid && kind != PreviewKind.Delete )
			return _pathPreviewInvalidMaterial;

		return kind switch
		{
			PreviewKind.Delete => _deletePreviewMaterial,
			_ => _pathPreviewMaterial,
		};
	}

	private ShaderMaterial ResolveObjectPreviewMaterial( ObjectPreviewVisual visual, int rotationTurns, bool canPlace )
	{
		if ( !canPlace )
			return _objectPreviewInvalidMaterial;

		if ( visual == ObjectPreviewVisual.Footprint )
			return _objectPreviewMaterial;

		var normalizedTurns = NormalizeQuarterTurns( rotationTurns );
		var key = (visual, normalizedTurns);
		if ( _objectPreviewVariantMaterials.TryGetValue( key, out var cached ) )
			return cached;

		var texture = visual switch
		{
			ObjectPreviewVisual.Front => _objectPreviewFrontTexture,
			ObjectPreviewVisual.Enter => _objectPreviewEnterTexture,
			ObjectPreviewVisual.Exit => _objectPreviewExitTexture,
			ObjectPreviewVisual.InOut => _objectPreviewInOutTexture,
			ObjectPreviewVisual.TrackDirection => _trackDirectionTexture ??= TpiLoader.LoadTexture( "generic/dynamic/textures/m_direct.fsh" ),
			_ => null,
		};

		bool rotate180 =
			visual == ObjectPreviewVisual.Front ||
			visual == ObjectPreviewVisual.Enter ||
			visual == ObjectPreviewVisual.InOut;
		cached = BuildPreviewMaterial( texture, rotate180: rotate180, flipHorizontal: false, rotateQuarterTurns: normalizedTurns );
		if ( visual == ObjectPreviewVisual.TrackDirection && texture != null )
			cached.ResourceName = "m_direct";
		_objectPreviewVariantMaterials[key] = cached;
		return cached;
	}

	// Objects are anchored on a corner tile: put their middle under the cursor instead,
	// so that they turn in place.
	private static Vector2I CentredAnchor( TpiObjectInfo obj, Vector2I cursor )
	{
		var cells = PlacementValidator.GetPlacedShapeCells( obj, 0, 0 );
		if ( cells.Count == 0 )
			return cursor;
		return cursor - new Vector2I( (cells.Min( c => c.TileX ) + cells.Max( c => c.TileX )) / 2,
			(cells.Min( c => c.TileY ) + cells.Max( c => c.TileY )) / 2 );
	}

	private static List<ObjectPreviewTile> BuildObjectFootprint( TpiObjectInfo obj, Vector2I anchor )
	{
		var cells = PlacementValidator.GetPlacedShapeCells( obj, anchor.X, anchor.Y );
		if ( cells.Count == 0 )
			return new List<ObjectPreviewTile> { new( anchor, ObjectPreviewVisual.Footprint, 0 ) };

		var result = new Dictionary<Vector2I, ObjectPreviewTile>();
		int minX = int.MaxValue;
		int maxX = int.MinValue;
		int minY = int.MaxValue;
		int maxY = int.MinValue;

		foreach ( var cell in cells )
		{
			var coord = new Vector2I( cell.TileX, cell.TileY );
			result[coord] = new ObjectPreviewTile( coord, ObjectPreviewVisual.Footprint, 0 );
			minX = Mathf.Min( minX, coord.X );
			maxX = Mathf.Max( maxX, coord.X );
			minY = Mathf.Min( minY, coord.Y );
			maxY = Mathf.Max( maxY, coord.Y );
		}

		var edgeStates = new Dictionary<PlacementEdge, EdgePreviewEdgeState>();
		foreach ( var cell in cells )
		{
			if ( !TryResolveMarkerEdge( cell, obj.PlacementTurns, out var edge, out bool isEntrance, out bool isExit ) )
				continue;

			if ( !edgeStates.TryGetValue( edge, out var state ) )
			{
				state = new EdgePreviewEdgeState();
				edgeStates[edge] = state;
			}
			state.AddConnector( edge, cell, isEntrance, isExit );
		}

		foreach ( var (edge, state) in edgeStates )
		{
			int rotationTurns = GetEdgeRotationTurns( edge );
			if ( state.HasEntrance )
			{
				foreach ( var coord in EnumerateEdgeFootprintCoords( cells, edge, minX, maxX, minY, maxY ) )
					result[coord] = new ObjectPreviewTile( coord, ObjectPreviewVisual.Front, rotationTurns );
			}

			bool useInOutForEntranceOnlyPair = state.HasEntrance && !state.HasExit && state.Markers.Count == 2;
			foreach ( var marker in state.Markers )
			{
				var markerCoord = BuildExternalMarkerCoord( edge, marker.AxisCoord, minX, maxX, minY, maxY );
				var visual = useInOutForEntranceOnlyPair
					? ObjectPreviewVisual.InOut
					: marker.HasEntrance && marker.HasExit
					? ObjectPreviewVisual.InOut
					: marker.HasEntrance
						? ObjectPreviewVisual.Enter
						: ObjectPreviewVisual.Exit;
				result[markerCoord] = new ObjectPreviewTile( markerCoord, visual, rotationTurns );
			}
		}

		return new List<ObjectPreviewTile>( result.Values );
	}

	private static List<Vector2I> BuildOrthogonalPath( Vector2I start, Vector2I end, bool disableLPositioning = false )
	{
		var result = new List<Vector2I>();
		int x = start.X;
		int y = start.Y;
		result.Add( new Vector2I( x, y ) );

		if ( disableLPositioning && x != end.X && y != end.Y )
		{
			if ( System.Math.Abs( end.X - x ) >= System.Math.Abs( end.Y - y ) )
			{
				while ( x != end.X )
				{
					x += end.X > x ? 1 : -1;
					result.Add( new Vector2I( x, y ) );
				}
			}
			else
			{
				while ( y != end.Y )
				{
					y += end.Y > y ? 1 : -1;
					result.Add( new Vector2I( x, y ) );
				}
			}
			return result;
		}

		while ( x != end.X )
		{
			x += end.X > x ? 1 : -1;
			result.Add( new Vector2I( x, y ) );
		}

		while ( y != end.Y )
		{
			y += end.Y > y ? 1 : -1;
			result.Add( new Vector2I( x, y ) );
		}

		return result;
	}

	private static List<Vector2I> BuildRectangleEdge( Vector2I a, Vector2I b )
	{
		int minX = Mathf.Min( a.X, b.X );
		int maxX = Mathf.Max( a.X, b.X );
		int minY = Mathf.Min( a.Y, b.Y );
		int maxY = Mathf.Max( a.Y, b.Y );
		var result = new List<Vector2I>();

		for ( int x = minX; x <= maxX; x++ )
		{
			result.Add( new Vector2I( x, minY ) );
			if ( maxY != minY )
				result.Add( new Vector2I( x, maxY ) );
		}

		for ( int y = minY + 1; y < maxY; y++ )
		{
			result.Add( new Vector2I( minX, y ) );
			if ( maxX != minX )
				result.Add( new Vector2I( maxX, y ) );
		}

		return result;
	}

	private static List<Vector2I> BuildRectangleFill( Vector2I a, Vector2I b )
	{
		int minX = Mathf.Min( a.X, b.X );
		int maxX = Mathf.Max( a.X, b.X );
		int minY = Mathf.Min( a.Y, b.Y );
		int maxY = Mathf.Max( a.Y, b.Y );
		var result = new List<Vector2I>();

		for ( int y = minY; y <= maxY; y++ )
		for ( int x = minX; x <= maxX; x++ )
			result.Add( new Vector2I( x, y ) );

		return result;
	}

	internal static bool IsLandClearingDefinition( IGameObject definition )
		=> definition.Metadata?.Id == 102 &&
			definition.SubDir.Equals( "features", StringComparison.OrdinalIgnoreCase ) &&
			definition.WadName.Equals( "groundc", StringComparison.OrdinalIgnoreCase );

	internal static bool IsLandPurchaseDefinition( IGameObject definition )
	{
		return definition.SubDir.Equals( "features", System.StringComparison.OrdinalIgnoreCase ) &&
			   definition.WadName.Equals( "ground", System.StringComparison.OrdinalIgnoreCase );
	}

	private Mesh GetOrCreatePreviewMesh( Vector2I coord, Vector3 worldCenter )
	{
		if ( _previewMeshes.TryGetValue( coord, out var cached ) )
			return cached;

		var mesh = BuildPreviewMesh( worldCenter );
		_previewMeshes[coord] = mesh;
		return mesh;
	}

	// Follows the ground around worldCenter, or is flat when there is none.
	private ArrayMesh BuildPreviewMesh( Vector3? worldCenter )
	{
		const float half = TileGrid.TileWorldSize * 0.5f;
		float y00 = GetPreviewVertexYOffset( worldCenter, -half, half );
		float y10 = GetPreviewVertexYOffset( worldCenter, half, half );
		float y01 = GetPreviewVertexYOffset( worldCenter, -half, -half );
		float y11 = GetPreviewVertexYOffset( worldCenter, half, -half );
		var vertices = new[]
		{
			new Vector3( -half, y00,  half ),
			new Vector3(  half, y10,  half ),
			new Vector3( -half, y01, -half ),
			new Vector3(  half, y11, -half ),
		};
		var uvs = new[]
		{
			new Vector2( 0f, 0f ),
			new Vector2( 1f, 0f ),
			new Vector2( 0f, 1f ),
			new Vector2( 1f, 1f ),
		};
		var normals = new[] { Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up };
		var indices = new[] { 0, 1, 3, 0, 3, 2 };

		var arrays = new Godot.Collections.Array();
		arrays.Resize( (int)Mesh.ArrayType.Max );
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.TexUV] = uvs;
		arrays[(int)Mesh.ArrayType.Normal] = normals;
		arrays[(int)Mesh.ArrayType.Index] = indices;

		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, arrays );
		return mesh;
	}

	private float GetPreviewVertexYOffset( Vector3? ground, float localX, float localZ )
	{
		if ( ground is not { } worldCenter )
			return PreviewLiftY;

		float worldX = worldCenter.X + localX;
		float worldZ = worldCenter.Z + localZ;
		if ( _context.Loader.TryGetTerrainHeightAtWorldXZ( worldX, worldZ, out float terrainY ) )
			return ( terrainY - worldCenter.Y ) + PreviewLiftY;

		return PreviewLiftY;
	}

	private static bool TryResolveMarkerEdge(
		PlacementValidator.PlacedShapeCell cell,
		int turns,
		out PlacementEdge edge,
		out bool isEntrance,
		out bool isExit )
	{
		isEntrance = cell.IsEntrance;
		isExit = cell.IsExit;
		if ( !isEntrance && !isExit )
		{
			edge = default;
			return false;
		}

		edge = cell.DoorStep( turns ) switch
		{
			(1, 0) => PlacementEdge.North,
			(-1, 0) => PlacementEdge.South,
			(0, 1) => PlacementEdge.East,
			(0, -1) => PlacementEdge.West,
			_ => throw new InvalidOperationException( "Door without an outside neighbour." ),
		};
		return true;
	}

	private static IEnumerable<Vector2I> EnumerateEdgeFootprintCoords(
		IReadOnlyList<PlacementValidator.PlacedShapeCell> cells,
		PlacementEdge edge,
		int minX,
		int maxX,
		int minY,
		int maxY )
	{
		foreach ( var cell in cells )
		{
			bool matches = edge switch
			{
				PlacementEdge.North => cell.TileX == maxX,
				PlacementEdge.South => cell.TileX == minX,
				PlacementEdge.West => cell.TileY == minY,
				PlacementEdge.East => cell.TileY == maxY,
				_ => false,
			};
			if ( matches )
				yield return new Vector2I( cell.TileX, cell.TileY );
		}
	}

	private static Vector2I BuildExternalMarkerCoord(
		PlacementEdge edge,
		int axisCoord,
		int minX,
		int maxX,
		int minY,
		int maxY )
	{
		return edge switch
		{
			PlacementEdge.North => new Vector2I( maxX + 1, axisCoord ),
			PlacementEdge.South => new Vector2I( minX - 1, axisCoord ),
			PlacementEdge.West => new Vector2I( axisCoord, minY - 1 ),
			PlacementEdge.East => new Vector2I( axisCoord, maxY + 1 ),
			_ => Vector2I.Zero,
		};
	}

	private static int GetMarkerAxisCoord( PlacementEdge edge, PlacementValidator.PlacedShapeCell cell )
	{
		return edge switch
		{
			PlacementEdge.North => cell.TileY,
			PlacementEdge.South => cell.TileY,
			PlacementEdge.West => cell.TileX,
			PlacementEdge.East => cell.TileX,
			_ => 0,
		};
	}

	private static int GetEdgeRotationTurns( PlacementEdge edge )
	{
		return edge switch
		{
			PlacementEdge.South => 0,
			PlacementEdge.West => 1,
			PlacementEdge.North => 2,
			PlacementEdge.East => 3,
			_ => 0,
		};
	}

	private static int NormalizeQuarterTurns( int turns )
	{
		int normalized = turns % 4;
		return normalized < 0 ? normalized + 4 : normalized;
	}

	private static ShaderMaterial BuildPreviewMaterial( Texture2D? texture, bool rotate180, bool flipHorizontal, int rotateQuarterTurns = 0 )
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>( "res://shaders/placement_preview.gdshader" ) };
		var resolvedTexture = texture ?? LevelLoader.MakeSolidColour( 255, 255, 255 );

		material.SetShaderParameter( "Color", resolvedTexture );
		material.SetShaderParameter( "TileBrightness", 1.0f );

		material.SetShaderParameter( "RotateTexture180", rotate180 );
		material.SetShaderParameter( "FlipTextureHorizontal", flipHorizontal );
		material.SetShaderParameter( "RotateQuarterTurns", NormalizeQuarterTurns( rotateQuarterTurns ) );
		// After the water, which is transparent too and would otherwise cover it.
		material.RenderPriority = 10;
		return material;
	}

	// Lays the path stubs of a new object. A ride's separate entrance starts a queue instead.
	internal static IEnumerable<Vector2I> CircuitDoorTiles( TpiObjectInfo info, Vector2I anchor )
		=> BuildObjectAttachmentMarkers( info, anchor ).Select( marker => marker.Coord );

	internal bool StartSpecialQueue( TpiObjectInfo info, Vector2I anchor )
		=> CanStartStationQueue( info, anchor ) && PlaceObjectAttachmentPaths( info, anchor );

	// World tp.exe 0052973a..005298c7 and 005299cb..00529a48 validate the
	// tiles immediately outside a queued ride. 005358b5 rejects a fence
	// even when all footprint cells are free. The player draws the rest later.
	private bool WorldRideDoorsFit( TpiObjectInfo info, Vector2I anchor )
	{
		if ( !_context.Loader.IsWorldPark || !info.HasQueue ) return true;
		return BuildObjectAttachmentMarkers( info, anchor ).TrueForAll(
			m => _context.Terrain.CanPlacePathTiles( new[] { m.Coord } ) );
	}

	internal bool CanStartStationQueue( TpiObjectInfo info, Vector2I anchor )
	{
		if ( _context.Terrain is not ParkTerrainRuntime terrain ) return false;
		var markers = BuildObjectAttachmentMarkers( info, anchor );
		return markers.Exists( m => m.HasEntrance && !m.HasExit ) &&
			markers.TrueForAll( m => m.HasEntrance ? terrain.CanLayQueue( m.Coord ) :
				terrain.IsNormalPath( m.Coord ) || terrain.CanPlacePathTiles( new[] { m.Coord } ) );
	}

	private bool PlaceObjectAttachmentPaths( TpiObjectInfo obj, Vector2I anchor )
	{
		var placements = new Dictionary<Vector2I, TerrainPathPlacement>();
		Vector2I? entrance = null, entranceDoor = null, exit = null;
		foreach ( var attachment in BuildObjectAttachmentMarkers( obj, anchor ) )
		{
			var direction = GetAttachmentConnectionDirection( attachment.Edge );
			if ( obj.HasQueue && attachment.HasEntrance && !attachment.HasExit && entrance == null )
			{
				entrance = attachment.Coord;
				entranceDoor = ParkTerrainRuntime.NeighbourTile( attachment.Coord, direction );
				continue;
			}
			if ( attachment.HasExit && !attachment.HasEntrance )
				exit ??= attachment.Coord;
			placements[attachment.Coord] = new TerrainPathPlacement(
				attachment.Coord,
				TerrainPathTileKind.Normal,
				obj.HasQueue ? direction : TerrainPathConnectionFlags.None );
		}

		if ( placements.Count > 0 )
			_context.Terrain.PlacePathTiles( new List<TerrainPathPlacement>( placements.Values ) );

		return entrance is { } cell && _context.Terrain.StartQueue( anchor, cell, entranceDoor!.Value, exit );
	}

	// A plain path's texture can face a building even when the path is
	// restored from a save or relaid later. Use the same rotated markers
	// as placement, independently of whether that path exists yet.
	internal static TerrainPathPlacement[] BuildingPathLinks( TpiObjectInfo obj, Vector2I anchor )
		=> obj.HasQueue ? [] : BuildObjectAttachmentMarkers( obj, anchor )
			.Select( marker => new TerrainPathPlacement( marker.Coord, TerrainPathTileKind.Normal,
				GetAttachmentConnectionDirection( marker.Edge ) ) ).ToArray();

	private static List<ObjectAttachmentMarker> BuildObjectAttachmentMarkers( TpiObjectInfo obj, Vector2I anchor )
	{
		var cells = PlacementValidator.GetPlacedShapeCells( obj, anchor.X, anchor.Y );
		var markers = new List<ObjectAttachmentMarker>();
		if ( cells.Count == 0 )
			return markers;

		int minX = int.MaxValue;
		int maxX = int.MinValue;
		int minY = int.MaxValue;
		int maxY = int.MinValue;
		foreach ( var cell in cells )
		{
			minX = Mathf.Min( minX, cell.TileX );
			maxX = Mathf.Max( maxX, cell.TileX );
			minY = Mathf.Min( minY, cell.TileY );
			maxY = Mathf.Max( maxY, cell.TileY );
		}

		var edgeStates = new Dictionary<PlacementEdge, EdgePreviewEdgeState>();
		foreach ( var cell in cells )
		{
			if ( !TryResolveMarkerEdge( cell, obj.PlacementTurns, out var edge, out bool isEntrance, out bool isExit ) )
				continue;

			if ( !edgeStates.TryGetValue( edge, out var state ) )
			{
				state = new EdgePreviewEdgeState();
				edgeStates[edge] = state;
			}

			state.AddConnector( edge, cell, isEntrance, isExit );
		}

		foreach ( var (edge, state) in edgeStates )
		{
			foreach ( var marker in state.Markers )
			{
				var markerCoord = BuildExternalMarkerCoord( edge, marker.AxisCoord, minX, maxX, minY, maxY );
					markers.Add( new ObjectAttachmentMarker( markerCoord, edge, marker.HasEntrance, marker.HasExit ) );
				}
			}

		return markers;
	}

	private sealed class EdgePreviewEdgeState
	{
		public bool HasEntrance { get; set; }
		public bool HasExit { get; set; }
		public List<EdgePreviewMarker> Markers { get; } = new();
		private readonly Dictionary<int, EdgePreviewMarker> _markersByAxis = new();

		public void AddConnector( PlacementEdge edge, PlacementValidator.PlacedShapeCell cell, bool isEntrance, bool isExit )
		{
			HasEntrance |= isEntrance;
			HasExit |= isExit;

			int axisCoord = GetMarkerAxisCoord( edge, cell );
			if ( !_markersByAxis.TryGetValue( axisCoord, out var marker ) )
			{
				marker = new EdgePreviewMarker( axisCoord );
				_markersByAxis[axisCoord] = marker;
				Markers.Add( marker );
			}

			marker.HasEntrance |= isEntrance;
			marker.HasExit |= isExit;
		}
	}

	private sealed class EdgePreviewMarker
	{
		public EdgePreviewMarker( int axisCoord ) => AxisCoord = axisCoord;

		public int AxisCoord { get; }
		public bool HasEntrance { get; set; }
		public bool HasExit { get; set; }
	}

	private static TerrainPathConnectionFlags GetAttachmentConnectionDirection( PlacementEdge edge )
	{
		return edge switch
		{
			PlacementEdge.North => TerrainPathConnectionFlags.East,
			PlacementEdge.South => TerrainPathConnectionFlags.West,
			PlacementEdge.West => TerrainPathConnectionFlags.South,
			PlacementEdge.East => TerrainPathConnectionFlags.North,
			_ => TerrainPathConnectionFlags.None,
		};
	}

	private void LoadCursors()
	{
		_cursorNormal = LoadCursorTexture( CURSOR_NORMAL, "normal" );
		_cursorNoPlace = LoadCursorTexture( CURSOR_NO_PLACE, "no-place" );
		_cursorErase = LoadCursorTexture( CURSOR_ERASE, "erase" );
		_cursorCamera = LoadCursorTexture( CURSOR_CAMERA, "camera" );
		_cursorQueue = LoadCursorTexture( CURSOR_QUEUE, "queue" );
		_cursorPath = LoadCursorTexture( CURSOR_PATH, "path" );
		_cursorPathEnd = LoadCursorTexture( CURSOR_PATH_END, "path end" );
	}

	private static CursorAnimation? LoadCursorTexture( string path, string label )
	{
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		if ( !fs.FileExists( path ) )
		{
			GD.Print( $"Custom cursor '{label}' not available at {path}, using fallback cursor shape" );
			return null;
		}

		var source = new Image();
		if ( source.LoadTgaFromBuffer( fs.ReadAllBytes( path ) ) != Error.Ok )
		{
			GD.Print( $"Custom cursor '{label}' could not be loaded from {path}, using fallback cursor shape" );
			return null;
		}

		if ( source.GetWidth() < CursorFrameCount || source.GetWidth() % CursorFrameCount != 0 )
		{
			GD.Print( $"Custom cursor '{label}' atlas at {path} has unexpected size {source.GetWidth()}x{source.GetHeight()}, using fallback cursor shape" );
			return null;
		}

		if ( source.GetFormat() != Image.Format.Rgba8 )
			source.Convert( Image.Format.Rgba8 );

		int frameWidth = source.GetWidth() / CursorFrameCount;
		var frames = new Texture2D[CursorFrameCount];
		for ( int frameIndex = 0; frameIndex < CursorFrameCount; frameIndex++ )
		{
			var frameImage = source.GetRegion( new Rect2I( frameIndex * frameWidth, 0, frameWidth, source.GetHeight() ) );
			ApplyCursorTransparencyKey( frameImage );
			if ( CursorScale > 1 )
				frameImage.Resize( frameImage.GetWidth() * CursorScale, frameImage.GetHeight() * CursorScale, Image.Interpolation.Nearest );
			frames[frameIndex] = ImageTexture.CreateFromImage( frameImage );
		}

		return new CursorAnimation( frames );
	}

	private static void ApplyCursorTransparencyKey( Image image )
	{
		for ( int y = 0; y < image.GetHeight(); y++ )
		{
			for ( int x = 0; x < image.GetWidth(); x++ )
			{
				var color = image.GetPixel( x, y );
				if ( IsCursorTransparencyKey( color ) )
					image.SetPixel( x, y, new Color( color.R, color.G, color.B, 0f ) );
			}
		}
	}

	private static bool IsCursorTransparencyKey( Color color )
	{
		int r = Mathf.RoundToInt( color.R * 255f );
		int g = Mathf.RoundToInt( color.G * 255f );
		int b = Mathf.RoundToInt( color.B * 255f );
		return r >= 248 && g <= 8 && b >= 248;
	}

	private void AdvanceCursorAnimation( double delta )
	{
		if ( _activeCursorAnimation == null || _activeCursorAnimation.Frames.Length <= 1 )
			return;

		_cursorFrameTimer += delta;
		if ( _cursorFrameTimer < CursorFrameDurationSeconds )
			return;

		int framesToAdvance = (int)( _cursorFrameTimer / CursorFrameDurationSeconds );
		_cursorFrameTimer -= framesToAdvance * CursorFrameDurationSeconds;
		_activeCursorFrame = ( _activeCursorFrame + framesToAdvance ) % _activeCursorAnimation.Frames.Length;
		ApplyActiveCursorFrame();
	}

	private void UpdateCursor( bool isPlacementValid = true )
	{
		// Only update if tool or placement validity changed
		if ( _lastCursorToolState == _tool && _lastPlacementValidState == isPlacementValid && _lastOnPath == _onPath )
			return;

		_lastCursorToolState = _tool;
		_lastPlacementValidState = isPlacementValid;
		_lastOnPath = _onPath;

		CursorAnimation? cursorAnimation = null;

		// Determine cursor based on tool and placement validity
		if ( !isPlacementValid && _tool != TerrainCursorTool.Pointer )
		{
			// Show "can't place" cursor when trying to place something invalid
			cursorAnimation = _cursorNoPlace;
			if ( cursorAnimation == null )
			{
				// Fallback to Godot's forbidden cursor
				ClearCustomCursor();
				Input.SetDefaultCursorShape( Input.CursorShape.Forbidden );
				return;
			}
		}
		else
		{
			// Show tool-specific cursor
			cursorAnimation = _tool switch
			{
				TerrainCursorTool.Delete => _cursorErase,
				TerrainCursorTool.Camera => _cursorCamera,
				TerrainCursorTool.Queue => _cursorQueue,
				TerrainCursorTool.Path or TerrainCursorTool.ExitPath => _onPath ? _cursorPathEnd : _cursorPath,
				_ => _cursorNormal,  // Pointer, Postcard
			};

			// If custom cursor not available, use built-in shapes
			if ( cursorAnimation == null )
			{
				ClearCustomCursor();
				Input.SetDefaultCursorShape( _tool switch
				{
					TerrainCursorTool.Delete => Input.CursorShape.Cross,
					TerrainCursorTool.Camera => Input.CursorShape.PointingHand,
					_ => Input.CursorShape.Arrow,
				} );
				return;
			}
		}

		_activeCursorAnimation = cursorAnimation;
		_activeCursorFrame = 0;
		_cursorFrameTimer = 0d;
		ApplyActiveCursorFrame();
	}

	private void ApplyActiveCursorFrame()
	{
		if ( _activeCursorAnimation == null || _activeCursorAnimation.Frames.Length == 0 )
			return;

		try
		{
			Input.SetDefaultCursorShape( Input.CursorShape.Arrow );
			Input.SetCustomMouseCursor( _activeCursorAnimation.Frames[_activeCursorFrame] );
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"Failed to set cursor: {ex.Message}" );
			ClearCustomCursor();
			Input.SetDefaultCursorShape( Input.CursorShape.Arrow );
		}
	}

	private static void ClearCustomCursor()
	{
		Input.SetCustomMouseCursor( null );
	}
}
