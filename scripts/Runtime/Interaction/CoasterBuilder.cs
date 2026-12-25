using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Track building after a station is placed, as the original does it: the station comes with
/// its pylons and an open track, yellow cells show where the next pylon may go, a blue ghost
/// follows the mouse and a click on the start pylon links the loop. The reach and turn limits
/// are read off the shipped designs, not traced in Game.exe.
/// </summary>
public sealed partial class CoasterBuilder : CanvasLayer
{
	// uiMinPlaceDist and uiMaxPlaceDist have no value in the data: no shipped pylon is nearer
	// than three cells, and nearly all are within eight.
	private const int MinReach = 3, MaxReach = 8, MinPylons = 2;

	private LevelLoader _loader = null!;
	private IParkTerrainRuntime _terrain = null!;
	private Node3D _ride = null!;
	private int _objectId, _level, _maxLevel;
	private Vector2I _anchor;
	private Vector2I[] _station = [];
	private Action _done = null!;
	private Action _leave = null!;
	private readonly List<(Vector2I Tile, int Level)> _pylons = [];
	private readonly Node3D _marks = new() { Name = "build_marks" };
	private readonly Node3D _ghost = new() { Name = "build_ghost" };
	private Vector2I? _hovered;
	private Label _status = null!;
	private Button _finish = null!;

	public void Start( LevelLoader loader, IParkTerrainRuntime terrain, Node3D ride, TpiObjectInfo info, Vector2I anchor,
		Action done )
	{
		(_loader, _terrain, _ride, _objectId, _anchor, _done) = (loader, terrain, ride, info.Id, anchor, done);
		_station = LevelLoader.StationPylons( info, anchor );
		_maxLevel = loader.PylonRulesOf( _objectId ).MaxStacked - 1;
		Name = "CoasterBuilder";
		Layer = 5;
		if ( _station.Length == 0 )
		{
			Close();
			return;
		}
		loader.AddChild( _marks );
		loader.AddChild( _ghost );
		BuildPanel();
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
		Add( "Lower", "Lower (Page Down)", "Baisser (Page suiv.)", () => ChangeLevel( -1 ) );
		Add( "Raise", "Raise (Page Up)", "Monter (Page préc.)", () => ChangeLevel( 1 ) );
		Add( "Undo", "Undo (Backspace)", "Annuler le dernier (Retour)", Undo );
		_finish = Add( "Finish", "Link to the start (Enter)", "Relier au départ (Entrée)", () => Finish() );
		Add( "NoTrack", "Stop here (Escape)", "Arrêter là (Échap)", Cancel );
	}

