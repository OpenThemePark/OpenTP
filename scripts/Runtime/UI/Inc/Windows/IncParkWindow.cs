using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// One of the park's management windows: the shared backdrop, title, help and close buttons,
/// optional folder tabs and a content sheet. The content is rebuilt on every opening and tab
/// change; values registered with <see cref="Live"/> follow the running park.
/// </summary>
internal abstract partial class IncParkWindow : Control
{
	protected sealed record TabDef( string Name, string Title, string? Model = null );

	protected static Color Yellow => UiTheme.Color( "window/yellow" );
	protected static Color Blue => UiTheme.Color( "window/blue" );

	protected LevelLoader Level = null!;
	protected int Tab;

	private readonly List<Action> _live = new();
	private Action _close = null!;
	private ParkFinance? _park;
	private Control _panel = null!;
	private Control? _overlay;
	private double _since;

	protected static bool French => GameOptions.Language == GameLanguage.French;
	protected static string T( string english, string french ) => French ? french : english;
	/// <summary>An interface string on one line.</summary>
	protected static string S( int index ) => UiText.Line( index );
	/// <summary>"n/a": what the runtime does not simulate is never given a figure.</summary>
	protected static string NotAvailable => UiText.Line( 65 );
	protected static string Money( int amount ) => OpenTP.Simulation.Finance.MoneyDisplayCore.Format( amount );

	protected virtual bool FullScreenView => false;
	protected virtual Vector2 WindowSize => new( 1500, 900 );
	protected virtual IReadOnlyList<TabDef> Tabs => Array.Empty<TabDef>();
	/// <summary>The title of the window on the current tab.</summary>
	protected abstract string Caption { get; }
	/// <summary>What the help button shows.</summary>
	protected abstract string Explanation { get; }
	protected abstract void Fill( VBoxContainer content );

	public void Init( LevelLoader level )
	{
		Level = level;
		_close = Close;
		Visible = false;
		MouseFilter = MouseFilterEnum.Stop;
		ProcessMode = ProcessModeEnum.Always;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
	}

	public virtual void Open( int tab = 0 )
	{
		if ( Level.Finance is not { } park )
			return;
		_park = park;
		Tab = tab;
		if ( !Visible )
			UiWindowStack.Push( _close );
		Visible = true;
		MoveToFront();
		Rebuild();
	}

	public virtual void Close()
	{
		UiWindowStack.Remove( _close );
		Visible = false;
		Clear();
	}

	public override void _ExitTree() => UiWindowStack.Remove( _close );

	public override void _Process( double delta )
	{
		if ( !Visible )
			return;
		// A reload replaces the park and everything the window was showing.
		if ( Level.Finance != _park )
		{
			Close();
			return;
		}

		if ( (_since += delta) < 0.25 )
			return;
		Refresh();
	}

	protected void Refresh()
	{
		_since = 0;
		foreach ( var update in _live )
			update();
	}

	/// <summary>Runs now and then a few times a second while the window shows.</summary>
	protected void Live( Action update )
	{
		_live.Add( update );
		update();
	}

	private void Clear()
	{
		_live.Clear();
		_overlay = null;
		foreach ( var child in GetChildren() )
		{
			RemoveChild( child );
			child.QueueFree();
		}
	}

