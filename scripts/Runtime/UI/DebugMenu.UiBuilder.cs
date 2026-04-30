using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

public partial class DebugMenu
{
	// ── Component definition ──────────────────────────────────────────────────

	private sealed record UiBuilderComponentDef( string Label, string Kind, string? AssetStem, Vector2 Size );

	private sealed class UiBuilderComponentData
	{
		public required string Kind { get; init; }
		public string AssetStem { get; set; } = "";
		public string Text { get; set; } = "";
		public string FontName { get; set; } = "";
		public int FontSize { get; set; } = 18;
	}

	private enum UiBuilderTextureFiltering
	{
		Nearest,
		Linear,
	}

	// ── Draggable canvas item ─────────────────────────────────────────────────

	private sealed partial class UiBuilderItem : Control
	{
		private const float ResizeGripSize = 14f;

		private readonly DebugMenu _owner;
		private bool _dragging;
		private bool _resizing;

		public required UiBuilderComponentData Data { get; init; }

		// Set by CreateUiBuilderMd2Backdrop so _Ready can do a deferred viewport sync.
		internal Action? ViewportSyncAction { get; set; }

		// W/H aspect ratio to maintain during resize (0 = free, >0 = locked).
		internal float LockedAspectRatio { get; set; }

		internal bool BreakAspectRatio { get; set; }

		public UiBuilderItem( DebugMenu owner )
		{
			_owner = owner;
			MouseFilter = MouseFilterEnum.Stop;
			ClipContents = true;
		}

		public override void _Ready()
		{
			// Defer one frame so layout has propagated before we size the SubViewport.
			if ( ViewportSyncAction != null )
				Callable.From( ViewportSyncAction ).CallDeferred();
		}

		public override void _GuiInput( InputEvent @event )
		{
			if ( @event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left )
			{
				if ( mouse.Pressed )
				{
					_owner.SelectUiBuilderItem( this );
					_resizing = IsInResizeGrip( mouse.Position );
					_dragging = !_resizing;
					AcceptEvent();
					return;
				}
				_dragging = false;
				_resizing = false;
				AcceptEvent();
				return;
			}

			if ( @event is not InputEventMouseMotion motion || (!_dragging && !_resizing) )
				return;

			if ( _resizing )
			{
				float dx = motion.Relative.X;
				float dy = motion.Relative.Y;
				if ( LockedAspectRatio > 0f && !BreakAspectRatio )
				{
					// Dominant axis drives the other to preserve natural mesh proportions.
					if ( Mathf.Abs( dx ) >= Mathf.Abs( dy ) )
					{
						float w = Mathf.Max( 24f, Size.X + dx );
						Size = new Vector2( w, Mathf.Max( 18f, w / LockedAspectRatio ) );
					}
					else
					{
						float h = Mathf.Max( 18f, Size.Y + dy );
						Size = new Vector2( Mathf.Max( 24f, h * LockedAspectRatio ), h );
					}
				}
				else
				{
					Size = new Vector2( Mathf.Max( 24f, Size.X + dx ), Mathf.Max( 18f, Size.Y + dy ) );
				}
			}
			else
			{
				Position += motion.Relative;
			}

			_owner.SyncUiBuilderInspectorFromSelection();
			QueueRedraw();
			AcceptEvent();
		}

		public override void _Draw()
		{
			bool selected = _owner._uiBuilderSelected == this;
			var borderColor = selected ? new Color( 1f, 0.82f, 0.25f ) : new Color( 0.45f, 0.7f, 1f, 0.45f );
			DrawRect( new Rect2( Vector2.Zero, Size ), borderColor, filled: false, width: selected ? 2f : 1f );

			var gripRect = new Rect2(
				new Vector2( Size.X - ResizeGripSize, Size.Y - ResizeGripSize ),
				new Vector2( ResizeGripSize, ResizeGripSize ) );
			DrawRect( gripRect, selected ? borderColor : new Color( 0.45f, 0.7f, 1f, 0.25f ) );
		}

		private bool IsInResizeGrip( Vector2 point )
			=> point.X >= Size.X - ResizeGripSize && point.Y >= Size.Y - ResizeGripSize;
	}

	// ── Built-in non-MD2 entries shown before the dynamic MD2 list ────────────

	private static readonly UiBuilderComponentDef[] UiBuilderBuiltins =
	{
		new( "Inc Button: OK",      "inc_button", "okay",    new Vector2( 42, 42 ) ),
		new( "Inc Button: Cancel",  "inc_button", "cancel",  new Vector2( 42, 42 ) ),
		new( "Inc Button: Close",   "inc_button", "close",   new Vector2( 42, 42 ) ),
		new( "Inc Button: Help",    "inc_button", "help",    new Vector2( 42, 42 ) ),
		new( "Inc Button: Options", "inc_button", "options", new Vector2( 42, 42 ) ),
		new( "Label",               "label",      null,      new Vector2( 160, 28 ) ),
		new( "Panel",               "panel",      null,      new Vector2( 220, 120 ) ),
		new( "Checkbox",            "checkbox",   null,      new Vector2( 160, 32 ) ),
		new( "Slider",              "slider",     null,      new Vector2( 180, 28 ) ),
	};

	// Populated at runtime from ui.wad via ListUiMd2Names().
	private readonly List<UiBuilderComponentDef> _uiBuilderComponents = new();

