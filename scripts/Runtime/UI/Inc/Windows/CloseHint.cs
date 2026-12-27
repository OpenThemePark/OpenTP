using Godot;

/// <summary>
/// How a window is closed, after what the player is using: with the mouse or the keyboard, the
/// cross in its corner; with a pad, no cross, and its button written under the window.
/// </summary>
internal sealed partial class CloseHint : Control
{
	private const float Height = 56, Icon = 40, Gap = 10;
	private const int FontSize = 28;

	private static string Text => GameOptions.Language == GameLanguage.French ? "Fermer" : "Close";

	public override void _Ready()
	{
		TopLevel = true; // placed against the window, not the button
		MouseFilter = MouseFilterEnum.Ignore;
		ZIndex = 100;
		TextureFilter = TextureFilterEnum.LinearWithMipmaps;
		ProcessMode = ProcessModeEnum.Always;
	}

	public override void _Process( double delta )
	{
		if ( GetParent() is not BaseButton cross )
			return;
		bool pad = GamepadControls.PadInUse;
		// Hidden, not removed: the pad's rules still find the window's close button.
		cross.SelfModulate = new Color( 1, 1, 1, pad ? 0 : 1 );
		cross.MouseFilter = pad ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
		Visible = pad && cross.IsVisibleInTree() && WindowPanel( cross ) is not null;
		if ( !Visible || WindowPanel( cross ) is not { } panel )
			return;
		var area = panel.GetGlobalTransform() * new Rect2( Vector2.Zero, panel.Size );
		var font = ThemeDB.FallbackFont;
		Size = new Vector2( Icon + Gap + font.GetStringSize( Text, HorizontalAlignment.Left, -1, FontSize ).X + 40, Height );
		var screen = GetViewportRect().Size;
		// Under the window's right corner, or just inside it when the window reaches the edge.
		float y = area.End.Y + 8 + Height <= screen.Y ? area.End.Y + 8 : area.End.Y - Height - 8;
		GlobalPosition = new Vector2( area.End.X - Size.X, y );
		QueueRedraw();
	}

	// The window's panel is the one its wavy backdrop fills.
	private static Control? WindowPanel( Node from )
	{
		for ( var node = from.GetParent(); node is Control control; node = node.GetParent() )
			foreach ( var child in control.GetChildren() )
				if ( child is WaveBackground )
					return control;
		return null;
	}

	public override void _Draw()
	{
		var plate = new StyleBoxFlat { BgColor = UiTheme.Color( "pad/close_plate" ) };
		plate.SetCornerRadiusAll( (int)Height / 2 );
		DrawStyleBox( plate, new Rect2( Vector2.Zero, Size ) );
		DrawTextureRect( GD.Load<Texture2D>( GameOptions.PadIcon( "circle" ) ),
			new Rect2( 14, (Height - Icon) / 2, Icon, Icon ), false );
		DrawString( ThemeDB.FallbackFont, new Vector2( 14 + Icon + Gap, Height / 2 + FontSize * 0.36f ), Text,
			HorizontalAlignment.Left, -1, FontSize, Colors.White );
	}
}
