using Godot;
using System;

/// <summary>
/// What the park's windows share: the wavy backdrop, plain folder tabs on a plain content
/// sheet, and the help and close buttons.
/// </summary>
internal static partial class IncWindowSkin
{
	public static Color SheetColour => UiTheme.Color( "window/sheet" );
	private static Color IdleColour => UiTheme.Color( "window/tab_idle" );

	/// <summary>The texture of one state of an interface model, such as a button of ui.wad.</summary>
	public static Texture2D? Picture( LevelLoader loader, string model, int state = 0 )
	{
		var node = loader.BuildUiMd2DefaultPreviewNode( model, state );
		var meshes = node.FindChildren( "*", nameof(MeshInstance3D), true, false );
		var texture = meshes.Count > 0 && meshes[0] is MeshInstance3D mesh
			? (mesh.GetActiveMaterial( 0 ) as BaseMaterial3D)?.AlbedoTexture : null;
		node.Free();
		return texture;
	}

	/// <summary>The black, rimmed screen that lists, pictures and figures are shown on.</summary>
	public static StyleBoxFlat Screen( float scale = 1 )
	{
		var box = Box( UiTheme.Color( "window/box_2" ), Round( 12, scale ), Round( 10, scale ) );
		box.BorderColor = UiTheme.Color( "window/screen_rim" );
		box.SetBorderWidthAll( UiTheme.Size( "screen_rim" ) );
		return box;
	}

	public static Control CenteredPanel( Vector2 size )
	{
		var panel = new Control { Name = "WindowPanel" };
		panel.SetAnchorsPreset( Control.LayoutPreset.Center );
		panel.OffsetLeft = -size.X / 2;
		panel.OffsetTop = -size.Y / 2;
		panel.OffsetRight = size.X / 2;
		panel.OffsetBottom = size.Y / 2;
		return panel;
	}

	public static void Backdrop( Control panel )
	{
		var waves = new WaveBackground();
		waves.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		panel.AddChild( waves );
	}

	/// <summary>The plain panel the tabs rest on.</summary>
	public static PanelContainer Sheet( float scale = 1 )
	{
		var sheet = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		var box = Box( SheetColour, Round( 14, scale ), Round( 14, scale ) );
		box.CornerRadiusTopLeft = 0;
		// Every sheet and screen of the windows wears the same rim, as wide as the files say.
		box.SetBorderWidthAll( UiTheme.Size( "screen_rim" ) );
		sheet.AddThemeStyleboxOverride( "panel", box );
		UiTheme.Follow( sheet, () =>
		{
			box.BgColor = SheetColour;
			box.BorderColor = UiTheme.Color( "window/screen_rim" );
		} );
		return sheet;
	}

	/// <summary>A tab around an icon button; <see cref="Select"/> opens or dims it.</summary>
	public static PanelContainer Folder( Control icon, float scale )
	{
		var tab = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		tab.AddChild( icon );
		icon.AddToGroup( "window_tab" ); // the shoulder buttons of the pad
		Paint( tab, false, scale );
		return tab;
	}

	public static void Select( Control icon, bool open, float scale )
	{
		icon.SetMeta( "tab_open", open );
		if ( icon.GetParent() is PanelContainer tab )
			Paint( tab, open, scale );
	}

	private static void Paint( PanelContainer tab, bool open, float scale )
	{
		var box = Box( open ? SheetColour : IdleColour, Round( 12, scale ), Round( 5, scale ) );
		box.CornerRadiusBottomLeft = box.CornerRadiusBottomRight = 0;
		tab.AddThemeStyleboxOverride( "panel", box );
	}

	/// <summary>
	/// The original's gauge: red to green over the whole width, shown up to the value.
	/// </summary>
	public static void DrawGauge( CanvasItem on, Rect2 bar, float value )
	{
		on.DrawRect( bar, UiTheme.Color( "window/draw_rect" ) );
		float filled = bar.Size.X * Mathf.Clamp( value, 0, 1 );
		const int Segments = 32;
		float step = bar.Size.X / Segments;
		for ( int i = 0; i < Segments && i * step < filled; i++ )
		{
			float t = i / (Segments - 1f);
			on.DrawRect( new Rect2( bar.Position.X + i * step, bar.Position.Y, Mathf.Min( step + 0.5f, filled - i * step ), bar.Size.Y ),
				t < 0.5f ? new Color( 1, t * 2, 0 ) : new Color( 2 * (1 - t), 1 - (t - 0.5f) * 0.3f, 0 ) );
		}
	}