	// ── State ─────────────────────────────────────────────────────────────────

	private Control? _uiBuilderCanvas;
	private ItemList? _uiBuilderPalette;
	private RichTextLabel? _uiBuilderHelp;
	private TextEdit? _uiBuilderExportText;
	private OptionButton? _uiBuilderTextureFilterOption;
	private UiBuilderItem? _uiBuilderSelected;
	private readonly List<UiBuilderItem> _uiBuilderItems = new();
	private LineEdit? _uiBuilderNameEdit;
	private LineEdit? _uiBuilderTextEdit;
	private LineEdit? _uiBuilderAssetEdit;
	private Label? _uiBuilderFontLabel;
	private OptionButton? _uiBuilderFontOption;
	private SpinBox? _uiBuilderFontSizeSpin;
	private SpinBox? _uiBuilderXSpin;
	private SpinBox? _uiBuilderYSpin;
	private SpinBox? _uiBuilderWSpin;
	private SpinBox? _uiBuilderHSpin;
	private CheckBox? _uiBuilderBreakAspectCheck;
	private bool _uiBuilderSyncingInspector;
	private UiBuilderTextureFiltering _uiBuilderTextureFiltering = UiBuilderTextureFiltering.Nearest;
	private readonly Dictionary<string, FontFile?> _uiBuilderFontCache = new( StringComparer.OrdinalIgnoreCase );

	private static readonly Shader UiBuilderLinearShader =
		GD.Load<Shader>( "res://shaders/terrain.gdshader" );

	private static readonly Shader UiBuilderNearestShader =
		GD.Load<Shader>( "res://shaders/terrain_nearest.gdshader" );

	// Fullscreen mode: when true the debug panel fills the viewport.
	private bool _uiBuilderFullscreen;

	// Saved normal-mode panel offsets so we can restore them.
	private float _savedPanelOffsetLeft  = -840f;
	private float _savedPanelOffsetRight =    0f;

	// ── Tab construction ──────────────────────────────────────────────────────

