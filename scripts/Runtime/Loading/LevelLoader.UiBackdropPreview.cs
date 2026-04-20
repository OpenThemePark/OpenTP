using Godot;

public partial class LevelLoader
{
	public Node3D BuildUiWindowPreviewNode()
	{
		var root = new Node3D { Name = "ui_window_preview" };
		if ( _fs == null )
			return root;

		var texCache = LoadAllTexturesFromWad( "ui.wad" );
		LoadWadMeshes(
			"ui.wad",
			texCache,
			root,
			"ui/window",
			explicitMeshList: new[] { "!window.MD2" } );

		return root;
	}
}
