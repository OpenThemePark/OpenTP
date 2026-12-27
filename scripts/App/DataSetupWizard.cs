using Godot;
using Color = Godot.Color;
using Vector2 = Godot.Vector2;
using OpenTP;
using System;

/// <summary>
/// Asks where the original games are installed. Shown before anything loads when no valid
/// folder is known, and from the options to change them.
/// </summary>
public sealed partial class DataSetupWizard : CanvasLayer
{
	/// <summary>The folders were saved.</summary>
	public event Action? Done;

	private readonly bool _fromOptions;
	private readonly LineEdit _inc = new(), _world = new();
	private Label _incState = null!, _worldState = null!;
	private Button _confirm = null!;

	public DataSetupWizard() : this( false ) { }

	public DataSetupWizard( bool fromOptions )
	{
		_fromOptions = fromOptions;
		Name = "DataSetupWizard";
		Layer = 110;
		ProcessMode = ProcessModeEnum.Always;
	}

	private static bool French => GameOptions.Language == GameLanguage.French || OS.GetLocaleLanguage() == "fr";
	private static string T( string english, string french ) => French ? french : english;

	public override void _Ready()
	{
		var back = new ColorRect { Color = UiTheme.Color( "setup/back_color" ) };
		back.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		AddChild( back );

		var column = new VBoxContainer { Position = new Vector2( 260, 140 ), Size = new Vector2( 1400, 800 ) };
		column.AddThemeConstantOverride( "separation", 22 );
		back.AddChild( column );

		column.AddChild( Text( T( "Where are your games?", "Où sont vos jeux ?" ), 64 ) );
		column.AddChild( Text( T(
			"OpenTPI reads the original files from your own installs and never changes them. Select Theme Park Inc., Theme Park World or both.",
			"OpenTPI lit les fichiers d'origine dans vos installations et ne les modifie jamais. Sélectionnez Theme Park Inc., Theme Park World ou les deux." ), 28 ) );

		if ( OS.HasFeature( "android" ) )
		{
			// Reading folders the player copied needs "all files access"; this opens its settings page.
			OS.RequestPermissions();
			column.AddChild( Text( T(
				"Copy the game folders to the device, then allow access to all files.",
				"Copiez les dossiers des jeux sur l'appareil, puis autorisez l'accès à tous les fichiers." ), 28 ) );
		}

		_incState = Row( column, "inc", "Theme Park Inc.", _inc, GameOptions.IncPath, GameTitle.Inc );
		_worldState = Row( column, "world", "Theme Park World", _world, GameOptions.WorldPath, GameTitle.World );

		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
		buttons.AddThemeConstantOverride( "separation", 20 );
		column.AddChild( new Control { CustomMinimumSize = new Vector2( 0, 30 ) } );
		column.AddChild( buttons );
		buttons.AddChild( Push( "cancel", _fromOptions ? T( "Cancel", "Annuler" ) : T( "Quit", "Quitter" ), () =>
		{
			if ( _fromOptions ) QueueFree();
			else GetTree().Quit();
		} ) );
		_confirm = Push( "confirm", _fromOptions ? T( "Save and restart", "Enregistrer et redémarrer" ) : T( "Continue", "Continuer" ), Confirm );
		buttons.AddChild( _confirm );
		if ( OS.HasFeature( "android" ) )
		{
			Suggest( _inc, "Theme Park Inc" );
			Suggest( _world, "Theme Park World" );
		}
		Check();
	}

	private static void Suggest( LineEdit edit, string folder )
	{
		var path = $"/storage/emulated/0/{folder}";
		if ( edit.Text == "" && System.IO.Directory.Exists( path ) )
			edit.Text = path;
	}

	// Back from the permission page: the folders may be readable now.
	public override void _Notification( int what )
	{
		if ( what == Node.NotificationApplicationFocusIn && _confirm != null )
			Check();
	}

	private Label Row( VBoxContainer column, string name, string title, LineEdit edit, string value, GameTitle game )
	{
		column.AddChild( new Control { CustomMinimumSize = new Vector2( 0, 20 ) } );
		column.AddChild( Text( title, 40 ) );
		var row = new HBoxContainer();
		row.AddThemeConstantOverride( "separation", 16 );
		column.AddChild( row );
		edit.Name = $"path_{name}";
		edit.Text = value;
		edit.PlaceholderText = T( "Install folder", "Dossier d'installation" );
		edit.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		edit.AddThemeFontSizeOverride( "font_size", 28 );
		edit.TextChanged += _ => Check();
		row.AddChild( edit );
		row.AddChild( Push( $"browse_{name}", T( "Browse…", "Parcourir…" ), () => Browse( title, edit ) ) );
		var state = Text( "", 24 );
		column.AddChild( state );
		return state;
	}

	private void Browse( string title, LineEdit edit )
	{
		var dialog = new FileDialog
		{
			FileMode = FileDialog.FileModeEnum.OpenDir,
			Access = FileDialog.AccessEnum.Filesystem,
			// Android's native picker returns content URIs, which the file system cannot open.
			UseNativeDialog = !OS.HasFeature( "android" ),
			Title = title,
			Size = new Vector2I( 1200, 800 ),
		};
		if ( System.IO.Directory.Exists( edit.Text ) )
			dialog.CurrentDir = edit.Text;
		dialog.DirSelected += dir =>
		{
			edit.Text = dir;
			Check();
			dialog.QueueFree();
		};
		dialog.Canceled += dialog.QueueFree;
		AddChild( dialog );
		dialog.PopupCentered();
	}

	private void Check()
	{
		bool inc = State( _incState, _inc.Text, GameTitle.Inc );
		bool world = State( _worldState, _world.Text, GameTitle.World );
		// A filled but wrong field is not silently dropped.
		_confirm.Disabled = (!inc && !world) || (!inc && _inc.Text.Trim() != "") || (!world && _world.Text.Trim() != "");
	}

	private static bool State( Label label, string folder, GameTitle title )
	{
		bool empty = folder.Trim() == "";
		var (data, missing) = GameFolders.Inspect( folder.Trim(), title );
		bool found = data != null;
		label.Text = empty ? T( "Not selected.", "Non sélectionné." )
			: found ? T( "Game found.", "Jeu trouvé." )
			: !System.IO.Directory.Exists( folder.Trim() )
				? T( "Folder not found or inaccessible.", "Dossier introuvable ou inaccessible." )
				: T( "Missing files or folders • ", "Fichiers ou dossiers manquants • " ) + string.Join( ", ", missing );
		label.Modulate = empty ? new Color( 1, 1, 1, 0.6f ) : found ? new Color( "6fe39a" ) : new Color( "ff9d7a" );
		return found;
	}

	private void Confirm()
	{
		GameOptions.IncPath = _inc.Text.Trim();
		GameOptions.WorldPath = _world.Text.Trim();
		GameOptions.Save();
		Done?.Invoke();
		if ( !_fromOptions )
			return;
		// Loaded textures, sounds and texts come from the old folders: start over.
		OS.SetRestartOnExit( true, OS.GetCmdlineArgs() );
		GetTree().Quit();
	}

	private static Label Text( string text, int size )
	{
		var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		label.AddThemeFontSizeOverride( "font_size", size );
		return label;
	}

	private static Button Push( string name, string text, Action pressed )
	{
		var button = new Button { Name = name, Text = text, CustomMinimumSize = new Vector2( 220, 64 ) };
		button.AddThemeFontSizeOverride( "font_size", 30 );
		button.Pressed += pressed;
		return button;
	}
}
