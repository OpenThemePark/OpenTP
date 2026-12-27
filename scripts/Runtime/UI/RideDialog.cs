using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The window of one placed ride, laid out as the original's: its model, its figures, the
/// speed, capacity and cycles sliders with their red lines, and the door. Capacity and cycles
/// stay inside the ride's UsageInfo limits, as Game.exe keeps them (005dfb10, 005dfa00).
/// </summary>
public sealed partial class RideDialog : Control
{
	private static Color Label_ => UiTheme.Color( "ride/label" );

	/// <summary>Opens the park's list of attractions; set by the layer that owns it.</summary>
	internal static Action? ShowList;

	private LevelLoader _level = null!;
	private Node3D _ride = null!;
	private TpiObjectInfo _info = null!;
	private GodotRideVM _vm = null!;
	private Button _open = null!;
	private Label _state = null!;
	private readonly List<Action> _refresh = new();
	private Action _close = null!;

	private static bool French => GameOptions.Language == GameLanguage.French;
	private static string T( string english, string french ) => French ? french : english;

	/// <summary>The settings of a placed ride, shop or side show, or null for any other object.</summary>
	internal static TpiObjectInfo? Settings( LevelLoader level, Node3D root )
		=> level.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata is { } info &&
		   (info.IsPhotoBooth || info.Category.ToLowerInvariant() is "rides" or "shops" or "sideshow") &&
		   root.GetChildren().OfType<GodotRideVM>().Any()
			? info : null;

	/// <summary>Closes an open ride and opens a closed one; a broken or condemned ride keeps its state.</summary>
	internal static void Toggle( LevelLoader level, Node3D root, RideStatus status )
	{
		if ( level.CanToggleRide( root, status ) )
			level.SetRideStatus( root, status == RideStatus.Open ? RideStatus.Closed : RideStatus.Open );
	}

	public static void Open( Node host, LevelLoader level, Node3D root )
	{
		if ( Settings( level, root ) is not { } info )
			return;
		var layer = new CanvasLayer { Layer = 30, ProcessMode = ProcessModeEnum.Always };
		var dialog = new RideDialog { Name = "Ride", _level = level, _ride = root, _info = info,
			_vm = root.GetChildren().OfType<GodotRideVM>().First() };
		layer.AddChild( dialog );
		host.AddChild( layer );
		dialog.Build();
		dialog._close = dialog.Hide;
		SecondScreen.DockDialog( layer, dialog );
		// Stacked once it has moved: leaving its parent takes a window off the stack.
		Callable.From( () =>
		{
			UiWindowStack.Push( dialog._close );
			dialog.VisibilityChanged += () =>
			{
				if ( dialog.Visible ) return;
				UiWindowStack.Remove( dialog._close );
				layer.QueueFree();
			};
			dialog.Refresh();
		} ).CallDeferred();
	}

	public override void _ExitTree() => UiWindowStack.Remove( _close );

