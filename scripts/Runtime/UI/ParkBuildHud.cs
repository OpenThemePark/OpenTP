using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class ParkBuildHud : CanvasLayer
{
	private sealed record CategoryDef( string Label, string SubDir, string TabTexture );
	private sealed record CatalogEntry( TpiObjectInfo Object, string WadName, string SubDir );
	private static readonly Theme TooltipTheme = BuildTooltipTheme();

	private static readonly CategoryDef[] AttractCategories =
	{
		new( "Rides", "rides", "tab_arides" ),
		new( "Shops", "shops", "tab_ashops" ),
		new( "Facilities", "facilities", "tab_afacility" ),
		new( "Showcase", "sideshow", "tab_asshows" ),
		new( "Features", "features", "tab_afeatures" ),
	};

	private LevelLoader _loader = null!;
	private Control _root = null!;
	private PanelContainer _bar = null!;
	private PanelContainer _dialog = null!;
	private CheckBox _hideUiType4Check = null!;
	private TabContainer _tabContainer = null!;
	private Label _selectedNameLabel = null!;
	private Label _selectedMetaLabel = null!;
	private CheckBox _previewAnimCheck = null!;
	private Label _emptyPreviewLabel = null!;
	private SubViewport _previewViewport = null!;
	private Node3D _previewSceneRoot = null!;
	private Node3D _previewPivot = null!;
	private Camera3D _previewCamera = null!;
	private readonly Dictionary<int, List<CatalogEntry>> _tabEntries = new();
	private GameUiScale _scale = new( 1.0f );
	private Node3D? _currentPreviewNode;
	private bool _suppressPreviewAnimToggle;

	public void Init( LevelLoader loader, float uiScale = 1.0f )
	{
		_loader = loader;
		_scale = new GameUiScale( uiScale );
		Layer = 20;
		ProcessMode = ProcessModeEnum.Always;
		BuildUi();
		PopulateAttractTabs();
	}

	public override void _Process( double delta )
	{
		if ( _dialog.Visible )
			_previewPivot.RotateY( (float)delta * 0.65f );
	}

	private void BuildUi()
	{
		_root = new Control();
		_root.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		AddChild( _root );

		BuildBottomBar();
		BuildAttractDialog();
	}

	private void BuildBottomBar()
	{
		_bar = new PanelContainer();
		_bar.AnchorLeft = 0.5f;
		_bar.AnchorRight = 0.5f;
		_bar.AnchorTop = 1f;
		_bar.AnchorBottom = 1f;
		_bar.OffsetLeft = -_scale.F( 280 );
		_bar.OffsetRight = _scale.F( 280 );
		_bar.OffsetTop = -_scale.F( 74 );
		_bar.OffsetBottom = -_scale.F( 14 );
		_root.AddChild( _bar );

		var style = new StyleBoxFlat
		{
			BgColor = new Color( 0.05f, 0.07f, 0.1f, 0.92f ),
			BorderColor = new Color( 0.35f, 0.5f, 0.65f, 0.9f ),
			BorderWidthLeft = _scale.I( 2 ),
			BorderWidthTop = _scale.I( 2 ),
			BorderWidthRight = _scale.I( 2 ),
			BorderWidthBottom = _scale.I( 2 ),
			CornerRadiusTopLeft = _scale.I( 10 ),
			CornerRadiusTopRight = _scale.I( 10 ),
			CornerRadiusBottomLeft = _scale.I( 10 ),
			CornerRadiusBottomRight = _scale.I( 10 ),
			ContentMarginLeft = _scale.F( 10 ),
			ContentMarginRight = _scale.F( 10 ),
			ContentMarginTop = _scale.F( 8 ),
			ContentMarginBottom = _scale.F( 8 ),
		};
		// Background removed for now
		// _bar.AddThemeStyleboxOverride( "panel", style );

		var buttons = new HBoxContainer();
		buttons.Alignment = BoxContainer.AlignmentMode.Center;
		buttons.AddThemeConstantOverride( "separation", _scale.I( 2 ) );
		_bar.AddChild( buttons );

		buttons.AddChild( CreateGizmoButton( "giz_attract", "Attract", () => ToggleAttractDialog() ) );
		buttons.AddChild( CreateGizmoButton( "giz_staff", "Staff", null ) );
		buttons.AddChild( CreateGizmoButton( "giz_visitors", "Visitors", null ) );
		buttons.AddChild( CreateGizmoButton( "giz_finance", "Finance", null ) );
		buttons.AddChild( CreateGizmoButton( "giz_park", "Park", null ) );
		buttons.AddChild( CreateGizmoButton( "giz_maps", "Maps", null ) );
	}

	/// <summary>Sets the visibility of the bottom button bar.</summary>
	public void SetBottomBarVisible( bool visible )
	{
		_bar.Visible = visible;
	}

	private TextureButton CreateGizmoButton( string baseName, string tooltip, Action? onPressed )
	{
		var button = new TextureButton
		{
			CustomMinimumSize = _scale.V( 88, 42 ),
			StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
			TextureNormal = LoadUiTexture( $"{baseName}.fsh" ),
			TextureHover = LoadUiTexture( $"{baseName}h.fsh" ) ?? LoadUiTexture( $"{baseName}.fsh" ),
			TexturePressed = LoadUiTexture( $"{baseName}h.fsh" ) ?? LoadUiTexture( $"{baseName}.fsh" ),
			TextureDisabled = LoadUiTexture( $"{baseName}d.fsh" ) ?? LoadUiTexture( $"{baseName}.fsh" ),
			IgnoreTextureSize = true,
			Theme = TooltipTheme,
		};
		button.TooltipText = tooltip;

		if ( onPressed != null )
			button.Pressed += onPressed;

		return button;
	}

	private static Theme BuildTooltipTheme()
	{
		var theme = new Theme();
		var panel = new StyleBoxFlat
		{
			BgColor = new Color( "0ec0bb" ),
			CornerRadiusTopLeft = 8,
			CornerRadiusTopRight = 8,
			CornerRadiusBottomLeft = 8,
			CornerRadiusBottomRight = 8,
			ContentMarginLeft = 10,
			ContentMarginRight = 10,
			ContentMarginTop = 6,
			ContentMarginBottom = 6,
		};
		theme.SetStylebox( "panel", "TooltipPanel", panel );
		theme.SetColor( "font_color", "TooltipLabel", Colors.White );
		return theme;
	}

	private void BuildAttractDialog()
	{
		_dialog = new PanelContainer
		{
			Visible = false,
		};
		_dialog.AnchorLeft = 0.08f;
		_dialog.AnchorRight = 0.92f;
		_dialog.AnchorTop = 0.1f;
		_dialog.AnchorBottom = 0.84f;
		_root.AddChild( _dialog );

		var style = new StyleBoxFlat
		{
			BgColor = new Color( 0.06f, 0.07f, 0.1f, 0.96f ),
			BorderWidthLeft = _scale.I( 2 ),
			BorderWidthTop = _scale.I( 2 ),
			BorderWidthRight = _scale.I( 2 ),
			BorderWidthBottom = _scale.I( 2 ),
			CornerRadiusTopLeft = _scale.I( 12 ),
			CornerRadiusTopRight = _scale.I( 12 ),
			CornerRadiusBottomLeft = _scale.I( 12 ),
			CornerRadiusBottomRight = _scale.I( 12 ),
			ContentMarginLeft = _scale.F( 14 ),
			ContentMarginRight = _scale.F( 14 ),
			ContentMarginTop = _scale.F( 14 ),
			ContentMarginBottom = _scale.F( 14 ),
		};
		_dialog.AddThemeStyleboxOverride( "panel", style );

		var outer = new VBoxContainer();
		outer.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
		outer.AddThemeConstantOverride( "separation", _scale.I( 10 ) );
		_dialog.AddChild( outer );

		var topRow = new HBoxContainer();
		topRow.AddThemeConstantOverride( "separation", _scale.I( 10 ) );
		outer.AddChild( topRow );

		var title = new Label
		{
			Text = "Attractions",
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		title.AddThemeFontSizeOverride( "font_size", _scale.I( 26 ) );
		title.AddThemeColorOverride( "font_color", new Color( 0.95f, 0.92f, 0.75f ) );
		topRow.AddChild( title );

		_hideUiType4Check = new CheckBox
		{
			Text = "Hide WhichUIType = 4",
			ButtonPressed = true,
		};
		_hideUiType4Check.Toggled += _ => PopulateAttractTabs();
		topRow.AddChild( _hideUiType4Check );

		var closeBtn = new Button
		{
			Text = "Close",
			CustomMinimumSize = _scale.V( 96, 32 ),
		};
		closeBtn.Pressed += () => _dialog.Visible = false;
		topRow.AddChild( closeBtn );

		var split = new HSplitContainer();
		split.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
		split.SplitOffset = _scale.I( 420 );
		outer.AddChild( split );

		var previewSide = new VBoxContainer();
		previewSide.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		previewSide.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
		previewSide.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		split.AddChild( previewSide );

		_selectedNameLabel = new Label { Text = "Select an item" };
		_selectedNameLabel.AddThemeFontSizeOverride( "font_size", _scale.I( 22 ) );
		_selectedNameLabel.AddThemeColorOverride( "font_color", new Color( 0.93f, 0.92f, 0.9f ) );
		previewSide.AddChild( _selectedNameLabel );

		_selectedMetaLabel = new Label { Text = "" };
		_selectedMetaLabel.AddThemeColorOverride( "font_color", new Color( 0.62f, 0.72f, 0.82f ) );
		previewSide.AddChild( _selectedMetaLabel );

		_previewAnimCheck = new CheckBox
		{
			Text = "Play preview animation",
			ButtonPressed = true,
			Disabled = true,
		};
		_previewAnimCheck.Toggled += OnPreviewAnimationToggled;
		previewSide.AddChild( _previewAnimCheck );

		var viewportContainer = new SubViewportContainer
		{
			Stretch = true,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			CustomMinimumSize = _scale.V( 320, 340 ),
		};
		previewSide.AddChild( viewportContainer );

		_previewViewport = new SubViewport
		{
			Size = new Vector2I( 480, 360 ),
			TransparentBg = false,
			HandleInputLocally = false,
			Disable3D = false,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
			OwnWorld3D = true,
		};
		viewportContainer.AddChild( _previewViewport );

		_previewSceneRoot = new Node3D();
		_previewViewport.AddChild( _previewSceneRoot );

		var env = new WorldEnvironment();
		env.Environment = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Color,
			BackgroundColor = Colors.Black,
			AmbientLightSource = Godot.Environment.AmbientSource.Color,
			AmbientLightColor = new Color( 1f, 1f, 1f ),
			AmbientLightEnergy = 0.85f,
		};
		_previewSceneRoot.AddChild( env );

		_previewCamera = new Camera3D
		{
			Current = true,
			Position = new Vector3( 0, 18, 60 ),
			RotationDegrees = new Vector3( 12f, 0f, 0f ),
			Fov = 35f,
		};
		_previewSceneRoot.AddChild( _previewCamera );

		_previewPivot = new Node3D();
		_previewSceneRoot.AddChild( _previewPivot );

		_emptyPreviewLabel = new Label
		{
			Text = "Choose an attraction to preview it here.",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		_emptyPreviewLabel.AddThemeColorOverride( "font_color", new Color( 0.55f, 0.62f, 0.72f ) );
		previewSide.AddChild( _emptyPreviewLabel );

		var rightSide = new VBoxContainer();
		rightSide.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		rightSide.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
		split.AddChild( rightSide );

		_tabContainer = new TabContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		};
		rightSide.AddChild( _tabContainer );
	}

	private void ToggleAttractDialog()
	{
		_dialog.Visible = !_dialog.Visible;
		if ( _dialog.Visible )
			PopulateAttractTabs();
	}

	private void PopulateAttractTabs()
	{
		foreach ( var child in _tabContainer.GetChildren() )
			child.QueueFree();
		_tabEntries.Clear();

		bool hideUiType4 = _hideUiType4Check.ButtonPressed;
		int tabIndex = 0;
		foreach ( var category in AttractCategories )
		{
			var entries = LoadCategoryEntries( category, hideUiType4 );
			if ( entries.Count == 0 )
				continue;

			int currentTabIndex = tabIndex;
			var itemList = new ItemList
			{
				Name = category.Label,
				SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
				SizeFlagsVertical = Control.SizeFlags.ExpandFill,
				SelectMode = ItemList.SelectModeEnum.Single,
			};
			itemList.ItemSelected += index =>
			{
				if ( _tabEntries.TryGetValue( currentTabIndex, out var list ) && index >= 0 && index < list.Count )
					ShowEntryPreview( list[(int)index] );
			};

			foreach ( var entry in entries )
				itemList.AddItem( string.IsNullOrWhiteSpace( entry.Object.Name ) ? entry.WadName : entry.Object.Name );

			_tabContainer.AddChild( itemList );
			_tabEntries[currentTabIndex] = entries;

			var icon = LoadUiTexture( $"{category.TabTexture}.fsh" );
			if ( icon != null )
				_tabContainer.SetTabIcon( currentTabIndex, icon );
			_tabContainer.SetTabTitle( currentTabIndex, category.Label );
			tabIndex++;
		}

		if ( tabIndex == 0 )
		{
			var empty = new RichTextLabel
			{
				Name = "Empty",
				Text = $"No attractable items found for level '{_loader.CurrentLevel}'.",
				FitContent = true,
			};
			_tabContainer.AddChild( empty );
			_tabContainer.SetTabTitle( 0, "Empty" );
			ClearPreview();
			return;
		}

		_tabContainer.CurrentTab = 0;
		if ( _tabEntries.TryGetValue( 0, out var firstEntries ) && firstEntries.Count > 0 )
			ShowEntryPreview( firstEntries[0] );
	}

	private List<CatalogEntry> LoadCategoryEntries( CategoryDef category, bool hideUiType4 )
	{
		var result = new List<CatalogEntry>();
		var fs = (OpenTPW.BaseFileSystem)OpenTPW.Common.GlobalNamespace.FileSystem;
		var absDir = fs.GetAbsolutePath( _loader.ResolveCategoryDir( category.SubDir ) );
		if ( !System.IO.Directory.Exists( absDir ) )
			return result;

		foreach ( var wadAbs in System.IO.Directory.GetFiles( absDir, "*.wad" ).OrderBy( x => x ) )
		{
			var wadName = System.IO.Path.GetFileNameWithoutExtension( wadAbs );
			var samPath = FindSamPath( category.SubDir, wadName );
			if ( samPath == null )
				continue;

			var obj = SamLoader.LoadObject( samPath, category.SubDir );
			if ( obj == null )
				continue;

			if ( hideUiType4 && obj.WhichUiType == 4 )
				continue;

			result.Add( new CatalogEntry( obj, wadName, category.SubDir ) );
		}

		return result
			.OrderBy( e => string.IsNullOrWhiteSpace( e.Object.Name ) ? e.WadName : e.Object.Name, StringComparer.OrdinalIgnoreCase )
			.ToList();
	}

	private string? FindSamPath( string subDir, string wadName )
	{
		var fs = (OpenTPW.BaseFileSystem)OpenTPW.Common.GlobalNamespace.FileSystem;
		foreach ( var candidate in new[] { wadName, wadName.ToLowerInvariant(), wadName.ToUpperInvariant() } )
		{
			var path = $"{_loader.ResolveCategoryDir( subDir )}/{wadName}/{candidate}.sam";
			if ( fs.FileExists( path ) )
				return path;
		}
		return null;
	}

	private void ShowEntryPreview( CatalogEntry entry )
	{
		_selectedNameLabel.Text = string.IsNullOrWhiteSpace( entry.Object.Name ) ? entry.WadName : entry.Object.Name;
		_selectedMetaLabel.Text = $"{entry.SubDir}  |  WhichUIType {entry.Object.WhichUiType}";

		foreach ( var child in _previewPivot.GetChildren() )
			child.QueueFree();

		var previewNode = _loader.BuildCatalogPreviewNode( entry.SubDir, entry.WadName );
		_previewPivot.AddChild( previewNode );
		_previewPivot.Rotation = Vector3.Zero;
		_currentPreviewNode = previewNode;

		if ( !TryFramePreview( previewNode ) )
			_selectedMetaLabel.Text += "  |  no renderable mesh";

		SyncPreviewAnimationToggle();
		_emptyPreviewLabel.Visible = false;
	}

	private void ClearPreview()
	{
		foreach ( var child in _previewPivot.GetChildren() )
			child.QueueFree();

		_selectedNameLabel.Text = "Select an item";
		_selectedMetaLabel.Text = "";
		_currentPreviewNode = null;
		SyncPreviewAnimationToggle();
		_emptyPreviewLabel.Visible = true;
	}

	private void OnPreviewAnimationToggled( bool pressed )
	{
		if ( _suppressPreviewAnimToggle || _currentPreviewNode == null )
			return;

		_loader.SetAnimationsPlayingUnder( _currentPreviewNode, pressed );
	}

	private void SyncPreviewAnimationToggle()
	{
		_suppressPreviewAnimToggle = true;

		bool hasPreviewNode = _currentPreviewNode != null && GodotObject.IsInstanceValid( _currentPreviewNode );
		bool hasAnimations = hasPreviewNode && _loader.HasAnimationsUnder( _currentPreviewNode! );
		_previewAnimCheck.Disabled = !hasAnimations;
		_previewAnimCheck.ButtonPressed = hasAnimations && _loader.AreAnyAnimationsPlayingUnder( _currentPreviewNode! );

		_suppressPreviewAnimToggle = false;
	}

	private bool TryFramePreview( Node3D previewNode )
	{
		bool found = false;
		var merged = new Aabb();
		foreach ( var mesh in EnumerateMeshInstances( previewNode ) )
		{
			var worldAabb = TransformAabb( mesh.GlobalTransform, mesh.GetAabb() );
			if ( !found )
			{
				merged = worldAabb;
				found = true;
			}
			else
			{
				merged = merged.Merge( worldAabb );
			}
		}

		if ( !found )
		{
			_emptyPreviewLabel.Visible = true;
			return false;
		}

		var center = merged.Position + merged.Size * 0.5f;
		previewNode.Position = -center;

		float radius = Mathf.Max( merged.Size.X, Mathf.Max( merged.Size.Y, merged.Size.Z ) );
		radius = Mathf.Max( radius, 1.0f );
		// Y/Z ratio of 1.3/2.0 gives ~33° elevation — matches TPI isometric view angle
		_previewCamera.Position = new Vector3( 0f, radius * 2.0f, radius * 2.0f );
		_previewCamera.LookAt( Vector3.Zero, Vector3.Up );
		_emptyPreviewLabel.Visible = false;
		return true;
	}

	private static Aabb TransformAabb( Transform3D transform, Aabb localAabb )
	{
		var corners = new Vector3[8];
		Vector3 min = localAabb.Position;
		Vector3 max = localAabb.End;
		corners[0] = transform * new Vector3( min.X, min.Y, min.Z );
		corners[1] = transform * new Vector3( max.X, min.Y, min.Z );
		corners[2] = transform * new Vector3( min.X, max.Y, min.Z );
		corners[3] = transform * new Vector3( max.X, max.Y, min.Z );
		corners[4] = transform * new Vector3( min.X, min.Y, max.Z );
		corners[5] = transform * new Vector3( max.X, min.Y, max.Z );
		corners[6] = transform * new Vector3( min.X, max.Y, max.Z );
		corners[7] = transform * new Vector3( max.X, max.Y, max.Z );

		Vector3 worldMin = corners[0];
		Vector3 worldMax = corners[0];
		for ( int i = 1; i < corners.Length; i++ )
		{
			worldMin = worldMin.Min( corners[i] );
			worldMax = worldMax.Max( corners[i] );
		}

		return new Aabb( worldMin, worldMax - worldMin );
	}

	private static IEnumerable<MeshInstance3D> EnumerateMeshInstances( Node node )
	{
		foreach ( var child in node.GetChildren() )
		{
			if ( child is MeshInstance3D mesh )
				yield return mesh;

			foreach ( var nested in EnumerateMeshInstances( child ) )
				yield return nested;
		}
	}

	private static ImageTexture? LoadUiTexture( string fileName )
	{
		return TpiLoader.LoadTexture( $"ui.wad/textures/{fileName}" );
	}
}
