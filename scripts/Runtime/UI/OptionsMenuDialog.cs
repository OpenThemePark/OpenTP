using Godot;
using System;
using System.Collections.Generic;

public partial class OptionsMenuDialog : Control
{
	private Control _overlay = null!;
	private PanelContainer _panel = null!;
	private TabContainer _tabs = null!;
	private Label _footerLabel = null!;
	private Action _closeAction = null!;
	private Node? _applyRoot;

	private CheckBox _fullscreenCheck = null!;
	private CheckBox _vsyncCheck = null!;
	private HSlider _graphicsQualitySlider = null!;
	private Label _graphicsQualityValue = null!;

	private HSlider _masterVolumeSlider = null!;
	private Label _masterVolumeValue = null!;
	private HSlider _musicVolumeSlider = null!;
	private Label _musicVolumeValue = null!;
	private HSlider _uiVolumeSlider = null!;
	private Label _uiVolumeValue = null!;
	private HSlider _effectsVolumeSlider = null!;
	private Label _effectsVolumeValue = null!;

	private CheckBox _advisorCheck = null!;
	private CheckBox _tooltipsCheck = null!;
	private CheckBox _confirmationsCheck = null!;
	private CheckBox _animateMenusCheck = null!;
	private CheckBox _tipOfDayCheck = null!;
	private HSlider _gameSpeedSlider = null!;
	private Label _gameSpeedValue = null!;
	private OptionButton _rotationModeOption = null!;
	private OptionButton _scrollingModeOption = null!;

