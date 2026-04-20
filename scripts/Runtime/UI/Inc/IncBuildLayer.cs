using Godot;

/// <summary>
/// CanvasLayer (Layer=20) that hosts the bottom gizmo bar and the attract dialog.
/// Replaces the former ParkBuildHud monolith.
/// </summary>
public partial class IncBuildLayer : CanvasLayer
{
	private IncBottomBar _bottomBar = null!;
	private IncAttractDialog _attractDialog = null!;
	private ParkCursorController? _cursorController;

	public void Init( LevelLoader loader, float uiScale = 1.0f )
	{
		var scale = new GameUiScale( uiScale );
		Layer       = 25;
		ProcessMode = ProcessModeEnum.Always;

		var root = new Control();
		root.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		root.MouseFilter = Control.MouseFilterEnum.Ignore;
		AddChild( root );

		_attractDialog = new IncAttractDialog();
		root.AddChild( _attractDialog );
		_attractDialog.Init( loader, scale );
		_attractDialog.PlaceRequested += OnPlaceRequested;

		_bottomBar = new IncBottomBar();
		root.AddChild( _bottomBar );
		_bottomBar.Init( scale, () => _attractDialog.Open( "rides" ) );
	}

	public void BindCursorController( ParkCursorController cursorController )
	{
		_cursorController = cursorController;
	}

	/// <summary>Show or hide the bottom gizmo bar (hidden during first-person camera).</summary>
	public void SetBottomBarVisible( bool visible ) => _bottomBar.SetVisible( visible );

	private void OnPlaceRequested( IGameObject definition )
	{
		_cursorController?.BeginObjectPlacement( definition );
	}
}
