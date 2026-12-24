using Godot;
using System;

/// <summary>Game menu in the upper-right corner of the park view.</summary>
public sealed partial class IncCameraCluster : Button
{
	public void Init( GameUiScale scale, Action openMenu )
	{
		Name = "hud_Menu";
		TooltipText = GameOptions.Language == GameLanguage.French ? "Menu du jeu" : "Game menu";
		AnchorLeft = AnchorRight = 1f;
		OffsetLeft = -scale.F( 56 );
		OffsetRight = -scale.F( 10 );
		OffsetTop = scale.F( 10 );
		OffsetBottom = scale.F( 56 );
		FocusMode = FocusModeEnum.None;
		MouseDefaultCursorShape = CursorShape.PointingHand;
		foreach ( var state in new[] { "normal", "hover", "pressed", "focus" } )
			AddThemeStyleboxOverride( state, new StyleBoxEmpty() );
		MouseEntered += QueueRedraw;
		MouseExited += QueueRedraw;
		Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		Pressed += openMenu;
	}

	public override void _Draw()
	{
		var centre = Size / 2f;
		float radius = Mathf.Min( Size.X, Size.Y ) / 2f - 3f;
		DrawCircle( centre, radius, IsHovered() ? new Color( "2f86c8" ) : new Color( "17466e" ), antialiased: true );
		DrawArc( centre, radius, 0, Mathf.Tau, 48, IncHudOverlay.EdgeColour, 3f, true );
		foreach ( float y in new[] { -0.3f, 0f, 0.3f } )
			DrawRect( new Rect2( centre + new Vector2( -0.44f, y - 0.07f ) * radius, new Vector2( 0.88f, 0.14f ) * radius ), Colors.White );
	}
}