	private readonly Dictionary<GameLanguage, Button> _languageButtons = new();

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		MouseFilter = MouseFilterEnum.Stop;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Visible = false;
		_closeAction = CloseDialog;
		Build();
	}

	public void Init( Node applyRoot )
	{
		_applyRoot = applyRoot;
		GameOptions.EnsureLoaded();
	}

	public void Open()
	{
		if ( Visible )
			return;

		if ( _applyRoot == null )
			_applyRoot = GetTree().Root;

		GameOptions.EnsureLoaded();
		PullValuesFromOptions();
		UpdateLanguageButtons();
		Visible = true;
		UiWindowStack.Push( _closeAction );
	}

	public void CloseDialog()
	{
		Visible = false;
		UiWindowStack.Remove( _closeAction );
	}

	private void Build()
	{
		_overlay = new ColorRect
		{
			Color = new Color( 0f, 0f, 0f, 0.60f ),
		};
		_overlay.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		AddChild( _overlay );

		var center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		AddChild( center );

		_panel = new PanelContainer
		{
			CustomMinimumSize = new Vector2( 980, 680 ),
			SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		center.AddChild( _panel );

		var panelStyle = new StyleBoxFlat
		{
			BgColor = new Color( "#16232d" ),
			BorderColor = new Color( "#84c4c1" ),
			BorderWidthLeft = 2,
			BorderWidthTop = 2,
			BorderWidthRight = 2,
			BorderWidthBottom = 2,
			CornerRadiusTopLeft = 10,
			CornerRadiusTopRight = 10,
			CornerRadiusBottomLeft = 10,
			CornerRadiusBottomRight = 10,
			ContentMarginLeft = 20,
			ContentMarginTop = 18,
			ContentMarginRight = 20,
			ContentMarginBottom = 16,
		};
		_panel.AddThemeStyleboxOverride( "panel", panelStyle );

		var root = new VBoxContainer();
		root.AddThemeConstantOverride( "separation", 14 );
		_panel.AddChild( root );

		var header = new HBoxContainer();
		root.AddChild( header );

		var titleBox = new VBoxContainer();
		titleBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		header.AddChild( titleBox );

		var title = new Label
		{
			Text = "Options",
		};
		title.AddThemeFontSizeOverride( "font_size", 32 );
		title.AddThemeColorOverride( "font_color", new Color( "#f5f0d0" ) );
		titleBox.AddChild( title );

		var subtitle = new Label
		{
			Text = "Shared settings for Theme Park World and Theme Park Inc.",
		};
		subtitle.AddThemeFontSizeOverride( "font_size", 15 );
		subtitle.AddThemeColorOverride( "font_color", new Color( "#a8c8c6" ) );
		titleBox.AddChild( subtitle );

		var closeButton = new Button
		{
			Text = "Close",
			CustomMinimumSize = new Vector2( 110, 42 ),
		};
		closeButton.Pressed += () =>
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
			CloseDialog();
		};
		header.AddChild( closeButton );

		_tabs = new TabContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		root.AddChild( _tabs );

		_tabs.AddChild( BuildGraphicsTab() );
		_tabs.AddChild( BuildSoundTab() );
		_tabs.AddChild( BuildGameTab() );
		_tabs.AddChild( BuildLanguageTab() );
		_tabs.AddChild( BuildKeyboardTab() );

		var footer = new HBoxContainer();
		root.AddChild( footer );

		_footerLabel = new Label
		{
			Text = "Language selection is stored now; runtime translation hooks can be expanded later.",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		};
		_footerLabel.AddThemeColorOverride( "font_color", new Color( "#9eb9b7" ) );
		footer.AddChild( _footerLabel );

		var applyButton = new Button
		{
			Text = "Apply",
			CustomMinimumSize = new Vector2( 120, 42 ),
		};
		applyButton.Pressed += OnApplyPressed;
		footer.AddChild( applyButton );
	}

	private Control BuildGraphicsTab()
	{
		var tab = CreateTabRoot( "Graphics" );
		var content = GetTabContent( tab );

		content.AddChild( CreateSectionTitle( "Display" ) );
		_fullscreenCheck = CreateCheckBoxRow( content, "Fullscreen" );
		_vsyncCheck = CreateCheckBoxRow( content, "VSync" );
		( _graphicsQualitySlider, _graphicsQualityValue ) = AddSliderRow( content, "Graphics quality", 50, 150, 5, "%" );

		content.AddChild( CreateHint( "These controls are generic and shared between both games." ) );
		return tab;
	}

	private Control BuildSoundTab()
	{
		var tab = CreateTabRoot( "Sound" );
		var content = GetTabContent( tab );

		content.AddChild( CreateSectionTitle( "Mixer" ) );
		( _masterVolumeSlider, _masterVolumeValue ) = AddSliderRow( content, "Master volume", 0, 100, 1, "%" );
		( _musicVolumeSlider, _musicVolumeValue ) = AddSliderRow( content, "Music volume", 0, 100, 1, "%" );
		( _uiVolumeSlider, _uiVolumeValue ) = AddSliderRow( content, "UI volume", 0, 100, 1, "%" );
		( _effectsVolumeSlider, _effectsVolumeValue ) = AddSliderRow( content, "Effects volume", 0, 100, 1, "%" );

		content.AddChild( CreateHint( "Master, music, and UI volume are applied immediately when you press Apply." ) );
		return tab;
	}

	private Control BuildGameTab()
	{
		var tab = CreateTabRoot( "Game" );
		var content = GetTabContent( tab );

		content.AddChild( CreateSectionTitle( "General" ) );
		_advisorCheck = CreateCheckBoxRow( content, "Enable / Disable Advisor" );
		_tooltipsCheck = CreateCheckBoxRow( content, "Tooltips" );
		_confirmationsCheck = CreateCheckBoxRow( content, "Confirmations" );
		_animateMenusCheck = CreateCheckBoxRow( content, "Animate menus" );
		_tipOfDayCheck = CreateCheckBoxRow( content, "Show Tip of the Day" );

		content.AddChild( CreateSectionTitle( "Game speed" ) );
		( _gameSpeedSlider, _gameSpeedValue ) = AddSliderRow( content, "GameSpeed", 20, 200, 5, "%" );

		content.AddChild( CreateSectionTitle( "Camera" ) );
		_rotationModeOption = AddOptionRow( content, "Rotation mode", "Smooth", "90 degree steps" );
		_scrollingModeOption = AddOptionRow( content, "Scrolling mode", "Right mouse button", "Border scrolls", "Both" );

		content.AddChild( CreateHint( "Rotation and scrolling settings are applied directly to the park camera." ) );
		return tab;
	}

	private Control BuildLanguageTab()
	{
		var tab = CreateTabRoot( "Language" );
		var content = GetTabContent( tab );

		content.AddChild( CreateSectionTitle( "Language" ) );

		var wrap = new HFlowContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		wrap.AddThemeConstantOverride( "h_separation", 10 );
		wrap.AddThemeConstantOverride( "v_separation", 10 );
		content.AddChild( wrap );

		foreach ( var language in new[] { GameLanguage.English, GameLanguage.French, GameLanguage.Dutch, GameLanguage.German, GameLanguage.Swedish } )
		{
			var button = new Button
			{
				Text = language.ToString(),
				CustomMinimumSize = new Vector2( 160, 48 ),
				ToggleMode = true,
			};
			button.Pressed += () =>
			{
				GameOptions.Language = language;
				UpdateLanguageButtons();
				UiSoundPlayer.Play( UiSoundPlayer.UiSound.Select );
			};
			wrap.AddChild( button );
			_languageButtons[language] = button;
		}

		content.AddChild( CreateHint( "English, French, Dutch, German, and Swedish are available to pick from here." ) );
		return tab;
	}

	private Control BuildKeyboardTab()
	{
		var tab = CreateTabRoot( "Keyboard" );
		var content = GetTabContent( tab );

		content.AddChild( CreateSectionTitle( "Current bindings" ) );
		foreach ( var binding in GameOptions.KeyboardBindings )
		{
			var row = new HBoxContainer();
			content.AddChild( row );

			var label = new Label
			{
				Text = binding.Key,
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
			};
			row.AddChild( label );

			var value = new Button
			{
				Text = binding.Value,
				Disabled = true,
				CustomMinimumSize = new Vector2( 180, 34 ),
			};
			row.AddChild( value );
		}

		content.AddChild( CreateHint( "This first pass keeps the keyboard tab readable and visible in the pause menu. Rebinding can plug into this layout next." ) );
		return tab;
	}

	private VBoxContainer CreateTabRoot( string title )
	{
		var tab = new VBoxContainer
		{
			Name = title,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};

		var scroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		tab.AddChild( scroll );

		var content = new VBoxContainer();
		content.AddThemeConstantOverride( "separation", 10 );
		content.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		scroll.AddChild( content );
		return tab;
	}

	private static VBoxContainer GetTabContent( Control tab )
	{
		return (VBoxContainer)((ScrollContainer)tab.GetChild( 0 )).GetChild( 0 );
	}

	private static Label CreateSectionTitle( string text )
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride( "font_size", 22 );
		label.AddThemeColorOverride( "font_color", new Color( "#f0e8bd" ) );
		return label;
	}

	private static Label CreateHint( string text )
	{
		var label = new Label
		{
			Text = text,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		};
		label.AddThemeColorOverride( "font_color", new Color( "#8fb0af" ) );
		return label;
	}

	private static CheckBox CreateCheckBoxRow( VBoxContainer parent, string labelText )
	{
		var checkbox = new CheckBox { Text = labelText };
		parent.AddChild( checkbox );
		return checkbox;
	}

	private static (HSlider slider, Label valueLabel) AddSliderRow( VBoxContainer parent, string labelText, double min, double max, double step, string suffix )
	{
		var row = new HBoxContainer();
		parent.AddChild( row );

		var label = new Label
		{
			Text = labelText,
			CustomMinimumSize = new Vector2( 220, 0 ),
		};
		row.AddChild( label );

		var slider = new HSlider
		{
			MinValue = min,
			MaxValue = max,
			Step = step,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		row.AddChild( slider );

		var value = new Label
		{
			CustomMinimumSize = new Vector2( 70, 0 ),
			HorizontalAlignment = HorizontalAlignment.Right,
		};
		row.AddChild( value );

		void Refresh()
		{
			value.Text = $"{slider.Value:0}{suffix}";
		}

		slider.ValueChanged += _ => Refresh();
		Refresh();
		return (slider, value);
	}

	private static OptionButton AddOptionRow( VBoxContainer parent, string labelText, params string[] options )
	{
		var row = new HBoxContainer();
		parent.AddChild( row );

		var label = new Label
		{
			Text = labelText,
			CustomMinimumSize = new Vector2( 220, 0 ),
		};
		row.AddChild( label );

		var option = new OptionButton
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		foreach ( var entry in options )
			option.AddItem( entry );
		row.AddChild( option );
		return option;
	}

	private void PullValuesFromOptions()
	{
		_fullscreenCheck.ButtonPressed = GameOptions.Fullscreen;
		_vsyncCheck.ButtonPressed = GameOptions.VSync;
		_graphicsQualitySlider.Value = GameOptions.GraphicsQualityPercent;

		_masterVolumeSlider.Value = GameOptions.MasterVolumePercent;
		_musicVolumeSlider.Value = GameOptions.MusicVolumePercent;
		_uiVolumeSlider.Value = GameOptions.UiVolumePercent;
		_effectsVolumeSlider.Value = GameOptions.EffectsVolumePercent;

		_advisorCheck.ButtonPressed = GameOptions.EnableAdvisor;
		_tooltipsCheck.ButtonPressed = GameOptions.Tooltips;
		_confirmationsCheck.ButtonPressed = GameOptions.Confirmations;
		_animateMenusCheck.ButtonPressed = GameOptions.AnimateMenus;
		_tipOfDayCheck.ButtonPressed = GameOptions.ShowTipOfTheDay;
		_gameSpeedSlider.Value = GameOptions.GameSpeedPercent;
		_rotationModeOption.Selected = GameOptions.RotationMode == CameraRotationMode.Smooth ? 0 : 1;
		_scrollingModeOption.Selected = GameOptions.ScrollingMode switch
		{
			CameraScrollingMode.RightMouseButton => 0,
			CameraScrollingMode.BorderScrolls => 1,
			_ => 2,
		};
	}

	private void UpdateLanguageButtons()
	{
		foreach ( var entry in _languageButtons )
			entry.Value.ButtonPressed = entry.Key == GameOptions.Language;
	}

	private void OnApplyPressed()
	{
		GameOptions.Fullscreen = _fullscreenCheck.ButtonPressed;
		GameOptions.VSync = _vsyncCheck.ButtonPressed;
		GameOptions.GraphicsQualityPercent = (int)_graphicsQualitySlider.Value;

		GameOptions.MasterVolumePercent = (int)_masterVolumeSlider.Value;
		GameOptions.MusicVolumePercent = (int)_musicVolumeSlider.Value;
		GameOptions.UiVolumePercent = (int)_uiVolumeSlider.Value;
		GameOptions.EffectsVolumePercent = (int)_effectsVolumeSlider.Value;

		GameOptions.EnableAdvisor = _advisorCheck.ButtonPressed;
		GameOptions.Tooltips = _tooltipsCheck.ButtonPressed;
		GameOptions.Confirmations = _confirmationsCheck.ButtonPressed;
		GameOptions.AnimateMenus = _animateMenusCheck.ButtonPressed;
		GameOptions.ShowTipOfTheDay = _tipOfDayCheck.ButtonPressed;
		GameOptions.GameSpeedPercent = (int)_gameSpeedSlider.Value;
		GameOptions.RotationMode = _rotationModeOption.Selected == 0 ? CameraRotationMode.Smooth : CameraRotationMode.Step90Degrees;
		GameOptions.ScrollingMode = _scrollingModeOption.Selected switch
		{
			0 => CameraScrollingMode.RightMouseButton,
			1 => CameraScrollingMode.BorderScrolls,
			_ => CameraScrollingMode.Both,
		};

		GameOptions.SaveAndApply( _applyRoot ?? GetTree().Root );
		UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		_footerLabel.Text = "Options applied.";
	}
}
