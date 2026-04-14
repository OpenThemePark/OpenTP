using Godot;
using System.Collections.Generic;

public partial class ParkCursorController : Node
{
	private enum PreviewKind
	{
		None,
		Path,
		Delete,
	}

	private const float PreviewLiftY = 2.5f;
	private const float PreviewHoverBrightness = 1.0f;
	private const float PreviewTileBrightness = 1.0f;
	private const float PreviewWaveAmplitude = 0.4f;
	private const float PreviewWaveFrequency = 5.25f;
	private static readonly Vector2 PreviewWaveDirection = new( 0.0f, 1.0f );

	private GameUiContext _context = null!;
	private ParkBuildHud _buildHud = null!;
	private TerrainCursorTool _tool = TerrainCursorTool.Pointer;
	private Node3D _previewRoot = null!;
	private Mesh _previewMesh = null!;
	private ShaderMaterial _pathPreviewMaterial = null!;
	private ShaderMaterial _deletePreviewMaterial = null!;
	private readonly Dictionary<Vector2I, MeshInstance3D> _previewTiles = new();
	private Vector2I? _pathAnchor;
	private Vector2I? _deleteAnchor;

	public void Init( GameUiContext context, ParkBuildHud buildHud )
	{
		_context = context;
		_buildHud = buildHud;
		Name = "ParkCursorController";
		ProcessMode = ProcessModeEnum.Always;

		_previewRoot = new Node3D { Name = "cursor_preview" };
		_context.Terrain.SceneRoot.AddChild( _previewRoot );

		_previewMesh = BuildPreviewMesh();
		_pathPreviewMaterial = BuildPreviewMaterial(
			TpiLoader.LoadTexture( "generic/dynamic/textures/blue.tga" ),
			rotate180: false,
			flipHorizontal: false );
		_deletePreviewMaterial = BuildPreviewMaterial(
			TpiLoader.LoadTexture( "generic/dynamic/textures/m_erase.fsh" ) ??
			TpiLoader.LoadTexture( "generic/dynamic/textures/lightblue.tga" ),
			rotate180: true,
			flipHorizontal: true );
	}

	public void SetTool( TerrainCursorTool tool )
	{
		_tool = tool;
		ClearAnchors();
		HidePreview();
	}

