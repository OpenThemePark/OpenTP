using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// The save and load window, laid out after the original's, with a tab for free
/// play and one for campaign parks.
/// </summary>
public sealed partial class IncSaveDialog : Control
{
	private const float VirtualWidth = 2048, VirtualHeight = 1536;
	private static Color Ink => UiTheme.Color( "saves/ink" );
	private static Color ListText => UiTheme.Color( "saves/list_text" );

	private LevelLoader _loader = null!;
	private Control _canvas = null!;
	private PersonnelModels _models = null!;
	private FontFile? _font;
	private Label _title = null!;
	private Button _freeTab = null!, _campaignTab = null!, _nameHeader = null!, _dateHeader = null!;
	private Button _ok = null!, _delete = null!;
	private Panel _okVeil = null!;
	private Tree _list = null!;
	private LineEdit _name = null!;
	private Label _picked = null!;
	private ConfirmationDialog _confirm = null!;
	private Action? _confirmed;
	private readonly List<(string Path, string Park, string Name, DateTime Date)> _files = new();
	private bool _saving, _campaign, _byName;
	private Action _close = null!;

	public event Action? Cancelled;
	public event Action? Done;

	private static bool French => GameOptions.Language == GameLanguage.French;
	private static string T( string english, string french ) => French ? french : english;

	public void Init( LevelLoader loader ) => _loader = loader;

	public override void _Ready()
	{
		Visible = false;
		MouseFilter = MouseFilterEnum.Stop;
		_close = Cancel;
	}

	public void Open( bool saving )
	{
		if ( Visible ) return;
		if ( _canvas == null ) Build();
		_saving = saving;
		_campaign = _loader.Campaign;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Visible = true;
		_title.Text = saving ? T( "Save game", "Sauvegarder partie" ) : T( "Load game", "Charger partie" );
		_name.Visible = saving;
		_picked.Visible = !saving;
		_name.Text = T( "New save", "Nouvelle sauvegarde" );
		Fill();
		Fit();
		if ( saving )
		{
			_name.GrabFocus();
			_name.SelectAll();
		}
		UiWindowStack.Push( _close );
	}

	private void Hidden()
	{
		Visible = false;
		_confirm.Hide();
		UiWindowStack.Remove( _close );
	}

	private void Cancel()
	{
		if ( !Visible ) return;
		Hidden();
		Cancelled?.Invoke();
	}

	public override void _ExitTree()
	{
		if ( _close != null ) UiWindowStack.Remove( _close );
	}