	public override void _Input( InputEvent ev )
	{
		if ( ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click &&
			 GetViewport().GuiGetHoveredControl() == null )
		{
			if ( TileUnder( click.Position ) is { } tile )
			{
				if ( tile == StartTile ) Finish();
				else AddPylon( tile );
			}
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

	/// <summary>Within reach, no sharper than a right angle, on free ground or over an own pylon.</summary>
	private bool Allowed( Vector2I tile )
	{
		var step = (Vector2)(tile - EndTile);
		float reach = step.Length();
		return reach >= MinReach && reach <= MaxReach && step.Dot( EndTile - Before ) >= 0 &&
			!_station.Contains( tile ) && (_pylons.Any( p => p.Tile == tile ) || _terrain.CanReserve( [tile] ));
	}

	public Godot.Collections.Array<Vector2I> ValidTiles()
	{
		var tiles = new Godot.Collections.Array<Vector2I>();
		for ( int x = -MaxReach; x <= MaxReach; x++ )
			for ( int y = -MaxReach; y <= MaxReach; y++ )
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
		_pylons.Add( (tile, _level) );
		UiSoundPlayer.Play( UiSoundPlayer.UiSound.LaySmall );
		Refresh();
		return true;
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
		_pylons.RemoveAt( _pylons.Count - 1 );
		Refresh();
	}

	private int Price => _loader.TrackPrice( _objectId, _station[^1], StartTile, _pylons );

	private List<(Vector2I Tile, int Level)> Track => _station.Select( tile => (tile, 0) ).Concat( _pylons ).ToList();

	/// <summary>Links the loop to the start pylon: the ground is taken and the track paid.</summary>
	public bool Finish()
	{
		int price = Price;
		if ( !CanLink() || !(_loader.Finance?.CanAfford( price ) ?? true) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			return false;
		}
		_loader.ShowTrackDraft( _objectId, _anchor, Track, closed: true );
		Keep( _pylons.Select( p => p.Tile ).Prepend( StartTile ) );
		_loader.Finance?.Withdraw( price );
		Close();
		return true;
	}

	/// <summary>Leaves the station with the track it came with, unfinished.</summary>
	public void Cancel()
	{
		_pylons.Clear();
		_loader.ShowTrackDraft( _objectId, _anchor, Track, closed: false );
		Keep( [StartTile] );
		Close();
	}

	private void Keep( IEnumerable<Vector2I> cells )
	{
		_terrain.Reserve( _anchor, cells.Distinct().Where( cell => _terrain.CanReserve( [cell] ) ).ToList() );
		_loader.KeepTrackDraft( _ride, _anchor );
	}

	private void Close()
	{
		if ( _leave != null )
			UiWindowStack.Remove( _leave );
		_marks.QueueFree();
		_ghost.QueueFree();
		SetProcessInput( false );
		SetProcess( false );
		Name = "CoasterBuilderDone";
		QueueFree();
		_done();
	}

	private static StandardMaterial3D Flat( Color colour ) => new()
	{
		AlbedoColor = colour,
		Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
		ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
		CullMode = BaseMaterial3D.CullModeEnum.Disabled,
	};

	private void Mark( Vector2I tile, Material colour )
	{
		var mark = new MeshInstance3D
		{
			Mesh = new PlaneMesh { Size = new Vector2( 10, 10 ) },
			MaterialOverride = colour,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		_marks.AddChild( mark );
		mark.GlobalTransform = new Transform3D( Basis.Identity, _loader.MapTileCentre( tile ) + Vector3.Up * 0.35f );
	}

	private void ShowGhost()
	{
		foreach ( var child in _ghost.GetChildren() )
			child.QueueFree();
		if ( _hovered is not { } tile || !(Allowed( tile ) || tile == StartTile && CanLink()) )
			return;
		Vector3 Top( Vector2I at, int level ) => _loader.MapTileCentre( at ) + Vector3.Up * (10.5f + level * 18.88f);
		var from = Top( EndTile, _pylons.Count > 0 ? _pylons[^1].Level : 0 );
		var to = Top( tile, tile == StartTile ? 0 : _level );
		var onward = (_loader.MapTileCentre( EndTile ) - _loader.MapTileCentre( Before )).Normalized() * from.DistanceTo( to ) / 3;
		var curve = new Curve3D();
		curve.AddPoint( from, Vector3.Zero, onward );
		curve.AddPoint( to );
		var points = curve.TessellateEvenLength( 6, 3f );
		var blue = Flat( new Color( 0.2f, 0.6f, 1f, 0.55f ) );
		for ( int i = 1; i < points.Length; i++ )
		{
			var piece = points[i] - points[i - 1];
			if ( piece.LengthSquared() < 0.01f )
				continue;
			var part = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3( 4, 0.6f, piece.Length() ) }, MaterialOverride = blue };
			_ghost.AddChild( part );
			part.GlobalTransform = new Transform3D( Basis.LookingAt( piece.Normalized(), Vector3.Up ), (points[i] + points[i - 1]) / 2 );
		}
	}

	private void Refresh()
	{
		_loader.ShowTrackDraft( _objectId, _anchor, Track, closed: false );
		foreach ( var child in _marks.GetChildren() )
			child.QueueFree();
		var yellow = Flat( new Color( 1f, 0.82f, 0f, 0.55f ) );
		foreach ( var tile in ValidTiles() )
			Mark( tile, yellow );
		if ( CanLink() )
			Mark( StartTile, Flat( new Color( 0.2f, 0.6f, 1f, 0.8f ) ) );
		ShowGhost();
		bool french = GameOptions.Language == GameLanguage.French;
		_status.Text = french
			? $"Cliquer pour construire le support  ·  cliquer sur le support de départ pour relier  ·  étage {_level + 1}/{_maxLevel + 1}  ·  coût estimé {Price:N0}"
			: $"Click to build the support  ·  click the start support to link  ·  level {_level + 1}/{_maxLevel + 1}  ·  estimated cost {Price:N0}";
		_finish.Disabled = !CanLink();
	}
}
