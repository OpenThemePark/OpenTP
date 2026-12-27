using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// OpenTPI's own title screen (not a port): large tiles over a plain gradient, with live
/// views of the lobby islands taken from the player's game data.
/// </summary>
public sealed partial class MainMenu : Node
{
	private const float TileWidth = 520f, Gap = 40f, Left = (1920f - 3 * TileWidth - 2 * Gap) / 2f;
	private static readonly string[] ParkOrder = { "jungle", "hallow", "fantasy", "space", "science", "water", "arabian" };

	private readonly LevelLoader _loader;
	private readonly IReadOnlyList<LobbyController.Island> _islands;
	private readonly ParkPresentationHold _hold = new();
	private Control _screen = null!;
	private Control _page = null!;
	private HBoxContainer _icons = null!;
	private Node3D? _globe;
	private OptionsMenuDialog _options = null!;
	private readonly Stack<Action> _history = new();
	private Action _current = null!;
	private Node3D? _skyBox;
	private bool _skyWasVisible, _was3DDisabled;

	public MainMenu( LevelLoader loader, IReadOnlyList<LobbyController.Island> islands )
	{
		_loader = loader;
		_islands = islands;
		Name = "MainMenu";
	}

	private static bool French => GameOptions.Language == GameLanguage.French;
	private static string T( string english, string french ) => French ? french : english;

	public string Page { get; private set; } = "";

	public override void _Ready()
	{
		// The tiles draw the islands through their own viewports; the main 3D view is not used.
		_was3DDisabled = GetViewport().Disable3D;
		GetViewport().Disable3D = true;
		_skyBox = _loader.GetParent().GetNodeOrNull<Node3D>( "SkyBox" );
		_skyWasVisible = _skyBox?.Visible ?? false;
		if ( _skyBox != null ) _skyBox.Visible = false;

		var layer = new CanvasLayer { Name = "MainMenuLayer", Layer = 60 };
		AddChild( layer );
		_screen = new Control();
		_screen.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		layer.AddChild( _screen );
		_screen.AddChild( Gradient( new Color( "0b86cf" ), new Color( "13c4f4" ) ) );
		var title = Text( "OpenTPI", 110, Colors.White );
		title.Position = new Vector2( 0, 30 );
		title.Size = new Vector2( 1920, 140 );
		title.HorizontalAlignment = HorizontalAlignment.Center;
		_screen.AddChild( title );
		_options = new OptionsMenuDialog();
		_options.Init( GetTree().Root );
		layer.AddChild( _options );
		GameOptions.Changed += Rebuild;

		var music = new MusicPlayer();
		AddChild( music );
		if ( GameData.Has( OpenTP.GameTitle.World ) )
			music.LoadMusic( "levels/jungle/Sound/LobbyMusicHD.sdt", "jungle", inBackground: true );

		Show( MainPage );
	}

	public override void _ExitTree()
	{
		GameOptions.Changed -= Rebuild;
		GetViewport().Disable3D = _was3DDisabled;
		if ( _skyBox != null && IsInstanceValid( _skyBox ) ) _skyBox.Visible = _skyWasVisible;
		_hold.Release();
	}

	public override void _Process( double delta )
	{
		_hold.Apply( _loader.GetParent() );
		LobbyController.AnimateIslands( _loader, _islands );
		if ( _globe != null && IsInstanceValid( _globe ) )
			_globe.RotateY( (float)delta * 0.25f );
	}

	// Escape goes back one page; P and Escape never reach the in-game pause menu from here.
	public override void _Input( InputEvent ev )
	{
		if ( ev is not InputEventKey { Pressed: true, Echo: false } key || key.Keycode is not (Key.Escape or Key.P) )
			return;
		if ( key.Keycode == Key.Escape && !UiWindowStack.TryCloseTop() )
			Back();
		GetViewport().SetInputAsHandled();
	}

	public void Back()
	{
		if ( _history.Count > 0 )
			Build( _history.Pop() );
	}

	private void Show( Action page )
	{
		if ( _current != null ) _history.Push( _current );
		Build( page );
	}

