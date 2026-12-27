using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Attract / Build dialog: tabbed object catalog with 3-D preview and stats panel.
/// Registers with UiWindowStack while open so ESC closes it first.
/// </summary>
public sealed partial class IncAttractDialog : Control
{
	private sealed record CategoryDef(string Label, string SubDir, string TabTexture);
	private sealed record CatalogEntry(IGameObject Definition, int Tickets, IGameObject Preview)
	{
		public string Title => Tickets == 0 ? Definition.DisplayName :
			French ? "Attraction mystère" : "Mystery ride";
	}

	private static bool French => GameOptions.Language == GameLanguage.French;
	private IncMd2Button _placeButton = null!;
	private Button _revealButton = null!;
	private int _shownBalance = -1;
	private const float CatalogWidthRatio = 0.62f;
	private const int DialogContentPadding = 20;
	private const int SplitGutter = 20;

	private static readonly CategoryDef[] Categories =
	{
		new("Rides",      "rides",      "tab_arides"),
		new("Showcase",   "sideshow",   "tab_asshows"),
		new("Shops",      "shops",      "tab_ashops"),
		new("Facilities", "facilities", "tab_afacility"),
		new("Features",   "features",   "tab_afeatures"),
	};

	private LevelLoader _loader = null!;
	private GameUiScale _scale;

	private Control _panel = null!;
	private HBoxContainer _catalogTabStrip = null!;
	private TabContainer _tabContainer = null!;
	private Label _selectedNameLabel = null!;
	private Label _titleLabel = null!;
	private Label _description = null!;
	private readonly TextureRect[] _weather = new TextureRect[3];
	private Label _emptyPreviewLabel = null!;
	private SubViewport _previewViewport = null!;
	private ShapeFootprintControl _shapePreview = null!;
	private Node3D _previewPivot = null!;
	private Camera3D _previewCamera = null!;
	private HSplitContainer _split = null!;

	// Stats widgets
	private RatingBarControl _excitementBar = null!;
	private RatingBarControl _reliabilityBar = null!;
	private RatingBarControl _lifespanBar = null!;
	private Label _capacityValueLabel = null!;
	private Label _ownedValueLabel = null!;

	private readonly Dictionary<int, List<CatalogEntry>> _tabEntries = new();
	private readonly Dictionary<string, int> _tabIndexBySubDir = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<int, IncMd2Button> _catalogTabButtons = new();

	private Node3D? _currentPreviewNode;
	private CatalogEntry? _currentSelection;
	private string? _catalogLevel;
	private bool _catalogBuilt;
	private bool _suppressTabChange;
	private bool _suppressSelectionChange;
	private Action _closeAction = null!;

	public event Action<IGameObject>? PlaceRequested;

	/// <summary>Whether the park can pay for the object; a refusal keeps the catalogue open.</summary>
	public Func<IGameObject, bool>? CanPlace { get; set; }

	// ── Nested controls ──────────────────────────────────────────────────────

	private sealed partial class ShapeFootprintControl : Control
	{
		private readonly GameUiScale _scale;
		private IReadOnlyList<PlacementValidator.ShapeCell> _cells = Array.Empty<PlacementValidator.ShapeCell>();
		private int _width;
		private int _height;

		public ShapeFootprintControl(GameUiScale scale)
		{
			_scale = scale;
			MouseFilter = MouseFilterEnum.Ignore;
			Size = _scale.V(64, 64);
			Visible = false;
		}

		public void SetShape(string shape)
		{
			_cells = PlacementValidator.ParseShape(shape);
			(_width, _height) = PlacementValidator.GetShapeSize(shape);
			_width = Mathf.Max(_width, 1);
			_height = Mathf.Max(_height, 1);
			Visible = _cells.Count > 0;
			QueueRedraw();
		}

