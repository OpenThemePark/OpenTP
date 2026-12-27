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
	private IncMissionDialog _missionDialog = null!;
	private IncStaffDialog _staffDialog = null!;
	private IncTrainingDialog _trainingDialog = null!;
	private IncFinanceDialog _financeDialog = null!;
	private IncAttractionFinanceDialog _attractFinanceDialog = null!;
	private IncParkInfoDialog _parkDialog = null!;
	private IncVisitorDialog _visitorDialog = null!;
	private IncMapDialog _mapDialog = null!;
	private IncParkAtlasDialog _atlasDialog = null!;
	private LevelLoader _level = null!;
	internal ParkMissions Missions { get; private set; } = null!;
	private ParkCursorController? _cursorController;

	public void Init( LevelLoader loader, float uiScale = 1.0f )
	{
		_level = loader;
		var scale = new GameUiScale( uiScale );
		Layer       = 25;
		ProcessMode = ProcessModeEnum.Always;

		var root = new Control();
		root.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		root.MouseFilter = Control.MouseFilterEnum.Ignore;
		AddChild( root );

		_attractDialog = new IncAttractDialog();
		root.AddChild( _attractDialog );
		SecondScreen.DockDialog( this, _attractDialog );
		_attractDialog.Init( loader, scale );
		_attractDialog.PlaceRequested += OnPlaceRequested;
		_attractDialog.CanPlace = definition => _cursorController?.CanSelectFromCatalogue( definition ) ?? true;

		_parkAwardsDialog = new IncParkAwardsDialog();
		root.AddChild( _parkAwardsDialog );
		SecondScreen.DockDialog( this, _parkAwardsDialog );
		_parkAwardsDialog.Init( loader, scale, index => Missions?.HasAward( index ) == true );

		_attractListDialog = new IncAttractionListDialog();
		root.AddChild( _attractListDialog );
		SecondScreen.DockDialog( this, _attractListDialog );
		_attractListDialog.Init( loader, scale );
		RideDialog.ShowList = () => _attractListDialog.Open();

		_hireStaffDialog = new IncHireStaffDialog();
		root.AddChild( _hireStaffDialog );
		SecondScreen.DockDialog( this, _hireStaffDialog );
		_hireStaffDialog.Init( loader, scale );
		_hireStaffDialog.HireRequested = slot => _cursorController?.BeginStaffPlacement( slot );

		_researchLabDialog = new IncResearchLabDialog();
		root.AddChild( _researchLabDialog );
		SecondScreen.DockDialog( this, _researchLabDialog );
		_researchLabDialog.Init( loader, scale );

		_bottomBar = new IncBottomBar();
		root.AddChild( _bottomBar );
		_bottomBar.Init( loader, scale, OnBottomBarCommand );
		// Below, the dock holds the left corner, so the categories move right.
		SecondScreen.Dock( this, _bottomBar, _bottomBar.SetLower );

		_staffDialog = Window( new IncStaffDialog() );
		_trainingDialog = Window( new IncTrainingDialog() );
		_financeDialog = Window( new IncFinanceDialog() );
		_attractFinanceDialog = Window( new IncAttractionFinanceDialog() );
		_parkDialog = Window( new IncParkInfoDialog() );
		_visitorDialog = Window( new IncVisitorDialog() );
		_mapDialog = Window( new IncMapDialog() );
		AddLowerScreenMap( root, scale );
		_staffDialog.Hire = _hireStaffDialog.Open;
		_staffDialog.Train = _trainingDialog.Show;
		_trainingDialog.ShowStaff = () => _staffDialog.Open();
		_staffDialog.Patrol = member => _cursorController?.BeginPatrolArea( member );
		T Window<T>( T window ) where T : IncParkWindow
		{
			root.AddChild( window );
			window.Init( loader );
			SecondScreen.DockDialog( this, window );
			return window;
		}

		var missions = Missions = new ParkMissions();
		AddChild( missions );
		missions.Init( loader );
		// Cover the desktop preview of the lower screen as well as the park HUD.
		var atlasLayer = new CanvasLayer { Name = "ParkAtlasLayer", Layer = 125 };
		AddChild( atlasLayer );
		_atlasDialog = new IncParkAtlasDialog { Name = "ParkAtlas" };
		atlasLayer.AddChild( _atlasDialog );
		_atlasDialog.Init( loader );
		_atlasDialog.BindMissions( missions );
		_missionDialog = new IncMissionDialog();
		root.AddChild( _missionDialog );
		SecondScreen.DockDialog( this, _missionDialog );
		_missionDialog.Init( missions, loader );
		missions.Announce += _missionDialog.Open;
		var tracker = new IncObjectiveTracker();
		root.AddChild( tracker );
		tracker.Init( missions, loader, _missionDialog.Open );
		_researchLabDialog.Obstacle = () => missions.Here && missions.Mission?.BlockingObstacle is { ResearchEffort: > 0 } blocking
			? (blocking.Type, blocking.ResearchEffort, ParkMissions.OperationName( missions.Number ))
			: null;

		_cameraStaticOverlay = new IncCameraStaticOverlay();
		root.AddChild( _cameraStaticOverlay );
	}

	// The lower screen's own map, under the toolbar. It only exists on screen while docked.
	private void AddLowerScreenMap( Control root, GameUiScale scale )
	{
		var map = _mapDialog.CreateLiveMap();
		map.Name = "LowerMap";
		map.Visible = false;
		map.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		// Between the categories and the tools.
		map.OffsetTop = IncBottomBar.LowerHeight + 16;
		map.OffsetBottom = -(IncBottomBar.LowerHeight + 16);
		root.AddChild( map );
		SecondScreen.Dock( this, map, docked =>
		{
			map.Visible = docked;
			// Just above the background, so every button and popup takes the finger first.
			if ( docked ) map.GetParent().MoveChild( map, 1 );
		} );
	}

	public void BindCursorController( ParkCursorController cursorController )
	{
		_cursorController = cursorController;
	}

	/// <summary>Show or hide the bottom gizmo bar (hidden during first-person camera).</summary>
	public void SetBottomBarVisible( bool visible )
	{
		_bottomBar.SetVisible( visible );
	}

	internal IncAttractDialog? ActiveCatalogue => _attractDialog.PadActive ? _attractDialog : null;

	internal void ToggleParkMap()
	{
		if ( _atlasDialog.Visible ) _atlasDialog.Close();
		else if ( _mapDialog.Visible ) _mapDialog.Close();
		else if ( !UiWindowStack.HasAny ) OpenParkMap();
	}

	private void OpenParkMap()
	{
		if ( ParkAtlas.HasPark( _level.CurrentLevel ) )
			_atlasDialog.Open();
		else
			_mapDialog.Open( overview: false );
	}

	internal void ShowFinances( Node3D root ) => _attractFinanceDialog.OpenFor( root );

	internal void ShowVisitor( int id ) => _visitorDialog.OpenFor( id );

	internal void OpenResearchLab() => _researchLabDialog.Open();

	internal void OpenObjectives()
	{
		if ( !_level.IsWorldPark )
			_missionDialog.Open();
	}

	internal void OpenTraining()
	{
		if ( !_level.IsWorldPark )
			_trainingDialog.Show( null );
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
			case "attract_finance":
				_attractFinanceDialog.Open();
				break;
			case "staff_list":
				_staffDialog.Open();
				break;
			case "staff_train":
				OpenTraining();
				break;
			// Locating is what the map does.
			case "staff_locate":
			case "visitor_locate":
				_mapDialog.Open( overview: false );
				break;
			case "map_park":
				OpenParkMap();
				break;
			case "map_overview":
				_mapDialog.Open( overview: true );
				break;
			case "staff_wages":
				_financeDialog.Open( IncFinanceDialog.Page.Wages );
				break;
			case "finance_stats":
				_financeDialog.Open( IncFinanceDialog.Page.Statistics );
				break;
			case "finance_loans":
				_financeDialog.Open( IncFinanceDialog.Page.Loans );
				break;
			case "finance_shares":
				_financeDialog.Open( IncFinanceDialog.Page.Shares );
				break;
			case "visitor_stats":
				_visitorDialog.Open( statistics: true );
				break;
			case "visitor_list":
				_visitorDialog.Open( statistics: false );
				break;
			case "park_gates":
				_parkDialog.Open( gates: true );
				break;
			case "park_stats":
				_parkDialog.Open( gates: false );
				break;
			case "challenges" when !_level.IsWorldPark:
				_missionDialog.OpenChallenges();
				break;
			case "staff_hire":
				_hireStaffDialog.Open();
				break;
			case "park_awards":
				_parkAwardsDialog.Open();
				break;
			case "objectives":
				OpenObjectives();
				break;
			case "research_lab":
				OpenResearchLab();
				break;
		}
	}

	private void OnPlaceRequested( IGameObject definition )
	{
		_cursorController?.BeginObjectPlacement( definition );
	}
}
