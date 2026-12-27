using Godot;

/// <summary>
/// P toggles a lightweight pause overlay; ESC opens the full pause menu.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
	private Control _quickPauseRoot = null!;
	private Control _menuRoot = null!;
	private OptionsMenuDialog _optionsDialog = null!;
	private IncPersonnelFileDialog _personnelFileDialog = null!;
	private IncSaveDialog _saveDialog = null!;
	private LevelLoader? _loader;

	public void Init( LevelLoader loader )
	{
		_loader = loader;
		if ( _personnelFileDialog != null )
			_personnelFileDialog.Init( loader );
		_saveDialog?.Init( loader );
	}

	public override void _Ready()
	{
		Name = "PauseMenu";
		ProcessMode = ProcessModeEnum.Always;
		Layer       = 100;

		_quickPauseRoot = BuildQuickPauseOverlay();
		_menuRoot = BuildPauseMenu();
		_optionsDialog = new OptionsMenuDialog();
		_optionsDialog.Init( GetTree().Root );
		_personnelFileDialog = new IncPersonnelFileDialog { Name = "PersonnelFile" };
		if ( _loader != null )
			_personnelFileDialog.Init( _loader );
		AddChild( _quickPauseRoot );
		AddChild( _menuRoot );
		AddChild( _optionsDialog );
		AddChild( _personnelFileDialog );
		_saveDialog = new IncSaveDialog { Name = "SaveWindow" };
		if ( _loader != null )
			_saveDialog.Init( _loader );
		_saveDialog.Cancelled += ShowPauseMenu;
		_saveDialog.Done += () => SetPaused( false );
		AddChild( _saveDialog );
		// Inc's main menu, the saves and the settings are touched on the lower screen.
		foreach ( var window in new Control[] { _personnelFileDialog, _saveDialog, _optionsDialog } )
			SecondScreen.DockDialog( this, window );
	}

	// Loaded once; null if the font file is not yet extracted.
	private static FontFile? _biglaFont;

	internal static FontFile? LoadBiglaFont()
	{
		if ( _biglaFont != null )
			return _biglaFont;
		const string path = "res://extracted/fonts/BIGLA___.TTF";
		_biglaFont = ResourceLoader.Exists( path ) ? ResourceLoader.Load<FontFile>( path ) : null;
		return _biglaFont;
	}

	private static Control BuildOverlayRoot( float alpha )
	{
		var root = new Control();
		root.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		root.Visible = false;

		var overlay = new ColorRect();
		overlay.Color = new Color( 0f, 0f, 0f, alpha );
		overlay.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		root.AddChild( overlay );

		return root;
	}

	private Control BuildQuickPauseOverlay()
	{
		var root = BuildOverlayRoot( 0.38f );

		var center = new CenterContainer();
		center.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		root.AddChild( center );

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride( "separation", 10 );
		vbox.Alignment = BoxContainer.AlignmentMode.Center;
		center.AddChild( vbox );

		var title = new Label
		{
			Text = "- PAUSE -",
			HorizontalAlignment = HorizontalAlignment.Center,
		};

		var titleFont = LoadBiglaFont();
		if ( titleFont != null )
			title.AddThemeFontOverride( "font", titleFont );
		title.AddThemeFontSizeOverride( "font_size", 120 );
		title.AddThemeColorOverride( "font_color", Colors.Yellow );
		vbox.AddChild( title );

		// var hint = new Label
		// {
		// 	Text = UiText.Get( UiString.SystemGamePaused ).Replace( '\n', ' ' ),
		// 	HorizontalAlignment = HorizontalAlignment.Center,
		// };
		// hint.AddThemeFontSizeOverride( "font_size", 24 );
		// hint.AddThemeColorOverride( "font_color", new Color( 1f, 0.93f, 0.45f, 0.96f ) );
		// vbox.AddChild( hint );

		return root;
	}

	private enum Symbol { Resume, Save, Load, Options, Home, Quit }

	// A blue column on the left; the rest of the screen only veils the park, which stays in view.
	private Control BuildPauseMenu()
	{
		var root = BuildOverlayRoot( 0.28f );
		var french = GameOptions.Language == GameLanguage.French;

		var side = new Panel { AnchorBottom = 1f, OffsetRight = 600 };
		side.AddThemeStyleboxOverride( "panel", new StyleBoxFlat { BgColor = UiTheme.Color( "pause/side_panel" ) } );
		root.AddChild( side );

		var column = new VBoxContainer { Position = new Vector2( 50, 56 ), Size = new Vector2( 500, 960 ) };
		column.AddThemeConstantOverride( "separation", 18 );
		side.AddChild( column );

		var title = new Label { Text = "PAUSE", HorizontalAlignment = HorizontalAlignment.Center };
		title.AddThemeFontSizeOverride( "font_size", 92 );
		title.AddThemeColorOverride( "font_color", Colors.White );
		column.AddChild( title );
		column.AddChild( new Control { CustomMinimumSize = new Vector2( 0, 24 ) } );

		AddMenuItem( column, Symbol.Resume, french ? "Reprendre" : "Resume", () => SetPaused( false ) );
		AddMenuItem( column, Symbol.Save, french ? "Sauvegarder" : "Save", SavePark );
		AddMenuItem( column, Symbol.Load, french ? "Charger" : "Load", LoadPark );
		AddMenuItem( column, Symbol.Options, french ? "Paramètres" : "Settings", OpenOptions );
		AddMenuItem( column, Symbol.Home, french ? "Menu principal" : "Main menu", ReturnToMainMenu );
		AddMenuItem( column, Symbol.Quit, french ? "Quitter" : "Quit", () => GetTree().Quit() );

		var help = BuildPadHelp( french );
		root.AddChild( help );
		DockPauseMenu( root, side, column, title, help );
		root.VisibilityChanged += () => help.Visible = Input.GetConnectedJoypads().Count > 0;
		return root;
	}

	// With a lower screen the buttons go there and the park keeps the yellow word.
	private void DockPauseMenu( Control root, Panel side, VBoxContainer column, Label title, Control help )
	{
		var word = new Label { Text = "PAUSE", HorizontalAlignment = HorizontalAlignment.Center, Visible = false,
			AnchorRight = 1, OffsetTop = 40, OffsetBottom = 180, MouseFilter = Control.MouseFilterEnum.Ignore };
		if ( LoadBiglaFont() is { } font )
			word.AddThemeFontOverride( "font", font );
		word.AddThemeFontSizeOverride( "font_size", 120 );
		word.AddThemeColorOverride( "font_color", Colors.Yellow );
		root.AddChild( word );

		bool docked = false;
		void Show()
		{
			side.Visible = !docked || root.Visible;
			// The last child takes the finger first, and the park's buttons dock after this menu.
			if ( docked && root.Visible ) side.MoveToFront();
		}
		root.VisibilityChanged += Show;
		SecondScreen.Dock( this, side, below =>
		{
			docked = below;
			word.Visible = below;
			title.Visible = !below;
			side.AnchorRight = below ? 1 : 0;
			side.OffsetRight = below ? 0 : 600;
			side.ZIndex = below ? 500 : 0;
			column.AnchorLeft = column.AnchorRight = below ? 0.5f : 0;
			column.OffsetLeft = below ? -250 : 50;
			column.OffsetRight = column.OffsetLeft + 500;
			column.OffsetTop = 56;
			column.OffsetBottom = 1016;
			help.Position = new Vector2( below ? 540 : 850, 190 );
			Show();
		} );
	}

	private void AddMenuItem( VBoxContainer parent, Symbol symbol, string label, System.Action action )
	{
		var button = new Button { Text = label, Alignment = HorizontalAlignment.Left, FocusMode = Control.FocusModeEnum.None,
			CustomMinimumSize = new Vector2( 500, 84 ), MouseDefaultCursorShape = Control.CursorShape.PointingHand, ClipText = true };
		button.AddThemeFontSizeOverride( "font_size", 32 );
		foreach ( var state in new[] { "font_color", "font_hover_color", "font_pressed_color" } )
			button.AddThemeColorOverride( state, Colors.White );

		StyleBoxFlat Box( Color colour, bool outlined )
		{
			var box = new StyleBoxFlat { BgColor = colour, ContentMarginLeft = 92, ShadowColor = UiTheme.Color( "pause/box_shadow_color" ),
				ShadowSize = 2, ShadowOffset = new Vector2( 0, 3 ) };
			box.SetCornerRadiusAll( 14 );
			if ( outlined )
			{
				box.SetBorderWidthAll( UiTheme.Size( "button_border" ) );
				box.BorderColor = Colors.White;
			}
			return box;
		}
		button.AddThemeStyleboxOverride( "normal", Box( UiTheme.Color( "pause/button_normal" ), false ) );
		button.AddThemeStyleboxOverride( "hover", Box( UiTheme.Color( "pause/button_hover" ), true ) );
		button.AddThemeStyleboxOverride( "pressed", Box( UiTheme.Color( "pause/button_pressed" ), true ) );

		var picture = new Control { Size = new Vector2( 92, 84 ), MouseFilter = Control.MouseFilterEnum.Ignore };
		picture.Draw += () => DrawSymbol( picture, symbol, new Vector2( 46, 42 ) );
		button.AddChild( picture );

		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.MenuText );
		button.Pressed += action;
		parent.AddChild( button );
	}

	private static void DrawSymbol( Control on, Symbol symbol, Vector2 c )
	{
		var white = Colors.White;
		void Line( float x1, float y1, float x2, float y2 ) => on.DrawLine( c + new Vector2( x1, y1 ), c + new Vector2( x2, y2 ), white, 5, true );
		void Path( params Vector2[] points ) => on.DrawPolyline( System.Array.ConvertAll( points, p => c + p ), white, 5, true );
		switch ( symbol )
		{
			case Symbol.Resume:
				on.DrawColoredPolygon( new[] { c + new Vector2( -11, -17 ), c + new Vector2( 19, 0 ), c + new Vector2( -11, 17 ) }, white );
				break;
			case Symbol.Save or Symbol.Load: // An arrow into or out of a tray.
				Path( new( -18, 6 ), new( -18, 18 ), new( 18, 18 ), new( 18, 6 ) );
				Line( 0, -18, 0, 8 );
				if ( symbol == Symbol.Save ) Path( new( -9, -1 ), new( 0, 8 ), new( 9, -1 ) );
				else Path( new( -9, -9 ), new( 0, -18 ), new( 9, -9 ) );
				break;
			case Symbol.Options:
				for ( int tooth = 0; tooth < 8; tooth++ )
				{
					var direction = Vector2.FromAngle( tooth * Mathf.Tau / 8f );
					on.DrawLine( c + direction * 11, c + direction * 20, white, 7, true );
				}
				on.DrawArc( c, 11, 0, Mathf.Tau, 32, white, 6, true );
				break;
			case Symbol.Home:
				Path( new( -20, -2 ), new( 0, -20 ), new( 20, -2 ) );
				Path( new( -13, -5 ), new( -13, 18 ), new( 13, 18 ), new( 13, -5 ) );
				break;
			case Symbol.Quit:
				on.DrawArc( c + new Vector2( 0, 2 ), 17, -Mathf.Pi / 2f + 0.65f, Mathf.Pi * 1.5f - 0.65f, 40, white, 5, true );
				Line( 0, -21, 0, -1 );
				break;
		}
	}

	// The pad's controls, on a veil the park shows through.
	private static Control BuildPadHelp( bool french )
	{
		var panel = new PanelContainer { Position = new Vector2( 850, 190 ), Size = new Vector2( 840, 700 ),
			MouseFilter = Control.MouseFilterEnum.Ignore };
		var box = new StyleBoxFlat { BgColor = UiTheme.Color( "pause/box_bg_color" ) };
		box.SetCornerRadiusAll( 28 );
		box.SetContentMarginAll( 40 );
		panel.AddThemeStyleboxOverride( "panel", box );
		var rows = new VBoxContainer();
		rows.AddThemeConstantOverride( "separation", 14 );
		panel.AddChild( rows );

		Label Text( string text, int size )
		{
			var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
			label.AddThemeFontSizeOverride( "font_size", size );
			label.AddThemeColorOverride( "font_color", Colors.White );
			return label;
		}
		rows.AddChild( Text( french ? "Commandes de base" : "Basic controls", 40 ) );
		foreach ( var (pictures, english, translated) in new[]
		{
			(new[] { "dpad" }, "Move the square, browse menus", "Déplacer le carré, parcourir les menus"),
			(new[] { "cross" }, "Select, place", "Sélectionner, poser"),
			(new[] { "circle" }, "Back, cancel", "Retour, annuler"),
			(new[] { "square" }, "Duplicate / repeat", "Dupliquer / poser en série"),
			(new[] { "triangle" }, "Toolbar / hold for actions", "Barre / maintenir pour les actions"),
			(new[] { "r" }, "Orbit and tilt · L2/R2 zoom", "Rotation et inclinaison · L2/R2 zoom"),
			(new[] { "l1", "r1" }, "Turn view / category", "Tourner la vue / catégorie"),
			(new[] { "share" }, "Park map", "Carte du parc"),
		} )
		{
			var row = new HBoxContainer();
			row.AddThemeConstantOverride( "separation", 8 );
			foreach ( var name in pictures )
				row.AddChild( new TextureRect { Texture = GD.Load<Texture2D>( GameOptions.PadIcon( name ) ),
					CustomMinimumSize = new Vector2( 58, 58 ), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize } );
			row.AddChild( Text( "  " + (french ? translated : english), 30 ) );
			rows.AddChild( row );
		}
		return panel;
	}

	private void ReturnToMainMenu()
	{
		if ( _loader == null )
			return;
		SetPaused( false );
		_loader.CallDeferred( nameof( LevelLoader.Reload ), "menu" );
	}

	public override void _UnhandledInput( InputEvent e )
	{
		if ( e is not InputEventKey key || !key.Pressed || key.Echo )
			return;

		if ( (_personnelFileDialog.Visible || _saveDialog.Visible) && key.Keycode == Key.P ) return;

		if ( key.Keycode == Key.P )
		{
			if ( GetTree().Paused )
				SetPaused( false );
			else
				ShowQuickPause();

			GetViewport().SetInputAsHandled();
			return;
		}

		if ( key.Keycode != Key.Escape )
			return;

		if ( GetTree().Paused )
		{
			if ( UiWindowStack.TryCloseTop() )
			{
				GetViewport().SetInputAsHandled();
				return;
			}

			if ( _quickPauseRoot.Visible )
				ShowPauseMenu();
			else
				SetPaused( false );

			GetViewport().SetInputAsHandled();
			return;
		}

		if ( UiWindowStack.TryCloseTop() )
		{
			GetViewport().SetInputAsHandled();
			return;
		}

		ShowPauseMenu();
		GetViewport().SetInputAsHandled();
	}

	private void ShowQuickPause()
	{
		GetTree().Paused = true;
		_quickPauseRoot.Visible = true;
		_menuRoot.Visible = false;
	}

	private void ShowPauseMenu()
	{
		GetTree().Paused = true;
		_quickPauseRoot.Visible = false;
		_menuRoot.Visible = true;
	}

	internal void ToggleGameMenu()
	{
		if ( GetTree().Paused ) SetPaused( false );
		else ShowPauseMenu();
	}

	public void OpenGameMenu()
	{
		ShowPauseMenu();
	}

	private void SetPaused( bool paused )
	{
		GetTree().Paused = paused;
		_quickPauseRoot.Visible = false;
		_menuRoot.Visible = false;
		if ( !paused )
			_optionsDialog.CloseDialog();
	}

	private void SavePark()
	{
		if ( _loader?.CanSave != true )
			return;
		_menuRoot.Visible = false;
		_saveDialog.Open( saving: true );
	}

	// The intro office picks a player first; a running park picks a save.
	private void LoadPark()
	{
		if ( _loader?.CurrentLevel == "wIntro" )
		{
			OpenPersonnelFile();
			return;
		}
		_menuRoot.Visible = false;
		_saveDialog.Open( saving: false );
	}

	private void OpenOptions()
	{
		_optionsDialog.Open();
	}

	internal void ShowIntroFiles( AudioStreamWav? speech )
	{
		if ( _loader?.CurrentLevel != "wIntro" ) return;
		_personnelFileDialog.Open( speech );
	}

	private void OpenPersonnelFile()
	{
		_menuRoot.Visible = false;
		_personnelFileDialog.Open();
	}
}