		public override void _Draw()
		{
			var size = Size;
			DrawRect(new Rect2(Vector2.Zero, size), UiTheme.Color( "catalogue/rect2" ));

			float padding = _scale.I(6);
			float available = Mathf.Min(size.X, size.Y) - padding * 2f;
			if (available <= 0f || _cells.Count == 0)
				return;

			float tileSize = Mathf.Floor(available / Mathf.Max(_width, _height));
			if (tileSize <= 0f)
				return;

			float totalWidth = tileSize * _width;
			float totalHeight = tileSize * _height;
			var origin = new Vector2((size.X - totalWidth) * 0.5f, (size.Y - totalHeight) * 0.5f);

			for (int y = 0; y < _height; y++)
			{
				for (int x = 0; x < _width; x++)
				{
					var rect = new Rect2(
						origin + new Vector2(x * tileSize, y * tileSize),
						new Vector2(tileSize, tileSize));
					DrawRect(rect, UiTheme.Color( "catalogue/draw_rect" ));
				}
			}

			foreach (var cell in _cells)
			{
				Color fillColor = cell.Type switch
				{
					'2' => UiTheme.Color( "catalogue/color" ),
					'N' => UiTheme.Color( "catalogue/color_2" ),
					'<' => UiTheme.Color( "catalogue/color_3" ),
					'>' => UiTheme.Color( "catalogue/color_3" ),
					'S' => UiTheme.Color( "catalogue/color_3" ),
					_   => UiTheme.Color( "catalogue/color_3" ),
				};

				var rectPos = origin + new Vector2(cell.Dx * tileSize, cell.Dy * tileSize);
				DrawRect(new Rect2(rectPos, new Vector2(tileSize, tileSize)), fillColor);
			}

			DrawRect(
				new Rect2(origin, new Vector2(totalWidth, totalHeight)),
				UiTheme.Color( "catalogue/color_4" ),
				false,
				2f);
		}
	}

	/// <summary>Red→yellow→green gradient fill bar.</summary>
	private sealed partial class RatingBarControl : Control
	{
		private float _value;

		public RatingBarControl(GameUiScale scale)
		{
			MouseFilter = MouseFilterEnum.Ignore;
			CustomMinimumSize = new Vector2(scale.F(110), scale.F(10));
			SizeFlagsHorizontal = SizeFlags.ExpandFill;
		}

		public void SetValue(float value)
		{
			_value = Mathf.Clamp(value, 0f, 1f);
			QueueRedraw();
		}

		public override void _Draw() => IncWindowSkin.DrawGauge(this, new Rect2(Vector2.Zero, Size), _value);
	}

	// ── Lifecycle ─────────────────────────────────────────────────────────────

	public void Init(LevelLoader loader, GameUiScale scale)
	{
		_loader = loader;
		_scale = scale;
		_closeAction = CloseDialog;
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		Build();
		PopulateTabs();
	}

	public override void _Process(double delta)
	{
		if (_panel.Visible && _shownBalance != LobbyProgress.GoldenTickets)
			UpdateTicketButton();
		if (_panel.Visible && GameOptions.AnimateMenus && _currentPreviewNode != null && GodotObject.IsInstanceValid(_currentPreviewNode))
			_previewPivot.RotateY((float)delta * 0.65f);
	}

	internal bool PadActive => _panel.IsVisibleInTree();
	internal bool Mystery => _currentSelection is { Tickets: > 0 };

	internal void PadChoose()
	{
		if ( !Mystery ) OnPlacePressed();
		else if ( _revealButton.Visible && !_revealButton.Disabled ) RevealRide();
	}

	internal void PadMove( int step )
	{
		if ( GetTreeForTab( _tabContainer.CurrentTab ) is not {} tree || tree.GetRoot() is not {} root ) return;
		int count = root.GetChildCount();
		if ( count == 0 ) return;
		int index = tree.GetSelected()?.GetIndex() ?? -1;
		var item = root.GetChild( Mathf.Clamp( index + step, 0, count - 1 ) );
		tree.SetSelected( item, 0 );
		tree.ScrollToItem( item );
	}

	public void Open(string? initialSubDir = null)
	{
		if (!_panel.Visible)
			UiWindowStack.Push(_closeAction);

		EnsureCatalogReady(initialSubDir);
		UpdateTicketButton();
		_panel.Visible = true;
		SyncPreviewViewportUpdateMode();
	}

	public void CloseDialog()
	{
		UiWindowStack.Remove(_closeAction);
		_panel.Visible = false;
		SyncPreviewViewportUpdateMode();
	}

	public override void _Notification(int what)
	{
		if (what == NotificationResized)
		{
			ApplyPanelPadding();
			CallDeferred(nameof(ApplySplitLayout));
			CallDeferred(nameof(SyncPreviewViewportUpdateMode));
		}
	}

	private void SyncPreviewViewportUpdateMode()
	{
		if (_previewViewport == null || !GodotObject.IsInstanceValid(_previewViewport))
			return;

		_previewViewport.RenderTargetUpdateMode =
			_panel.Visible && GameOptions.AnimateMenus
				? SubViewport.UpdateMode.Always
				: SubViewport.UpdateMode.Once;
	}
}