	private void BuildUiBuilderTab()
	{
		var tab = new HSplitContainer { Name = "UI Builder", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		tab.SplitOffsets = new[] { 270 };
		_tabs.AddChild( tab );

		var sidebar = new VBoxContainer { CustomMinimumSize = new Vector2( 260, 0 ) };
		sidebar.AddThemeConstantOverride( "separation", 5 );
		tab.AddChild( sidebar );

		// Header row: help text + fullscreen button
		var headerRow = new HBoxContainer();
		sidebar.AddChild( headerRow );

		_uiBuilderHelp = new RichTextLabel
		{
			BbcodeEnabled = true,
			FitContent = true,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			Text = "[color=#88ccff][b]UI Builder[/b][/color] — pick, add, drag/resize. Export → JSON.",
		};
		_uiBuilderHelp.AddThemeFontSizeOverride( "normal_font_size", 11 );
		headerRow.AddChild( _uiBuilderHelp );

		var fsBtn = new Button { Text = "⛶", TooltipText = "Toggle fullscreen (F2)" };
		fsBtn.Pressed += ToggleUiBuilderFullscreen;
		headerRow.AddChild( fsBtn );

		// Palette — filled once after init
		_uiBuilderPalette = new ItemList
		{
			CustomMinimumSize = new Vector2( 240, 0 ),
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		_uiBuilderPalette.AddThemeFontSizeOverride( "font_size", 11 );
		_uiBuilderPalette.ItemActivated += _ => AddSelectedUiBuilderComponent();
		sidebar.AddChild( _uiBuilderPalette );

		var addButton = new Button { Text = "Add Component" };
		addButton.Pressed += AddSelectedUiBuilderComponent;
		sidebar.AddChild( addButton );

		var filterRow = new HBoxContainer();
		filterRow.AddThemeConstantOverride( "separation", 6 );
		sidebar.AddChild( filterRow );

		filterRow.AddChild( new Label { Text = "Texture" } );
		_uiBuilderTextureFilterOption = new OptionButton
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			TooltipText = "Nearest keeps upscaled UI textures crisp; Linear smooths/blurs them.",
		};
		_uiBuilderTextureFilterOption.AddItem( "Nearest" );
		_uiBuilderTextureFilterOption.AddItem( "Linear" );
		_uiBuilderTextureFilterOption.Select( (int)_uiBuilderTextureFiltering );
		_uiBuilderTextureFilterOption.ItemSelected += index => SetUiBuilderTextureFiltering( (UiBuilderTextureFiltering)index );
		filterRow.AddChild( _uiBuilderTextureFilterOption );

		sidebar.AddChild( new HSeparator() );
		sidebar.AddChild( BuildUiBuilderInspector() );
		sidebar.AddChild( new HSeparator() );

		var toolbar = new HBoxContainer();
		toolbar.AddThemeConstantOverride( "separation", 4 );
		sidebar.AddChild( toolbar );

		var previousButton = new Button { Text = "Prev", TooltipText = "Select previous placed component" };
		previousButton.Pressed += () => SelectAdjacentUiBuilderItem( -1 );
		toolbar.AddChild( previousButton );

		var nextButton = new Button { Text = "Next", TooltipText = "Select next placed component" };
		nextButton.Pressed += () => SelectAdjacentUiBuilderItem( 1 );
		toolbar.AddChild( nextButton );

		var duplicateButton = new Button { Text = "Duplicate" };
		duplicateButton.Pressed += DuplicateSelectedUiBuilderItem;
		toolbar.AddChild( duplicateButton );

		var deleteButton = new Button { Text = "Delete", TooltipText = "Delete selected component (Delete)" };
		deleteButton.Pressed += DeleteSelectedUiBuilderItem;
		toolbar.AddChild( deleteButton );

		var frontButton = new Button { Text = "Bring Front" };
		frontButton.Pressed += () => MoveSelectedUiBuilderItemToFront();
		toolbar.AddChild( frontButton );

		var clearButton = new Button { Text = "Clear" };
		clearButton.Pressed += ClearUiBuilderCanvas;
		toolbar.AddChild( clearButton );

		var exportButton = new Button { Text = "Export JSON" };
		exportButton.Pressed += ExportUiBuilderLayout;
		sidebar.AddChild( exportButton );

		_uiBuilderExportText = new TextEdit
		{
			CustomMinimumSize = new Vector2( 240, 80 ),
			WrapMode = TextEdit.LineWrappingMode.Boundary,
		};
		_uiBuilderExportText.AddThemeFontSizeOverride( "font_size", 10 );
		sidebar.AddChild( _uiBuilderExportText );

		// Canvas
		var canvasWrap = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		canvasWrap.AddThemeStyleboxOverride( "panel", new StyleBoxFlat
		{
			BgColor = new Color( 0f, 0f, 0f, 0f ),
			BorderColor = new Color( 0.25f, 0.45f, 0.8f, 0.55f ),
			BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
		} );
		tab.AddChild( canvasWrap );

		_uiBuilderCanvas = new Control
		{
			Name = "UiBuilderCanvas",
			MouseFilter = Control.MouseFilterEnum.Pass,
			ClipContents = true,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		canvasWrap.AddChild( _uiBuilderCanvas );
	}

	/// <summary>
	/// Called by DebugMenu after Init() so the loader is ready.
	/// Populates the palette with all MD2s from ui.wad + built-in entries.
	/// </summary>
	private void PopulateUiBuilderPalette()
	{
		if ( _uiBuilderPalette == null ) return;

		_uiBuilderComponents.Clear();
		_uiBuilderPalette.Clear();

		// MD2 entries from ui.wad, grouped by prefix
		var md2Names = _loader.ListUiMd2Names();

		// Group by prefix so the list is navigable
		var groups = new (string Prefix, string Display)[]
		{
			( "!",          "Structural" ),
			( "b_",         "Button" ),
			( "cb_",        "Coaster Build" ),
			( "tab_",       "Tab" ),
			( "tb_",        "Toolbar" ),
			( "giz",        "Gizmo" ),
			( "clim_",      "Climate" ),
			( "comp",       "Compass" ),
			( "slide",      "Slidebox" ),
			( "",           "Other" ),
		};

		var assigned = new HashSet<string>( StringComparer.OrdinalIgnoreCase );

		foreach ( var (prefix, display) in groups )
		{
			var matches = prefix == ""
				? md2Names.Where( n => !assigned.Contains( n ) ).ToArray()
				: md2Names.Where( n => n.StartsWith( prefix, StringComparison.OrdinalIgnoreCase ) && !assigned.Contains( n ) ).ToArray();

			if ( matches.Length == 0 ) continue;

			// Group header (disabled item used as separator label)
			int headerIdx = _uiBuilderPalette.AddItem( $"── {display} ──" );
			_uiBuilderPalette.SetItemDisabled( headerIdx, true );

			foreach ( var name in matches )
			{
				assigned.Add( name );
				var stem = System.IO.Path.GetFileNameWithoutExtension( name );
				var def = new UiBuilderComponentDef( $"  {name}", "md2_any", name, new Vector2( 160, 120 ) );
				_uiBuilderComponents.Add( def );
				_uiBuilderPalette.AddItem( $"  {name}" );
			}
		}

		// Divider before builtins
		int sepIdx = _uiBuilderPalette.AddItem( "── Engine Widgets ──" );
		_uiBuilderPalette.SetItemDisabled( sepIdx, true );

		foreach ( var def in UiBuilderBuiltins )
		{
			_uiBuilderComponents.Add( def );
			_uiBuilderPalette.AddItem( $"  {def.Label}" );
		}

		// Select first real entry
		for ( int i = 0; i < _uiBuilderPalette.ItemCount; i++ )
		{
			if ( !_uiBuilderPalette.IsItemDisabled( i ) )
			{
				_uiBuilderPalette.Select( i );
				break;
			}
		}
	}

	// ── Inspector ─────────────────────────────────────────────────────────────

	private Control BuildUiBuilderInspector()
	{
		var grid = new GridContainer { Columns = 2 };
		grid.AddThemeConstantOverride( "h_separation", 6 );
		grid.AddThemeConstantOverride( "v_separation", 4 );

		_uiBuilderNameEdit  = AddUiBuilderLineEdit( grid, "Name" );
		_uiBuilderTextEdit  = AddUiBuilderLineEdit( grid, "Text" );
		_uiBuilderAssetEdit = AddUiBuilderLineEdit( grid, "Asset/stem" );
		( _uiBuilderFontLabel, _uiBuilderFontOption ) = AddUiBuilderFontOption( grid );
		_uiBuilderFontSizeSpin = AddUiBuilderSpin( grid, "Font size" );
		_uiBuilderFontSizeSpin.MinValue = 1;
		_uiBuilderFontSizeSpin.MaxValue = 256;
		_uiBuilderXSpin     = AddUiBuilderSpin( grid, "X" );
		_uiBuilderYSpin     = AddUiBuilderSpin( grid, "Y" );
		_uiBuilderWSpin     = AddUiBuilderSpin( grid, "W" );
		_uiBuilderHSpin     = AddUiBuilderSpin( grid, "H" );
		_uiBuilderBreakAspectCheck = AddUiBuilderCheckBox( grid, "Break aspect" );

		_uiBuilderNameEdit.TextChanged  += _ => ApplyUiBuilderInspectorToSelection();
		_uiBuilderTextEdit.TextChanged  += _ => ApplyUiBuilderInspectorToSelection();
		_uiBuilderAssetEdit.TextChanged += _ => ApplyUiBuilderInspectorToSelection();
		_uiBuilderFontOption.ItemSelected += _ => ApplyUiBuilderInspectorToSelection();
		_uiBuilderFontSizeSpin.ValueChanged += _ => ApplyUiBuilderInspectorToSelection();
		_uiBuilderXSpin.ValueChanged    += _ => ApplyUiBuilderInspectorToSelection();
		_uiBuilderYSpin.ValueChanged    += _ => ApplyUiBuilderInspectorToSelection();
		_uiBuilderWSpin.ValueChanged    += _ => ApplyUiBuilderInspectorToSelection();
		_uiBuilderHSpin.ValueChanged    += _ => ApplyUiBuilderInspectorToSelection();
		_uiBuilderBreakAspectCheck.Toggled += _ => ApplyUiBuilderInspectorToSelection();

		return grid;
	}

	private static LineEdit AddUiBuilderLineEdit( GridContainer grid, string label )
	{
		grid.AddChild( new Label { Text = label } );
		var edit = new LineEdit { CustomMinimumSize = new Vector2( 140, 0 ) };
		grid.AddChild( edit );
		return edit;
	}

	private (Label Label, OptionButton Option) AddUiBuilderFontOption( GridContainer grid )
	{
		var label = new Label { Text = "Font" };
		grid.AddChild( label );
		var option = new OptionButton { CustomMinimumSize = new Vector2( 140, 0 ) };
		option.AddItem( "(default)" );
		foreach ( var fontName in _loader.GetLoadedFontNames() )
			option.AddItem( fontName );
		grid.AddChild( option );
		return (label, option);
	}

	private static SpinBox AddUiBuilderSpin( GridContainer grid, string label )
	{
		grid.AddChild( new Label { Text = label } );
		var spin = new SpinBox
		{
			MinValue = -4096, MaxValue = 4096, Step = 1,
			CustomMinimumSize = new Vector2( 140, 0 ),
		};
		grid.AddChild( spin );
		return spin;
	}

	private static CheckBox AddUiBuilderCheckBox( GridContainer grid, string label )
	{
		grid.AddChild( new Label { Text = label } );
		var check = new CheckBox
		{
			TooltipText = "Allow non-uniform resizing and stretch MD2 previews to the selected rectangle.",
		};
		grid.AddChild( check );
		return check;
	}

	// ── Fullscreen ────────────────────────────────────────────────────────────

	private void ToggleUiBuilderFullscreen()
	{
		_uiBuilderFullscreen = !_uiBuilderFullscreen;
		ApplyUiBuilderFullscreenState();
	}

	private void ApplyUiBuilderFullscreenState()
	{
		if ( _uiBuilderFullscreen )
		{
			_savedPanelOffsetLeft  = _panel.OffsetLeft;
			_savedPanelOffsetRight = _panel.OffsetRight;
			_panel.AnchorLeft  = 0f;
			_panel.AnchorRight = 1f;
			_panel.OffsetLeft  = 0;
			_panel.OffsetRight = 0;
		}
		else
		{
			_panel.AnchorLeft  = 1f;
			_panel.AnchorRight = 1f;
			_panel.OffsetLeft  = _savedPanelOffsetLeft;
			_panel.OffsetRight = _savedPanelOffsetRight;
		}
	}

	// ── Adding components ─────────────────────────────────────────────────────

	private void AddSelectedUiBuilderComponent()
	{
		if ( _uiBuilderPalette == null ) return;

		var selected = _uiBuilderPalette.GetSelectedItems();
		int paletteIdx = selected.Length > 0 ? selected[0] : -1;
		if ( paletteIdx < 0 || _uiBuilderPalette.IsItemDisabled( paletteIdx ) ) return;

		// Map palette index to component def (skip disabled headers)
		int componentIdx = 0;
		for ( int i = 0; i < paletteIdx; i++ )
		{
			if ( !_uiBuilderPalette.IsItemDisabled( i ) )
				componentIdx++;
		}

		if ( componentIdx < 0 || componentIdx >= _uiBuilderComponents.Count ) return;

		AddUiBuilderComponent(
			_uiBuilderComponents[componentIdx],
			new Vector2( 48 + _uiBuilderItems.Count * 16, 48 + _uiBuilderItems.Count * 16 ) );
	}

	private UiBuilderItem AddUiBuilderComponent( UiBuilderComponentDef def, Vector2 position )
	{
		if ( _uiBuilderCanvas == null )
			throw new InvalidOperationException( "UI builder canvas not ready." );

		var data = new UiBuilderComponentData
		{
			Kind      = def.Kind,
			AssetStem = def.AssetStem ?? "",
			Text      = def.Kind switch
			{
				"label"    => "Label text",
				"checkbox" => "Checkbox",
				_          => "",
			},
			FontName = def.Kind == "label" ? ResolveDefaultUiBuilderFontName() : "",
			FontSize = def.Kind == "label" ? 18 : 0,
		};

		var item = new UiBuilderItem( this )
		{
			Name     = $"{def.Kind}_{_uiBuilderItems.Count + 1}",
			Position = position,
			Size     = def.Size,
			Data     = data,
		};

		var visual = CreateUiBuilderVisual( item );
		item.AddChild( visual );
		SetUiBuilderChildMouseIgnore( visual );
		_uiBuilderCanvas.AddChild( item );
		_uiBuilderItems.Add( item );
		SelectUiBuilderItem( item );
		return item;
	}

	private Control CreateUiBuilderVisual( UiBuilderItem item )
	{
		Control visual = item.Data.Kind switch
		{
			"md2_window" => CreateUiBuilderMd2Backdrop( item, _loader.BuildUiWindowPreviewNode() ),
			"md2_frame"  => CreateUiBuilderMd2Backdrop( item, _loader.BuildUiFramePreviewNode() ),
			"md2_cbut"   => CreateUiBuilderMd2Backdrop( item, _loader.BuildUiCbutPreviewNode() ),
			"md2_any"    => CreateUiBuilderMd2Backdrop( item, BuildUiBuilderMd2PreviewNode( item.Data.AssetStem ) ),
			"inc_button" => IncButton.Create( _loader, item.Data.AssetStem, item.Size, item.Data.AssetStem ),
			"label"      => CreateUiBuilderLabel( item ),
			"checkbox" => new CheckBox { Text = item.Data.Text, ButtonPressed = true },
			"slider"   => new HSlider { Value = 50, MinValue = 0, MaxValue = 100 },
			_          => CreateUiBuilderPanel(),
		};

		visual.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		return visual;
	}

	private Label CreateUiBuilderLabel( UiBuilderItem item )
	{
		var label = new Label
		{
			Text = item.Data.Text,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment   = VerticalAlignment.Center,
			AutowrapMode        = TextServer.AutowrapMode.WordSmart,
		};

		var font = LoadUiBuilderFont( item.Data.FontName );
		if ( font != null )
			label.AddThemeFontOverride( "font", font );
		if ( item.Data.FontSize > 0 )
			label.AddThemeFontSizeOverride( "font_size", item.Data.FontSize );

		return label;
	}

	private FontFile? LoadUiBuilderFont( string fontName )
	{
		if ( string.IsNullOrWhiteSpace( fontName ) )
			return null;

		if ( _uiBuilderFontCache.TryGetValue( fontName, out var cached ) )
			return cached;

		var path = _loader.GetFontPath( fontName );
		var font = path != null ? ResourceLoader.Load<FontFile>( path ) : null;
		_uiBuilderFontCache[fontName] = font;
		return font;
	}

	private string ResolveDefaultUiBuilderFontName()
		=> _loader.GetLoadedFontNames().FirstOrDefault() ?? "";

	private Control CreateUiBuilderMd2Backdrop( UiBuilderItem item, Node3D node )
	{
		var holder = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
		holder.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );

		var stretchRoot = new Node3D { Name = $"{node.Name}_aspect_stretch" };
		stretchRoot.AddChild( node );

		bool stretchVerticalOnZ = UsesUiBuilderTopDownPlane( node );
		var baseMeshScales = UiViewportHelper.EnumerateMeshInstances( node )
			.ToDictionary( mesh => mesh, mesh => mesh.Scale );

		var (viewport, camera) = UiViewportHelper.AddMd2Backdrop( holder, stretchRoot );
		ApplyUiBuilderTextureFiltering( stretchRoot );

		// Centre the mesh at origin so the camera always looks at the right spot.
		// FrameToMeshBounds returns the natural W/H aspect ratio which we lock on the item.
		float naturalAspect = UiViewportHelper.FrameToMeshBounds( viewport, camera, stretchRoot );
		item.LockedAspectRatio = naturalAspect;

		void Sync()
		{
			if ( GodotObject.IsInstanceValid( item ) && GodotObject.IsInstanceValid( viewport ) && GodotObject.IsInstanceValid( camera ) )
			{
				ApplyUiBuilderAspectStretch( item, baseMeshScales, naturalAspect, stretchVerticalOnZ );
				UiViewportHelper.SyncViewportToControl( item, viewport, camera, stretchRoot );
			}
		}

		// Re-sync on every resize (item is already in tree when this fires).
		item.ItemRectChanged += Sync;

		// Initial sync: if item is already in the tree (rebuild case), call deferred directly.
		// Otherwise _Ready will do it once the item enters the tree.
		if ( item.IsInsideTree() )
			Callable.From( Sync ).CallDeferred();
		else
			item.ViewportSyncAction = Sync;

		return holder;
	}

	private void SetUiBuilderTextureFiltering( UiBuilderTextureFiltering filtering )
	{
		if ( _uiBuilderTextureFiltering == filtering )
			return;

		_uiBuilderTextureFiltering = filtering;
		foreach ( var item in _uiBuilderItems )
			RebuildUiBuilderItemVisual( item );
	}

	private void ApplyUiBuilderTextureFiltering( Node node )
	{
		var shader = _uiBuilderTextureFiltering == UiBuilderTextureFiltering.Nearest
			? UiBuilderNearestShader
			: UiBuilderLinearShader;
		var standardFilter = _uiBuilderTextureFiltering == UiBuilderTextureFiltering.Nearest
			? StandardMaterial3D.TextureFilterEnum.Nearest
			: StandardMaterial3D.TextureFilterEnum.LinearWithMipmaps;

		foreach ( var child in node.GetChildren() )
		{
			if ( child is MeshInstance3D mesh )
			{
				for ( int surfaceIndex = 0; surfaceIndex < mesh.GetSurfaceOverrideMaterialCount(); surfaceIndex++ )
				{
					var material = mesh.GetSurfaceOverrideMaterial( surfaceIndex );
					if ( material is ShaderMaterial shaderMaterial )
						shaderMaterial.Shader = shader;
					else if ( material is StandardMaterial3D standardMaterial )
						standardMaterial.TextureFilter = standardFilter;
				}
			}

			ApplyUiBuilderTextureFiltering( child );
		}
	}

	private static bool UsesUiBuilderTopDownPlane( Node3D node )
	{
		if ( !UiViewportHelper.TryGetMergedMeshBounds( node, out var merged ) )
			return false;

		float halfX = merged.Size.X * 0.5f;
		float halfY = merged.Size.Y * 0.5f;
		float halfZ = merged.Size.Z * 0.5f;
		return halfY < halfX * 0.1f && halfZ > halfX * 0.1f;
	}

	private static void ApplyUiBuilderAspectStretch(
		UiBuilderItem item,
		Dictionary<MeshInstance3D, Vector3> baseMeshScales,
		float naturalAspect,
		bool stretchVerticalOnZ )
	{
		var stretch = Vector3.One;
		if ( item.BreakAspectRatio && naturalAspect > 0.001f && item.Size.Y > 0.001f )
		{
			float targetAspect = item.Size.X / item.Size.Y;
			if ( targetAspect >= naturalAspect )
			{
				stretch.X = targetAspect / naturalAspect;
			}
			else if ( stretchVerticalOnZ )
			{
				stretch.Z = naturalAspect / targetAspect;
			}
			else
			{
				stretch.Y = naturalAspect / targetAspect;
			}
		}

		foreach ( var (mesh, baseScale) in baseMeshScales )
		{
			if ( GodotObject.IsInstanceValid( mesh ) )
				mesh.Scale = new Vector3( baseScale.X * stretch.X, baseScale.Y * stretch.Y, baseScale.Z * stretch.Z );
		}
	}

	private static Control CreateUiBuilderPanel()
	{
		var panel = new Panel();
		panel.AddThemeStyleboxOverride( "panel", new StyleBoxFlat
		{
			BgColor      = new Color( 0.12f, 0.18f, 0.28f, 0.78f ),
			BorderColor  = new Color( 0.55f, 0.75f, 1f, 0.55f ),
			BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
		} );
		return panel;
	}

	private static void SetUiBuilderChildMouseIgnore( Node node )
	{
		if ( node is Control control )
			control.MouseFilter = Control.MouseFilterEnum.Ignore;
		foreach ( var child in node.GetChildren() )
			SetUiBuilderChildMouseIgnore( child );
	}

	// ── Selection / inspector ─────────────────────────────────────────────────

	private void SelectUiBuilderItem( UiBuilderItem? item )
	{
		_uiBuilderSelected?.QueueRedraw();
		_uiBuilderSelected = item;
		_uiBuilderSelected?.QueueRedraw();
		SyncUiBuilderInspectorFromSelection();
	}

	private void SyncUiBuilderInspectorFromSelection()
	{
		if ( _uiBuilderNameEdit == null || _uiBuilderTextEdit == null || _uiBuilderAssetEdit == null ||
		     _uiBuilderFontLabel == null || _uiBuilderFontOption == null || _uiBuilderFontSizeSpin == null ||
		     _uiBuilderXSpin == null || _uiBuilderYSpin == null || _uiBuilderWSpin == null || _uiBuilderHSpin == null ||
		     _uiBuilderBreakAspectCheck == null )
			return;

		_uiBuilderSyncingInspector = true;
		try
		{
			var item = _uiBuilderSelected;
			bool has = item != null;
			bool isLabel = item?.Data.Kind == "label";
			_uiBuilderNameEdit.Editable  = has;
			_uiBuilderTextEdit.Editable  = has;
			_uiBuilderAssetEdit.Editable = has;
			_uiBuilderFontLabel.Visible = isLabel;
			_uiBuilderFontOption.Visible = isLabel;
			_uiBuilderFontOption.Disabled = !isLabel;
			_uiBuilderFontSizeSpin.Visible = isLabel;
			_uiBuilderFontSizeSpin.Editable = isLabel;
			_uiBuilderXSpin.Editable     = has;
			_uiBuilderYSpin.Editable     = has;
			_uiBuilderWSpin.Editable     = has;
			_uiBuilderHSpin.Editable     = has;
			_uiBuilderBreakAspectCheck.Disabled = !has;

			_uiBuilderNameEdit.Text  = item?.Name ?? "";
			_uiBuilderTextEdit.Text  = item?.Data.Text ?? "";
			_uiBuilderAssetEdit.Text = item?.Data.AssetStem ?? "";
			SelectUiBuilderFontOption( item?.Data.FontName ?? "" );
			_uiBuilderFontSizeSpin.Value = item?.Data.FontSize > 0 ? item.Data.FontSize : 18;
			_uiBuilderXSpin.Value    = item?.Position.X ?? 0;
			_uiBuilderYSpin.Value    = item?.Position.Y ?? 0;
			_uiBuilderWSpin.Value    = item?.Size.X ?? 0;
			_uiBuilderHSpin.Value    = item?.Size.Y ?? 0;
			_uiBuilderBreakAspectCheck.ButtonPressed = item?.BreakAspectRatio ?? false;
		}
		finally
		{
			_uiBuilderSyncingInspector = false;
		}
	}

	private void ApplyUiBuilderInspectorToSelection()
	{
		if ( _uiBuilderSyncingInspector || _uiBuilderSelected == null ||
		     _uiBuilderNameEdit == null || _uiBuilderTextEdit == null || _uiBuilderAssetEdit == null ||
		     _uiBuilderFontOption == null || _uiBuilderFontSizeSpin == null ||
		     _uiBuilderXSpin == null || _uiBuilderYSpin == null || _uiBuilderWSpin == null || _uiBuilderHSpin == null ||
		     _uiBuilderBreakAspectCheck == null )
			return;

		var item = _uiBuilderSelected;
		item.Name         = string.IsNullOrWhiteSpace( _uiBuilderNameEdit.Text ) ? item.Name : _uiBuilderNameEdit.Text;
		item.Data.Text    = _uiBuilderTextEdit.Text;
		item.Data.AssetStem = _uiBuilderAssetEdit.Text;
		if ( item.Data.Kind == "label" )
		{
			item.Data.FontName = GetSelectedUiBuilderFontName();
			item.Data.FontSize = Mathf.Max( 1, (int)_uiBuilderFontSizeSpin.Value );
		}
		item.Position     = new Vector2( (float)_uiBuilderXSpin.Value, (float)_uiBuilderYSpin.Value );
		item.Size         = new Vector2( Mathf.Max( 16f, (float)_uiBuilderWSpin.Value ), Mathf.Max( 16f, (float)_uiBuilderHSpin.Value ) );
		item.BreakAspectRatio = _uiBuilderBreakAspectCheck.ButtonPressed;

		RebuildUiBuilderItemVisual( item );
		item.QueueRedraw();
	}

	private void SelectUiBuilderFontOption( string fontName )
	{
		if ( _uiBuilderFontOption == null )
			return;

		for ( int i = 0; i < _uiBuilderFontOption.ItemCount; i++ )
		{
			if ( string.Equals( _uiBuilderFontOption.GetItemText( i ), fontName, StringComparison.OrdinalIgnoreCase ) )
			{
				_uiBuilderFontOption.Select( i );
				return;
			}
		}

		_uiBuilderFontOption.Select( 0 );
	}

	private string GetSelectedUiBuilderFontName()
	{
		if ( _uiBuilderFontOption == null )
			return "";

		int selected = _uiBuilderFontOption.Selected;
		if ( selected <= 0 )
			return "";

		return _uiBuilderFontOption.GetItemText( selected );
	}

	private void RebuildUiBuilderItemVisual( UiBuilderItem item )
	{
		foreach ( var child in item.GetChildren() )
			child.QueueFree();

		var visual = CreateUiBuilderVisual( item );
		item.AddChild( visual );
		SetUiBuilderChildMouseIgnore( visual );
	}

	// ── Actions ───────────────────────────────────────────────────────────────

	private bool IsUiBuilderTabActive()
		=> _tabs != null && _tabs.GetCurrentTabControl()?.Name == "UI Builder";

	private void SelectAdjacentUiBuilderItem( int direction )
	{
		if ( _uiBuilderItems.Count == 0 )
		{
			SelectUiBuilderItem( null );
			return;
		}

		int index = _uiBuilderSelected != null ? _uiBuilderItems.IndexOf( _uiBuilderSelected ) : -1;
		if ( index < 0 )
			index = direction >= 0 ? -1 : 0;

		int next = Mathf.PosMod( index + direction, _uiBuilderItems.Count );
		SelectUiBuilderItem( _uiBuilderItems[next] );
	}

	private void DuplicateSelectedUiBuilderItem()
	{
		if ( _uiBuilderSelected == null ) return;

		var source = _uiBuilderSelected;
		var def    = new UiBuilderComponentDef( source.Name, source.Data.Kind, source.Data.AssetStem, source.Size );
		var copy   = AddUiBuilderComponent( def, source.Position + new Vector2( 20, 20 ) );
		copy.Data.Text = source.Data.Text;
		copy.Data.FontName = source.Data.FontName;
		copy.Data.FontSize = source.Data.FontSize;
		copy.Name      = $"{source.Name}_copy";
		copy.BreakAspectRatio = source.BreakAspectRatio;
		RebuildUiBuilderItemVisual( copy );
		SelectUiBuilderItem( copy );
	}

	private void DeleteSelectedUiBuilderItem()
	{
		if ( _uiBuilderSelected == null ) return;

		var item = _uiBuilderSelected;
		_uiBuilderItems.Remove( item );
		SelectUiBuilderItem( null );
		item.QueueFree();
	}

	private void MoveSelectedUiBuilderItemToFront()
	{
		if ( _uiBuilderSelected == null || _uiBuilderCanvas == null ) return;
		_uiBuilderCanvas.MoveChild( _uiBuilderSelected, _uiBuilderCanvas.GetChildCount() - 1 );
	}

	private void ClearUiBuilderCanvas()
	{
		foreach ( var item in _uiBuilderItems )
			item.QueueFree();

		_uiBuilderItems.Clear();
		SelectUiBuilderItem( null );
		if ( _uiBuilderExportText != null )
			_uiBuilderExportText.Text = "";
	}

	// ── Export ────────────────────────────────────────────────────────────────

	private void ExportUiBuilderLayout()
	{
		var json = BuildUiBuilderExportJson();
		if ( _uiBuilderExportText != null )
			_uiBuilderExportText.Text = json;

		DisplayServer.ClipboardSet( json );
		GD.Print( $"[DebugMenu] UI Builder exported {_uiBuilderItems.Count} component(s) to clipboard." );
	}

	private string BuildUiBuilderExportJson()
	{
		var sb = new StringBuilder();
		sb.AppendLine( "{" );
		sb.AppendLine( "  \"tool\": \"OpenTPI Debug UI Builder\"," );
		sb.AppendLine( "  \"canvas\": {" );
		sb.AppendLine( $"    \"width\": {FormatJsonFloat( _uiBuilderCanvas?.Size.X ?? 0f )}," );
		sb.AppendLine( $"    \"height\": {FormatJsonFloat( _uiBuilderCanvas?.Size.Y ?? 0f )}" );
		sb.AppendLine( "  }," );
		sb.AppendLine( "  \"components\": [" );

		for ( int i = 0; i < _uiBuilderItems.Count; i++ )
		{
			var item = _uiBuilderItems[i];
			var data = item.Data;
			sb.AppendLine( "    {" );
			sb.AppendLine( $"      \"name\": \"{EscapeJson( item.Name )}\"," );
			sb.AppendLine( $"      \"kind\": \"{EscapeJson( data.Kind )}\"," );
			sb.AppendLine( $"      \"asset\": \"{EscapeJson( data.AssetStem )}\"," );
			sb.AppendLine( $"      \"text\": \"{EscapeJson( data.Text )}\"," );
			sb.AppendLine( $"      \"font\": \"{EscapeJson( data.FontName )}\"," );
			sb.AppendLine( $"      \"fontSize\": {data.FontSize}," );
			sb.AppendLine( $"      \"x\": {FormatJsonFloat( item.Position.X )}," );
			sb.AppendLine( $"      \"y\": {FormatJsonFloat( item.Position.Y )}," );
			sb.AppendLine( $"      \"width\": {FormatJsonFloat( item.Size.X )}," );
			sb.AppendLine( $"      \"height\": {FormatJsonFloat( item.Size.Y )}," );
			sb.AppendLine( $"      \"breakAspectRatio\": {FormatJsonBool( item.BreakAspectRatio )}," );
			sb.AppendLine( $"      \"z\": {item.GetIndex()}" );
			sb.Append( "    }" );
			if ( i < _uiBuilderItems.Count - 1 ) sb.Append( "," );
			sb.AppendLine();
		}

		sb.AppendLine( "  ]" );
		sb.AppendLine( "}" );
		return sb.ToString();
	}

	private static string EscapeJson( string value )
		=> value
			.Replace( "\\", "\\\\" )
			.Replace( "\"", "\\\"" )
			.Replace( "\r", "\\r" )
			.Replace( "\n", "\\n" );

	private static string FormatJsonFloat( float value )
		=> value.ToString( "0.###", CultureInfo.InvariantCulture );

	private static string FormatJsonBool( bool value )
		=> value ? "true" : "false";

	// b_ button MD2s embed 6 state meshes (normal/disabled/hilite/hidown/helddown/down) in one file.
	// Only the first state (normal) should be shown in the builder; others are camera-culled in game.
	// assetStem is the full filename e.g. "b_okay.MD2"; check the bare name without extension.
	private static bool IsButtonStem( string assetStem )
	{
		var bare = System.IO.Path.GetFileNameWithoutExtension( assetStem );
		return bare.StartsWith( "b_", StringComparison.OrdinalIgnoreCase );
	}

	// Returns the stem after stripping "b_" prefix and extension: "b_okay.MD2" → "okay".
	private static string GetButtonStem( string assetStem )
	{
		var bare = System.IO.Path.GetFileNameWithoutExtension( assetStem );
		return bare.StartsWith( "b_", StringComparison.OrdinalIgnoreCase )
			? bare.Substring( 2 )
			: bare;
	}

	private Node3D BuildUiBuilderMd2PreviewNode( string assetStem )
	{
		var bare = System.IO.Path.GetFileNameWithoutExtension( assetStem );
		if ( IsButtonStem( assetStem ) )
			return _loader.BuildUiButtonPreviewNode( GetButtonStem( assetStem ) );

		if ( bare.StartsWith( "!", StringComparison.OrdinalIgnoreCase ) )
			return _loader.BuildUiMd2PreviewNode( assetStem );

		return _loader.BuildUiMd2DefaultPreviewNode( assetStem );
	}
}
