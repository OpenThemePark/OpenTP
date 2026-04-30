using Godot;

public partial class DebugMenu
{
	private MeshInstance3D? _debugTileGridMesh;
	private StandardMaterial3D? _debugTileGridMaterial;
	private string _debugTileGridLevel = "";
	private const float DebugTileGridLift = 0.28f;

	private void SyncDebugTileGridVisibility()
	{
		bool shouldShow = _panel.Visible && _tileGridDebugCheck?.ButtonPressed == true;
		if ( !shouldShow )
		{
			HideDebugTileGrid();
			return;
		}

		EnsureDebugTileGrid();
		if ( _debugTileGridMesh != null && GodotObject.IsInstanceValid( _debugTileGridMesh ) )
			_debugTileGridMesh.Visible = true;
	}

	private void HideDebugTileGrid()
	{
		if ( _debugTileGridMesh != null && GodotObject.IsInstanceValid( _debugTileGridMesh ) )
			_debugTileGridMesh.Visible = false;
	}

	private void EnsureDebugTileGrid()
	{
		if ( _debugTileGridMesh != null &&
		     GodotObject.IsInstanceValid( _debugTileGridMesh ) &&
		     _debugTileGridLevel == _loader.CurrentLevel )
		{
			return;
		}

		if ( _debugTileGridMesh != null && GodotObject.IsInstanceValid( _debugTileGridMesh ) )
			_debugTileGridMesh.QueueFree();

		_debugTileGridLevel = _loader.CurrentLevel;
		_debugTileGridMesh = BuildDebugTileGridMesh();
		_loader.AddChild( _debugTileGridMesh );
	}

	private MeshInstance3D BuildDebugTileGridMesh()
	{
		var bounds = _loader.TerrainTileBounds;
		float tileSize = TileGrid.TileWorldSize;
		int txCount = Mathf.Max( 1, bounds.Size.X );
		int tyCount = Mathf.Max( 1, bounds.Size.Y );

		var mesh = new ImmediateMesh();
		mesh.SurfaceBegin( Mesh.PrimitiveType.Lines );

		for ( int ty = 0; ty <= tyCount; ty++ )
		{
			for ( int tx = 0; tx < txCount; tx++ )
			{
				mesh.SurfaceAddVertex( BuildDebugTileGridPoint( tx, ty, tileSize ) );
				mesh.SurfaceAddVertex( BuildDebugTileGridPoint( tx + 1, ty, tileSize ) );
			}
		}

		for ( int tx = 0; tx <= txCount; tx++ )
		{
			for ( int ty = 0; ty < tyCount; ty++ )
			{
				mesh.SurfaceAddVertex( BuildDebugTileGridPoint( tx, ty, tileSize ) );
				mesh.SurfaceAddVertex( BuildDebugTileGridPoint( tx, ty + 1, tileSize ) );
			}
		}

		mesh.SurfaceEnd();

		_debugTileGridMaterial ??= new StandardMaterial3D
		{
			AlbedoColor = new Color( 0.25f, 0.85f, 1f, 0.68f ),
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			NoDepthTest = true,
		};

		var instance = new MeshInstance3D
		{
			Name = "debug_tile_grid",
			Mesh = mesh,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			Visible = false,
		};
		instance.SetSurfaceOverrideMaterial( 0, _debugTileGridMaterial );
		instance.SetMeta( "dbg_ignore_interactor", true );
		return instance;
	}

	private Vector3 BuildDebugTileGridPoint( int relativeTx, int relativeTy, float tileSize )
	{
		var local = new Vector3(
			relativeTy * tileSize,
			DebugTileGridLift,
			-relativeTx * tileSize );
		var world = _loader.GlobalTransform * local;
		if ( !_loader.TryGetTerrainHeightAtWorldXZ( world.X, world.Z, out float worldY ) )
			return local;

		var liftedWorld = new Vector3( world.X, worldY + DebugTileGridLift, world.Z );
		return _loader.GlobalTransform.AffineInverse() * liftedWorld;
	}
}
