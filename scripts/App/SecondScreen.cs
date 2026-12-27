using System.Collections.Generic;
using System.Linq;
using Godot;
using System;

public enum SecondScreenMode { Auto, Off, Preview }

/// <summary>
/// The lower screen of a dual screen handheld, fed by the AynThor plugin. Interface pieces
/// <see cref="Dock"/> onto it and go back to their place when there is only one screen.
/// The preview mode shows the lower screen in a corner of the main one, to work without the hardware.
/// </summary>
public sealed partial class SecondScreen : Node
{
	/// <summary>The Thor's lower panel, also the size of the preview.</summary>
	private static readonly Vector2I DefaultSize = new( 1240, 1080 );
	private const float PreviewScale = 0.5f;

	public static SecondScreen? Instance { get; private set; }

	/// <summary>True while interface pieces belong on the lower screen.</summary>
	public bool Active { get; private set; }
	public SubViewport Viewport { get; private set; } = null!;
	public event Action? Changed;

	private GodotObject? _plugin;
	private GodotObject? _renderer;
	private bool _screenRequested;
	private bool _physical;
	private CanvasLayer _previewLayer = null!;
	// Above the toolbar and the shortcuts, whatever the order they were docked in.
	private readonly CanvasLayer _dialogs = new() { Layer = 10 };
	private TextureRect _preview = null!;
	private Panel _frame = null!;
	private int? _finger;

	public override void _Ready()
	{
		Instance = this;
		ProcessMode = ProcessModeEnum.Always;
		GameOptions.EnsureLoaded();

		Viewport = new SubViewport { Name = "SecondViewport", Size = DefaultSize, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
			// Tooltips stay on the screen of their button.
			GuiEmbedSubwindows = true };
		AddChild( Viewport );

		var background = new ColorRect { Name = "Background", Color = UiTheme.Color( "lower_screen/background_background" ), MouseFilter = Control.MouseFilterEnum.Ignore };
		background.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		Viewport.AddChild( background );
		// The pad's focus frame, when the focused button is down here.
		var frame = new StyleBoxFlat { DrawCenter = false, BorderColor = Colors.Yellow };
		frame.SetBorderWidthAll( 6 );
		frame.SetCornerRadiusAll( 12 );
		_frame = new Panel { Visible = false, ZIndex = 1000, MouseFilter = Control.MouseFilterEnum.Ignore };
		_frame.AddThemeStyleboxOverride( "panel", frame );
		Viewport.AddChild( _dialogs );
		var top = new CanvasLayer { Layer = 100 };
		top.AddChild( _frame );
		Viewport.AddChild( top );

		_previewLayer = new CanvasLayer { Layer = 120, Visible = false };
		AddChild( _previewLayer );
		_preview = new TextureRect
		{
			Texture = Viewport.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			AnchorLeft = 1, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1,
			OffsetLeft = -DefaultSize.X * PreviewScale, OffsetTop = -DefaultSize.Y * PreviewScale,
		};
		_preview.GuiInput += OnPreviewInput;
		_previewLayer.AddChild( _preview );

		if ( Engine.HasSingleton( "AynThor" ) && ClassDB.ClassExists( "AynThorRenderer" ) )
		{
			_plugin = Engine.GetSingleton( "AynThor" );
			_renderer = ClassDB.Instantiate( "AynThorRenderer" ).AsGodotObject();
			AddChild( (Node)_renderer );
			// Raised on Android's interface thread.
			_plugin.Connect( "second_screen_input", Callable.From<int, float, float, int>( OnScreenInput ), (uint)ConnectFlags.Deferred );
		}
	}

