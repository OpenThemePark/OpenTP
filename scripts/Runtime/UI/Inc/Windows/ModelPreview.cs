using Godot;
using System;

/// <summary>A catalogue object's model on a black ground, framed to fit.</summary>
public sealed partial class ModelPreview : SubViewportContainer
{
	private readonly SubViewport _view = new() { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X };
	private readonly Node3D _pivot = new();
	private readonly Camera3D _camera = new() { Fov = 35 };
	private LevelLoader _loader = null!;
	private int _request;

	public void Init( LevelLoader loader )
	{
		_loader = loader;
		Stretch = true;
		MouseFilter = MouseFilterEnum.Ignore;
		AddChild( _view );
		_view.AddChild( new WorldEnvironment
		{
			Environment = new Godot.Environment
			{
				BackgroundMode = Godot.Environment.BGMode.Color,
				BackgroundColor = Colors.Black,
				AmbientLightSource = Godot.Environment.AmbientSource.Color,
				AmbientLightColor = Colors.White,
				AmbientLightEnergy = 0.9f,
			},
		} );
		_view.AddChild( _camera );
		_view.AddChild( _pivot );
	}

	public async void Show( IGameObject definition )
	{
		int request = ++_request;
		Release();
		try
		{
			await _loader.PrepareCatalogPreviewAsync( definition.SubDir, definition.WadName );
			if ( request != _request || !IsInstanceValid( this ) )
				return;
			var model = _loader.BuildCatalogPreviewNode( definition.SubDir, definition.WadName );
			_pivot.AddChild( model );
			if ( !LevelLoader.TryGetCachedPreviewBounds( model, out var bounds ) &&
				!UiViewportHelper.TryGetMergedMeshBounds( model, out bounds ) )
				return;
			model.Position = -bounds.GetCenter();
			float radius = Mathf.Max( Mathf.Max( bounds.Size.X, bounds.Size.Y ), Mathf.Max( bounds.Size.Z, 1 ) );
			_camera.LookAtFromPosition( new Vector3( 0, radius * 1.5f, radius * 1.5f ), Vector3.Zero, Vector3.Up );
		}
		catch ( Exception error )
		{
			GD.PrintErr( $"[ModelPreview] {definition.SubDir}/{definition.WadName}: {error.Message}" );
		}
	}

	public override void _Process( double delta )
	{
		if ( IsVisibleInTree() && GameOptions.AnimateMenus )
			_pivot.RotateY( (float)delta * 0.65f );
	}

	public override void _ExitTree()
	{
		_request++;
		Release();
	}

	private void Release()
	{
		foreach ( var child in _pivot.GetChildren() )
		{
			if ( child is Node3D model )
				_loader.ReleaseCatalogPreviewNode( model );
			child.QueueFree();
		}
	}
}
