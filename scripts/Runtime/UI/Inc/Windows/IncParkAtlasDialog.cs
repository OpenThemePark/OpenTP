using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>The Inc campaign's three parks and fifteen visitor destinations.</summary>
internal sealed partial class IncParkAtlasDialog : IncParkWindow
{
	private ParkMissions _missions = null!;
	private readonly List<MeshInstance3D> _meshes = new();
	private readonly List<Button> _zoneButtons = new();
	private readonly List<Label> _parkProgress = new();
	private int[][] _challengeIds = null!;
	private int _park, _zone;
	private Label _objective = null!;
	private Label _parkTitle = null!;
	private Label _status = null!;
	private Button _enter = null!;
	private Control _preview = null!;
	private SubViewport? _viewport;
	private Camera3D? _camera;
	private Vector3 _target;
	private float _radius, _angle;
	private Tween? _turn;
	private bool _travelFailed;

	protected override bool FullScreenView => true;
	protected override string Caption => S( French ? 853 : 852 );
	protected override string Explanation => T(
		"Turn the miniature to choose a park, then select an open zone to go there.",
		"Tournez la maquette pour choisir un parc, puis sélectionnez une zone ouverte pour vous y rendre." );

	internal void BindMissions( ParkMissions missions ) => _missions = missions;

	private int MissionsDone => _missions.Number + (_missions.Completed ? 1 : 0);

	public override void Open( int tab = 0 )
	{
		_park = System.Array.FindIndex( ParkAtlas.Parks,
			park => park.Equals( Level.CurrentLevel, System.StringComparison.OrdinalIgnoreCase ) );
		if ( _park < 0 ) return;
		_zone = DefaultZone( _park );
		_travelFailed = false;
		base.Open( tab );
	}

