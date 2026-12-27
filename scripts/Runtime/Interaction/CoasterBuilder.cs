using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Track building after a station is placed, as the original does it: the station comes with
/// its pylons and an open track, yellow cells show where the next pylon may go, a blue ghost
/// follows the mouse and a click on the start pylon links the loop. Reach and turn limits are
/// the standard pylon's defaults in the game, which no coaster.sam changes.
/// </summary>
public sealed partial class CoasterBuilder : CanvasLayer
{
	// uiMinPlaceDist and uiMaxPlaceDist: squared, 9 and 64.
	private const int MinReach = 3, MaxReach = 8, MinPylons = 2;
	// The widest gap of the shipped designs, left when a support is taken out.
	private const int LongestSpan = 17;

	private LevelLoader _loader = null!;
	private IParkTerrainRuntime _terrain = null!;
	private Node3D _ride = null!;
	private int _objectId, _level, _maxLevel;
	private Vector2I _anchor;
	private Vector2I[] _station = [];
	private Vector3[] _stationPoints = [];
	private Action _done = null!;
	private Func<bool>? _buyStation;
	private Action _leave = null!;
	// A NaN yaw faces the pylon along the rail.
	private readonly List<(Vector2I Tile, int Level, float Yaw, int Loop)> _pylons = [];
	private readonly Dictionary<string, IncMd2Button> _tools = [];
	private string _tool = "cb_track";
	private int _moving = -1;
	private readonly Node3D _marks = new() { Name = "build_marks" };
	private readonly Node3D _ghost = new() { Name = "build_ghost" };
	private Vector2I? _hovered;
	private Label _status = null!;
	private Button _finish = null!;

	public void Start( LevelLoader loader, IParkTerrainRuntime terrain, Node3D ride, TpiObjectInfo info, Vector2I anchor,
		Action done, Func<bool>? buyStation = null )
	{
		(_loader, _terrain, _ride, _objectId, _anchor, _done) = (loader, terrain, ride, info.Id, anchor, done);
		// 0052f57b / 0052f87c set mPrebuiltTrackEdited on entry to the editor.
		if ( !loader.IsWorldPark ) ride.SetMeta( LevelLoader.TrackEditedMeta, true );
		_buyStation = buyStation;
		_station = buyStation == null ? LevelLoader.StationPylons( info, anchor )
			: loader.FixedCoasterStation( ride ).Select( loader.MapTileAt ).ToArray();
		_stationPoints = buyStation == null && _station.Length > 0 ? loader.CatalogueStation( ride, info.Id ) : [];
		if ( _stationPoints.Length == 3 )
			_station = [_station[0], .. _stationPoints.Select( loader.MapTileAt )];
		_maxLevel = loader.PylonRulesOf( _objectId ).MaxStacked - 1;
		Name = "CoasterBuilder";
		Layer = 5;
		if ( _station.Length == 0 )
		{
			Close( buyStation == null );
			return;
		}
		loader.AddChild( _marks );
		loader.AddChild( _ghost );
		BuildPanel();
		BuildPalette();
		_leave = Cancel;
		UiWindowStack.Push( _leave, blocksCamera: false );
		Refresh();
	}

	/// <summary>The pylon the loop comes back to.</summary>
	public Vector2I StartTile => _station[0];

	/// <summary>The pylon the next one hangs from.</summary>
	public Vector2I EndTile => _pylons.Count > 0 ? _pylons[^1].Tile : _station[^1];

	private Vector2I Before => _pylons.Count > 1 ? _pylons[^2].Tile : _pylons.Count == 1 ? _station[^1] : _station[^2];

