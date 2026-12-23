using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// List All Attractions management screen — 1:1 reconstruction from Game.exe.
///
/// Constructor: FUN_00519d70 at 0x00519d70.
/// Virtual coordinate space: 2048×1536. Design pixels = virtual ÷ 2.
///
/// Assets (confirmed from decompile + ui.wad):
///   !window.MD2, !frame.MD2, !cbut.MD2 — the original chrome. Flat panels stand in for it:
///   the model backdrops did not follow the controls and the list ran out of them.
///   tab_arides / tab_ashops / tab_asshows / tab_afeatures / tab_afacility  — tab buttons
///   clim_sunp.fsh / clim_snowm.fsh  — seasonal performance icons (TextureRect)
///   b_okay / b_cancel / b_help / b_close  — action buttons
///
/// Column headings (UIText IDs, confirmed from UITEXT.str decode):
///   0x15b=347 Name | 0x15c=348 Users Last Month | 0x15d=349 Excitement
///   0x163=355 Customer Satisfaction | 0x15e=350 State Of Repair | 0x00ac=172 Profit Last Month
///
/// Filter tabs (UIText): 342 All Rides | 343 All Shops | 344 All Sideshows
///                        345 All Features | 346 All Facilities
/// </summary>
public sealed partial class IncAttractionListDialog : Control
{
	private sealed record TabDef( string Label, string SubDir, string TabTexture, int TitleUiText );

	private static readonly TabDef[] Tabs =
	{
		new( "Rides",      "rides",      "tab_arides",    UiString.AllRides      ),
		new( "Shops",      "shops",      "tab_ashops",    UiString.AllShops      ),
		new( "Sideshows",  "sideshow",   "tab_asshows",   UiString.AllSideshows  ),
		new( "Features",   "features",   "tab_afeatures", UiString.AllFeatures   ),
		new( "Facilities", "facilities", "tab_afacility", UiString.AllFacilities ),
	};

	private static readonly int[] ColUiStrings =
	{
		UiString.ListColName,
		UiString.ListColUsersLastMonth,
		UiString.ListColExcitement,
		UiString.ListColCustSatisfaction,
		UiString.ListColStateOfRepair,
		UiString.FinColProfitLM,
	};

	private static readonly int[] ColMinWidths = { 0, 76, 68, 90, 76, 76 };

	private LevelLoader _loader      = null!;
	private GameUiScale _scale;
	private Action      _closeAction = null!;

	private Control _panel        = null!;
	private Control _contentFrame = null!;
	private Control _summaryFrame = null!;

	// ── Content widgets ────────────────────────────────────────────────────────
	private Label _titleLabel = null!;
	private Tree  _tree       = null!;
	private int   _activeTab;
	private readonly Dictionary<int, IncMd2Button> _tabButtons = new();

	private Label _runningCostLabel   = null!;
	private Label _totalProfitLabel   = null!;
	private Label _upgradeStatusLabel = null!;

	// ── Lifecycle ─────────────────────────────────────────────────────────────

	public void Init( LevelLoader loader, GameUiScale scale )
	{
		_loader      = loader;
		_scale       = scale;
		_closeAction = CloseDialog;
		MouseFilter  = MouseFilterEnum.Ignore;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Build();
	}

	public void Open( string? initialSubDir = null )
	{
		if ( !_panel.Visible )
			UiWindowStack.Push( _closeAction );

		MoveToFront();
		_panel.Visible = true;
		SelectTab( FindTabIndex( initialSubDir ) );
	}

	public void CloseDialog()
	{
		UiWindowStack.Remove( _closeAction );
		_panel.Visible = false;
	}

	// ── Build ─────────────────────────────────────────────────────────────────

	private void Build()
	{
		// Outer panel — nearly full-screen, matching original game layout.
		_panel = new Control { Visible = false, ClipContents = true };
		_panel.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		_panel.OffsetLeft   =  _scale.I(  8 );
		_panel.OffsetTop    =  _scale.I(  8 );
		_panel.OffsetRight  = -_scale.I(  8 );
		_panel.OffsetBottom = -_scale.I(  8 );
		AddChild( _panel );

		UiViewportHelper.AddFlatBackdrop( _panel, UiViewportHelper.WindowColour );

		// Content sits on top of the window backdrop.
		var padding = new MarginContainer();
		padding.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		padding.AddThemeConstantOverride( "margin_left",   _scale.I( 12 ) );
		padding.AddThemeConstantOverride( "margin_top",    _scale.I(  8 ) );
		padding.AddThemeConstantOverride( "margin_right",  _scale.I( 12 ) );
		padding.AddThemeConstantOverride( "margin_bottom", _scale.I(  8 ) );
		_panel.AddChild( padding );

		var outer = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		outer.AddThemeConstantOverride( "separation", _scale.I( 4 ) );
		padding.AddChild( outer );

		BuildTitleRow( outer );
		BuildTabStrip( outer );
		BuildListArea( outer );
		BuildBottomRow( outer );
	}