	protected void Rebuild()
	{
		Clear();

		if ( FullScreenView )
		{
			var view = Column( 0 );
			view.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
			AddChild( view );
			Fill( view );
			return;
		}

		var shade = new ColorRect { Color = UiTheme.Color( "window/shade_color" ) };
		shade.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		AddChild( shade );

		_panel = IncWindowSkin.CenteredPanel( WindowSize );
		AddChild( _panel );
		IncWindowSkin.Backdrop( _panel );
		var margin = new MarginContainer { Size = WindowSize };
		foreach ( var side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" } )
			margin.AddThemeConstantOverride( side, 28 );
		_panel.AddChild( margin );
		var rows = Column( 12 );
		margin.AddChild( rows );

		var header = Row( 12 );
		rows.AddChild( header );
		var title = IncWindowSkin.Title( Caption, 1, 40 );
		title.Name = "Title";
		header.AddChild( title );
		header.AddChild( IncWindowSkin.Help( 60, ToggleHelp ) );
		header.AddChild( IncWindowSkin.Close( 60, Close ) );

		var folder = Column( 0 );
		folder.SizeFlagsVertical = SizeFlags.ExpandFill;
		rows.AddChild( folder );
		if ( Tabs.Count > 1 )
			folder.AddChild( TabStrip() );
		var sheet = IncWindowSkin.Sheet();
		folder.AddChild( sheet );
		var content = Column( 12 );
		content.SizeFlagsVertical = SizeFlags.ExpandFill;
		sheet.AddChild( content );
		Fill( content );
	}

	private Control TabStrip()
	{
		var strip = Row( 6 );
		for ( int i = 0; i < Tabs.Count; i++ )
		{
			int index = i;
			var def = Tabs[i];
			BaseButton button;
			if ( def.Model != null && IncWindowSkin.Picture( Level, def.Model ) is { } picture )
			{
				button = new TextureButton { TextureNormal = picture, IgnoreTextureSize = true,
					StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2( 76, 64 ),
					TooltipText = def.Title, FocusMode = FocusModeEnum.None };
				strip.AddChild( IncWindowSkin.Folder( button, 1 ) );
				IncWindowSkin.Select( button, index == Tab, 1 );
			}
			else
			{
				var text = Push( def.Name, def.Title, null );
				text.CustomMinimumSize = new Vector2( 260, 56 );
				foreach ( var state in new[] { "normal", "hover", "pressed" } )
				{
					var box = IncWindowSkin.Box( index == Tab ? IncWindowSkin.SheetColour : UiTheme.Color( "window/box" ), 14, 10 );
					box.CornerRadiusBottomLeft = box.CornerRadiusBottomRight = 0;
					text.AddThemeStyleboxOverride( state, box );
				}
				button = text;
				text.AddToGroup( "window_tab" );
				text.SetMeta( "tab_open", index == Tab );
				strip.AddChild( text );
			}

			button.Name = def.Name;
			button.Pressed += () =>
			{
				UiSoundPlayer.Play( UiSoundPlayer.UiSound.Select );
				Tab = index;
				// The strip is rebuilt, which must not happen while its button is reporting.
				Callable.From( Rebuild ).CallDeferred();
			};
		}

		return strip;
	}

	private void ToggleHelp()
	{
		if ( _overlay != null )
		{
			Dismiss();
			return;
		}

		var (box, column) = Overlay();
		column.AddChild( Wrapped( Explanation, 28, Colors.White ) );
		var back = Push( "HelpBack", T( "Back", "Retour" ), Dismiss );
		back.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		column.AddChild( back );
		_overlay = box;
	}

	/// <summary>Asks a yes or no question over the window.</summary>
	protected void Confirm( string question, Action yes )
	{
		Dismiss();
		var (box, column) = Overlay();
		column.AddChild( Wrapped( question, 30, Colors.White ) );
		var buttons = Row( 40 );
		buttons.Alignment = BoxContainer.AlignmentMode.Center;
		column.AddChild( buttons );
		buttons.AddChild( IconButton( "ConfirmYes", "b_okay.MD2", "✔", () => { Dismiss(); yes(); } ) );
		buttons.AddChild( IconButton( "ConfirmNo", "b_cancel.MD2", "✘", Dismiss ) );
		_overlay = box;
	}

	/// <summary>Shows a message over the window.</summary>
	protected void Tell( string message )
	{
		Dismiss();
		var (box, column) = Overlay();
		column.AddChild( Wrapped( message, 30, Colors.White ) );
		var ok = IconButton( "MessageOk", "b_okay.MD2", "✔", Dismiss );
		ok.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		column.AddChild( ok );
		_overlay = box;
	}

	private void Dismiss()
	{
		_overlay?.QueueFree();
		_overlay = null;
	}

	private (Control, VBoxContainer) Overlay()
	{
		var shade = new ColorRect { Color = UiTheme.Color( "window/shade_color_2" ), Size = _panel.Size };
		_panel.AddChild( shade );
		var centre = new CenterContainer { Size = _panel.Size };
		shade.AddChild( centre );
		var box = new PanelContainer { CustomMinimumSize = new Vector2( 760, 0 ) };
		box.AddThemeStyleboxOverride( "panel", IncWindowSkin.Screen() );
		centre.AddChild( box );
		var column = Column( 24 );
		box.AddChild( column );
		return (shade, column);
	}

	// ── Pieces ───────────────────────────────────────────────────────────────

	protected static HBoxContainer Row( int separation )
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride( "separation", separation );
		return row;
	}