	private void BuildPanel()
	{
		bool french = GameOptions.Language == GameLanguage.French;
		var panel = new PanelContainer();
		panel.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize, 12 );
		panel.GrowHorizontal = Control.GrowDirection.Both;
		AddChild( panel );
		var column = new VBoxContainer();
		panel.AddChild( column );
		_status = new Label { HorizontalAlignment = HorizontalAlignment.Center };
		column.AddChild( _status );
		var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		column.AddChild( row );
		Button Add( string name, string english, string other, Action pressed )
		{
			var button = new Button { Name = name, Text = french ? other : english, FocusMode = Control.FocusModeEnum.None };
			button.Pressed += pressed;
			row.AddChild( button );
			return button;
		}
		Add( "Undo", "Undo (Backspace)", "Annuler le dernier (Retour)", Undo );
		_finish = Add( "Finish", "Link to the start (Enter)", "Relier au départ (Entrée)", () => Finish() );
		Add( "NoTrack", "Stop here (Escape)", "Arrêter là (Échap)", Cancel );
	}

	// The original's panel, in its order; a tool not ported yet stays grey.
	private void BuildPalette()
	{
		bool french = GameOptions.Language == GameLanguage.French;
		var panel = new PanelContainer { Name = "Palette" };
		panel.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.CenterLeft, Control.LayoutPresetMode.Minsize, 12 );
		panel.GrowVertical = Control.GrowDirection.Both;
		AddChild( panel );
		var column = new VBoxContainer();
		panel.AddChild( column );
		var close = IncButton.Create( _loader, "close", new Vector2( 56, 56 ), french ? "Fermer" : "Close" );
		close.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
		close.Pressed += Cancel;
		column.AddChild( close );
		var grid = new GridContainer { Columns = 2 };
		column.AddChild( grid );
		foreach ( var (stem, english, other, ported) in new[]
		{
			("cb_track", "Build a support", "Construire un support", true),
			("cb_prefabloop", "Prefabricated loop", "Looping préfabriqué", true),
			("cb_loft", "Raise a support", "Monter un support", true),
			("cb_loop", "Loop", "Looping", false),
			("cb_rotate", "Turn a support", "Tourner un support", true),
			("cb_swapup", "Swap upwards", "Permuter vers le haut", false),
			("cb_incline", "Incline", "Inclinaison", false),
			("cb_swapdown", "Swap downwards", "Permuter vers le bas", false),
			("cb_move", "Move a support", "Déplacer un support", true),
			("cb_pylon", "Insert a support", "Insérer un support", true),
			("cb_deltrack", "Remove the track", "Supprimer la piste", true),
			("cb_delpylon", "Remove a support", "Supprimer un support", true),
		} )
		{
			var button = IncButton.Create( _loader, stem, new Vector2( 64, 64 ), french ? other : english, toggle: true );
			button.Name = stem;
			grid.AddChild( button );
			button.Disabled = !ported;
			if ( !ported )
				continue;
			_tools[stem] = button;
			button.Pressed += () => SetTool( stem );
		}
		_tools[_tool].SetActive( true );
	}

	public void SetTool( string tool )
	{
		if ( tool == "cb_deltrack" )
		{
			_pylons.Clear();
			tool = "cb_track";
		}
		_tools[_tool].SetActive( false );
		_tool = tool;
		_tools[_tool].SetActive( true );
		_moving = -1;
		Refresh();
	}

	/// <summary>What a click on a map tile does with the tool in hand.</summary>
	public void Click( Vector2I tile )
	{
		int at = _pylons.FindLastIndex( p => p.Tile == tile );
		switch ( _tool )
		{
			case "cb_track":
				if ( tile == StartTile ) Finish();
				else AddPylon( tile );
				return;
			case "cb_prefabloop":
				AddLoop( tile );
				return;
			case "cb_pylon":
				Insert( tile );
				break;
			case "cb_move" when _moving >= 0:
				MoveTo( tile );
				break;
			case "cb_move" when at >= 0 && _pylons[at].Loop == 0:
				_moving = at;
				break;
			case "cb_loft" when at >= 0:
				_pylons[at] = _pylons[at] with { Level = (_pylons[at].Level + 1) % (_maxLevel + 1) };
				break;
			case "cb_rotate" when at >= 0:
				var yaw = float.IsNaN( _pylons[at].Yaw ) ? AlongRail( at ) : _pylons[at].Yaw;
				_pylons[at] = _pylons[at] with { Yaw = yaw + Mathf.Pi / 4 };
				break;
			case "cb_delpylon" when at >= 0 && (Neighbour( at, 1 ) == StartTile ||
				((Vector2)(Neighbour( at, 1 ) - Neighbour( at, -1 ))).Length() <= LongestSpan):
				RemoveAt( at );
				break;
			default:
				UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
				return;
		}
		Refresh();
	}

	// The pylon before or after one of the player's, counting the station's at both ends.
	private Vector2I Neighbour( int at, int by )
	{
		int index = at + by;
		return index < 0 ? _station[^1] : index >= _pylons.Count ? StartTile : _pylons[index].Tile;
	}

	private float AlongRail( int at )
	{
		// The design's own measure: from the second axis of the cells towards the first.
		var along = Neighbour( at, 1 ) - Neighbour( at, -1 );
		return Mathf.Atan2( along.X, along.Y );
	}

	// The open end has nothing to join on its far side until the loop is linked.
	private bool Joins( Vector2I from, Vector2I to )
	{
		float reach = ((Vector2)(to - from)).Length();
		return to == StartTile || reach is >= MinReach and <= MaxReach;
	}

	private bool Free( Vector2I tile ) => !_station.Contains( tile ) && _terrain.CanReserve( [tile] );

	private void MoveTo( Vector2I tile )
	{
		if ( !Free( tile ) || !Joins( Neighbour( _moving, -1 ), tile ) || !Joins( tile, Neighbour( _moving, 1 ) ) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			return;
		}
		_pylons[_moving] = _pylons[_moving] with { Tile = tile };
		_moving = -1;
	}

	// Into the stretch of rail the cell lengthens the least.
	private void Insert( Vector2I tile )
	{
		var places = Enumerable.Range( 0, _pylons.Count )
			.Where( at => Joins( Neighbour( at, -1 ), tile ) && Joins( tile, _pylons[at].Tile ) )
			.OrderBy( at => ((Vector2)(tile - Neighbour( at, -1 ))).Length() + ((Vector2)(_pylons[at].Tile - tile)).Length() -
				((Vector2)(_pylons[at].Tile - Neighbour( at, -1 ))).Length() )
			.ToList();
		if ( !Free( tile ) || places.Count == 0 )
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
		else
			_pylons.Insert( places[0], (tile, _level, float.NaN, 0) );
	}

	public int PylonCount => _pylons.Count;

	public int LevelAt( int index ) => _pylons[index].Level;

	public Vector2I TileAt( int index ) => _pylons[index].Tile;

	public override void _Input( InputEvent ev )
	{
		if ( ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click &&
			 GetViewport().GuiGetHoveredControl() == null )
		{
			if ( TileUnder( click.Position ) is { } tile )
				Click( tile );
		}
		else if ( ev is InputEventKey { Pressed: true, Echo: false } key &&
				  key.Keycode is Key.Pageup or Key.Pagedown or Key.Backspace or Key.Enter )
		{
			if ( key.Keycode == Key.Backspace ) Undo();
			else if ( key.Keycode == Key.Enter ) Finish();
			else ChangeLevel( key.Keycode == Key.Pageup ? 1 : -1 );
		}
		else
			return;
		GetViewport().SetInputAsHandled();
	}

	public override void _Process( double delta )
	{
		var tile = TileUnder( GetViewport().GetMousePosition() );
		if ( tile == _hovered )
			return;
		_hovered = tile;
		ShowGhost();
	}

	private Vector2I? TileUnder( Vector2 screen )
	{
		var camera = GetViewport().GetCamera3D();
		var from = camera.ProjectRayOrigin( screen );
		var along = camera.ProjectRayNormal( screen );
		if ( along.Y > -0.01f )
			return null;
		// Two passes settle on the floor's height under the ray.
		float height = 0;
		Vector2I tile = default;
		for ( int pass = 0; pass < 3; pass++ )
		{
			tile = _loader.MapTileAt( from + along * ((height - from.Y) / along.Y) );
			height = _loader.MapTileCentre( tile ).Y;
		}
		return tile;
	}

	private bool CanPlaceLoop( Vector2I tile )
	{
		if ( !CoasterLoopPlacement.InReach( Before, EndTile, tile, _pylons.Count == 0 ) ) return false;
		var exit = CoasterLoopPlacement.ReturnTile( EndTile, tile );
		return Free( tile ) && Free( exit ) && exit != EndTile &&
			!_pylons.Any( p => p.Level == _level && (p.Tile == tile || p.Tile == exit) );
	}

	/// <summary>
	/// Within reach, on free ground or over an own pylon, and the angle at the last pylon no
	/// sharper than fMinXZAngleAtMinDist to AtMaxDist allow: 80 to 50 degrees, and 140 to 110
	/// on the way out of the station.
	/// </summary>
	private bool Allowed( Vector2I tile )
	{
		if ( _tool == "cb_prefabloop" ) return CanPlaceLoop( tile );
		var step = (Vector2)(tile - EndTile);
		float reach = step.Length();
		if ( reach < MinReach || reach > MaxReach )
			return false;
		float far = (reach - MinReach) / (MaxReach - MinReach);
		float least = _pylons.Count == 0 ? Mathf.Lerp( 140, 110, far ) : Mathf.Lerp( 80, 50, far );
		return Mathf.RadToDeg( Mathf.Abs( step.AngleTo( Before - EndTile ) ) ) >= least - 0.5f &&
			!_station.Contains( tile ) && (_pylons.Any( p => p.Tile == tile ) || _terrain.CanReserve( [tile] ));
	}

	public Godot.Collections.Array<Vector2I> ValidTiles()
	{
		var tiles = new Godot.Collections.Array<Vector2I>();
		int max = _tool == "cb_prefabloop" ? CoasterLoopPlacement.MaxReach : MaxReach;
		for ( int x = -max; x <= max; x++ )
			for ( int y = -max; y <= max; y++ )
				if ( Allowed( EndTile + new Vector2I( x, y ) ) )
					tiles.Add( EndTile + new Vector2I( x, y ) );
		return tiles;
	}

	public bool CanLink()
		=> _pylons.Count >= MinPylons && ((Vector2)(StartTile - EndTile)).Length() <= MaxReach;

	public bool AddPylon( Vector2I tile )
	{
		if ( !Allowed( tile ) || _pylons.Any( p => p.Tile == tile && p.Level == _level ) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			return false;
		}
		_pylons.Add( (tile, _level, float.NaN, 0) );
		UiSoundPlayer.Play( UiSoundPlayer.UiSound.LaySmall );
		Refresh();
		return true;
	}

	// 00660ab6..00660b1b. Prefab mode commits both supports on one click.
	public bool AddLoop( Vector2I tile )
	{
		var exit = CoasterLoopPlacement.ReturnTile( EndTile, tile );
		if ( !CanPlaceLoop( tile ) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			return false;
		}
		_pylons.Add( (tile, _level, float.NaN, 1) );
		_pylons.Add( (exit, _level, float.NaN, 2) );
		UiSoundPlayer.Play( UiSoundPlayer.UiSound.LaySmall );
		Refresh();
		return true;
	}

	// A loop goes as a whole.
	private void RemoveAt( int at )
	{
		if ( _pylons[at].Loop != 0 )
			_pylons.RemoveRange( _pylons[at].Loop == 1 ? at : at - 1, 2 );
		else
			_pylons.RemoveAt( at );
	}

	public void ChangeLevel( int by )
	{
		_level = Math.Clamp( _level + by, 0, _maxLevel );
		Refresh();
	}

	public void Undo()
	{
		if ( _pylons.Count == 0 )
			return;
		RemoveAt( _pylons.Count - 1 );
		Refresh();
	}

	private int Price => _loader.TrackPrice( _objectId, StartTile, _pylons );

	private List<(Vector2I Tile, int Level, float Yaw, int Loop)> Track => _station.Select( tile => (tile, 0, float.NaN, 0) ).Concat( _pylons ).ToList();

	/// <summary>Links the loop to the start pylon: the ground is taken and the track paid.</summary>
	public bool Finish()
	{
		int price = Price;
		if ( !CanLink() || !(_loader.Finance?.CanAfford( price ) ?? true) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			return false;
		}
		_loader.ShowTrackDraft( _objectId, _anchor, Track, closed: true, stationPoints: _stationPoints );
		if ( _buyStation != null && (!_loader.DraftHasTrain || !_buyStation()) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			Refresh();
			return false;
		}
		Keep( _pylons.Select( p => p.Tile ).Concat( _buyStation == null ? _station : new[] { StartTile, _station[^1] } ) );
		_loader.Finance?.Withdraw( price );
		Close();
		return true;
	}

	/// <summary>Leaves the station with the track it came with, unfinished.</summary>
	public void Cancel()
	{
		if ( _buyStation != null )
		{
			_loader.ClearTrackDraft();
			Close( false );
			return;
		}
		_pylons.Clear();
		_loader.ShowTrackDraft( _objectId, _anchor, Track, closed: false, stationPoints: _stationPoints );
		Keep( _station );
		Close();
	}

	private void Keep( IEnumerable<Vector2I> cells )
	{
		_terrain.Reserve( _anchor, cells.Distinct().Where( cell => _terrain.CanReserve( [cell] ) ).ToList() );
		_loader.KeepTrackDraft( _ride, _anchor );
	}

	private void Close( bool connect = true )
	{
		if ( _leave != null )
			UiWindowStack.Remove( _leave );
		_marks.QueueFree();
		_ghost.QueueFree();
		SetProcessInput( false );
		SetProcess( false );
		Name = "CoasterBuilderDone";
		QueueFree();
		if ( connect ) _done();
	}

	private static StandardMaterial3D Flat( Color colour ) => new()
	{
		AlbedoColor = colour,
		Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
		ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
		CullMode = BaseMaterial3D.CullModeEnum.Disabled,
	};

	private void Mark( IEnumerable<Vector2I> tiles, Material colour )
	{
		var (vertices, indices) = CoasterGuideMesh.Build( tiles, _loader.CoasterGuideCorner );
		if ( indices.Length == 0 ) return;
		using var arrays = new Godot.Collections.Array();
		arrays.Resize( (int)Mesh.ArrayType.Max );
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.Index] = indices;
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, arrays );
		_marks.AddChild( new MeshInstance3D
		{
			Mesh = mesh,
			MaterialOverride = colour,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		} );
	}

