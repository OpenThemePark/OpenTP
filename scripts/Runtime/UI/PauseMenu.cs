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
	private LevelLoader? _loader;

	public void Init( LevelLoader loader )
	{
		_loader = loader;
		if ( _personnelFileDialog != null )
			_personnelFileDialog.Init( loader );
	}

	public override void _Ready()
	{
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

	private Control BuildPauseMenu()
	{
		var root = BuildOverlayRoot( 0.55f );

		var center = new CenterContainer();
		center.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		root.AddChild( center );

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride( "separation", 14 );
		vbox.Alignment = BoxContainer.AlignmentMode.Center;
		center.AddChild( vbox );

		AddMenuItem( vbox, UiText.Get( UiString.PauseMenuLoad ).Replace( '\n', ' ' ), OpenPersonnelFile );
		AddMenuItem( vbox, UiText.Get( UiString.PauseMenuSave ).Replace( '\n', ' ' ), SavePark );
		AddMenuItem( vbox, UiText.Get( UiString.SelectNewPlayer ).Replace( '\n', ' ' ), OpenPersonnelFile );
		AddMenuItem( vbox, UiText.Get( UiString.PauseMenuConnect ).Replace( '\n', ' ' ), null );
		AddMenuItem( vbox, UiText.Get( UiString.PauseMenuOptions ).Replace( '\n', ' ' ), OpenOptions );
		AddMenuItem( vbox, UiText.Get( UiString.PauseMenuCoasterKit ).Replace( '\n', ' ' ), null );
		AddMenuItem( vbox, UiText.Get( UiString.PauseMenuResume ).Replace( '\n', ' ' ), () => SetPaused( false ) );
		AddMenuItem( vbox, GameOptions.Language == GameLanguage.French ? "Menu principal" : "Main menu", ReturnToMainMenu );
		AddMenuItem( vbox, UiText.Get( UiString.PauseMenuQuit ).Replace( '\n', ' ' ), () => GetTree().Quit() );

		return root;
	}

	private void AddMenuItem( VBoxContainer parent, string label, System.Action? action )
	{
		var button = new Button();
		button.Text = label;
		button.CustomMinimumSize = new Vector2( 280, 54 );
		button.Flat = true;
		button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;

		var font = LoadBiglaFont();
		if ( font != null )
			button.AddThemeFontOverride( "font", font );
		button.AddThemeFontSizeOverride( "font_size", 72 );

		var transparent = new StyleBoxFlat { BgColor = new Color( 0, 0, 0, 0 ) };
		var hover = new StyleBoxFlat
		{
			BgColor = new Color( 1, 1, 1, 0.07f ),
			CornerRadiusTopLeft = 6,
			CornerRadiusTopRight = 6,
			CornerRadiusBottomLeft = 6,
			CornerRadiusBottomRight = 6,
		};
		button.AddThemeStyleboxOverride( "normal", transparent );
		button.AddThemeStyleboxOverride( "hover", hover );
		button.AddThemeStyleboxOverride( "pressed", hover );
		button.AddThemeStyleboxOverride( "focus", transparent );

		var brandColor = new Color( "#10bfbb" );
		button.AddThemeColorOverride( "font_color", brandColor );
		button.AddThemeColorOverride( "font_hover_color", Colors.White );
		button.AddThemeColorOverride( "font_pressed_color", Colors.White );

		if ( action != null )
		{
			button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.MenuText );
			button.Pressed += action.Invoke;
		}
		else
		{
			button.Disabled = true;
			button.MouseDefaultCursorShape = Control.CursorShape.Arrow;
			button.AddThemeColorOverride( "font_color", brandColor * new Color( 1, 1, 1, 0.35f ) );
		}

		parent.AddChild( button );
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

		if ( _personnelFileDialog.Visible && key.Keycode == Key.P ) return;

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
		if ( _loader?.SaveGame() == true )
			SetPaused( false );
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