	private void Build()
	{
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		MouseFilter = MouseFilterEnum.Stop;

		var panel = IncWindowSkin.CenteredPanel( new Vector2( 1400, 900 ) );
		AddChild( panel );
		IncWindowSkin.Backdrop( panel );
		var margin = new MarginContainer { Size = panel.Size };
		foreach ( var side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" } )
			margin.AddThemeConstantOverride( side, 32 );
		panel.AddChild( margin );
		var rows = Column( 14 );
		margin.AddChild( rows );

		var header = Row( 12 );
		rows.AddChild( header );
		var sign = UiText.ObjectSign( _info.Id )?.Replace( '\n', ' ' );
		header.AddChild( IncWindowSkin.Title( sign ?? _info.Name, 1, 40 ) );
		var dismiss = IncWindowSkin.Close( 60, Hide );
		dismiss.Name = "Done";
		header.AddChild( dismiss );

		var body = Column( 14 );
		body.SizeFlagsVertical = SizeFlags.ExpandFill;
		rows.AddChild( body );
		var columns = Row( 18 );
		columns.SizeFlagsVertical = SizeFlags.ExpandFill;
		body.AddChild( columns );

		columns.AddChild( PreviewScreen() );
		columns.AddChild( FiguresScreen() );
		if ( _info.Category.Equals( "rides", StringComparison.OrdinalIgnoreCase ) )
			columns.AddChild( Sliders() );
		body.AddChild( PriceBox() );
		body.AddChild( Footer() );
	}

	private TpiUpgradeLevel? CurrentLevel()
		=> _info.Upgrades.ElementAtOrDefault( _level.Visitors?.RideAt( _ride )?.Upgrade.Level ?? 0 );

	private Control PreviewScreen()
	{
		var screen = new PanelContainer { CustomMinimumSize = new Vector2( 380, 0 ), SizeFlagsVertical = SizeFlags.ShrinkBegin };
		screen.AddThemeStyleboxOverride( "panel", IncWindowSkin.Screen() );
		var column = Column( 4 );
		screen.AddChild( column );
		var preview = new ModelPreview { CustomMinimumSize = new Vector2( 0, 360 ) };
		preview.Init( _level );
		column.AddChild( preview );
		if ( _level.ObjectCatalog.Get( _ride.GetMeta( "dbg_catalog_id", "" ).AsString() ) is { } definition )
			preview.Show( definition );
		var upgraded = Text( UiText.Line( 37 ), 24, Colors.White );
		upgraded.HorizontalAlignment = HorizontalAlignment.Center;
		column.AddChild( upgraded );
		if ( (!_level.IsWorldPark || _level.Staff?.WorldMechanics != null) && _info.RideResearchPath() != null )
		{
			var order = Push( "Upgrade", "", () => _level.Visitors?.ToggleUpgrade( _ride, _info ) );
			column.AddChild( order );
			_refresh.Add( () =>
			{
				var park = _level.Visitors;
				var state = park?.RideAt( _ride )?.Upgrade ?? default;
				int? cost = park?.UpgradeCost( _ride, _info );
				upgraded.Text = $"{T( "Level", "Niveau" )} {state.Level + 1}";
				order.Visible = state.Requested || cost.HasValue;
				order.Disabled = !state.Requested && (cost == null || (_level.Finance?.Balance ?? 0) <= cost);
				order.Text = state.Requested ? T( "Cancel upgrade", "Annuler les travaux" )
					: $"{T( "Upgrade", "Améliorer" )}  $ {cost}";
			} );
		}
		// World 004ae1c0..004ae23a uses the completed research entry for
		// this parent. 004af513 rejects only a balance below the price.
		if ( _level.WorldStandaloneAddon( _info.Id ) is { Metadata: { } extra } definitionExtra &&
			_level.GetParent().FindChild( "IncUi", true, false ) is IncUi ui )
		{
			var name = UiText.ObjectSign( extra.Id )?.Replace( '\n', ' ' ) ?? definitionExtra.DisplayName;
			var buy = Push( $"RideAddon{extra.Id}", $"{name}  $ {ParkFinance.CataloguePrice( extra )}", () =>
			{
				if ( !GodotObject.IsInstanceValid( _ride ) || _ride.IsQueuedForDeletion() ||
					_level.WorldStandaloneAddon( _info.Id ) != definitionExtra || !ui.Cursor.CanSelectFromCatalogue( definitionExtra ) )
					return;
				ui.Cursor.BeginObjectPlacement( definitionExtra );
				Hide();
			} );
			column.AddChild( buy );
			_refresh.Add( () => buy.Disabled = !ui.Cursor.CanSelectFromCatalogue( definitionExtra ) );
		}
		foreach ( var trackExtra in _level.WorldTrackAddons( _ride ) )
		{
			if ( _level.GetParent().FindChild( "IncUi", true, false ) is not IncUi panel ) break;
			var item = trackExtra.Metadata!;
			var label = UiText.ObjectSign( item.Id )?.Replace( '\n', ' ' ) ?? trackExtra.DisplayName;
			var button = Push( $"RideAddon{item.Id}", $"{label}  $ {ParkFinance.CataloguePrice( item )}", () =>
			{
				if ( !_level.WorldTrackAddons( _ride ).Contains( trackExtra ) ||
					!panel.Cursor.CanSelectFromCatalogue( trackExtra ) ) return;
				panel.Cursor.BeginTrackAddon( _ride, trackExtra );
				Hide();
			} );
			column.AddChild( button );
			_refresh.Add( () => button.Disabled = !panel.Cursor.CanSelectFromCatalogue( trackExtra ) );
		}
		return screen;
	}

	private Control FiguresScreen()
	{
		var screen = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		screen.AddThemeStyleboxOverride( "panel", IncWindowSkin.Screen() );
		var grid = new GridContainer { Columns = 2 };
		grid.AddThemeConstantOverride( "h_separation", 24 );
		grid.AddThemeConstantOverride( "v_separation", 16 );
		screen.AddChild( grid );

		var ride = () => _level.Visitors?.RideAt( _ride );
		Figure( grid, 117, () => ride() is { } used ? $"{used.CustomersLastMonth} (+{used.CustomersThisMonth})" : "—" );
		Bar( grid, 118, () => (ride()?.Excitement ?? _info.Usage.ExcitementLevel) / 100f );
		Bar( grid, 122, () => (ride()?.Satisfaction ?? 0) / 100f );
		Bar( grid, 119, () => Mathf.Clamp( 1 - (CurrentLevel()?.WearRate ?? 0) / 8f, 0, 1 ) );
		Bar( grid, 120, () => (ride()?.Condition ?? 100) / 100f );
		Bar( grid, 121, () => (ride()?.Life ?? 100) / 100f );
		Figure( grid, 123, () => $"$ {CurrentLevel()?.RunningCost ?? 0}" );
		Figure( grid, 124, () =>
		{
			long built = _ride.GetMeta( "built_at_ticks", 0L ).AsInt64();
			bool condemned = _level.GetRideStatus( _ride ) == RideStatus.Condemned;
			return $"$ {_level.Finance?.ScrapValue( _info, _level.ParkTimeTicks - built, condemned ) ?? 0}";
		} );
		return screen;
	}

	private void Figure( GridContainer grid, int caption, Func<string> read )
	{
		grid.AddChild( Text( UiText.Line( caption ), 25, Colors.White ) );
		var value = Text( "", 25, Colors.White );
		value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		grid.AddChild( value );
		_refresh.Add( () => value.Text = read() );
	}

	private void Bar( GridContainer grid, int caption, Func<float> read )
	{
		grid.AddChild( Text( UiText.Line( caption ), 25, Colors.White ) );
		var bar = new RatingBar { CustomMinimumSize = new Vector2( 200, 26 ), SizeFlagsHorizontal = SizeFlags.ExpandFill };
		grid.AddChild( bar );
		_refresh.Add( () => bar.Set( read() ) );
	}

	private Control Sliders()
	{
		var column = Column( 16 );
		column.CustomMinimumSize = new Vector2( 360, 0 );
		var level = CurrentLevel();
		var usage = _info.Usage;
		int Read( string key ) => _level.Visitors?.RideAt( _ride )?.Script.Get( key ) ?? _vm.GetVarByName( key );
		void Write( string key, int value )
		{
			if ( _level.Visitors?.RideAt( _ride ) is { } placed ) placed.Script.Set( key, value );
			else _vm.SetVar( key, value );
		}
		if ( usage.MaxSpeed > 0 && _level.Visitors != null )
			column.AddChild( Setting( "Speed", 932, 1, usage.MaxSpeed, level?.RedLineSpeed ?? 0,
				() => _level.Visitors?.SpeedOf( _ride ) ?? level?.InitSpeed ?? 0,
				value => _level.Visitors?.SetSpeed( _ride, value ) ) );
		column.AddChild( Setting( "Capacity", 936, usage.MinCapacity, usage.MaxCapacity, level?.RedLineCapacity ?? 0,
			() => Read( "VAR_CAPACITY" ), value => Write( "VAR_CAPACITY", value ) ) );
		column.AddChild( Setting( "Duration", 940, usage.MinDuration, usage.MaxDuration, level?.RedLineDuration ?? 0,
			() => Read( "VAR_DURATION" ), value => Write( "VAR_DURATION", value ) ) );
		return column;
	}

	/// <summary>One slider: the green and red bar, − and +, and the value under them.</summary>
	private Control Setting( string name, int caption, int minimum, int maximum, int redLine,
		Func<int> read, Action<int> write )
	{
		var box = new PanelContainer();
		box.AddThemeStyleboxOverride( "panel", IncWindowSkin.Box( UiTheme.Color( "ride/box_panel" ), 14, 10 ) );
		var column = Column( 6 );
		box.AddChild( column );

		maximum = Math.Max( minimum, maximum );
		if ( redLine > minimum && redLine < maximum )
		{
			var line = Row( 0 );
			foreach ( var (share, colour) in new[] { (redLine - minimum, UiTheme.Color( "ride/color" )), (maximum - redLine, UiTheme.Color( "ride/color_2" )) } )
				line.AddChild( new ColorRect { Color = colour, CustomMinimumSize = new Vector2( 0, 12 ),
					SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = share } );
			column.AddChild( line );
		}

		var controls = Row( 10 );
		column.AddChild( controls );
		var slider = new HSlider { Name = name, MinValue = minimum, MaxValue = maximum, Step = 1,
			SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter,
			CustomMinimumSize = new Vector2( 0, 40 ), FocusMode = FocusModeEnum.None };
		controls.AddChild( Step( name + "Less", "−", UiTheme.Color( "ride/less" ), () => slider.Value-- ) );
		controls.AddChild( slider );
		controls.AddChild( Step( name + "More", "+", UiTheme.Color( "ride/more" ), () => slider.Value++ ) );
		slider.ValueChanged += value => write( (int)value );

		var shown = Text( "", 24, Colors.White );
		shown.HorizontalAlignment = HorizontalAlignment.Center;
		var screen = new PanelContainer();
		screen.AddThemeStyleboxOverride( "panel", IncWindowSkin.Box( UiTheme.Color( "ride/screen_panel" ), 8, 6 ) );
		screen.AddChild( shown );
		column.AddChild( screen );
		_refresh.Add( () =>
		{
			slider.SetValueNoSignal( read() );
			// The strings leave a numbered slot for the value.
			var label = System.Text.RegularExpressions.Regex.Replace( UiText.Line( caption ), @"\{\d+\}", "" ).TrimEnd( ':', ' ' );
			shown.Text = $"{label} : {(int)slider.Value}";
		} );
		return box;
	}

	// What one use costs: the visitor pays it on the way out.
	private Control PriceBox()
	{
		var box = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
		var usage = _info.Usage;
		var setting = Setting( "Price", 935, 0, Math.Max( 100, usage.InitPricePerUse * 3 ), 0,
			() => _level.Visitors?.RideAt( _ride )?.Price ?? usage.InitPricePerUse,
			value => { if ( _level.Visitors?.RideAt( _ride ) is { } ride ) ride.Price = value; } );
		setting.CustomMinimumSize = new Vector2( 520, 0 );
		box.AddChild( setting );
		// Nothing to set before visitors can reach it.
		_refresh.Add( () => setting.Modulate = new Color( 1, 1, 1, _level.Visitors?.RideAt( _ride ) != null ? 1 : 0.45f ) );
		return box;
	}

	private Control Footer()
	{
		var footer = Row( 14 );
		_open = Push( "Open", "", () => Toggle( _level, _ride, _level.GetRideStatus( _ride ) ) );
		_open.Icon = IncWindowSkin.Picture( _level, "b_door.MD2" );
		_open.ExpandIcon = true;
		_open.CustomMinimumSize = new Vector2( 320, 72 );
		footer.AddChild( _open );
		footer.AddChild( Picture( "list", "b_goto.MD2", "≡", () => { Hide(); ShowList?.Invoke(); } ) );
		footer.AddChild( Picture( "previous", "b_arleft.MD2", "◀", () => Turn( -1 ) ) );
		footer.AddChild( Picture( "next", "b_arright.MD2", "▶", () => Turn( 1 ) ) );
		if ( _level.PhotoBoothUpgrade( _ride ) is { Metadata: { } info } booth &&
			_level.GetParent().FindChild( "IncUi", true, false ) is IncUi ui )
		{
			var name = UiText.ObjectSign( info.Id )?.Replace( '\n', ' ' ) ?? booth.DisplayName;
			var buy = Push( "PhotoBooth", $"{name}  $ {ParkFinance.CataloguePrice( info )}", () =>
			{
				if ( ui.Cursor.BeginPhotoBooth( _ride ) ) Hide();
			} );
			footer.AddChild( buy );
			_refresh.Add( () => buy.Disabled = !ui.Cursor.CanSelectFromCatalogue( booth ) );
		}
		_state = new Label { Name = "State", SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart,
			Modulate = new Color( 1, 1, 1, OS.IsDebugBuild() ? 0.7f : 0 ) };
		_state.AddThemeFontSizeOverride( "font_size", 18 );
		footer.AddChild( _state );
		footer.AddChild( Picture( "okay", "b_okay.MD2", "✔", Hide ) );
		return footer;
	}

	/// <summary>The window of the ride built before or after this one.</summary>
	private void Turn( int direction )
	{
		var rides = _level.PlacedAttractions().Where( root => Settings( _level, root ) != null ).ToList();
		int index = rides.IndexOf( _ride );
		if ( rides.Count < 2 || index < 0 )
			return;
		var next = rides[(index + direction + rides.Count) % rides.Count];
		var host = GetParent().GetParent();
		Name = "RideClosing";
		Hide();
		Open( host, _level, next );
	}

	public override void _Process( double delta ) => Refresh();

	private void Refresh()
	{
		if ( !Visible )
			return;
		if ( !IsInstanceValid( _ride ) )
		{
			Hide();
			return;
		}

		foreach ( var refresh in _refresh )
			refresh();
		var status = _level.GetRideStatus( _ride );
		_open.Text = status == RideStatus.Open ? T( "Close the ride", "Fermer l'attraction" ) : T( "Open the ride", "Ouvrir l'attraction" );
		_open.Disabled = !_level.CanToggleRide( _ride, status );
		_state.Text = _level.Visitors?.RideAt( _ride ) is { } ride
			? $"{status}. Queue {ride.Queue.People.Count}/{ride.Queue.Length}, excitement {ride.Excitement}, " +
			  $"condition {(int)ride.Condition}"
			: $"{status}. No queue reaches a path";
	}

	private BaseButton Picture( string name, string model, string fallback, Action pressed )
	{
		var texture = IncWindowSkin.Picture( _level, model );
		BaseButton button = texture == null
			? new Button { Text = fallback }
			: new TextureButton { TextureNormal = texture, IgnoreTextureSize = true,
				StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered };
		button.Name = name;
		button.CustomMinimumSize = new Vector2( 72, 72 );
		button.FocusMode = FocusModeEnum.None;
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		button.Pressed += pressed;
		return button;
	}

	private static Button Push( string name, string text, Action pressed )
	{
		var button = new Button { Name = name, Text = text, FocusMode = FocusModeEnum.None };
		button.AddThemeFontSizeOverride( "font_size", 25 );
		foreach ( var (state, colour) in new[] { ("normal", "1d4f86"), ("hover", "3f9bea"), ("pressed", "256bb0"), ("disabled", "555b66") } )
			button.AddThemeStyleboxOverride( state, IncWindowSkin.Box( new Color( colour ), 12, 8 ) );
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		button.Pressed += pressed;
		return button;
	}

	private static Button Step( string name, string sign, Color colour, Action pressed )
	{
		var button = Push( name, sign, pressed );
		button.CustomMinimumSize = new Vector2( 48, 48 );
		foreach ( var (state, shade) in new[] { ("normal", colour), ("hover", colour.Lightened( 0.25f )), ("pressed", colour.Darkened( 0.25f )) } )
			button.AddThemeStyleboxOverride( state, IncWindowSkin.Box( shade, 24, 2 ) );
		return button;
	}

	private static HBoxContainer Row( int separation )
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride( "separation", separation );
		return row;
	}

	private static VBoxContainer Column( int separation )
	{
		var column = new VBoxContainer();
		column.AddThemeConstantOverride( "separation", separation );
		return column;
	}

	private static Label Text( string text, int size, Color colour )
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride( "font_size", size );
		label.AddThemeColorOverride( "font_color", colour );
		return label;
	}

	/// <summary>The original's red to green gauge.</summary>
	private sealed partial class RatingBar : Control
	{
		private float _value = -1;

		public void Set( float value )
		{
			value = Mathf.Clamp( value, 0, 1 );
			if ( Mathf.IsEqualApprox( value, _value ) )
				return;
			_value = value;
			QueueRedraw();
		}

		public override void _Draw() => IncWindowSkin.DrawGauge( this, new Rect2( Vector2.Zero, Size ), _value );
	}
}