	public static Label Title( string text, float scale, int size = 22 )
	{
		var label = new Label { Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
		label.AddThemeFontSizeOverride( "font_size", Round( size, scale ) );
		label.AddThemeColorOverride( "font_color", Colors.White );
		return label;
	}

	/// <summary>The rim of the game's screens, as wide as the theme says.</summary>
	public static StyleBoxFlat Rim( StyleBoxFlat box )
	{
		box.SetBorderWidthAll( UiTheme.Size( "screen_rim" ) );
		box.BorderColor = UiTheme.Color( "window/screen_rim" );
		return box;
	}

	public static Button Help( float size, Action? pressed = null )
	{
		var button = new RoundButton( "?", UiTheme.Color( "window/button" ), size ) { Name = "Help", TooltipText = "Help", Disabled = pressed == null };
		if ( pressed != null )
			button.Pressed += pressed;
		button.AddToGroup( "window_help" );
		return button;
	}

	public static Button Close( float size, Action pressed )
	{
		var button = new RoundButton( "", UiTheme.Color( "window/button_2" ), size ) { Name = "Close", TooltipText = "Close" };
		button.Pressed += pressed;
		button.AddToGroup( "window_close" );
		button.AddChild( new CloseHint() );
		return button;
	}

	public static StyleBoxFlat Box( Color colour, int radius, int margin )
	{
		var box = new StyleBoxFlat { BgColor = colour };
		box.SetCornerRadiusAll( radius );
		box.SetContentMarginAll( margin );
		return box;
	}

	private static int Round( float value, float scale ) => Mathf.RoundToInt( value * scale );

	/// <summary>A round button with a question mark, or a drawn cross when it has no letter.</summary>
	private sealed partial class RoundButton : Button
	{
		private readonly string _letter;
		private readonly Color _colour;

		public RoundButton( string letter, Color colour, float size )
		{
			_letter = letter;
			_colour = colour;
			CustomMinimumSize = new Vector2( size, size );
			SizeFlagsVertical = SizeFlags.ShrinkCenter;
			SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
			FocusMode = FocusModeEnum.None;
			MouseDefaultCursorShape = CursorShape.PointingHand;
			foreach ( var state in new[] { "normal", "hover", "pressed", "disabled", "focus" } )
				AddThemeStyleboxOverride( state, new StyleBoxEmpty() );
			Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		}

		public override void _Draw()
		{
			var centre = Size / 2;
			float radius = Mathf.Min( Size.X, Size.Y ) / 2 - 1;
			var mode = GetDrawMode();
			var fill = mode == DrawMode.Hover ? _colour.Lightened( 0.25f ) : mode == DrawMode.Pressed ? _colour.Darkened( 0.25f ) : _colour;
			float alpha = Disabled ? 0.45f : 1;
			var white = Colors.White with { A = alpha };
			DrawCircle( centre, radius, white, true, -1, true );
			DrawCircle( centre, radius * 0.86f, fill with { A = alpha }, true, -1, true );
			if ( _letter.Length == 0 )
			{
				float arm = radius * 0.36f, width = radius * 0.2f;
				DrawLine( centre - new Vector2( arm, arm ), centre + new Vector2( arm, arm ), white, width, true );
				DrawLine( centre + new Vector2( -arm, arm ), centre + new Vector2( arm, -arm ), white, width, true );
				return;
			}
			var font = GetThemeFont( "font" );
			int size = (int)(radius * 1.3f);
			DrawString( font, new Vector2( 0, centre.Y + (font.GetAscent( size ) - font.GetDescent( size )) / 2 ), _letter,
				HorizontalAlignment.Center, Size.X, size, white );
		}

		public override void _Notification( int what )
		{
			if ( what is (int)NotificationMouseEnter or (int)NotificationMouseExit )
				QueueRedraw();
		}
	}
}
