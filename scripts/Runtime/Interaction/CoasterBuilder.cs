using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Track building after a station is placed: a click sets a pylon, the level keys raise or
/// lower the next one, and the loop closes back at the station.
/// </summary>
public sealed partial class CoasterBuilder : CanvasLayer
{
	private const int MinPylons = 3;

	private LevelLoader _loader = null!;
	private IParkTerrainRuntime _terrain = null!;
	private Node3D _ride = null!;
	private int _objectId, _level, _maxLevel;
	private Vector2I _anchor;
	private Action _done = null!;
	private Action _leave = null!;
	private readonly List<(Vector2I Tile, int Level)> _pylons = [];
	private Label _status = null!;
	private Button _finish = null!;

	public void Start( LevelLoader loader, IParkTerrainRuntime terrain, Node3D ride, int objectId, Vector2I anchor,
		Action done )
	{
		(_loader, _terrain, _ride, _objectId, _anchor, _done) = (loader, terrain, ride, objectId, anchor, done);
		_maxLevel = loader.PylonRulesOf( objectId ).MaxStacked - 1;
		Name = "CoasterBuilder";
		Layer = 5;
		BuildPanel();
		_leave = Cancel;
		UiWindowStack.Push( _leave, blocksCamera: false );
		Refresh();
	}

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
		_finish = Add( "Finish", "Close the loop (Enter)", "Fermer la boucle (Entrée)", () => Finish() );
		Add( "NoTrack", "No track (Escape)", "Sans piste (Échap)", Cancel );
	}

	public override void _Input( InputEvent ev )
	{
		if ( ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click &&
			 GetViewport().GuiGetHoveredControl() == null )
		{
			if ( TileUnder( click.Position ) is { } tile )
				AddPylon( tile );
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

	/// <summary>A pylon on free ground, or above one already set.</summary>
	public bool AddPylon( Vector2I tile )
	{
		bool taken = _pylons.Any( p => p.Tile == tile && p.Level == _level );
		bool free = _pylons.Any( p => p.Tile == tile ) || _terrain.CanReserve( [tile] );
		if ( taken || !free )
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

	private int Price => _loader.TrackPrice( _objectId, _anchor, _pylons );

	/// <summary>Closes the loop: the ground is taken and the track paid.</summary>
	public bool Finish()
	{
		int price = Price;
		if ( _pylons.Count < MinPylons || !(_loader.Finance?.CanAfford( price ) ?? true) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			return false;
		}
		_terrain.Reserve( _anchor, _pylons.Select( p => p.Tile ).Distinct().ToList() );
		_loader.Finance?.Withdraw( price );
		_loader.KeepTrackDraft( _ride );
		Close();
		return true;
	}

	public void Cancel()
	{
		_loader.ClearTrackDraft();
		Close();
	}

	private void Close()
	{
		UiWindowStack.Remove( _leave );
		SetProcessInput( false );
		Name = "CoasterBuilderDone";
		QueueFree();
		_done();
	}

	private void Refresh()
	{
		_loader.ShowTrackDraft( _objectId, _anchor, _pylons );
		bool french = GameOptions.Language == GameLanguage.French;
		_status.Text = french
			? $"Cliquez pour poser un pylône ({MinPylons} au moins)  ·  pylônes {_pylons.Count}  ·  étage {_level + 1}/{_maxLevel + 1}  ·  coût estimé {Price:N0}"
			: $"Click to set a pylon ({MinPylons} at least)  ·  pylons {_pylons.Count}  ·  level {_level + 1}/{_maxLevel + 1}  ·  estimated cost {Price:N0}";
		_finish.Disabled = _pylons.Count < MinPylons;
	}
}