	protected static VBoxContainer Column( int separation )
	{
		var column = new VBoxContainer();
		column.AddThemeConstantOverride( "separation", separation );
		return column;
	}

	protected static Label Text( string text, int size, Color colour )
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride( "font_size", size );
		label.AddThemeColorOverride( "font_color", colour );
		return label;
	}

	protected static Label Wrapped( string text, int size, Color colour )
	{
		var label = Text( text, size, colour );
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.HorizontalAlignment = HorizontalAlignment.Center;
		return label;
	}

	/// <summary>A black screen holding a column.</summary>
	protected static VBoxContainer Screen( Container into, bool expand = true, int width = 0 )
	{
		var screen = new PanelContainer { CustomMinimumSize = new Vector2( width, 0 ),
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = expand ? SizeFlags.ExpandFill : SizeFlags.Fill };
		screen.AddThemeStyleboxOverride( "panel", IncWindowSkin.Screen() );
		into.AddChild( screen );
		var column = Column( 10 );
		screen.AddChild( column );
		return column;
	}

	/// <summary>A two column list of captions and values.</summary>
	protected static GridContainer Figures( Container into )
	{
		var grid = new GridContainer { Columns = 2 };
		grid.AddThemeConstantOverride( "h_separation", 30 );
		grid.AddThemeConstantOverride( "v_separation", 10 );
		into.AddChild( grid );
		return grid;
	}

	protected Label Figure( GridContainer grid, string caption, Func<string> read, int size = 25 )
	{
		grid.AddChild( Text( caption, size, Yellow ) );
		var value = Text( "", size, Colors.White );
		value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		value.HorizontalAlignment = HorizontalAlignment.Right;
		value.CustomMinimumSize = new Vector2( 150, 0 );
		grid.AddChild( value );
		Live( () => value.Text = read() );
		return value;
	}

	/// <summary>
	/// A list with column titles; a width of zero takes what is left. <paramref name="rows"/> is
	/// read again while the window shows, and the row's key keeps the selection.
	/// </summary>
	protected Tree Table( Container into, string name, (string Title, int Width)[] columns,
		Func<List<(int Key, string[] Cells)>> rows, Action<int?>? selected = null )
	{
		var tree = new Tree { Name = name, Columns = columns.Length, HideRoot = true, ColumnTitlesVisible = true,
			SelectMode = Tree.SelectModeEnum.Row, SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
		for ( int i = 0; i < columns.Length; i++ )
		{
			tree.SetColumnTitle( i, columns[i].Title );
			tree.SetColumnExpand( i, columns[i].Width == 0 );
			if ( columns[i].Width > 0 )
				tree.SetColumnCustomMinimumWidth( i, columns[i].Width );
			tree.SetColumnClipContent( i, true );
		}

		tree.AddThemeFontSizeOverride( "font_size", 22 );
		tree.AddThemeFontSizeOverride( "title_button_font_size", 20 );
		tree.AddThemeColorOverride( "font_color", Colors.White );
		tree.AddThemeColorOverride( "title_button_color", Colors.White );
		tree.AddThemeStyleboxOverride( "panel", IncWindowSkin.Screen() );
		foreach ( var state in new[] { "title_button_normal", "title_button_hover", "title_button_pressed" } )
			tree.AddThemeStyleboxOverride( state, IncWindowSkin.Box( UiTheme.Color( "window/tree" ), 6, 6 ) );
		into.AddChild( tree );

		int? chosen = null;
		var items = new List<(int Key, TreeItem Item)>();
		tree.ItemSelected += () =>
		{
			int key = tree.GetSelected().GetMetadata( 0 ).AsInt32();
			if ( key == chosen )
				return;
			chosen = key;
			selected?.Invoke( key );
		};
		Live( () =>
		{
			var now = rows();
			bool same = now.Count == items.Count;
			for ( int i = 0; same && i < now.Count; i++ )
				same = now[i].Key == items[i].Key;
			if ( !same || tree.GetRoot() == null )
			{
				tree.Clear();
				items.Clear();
				var root = tree.CreateItem();
				foreach ( var (key, _) in now )
				{
					var item = tree.CreateItem( root );
					item.SetMetadata( 0, key );
					items.Add( (key, item) );
				}
			}

			for ( int i = 0; i < now.Count; i++ )
				for ( int column = 0; column < columns.Length; column++ )
					items[i].Item.SetText( column, now[i].Cells[column] );
			if ( chosen is { } previous )
			{
				int at = items.FindIndex( entry => entry.Key == previous );
				if ( at < 0 )
				{
					chosen = null;
					selected?.Invoke( null );
				}
				else if ( !same )
					items[at].Item.Select( 0 );
			}
		} );
		return tree;
	}

	protected static Button Push( string name, string text, Action? pressed )
	{
		var button = new Button { Name = name, Text = text, CustomMinimumSize = new Vector2( 220, 54 ),
			FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
		button.AddThemeFontSizeOverride( "font_size", 23 );
		foreach ( var (state, colour) in new[] { ("normal", "1d4f86"), ("hover", "3f9bea"), ("pressed", "256bb0"), ("disabled", "45536a") } )
		{
			var box = IncWindowSkin.Box( new Color( colour ), 10, 8 );
			box.BorderColor = new Color( state == "disabled" ? "6c7890" : "9fd0ff" );
			box.SetBorderWidthAll( UiTheme.Size( "button_border" ) );
			button.AddThemeStyleboxOverride( state, box );
		}
		foreach ( var state in new[] { "font_color", "font_hover_color", "font_pressed_color" } )
			button.AddThemeColorOverride( state, Colors.White );
		if ( pressed != null )
		{
			button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
			button.Pressed += pressed;
		}
		return button;
	}

	/// <summary>A button of the interface pack, or a lettered one when its picture is missing.</summary>
	protected BaseButton IconButton( string name, string model, string fallback, Action pressed, string tooltip = "" )
	{
		var texture = IncWindowSkin.Picture( Level, model );
		BaseButton button = texture == null
			? new Button { Text = fallback }
			: new TextureButton { TextureNormal = texture, IgnoreTextureSize = true,
				StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered };
		button.Name = name;
		button.TooltipText = tooltip;
		button.CustomMinimumSize = new Vector2( 66, 66 );
		button.FocusMode = FocusModeEnum.None;
		button.MouseDefaultCursorShape = CursorShape.PointingHand;
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		button.Pressed += pressed;
		return button;
	}

	/// <summary>The park camera moves over a place, when it is the one looking.</summary>
	protected void LookAt( Vector3 position )
	{
		if ( GetViewport().GetCamera3D() is ParkCamera camera )
			camera.FocusOn( position );
	}
}