	private void Build( Action page )
	{
		_current = page;
		_page?.QueueFree();
		_page = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
		_page.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		_screen.AddChild( _page );
		page();
		BuildIcons();
	}

	// Round buttons in the top right corner; sub pages add the way back.
	private void BuildIcons()
	{
		_icons?.QueueFree();
		_icons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End,
			Position = new Vector2( 1920 - 40 - 760, 36 ), Size = new Vector2( 760, 80 ) };
		_icons.AddThemeConstantOverride( "separation", 30 );
		_page.AddChild( _icons );
		if ( _history.Count > 0 )
			Entry( "back", "circle", T( "Back", "Retour" ), Back );
		Entry( "mods", "square", "Mods", () => { if ( Page != "mods" ) Show( ModsPage ); } );
		Entry( "settings", "options", T( "Settings", "Paramètres" ), () => _options.Open() );
		_quit = Entry( "quit", "triangle", T( "Quit", "Quitter" ), () => GetTree().Quit() );
	}

	private Button _quit = null!;

	/// <summary>The pad's shortcuts, the ones written beside each entry.</summary>
	public bool PadShortcut( JoyButton button )
	{
		if ( UiWindowStack.HasAny )
			return false;
		switch ( button )
		{
			case JoyButton.X:
				if ( Page != "mods" ) Show( ModsPage );
				return true;
			case JoyButton.Start:
				_options.Open();
				return true;
			case JoyButton.Y: // twice, so that a stray press does not leave the game
				if ( _quit.HasMeta( "armed" ) ) GetTree().Quit();
				_quit.SetMeta( "armed", true );
				_quit.Text = T( "Press again", "Encore pour quitter" );
				return true;
			default:
				return false;
		}
	}

	private Button Entry( string name, string prompt, string caption, Action pressed )
	{
		var button = new Button { Name = $"icon_{name}", Text = caption, Flat = true, FocusMode = Control.FocusModeEnum.None,
			MouseDefaultCursorShape = Control.CursorShape.PointingHand, CustomMinimumSize = new Vector2( 0, 64 ),
			Icon = GD.Load<Texture2D>( GameOptions.PadIcon( prompt ) ) };
		button.AddThemeConstantOverride( "icon_max_width", 48 );
		button.AddThemeConstantOverride( "h_separation", 10 );
		button.AddThemeFontSizeOverride( "font_size", 30 );
		button.AddThemeColorOverride( "font_color", Colors.White );
		button.AddThemeColorOverride( "font_hover_color", new Color( "ffd83d" ) );
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.TextClick );
		button.Pressed += pressed;
		_icons.AddChild( button );
		return button;
	}

	private void Rebuild()
	{
		if ( _current != null && IsInsideTree() ) Build( _current );
	}

	private void MainPage()
	{
		Page = "main";
		Tile( 0, T( "Campaign", "Campagne" ), new Rect2( 90, 230, 900, 440 ), () => Show( CampaignPage ), "jungle", 0f );
		Tile( 1, T( "Free play", "Mode Libre" ), new Rect2( 90, 700, 900, 320 ), () => Show( FreePage ), "fantasy", 0f );
		// Not open yet: the globe turns on its own, with no frame.
		var at = new Rect2( 1070, 220, 760, 760 );
		if ( GlobeView( at.Size ) is { } globe )
		{
			globe.Position = at.Position;
			_page.AddChild( globe );
		}
		var multiplayer = new Button { Name = "tile2", Position = at.Position, Size = at.Size, Disabled = true,
			FocusMode = Control.FocusModeEnum.None };
		foreach ( var state in new[] { "normal", "hover", "pressed", "disabled", "focus" } )
			multiplayer.AddThemeStyleboxOverride( state, new StyleBoxEmpty() );
		_page.AddChild( multiplayer );
		var soon = Text( T( "Multiplayer — soon", "Multijoueur — bientôt" ), 34, new Color( 1, 1, 1, 0.8f ) );
		soon.Position = new Vector2( at.Position.X, at.End.Y - 20 );
		soon.Size = new Vector2( at.Size.X, 50 );
		soon.HorizontalAlignment = HorizontalAlignment.Center;
		_page.AddChild( soon );
	}

	private void CampaignPage()
	{
		Page = "campaign";
		Heading( T( "Campaign", "Campagne" ) );
		// Only installed campaigns are selectable.
		Tile( 0, "Theme Park World", new Rect2( Left, 270, 800, 620 ),
			GameData.Has( OpenTP.GameTitle.World ) ? () => Load( "lobby" ) : null, "jungle", 0.5f );
		var inc = new Rect2( 1920 - Left - 800, 270, 800, 620 );
		Tile( 1, "Theme Park Inc.", inc, GameData.Has( OpenTP.GameTitle.Inc ) ? () => Load( "wIntro" ) : null,
			"", 0f, new Color( "6a3fb5" ), picture: IncCover( inc.Size ) );
	}

	private static TextureRect? IncCover( Vector2 size )
	{
		if ( GameData.DataDirectory( OpenTP.GameTitle.Inc ) is not { } data ) return null;
		var path = OpenTP.GameFolders.Resolve( data, "Init/1280/welcome.png" );
		if ( !File.Exists( path ) ) return null;
		using var image = Image.LoadFromFile( path );
		if ( image == null || image.IsEmpty() ) return null;

		// Keep the top-left corner. The tile mask clips any overflow below the title.
		var crop = new Vector2( 1070, 922 );
		return new TextureRect
		{
			Texture = new AtlasTexture
			{
				Atlas = ImageTexture.CreateFromImage( image ),
				Region = new Rect2( Vector2.Zero, crop ),
				FilterClip = true,
			},
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			Size = crop * Mathf.Max( size.X / crop.X, size.Y / crop.Y ),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
	}

	private void FreePage()
	{
		Page = "free";
		Heading( T( "Free play", "Mode Libre" ) );
		var parks = ParkOrder.Where( GameData.HasLevel ).ToArray();
		for ( int i = 0; i < parks.Length; i++ )
			ParkTile( i, parks[i], new Rect2( 90 + i % 4 * 445, 260 + i / 4 * 350, 405, 310 ) );
	}

	private void ParkTile( int index, string park, Rect2 at )
	{
		var colour = park switch { "science" => new Color( "1f8a70" ), "water" => new Color( "1667b7" ), _ => new Color( "c07a1c" ) };
		Tile( index, ParkName( park ), at, () => Load( park ),
			_islands.Any( i => i.Park == park ) ? park : "", 0f, colour );
	}

	// Island parks are named by the lobby data. TPI parks by their gate sign: its ids
	// collide with the island parks' gates, so the sign table cannot name those.
	private string ParkName( string park )
	{
		if ( _islands.FirstOrDefault( i => i.Park == park ) is { } island )
			return island.Name;
		var info = SamLoader.LoadLevel( $"levels/{park}" );
		var name = info.GateObjectId > 0 ? UiText.ObjectSign( info.GateObjectId ) : null;
		return string.IsNullOrWhiteSpace( name )
			? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase( park )
			: name.Replace( '\n', ' ' );
	}

	private void ModsPage()
	{
		Page = "mods";
		Heading( "Workshop / Mods" );
		var panel = new PanelContainer { Position = new Vector2( Left, 270 ), Size = new Vector2( 1920 - 2 * Left, 660 ) };
		panel.AddThemeStyleboxOverride( "panel", Box( new Color( 0.02f, 0.13f, 0.24f, 0.85f ), 24 ) );
		_page.AddChild( panel );
		var column = new VBoxContainer();
		column.AddThemeConstantOverride( "separation", 18 );
		panel.AddChild( column );

		var folder = GameData.ModsDirectory;
		var location = new HBoxContainer();
		location.AddThemeConstantOverride( "separation", 24 );
		column.AddChild( location );
		var path = Text( folder, 26, Colors.White );
		path.Name = "ModsPath";
		path.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		path.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		path.MouseFilter = Control.MouseFilterEnum.Pass;
		path.TooltipText = folder;
		var open = SmallButton( T( "Open mods folder", "Ouvrir le dossier des mods" ), () =>
		{
			try
			{
				Directory.CreateDirectory( folder );
				var error = OS.ShellOpen( new Uri( folder ).AbsoluteUri );
				if ( error != Error.Ok ) throw new IOException( error.ToString() );
				path.Text = folder;
				path.Modulate = Colors.White;
			}
			catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException or UriFormatException )
			{
				path.Text = T( "Cannot open ", "Ouverture impossible de " ) + folder;
				path.Modulate = new Color( "ff9d7a" );
				GD.PushWarning( $"[Mods] {folder}: {ex.Message}" );
			}
		} );
		open.Name = "OpenModsFolder";
		open.TooltipText = folder;
		location.AddChild( open );
		location.AddChild( path );

		var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		column.AddChild( scroll );
		var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		list.AddThemeConstantOverride( "separation", 16 );
		scroll.AddChild( list );

		var mods = ModCatalog.Scan( folder );
		if ( mods.Count == 0 )
			list.AddChild( Text( T( "No mod installed.", "Aucun mod installé." ), 36, Colors.White ) );
		foreach ( var mod in mods )
			list.AddChild( ModCard( mod ) );

		column.AddChild( Text( T( "Changes apply the next time the game starts. The online workshop does not exist yet.",
			"Les changements s'appliquent au prochain démarrage. L'atelier en ligne n'existe pas encore." ), 26, new Color( 1, 1, 1, 0.75f ) ) );
	}

	private Control ModCard( ModInfo mod )
	{
		var card = new PanelContainer();
		card.AddThemeStyleboxOverride( "panel", Box( new Color( 1, 1, 1, 0.08f ), 16 ) );
		var row = new HBoxContainer();
		row.AddThemeConstantOverride( "separation", 28 );
		card.AddChild( row );
		row.AddChild( ModPicture( mod ) );

		var text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		row.AddChild( text );
		var title = new HBoxContainer();
		title.AddThemeConstantOverride( "separation", 20 );
		text.AddChild( title );
		title.AddChild( Text( mod.Name, 36, Colors.White ) );
		if ( mod.Version != "" )
			title.AddChild( Text( $"v{mod.Version}", 24, new Color( 1, 1, 1, 0.6f ) ) );
		var detail = Text( mod.Broken
			? T( $"Unreadable {ModCatalog.Manifest}.", $"{ModCatalog.Manifest} illisible." )
			: mod.Description != "" ? mod.Description : T( "No description.", "Pas de description." ),
			24, mod.Broken ? new Color( "ff9d7a" ) : new Color( 1, 1, 1, 0.8f ) );
		detail.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		text.AddChild( detail );

		bool on = !GameOptions.DisabledMods.Contains( mod.Folder );
		var toggle = SmallButton( on ? T( "Enabled", "Activé" ) : T( "Disabled", "Désactivé" ), () =>
		{
			if ( !GameOptions.DisabledMods.Remove( mod.Folder ) )
				GameOptions.DisabledMods.Add( mod.Folder );
			GameOptions.Save();
			Rebuild();
		} );
		toggle.Name = $"mod_{mod.Folder}";
		toggle.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		if ( on )
			toggle.AddThemeStyleboxOverride( "normal", Box( new Color( "1c7c4a" ), 14 ) );
		row.AddChild( toggle );
		return card;
	}

	// The mod's own picture, or a question mark.
	private static Control ModPicture( ModInfo mod )
	{
		var size = new Vector2( 112, 112 );
		if ( mod.Icon != null )
		{
			var image = Image.LoadFromFile( mod.Icon );
			if ( image != null && !image.IsEmpty() )
				return new TextureRect { Texture = ImageTexture.CreateFromImage( image ), CustomMinimumSize = size,
					ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
		}
		var blank = new Panel { CustomMinimumSize = size };
		blank.AddThemeStyleboxOverride( "panel", Box( new Color( "0a4f8f" ), 16 ) );
		var mark = Text( "?", 72, Colors.White );
		mark.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		mark.HorizontalAlignment = HorizontalAlignment.Center;
		mark.VerticalAlignment = VerticalAlignment.Center;
		blank.AddChild( mark );
		return blank;
	}

	private void Load( string level )
	{
		_loader.CallDeferred( nameof( LevelLoader.Reload ), level );
	}

	private static Rect2 Slot( int column, float top, float height )
		=> new( Left + column * (TileWidth + Gap), top, TileWidth, height );

	private void Heading( string text )
	{
		var label = Text( text, 56, Colors.White );
		label.Position = new Vector2( Left, 185 );
		_page.AddChild( label );
	}

	private void Tile( int index, string title, Rect2 at, Action? pressed, string island,
		float turn, Color? colour = null, Control? picture = null )
	{
		var button = new Button
		{
			Name = $"tile{index}", Position = at.Position, Size = at.Size, ClipContents = true,
			FocusMode = Control.FocusModeEnum.None, Disabled = pressed == null,
			MouseDefaultCursorShape = pressed == null ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand,
		};
		foreach ( var state in new[] { "normal", "hover", "pressed", "disabled", "focus" } )
			button.AddThemeStyleboxOverride( state, new StyleBoxEmpty() );
		_page.AddChild( button );
		if ( pressed != null )
			button.Pressed += () => { UiSoundPlayer.Play( UiSoundPlayer.UiSound.TextClick ); pressed(); };

		picture ??= _islands.FirstOrDefault( i => i.Park == island ) is { } found
			? IslandView( found, at.Size, turn )
			: Gradient( colour ?? new Color( "1667b7" ), (colour ?? new Color( "1667b7" )).Darkened( 0.45f ) );
		// Its alpha rounds off the corners of the picture and the title band.
		var mask = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, Size = at.Size,
			ClipChildren = CanvasItem.ClipChildrenMode.Only };
		mask.AddThemeStyleboxOverride( "panel", Box( Colors.White, 14 ) );
		button.AddChild( mask );
		mask.AddChild( picture );
		if ( pressed == null )
			picture.Modulate = new Color( 0.6f, 0.6f, 0.6f );

		const float band = 80f;
		var shade = new ColorRect { Color = new Color( 0.02f, 0.16f, 0.27f, 0.8f ), MouseFilter = Control.MouseFilterEnum.Ignore,
			Position = new Vector2( 0, at.Size.Y - band ), Size = new Vector2( at.Size.X, band ) };
		mask.AddChild( shade );
		var name = Text( title, 40, pressed == null ? new Color( 1, 1, 1, 0.5f ) : Colors.White );
		name.Position = new Vector2( 24, at.Size.Y - band + 12 );
		button.AddChild( name );

		var frame = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, Size = at.Size };
		var border = Box( Colors.Transparent, 14 );
		border.BorderColor = Colors.White;
		border.SetBorderWidthAll( 4 );
		frame.AddThemeStyleboxOverride( "panel", border );
		button.AddChild( frame );
		if ( pressed != null )
		{
			button.MouseEntered += () => { border.BorderColor = new Color( "ffd83d" ); border.SetBorderWidthAll( 8 ); };
			button.MouseExited += () => { border.BorderColor = Colors.White; border.SetBorderWidthAll( 4 ); };
		}
	}

	// A second camera on the loaded islands, with the island's own sky behind it.
	private static Control IslandView( LobbyController.Island island, Vector2 size, float turn )
	{
		var holder = new SubViewportContainer { Size = size, Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
		var viewport = new SubViewport { Size = (Vector2I)size, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
		holder.AddChild( viewport );
		bool tall = size.Y >= size.X;
		var camera = new Camera3D
		{
			Far = 4000f, Fov = tall ? 62f : 34f,
			Environment = new Godot.Environment
			{
				BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = island.Sky,
				AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White,
			},
		};
		viewport.AddChild( camera );
		float angle = -island.Heading + 0.35f + turn;
		var eye = island.Focus + new Vector3( Mathf.Sin( angle ) * 92f, 26f, Mathf.Cos( angle ) * 92f );
		// Aim below the island so it sits above the title band.
		camera.LookAtFromPosition( eye, island.Focus + Vector3.Up * (tall ? -4f : -12f), Vector3.Up );
		return holder;
	}

	// The online lobby's globe in its own little world, turning slowly.
	private Control GlobeView( Vector2 size )
	{
		var holder = new SubViewportContainer { Size = size, Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
		var viewport = new SubViewport { Size = (Vector2I)size, OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, TransparentBg = true,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
		holder.AddChild( viewport );
		_globe = _loader.LoadGlobeScene( viewport );
		var bounds = new Aabb();
		bool any = false;
		foreach ( var node in _globe.FindChildren( "*", nameof( MeshInstance3D ), true, false ) )
			if ( node is MeshInstance3D { Mesh: not null } mesh && mesh.Name.ToString().Contains( "globe", StringComparison.OrdinalIgnoreCase ) )
			{
				var box = mesh.Transform * mesh.Mesh.GetAabb();
				bounds = any ? bounds.Merge( box ) : box;
				any = true;
			}
		float radius = any ? bounds.Size.X / 2f : 200f;
		var centre = any ? bounds.GetCenter() : Vector3.Zero;
		var camera = new Camera3D
		{
			Fov = 45f, Near = radius * 0.05f, Far = radius * 40f,
			Environment = new Godot.Environment
			{
				BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color( 0, 0, 0, 0 ),
				AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White,
			},
		};
		viewport.AddChild( camera );
		// Far enough for the globe to fill most of the tile's width.
		float halfWidth = Mathf.Tan( Mathf.DegToRad( 45f ) / 2f ) * size.X / size.Y;
		var eye = centre + new Vector3( 0f, radius * 0.35f, radius * 1.3f / halfWidth );
		camera.LookAtFromPosition( eye, centre - Vector3.Up * radius * 0.2f, Vector3.Up );
		viewport.AddChild( new DirectionalLight3D { RotationDegrees = new Vector3( -30, 35, 0 ) } );
		return holder;
	}

	private static Control Gradient( Color top, Color bottom )
	{
		var gradient = new Gradient();
		gradient.SetColor( 0, top );
		gradient.SetColor( 1, bottom );
		var rect = new TextureRect
		{
			Texture = new GradientTexture2D { Gradient = gradient, FillFrom = Vector2.Zero, FillTo = new Vector2( 0, 1 ), Width = 8, Height = 256 },
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		rect.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		return rect;
	}

	private static Label Text( string text, int size, Color colour )
	{
		var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
		label.AddThemeFontSizeOverride( "font_size", size );
		label.AddThemeColorOverride( "font_color", colour );
		label.AddThemeColorOverride( "font_shadow_color", new Color( 0, 0, 0, 0.35f ) );
		return label;
	}

	private static StyleBoxFlat Box( Color colour, int radius )
	{
		var box = new StyleBoxFlat { BgColor = colour };
		box.SetCornerRadiusAll( radius );
		box.SetContentMarginAll( 28 );
		return box;
	}

	private static Button SmallButton( string text, Action pressed )
	{
		var button = new Button { Text = text, CustomMinimumSize = new Vector2( 220, 66 ), FocusMode = Control.FocusModeEnum.None,
			MouseDefaultCursorShape = Control.CursorShape.PointingHand };
		button.AddThemeFontSizeOverride( "font_size", 32 );
		button.AddThemeStyleboxOverride( "normal", Box( new Color( 0.02f, 0.16f, 0.27f, 0.75f ), 14 ) );
		button.AddThemeStyleboxOverride( "hover", Box( new Color( 0.02f, 0.3f, 0.5f, 0.9f ), 14 ) );
		button.AddThemeStyleboxOverride( "pressed", Box( new Color( 0.02f, 0.3f, 0.5f, 0.9f ), 14 ) );
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.TextClick );
		button.Pressed += pressed;
		return button;
	}
}
