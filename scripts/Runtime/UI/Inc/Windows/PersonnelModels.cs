using Godot;

// Game.exe uses a 2048 × 1536 coordinate system. Keep the MD2 surfaces
// together in one world, with the text and hit targets in the same units.
internal sealed class PersonnelModels
{
	private readonly LevelLoader _loader;
	private readonly Node3D _root = new() { Name = "PersonnelModels" };
	private readonly SubViewport _viewport;
	private int _depth;

	public PersonnelModels( LevelLoader loader, Control canvas )
	{
		_loader = loader;
		var (viewport, camera) = UiViewportHelper.AddMd2Backdrop( canvas, _root );
		_viewport = viewport;
		camera.Projection = Camera3D.ProjectionType.Orthogonal;
		camera.Size = canvas.Size.Y;
		camera.Position = new Vector3( canvas.Size.X / 2, -canvas.Size.Y / 2, 1000 );
		camera.Far = 2000;
	}

	public void Refresh() => UiViewportHelper.QueueViewportRender( _viewport );

	public Node3D Add( string asset, float x, float y, float width, float height, int state = 0 )
	{
		var node = _loader.BuildUiMd2DefaultPreviewNode( asset, state );
		_root.AddChild( node, true );
		if ( !UiViewportHelper.TryGetMergedMeshBounds( node, out var box ) || box.Size.X <= 0 || box.Size.Y <= 0 )
			return node;

		node.Scale = new Vector3( width / box.Size.X, height / box.Size.Y, 1 );
		node.Position = new Vector3( x + width / 2, -y - height / 2, ++_depth ) - box.GetCenter() * node.Scale;
		foreach ( var mesh in UiViewportHelper.EnumerateMeshInstances( node ) )
		{
			for ( int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++ )
			{
				if ( mesh.GetActiveMaterial( i ) is not StandardMaterial3D material ) continue;
				material.RenderPriority = _depth;
				// These quads put V=0 at the lower edge.
				if ( asset is "mugshot.MD2" or "filebutok.MD2" )
				{
					material.Uv1Scale = new Vector3( 1, -1, 1 );
					material.Uv1Offset = new Vector3( 0, 1, 0 );
				}
			}
		}
		return node;
	}

	public void Portrait( int state, int x, int y, int size, int insetX, int insetY, int width, int height )
	{
		Add( "!f_plain.MD2", x, y, size, size );
		Add( "!frame.MD2", x + insetX, y + insetY, width, height );
		Add( "mugshot.MD2", x + insetX, y + insetY, width, height, state );
		Refresh();
	}
}