	public override void _Process( double delta )
	{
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

		switch ( _tool )
		{
			case TerrainCursorTool.Path:
				SyncPreview(
					_pathAnchor.HasValue
						? BuildOrthogonalPath( _pathAnchor.Value, hoveredTile )
						: BuildOrthogonalPath( hoveredTile, hoveredTile ),
					PreviewKind.Path );
				break;
			case TerrainCursorTool.Delete:
				SyncPreview(
					_deleteAnchor.HasValue
						? BuildRectangleEdge( _deleteAnchor.Value, hoveredTile )
						: BuildRectangleEdge( hoveredTile, hoveredTile ),
					PreviewKind.Delete );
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
			ClearAnchors();
			HidePreview();
			return;
		}

		if ( ev is not InputEventMouseButton mouse || !mouse.Pressed )
			return;

		if ( mouse.ButtonIndex == MouseButton.Right )
		{
			ClearAnchors();
			HidePreview();
			GetViewport()?.SetInputAsHandled();
			return;
		}

		if ( mouse.ButtonIndex != MouseButton.Left || IsPointerOverBlockingUi() )
			return;

		if ( !TryGetHoveredTile( out var hoveredTile, out var worldPoint ) )
			return;

		switch ( _tool )
		{
			case TerrainCursorTool.Path:
				HandlePathClick( hoveredTile );
				GetViewport()?.SetInputAsHandled();
				break;
			case TerrainCursorTool.Delete:
				HandleDeleteClick( hoveredTile );
				GetViewport()?.SetInputAsHandled();
				break;
			case TerrainCursorTool.Camera:
				ActivateCamcorderAt( worldPoint );
				SetTool( TerrainCursorTool.Pointer );
				GetViewport()?.SetInputAsHandled();
				break;
		}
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

		var mousePos = viewport.GetMousePosition();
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

	private void HandlePathClick( Vector2I hoveredTile )
	{
		if ( !_pathAnchor.HasValue )
		{
			_pathAnchor = hoveredTile;
			SyncPreview( BuildOrthogonalPath( hoveredTile, hoveredTile ), PreviewKind.Path );
			return;
		}

		var previewTiles = BuildOrthogonalPath( _pathAnchor.Value, hoveredTile );
		_context.Terrain.PlacePathTiles( previewTiles );
		_pathAnchor = null;
		HidePreview();
	}

	private void HandleDeleteClick( Vector2I hoveredTile )
	{
		if ( !_deleteAnchor.HasValue )
		{
			_deleteAnchor = hoveredTile;
			SyncPreview( BuildRectangleEdge( hoveredTile, hoveredTile ), PreviewKind.Delete );
			return;
		}

		_context.Terrain.DestroyPlacedContentInRect( _deleteAnchor.Value, hoveredTile );
		_deleteAnchor = null;
		HidePreview();
	}

	private void ActivateCamcorderAt( Vector3 worldPoint )
	{
		if ( _context.CamcorderCamera == null || _context.ParkCamera == null )
			return;

		_context.CamcorderCamera.GroundPosition = worldPoint;
		_context.CamcorderCamera.Yaw = _context.ParkCamera.GlobalRotation.Y;
		_context.ParkCamera.Current = false;
		_context.CamcorderCamera.Current = true;
		_context.CamcorderCamera.IsActive = true;
		_buildHud.SetBottomBarVisible( false );
		_context.CamcorderCamera.CamcorderExited -= OnCamcorderExited;
		_context.CamcorderCamera.CamcorderExited += OnCamcorderExited;
	}

	private void OnCamcorderExited()
	{
		if ( _context.CamcorderCamera == null || _context.ParkCamera == null )
			return;

		_context.CamcorderCamera.CamcorderExited -= OnCamcorderExited;
		_buildHud.SetBottomBarVisible( true );
		_context.CamcorderCamera.Current = false;
		_context.ParkCamera.Current = true;
		_context.CamcorderCamera.IsActive = false;
	}

	private void SyncPreview( IReadOnlyList<Vector2I> tiles, PreviewKind kind )
	{
		var active = new HashSet<Vector2I>( tiles );
		foreach ( var coord in active )
		{
			if ( !_context.Terrain.TryGetTerrainTileWorldCenter( coord.X, coord.Y, out var worldCenter ) )
				continue;

			if ( !_previewTiles.TryGetValue( coord, out var tile ) || !GodotObject.IsInstanceValid( tile ) )
			{
				tile = new MeshInstance3D
				{
					Name = $"preview_{coord.X}_{coord.Y}",
					Mesh = _previewMesh,
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				};
				tile.SetMeta( "dbg_ignore_interactor", true );
				_previewRoot.AddChild( tile );
				_previewTiles[coord] = tile;
			}

			tile.Visible = true;
			tile.GlobalPosition = worldCenter + Vector3.Up * PreviewLiftY;
			tile.SetSurfaceOverrideMaterial( 0, kind == PreviewKind.Delete ? _deletePreviewMaterial : _pathPreviewMaterial );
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
		_pathAnchor = null;
		_deleteAnchor = null;
	}

	private static List<Vector2I> BuildOrthogonalPath( Vector2I start, Vector2I end )
	{
		var result = new List<Vector2I>();
		int x = start.X;
		int y = start.Y;
		result.Add( new Vector2I( x, y ) );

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

	private static ArrayMesh BuildPreviewMesh()
	{
		const float half = TileGrid.TileWorldSize * 0.5f;
		var vertices = new[]
		{
			new Vector3( -half, 0f,  half ),
			new Vector3(  half, 0f,  half ),
			new Vector3( -half, 0f, -half ),
			new Vector3(  half, 0f, -half ),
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

	private static ShaderMaterial BuildPreviewMaterial( Texture2D? texture, bool rotate180, bool flipHorizontal )
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>( "res://shaders/terrain.gdshader" ) };
		if ( texture != null )
			material.SetShaderParameter( "Color", texture );
		material.SetShaderParameter( "Scroll", Vector2.Zero );
		material.SetShaderParameter( "RotateTexture180", rotate180 );
		material.SetShaderParameter( "FlipTextureHorizontal", flipHorizontal );
		material.SetShaderParameter( "HoverBrightness", PreviewHoverBrightness );
		material.SetShaderParameter( "TileBrightness", PreviewTileBrightness );
		material.SetShaderParameter( "WaveAmplitude", PreviewWaveAmplitude );
		material.SetShaderParameter( "WaveFrequency", PreviewWaveFrequency );
		material.SetShaderParameter( "WaveUseWorldSpace", true );
		material.SetShaderParameter( "WaveDirection", PreviewWaveDirection );
		return material;
	}
}
