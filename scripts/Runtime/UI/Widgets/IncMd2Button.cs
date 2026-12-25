using Godot;

/// <summary>
/// A clickable Control that renders a TPI b_-prefix button using the MD2 6-state filmstrip
/// via <see cref="Md2StateControl"/>. Replaces the FSH-based <see cref="IncButton"/> for
/// 3-D accurate button rendering.
///
/// Interaction states map to MD2 state indices:
///   Normal   → 0   Hover    → 2   Pressed  → 3   Active/toggled → 4   Disabled → 1
///
/// All button state changes stay at the same screen position because only the material
/// (texture) changes — the quad geometry and camera framing remain fixed.
/// </summary>
public sealed partial class IncMd2Button : Control
{
	// ── Signals ───────────────────────────────────────────────────────────────

	[Signal] public delegate void PressedEventHandler();
	[Signal] public delegate void ToggledEventHandler( bool active );

	// ── Fields ────────────────────────────────────────────────────────────────

	private readonly Md2StateControl _display;
	private bool _disabled;
	private bool _toggle;
	private bool _active;   // for toggle mode
	private bool _hovering;
	private bool _pressing;

	// ── Construction ──────────────────────────────────────────────────────────

	private IncMd2Button( Md2StateControl display )
	{
		_display     = display;
		MouseFilter  = MouseFilterEnum.Stop;
		ClipContents = false;
	}

	/// <summary>
	/// Creates a 3-D MD2 button from an explicit MD2 filename (e.g. "tab_arides.MD2").
	/// Used for tab buttons and any non-b_ prefixed MD2.
	/// </summary>
	public static IncMd2Button CreateFromMd2(
		LevelLoader loader,
		string md2File,
		Vector2 size,
		string tooltip = "",
		bool toggle = false,
		UiSoundPlayer.UiSound sound = UiSoundPlayer.UiSound.Button )
	{
		var display = Md2StateControl.Create( loader, md2File, size );
		display.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );

		var stem = System.IO.Path.GetFileNameWithoutExtension( md2File );
		var btn = new IncMd2Button( display )
		{
			Name              = $"Md2Button_{stem}",
			Size              = size,
			CustomMinimumSize = size,
			TooltipText       = tooltip,
			_toggle           = toggle,
		};
		btn.AddChild( display );

		btn.Pressed += () => UiSoundPlayer.Play( sound );
		return btn;
	}

	/// <summary>
	/// Creates a 3-D MD2 button for the given bare stem (e.g. "okay", "cancel", "close").
	/// The MD2 file b_{stem}.MD2 is loaded from ui.wad.
	/// </summary>
	public static IncMd2Button Create(
		LevelLoader loader,
		string stem,
		Vector2 size,
		string tooltip = "",
		bool toggle = false,
		UiSoundPlayer.UiSound sound = UiSoundPlayer.UiSound.Button )
	{
		// The coaster panel's models are cb_{name}.MD2.
		var display = Md2StateControl.Create( loader, stem.StartsWith( "cb_" ) ? $"{stem}.MD2" : $"b_{stem}.MD2", size );
		display.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );

		var btn = new IncMd2Button( display )
		{
			Name              = $"Md2Button_{stem}",
			Size              = size,
			CustomMinimumSize = size,
			TooltipText       = tooltip,
			_toggle           = toggle,
		};
		btn.AddChild( display );

		btn.Pressed += () => UiSoundPlayer.Play( sound );
		return btn;
	}

	// ── Public API ────────────────────────────────────────────────────────────

	public bool Disabled
	{
		get => _disabled;
		set
		{
			_disabled   = value;
			MouseFilter = value ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
			RefreshState();
		}
	}

	/// <summary>For toggle-mode buttons: set the active (pressed-in) state directly.</summary>
	public void SetActive( bool active )
	{
		_active = active;
		RefreshState();
	}

	public bool IsActive => _active;

	// ── Input ─────────────────────────────────────────────────────────────────

	public override void _GuiInput( InputEvent @event )
	{
		if ( _disabled ) return;

		if ( @event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left )
		{
			if ( mouse.Pressed )
			{
				_pressing = true;
				_display.SetState( Md2StateControl.StateHiDown );
				AcceptEvent();
			}
			else if ( _pressing )
			{
				_pressing = false;
				if ( _hovering )
				{
					if ( _toggle )
					{
						_active = !_active;
						EmitSignal( SignalName.Toggled, _active );
					}
					EmitSignal( SignalName.Pressed );
				}
				RefreshState();
				AcceptEvent();
			}
			return;
		}
	}

	public override void _Notification( int what )
	{
		if ( _disabled ) return;

		switch ( (long)what )
		{
			case NotificationMouseEnter:
				_hovering = true;
				RefreshState();
				break;
			case NotificationMouseExit:
				_hovering = false;
				_pressing = false;
				RefreshState();
				break;
		}
	}

	// ── State helpers ─────────────────────────────────────────────────────────

	private void RefreshState()
	{
		if ( _disabled )
		{
			_display.SetState( Md2StateControl.StateDisabled );
			return;
		}

		if ( _pressing && _hovering )
		{
			_display.SetState( Md2StateControl.StateHiDown );
			return;
		}

		if ( _active )
		{
			_display.SetState( _hovering
				? Md2StateControl.StateActiveHover
				: Md2StateControl.StateActive );
			return;
		}

		_display.SetState( _hovering ? Md2StateControl.StateHover : Md2StateControl.StateNormal );
	}
}
