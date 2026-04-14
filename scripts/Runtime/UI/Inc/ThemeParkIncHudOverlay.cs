using Godot;
using System.Collections.Generic;

public partial class ThemeParkIncHudOverlay : CanvasLayer
{
	private GameUiContext _context = null!;
	private GameUiScale _scale;
	private Control _root = null!;
	private TextureRect _compassDisplay = null!;
	private TextureRect _compassDirectionIndicator = null!;
	private Label _dateLabel = null!;
	private ParkBuildHud _buildHud = null!;
	private ParkCursorController _cursorController = null!;
	private readonly Dictionary<TerrainCursorTool, TextureButton> _toolButtons = new();
	private TerrainCursorTool _selectedTool = TerrainCursorTool.Pointer;

	public void Init( GameUiContext context, ParkBuildHud buildHud, ParkCursorController cursorController )
	{
		_context = context;
		_buildHud = buildHud;
		_cursorController = cursorController;
		_scale = new GameUiScale( context.UiScale );
		Name = "ThemeParkIncHudOverlay";
		Layer = 21;
		ProcessMode = ProcessModeEnum.Always;

		_root = new Control();
		_root.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		_root.MouseFilter = Control.MouseFilterEnum.Pass;
		AddChild( _root );

		BuildToolPalette();
		BuildStatusGroup();
		BuildCompassGroup();
	}

	public override void _Process( double delta )
	{
		if ( _compassDirectionIndicator != null && _context.ParkCamera != null )
			_compassDirectionIndicator.Rotation = -_context.ParkCamera.OrbitYaw;

		// Update the date display with current game time
		if ( _dateLabel != null )
			_dateLabel.Text = _context.Clock.CurrentDateString;
	}

	private void BuildToolPalette()
	{
		var palette = new VBoxContainer();
		palette.AnchorLeft = 0f;
		palette.AnchorRight = 0f;
		palette.AnchorTop = 1f;
		palette.AnchorBottom = 1f;
		palette.OffsetLeft = _scale.F( 20 );
		palette.OffsetRight = _scale.F( 20 + 64 );
		palette.OffsetBottom = -_scale.F( 28 );
		palette.OffsetTop = -_scale.F( 28 + 5 * 64 + 4 * 10 );
		palette.AddThemeConstantOverride( "separation", _scale.I( 4 ) );
		_root.AddChild( palette );

		var group = new ButtonGroup();
		AddToolButton( palette, group, TerrainCursorTool.Pointer, "tb_pointer", "Pointer" );
		AddToolButton( palette, group, TerrainCursorTool.Path, "tb_path", "Path" );
		AddToolButton( palette, group, TerrainCursorTool.Delete, "tb_bombdelete", "Delete" );
		AddToolButton( palette, group, TerrainCursorTool.Camera, "tb_camera", "First person camera" );
		AddToolButton( palette, group, TerrainCursorTool.Postcard, "tb_postcard", "Postcard" );

		SelectTool( TerrainCursorTool.Pointer );
	}

	private void AddToolButton( VBoxContainer palette, ButtonGroup group, TerrainCursorTool tool, string textureStem, string tooltip )
	{
		var button = GameUiTextures.CreateTextureButton( textureStem, _scale.V( 64, 64 ), tooltip, toggle: true );
		button.ButtonGroup = group;
		button.Pressed += () => SelectTool( tool );
		_toolButtons[tool] = button;
		palette.AddChild( button );
	}

	private void SelectTool( TerrainCursorTool tool )
	{
		_selectedTool = tool;
		_cursorController.SetTool( tool );

		foreach ( var (entryTool, button) in _toolButtons )
			button.ButtonPressed = entryTool == tool;
	}

	private void BuildStatusGroup()
	{
		var status = new HBoxContainer();
		status.AnchorLeft = 0f;
		status.AnchorRight = 0f;
		status.AnchorTop = 0f;
		status.AnchorBottom = 0f;
		status.OffsetLeft = _scale.F( 18 );
		status.OffsetRight = _scale.F( 420 );
		status.OffsetTop = _scale.F( 22 );
		status.OffsetBottom = _scale.F( 92 );
		status.AddThemeConstantOverride( "separation", _scale.I( 18 ) );
		_root.AddChild( status );

		var happiness = new TextureRect
		{
			Texture = GameUiTextures.Load( "happyguage" ),
			CustomMinimumSize = _scale.V( 128, 128 ),
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
		};
		status.AddChild( happiness );

		var moneyGroup = new Control
		{
			CustomMinimumSize = _scale.V( 240, 64 ),
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};
		status.AddChild( moneyGroup );

		var money = new Label
		{
			Text = "$ 36187",
			VerticalAlignment = VerticalAlignment.Center,
		};
		money.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		money.AddThemeFontSizeOverride( "font_size", _scale.I( 70 ) );
		money.AddThemeColorOverride( "font_color", Colors.White );
		money.AddThemeColorOverride( "font_shadow_color", new Color( 0, 0, 0, 0.3f ) );
		money.AddThemeConstantOverride( "shadow_offset_x", -2 );
		money.AddThemeConstantOverride( "shadow_offset_y", 2 );
		money.AddThemeConstantOverride( "shadow_outline_size", 10 );
		moneyGroup.AddChild( money );
	}

