using Godot;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.World;
using System;
using System.Linq;

public sealed partial class KartBuilder : CanvasLayer
{
	private LevelLoader _level = null!;
	private IParkTerrainRuntime _terrain = null!;
	private KartTrackDraft _draft = null!;
	private Node3D _templates = null!, _site = null!;
	private readonly Node3D _view = new() { Name = "CircuitDraft" };
	private readonly Node3D _preview = new() { Name = "CircuitHint" };
	private readonly Label _status = new() { HorizontalAlignment = HorizontalAlignment.Center };
	private NativeCell? _hover;
	private Func<NativeKartTrack, bool> _buy = null!;
	private Button _finish = null!;
	private bool _closing;
	private bool _ownsPreview;
	private int _stationPrice;
	private System.Collections.Generic.HashSet<Vector2I> _blocked = null!;
	private static bool French => GameOptions.Language == GameLanguage.French;
	public int SectionCount => _draft.Path.Count;
	public bool Complete => _draft.Circuit != null;

	internal void Start( LevelLoader level, IParkTerrainRuntime terrain, Node3D site, KartTrackDraft draft, Node3D templates, Func<NativeKartTrack, bool> buy,
		System.Collections.Generic.HashSet<Vector2I>? pendingStation = null, int stationPrice = 0 )
	{
		(_level, _terrain, _site, _draft, _templates) = (level, terrain, site, draft, templates);
		_buy = buy;
		_blocked = pendingStation ?? level.CircuitExclusions( draft.Station );
		_ownsPreview = pendingStation != null;
		_stationPrice = stationPrice;
		level.AddChild( _view );
		level.AddChild( _preview );
		_view.AddChild( templates );
		var panel = new PanelContainer();
		panel.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize, 12 );
		panel.GrowHorizontal = Control.GrowDirection.Both;
		AddChild( panel );
		var layout = new VBoxContainer();
		panel.AddChild( layout );
		layout.AddChild( _status );
		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		layout.AddChild( buttons );
		Button Add( string name, string text, Action action )
		{
			var button = new Button { Name = name, Text = text, FocusMode = Control.FocusModeEnum.None };
			button.Pressed += action;
			buttons.AddChild( button );
			return button;
		}
		_finish = Add( "TrackBuild", French ? "Construire" : "Build", Finish );
		Add( "TrackUndo", French ? "Retirer le dernier" : "Undo section", Undo );
		Add( "TrackCancel", French ? "Annuler" : "Cancel", Cancel );
		UiWindowStack.Push( Cancel, blocksCamera: false );
		Refresh();
	}

	public bool IsSectionAvailable( int x, int y ) => _draft.Snap( x, y ) is { } cell && Available( cell );

	public Vector2I LastSection => new( _draft.Path[^1].X, _draft.Path[^1].Y );

	// World 00538fcd..00539003, 005391ba..005391de. Charge a confirmed
	// root, not its three linked tiles or the two built-in station sections.
	private int SectionPrice => OpenTP.Simulation.Finance.ConstructionCostCore.TrackCellCharge(
		_level.Finance!.Tuning.Costs, 0, _draft.Type == -4 ? 0x0b : 0x10 );

	public int Price => _stationPrice + (_draft.Path.Count - 2) * SectionPrice;

	private bool Available( NativeCell cell ) => _level.CanAddCircuitSection( cell, _blocked );

	private NativeCell? Under( Vector2 screen )
	{
		if ( GetViewport().GetCamera3D() is not { } camera ||
			!_terrain.TryProjectMouseToTerrainTileWorld( camera, screen, out var tile, out _ ) ) return null;
		var local = tile - _level.ParkShadeOrigin;
		return _draft.Snap( local.Y, local.X );
	}

	public override void _Input( InputEvent ev )
	{
		if ( ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse &&
			GetViewport().GuiGetHoveredControl() == null )
		{
			if ( Under( mouse.Position ) is { } goal && _draft.Extend( goal, Available ) ) Refresh();
			else UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
		}
		else if ( ev is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Backspace } ) Undo();
		else if ( ev is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Enter } ) Finish();
		else return;
		GetViewport().SetInputAsHandled();
	}

	public override void _Process( double delta )
	{
		var tile = Under( GetViewport().GetMousePosition() );
		if ( tile == _hover ) return;
		_hover = tile;
		ShowOptions();
	}

	private void Undo()
	{
		_draft.Undo();
		Refresh();
	}

	private static void Clear( Node3D parent, Node3D? except = null )
	{
		foreach ( var node in parent.GetChildren() )
			if ( node != except ) node.QueueFree();
	}

	private void Hint( NativeCell cell, Color color, float offset )
	{
		var centre = _level.ParkShadeOrigin + new Vector2I( cell.Y, cell.X );
		float y = _level.MapTileCentre( centre ).Y;
		var block = new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = new Vector3( 18, 0.4f, 18 ) },
			Position = new Vector3( (cell.X+1)*10, Math.Max( y, _site.Position.Y ) + offset, -(cell.Y+1)*10 ),
			MaterialOverride = new StandardMaterial3D { AlbedoColor = color,
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha },
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		_preview.AddChild( block );
	}

	private void ShowOptions()
	{
		Clear( _preview );
		if ( Complete ) return;
		Hint( _draft.Station.Return, new Color( 0.16f, 1, 0.45f, 0.8f ), 1 );
		var last = _draft.Path[^1];
		foreach ( var step in new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down } )
			if ( _draft.Snap( last.X + 2 * step.X, last.Y + 2 * step.Y ) is { } next &&
				_draft.Preview( next, Available ).Length == 1 )
				Hint( next, new Color( 1, 0.8f, 0.1f, 0.78f ), 1.3f );
		if ( _hover is { } goal )
			foreach ( var cell in _draft.Preview( goal, Available ) )
				Hint( cell, new Color( 0.1f, 0.65f, 1, 0.8f ), 1.6f );
	}

	private void Refresh()
	{
		Clear( _view, _templates );
		_level.DrawCircuit( _view, _templates, _draft.Path, Complete, _site.Position.Y );
		_status.Text = Complete ? (French ? "Circuit fermé" : "Circuit complete") :
			(French ? "Prolongez la piste jusqu’à la case verte" : "Extend the track to the green square");
		_status.Text += $"   ·   {_draft.Path.Count - 2} {(French ? "tronçons" : "sections")}   ·   ${Price}";
		_finish.Disabled = !Complete;
		ShowOptions();
	}

	private void Finish()
	{
		if ( _closing ) return;
		int charge = Price;
		if ( _draft.Circuit is not { } track || !_level.Finance!.CanAfford( charge ) ||
			!_draft.Path.Skip( 2 ).All( Available ) || !_buy( track ) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			return;
		}
		if ( _ownsPreview ) _level.Finance.PayTiles( _draft.Path.Count - 2, SectionPrice );
		else _level.Finance.Withdraw( charge );
		Cancel();
	}

	public void Cancel()
	{
		_closing = true;
		SetProcessInput( false );
		SetProcess( false );
		QueueFree();
	}

	public override void _ExitTree()
	{
		UiWindowStack.Remove( Cancel );
		if ( _ownsPreview && IsInstanceValid( _site ) ) _site.QueueFree();
		if ( IsInstanceValid( _view ) ) _view.QueueFree();
		if ( IsInstanceValid( _preview ) ) _preview.QueueFree();
	}
}
