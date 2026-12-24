using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Settings screen shared by the title screen and the pause menu. The rows edit a
/// draft: nothing changes before Apply, and a new display setting must be confirmed.
/// </summary>
public partial class OptionsMenuDialog : Control
{
	private const ulong ConfirmMilliseconds = 15000;
	private static readonly Color Back = new( "082a47" ), Side = new( "0a3961" ), Accent = new( "ffd83d" );

	private Node? _applyRoot;
	private Action _closeAction = null!, _revertAction = null!;
	private Control? _screen, _confirm;
	private Label _help = null!, _countdown = null!;
	private readonly List<Control> _pages = new();
	private readonly List<Button> _tabs = new();
	private readonly List<List<Action>> _presets = new();
	private readonly List<Action> _commits = new(), _refreshers = new();
	private VBoxContainer _rows = null!;
	private int _page;
	private ulong _deadline;
	private Display _previous;

	private readonly record struct Display( ScreenModeSetting Mode, int Screen, int Width, int Height );

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		MouseFilter = MouseFilterEnum.Stop;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Visible = false;
		_closeAction = CloseDialog;
		_revertAction = Revert;
	}

	public void Init( Node applyRoot )
	{
		_applyRoot = applyRoot;
		GameOptions.EnsureLoaded();
	}

	public void Open()
	{
		if ( Visible )
			return;
		GameOptions.EnsureLoaded();
		_page = 0;
		Rebuild();
		Visible = true;
		UiWindowStack.Push( _closeAction );
	}

	public void CloseDialog()
	{
		if ( _confirm != null )
			Revert();
		Visible = false;
		UiWindowStack.Remove( _closeAction );
	}

	public override void _Process( double delta )
	{
		if ( _confirm == null )
			return;
		// Wall clock: the game speed setting scales delta.
		ulong now = Time.GetTicksMsec();
		if ( now >= _deadline )
			Revert();
		else
			_countdown.Text = T( $"Back to the previous display in {(_deadline - now) / 1000 + 1} s.",
				$"Retour à l'affichage précédent dans {(_deadline - now) / 1000 + 1} s." );
	}

	private static bool French => GameOptions.Language == GameLanguage.French;
	private static string T( string english, string french ) => French ? french : english;

	// Built afresh on every opening, so it shows the current screens, sizes and language.
	private void Rebuild()
	{
		_screen?.QueueFree();
		_confirm = null;
		_pages.Clear();
		_tabs.Clear();
		_presets.Clear();
		_commits.Clear();
		_refreshers.Clear();

		_screen = new Control();
		_screen.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		AddChild( _screen );
		var shade = new ColorRect { Color = new Color( 0, 0, 0, 0.55f ) };
		shade.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		_screen.AddChild( shade );

		var panel = new PanelContainer { Position = new Vector2( 180, 40 ), Size = new Vector2( 1560, 1000 ) };
		panel.AddThemeStyleboxOverride( "panel", Box( Back, 24, 0 ) );
		_screen.AddChild( panel );
		var split = new HBoxContainer();
		split.AddThemeConstantOverride( "separation", 0 );
		panel.AddChild( split );

		var sidebar = new PanelContainer { CustomMinimumSize = new Vector2( 360, 0 ) };
		sidebar.AddThemeStyleboxOverride( "panel", Box( Side, 24, 28 ) );
		split.AddChild( sidebar );
		var categories = new VBoxContainer();
		categories.AddThemeConstantOverride( "separation", 10 );
		sidebar.AddChild( categories );
		categories.AddChild( Text( "Options", 48, Colors.White ) );
		categories.AddChild( new Control { CustomMinimumSize = new Vector2( 0, 24 ) } );

		var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		foreach ( var side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" } )
			margin.AddThemeConstantOverride( side, 30 );
		split.AddChild( margin );
		var body = new VBoxContainer();
		body.AddThemeConstantOverride( "separation", 18 );
		margin.AddChild( body );
		var holder = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
		body.AddChild( holder );
		_help = Text( "", 24, new Color( 1, 1, 1, 0.7f ) );
		_help.CustomMinimumSize = new Vector2( 0, 60 );
		_help.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		body.AddChild( _help );
		var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
		footer.AddThemeConstantOverride( "separation", 18 );
		body.AddChild( footer );
		footer.AddChild( Push( "defaults", T( "Defaults", "Par défaut" ), Restore ) );
		footer.AddChild( Push( "close", T( "Close", "Fermer" ), CloseDialog ) );
		footer.AddChild( Push( "apply", T( "Apply", "Appliquer" ), Apply, new Color( "1c7c4a" ) ) );

		Page( categories, holder, "graphics", T( "Graphics", "Graphismes" ), Graphics );
		Page( categories, holder, "sound", T( "Sound", "Son" ), Sound );
		Page( categories, holder, "camera", T( "Camera", "Caméra" ), CameraRows );
		Page( categories, holder, "game", T( "Game", "Jeu" ), Game );
		Page( categories, holder, "language", T( "Language", "Langue" ), LanguageRows );
		Page( categories, holder, "keyboard", T( "Keyboard", "Clavier" ), Keyboard );
		Select( _page );
		Refresh();
	}

	private void Page( VBoxContainer categories, Control holder, string name, string title, Action fill )
	{
		int index = _pages.Count;
		var tab = Push( $"tab_{name}", title, () => Select( index ) );
		tab.Alignment = HorizontalAlignment.Left;
		categories.AddChild( tab );
		_tabs.Add( tab );

		var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		scroll.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		holder.AddChild( scroll );
		_rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_rows.AddThemeConstantOverride( "separation", 4 );
		scroll.AddChild( _rows );
		_pages.Add( scroll );
		_presets.Add( new List<Action>() );
		fill();
	}

	private void Select( int page )
	{
		_page = page;
		for ( int i = 0; i < _pages.Count; i++ )
		{
			_pages[i].Visible = i == page;
			_tabs[i].AddThemeStyleboxOverride( "normal", Box( i == page ? new Color( "1a70b8" ) : Colors.Transparent, 12, 16 ) );
		}
		_help.Text = "";
	}

	private void Graphics()
	{
		Section( T( "Display", "Affichage" ) );
		var mode = Choice( "screen_mode", T( "Display mode", "Mode d'affichage" ),
			T( "Borderless covers the screen and switches fast. Exclusive gives the screen to the game.",
				"Sans bordure : couvre l'écran et bascule vite. Exclusif : l'écran est réservé au jeu." ),
			Enum.GetValues<ScreenModeSetting>(), value => value switch
			{
				ScreenModeSetting.Borderless => T( "Borderless fullscreen", "Plein écran sans bordure" ),
				ScreenModeSetting.Exclusive => T( "Exclusive fullscreen", "Plein écran exclusif" ),
				_ => T( "Windowed", "Fenêtré" ),
			}, GameOptions.ScreenMode, ScreenModeSetting.Windowed, value => GameOptions.ScreenMode = value );

		int current = DisplayServer.WindowGetCurrentScreen();
		var screens = Enumerable.Range( 0, Math.Max( 1, DisplayServer.GetScreenCount() ) ).ToList();
		var screen = Choice( "screen", T( "Monitor", "Écran" ), T( "Monitor the game is shown on.", "Écran sur lequel le jeu s'affiche." ),
			screens, value => $"{value + 1}  ({DisplayServer.ScreenGetSize( value ).X} × {DisplayServer.ScreenGetSize( value ).Y})",
			GameOptions.Screen >= 0 && GameOptions.Screen < screens.Count ? GameOptions.Screen : current, current,
			value => { if ( value != current || GameOptions.Screen >= 0 ) GameOptions.Screen = value; } );

		var window = DisplayServer.WindowGetSize();
		var saved = new Vector2I( GameOptions.WindowWidth, GameOptions.WindowHeight );
		var shown = saved.X > 0 && saved.Y > 0 ? saved : window;
		var limit = DisplayServer.ScreenGetSize( current );
		// The interface is laid out for 16:9.
		var sizes = new[] { 1280, 1366, 1600, 1920, 2560, 3200, 3840 }
			.Select( width => new Vector2I( width, width == 1366 ? 768 : width * 9 / 16 ) )
			.Where( size => size.X <= limit.X && size.Y <= limit.Y )
			.Append( shown ).Distinct().OrderBy( size => size.X ).ThenBy( size => size.Y ).ToList();
		Choice( "resolution", T( "Window resolution", "Résolution de la fenêtre" ),
			T( "Fullscreen uses the screen's own resolution; lower the 3D render scale to gain speed.",
				"Le plein écran utilise la résolution de l'écran ; baissez l'échelle de rendu 3D pour gagner en vitesse." ),
			sizes, size => $"{size.X} × {size.Y}", shown, shown,
			size => { if ( size != shown ) (GameOptions.WindowWidth, GameOptions.WindowHeight) = (size.X, size.Y); },
			() =>
			{
				if ( mode() == ScreenModeSetting.Windowed ) return null;
				var native = DisplayServer.ScreenGetSize( screen() );
				return $"{native.X} × {native.Y}";
			} );

		Choice( "vsync", T( "Vertical sync", "Synchronisation verticale" ),
			T( "Stops tearing. Adaptive lets late frames through; Mailbox adds less delay.",
				"Évite le déchirement. Adaptative laisse passer les images en retard ; Mailbox ajoute moins de latence." ),
			Enum.GetValues<VSyncSetting>(), value => value switch
			{
				VSyncSetting.On => T( "On", "Activée" ),
				VSyncSetting.Adaptive => T( "Adaptive", "Adaptative" ),
				VSyncSetting.Mailbox => "Mailbox",
				_ => T( "Off", "Désactivée" ),
			}, GameOptions.VSync, VSyncSetting.On, value => GameOptions.VSync = value );
		Choice( "max_fps", T( "Frame rate limit", "Limite d'images par seconde" ), "",
			new[] { 0, 30, 60, 90, 120, 144, 165, 240 }, value => value == 0 ? T( "None", "Aucune" ) : $"{value}",
			GameOptions.MaxFps, 0, value => GameOptions.MaxFps = value );
		Toggle( "show_fps", T( "Show frame rate", "Afficher les images par seconde" ), "",
			GameOptions.ShowFps, false, value => GameOptions.ShowFps = value );

		Section( T( "Rendering", "Rendu" ) );
		var scale = Slide( "render_scale", T( "3D render scale", "Échelle de rendu 3D" ),
			T( "Below 100 % is faster. Above 100 % is sharper and much heavier.",
				"Sous 100 % : plus rapide. Au-dessus : plus net et bien plus lourd." ),
			50, 200, 5, "%", GameOptions.RenderScalePercent, 100, value => GameOptions.RenderScalePercent = value );
		Choice( "upscaler", T( "Upscaling", "Mise à l'échelle" ),
			T( "How a smaller 3D picture is enlarged. FSR keeps edges sharper.",
				"Agrandissement d'une image 3D plus petite. FSR garde des contours plus nets." ),
			Enum.GetValues<UpscaleFilter>(), value => value switch
			{
				UpscaleFilter.Fsr1 => "FSR 1.0",
				UpscaleFilter.Fsr2 => "FSR 2.2",
				_ => T( "Bilinear", "Bilinéaire" ),
			}, GameOptions.Upscaler, UpscaleFilter.Bilinear, value => GameOptions.Upscaler = value,
			() => scale() > 100 ? T( "Supersampling", "Suréchantillonnage" ) : null );
		Choice( "msaa", T( "Anti-aliasing (MSAA)", "Anticrénelage (MSAA)" ),
			T( "Smooths the edges of models.", "Lisse les contours des modèles." ),
			new[] { 0, 2, 4, 8 }, value => value == 0 ? T( "Off", "Désactivé" ) : $"{value}×",
			GameOptions.MsaaSamples, 4, value => GameOptions.MsaaSamples = value );
		Choice( "smoothing", T( "Image anti-aliasing", "Anticrénelage d'image" ),
			T( "Filters the finished picture, cut-out textures included. SMAA blurs less than FXAA.",
				"Filtre l'image finale, textures découpées comprises. SMAA floute moins que FXAA." ),
			Enum.GetValues<ScreenSmoothing>(), value => value switch
			{
				ScreenSmoothing.Fxaa => "FXAA",
				ScreenSmoothing.Smaa => "SMAA",
				_ => T( "Off", "Désactivé" ),
			}, GameOptions.Smoothing, ScreenSmoothing.Off, value => GameOptions.Smoothing = value );
		Choice( "sampling", T( "Texture filtering", "Filtrage des textures" ),
			T( "Pixels keeps the original texels crisp. Anisotropic sharpens ground seen at a slant.",
				"Pixels : texels d'origine bien nets. Anisotrope : sol plus net vu de biais." ),
			Enum.GetValues<TextureSampling>(), value => value switch
			{
				TextureSampling.Pixel => "Pixels",
				TextureSampling.Smooth => T( "Bilinear", "Bilinéaire" ),
				TextureSampling.Aniso2 => T( "Anisotropic 2×", "Anisotrope 2×" ),
				TextureSampling.Aniso4 => T( "Anisotropic 4×", "Anisotrope 4×" ),
				TextureSampling.Aniso8 => T( "Anisotropic 8×", "Anisotrope 8×" ),
				_ => T( "Anisotropic 16×", "Anisotrope 16×" ),
			}, GameOptions.Sampling, TextureSampling.Smooth, value => GameOptions.Sampling = value );
	}

	private void Sound()
	{
		Section( T( "Volume", "Volume" ) );
		Slide( "master", T( "Master", "Général" ), "", 0, 100, 1, "%", GameOptions.MasterVolumePercent, 100,
			value => GameOptions.MasterVolumePercent = value );
		Slide( "music", T( "Music", "Musique" ), "", 0, 100, 1, "%", GameOptions.MusicVolumePercent, 85,
			value => GameOptions.MusicVolumePercent = value );
		Slide( "interface", T( "Interface", "Interface" ), "", 0, 100, 1, "%", GameOptions.UiVolumePercent, 85,
			value => GameOptions.UiVolumePercent = value );
		Slide( "effects", T( "Effects", "Effets" ), "", 0, 100, 1, "%", GameOptions.EffectsVolumePercent, 85,
			value => GameOptions.EffectsVolumePercent = value );
	}

	private void CameraRows()
	{
		Section( T( "Camera", "Caméra" ) );
		Choice( "rotation", T( "Rotation", "Rotation" ), "", Enum.GetValues<CameraRotationMode>(),
			value => value == CameraRotationMode.Smooth ? T( "Smooth", "Fluide" ) : T( "90° steps", "Par pas de 90°" ),
			GameOptions.RotationMode, CameraRotationMode.Smooth, value => GameOptions.RotationMode = value );
		Choice( "scrolling", T( "Scrolling", "Défilement" ), "", Enum.GetValues<CameraScrollingMode>(), value => value switch
			{
				CameraScrollingMode.RightMouseButton => T( "Right mouse button", "Bouton droit" ),
				CameraScrollingMode.BorderScrolls => T( "Screen edges", "Bords de l'écran" ),
				_ => T( "Both", "Les deux" ),
			}, GameOptions.ScrollingMode, CameraScrollingMode.Both, value => GameOptions.ScrollingMode = value );
		Slide( "exit_turn", T( "Turn view to ride exit", "Tourner la vue vers la sortie" ),
			T( "Turns the view once a ride's queue is connected. 0 keeps the view.",
				"Tourne la vue quand la file d'une attraction est reliée. 0 : la vue ne bouge pas." ),
			0, 180, 45, "°", GameOptions.ExitViewTurnDegrees, 0, value => GameOptions.ExitViewTurnDegrees = value );
	}

	private void Game()
	{
		Section( T( "Game", "Jeu" ) );
		Toggle( "advisor", T( "Advisor", "Conseiller" ), "", GameOptions.EnableAdvisor, true, value => GameOptions.EnableAdvisor = value );
		Toggle( "tooltips", T( "Tooltips", "Info-bulles" ), "", GameOptions.Tooltips, true, value => GameOptions.Tooltips = value );
		Toggle( "confirmations", T( "Confirmations", "Confirmations" ), "", GameOptions.Confirmations, true, value => GameOptions.Confirmations = value );
		Toggle( "animate_menus", T( "Animated menus", "Menus animés" ), "", GameOptions.AnimateMenus, true, value => GameOptions.AnimateMenus = value );
		Toggle( "tips", T( "Tip of the day", "Astuce du jour" ), "", GameOptions.ShowTipOfTheDay, true, value => GameOptions.ShowTipOfTheDay = value );
		Slide( "speed", T( "Game speed", "Vitesse du jeu" ), "", 20, 200, 5, "%", GameOptions.GameSpeedPercent, 100,
			value => GameOptions.GameSpeedPercent = value );
		Section( T( "Game files", "Fichiers des jeux" ) );
		_rows.AddChild( Push( "game_folders", T( "Change game folders…", "Changer les dossiers des jeux…" ),
			() => AddChild( new DataSetupWizard( fromOptions: true ) ) ) );
	}

	private void LanguageRows()
	{
		Section( T( "Language", "Langue" ) );
		Choice( "language", T( "Language", "Langue" ),
			T( "Game texts change at the next start. These menus exist in English and French.",
				"Les textes du jeu changent au prochain démarrage. Ces menus existent en anglais et en français." ),
			Enum.GetValues<GameLanguage>(), value => value switch
			{
				GameLanguage.French => "Français",
				GameLanguage.Dutch => "Nederlands",
				GameLanguage.German => "Deutsch",
				GameLanguage.Swedish => "Svenska",
				_ => "English",
			}, GameOptions.Language, GameLanguage.English, value => GameOptions.Language = value );
	}

	private void Keyboard()
	{
		Section( T( "Current bindings", "Touches actuelles" ) );
		foreach ( var binding in GameOptions.KeyboardBindings )
			Row( binding.Key, "" ).AddChild( Value( binding.Value ) );
	}

	private void Section( string title )
	{
		var label = Text( title, 30, Accent );
		label.CustomMinimumSize = new Vector2( 0, 40 );
		label.VerticalAlignment = VerticalAlignment.Bottom;
		_rows.AddChild( label );
	}

	private HBoxContainer Row( string label, string help )
	{
		var panel = new PanelContainer { CustomMinimumSize = new Vector2( 0, 48 ) };
		panel.AddThemeStyleboxOverride( "panel", Box( new Color( 1, 1, 1, 0.06f ), 10, 4 ) );
		_rows.AddChild( panel );
		var row = new HBoxContainer();
		row.AddThemeConstantOverride( "separation", 14 );
		panel.AddChild( row );
		var name = Text( "  " + label, 26, Colors.White );
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		name.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild( name );
		panel.MouseEntered += () => _help.Text = help;
		return row;
	}

	private static Label Value( string text )
	{
		var label = Text( text, 26, Colors.White );
		label.CustomMinimumSize = new Vector2( 420, 0 );
		label.HorizontalAlignment = HorizontalAlignment.Center;
		label.VerticalAlignment = VerticalAlignment.Center;
		return label;
	}

	// A "< value >" selector. Returns the drafted value.
	private Func<T> Choice<T>( string name, string label, string help, IReadOnlyList<T> values, Func<T, string> text,
		T current, T preset, Action<T> commit, Func<string?>? locked = null )
	{
		var comparer = EqualityComparer<T>.Default;
		int IndexOf( T value ) => Math.Max( 0, values.TakeWhile( item => !comparer.Equals( item, value ) ).Count() % values.Count );
		int index = IndexOf( current );

		var row = Row( label, help );
		var previous = Push( $"{name}_previous", "‹", () => { index--; Refresh(); } );
		var value = Value( "" );
		value.Name = $"{name}_value";
		var next = Push( $"{name}_next", "›", () => { index++; Refresh(); } );
		foreach ( var arrow in new[] { previous, next } )
		{
			arrow.CustomMinimumSize = new Vector2( 60, 40 );
			foreach ( var state in new[] { "normal", "hover", "pressed", "disabled" } )
			{
				var box = (StyleBoxFlat)arrow.GetThemeStylebox( state ).Duplicate();
				box.SetContentMarginAll( 0 );
				arrow.AddThemeStyleboxOverride( state, box );
			}
		}
		row.AddChild( previous );
		row.AddChild( value );
		row.AddChild( next );
		previous.MouseEntered += () => _help.Text = help;
		next.MouseEntered += () => _help.Text = help;

		_refreshers.Add( () =>
		{
			index = Math.Clamp( index, 0, values.Count - 1 );
			string? fixedText = locked?.Invoke();
			value.Text = fixedText ?? text( values[index] );
			value.Modulate = new Color( 1, 1, 1, fixedText == null ? 1f : 0.45f );
			previous.Disabled = fixedText != null || index == 0;
			next.Disabled = fixedText != null || index == values.Count - 1;
		} );
		_commits.Add( () => commit( values[index] ) );
		_presets[^1].Add( () => index = IndexOf( preset ) );
		return () => values[Math.Clamp( index, 0, values.Count - 1 )];
	}

	private void Toggle( string name, string label, string help, bool current, bool preset, Action<bool> commit )
		=> Choice( name, label, help, new[] { false, true }, value => value ? T( "Yes", "Oui" ) : T( "No", "Non" ), current, preset, commit );

	private Func<int> Slide( string name, string label, string help, int min, int max, int step, string suffix,
		int current, int preset, Action<int> commit )
	{
		var row = Row( label, help );
		var slider = new HSlider { Name = name, MinValue = min, MaxValue = max, Step = step, Value = current,
			CustomMinimumSize = new Vector2( 440, 40 ), SizeFlagsVertical = SizeFlags.ShrinkCenter, Scrollable = false };
		row.AddChild( slider );
		var value = Text( "", 26, Colors.White );
		value.CustomMinimumSize = new Vector2( 116, 0 );
		value.HorizontalAlignment = HorizontalAlignment.Right;
		value.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild( value );
		slider.MouseEntered += () => _help.Text = help;
		slider.ValueChanged += _ => Refresh();
		_refreshers.Add( () => value.Text = $"{slider.Value:0}{suffix}" );
		_commits.Add( () => commit( (int)slider.Value ) );
		_presets[^1].Add( () => slider.Value = preset );
		return () => (int)slider.Value;
	}

	private void Refresh()
	{
		foreach ( var refresh in _refreshers )
			refresh();
	}

	// Defaults for the page in view only.
	private void Restore()
	{
		foreach ( var preset in _presets[_page] )
			preset();
		Refresh();
	}

	private static Display CurrentDisplay()
		=> new( GameOptions.ScreenMode, GameOptions.Screen, GameOptions.WindowWidth, GameOptions.WindowHeight );

	private void Apply()
	{
		var before = CurrentDisplay();
		var size = DisplayServer.WindowGetSize();
		int monitor = DisplayServer.WindowGetCurrentScreen();
		var language = GameOptions.Language;
		foreach ( var commit in _commits )
			commit();
		bool displayChanged = CurrentDisplay() != before;
		// Choices never made are kept as what is on screen, to be able to go back to it.
		_previous = before with { Screen = before.Screen < 0 ? monitor : before.Screen };
		if ( before.Mode == ScreenModeSetting.Windowed && before.Width <= 0 )
			_previous = _previous with { Width = size.X, Height = size.Y };
		GameOptions.SaveAndApply( _applyRoot ?? GetTree().Root );
		if ( language != GameOptions.Language )
			Rebuild();
		if ( displayChanged )
			Confirm();
	}

	private void Confirm()
	{
		_confirm = new Control();
		_confirm.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		_screen!.AddChild( _confirm );
		var shade = new ColorRect { Color = new Color( 0, 0, 0, 0.6f ) };
		shade.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		_confirm.AddChild( shade );
		var panel = new PanelContainer { Position = new Vector2( 560, 390 ), Size = new Vector2( 800, 300 ) };
		panel.AddThemeStyleboxOverride( "panel", Box( Side, 20, 34 ) );
		_confirm.AddChild( panel );
		var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		column.AddThemeConstantOverride( "separation", 26 );
		panel.AddChild( column );
		var question = Text( T( "Keep these display settings?", "Garder ces réglages d'affichage ?" ), 36, Colors.White );
		question.HorizontalAlignment = HorizontalAlignment.Center;
		column.AddChild( question );
		_countdown = Text( "", 24, new Color( 1, 1, 1, 0.75f ) );
		_countdown.HorizontalAlignment = HorizontalAlignment.Center;
		column.AddChild( _countdown );
		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		buttons.AddThemeConstantOverride( "separation", 24 );
		column.AddChild( buttons );
		buttons.AddChild( Push( "revert", T( "Revert", "Annuler" ), Revert ) );
		buttons.AddChild( Push( "keep", T( "Keep", "Garder" ), Keep, new Color( "1c7c4a" ) ) );
		_deadline = Time.GetTicksMsec() + ConfirmMilliseconds;
		UiWindowStack.Push( _revertAction );
	}

	private void Keep()
	{
		UiWindowStack.Remove( _revertAction );
		_confirm?.QueueFree();
		_confirm = null;
	}

	private void Revert()
	{
		Keep();
		(GameOptions.ScreenMode, GameOptions.Screen, GameOptions.WindowWidth, GameOptions.WindowHeight) =
			(_previous.Mode, _previous.Screen, _previous.Width, _previous.Height);
		GameOptions.SaveAndApply( _applyRoot ?? GetTree().Root );
		Rebuild();
	}

	private static Label Text( string text, int size, Color colour )
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride( "font_size", size );
		label.AddThemeColorOverride( "font_color", colour );
		return label;
	}

	private static StyleBoxFlat Box( Color colour, int radius, int margin )
	{
		var box = new StyleBoxFlat { BgColor = colour };
		box.SetCornerRadiusAll( radius );
		box.SetContentMarginAll( margin );
		return box;
	}

	private static Button Push( string name, string text, Action pressed, Color? colour = null )
	{
		var normal = colour ?? new Color( 1, 1, 1, 0.12f );
		var button = new Button { Name = name, Text = text, CustomMinimumSize = new Vector2( 190, 58 ),
			FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
		button.AddThemeFontSizeOverride( "font_size", 28 );
		button.AddThemeStyleboxOverride( "normal", Box( normal, 12, 14 ) );
		var lit = Box( colour?.Lightened( 0.2f ) ?? new Color( 1, 1, 1, 0.24f ), 12, 14 );
		button.AddThemeStyleboxOverride( "hover", lit );
		button.AddThemeStyleboxOverride( "pressed", lit );
		button.AddThemeStyleboxOverride( "disabled", Box( new Color( 1, 1, 1, 0.03f ), 12, 14 ) );
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		button.Pressed += pressed;
		return button;
	}
}