	public override void _Process( double delta )
	{
		bool wanted = _plugin != null && GameOptions.SecondScreen != SecondScreenMode.Off;
		if ( wanted != _screenRequested )
		{
			_screenRequested = wanted;
			_plugin!.Call( wanted ? "init_screen" : "destroy_screen" );
		}

		_physical = wanted && _renderer!.Call( "is_window_available" ).AsBool();
		bool preview = !_physical && GameOptions.SecondScreen == SecondScreenMode.Preview;
		if ( _physical && _renderer!.Call( "get_second_screen_size" ).AsVector2I() is var size && size != Vector2I.Zero && size != Viewport.Size )
			Viewport.Size = size;
		_previewLayer.Visible = preview;

		bool active = _physical || preview;
		if ( active != Active )
		{
			Active = active;
			_finger = null;
			// Nothing is rendered for a screen nobody sees.
			Viewport.RenderTargetUpdateMode = active ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
			Changed?.Invoke();
		}

		if ( _physical )
			_renderer!.Call( "draw_viewport_texture", Viewport.GetTexture().GetRid() );
	}

	/// <summary>
	/// Keeps <paramref name="widget"/> on the lower screen while there is one, and frees it with
	/// <paramref name="owner"/>. <paramref name="arrange"/> is told where the widget now is.
	/// </summary>
	public static void Dock( Node owner, Control widget, Action<bool>? arrange = null, Node? host = null )
	{
		if ( Instance is not { } screen )
			return;
		var home = widget.GetParent();
		int index = widget.GetIndex();
		// A screen that hides the park's layers takes their lower pieces back with it.
		var layer = owner as CanvasLayer;
		void Place()
		{
			if ( !IsInstanceValid( widget ) || !IsInstanceValid( home ) )
				return;
			bool docked = screen.Active && layer?.Visible != false;
			var parent = docked ? host ?? screen.Viewport : home;
			if ( widget.GetParent() != parent )
			{
				widget.Reparent( parent, false );
				if ( !docked )
					home.MoveChild( widget, Math.Min( index, home.GetChildCount() - 1 ) );
			}
			arrange?.Invoke( docked );
		}
		void Forget()
		{
			screen.Changed -= Place;
			if ( IsInstanceValid( widget ) && widget.GetViewport() == screen.Viewport )
				widget.QueueFree();
		}
		screen.Changed += Place;
		owner.TreeExiting += Forget;
		if ( layer != null ) layer.VisibilityChanged += Place;
		// The owner may still be building its children.
		Callable.From( Place ).CallDeferred();
	}

	// The game's windows are laid out for 1920 by 1080: the widest must still fit down here.
	private const float AloneScale = 0.85f;
	private static readonly Vector2 AlonePivot = new( 0.2f, 0.35f );
	private const float DialogScale = 0.83f;

	/// <summary>Shows one of the park's windows on the lower screen, where it can be touched.</summary>
	public static void DockDialog( Node owner, Control dialog )
	{
		if ( Instance is not { } screen )
			return;
		void Refill() => Callable.From( () => screen.Fill( dialog ) ).CallDeferred();
		// On one screen the park's windows leave the lower right corner to the advisor.
		float alone = owner is PauseMenu ? 1 : AloneScale;
		void Resize( bool docked )
		{
			dialog.PivotOffsetRatio = docked ? Vector2.Zero : AlonePivot;
			dialog.Scale = Vector2.One * (docked ? DialogScale : alone);
			dialog.SetAnchorsAndOffsetsPreset( docked ? Control.LayoutPreset.TopLeft : Control.LayoutPreset.FullRect );
			if ( !docked )
				return;
			dialog.Position = Vector2.Zero;
			dialog.Size = (Vector2)screen.Viewport.Size / DialogScale;
		}
		Dock( owner, dialog, docked => { Refill(); Resize( docked ); }, screen._dialogs );
		// Some windows build their panel again at every opening.
		dialog.ChildEnteredTree += _ => Refill();
		dialog.VisibilityChanged += () => { 
			// Some windows stretch themselves again on opening.
			if ( dialog.Visible && screen.Shows( dialog ) ) { Resize( true ); dialog.MoveToFront(); }
			Refill();
		};
	}

