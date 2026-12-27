using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public partial class IncPersonnelFileDialog : Control
{
	// Game.exe 009c1084..009c14b0, controls c73d-c740 and c754-c759.
	// Native rectangles use a 2048 x 1536 virtual screen.
	private const float VirtualWidth = 2048f;
	private const float VirtualHeight = 1536f;
	private static readonly Color Ink = new( 0.23f, 0.21f, 0.17f );
	private static readonly Color Blue = new( 0.13f, 0.30f, 0.58f );
	private static readonly string[] Parks = { "science", "water", "arabian" };
	private readonly string?[] _profiles = new string?[4];
	private readonly string?[] _archives = new string?[4];
	private readonly List<Node3D> _selectedTabs = new();
	private readonly List<Control> _fields = new();
	private readonly List<Label> _entries = new();
	private PersonnelModels _models = null!;
	private Node3D _box = null!, _okModel = null!;
	private Button _ok = null!;
	private readonly List<(string Park, string Path)> _files = new();
	private readonly List<CanvasLayer> _hiddenLayers = new();
	private readonly List<Button> _tabs = new();
	private PopupMenu _saves = null!;
	private LineEdit _name = null!;
	private Label _message = null!;
	private Button _enter = null!, _load = null!;
	private bool IsNew => _profiles[_selectedProfileIndex] == null;
	private bool French => GameOptions.Language == GameLanguage.French;

	private Camera3D? _tableCamera;
	private LevelLoader _loader = null!;
	private Control _canvas = null!;
	private FontFile? _uiFont;
	private int _selectedProfileIndex;
	private readonly Action _closeAction;

	public IncPersonnelFileDialog()
	{
		_closeAction = () => { if ( _loader.CurrentLevel == "wIntro" ) Quit(); else Close(); };
	}

	public void Init( LevelLoader loader )
	{
		_loader = loader;
		ProcessMode = ProcessModeEnum.Always;
		MouseFilter = MouseFilterEnum.Stop;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Visible = false;
	}

	private AudioStreamPlayer? _speech;

	public void Open( AudioStreamWav? speech = null )
	{
		if ( Visible )
			return;

		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Array.Clear( _profiles );
		foreach ( var dir in EnumerateProfileDirectories() )
		{
			int slot = GetProfileSortKey( dir );
			if ( slot is >= 1 and <= 4 ) _profiles[slot - 1] ??= dir;
		}
		// In the development project the original saves can still be in OGData
		// after the player moved the active installation elsewhere.
		var own = EnumerateOwnProfileDirectories().Where( dir =>
			!_profiles.Any( p => p != null && SameName( p, dir ) ) ).ToList();
		Array.Clear( _archives );
		if ( OS.HasFeature( "editor" ) )
		{
			string users = ProjectSettings.GlobalizePath( "res://OGData/save/users" );
			var archives = Directory.Exists( users ) ? Directory.GetDirectories( users ) : Array.Empty<string>();
			foreach ( var archive in archives.OrderBy( GetProfileSortKey ) )
			{
				int slot = GetProfileSortKey( archive ) - 1;
				if ( (uint)slot >= _profiles.Length ) continue;
				string name = StripProfilePrefix( Path.GetFileName( archive ) );
				int existing = Array.FindIndex( _profiles, p => p != null && SameName( p, name ) );
				if ( existing >= 0 )
				{
					if ( _profiles[existing] != archive ) _archives[existing] = archive;
					continue;
				}
				// Reserve space for current players while keeping original tab numbers
				// stable after their first OpenTP save.
				if ( own.RemoveAll( dir => SameName( archive, dir ) ) == 0 &&
					_profiles.Count( p => p == null ) <= own.Count ) continue;
				if ( _profiles[slot] != null ) slot = Array.IndexOf( _profiles, null );
				if ( slot >= 0 ) _profiles[slot] = archive;
			}
		}
		foreach ( var dir in own )
		{
			int free = Array.IndexOf( _profiles, null );
			if ( free < 0 ) break;
			_profiles[free] = dir;
		}
		_selectedProfileIndex = 0;
		if (_canvas == null)
		{
			_uiFont = LoadFont( "UTAHMRG_" ) ?? LoadFont( "" );
			Build();
			Resized += UpdateCanvasTransform;
		}
		if ( _loader.CurrentLevel == "wIntro" && _loader.GetParent().GetNodeOrNull<Node>( "GameUiRoot" ) is {} ui )
			foreach ( var layer in ui.FindChildren( "*", "CanvasLayer", true, false ).OfType<CanvasLayer>() )
				if ( layer.Visible ) { _hiddenLayers.Add( layer ); layer.Hide(); }
		if ( _loader.CurrentLevel == "wIntro" && _loader.GetParent().GetNodeOrNull<Camera3D>( "Camera" ) is {} camera
			&& camera.ProcessMode != ProcessModeEnum.Disabled )
		{
			// ParkCamera resumes its own transform on the next frame.
			_tableCamera = new Camera3D { Name = "PersonnelView", Fov = camera.Fov, KeepAspect = camera.KeepAspect };
			_loader.GetParent().AddChild( _tableCamera );
			_tableCamera.GlobalTransform = camera.GlobalTransform;
			CinematicView.Apply( _tableCamera, _loader.GetParent(), fogEnabled: false );
			_tableCamera.MakeCurrent();
		}
		Visible = true;
		ShowPage( 0 );
		UpdateCanvasTransform();
		UiWindowStack.Push( _closeAction );
		if ( speech != null )
		{
			_speech = new AudioStreamPlayer { Name = "PersonnelSpeech", Stream = speech };
			AddChild( _speech );
			_speech.Play();
		}
	}

	public void Close()
	{
		if ( !Visible )
			return;

		Visible = false;
		if ( _speech != null )
		{
			_speech.Stop();
			_speech.QueueFree();
			_speech = null;
		}
		if ( IsInstanceValid( _tableCamera ) )
		{
			_loader.GetParent().GetNode<Camera3D>( "Camera" ).MakeCurrent();
			_tableCamera.QueueFree();
			_tableCamera = null;
		}
		foreach ( var layer in _hiddenLayers )
			if ( IsInstanceValid( layer ) ) layer.Show();
		_hiddenLayers.Clear();
		UiWindowStack.Remove( _closeAction );
	}

	public override void _ExitTree() => UiWindowStack.Remove( _closeAction );

	private void Build()
	{
		_canvas = new Control
		{
			Name = "PersonnelFileCanvas",
			Size = new Vector2( VirtualWidth, VirtualHeight ),
			MouseFilter = MouseFilterEnum.Ignore,
		};
		AddChild( _canvas );

		_models = new PersonnelModels( _loader, _canvas );
		_models.Add( "!window_s.MD2", 273, 72, 1502, 1392 );
		AddLabel( Ui( UiString.PersonnelFile ), 397, 82, 1072, 79, 45, Colors.White, HorizontalAlignment.Left );
		int[] edges = { 438, 739, 1040, 1340, 1641 };
		for ( int i = 0; i < 4; i++ )
		{
			int tab = i;
			var button = AddMd2Button( "filetab.MD2", edges[i], 228, edges[i+1] - edges[i], 103, "", () => ShowPage( tab ) );
			button.Name = $"Profile{tab}";
			button.AddThemeFontSizeOverride( "font_size", 26 );
			_tabs.Add( button );
		}
		_models.Add( "filepage.MD2", 389, 318, 1301, 897 );
		for ( int i = 0; i < 4; i++ )
			_selectedTabs.Add( _models.Add( "filetab.MD2", edges[i], 228, edges[i+1] - edges[i], 103, 3 ) );

		void Caption( string text, int x, int y, int w = 350 )
			=> _fields.Add( AddLabel( text, x, y, w, 64, 32, Ink, HorizontalAlignment.Left ) );
		void Entry( int x, int y, int w, int h )
		{
			var line = AddLabel( "", x, y, w, h, 46, Blue, HorizontalAlignment.Left );
			_fields.Add( line );
			_entries.Add( line );
		}
		Entry( 437, 399, 400, 71 );
		Caption( Ui( UiString.ShareholdingPctColon ), 437, 503 );
		Entry( 798, 503, 200, 64 );
		Caption( Ui( UiString.SharesOwnedColon ), 437, 555 );
		Entry( 798, 555, 200, 64 );
		Caption( Ui( UiString.SharePriceColon ), 1075, 503 );
		Entry( 1436, 503, 200, 64 );
		Caption( Ui( UiString.PortfolioValueColon ), 1075, 555 );
		Entry( 1436, 555, 200, 64 );
		Caption( Ui( UiString.GoldenTicketsColon ), 1174, 400, 250 );
		Entry( 1436, 400, 200, 64 );
		Caption( ParkTitle( "science" ), 437, 649 );
		Entry( 799, 653, 840, 69 );
		Caption( ParkTitle( "water" ), 437, 705 );
		Entry( 799, 705, 840, 69 );
		Caption( ParkTitle( "arabian" ), 437, 758 );
		Entry( 799, 755, 840, 70 );
		Caption( Ui( UiString.CurrentObjectiveColon ), 437, 860 );
		Entry( 799, 860, 840, 116 );
		var objective = _entries[^1];
		objective.Name = "CurrentObjective";
		objective.VerticalAlignment = VerticalAlignment.Top;
		objective.Position += new Vector2( 0, (64 - objective.GetLineHeight()) / 2f );
		objective.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		objective.MaxLinesVisible = 2;
		objective.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		objective.AddThemeConstantOverride( "line_spacing", 52 - objective.GetLineHeight() );

		_box = _models.Add( "filebox.MD2", 729, 360, 632, 102 );
		_okModel = _models.Add( "filebutok.MD2", 1252, 357, 102, 102 );
		_ok = AddMd2Button( "", 1252, 357, 102, 102, "", Enter );
		_name = new LineEdit { Name = "PlayerName", PlaceholderText = Ui( 32 ), MaxLength = 30 };
		SetRect( _name, 763, 389, 480, 44 );
		_canvas.AddChild( _name );
		_name.TextChanged += _ => _ok.Disabled = string.IsNullOrWhiteSpace( _name.Text );
		_name.TextSubmitted += _ => Enter();
		foreach ( var state in new[] { "normal", "focus" } ) _name.AddThemeStyleboxOverride( state, new StyleBoxEmpty() );
		if ( _uiFont != null ) _name.AddThemeFontOverride( "font", _uiFont );
		_name.AddThemeFontSizeOverride( "font_size", 32 );
		_name.AddThemeColorOverride( "font_color", Blue );
		_name.AddThemeColorOverride( "font_placeholder_color", Ink );
		_name.AddThemeColorOverride( "caret_color", Blue );
		_saves = new PopupMenu { Name = "SaveList" };
		_canvas.AddChild( _saves );
		_saves.IndexPressed += i => EnterFile( (int)i );
		_message = AddLabel( "", 438, 925, 1196, 64, 30, Ink, HorizontalAlignment.Left );
		_enter = AddMd2Button( "filebut.MD2", 440, 1001, 380, 102, Ui( UiString.EnterGame ), Enter );
		_enter.Name = "EnterGame";
		_load = AddMd2Button( "filebut.MD2", 850, 1001, 380, 102, Ui( UiString.LoadAGame ), () => _saves.PopupCentered() );
		_load.Name = "LoadGame";
		AddMd2Button( "filebut.MD2", 1260, 1001, 380, 102, Ui( UiString.DeletePlayer ), null );
		_models.Add( "!f_plain.MD2", 389, 1250, 469, 110 );
		_models.Add( "!f_plain.MD2", 1221, 1250, 469, 110 );
		AddMd2Button( "b_ltoggle10.MD2", 403, 1263, 442, 83, Ui( UiString.QuitGame ), Quit, Colors.White );
		AddMd2Button( "b_ltoggle10.MD2", 1234, 1263, 442, 83, Ui( UiString.CoasterDesignKit ), null, Colors.White );
		_models.Portrait( 4, 1816, 1240, 193, 20, 20, 153, 153 );
	}

	private void Quit()
	{
		Close();
		GetTree().Paused = false;
		_loader.CallDeferred( nameof( LevelLoader.Reload ), "menu" );
	}

	private int _resume;
	private void ShowPage( int index )
	{
		_selectedProfileIndex = index;
		for ( int i = 0; i < _tabs.Count; i++ )
		{
			_tabs[i].Text = _profiles[i] is string dir ? StripProfilePrefix( Path.GetFileName( dir ) ) : Ui( UiString.NewPlayer );
			_selectedTabs[i].Visible = i == index;
		}
		foreach ( var field in _fields ) field.Visible = !IsNew;
		foreach ( var line in _entries ) line.Text = "";
		_box.Visible = _okModel.Visible = _ok.Visible = _name.Visible = IsNew;
		_name.Clear();
		_message.Text = "";
		_ok.Disabled = _load.Disabled = _enter.Disabled = true;
		_files.Clear();
		_saves.Clear();
		_resume = -1;
		_models.Refresh();
		if ( _profiles[index] is not string root ) { _name.GrabFocus(); return; }
		foreach ( string park in Parks )
		{
			// The original profile and OpenTP's own folder of the same player.
			foreach ( string dir in new[] { Path.Combine( root, park ),
				Path.Combine( LevelLoader.SaveDirectory( StripProfilePrefix( Path.GetFileName( root ) ) ), park ) }.Distinct() )
			{
				if ( !Directory.Exists( dir ) ) continue;
				foreach ( string path in Directory.EnumerateFiles( dir ) )
					if ( Path.GetExtension( path ).ToLowerInvariant() is ".tpws" or OpenTP.ParkSnapshot.Extension )
						_files.Add( (park, path) );
			}
		}
		_files.Sort( (a, b) => File.GetLastWriteTimeUtc( b.Path ).CompareTo( File.GetLastWriteTimeUtc( a.Path ) ) );
		foreach ( var file in _files )
			_saves.AddItem( $"{Path.GetFileNameWithoutExtension( file.Path )}   ·   {ParkTitle( file.Park )}   ·   {File.GetLastWriteTime( file.Path ):dd/MM/yyyy HH:mm}" );
		// Extra versions are explicit load choices only. Never let an archived
		// autosave take over the active installation's resume action.
		int activeCount = _files.Count;
		if ( _archives[index] is string archive && archive != root )
		{
			foreach ( string park in Parks )
			{
				string dir = Path.Combine( archive, park );
				if ( !Directory.Exists( dir ) ) continue;
				foreach ( string path in Directory.EnumerateFiles( dir, "*.tpws", OpenTP.GameFolders.AnyCase ).OrderByDescending( File.GetLastWriteTimeUtc ) )
				{
					if ( _files.Any( f => f.Park == park && Path.GetFileName( f.Path ).Equals( Path.GetFileName( path ), StringComparison.OrdinalIgnoreCase )
						&& File.ReadAllBytes( f.Path ).AsSpan().SequenceEqual( File.ReadAllBytes( path ) ) ) ) continue;
					_files.Add( (park, path) );
					_saves.AddItem( $"{Path.GetFileNameWithoutExtension( path )}   ·   {ParkTitle( park )}   ·   {File.GetLastWriteTime( path ):dd/MM/yyyy HH:mm}   ·   Archive" );
				}
			}
		}
		_load.Disabled = _files.Count == 0;
		var gms = !Directory.Exists( root ) ? null : Directory.EnumerateFiles( root ).FirstOrDefault( p => Path.GetFileName( p ).Equals( "autosave.GMS", StringComparison.OrdinalIgnoreCase ) );
		if ( gms == null )
		{
			_resume = activeCount > 0 ? 0 : -1;
			_enter.Disabled = _resume < 0;
			return;
		}
		try
		{
			var profile = PersonnelSummary.Read( gms );
			if ( profile == null ) return;
			_resume = _files.FindIndex( 0, activeCount, f => f.Park == profile.Park && Path.GetFileName( f.Path ).Equals( "autosave.TPWS", StringComparison.OrdinalIgnoreCase ) );
			// A park saved since in OpenTP is where the player left off.
			if ( _files.Count > 0 && _files[0].Path.EndsWith( OpenTP.ParkSnapshot.Extension, StringComparison.OrdinalIgnoreCase ) )
				_resume = 0;
			_enter.Disabled = _resume < 0;
			void Write( int row, string text ) => _entries[row].Text = text;
			Write( 0, UiText.Personnel( "PROMOTIONLEVELS", profile.Rank ) );
			Write( 5, profile.Tickets.ToString() );
			for ( int i = 0; i < Parks.Length; i++ )
				if ( profile.Progress.TryGetValue( Parks[i], out int? done ) )
					Write( 6 + i, done == null ? Ui( UiString.ZoneNotOpened ) :
						Ui( 27 ).Replace( "{0}", done.ToString() ).Replace( "{1}", "10" ) );
			string operation = UiText.Personnel( "OPERATION", profile.Mission );
			if ( profile.Mission == -1 ) Write( 9, Ui( 36 ) );
			else if ( operation.Length > 0 )
			{
				// The objective comes from the mission, independently of the last park visited.
				var mission = SamLoader.LoadMission( $"missions/miss{profile.Mission:D2}.sam" );
				string zone = mission?.EndingTheme switch { 0 => "arabian", 1 => "science", 2 => "water", _ => "" };
				Write( 9, zone.Length == 0 ? operation : operation + ", " + ParkTitle( zone ).Replace( ' ', '\u00a0' ) );
			}
			var shares = new OpenTP.GmsFile( gms ).CompanyShares;
			if ( shares.SharePercentage is int pct ) Write( 1, $"{pct}%" );
			if ( shares.NumberOwned is int count ) Write( 2, count.ToString() );
			if ( shares.CurrentValue is decimal price )
			{
				price = decimal.Truncate( price );
				Write( 3, $"$ {price:0}" );
				if ( shares.NumberOwned is int owned ) Write( 4, $"$ {price * owned:0}" );
			}
		}
		catch ( Exception ex ) { GD.PushWarning( $"[PersonnelFile] {ex.Message}" ); }
	}

	private static string ParkTitle( string park ) => UiText.Personnel( "THEMENAMES",
		park switch { "science" => 0, "water" => 1, "arabian" => 3, _ => -1 } );

	private static IEnumerable<string> EnumerateOwnProfileDirectories()
	{
		string root = LevelLoader.SaveRoot;
		// Free play saves belong to no player.
		return Directory.Exists( root ) ? Directory.GetDirectories( root )
			.Where( d => Path.GetFileName( d ) != LevelLoader.FreeSaveFolder )
			.OrderByDescending( Directory.GetLastWriteTimeUtc ) : [];
	}

	private static bool SameName( string profile, string own )
		=> StripProfilePrefix( Path.GetFileName( profile ) ).Equals( Path.GetFileName( own ), StringComparison.OrdinalIgnoreCase );

	private void Enter()
	{
		if ( IsNew && !_ok.Disabled ) EnterFile( -1 );
		else if ( !_enter.Disabled ) EnterFile( _resume );
	}

	private void EnterFile( int index )
	{
		if ( !Visible || (!IsNew && (uint)index >= (uint)_files.Count) ) return;
		string player = IsNew ? _name.Text.Trim() : _tabs[_selectedProfileIndex].Text;
		// miss00.sam starts in Land of Invention.
		var (park, path) = IsNew ? ("science", (string?)null) : _files[index];
		var save = path == null ? null : LevelLoader.ReadSave( path );
		if ( path != null && (save == null || !park.Equals( save.Level, StringComparison.OrdinalIgnoreCase )) )
		{
			_message.Text = French ? "Impossible de lire cette sauvegarde." : "Could not read this save.";
			return;
		}
		Close();
		GetTree().Paused = false;
		_loader.TravelFromTable( park, () => _loader.EnterFromFiles( player, park, path, save ) );
	}

	private static string Ui( int stringId )
		=> UiText.Get( stringId ).Replace( '\n', ' ' ).Trim();

	private Label AddLabel(
		string text,
		float x,
		float y,
		float width,
		float height,
		int fontSize,
		Color color,
		HorizontalAlignment alignment )
	{
		var label = new Label
		{
			Text = text,
			TextureFilter = TextureFilterEnum.Linear,
			HorizontalAlignment = alignment,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		SetRect( label, x, y, width, height );
		if ( _uiFont != null )
			label.AddThemeFontOverride( "font", _uiFont );
		label.AddThemeFontSizeOverride( "font_size", fontSize );
		label.AddThemeColorOverride( "font_color", color );
		_canvas.AddChild( label );
		return label;
	}

	private Button AddMd2Button(
		string asset,
		float x,
		float y,
		float width,
		float height,
		string label,
		Action? action,
		Color? labelColor = null )
	{
		if ( asset.Length > 0 ) _models.Add( asset, x, y, width, height );
		var button = new Button
		{
			Flat = true, Text = label, ClipText = true, TextureFilter = TextureFilterEnum.Linear,
			FocusMode = FocusModeEnum.None,
			MouseDefaultCursorShape = action == null ? CursorShape.Arrow : CursorShape.PointingHand,
			Disabled = action == null,
		};
		ApplyInvisibleButtonStyle( button );
		if ( _uiFont != null ) button.AddThemeFontOverride( "font", _uiFont );
		button.AddThemeFontSizeOverride( "font_size", 34 );
		button.AddThemeColorOverride( "font_color", labelColor ?? Ink );
		button.AddThemeColorOverride( "font_hover_color", Blue );
		button.AddThemeColorOverride( "font_pressed_color", Blue );
		button.AddThemeColorOverride( "font_disabled_color", labelColor ?? Ink );
		SetRect( button, x, y, width, height );
		if ( action != null )
		{
			button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.MenuText );
			button.Pressed += action.Invoke;
		}
		_canvas.AddChild( button );
		return button;
	}

	private static void ApplyInvisibleButtonStyle( Button button )
	{
		var empty = new StyleBoxEmpty();
		button.AddThemeStyleboxOverride( "normal", empty );
		button.AddThemeStyleboxOverride( "hover", empty );
		button.AddThemeStyleboxOverride( "pressed", empty );
		button.AddThemeStyleboxOverride( "disabled", empty );
		button.AddThemeStyleboxOverride( "focus", empty );
	}

	private static IEnumerable<string> EnumerateProfileDirectories()
	{
		// These files are Theme Park Inc's: its players and its parks.
		if ( GameData.DataDirectory( OpenTP.GameTitle.Inc ) is not { } data )
			yield break;

		string usersRoot = OpenTP.GameFolders.Resolve( Path.GetDirectoryName( data )!, "save/users" );
		if ( !Directory.Exists( usersRoot ) )
			yield break;

		foreach ( var dir in Directory.GetDirectories( usersRoot ).OrderBy( GetProfileSortKey ) )
			yield return dir;
	}

	private static int GetProfileSortKey( string dir )
	{
		var name = Path.GetFileName( dir );
		int value = 0;
		int i = 0;
		while ( i < name.Length && char.IsDigit( name[i] ) )
		{
			value = value * 10 + ( name[i] - '0' );
			i++;
		}

		return value == 0 ? int.MaxValue : value;
	}

	private static string StripProfilePrefix( string name )
	{
		int i = 0;
		while ( i < name.Length && char.IsDigit( name[i] ) )
			i++;
		return i < name.Length ? name[i..] : name;
	}

	private FontFile? LoadFont( string fontName )
	{
		var path = _loader.GetFontPath( fontName );
		return path != null ? ResourceLoader.Load<FontFile>( path ) : null;
	}

	private void UpdateCanvasTransform()
	{
		if ( _canvas == null )
			return;

		float scale = Mathf.Min( Size.X / VirtualWidth, Size.Y / VirtualHeight );
		_canvas.Scale = new Vector2( scale, scale );
		_canvas.Position = ( Size - new Vector2( VirtualWidth, VirtualHeight ) * scale ) * 0.5f;
	}

	private static void SetRect( Control control, float x, float y, float width, float height )
	{
		control.Position = new Vector2( x, y );
		control.Size = new Vector2( width, height );
	}

}
