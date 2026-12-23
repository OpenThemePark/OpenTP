using Godot;

/// <summary>
/// CanvasLayer (Layer=25) that hosts the bottom gizmo bar, attract dialog, and park awards dialog.
/// Replaces the former ParkBuildHud monolith.
/// </summary>
public partial class IncBuildLayer : CanvasLayer
{
	private IncBottomBar _bottomBar = null!;
	private IncAttractDialog _attractDialog = null!;
	private IncAttractionListDialog _attractListDialog = null!;
	private IncHireStaffDialog _hireStaffDialog = null!;
	private IncParkAwardsDialog _parkAwardsDialog = null!;
	private IncResearchLabDialog _researchLabDialog = null!;
	private IncCameraStaticOverlay _cameraStaticOverlay = null!;
	private IncMd2Button _menuButton = null!;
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
		_attractDialog.CanPlace = definition => _cursorController?.CanSelectFromCatalogue( definition ) ?? true;

		_parkAwardsDialog = new IncParkAwardsDialog();
		root.AddChild( _parkAwardsDialog );
		_parkAwardsDialog.Init( loader, scale );

		_attractListDialog = new IncAttractionListDialog();
		root.AddChild( _attractListDialog );
		_attractListDialog.Init( loader, scale );

		_hireStaffDialog = new IncHireStaffDialog();
		root.AddChild( _hireStaffDialog );
		_hireStaffDialog.Init( loader, scale );
		_hireStaffDialog.HireRequested = slot => _cursorController?.BeginStaffPlacement( slot );

		_researchLabDialog = new IncResearchLabDialog();
		root.AddChild( _researchLabDialog );
		_researchLabDialog.Init( loader, scale );

		_bottomBar = new IncBottomBar();
		root.AddChild( _bottomBar );
		_bottomBar.Init( scale, OnBottomBarCommand );

		_menuButton = IncButton.Create( loader, "options", scale.V( 42, 42 ), "Game menu" );
		_menuButton.AnchorLeft = 1f;
		_menuButton.AnchorRight = 1f;
		_menuButton.AnchorTop = 0f;
		_menuButton.AnchorBottom = 1f;
		_menuButton.OffsetLeft = -scale.F( 58 );
		_menuButton.OffsetRight = -scale.F( 16 );
		_menuButton.OffsetTop = scale.F( 58 );
		_menuButton.OffsetBottom = scale.F( 16 );
		_menuButton.ZIndex = 80;
		_menuButton.Pressed += OpenGameMenu;
		root.AddChild( _menuButton );

		_cameraStaticOverlay = new IncCameraStaticOverlay();
		root.AddChild( _cameraStaticOverlay );
	}

	public void BindCursorController( ParkCursorController cursorController )
	{
		_cursorController = cursorController;
	}

	/// <summary>Show or hide the bottom gizmo bar (hidden during first-person camera).</summary>
	public void SetBottomBarVisible( bool visible )
	{
		_bottomBar.SetVisible( visible );
		_menuButton.Visible = visible;
	}

	public void OpenParkAwards( string parkName = "" )
	{
		_parkAwardsDialog.SetParkName( parkName );
		_parkAwardsDialog.Open();
	}

	public void PlayCameraStaticTransition()
	{
		_cameraStaticOverlay.Play();
	}

	private void OnBottomBarCommand( string commandId )
	{
		switch ( commandId )
		{
			case "attract_build":
				_attractDialog.Open( "rides" );
				break;
			case "attract_list":
				_attractListDialog.Open();
				break;
			case "staff_hire":
				_hireStaffDialog.Open();
				break;
			case "park_awards":
				_parkAwardsDialog.Open();
				break;
			case "research_lab":
				_researchLabDialog.Open();
				break;
		}
	}

	private void OnPlaceRequested( IGameObject definition )
	{
		_cursorController?.BeginObjectPlacement( definition );
	}

	private void OpenGameMenu()
	{
		var pauseMenu = FindFirstNodeOfType<PauseMenu>( GetTree().Root );
		if ( pauseMenu == null )
		{
			GD.PrintErr( "[IncBuildLayer] PauseMenu not found; cannot open game menu." );
			return;
		}

		pauseMenu.OpenGameMenu();
	}

	private static T? FindFirstNodeOfType<T>( Node root ) where T : Node
	{
		if ( root is T result )
			return result;

		foreach ( var child in root.GetChildren() )
		{
			var found = FindFirstNodeOfType<T>( child );
			if ( found != null )
				return found;
		}

		return null;
	}
}