	protected override void Fill( VBoxContainer content )
	{
		_meshes.Clear();
		_zoneButtons.Clear();
		_parkProgress.Clear();
		_camera = null;
		_viewport = null;
		_challengeIds = ParkAtlas.Parks.Select( park => SamLoader.LoadLevel( $"levels/{park}" ).ChallengeTypes.ToArray() ).ToArray();

		_preview = new Control
		{
			Name = "AtlasPreview", ClipContents = true,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		content.AddChild( _preview );
		UiViewportHelper.AddFlatBackdrop( _preview, new Color( "172733" ) );
		_preview.GetChild<Control>( 0 ).MouseFilter = MouseFilterEnum.Ignore;
		BuildPreview();

		var summaryFrame = Row( 0 );
		_preview.AddChild( summaryFrame );
		summaryFrame.Position = new Vector2( 24, 24 );
		var summary = Screen( summaryFrame, width: 440 );
		_objective = Wrapped( "", 24, Colors.White );
		_objective.Name = "AtlasObjective";
		_objective.HorizontalAlignment = HorizontalAlignment.Left;
		summary.AddChild( _objective );
		for ( int park = 0; park < ParkAtlas.Parks.Length; park++ )
		{
			var progress = Text( "", 22, Colors.White );
			summary.AddChild( progress );
			_parkProgress.Add( progress );
		}

		var controls = Column( 12 );
		_preview.AddChild( controls );
		controls.SetAnchorsAndOffsetsPreset( LayoutPreset.TopRight );
		controls.GrowHorizontal = GrowDirection.Begin;
		controls.OffsetLeft = controls.OffsetRight = -24;
		controls.OffsetTop = controls.OffsetBottom = 24;
		controls.MouseFilter = MouseFilterEnum.Ignore;

		var navigation = Row( 8 );
		controls.AddChild( navigation );
		var previous = Push( "AtlasPrevious", T( "‹  Previous park", "‹  Parc précédent" ), () => Step( -1 ) );
		var next = Push( "AtlasNext", T( "Next park  ›", "Parc suivant  ›" ), () => Step( 1 ) );
		previous.SizeFlagsHorizontal = next.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		navigation.AddChild( previous );
		navigation.AddChild( next );
		navigation.AddChild( IncWindowSkin.Close( 56, Close ) );

		var sidebar = Screen( controls, width: 388 );
		_parkTitle = Text( "", 30, Colors.White );
		_parkTitle.Name = "AtlasParkTitle";
		_parkTitle.TooltipText = Caption + "\n" + Explanation;
		sidebar.AddChild( _parkTitle );
		for ( int i = 0; i < 5; i++ )
		{
			int offset = i;
			var button = Push( $"AtlasZoneChoice{i}", "", () => SelectZone( ParkAtlas.FirstZone( _park ) + offset ) );
			button.Alignment = HorizontalAlignment.Left;
			button.CustomMinimumSize = new Vector2( 344, 54 );
			sidebar.AddChild( button );
			_zoneButtons.Add( button );
		}

		_status = Wrapped( "", 22, Colors.White );
		_status.Name = "AtlasStatus";
		sidebar.AddChild( _status );
		_enter = Push( "AtlasEnter", T( "Enter zone", "Aller dans la zone" ), Enter );
		sidebar.AddChild( _enter );
		Live( UpdateDisplay );
	}

	private void BuildPreview()
	{
		var model = Level.BuildParkAtlasModel();
		if ( model.GetNodeOrNull<Node3D>( "Tabletop" ) is not { } table ||
			 !UiViewportHelper.TryGetMergedMeshBounds( table, out var bounds ) )
		{
			model.Free();
			return;
		}

		_meshes.AddRange( UiViewportHelper.EnumerateMeshInstances( table ).Where( mesh => mesh.HasMeta( "atlas_zone" ) ) );
		(_viewport, _camera) = UiViewportHelper.AddMd2Backdrop( _preview, model );
		_viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible;
		_camera.Fov = 34;
		_target = bounds.GetCenter();
		_radius = Mathf.Max( bounds.Size.X, bounds.Size.Z ) / 2;
		_preview.Resized += PositionCamera;
		_preview.GuiInput += PickDestination;
		_angle = ParkAtlas.Heading( _park );
		PositionCamera();
	}

	private void PositionCamera()
	{
		if ( _camera == null || !GodotObject.IsInstanceValid( _camera ) || !_camera.IsInsideTree() ||
			 _preview.Size.X <= 0 || _preview.Size.Y <= 0 )
			return;
		float aspect = _preview.Size.X / _preview.Size.Y;
		float distance = _radius * 4.1f / Mathf.Min( aspect, 1.15f );
		var offset = new Vector3( 0, 0.77f, 0.64f ).Rotated( Vector3.Up, _angle ) * distance;
		_camera.LookAtFromPosition( _target + offset, _target, Vector3.Up );
	}

	private void PickDestination( InputEvent input )
	{
		if ( input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse ||
			 _camera == null || _viewport == null || _preview.Size.X <= 0 || _preview.Size.Y <= 0 )
			return;

		var point = mouse.Position * (Vector2)_viewport.Size / _preview.Size;
		var origin = _camera.ProjectRayOrigin( point );
		var direction = _camera.ProjectRayNormal( point );
		float nearest = float.PositiveInfinity;
		int picked = -1;
		foreach ( var mesh in _meshes )
		{
			var toLocal = mesh.GlobalTransform.AffineInverse();
			var from = toLocal * origin;
			var ray = toLocal.Basis * direction;
			var faces = mesh.Mesh.GetFaces();
			for ( int i = 0; i < faces.Length; i += 3 )
			{
				var hit = Geometry3D.RayIntersectsTriangle( from, ray, faces[i], faces[i + 1], faces[i + 2] );
				if ( hit.VariantType == Variant.Type.Nil )
					hit = Geometry3D.RayIntersectsTriangle( from, ray, faces[i], faces[i + 2], faces[i + 1] );
				if ( hit.VariantType == Variant.Type.Nil ) continue;
				float distance = from.DistanceSquaredTo( hit.AsVector3() );
				if ( distance >= nearest ) continue;
				nearest = distance;
				picked = mesh.GetMeta( "atlas_zone" ).AsInt32();
			}
		}

		if ( picked < 0 ) return;
		int park = ParkAtlas.ParkIndexOfZone( picked );
		bool facing = park == _park;
		if ( !facing ) SelectPark( park );
		SelectZone( picked );
		if ( facing && !_enter.Disabled ) Enter();
		AcceptEvent();
	}

	private int DefaultZone( int park )
	{
		int first = ParkAtlas.FirstZone( park );
		return Enumerable.Range( first, 5 ).Where( zone => ParkAtlas.IsOpen( zone, MissionsDone ) )
			.OrderBy( ParkAtlas.UnlockStep ).DefaultIfEmpty( first ).First();
	}

	private void Step( int direction ) => SelectPark( Mathf.PosMod( _park + direction, ParkAtlas.Parks.Length ) );

	private void SelectPark( int park )
	{
		_park = park;
		string selectedPark = ParkAtlas.Parks[park];
		Music?.PreviewParkMusic( selectedPark.Equals( Level.CurrentLevel, System.StringComparison.OrdinalIgnoreCase )
			? null : selectedPark );
		_zone = DefaultZone( park );
		_travelFailed = false;
		_turn?.Kill();
		float from = _angle;
		float distance = Mathf.AngleDifference( from, ParkAtlas.Heading( park ) );
		_turn = CreateTween().SetTrans( Tween.TransitionType.Sine ).SetEase( Tween.EaseType.InOut );
		_turn.TweenMethod( Callable.From<float>( progress => { _angle = from + distance * progress; PositionCamera(); } ),
			0f, 1f, 0.35 );
		UpdateDisplay();
	}

	private void SelectZone( int zone )
	{
		_zone = zone;
		_travelFailed = false;
		UpdateDisplay();
	}

	private void UpdateDisplay()
	{
		int done = MissionsDone;
		_parkTitle.Text = ParkAtlas.ParkName( _park );
		_objective.Text = done >= ParkMissions.Count ? S( 493 ) : $"{S( 492 )} {ParkMissions.OperationName( _missions.Number ).Replace( '\n', ' ' )}";
		for ( int i = 0; i < _parkProgress.Count; i++ )
		{
			var challenges = _challengeIds[i];
			int won = challenges.Count( id => _missions.ChallengeWon( id ) == true );
			_parkProgress[i].Text = T( $"{ParkAtlas.ParkName( i )} · {won}/{challenges.Length} challenges",
				$"{ParkAtlas.ParkName( i )} · {won}/{challenges.Length} défis" );
			_parkProgress[i].Modulate = i == _park ? Colors.White : new Color( "acbccb" );
		}
		for ( int i = 0; i < _zoneButtons.Count; i++ )
		{
			int zone = ParkAtlas.FirstZone( _park ) + i;
			bool available = ParkAtlas.IsOpen( zone, done );
			var button = _zoneButtons[i];
			button.Text = (zone == _zone ? "▸  " : "    ") + (ParkAtlas.IsEntrance( zone )
				? T( "Park entrance", "Entrée du parc" ) : T( $"Zone {i + 1}", $"Zone {i + 1}" ));
			button.TooltipText = S( available ? 494 : 495 );
			button.Modulate = available ? Colors.White : new Color( "8898a6" );
		}

		bool open = ParkAtlas.IsOpen( _zone, done );
		_enter.Disabled = !open;
		_status.Text = _travelFailed
			? T( "Travel failed. The current park is still open.", "Voyage impossible. Le parc actuel est toujours ouvert." )
			: S( open ? 494 : 495 );
		foreach ( var mesh in _meshes )
		{
			int zone = mesh.GetMeta( "atlas_zone" ).AsInt32();
			float light = ParkAtlas.IsOpen( zone, done ) ? (zone == _zone ? 1.16f : 1f) : 0.40f;
			for ( int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++ )
				if ( mesh.GetSurfaceOverrideMaterial( i ) is ShaderMaterial material )
					material.SetShaderParameter( "HoverBrightness", light );
		}
	}

	private void Enter()
	{
		if ( _enter.Disabled ) return;
		if ( Level.TravelToAtlasZone( _zone ) )
			Close();
		else
		{
			_travelFailed = true;
			UpdateDisplay();
		}
	}

	private MusicPlayer? Music => Level.GetNodeOrNull<MusicPlayer>( "ParkMusic" );

	public override void _ExitTree()
	{
		if ( Visible && Level.IsInsideTree() )
			Music?.PreviewParkMusic( null );
		base._ExitTree();
	}

	public override void Close()
	{
		if ( Visible )
			Music?.PreviewParkMusic( null );
		_turn?.Kill();
		_turn = null;
		_meshes.Clear();
		base.Close();
	}
}