	private readonly Dictionary<Control, (float[] Anchors, float[] Offsets)> _filled = new();

	// Down here a window takes the whole screen: its panel loses its margins.
	private void Fill( Control dialog )
	{
		if ( !IsInstanceValid( dialog ) )
			return;
		foreach ( var gone in _filled.Keys.Where( c => !IsInstanceValid( c ) ).ToList() )
			_filled.Remove( gone );
		var panels = dialog.GetChildren().OfType<Control>().Where( c => c is not ColorRect && c.AnchorRight == 1 && c.AnchorBottom == 1 )
			.Concat( dialog.FindChildren( "WindowPanel*", "Control", true, false ).Cast<Control>() )
			.SelectMany( p => p.Name.ToString().StartsWith( "WindowPanel" )
				? p.GetChildren().OfType<MarginContainer>().Cast<Control>().Prepend( p ) : new[] { p } )
			.Distinct().ToList();
		bool docked = Shows( dialog );
		// A shrunk window still dims the whole screen behind it.
		float spill = !docked && dialog.Scale.X < 1 ? 1000 : 0;
		foreach ( var shade in dialog.GetChildren().OfType<ColorRect>() )
		{
			shade.OffsetLeft = shade.OffsetTop = -spill;
			shade.OffsetRight = shade.OffsetBottom = spill;
		}
		foreach ( var panel in panels )
		{
			if ( docked )
			{
				if ( !_filled.ContainsKey( panel ) )
					_filled[panel] = (Sides.Select( panel.GetAnchor ).ToArray(), Sides.Select( panel.GetOffset ).ToArray());
				panel.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
			}
			else if ( _filled.Remove( panel, out var was ) )
				foreach ( var side in Sides )
				{
					panel.SetAnchor( side, was.Anchors[(int)side] );
					panel.SetOffset( side, was.Offsets[(int)side] );
				}
		}
	}

	private static readonly Side[] Sides = { Side.Left, Side.Top, Side.Right, Side.Bottom };

	/// <summary>Whether this control belongs to a window opened down here.</summary>
	public bool InWindow( Control control ) => _dialogs.IsAncestorOf( control );

	public bool Shows( Control control ) => control.GetViewport() == Viewport;

	public void Frame( Rect2? rect )
	{
		_frame.Visible = rect != null;
		if ( rect is not { } area )
			return;
		_frame.Position = area.Position;
		_frame.Size = area.Size;
	}

	public void Click( Vector2 at, MouseButton button, bool pressed )
	{
		Viewport.PushInput( new InputEventMouseMotion { Position = at, GlobalPosition = at }, true );
		Viewport.PushInput( new InputEventMouseButton
		{
			ButtonIndex = button, Pressed = pressed, Position = at, GlobalPosition = at,
			ButtonMask = !pressed ? 0 : button == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right,
		}, true );
	}

	// Actions are Android's MotionEvent ones. The first finger acts as the mouse.
	private void OnScreenInput( int action, float x, float y, int pointer )
	{
		var at = new Vector2( x, y );
		if ( action is 0 or 5 && _finger == null )
		{
			_finger = pointer;
			Click( at, MouseButton.Left, true );
		}
		else if ( pointer != _finger )
			return;
		else if ( action == 2 )
			Drag( at );
		else if ( action is 1 or 3 or 6 )
		{
			_finger = null;
			Click( at, MouseButton.Left, false );
		}
	}

	private void Drag( Vector2 at )
		=> Viewport.PushInput( new InputEventMouseMotion { Position = at, GlobalPosition = at, ButtonMask = MouseButtonMask.Left }, true );

	private void OnPreviewInput( InputEvent ev )
	{
		if ( ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } click )
			Click( click.Position * Viewport.Size / _preview.Size, MouseButton.Left, click.Pressed );
		else if ( ev is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Left) != 0 )
			Drag( motion.Position * Viewport.Size / _preview.Size );
		else
			return;
		_preview.AcceptEvent();
	}
}
