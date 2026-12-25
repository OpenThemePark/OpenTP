using Godot;
using System;

// What the island screen offers, along the bottom, and the question asked before leaving it.
public sealed partial class LobbyController
{
	private Control _hints = null!;
	private Control? _leave;

	/// <summary>True while the question about the main menu is on screen.</summary>
	public bool AskingToLeave => _leave != null;

	private static string T( string english, string french )
		=> GameOptions.Language == GameLanguage.French ? french : english;

	private static Control Plate( Control content )
	{
		var plate = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		var box = new StyleBoxFlat { BgColor = new Color( 0, 0, 0, 0.6f ) };
		box.SetCornerRadiusAll( 18 );
		box.SetContentMarginAll( 18 );
		plate.AddThemeStyleboxOverride( "panel", box );
		plate.AddChild( content );
		return plate;
	}

	// A picture of the button, or the key, then what it does. Clicking it does the same.
	private static Button Hint( string text, string? icon, Action pressed )
	{
		var button = new Button { Text = text, Flat = true, FocusMode = Control.FocusModeEnum.None,
			MouseDefaultCursorShape = Control.CursorShape.PointingHand };
		button.AddThemeFontSizeOverride( "font_size", 34 );
		button.AddThemeColorOverride( "font_outline_color", Colors.Black );
		button.AddThemeConstantOverride( "outline_size", 8 );
		if ( icon != null )
		{
			button.Icon = GD.Load<Texture2D>( icon );
			button.AddThemeConstantOverride( "icon_max_width", 56 );
			button.CustomMinimumSize = new Vector2( 0, 60 );
		}
		button.Pressed += pressed;
		return button;
	}

	private void BuildHints( Control screen )
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride( "separation", 30 );
		bool pad = Input.GetConnectedJoypads().Count > 0;
		string? Icon( string prompt ) => pad ? GameOptions.PadIcon( prompt ) : null;
		row.AddChild( Hint( pad ? "" : "←", Icon( "l1" ), () => Step( -1 ) ) );
		row.AddChild( Hint( T( "Island", "Île" ) + (pad ? "" : "  →"), Icon( "r1" ), () => Step( 1 ) ) );
		row.AddChild( Hint( (pad ? "" : T( "Enter  ", "Entrée  " )) + T( "Confirm", "Valider" ), Icon( "cross" ), Enter ) );
		row.AddChild( Hint( (pad ? "" : "Échap  ") + T( "Back", "Retour" ), Icon( "circle" ), () => Cancel() ) );
		_hints = row; // bare: only the park's prompts sit on a plate
		screen.AddChild( _hints );
		_hints.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.BottomRight, margin: 30 );
		_hints.GrowHorizontal = Control.GrowDirection.Begin;
		_hints.GrowVertical = Control.GrowDirection.Begin;
	}

	private void AskToLeave()
	{
		var shade = new ColorRect { Color = new Color( 0, 0, 0, 0.55f ) };
		shade.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		var column = new VBoxContainer();
		column.AddThemeConstantOverride( "separation", 30 );
		var question = new Label { Text = T( "Are you sure you want to return to the menu?", "Voulez-vous vraiment revenir au menu ?" ),
			HorizontalAlignment = HorizontalAlignment.Center };
		question.AddThemeFontSizeOverride( "font_size", 44 );
		column.AddChild( question );
		var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		row.AddThemeConstantOverride( "separation", 60 );
		bool pad = Input.GetConnectedJoypads().Count > 0;
		row.AddChild( Hint( T( "Yes", "Oui" ), pad ? GameOptions.PadIcon( "cross" ) : null, Leave ) );
		row.AddChild( Hint( T( "No", "Non" ), pad ? GameOptions.PadIcon( "circle" ) : null, CloseQuestion ) );
		column.AddChild( row );
		var box = Plate( column );
		shade.AddChild( box );
		box.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.Center );
		box.GrowHorizontal = box.GrowVertical = Control.GrowDirection.Both;
		_hud.AddChild( shade );
		_leave = shade;
	}

	private void CloseQuestion()
	{
		_leave?.QueueFree();
		_leave = null;
	}

	private void Leave()
	{
		CloseQuestion();
		_state = State.Loading;
		_loader.CallDeferred( nameof( LevelLoader.Reload ), "menu" );
	}
}