	private void BuildCompassGroup()
	{
		var group = new Control();
		group.AnchorLeft = 1f;
		group.AnchorRight = 1f;
		group.AnchorTop = 0f;
		group.AnchorBottom = 0f;
		group.OffsetLeft = -_scale.F( 158 );
		group.OffsetRight = -_scale.F( 18 );
		group.OffsetTop = _scale.F( 14 );
		group.OffsetBottom = _scale.F( 230 );
		_root.AddChild( group );

		var compass = new Control();
		compass.SetAnchorsPreset( Control.LayoutPreset.TopWide );
		compass.OffsetLeft = 0f;
		compass.OffsetRight = 0f;
		compass.OffsetTop = 0f;
		compass.OffsetBottom = _scale.F( 132 );
		group.AddChild( compass );

		_compassDisplay = new TextureRect
		{
			Texture = GameUiTextures.Load( "compgiz0" ),
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
		};
		_compassDisplay.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		compass.AddChild( _compassDisplay );

		var indicatorSize = _scale.V( 65, 56 );
		_compassDirectionIndicator = new TextureRect
		{
			Texture = GameUiTextures.Load( "compgizn" ),
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
		};
		_compassDirectionIndicator.AnchorLeft = 0f;
		_compassDirectionIndicator.AnchorRight = 0f;
		_compassDirectionIndicator.AnchorTop = 0f;
		_compassDirectionIndicator.AnchorBottom = 0f;
		_compassDirectionIndicator.OffsetLeft = _scale.F( 60 );
		_compassDirectionIndicator.OffsetTop = _scale.F( 60 );
		_compassDirectionIndicator.OffsetRight = _scale.F( 60 ) + indicatorSize.X;
		_compassDirectionIndicator.OffsetBottom = _scale.F( 60 ) + indicatorSize.Y;
		_compassDirectionIndicator.PivotOffset = indicatorSize * 0.5f;
		compass.AddChild( _compassDirectionIndicator );

		AddCompassRegion( compass, _scale.F( 0 ), _scale.F( 0 ), _scale.V( 58, 58 ), "compgiz1", () => _context.ParkCamera?.RotateLeft90() );
		AddCompassRegion( compass, _scale.F( 74 ), _scale.F( 0 ), _scale.V( 58, 58 ), "compgiz2", () => _context.ParkCamera?.RotateRight90() );
		AddCompassRegion( compass, _scale.F( 0 ), _scale.F( 74 ), _scale.V( 58, 58 ), "compgiz3", () => _context.ParkCamera?.ZoomInStep() );
		AddCompassRegion( compass, _scale.F( 74 ), _scale.F( 74 ), _scale.V( 58, 58 ), "compgiz4", () => _context.ParkCamera?.ZoomOutStep() );

		var date = new Control();
		date.AnchorLeft = 0f;
		date.AnchorRight = 1f;
		date.AnchorTop = 0f;
		date.AnchorBottom = 0f;
		date.OffsetLeft = _scale.F( 16 );
		date.OffsetRight = -_scale.F( 10 );
		date.OffsetTop = _scale.F( 146 );
		date.OffsetBottom = _scale.F( 190 );
		group.AddChild( date );

		var dateBox = new TextureRect
		{
			Texture = GameUiTextures.Load( "datebox" ),
			StretchMode = TextureRect.StretchModeEnum.Scale,
		};
		dateBox.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		date.AddChild( dateBox );

		var dateLabel = new Label
		{
			Text = _context.Clock.CurrentDateString,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Center,
			OffsetLeft = _scale.F( 8 ),
		};
		dateLabel.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		dateLabel.AddThemeFontSizeOverride( "font_size", _scale.I( 12 ) );
		dateLabel.AddThemeColorOverride( "font_color", Colors.White );
		date.AddChild( dateLabel );
		
		// Store reference for updates in _Process
		_dateLabel = dateLabel;
	}

	private void AddCompassRegion( Control parent, float x, float y, Vector2 size, string pressedTextureStem, System.Action action )
	{
		var button = new Button
		{
			Flat = true,
			Text = "",
			FocusMode = Control.FocusModeEnum.None,
			MouseDefaultCursorShape = Control.CursorShape.PointingHand,
		};
		button.AnchorLeft = 0f;
		button.AnchorRight = 0f;
		button.AnchorTop = 0f;
		button.AnchorBottom = 0f;
		button.OffsetLeft = x;
		button.OffsetTop = y;
		button.OffsetRight = x + size.X;
		button.OffsetBottom = y + size.Y;
		button.PivotOffset = size * 0.5f;
		button.Modulate = new Color( 1f, 1f, 1f, 0f );
		button.AddThemeStyleboxOverride( "normal", BuildInvisibleButtonStyle() );
		button.AddThemeStyleboxOverride( "hover", BuildInvisibleButtonStyle() );
		button.AddThemeStyleboxOverride( "pressed", BuildInvisibleButtonStyle() );
		button.AddThemeStyleboxOverride( "focus", BuildInvisibleButtonStyle() );
		button.AddThemeStyleboxOverride( "disabled", BuildInvisibleButtonStyle() );
		button.ButtonDown += () =>
		{
			SetCompassTexture( pressedTextureStem );
			action();
		};
		button.ButtonUp += () => SetCompassTexture( "compgiz0" );
		button.MouseExited += () =>
		{
			if ( !button.ButtonPressed )
				SetCompassTexture( "compgiz0" );
		};
		parent.AddChild( button );
	}

	private void SetCompassTexture( string textureStem )
	{
		_compassDisplay.Texture = GameUiTextures.Load( textureStem );
	}

	private static StyleBoxFlat BuildInvisibleButtonStyle()
	{
		return new StyleBoxFlat
		{
			BgColor = new Color( 1f, 1f, 1f, 0f ),
			DrawCenter = false,
		};
	}

}