	// ── Title row ─────────────────────────────────────────────────────────────

	private void BuildTitleRow( VBoxContainer outer )
	{
		var row = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			CustomMinimumSize   = new Vector2( 0, _scale.I( 40 ) ),
		};
		row.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		outer.AddChild( row );

		_titleLabel = new Label
		{
			Text                = "",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			VerticalAlignment   = VerticalAlignment.Center,
		};
		_titleLabel.AddThemeFontSizeOverride( "font_size", _scale.I( 20 ) );
		_titleLabel.AddThemeColorOverride( "font_color", Colors.White );
		row.AddChild( _titleLabel );

		var helpBtn = IncButton.Create( _loader, "help", _scale.V( 32, 32 ), "Help" );
		helpBtn.Disabled = true;
		row.AddChild( helpBtn );

		var closeBtn = IncButton.Create( _loader, "close", _scale.V( 32, 32 ), "Close" );
		closeBtn.Pressed += CloseDialog;
		row.AddChild( closeBtn );
	}

	// ── Tab strip ─────────────────────────────────────────────────────────────

	private void BuildTabStrip( VBoxContainer outer )
	{
		var strip = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		strip.AddThemeConstantOverride( "separation", _scale.I( 2 ) );
		outer.AddChild( strip );

		var tabSize = _scale.V( 60, 60 );
		for ( int i = 0; i < Tabs.Length; i++ )
		{
			int captured = i;
			var tab      = Tabs[i];

			var btn = IncMd2Button.CreateFromMd2(
				_loader,
				md2File: $"{tab.TabTexture}.MD2",
				size:    tabSize,
				tooltip: tab.Label,
				toggle:  true,
				sound:   UiSoundPlayer.UiSound.Select );
			btn.Name = tab.Label;
			btn.Pressed += () => SelectTab( captured );

			_tabButtons[i] = btn;
			strip.AddChild( btn );
		}

		strip.AddChild( new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill } );
	}

	// ── Column headers + Tree list ────────────────────

	private void BuildListArea( VBoxContainer outer )
	{
		// Inner border for the whole list region.
		_contentFrame = new Control
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		outer.AddChild( _contentFrame );

		UiViewportHelper.AddFlatBackdrop( _contentFrame, UiViewportHelper.FrameColour );

		var contentMargin = new MarginContainer();
		contentMargin.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		contentMargin.AddThemeConstantOverride( "margin_left",   _scale.I( 8 ) );
		contentMargin.AddThemeConstantOverride( "margin_top",    _scale.I( 8 ) );
		contentMargin.AddThemeConstantOverride( "margin_right",  _scale.I( 8 ) );
		contentMargin.AddThemeConstantOverride( "margin_bottom", _scale.I( 8 ) );
		_contentFrame.AddChild( contentMargin );

		var listVBox = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		listVBox.AddThemeConstantOverride( "separation", 0 );
		contentMargin.AddChild( listVBox );

		BuildColumnHeaders( listVBox );
		BuildTreeList( listVBox );
	}

	private void BuildColumnHeaders( VBoxContainer listVBox )
	{
		var headerRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		headerRow.AddThemeConstantOverride( "separation", 0 );
		listVBox.AddChild( headerRow );

		for ( int col = 0; col < ColUiStrings.Length; col++ )
		{
			bool isName = col == 0;
			string text = UiText.Get( ColUiStrings[col] ).Replace( '\n', ' ' );

			var cell = new Control
			{
				CustomMinimumSize   = new Vector2(
					isName ? 0 : _scale.I( ColMinWidths[col] ),
					_scale.I( 36 ) ),
				SizeFlagsHorizontal = isName ? SizeFlags.ExpandFill : SizeFlags.ShrinkCenter,
				SizeFlagsVertical   = SizeFlags.ShrinkBegin,
			};
			headerRow.AddChild( cell );

			UiViewportHelper.AddFlatBackdrop( cell, UiViewportHelper.HeaderColour );

			var lbl = new Label
			{
				Text                = text,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment   = VerticalAlignment.Center,
				AutowrapMode        = TextServer.AutowrapMode.WordSmart,
			};
			lbl.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
			lbl.AddThemeFontSizeOverride( "font_size", _scale.I( 11 ) );
			lbl.AddThemeColorOverride( "font_color", Colors.White );
			lbl.MouseFilter = MouseFilterEnum.Ignore;
			cell.AddChild( lbl );
		}

	}

	private void BuildTreeList( VBoxContainer listVBox )
	{
		var listDark = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		listDark.AddThemeStyleboxOverride( "panel", new StyleBoxFlat
		{
			BgColor = new Color( 0.02f, 0.02f, 0.04f ),
		} );
		listVBox.AddChild( listDark );

		_tree = new Tree
		{
			HideRoot            = true,
			SelectMode          = Tree.SelectModeEnum.Row,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
			Columns             = ColUiStrings.Length,
		};
		// Column titles are rendered by !cbut headers above; disable built-in header row.
		_tree.SetColumnTitlesVisible( false );
		_tree.AddThemeFontSizeOverride( "font_size", _scale.I( 11 ) );
		_tree.AddThemeColorOverride( "font_color", Colors.White );

		for ( int col = 0; col < ColUiStrings.Length; col++ )
		{
			bool isName = col == 0;
			_tree.SetColumnExpand( col, isName );
			if ( !isName )
				_tree.SetColumnCustomMinimumWidth( col, _scale.I( ColMinWidths[col] ) );
		}

		listDark.AddChild( _tree );
	}

	// ── Bottom row: summary panel + ok/cancel ─────────────────────────────────

	private void BuildBottomRow( VBoxContainer outer )
	{
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride( "separation", _scale.I( 6 ) );
		outer.AddChild( row );

		// Left spacer pushes the summary panel toward center.
		row.AddChild( new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill } );

		// The summary panel.
		_summaryFrame = new Control
		{
			CustomMinimumSize   = new Vector2( _scale.I( 460 ), _scale.I( 120 ) ),
			SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
			SizeFlagsVertical   = SizeFlags.ShrinkEnd,
		};
		row.AddChild( _summaryFrame );

		UiViewportHelper.AddFlatBackdrop( _summaryFrame, UiViewportHelper.FrameColour );

		var summaryContent = new MarginContainer();
		summaryContent.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		summaryContent.AddThemeConstantOverride( "margin_left",   _scale.I( 10 ) );
		summaryContent.AddThemeConstantOverride( "margin_top",    _scale.I(  6 ) );
		summaryContent.AddThemeConstantOverride( "margin_right",  _scale.I( 10 ) );
		summaryContent.AddThemeConstantOverride( "margin_bottom", _scale.I(  6 ) );
		_summaryFrame.AddChild( summaryContent );

		var summaryVBox = new VBoxContainer();
		summaryVBox.AddThemeConstantOverride( "separation", _scale.I( 3 ) );
		summaryContent.AddChild( summaryVBox );

		_runningCostLabel   = BuildSummaryLine( summaryVBox,
			UiText.Get( UiString.AttrRunningCosts ).Replace( '\n', ' ' ), "—" );
		_totalProfitLabel   = BuildSummaryLine( summaryVBox,
			UiText.Get( UiString.ListColTotalProfit ).Replace( '\n', ' ' ), "—" );
		_upgradeStatusLabel = BuildSummaryLine( summaryVBox,
			UiText.Get( UiString.UpgradeStatus ).Replace( '\n', ' ' ),
			UiText.Get( UiString.NotUpgraded ).Replace( '\n', ' ' ) );

		// Seasonal performance icons: clim_sunp (warm+) and clim_snowm (cold−).
		var iconRow = new HBoxContainer();
		iconRow.AddThemeConstantOverride( "separation", _scale.I( 6 ) );
		summaryVBox.AddChild( iconRow );

		var sunTex  = GameUiTextures.LoadOptional( "clim_sunp" );
		var snowTex = GameUiTextures.LoadOptional( "clim_snowm" );

		if ( sunTex != null )
		{
			var sunRect = new TextureRect
			{
				Texture             = sunTex,
				StretchMode         = TextureRect.StretchModeEnum.KeepAspect,
				CustomMinimumSize   = _scale.V( 36, 36 ),
			};
			iconRow.AddChild( sunRect );
		}

		if ( snowTex != null )
		{
			var snowRect = new TextureRect
			{
				Texture           = snowTex,
				StretchMode       = TextureRect.StretchModeEnum.KeepAspect,
				CustomMinimumSize = _scale.V( 36, 36 ),
			};
			iconRow.AddChild( snowRect );
		}

		// Small spacer between summary and ok/cancel.
		row.AddChild( new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill } );

		// OK and Cancel buttons, right-aligned at the bottom of the window.
		var btnCol = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkEnd };
		btnCol.AddThemeConstantOverride( "separation", _scale.I( 4 ) );
		row.AddChild( btnCol );

		var okBtn = IncButton.Create( _loader, "okay", _scale.V( 32, 32 ), "OK" );
		okBtn.Pressed += CloseDialog;
		btnCol.AddChild( okBtn );

		var cancelBtn = IncButton.Create( _loader, "cancel", _scale.V( 32, 32 ), "Cancel" );
		cancelBtn.Pressed += CloseDialog;
		btnCol.AddChild( cancelBtn );
	}

	private Label BuildSummaryLine( VBoxContainer parent, string labelText, string value )
	{
		var hbox = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		hbox.AddThemeConstantOverride( "separation", _scale.I( 4 ) );
		parent.AddChild( hbox );

		var lbl = new Label
		{
			Text                = labelText,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			VerticalAlignment   = VerticalAlignment.Center,
		};
		lbl.AddThemeFontSizeOverride( "font_size", _scale.I( 11 ) );
		lbl.AddThemeColorOverride( "font_color", new Color( 0.82f, 0.88f, 0.95f ) );
		hbox.AddChild( lbl );

		var val = new Label { Text = value, VerticalAlignment = VerticalAlignment.Center };
		val.AddThemeFontSizeOverride( "font_size", _scale.I( 11 ) );
		val.AddThemeColorOverride( "font_color", Colors.White );
		hbox.AddChild( val );

		return val;
	}

	// ── Tab selection ─────────────────────────────────────────────────────────

	private void SelectTab( int index )
	{
		_activeTab = index;
		foreach ( var pair in _tabButtons )
			pair.Value.SetActive( pair.Key == _activeTab );

		var tab = Tabs[index];
		_titleLabel.Text = UiText.Get( tab.TitleUiText ).Replace( '\n', ' ' );
		PopulateTree( tab.SubDir );
	}

	private int FindTabIndex( string? subDir )
	{
		if ( string.IsNullOrEmpty( subDir ) ) return 0;
		for ( int i = 0; i < Tabs.Length; i++ )
			if ( string.Equals( Tabs[i].SubDir, subDir, StringComparison.OrdinalIgnoreCase ) )
				return i;
		return 0;
	}

	// ── Tree population ───────────────────────────────────────────────────────

	private void PopulateTree( string subDir )
	{
		_tree.Clear();
		var root = _tree.CreateItem();

		var placedCounts = BuildPlacedCounts();

		IEnumerable<IGameObject> objects = string.IsNullOrEmpty( subDir )
			? _loader.ObjectCatalog.GetAll()
			: _loader.ObjectCatalog.GetBySubDir( subDir );

		var sorted = objects
			.Where( o => LobbyProgress.InCatalogue( o ) && LobbyProgress.TicketPrice( o ) == 0 )
			.OrderBy(
				o => string.IsNullOrWhiteSpace( o.Metadata!.Name ) ? o.WadName : o.Metadata.Name,
				StringComparer.OrdinalIgnoreCase );

		foreach ( var obj in sorted )
		{
			var   meta      = obj.Metadata!;
			var   name      = string.IsNullOrWhiteSpace( meta.Name ) ? obj.WadName : meta.Name;
			int   placed    = placedCounts.TryGetValue( obj.Id, out int c ) ? c : 0;
			float excite    = meta.Usage.ExcitementLevel;

			var item = _tree.CreateItem( root );
			item.SetText( 0, name );
			item.SetText( 1, placed > 0 ? placed.ToString() : "—" );
			item.SetText( 2, placed > 0 ? FormatRating( excite ) : "—" );
			item.SetText( 3, "—" );
			item.SetText( 4, "—" );
			item.SetText( 5, "—" );
		}
	}

	private Dictionary<string, int> BuildPlacedCounts()
	{
		var counts    = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
		var placedRoot = _loader.GetNodeOrNull<Node3D>( "placed_objects" );
		if ( placedRoot != null )
			CountPlacedRecursive( placedRoot, counts );
		return counts;
	}

	private static void CountPlacedRecursive( Node node, Dictionary<string, int> counts )
	{
		if ( node.HasMeta( "dbg_catalog_id" ) )
		{
			string id = (string)node.GetMeta( "dbg_catalog_id" );
			counts.TryGetValue( id, out int existing );
			counts[id] = existing + 1;
		}
		foreach ( Node child in node.GetChildren() )
			CountPlacedRecursive( child, counts );
	}

	private static string FormatRating( float value )
		=> value > 0f ? $"{(int)Mathf.Round( value )}" : "—";
}