#if DEBUG
	public Node3D? DebugTrackGhost( Vector2I tile )
	{
		if ( !Allowed( tile ) ) return null;
		_hovered = tile;
		ShowGhost();
		return _ghost;
	}
#endif

	private void ShowGhost()
	{
		foreach ( var child in _ghost.GetChildren() )
			child.QueueFree();
		if ( _tool is not ("cb_track" or "cb_prefabloop") || _hovered is not { } tile ) return;
		bool closing = _tool == "cb_track" && tile == StartTile && CanLink();
		if ( !closing && !Allowed( tile ) ) return;
		var track = Track;
		int from = track.Count - 1;
		if ( _tool == "cb_prefabloop" )
		{
			track.Add( (tile, _level, float.NaN, 1) );
			track.Add( (CoasterLoopPlacement.ReturnTile( EndTile, tile ), _level, float.NaN, 2) );
		}
		else if ( !closing ) track.Add( (tile, _level, float.NaN, 0) );
		var points = _loader.DraftExtension( _objectId, _anchor, track, _stationPoints, from, closing );
		var blue = Flat( new Color( 0.2f, 0.6f, 1f, 0.55f ) );
		for ( int i = 1; i < points.Length; i++ )
		{
			var piece = points[i] - points[i - 1];
			if ( piece.LengthSquared() < 0.01f )
				continue;
			var part = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3( 4, 0.6f, piece.Length() ) }, MaterialOverride = blue };
			_ghost.AddChild( part );
			part.GlobalTransform = new Transform3D( Basis.LookingAt( piece.Normalized(), Mathf.Abs( piece.Normalized().Y ) > .999f ? Vector3.Right : Vector3.Up ), (points[i] + points[i - 1]) / 2 );
		}
	}

	private void Refresh()
	{
		_loader.ShowTrackDraft( _objectId, _anchor, Track, closed: false, stationPoints: _stationPoints );
		foreach ( var child in _marks.GetChildren() )
			child.QueueFree();
		var yellow = Flat( new Color( 1f, 0.82f, 0f, 0.55f ) );
		var blueMark = Flat( new Color( 0.2f, 0.6f, 1f, 0.8f ) );
		if ( _tool is "cb_track" or "cb_prefabloop" )
		{
			Mark( ValidTiles(), yellow );
			if ( _tool == "cb_track" && CanLink() )
				Mark( [StartTile], blueMark );
		}
		else
		{
			// A stacked support uses only one highlight. Blue takes precedence.
			Vector2I? moving = (uint)_moving < _pylons.Count ? _pylons[_moving].Tile : null;
			Mark( _pylons.Select( p => p.Tile ).Where( tile => tile != moving ), yellow );
			if ( moving is { } active ) Mark( [active], blueMark );
		}
		ShowGhost();
		bool french = GameOptions.Language == GameLanguage.French;
		_status.Text = french
			? $"Cliquer pour construire le support  ·  cliquer sur le support de départ pour relier  ·  étage {_level + 1}/{_maxLevel + 1}  ·  coût estimé {Price:N0}"
			: $"Click to build the support  ·  click the start support to link  ·  level {_level + 1}/{_maxLevel + 1}  ·  estimated cost {Price:N0}";
		_finish.Disabled = !CanLink();
	}
}