	// The name field would otherwise keep Escape to itself.
	public override void _Input( InputEvent ev )
	{
		if ( !Visible || _confirm.Visible || ev is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } ) return;
		GetViewport().SetInputAsHandled();
		Cancel();
	}

	private void Build()
	{
		var path = _loader.GetFontPath( "UTAHMRG_" ) ?? _loader.GetFontPath( "" );
		_font = path != null ? ResourceLoader.Load<FontFile>( path ) : null;
		_canvas = new Control { Size = new Vector2( VirtualWidth, VirtualHeight ), MouseFilter = MouseFilterEnum.Ignore };
		AddChild( _canvas );
		_models = new PersonnelModels( _loader, _canvas );
		_models.Add( "!window_s.MD2", 273, 205, 1502, 1110 );

		_title = Text( "", 372, 250, 500, 70, 52, Colors.White );
		_freeTab = Flat( 880, 250, 300, 80, 36, () => Show( campaign: false ) );
		_freeTab.Name = "FreeTab";
		_freeTab.Text = T( "Free play", "Mode libre" );
		_campaignTab = Flat( 1200, 250, 300, 80, 36, () => Show( campaign: true ) );
		_campaignTab.Name = "CampaignTab";
		_campaignTab.Text = T( "Campaign", "Campagne" );
		Picture( "b_close.MD2", 1637, 240, 92, 92, Cancel );

		_nameHeader = Header( T( "Save name", "Nom de la sauvegarde" ), 369, 380, 776, () => Sort( byName: true ) );
		_dateHeader = Header( T( "Date", "Date" ), 1165, 380, 506, () => Sort( byName: false ) );

		_list = new Tree { Name = "Saves", Columns = 2, HideRoot = true, SelectMode = Tree.SelectModeEnum.Row };
		Place( _list, 369, 505, 1302, 590 );
		_list.SetColumnExpand( 1, false );
		_list.SetColumnCustomMinimumWidth( 1, 506 );
		_list.SetColumnClipContent( 0, true );
		_list.AddThemeStyleboxOverride( "panel", Box( Colors.Black, 8 ) );
		_list.AddThemeStyleboxOverride( "focus", new StyleBoxEmpty() );
		foreach ( var state in new[] { "selected", "selected_focus" } )
			_list.AddThemeStyleboxOverride( state, Box( UiTheme.Color( "saves/list" ), 0 ) );
		Style( _list, 34, ListText );
		_list.ItemSelected += Picked;
		_list.ItemActivated += Accept;
		_canvas.AddChild( _list );

		_delete = Picture( "b_delete.MD2", 340, 1150, 104, 104, AskDelete );
		_delete.Name = "Delete";
		var field = new Panel { MouseFilter = MouseFilterEnum.Ignore };
		field.AddThemeStyleboxOverride( "panel", Box( Colors.Black, 14 ) );
		Place( field, 649, 1155, 760, 94 );
		_canvas.AddChild( field );
		_name = new LineEdit { Name = "SaveName", MaxLength = 40 };
		Place( _name, 665, 1168, 728, 68 );
		foreach ( var state in new[] { "normal", "focus" } )
			_name.AddThemeStyleboxOverride( state, new StyleBoxEmpty() );
		Style( _name, 36, ListText );
		_name.TextChanged += _ => Refresh();
		_name.TextSubmitted += _ => Accept();
		_canvas.AddChild( _name );
		_picked = Text( "", 665, 1168, 728, 68, 36, ListText );
		_picked.ClipText = true;
		_ok = Picture( "b_okay.MD2", 1500, 1150, 104, 104, Accept );
		_ok.Name = "Okay";
		_okVeil = new Panel { MouseFilter = MouseFilterEnum.Ignore };
		_okVeil.AddThemeStyleboxOverride( "panel", Box( UiTheme.Color( "saves/ok_veil_panel" ), 52 ) );
		Place( _okVeil, 1500, 1150, 104, 104 );
		_canvas.AddChild( _okVeil );
		Picture( "b_cancel.MD2", 1620, 1150, 104, 104, Cancel ).Name = "Cancel";

		_confirm = new ConfirmationDialog { Name = "Confirm", Title = "OpenTPI" };
		_confirm.Confirmed += () => _confirmed?.Invoke();
		AddChild( _confirm );
		Resized += Fit;
	}

	private void Fit()
	{
		if ( _canvas == null ) return;
		float scale = Mathf.Min( Size.X / VirtualWidth, Size.Y / VirtualHeight );
		_canvas.Scale = Vector2.One * scale;
		_canvas.Position = (Size - new Vector2( VirtualWidth, VirtualHeight ) * scale) * 0.5f;
		_models.Refresh();
	}

	private void Show( bool campaign )
	{
		_campaign = campaign;
		Fill();
	}

	private void Sort( bool byName )
	{
		_byName = byName;
		Fill();
	}

	private void Fill()
	{
		_files.Clear();
		string root = LevelLoader.SaveRoot;
		if ( Directory.Exists( root ) )
			foreach ( var owner in Directory.GetDirectories( root ) )
			{
				bool free = Path.GetFileName( owner ) == LevelLoader.FreeSaveFolder;
				if ( free == _campaign ) continue;
				foreach ( var park in Directory.GetDirectories( owner ) )
					foreach ( var file in Directory.GetFiles( park, "*" + OpenTP.ParkSnapshot.Extension ) )
					{
						string name = Path.GetFileNameWithoutExtension( file ) + "  —  " + ParkTitle( Path.GetFileName( park ) );
						if ( !free ) name += "  (" + Path.GetFileName( owner ) + ")";
						_files.Add( (file, Path.GetFileName( park ), name, File.GetLastWriteTime( file )) );
					}
			}
		var ordered = _byName
			? _files.OrderBy( f => f.Name, StringComparer.CurrentCultureIgnoreCase ).ToList()
			: _files.OrderByDescending( f => f.Date ).ToList();
		_files.Clear();
		_files.AddRange( ordered );

		_list.Clear();
		var top = _list.CreateItem();
		foreach ( var file in _files )
		{
			var item = _list.CreateItem( top );
			item.SetText( 0, file.Name );
			item.SetText( 1, $"{file.Date:dd/MM/yyyy HH:mm}" );
			item.SetTextAlignment( 1, HorizontalAlignment.Center );
		}
		_picked.Text = "";
		TabStyle( _freeTab, !_campaign );
		TabStyle( _campaignTab, _campaign );
		Refresh();
	}

	private static string ParkTitle( string park )
		=> park switch
		{
			"science" => UiText.Personnel( "THEMENAMES", 0 ),
			"water" => UiText.Personnel( "THEMENAMES", 1 ),
			"arabian" => UiText.Personnel( "THEMENAMES", 3 ),
			_ => System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase( park ),
		};

	private int Selected => _list.GetSelected() is { } item ? item.GetIndex() : -1;

	private void Picked()
	{
		if ( Selected < 0 ) return;
		var file = _files[Selected];
		if ( _saving ) _name.Text = Path.GetFileNameWithoutExtension( file.Path );
		else _picked.Text = Path.GetFileNameWithoutExtension( file.Path );
		Refresh();
	}

	private void Refresh()
	{
		_delete.Disabled = Selected < 0;
		// A park is only saved in the tab of the mode it is being played in.
		_ok.Disabled = _saving
			? _campaign != _loader.Campaign || _loader.SavePathFor( _name.Text ) == null
			: Selected < 0;
		_okVeil.Visible = _ok.Disabled;
	}

	private void Accept()
	{
		if ( !Visible || _ok.Disabled ) return;
		if ( !_saving )
		{
			Load();
			return;
		}
		string name = _name.Text;
		if ( File.Exists( _loader.SavePathFor( name ) ) )
			Ask( T( "Replace this save?", "Remplacer cette sauvegarde ?" ), () => Save( name ) );
		else
			Save( name );
	}

	private void Save( string name )
	{
		if ( !_loader.SaveGame( name ) )
		{
			_title.Text = T( "Could not save", "Échec de la sauvegarde" );
			return;
		}
		Hidden();
		Done?.Invoke();
	}

	private void Load()
	{
		if ( Selected < 0 ) return;
		var file = _files[Selected];
		if ( LevelLoader.ReadSave( file.Path ) is not { } save || !file.Park.Equals( save.Level, StringComparison.OrdinalIgnoreCase ) )
		{
			_title.Text = T( "Unreadable save", "Sauvegarde illisible" );
			return;
		}
		bool campaign = _campaign;
		string? player = campaign ? Path.GetFileName( Path.GetDirectoryName( Path.GetDirectoryName( file.Path ) ) ) : null;
		var loader = _loader;
		Hidden();
		Done?.Invoke();
		Callable.From( () => loader.EnterFromFiles( player, file.Park, file.Path, save, campaign ) ).CallDeferred();
	}

	private void AskDelete()
	{
		if ( Selected < 0 ) return;
		var file = _files[Selected];
		Ask( T( "Delete", "Supprimer" ) + $" « {Path.GetFileNameWithoutExtension( file.Path )} » ?", () =>
		{
			try { File.Delete( file.Path ); }
			catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException )
			{
				GD.PrintErr( $"[Save] not deleted: {ex.Message}" );
			}
			Fill();
		} );
	}

	private void Ask( string question, Action yes )
	{
		_confirmed = yes;
		_confirm.DialogText = question;
		_confirm.OkButtonText = T( "Yes", "Oui" );
		_confirm.CancelButtonText = T( "No", "Non" );
		_confirm.PopupCentered();
	}

	private static StyleBoxFlat Box( Color colour, int radius )
	{
		var box = new StyleBoxFlat { BgColor = colour };
		box.SetCornerRadiusAll( radius );
		return box;
	}

	private static void Place( Control control, float x, float y, float width, float height )
	{
		control.Position = new Vector2( x, y );
		control.Size = new Vector2( width, height );
	}

	private void Style( Control control, int size, Color colour )
	{
		if ( _font != null ) control.AddThemeFontOverride( "font", _font );
		control.AddThemeFontSizeOverride( "font_size", size );
		control.AddThemeColorOverride( "font_color", colour );
	}

	private Label Text( string text, float x, float y, float width, float height, int size, Color colour )
	{
		var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
		Place( label, x, y, width, height );
		Style( label, size, colour );
		_canvas.AddChild( label );
		return label;
	}

	private Button Flat( float x, float y, float width, float height, int size, Action pressed )
	{
		var button = new Button { FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
		Place( button, x, y, width, height );
		Style( button, size, Colors.White );
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.MenuText );
		button.Pressed += pressed;
		_canvas.AddChild( button );
		return button;
	}

	private Button Header( string text, float x, float y, float width, Action pressed )
	{
		var button = Flat( x, y, width, 110, 36, pressed );
		button.Text = text;
		foreach ( var state in new[] { "normal", "hover", "pressed" } )
			button.AddThemeStyleboxOverride( state, Box( new Color( state == "normal" ? "2367b0" : "2d7ac9" ), 14 ) );
		return button;
	}

	private void TabStyle( Button tab, bool selected )
	{
		foreach ( var state in new[] { "normal", "hover", "pressed" } )
			tab.AddThemeStyleboxOverride( state, Box( selected ? UiTheme.Color( "saves/tab" ) : UiTheme.Color( "saves/tab_2" ), 18 ) );
		foreach ( var state in new[] { "font_color", "font_hover_color", "font_pressed_color" } )
			tab.AddThemeColorOverride( state, selected ? Ink : Colors.White );
	}

	// The original button model, with an invisible button over it.
	private Button Picture( string asset, float x, float y, float width, float height, Action pressed )
	{
		_models.Add( asset, x, y, width, height );
		var button = new Button { Flat = true, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
		foreach ( var state in new[] { "normal", "hover", "pressed", "disabled" } )
			button.AddThemeStyleboxOverride( state, new StyleBoxEmpty() );
		Place( button, x, y, width, height );
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		button.Pressed += pressed;
		_canvas.AddChild( button );
		return button;
	}
}
