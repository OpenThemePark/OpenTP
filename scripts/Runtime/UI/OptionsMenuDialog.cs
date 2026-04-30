using Godot;
using System;
using System.Collections.Generic;

public partial class OptionsMenuDialog : Control
{
	private const string DialogContentColorHex = "#dfdfdf";
	private const string HeaderBackgroundColorHex = "#4f697a";
	private const string HeaderTextColorHex = "#f3f5f7";
	private const string DialogTitleColorHex = "#010101";
	private const string HintTextColorHex = "#88a7a4";
	private const string FooterBackgroundColorHex = "#d9d9d9";
	private const string FooterShadowColorHex = "#c2c2c2";
	private const string TabHoverColorHex = "#d7d7d7";
	private const string TabInactiveColorHex = "#cdcdcd";
	private const string TabDisabledColorHex = "#bbbbbb";
	private const string ToggleCheckedColorHex = "#b8d8cb";
	private const string PrimaryButtonColorHex = "#1bb07a";
	private const string PrimaryButtonHoverColorHex = "#22bf87";
	private const string PrimaryButtonPressedColorHex = "#169867";
	private const string NeutralButtonColorHex = "#f4f4f4";
	private const string NeutralButtonHoverColorHex = "#ececec";
	private const string NeutralButtonPressedColorHex = "#dddddd";
	private const string ActiveTabTextColorHex = "#202020";
	private const string InactiveTabTextColorHex = "#404040";
	private const string DisabledTabTextColorHex = "#666666";

	private const int DialogTitleFontSize = 32;
	private const int SectionHeaderFontSize = 22;
	private const int OptionTextFontSize = 18;
	private const int HintFontSize = 15;
	private const int BoldOutlineSize = 1;

	private Control _overlay = null!;
	private PanelContainer _panel = null!;
	private TabContainer _tabs = null!;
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
			Color = new Color( 0f, 0f, 0f, 0.10f ),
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
			Theme = CreateOptionsTheme(),
		};
		center.AddChild( _panel );

		var panelStyle = new StyleBoxFlat
		{
			BgColor = new Color( DialogContentColorHex ),
			CornerRadiusTopLeft = 12,
			CornerRadiusTopRight = 12,
			CornerRadiusBottomLeft = 12,
			CornerRadiusBottomRight = 12,
			ContentMarginLeft = 0,
			ContentMarginRight = 0,
			ContentMarginTop = 0,
			ContentMarginBottom = 0,
			ShadowColor = new Color( 0f, 0f, 0f, 0.12f ),
			ShadowSize = 10,
		};
		_panel.AddThemeStyleboxOverride( "panel", panelStyle );

		var root = new VBoxContainer();
		root.AddThemeConstantOverride( "separation", 0 );
		_panel.AddChild( root );

		var headerPanel = new PanelContainer();
		headerPanel.AddThemeStyleboxOverride( "panel", new StyleBoxFlat
		{
			BgColor = new Color( HeaderBackgroundColorHex ),
			CornerRadiusTopLeft = 8,
			CornerRadiusTopRight = 8,
			CornerRadiusBottomLeft = 4,
			CornerRadiusBottomRight = 4,
			ContentMarginLeft = 24,
			ContentMarginRight = 20,
			ContentMarginTop = 14,
			ContentMarginBottom = 14,
		} );
		root.AddChild( headerPanel );

		var header = new HBoxContainer();
		headerPanel.AddChild( header );

		var titleBox = new CenterContainer();
		titleBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		header.AddChild( titleBox );

		var title = new Label
		{
			Text = "OPTIONS",
			VerticalAlignment = VerticalAlignment.Center,
		};
		title.AddThemeFontSizeOverride( "font_size", 22 );
		title.AddThemeColorOverride( "font_color", new Color( "#ffffff" ) );
		titleBox.AddChild( title );

		var closeButton = new Button
		{
			Text = "×",
			CustomMinimumSize = new Vector2( 36, 36 ),
		};
		closeButton.AddThemeFontSizeOverride( "font_size", 24 );
		closeButton.AddThemeColorOverride( "font_color", new Color( ActiveTabTextColorHex ) );
		closeButton.AddThemeColorOverride( "font_hover_color", new Color( ActiveTabTextColorHex ) );
		closeButton.AddThemeColorOverride( "font_pressed_color", new Color( ActiveTabTextColorHex ) );
		closeButton.AddThemeStyleboxOverride( "normal", CreateCloseButtonStyle( "#ffffff" ) );
		closeButton.AddThemeStyleboxOverride( "hover", CreateCloseButtonStyle( "#f1f1f1" ) );
		closeButton.AddThemeStyleboxOverride( "pressed", CreateCloseButtonStyle( "#e4e4e4" ) );
		closeButton.AddThemeStyleboxOverride( "focus", CreateCloseButtonStyle( "#f1f1f1" ) );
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
		ApplyTabTheme( _tabs );
		_tabs.TabChanged += _ => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Select );
		root.AddChild( _tabs );

		_tabs.AddChild( BuildGraphicsTab() );
		_tabs.AddChild( BuildSoundTab() );
		_tabs.AddChild( BuildCameraTab() );
		_tabs.AddChild( BuildGameTab() );
		_tabs.AddChild( BuildLanguageTab() );
		_tabs.AddChild( BuildKeyboardTab() );

		var footerPanel = new PanelContainer();
		footerPanel.AddThemeStyleboxOverride( "panel", new StyleBoxFlat
		{
			BgColor = new Color( FooterBackgroundColorHex ),
			ContentMarginLeft = 16,
			ContentMarginRight = 16,
			ContentMarginTop = 14,
			ContentMarginBottom = 14,
			BorderWidthTop = 1,
			BorderColor = new Color( FooterShadowColorHex ),
			ShadowColor = new Color( 0f, 0f, 0f, 0.10f ),
			ShadowSize = 5,
			CornerRadiusBottomLeft = 8,
			CornerRadiusBottomRight = 8,
		} );
		root.AddChild( footerPanel );

		var footer = new HBoxContainer();
		footer.Alignment = BoxContainer.AlignmentMode.End;
		footer.AddThemeConstantOverride( "separation", 16 );
		footerPanel.AddChild( footer );

		var cancelButton = new Button
		{
			Text = "Cancel",
			CustomMinimumSize = new Vector2( 150, 54 ),
		};
		ApplyFooterButtonTheme( cancelButton, NeutralButtonColorHex, NeutralButtonHoverColorHex, NeutralButtonPressedColorHex, "#cfcfcf", "#5b5b5b" );
		cancelButton.Pressed += () =>
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
			CloseDialog();
		};
		footer.AddChild( cancelButton );

		var applyButton = new Button
		{
			Text = "Apply",
			CustomMinimumSize = new Vector2( 150, 54 ),
		};
		ApplyFooterButtonTheme( applyButton, NeutralButtonColorHex, NeutralButtonHoverColorHex, NeutralButtonPressedColorHex, "#cfcfcf", "#5b5b5b" );
		applyButton.Pressed += OnApplyPressed;
		footer.AddChild( applyButton );

		var okButton = new Button
		{
			Text = "OK",
			CustomMinimumSize = new Vector2( 170, 54 ),
		};
		ApplyFooterButtonTheme( okButton, PrimaryButtonColorHex, PrimaryButtonHoverColorHex, PrimaryButtonPressedColorHex, "#15915f", "#ffffff" );
		okButton.Pressed += () =>
		{
			OnApplyPressed();
			CloseDialog();
		};
		footer.AddChild( okButton );
	}

	private static void ApplyFooterButtonTheme(
		Button button,
		string normalColor,
		string hoverColor,
		string pressedColor,
		string disabledColor,
		string fontColor )
	{
		button.AddThemeStyleboxOverride( "normal", CreateFooterButtonStyle( normalColor ) );
		button.AddThemeStyleboxOverride( "hover", CreateFooterButtonStyle( hoverColor ) );
		button.AddThemeStyleboxOverride( "pressed", CreateFooterButtonStyle( pressedColor ) );
		button.AddThemeStyleboxOverride( "disabled", CreateFooterButtonStyle( disabledColor ) );
		button.AddThemeStyleboxOverride( "focus", CreateFooterButtonStyle( hoverColor ) );
		button.AddThemeConstantOverride( "outline_size", BoldOutlineSize );
		button.AddThemeColorOverride( "font_color", new Color( fontColor ) );
		button.AddThemeColorOverride( "font_hover_color", new Color( fontColor ) );
		button.AddThemeColorOverride( "font_pressed_color", new Color( fontColor ) );
		button.AddThemeColorOverride( "font_focus_color", new Color( fontColor ) );
		button.AddThemeColorOverride( "font_outline_color", new Color( fontColor ) );
	}

	private static Theme CreateOptionsTheme()
	{
		var theme = new Theme();
		var activeText = new Color( ActiveTabTextColorHex );
		var inactiveText = new Color( InactiveTabTextColorHex );
		var disabledText = new Color( DisabledTabTextColorHex );

		theme.SetColor( "font_color", "Label", activeText );
		theme.SetColor( "font_color", "Button", activeText );
		theme.SetColor( "font_hover_color", "Button", activeText );
		theme.SetColor( "font_pressed_color", "Button", activeText );
		theme.SetColor( "font_focus_color", "Button", activeText );
		theme.SetColor( "font_disabled_color", "Button", activeText );
		theme.SetColor( "font_outline_color", "Button", activeText );
		theme.SetColor( "font_color", "CheckBox", activeText );
		theme.SetColor( "font_hover_color", "CheckBox", activeText );
		theme.SetColor( "font_pressed_color", "CheckBox", activeText );
		theme.SetColor( "font_focus_color", "CheckBox", activeText );
		theme.SetColor( "font_disabled_color", "CheckBox", disabledText );
		theme.SetColor( "font_outline_color", "CheckBox", activeText );
		theme.SetColor( "font_color", "OptionButton", activeText );
		theme.SetColor( "font_hover_color", "OptionButton", activeText );
		theme.SetColor( "font_pressed_color", "OptionButton", activeText );
		theme.SetColor( "font_focus_color", "OptionButton", activeText );
		theme.SetColor( "font_disabled_color", "OptionButton", disabledText );
		theme.SetColor( "font_outline_color", "OptionButton", activeText );
		theme.SetColor( "font_unselected_color", "TabContainer", inactiveText );
		theme.SetColor( "font_selected_color", "TabContainer", activeText );
		theme.SetColor( "font_hovered_color", "TabContainer", activeText );
		theme.SetColor( "font_disabled_color", "TabContainer", disabledText );
		theme.SetColor( "font_outline_color", "TabContainer", activeText );

		return theme;
	}

	private static StyleBoxFlat CreateFooterButtonStyle( string colorHex )
	{
		return new StyleBoxFlat
		{
			BgColor = new Color( colorHex ),
			CornerRadiusTopLeft = 27,
			CornerRadiusTopRight = 27,
			CornerRadiusBottomLeft = 27,
			CornerRadiusBottomRight = 27,
			ContentMarginLeft = 24,
			ContentMarginRight = 24,
			ContentMarginTop = 10,
			ContentMarginBottom = 10,
			ShadowColor = new Color( 0f, 0f, 0f, 0.06f ),
			ShadowSize = 2,
		};
	}

	private static StyleBoxFlat CreateCloseButtonStyle( string colorHex )
	{
		return new StyleBoxFlat
		{
			BgColor = new Color( colorHex ),
			CornerRadiusTopLeft = 10,
			CornerRadiusTopRight = 10,
			CornerRadiusBottomLeft = 10,
			CornerRadiusBottomRight = 10,
			ContentMarginLeft = 0,
			ContentMarginRight = 0,
			ContentMarginTop = 0,
			ContentMarginBottom = 0,
		};
	}

	private static void ApplyTabTheme( TabContainer tabs )
	{
		tabs.AddThemeStyleboxOverride( "panel", CreateTabPanelStyle( DialogContentColorHex ) );
		tabs.AddThemeStyleboxOverride( "tab_selected", CreateTabHeaderStyle( ToggleCheckedColorHex ) );
		tabs.AddThemeStyleboxOverride( "tab_hovered", CreateTabHeaderStyle( TabHoverColorHex ) );
		tabs.AddThemeStyleboxOverride( "tab_unselected", CreateTabHeaderStyle( TabInactiveColorHex ) );
		tabs.AddThemeStyleboxOverride( "tab_disabled", CreateTabHeaderStyle( TabDisabledColorHex ) );
		tabs.AddThemeColorOverride( "font_selected_color", new Color( ActiveTabTextColorHex ) );
		tabs.AddThemeColorOverride( "font_hovered_color", new Color( ActiveTabTextColorHex ) );
		tabs.AddThemeColorOverride( "font_unselected_color", new Color( InactiveTabTextColorHex ) );
		tabs.AddThemeColorOverride( "font_disabled_color", new Color( DisabledTabTextColorHex ) );
		tabs.AddThemeColorOverride( "font_outline_color", new Color( ActiveTabTextColorHex ) );
		tabs.AddThemeConstantOverride( "outline_size", BoldOutlineSize );
		tabs.AddThemeFontSizeOverride( "font_size", 17 );
	}

	private static StyleBoxFlat CreateTabPanelStyle( string colorHex )
	{
		return new StyleBoxFlat
		{
			BgColor = new Color( colorHex ),
			CornerRadiusTopLeft = 8,
			CornerRadiusTopRight = 8,
			CornerRadiusBottomLeft = 8,
			CornerRadiusBottomRight = 8,
			ContentMarginLeft = 0,
			ContentMarginRight = 0,
			ContentMarginTop = 0,
			ContentMarginBottom = 0,
		};
	}

	private static StyleBoxFlat CreateTabHeaderStyle( string colorHex )
	{
		return new StyleBoxFlat
		{
			BgColor = new Color( colorHex ),
			CornerRadiusTopLeft = 6,
			CornerRadiusTopRight = 6,
			CornerRadiusBottomLeft = 0,
			CornerRadiusBottomRight = 0,
			ContentMarginLeft = 12,
			ContentMarginRight = 12,
			ContentMarginTop = 8,
			ContentMarginBottom = 8,
		};
	}

	private Control BuildGraphicsTab()
	{
		var tab = CreateTabRoot( "Graphics" );
		var content = GetTabContent( tab );

		content.AddChild( CreateSectionTitle( "Display" ) );
		_fullscreenCheck = CreateCheckBoxRow( content, "Fullscreen" );
		_vsyncCheck = CreateCheckBoxRow( content, "VSync" );
		( _graphicsQualitySlider, _graphicsQualityValue ) = AddSliderRow( content, "Graphics quality", 50, 150, 5, "%" );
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
		return tab;
	}

	private Control BuildCameraTab()
	{
		var tab = CreateTabRoot( "Camera" );
		var content = GetTabContent( tab );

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
			ApplyToggleButtonTheme( button );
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
			label.AddThemeFontSizeOverride( "font_size", OptionTextFontSize );
			row.AddChild( label );

			var value = new Button
			{
				Text = binding.Value,
				Disabled = true,
				CustomMinimumSize = new Vector2( 180, 34 ),
			};
			value.AddThemeFontSizeOverride( "font_size", OptionTextFontSize );
			value.AddThemeColorOverride( "font_color", new Color( ActiveTabTextColorHex ) );
			value.AddThemeColorOverride( "font_disabled_color", new Color( ActiveTabTextColorHex ) );
			value.AddThemeConstantOverride( "outline_size", BoldOutlineSize );
			value.AddThemeColorOverride( "font_outline_color", new Color( ActiveTabTextColorHex ) );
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
		content.AddThemeConstantOverride( "separation", 16 );
		content.AddThemeConstantOverride( "margin_left", 16 );
		content.AddThemeConstantOverride( "margin_top", 14 );
		content.AddThemeConstantOverride( "margin_right", 16 );
		content.AddThemeConstantOverride( "margin_bottom", 14 );
		content.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		scroll.AddChild( content );
		return tab;
	}

	private static VBoxContainer GetTabContent( Control tab )
	{
		return (VBoxContainer)((ScrollContainer)tab.GetChild( 0 )).GetChild( 0 );
	}

	private static Control CreateSectionTitle( string text )
	{
		var label = new Label
		{
			Text = text,
		};
		label.AddThemeFontSizeOverride( "font_size", SectionHeaderFontSize );
		label.AddThemeColorOverride( "font_color", new Color( DialogTitleColorHex ) );
		return label;
	}

	private static void ApplyToggleButtonTheme( Button button )
	{
		button.AddThemeStyleboxOverride( "normal", CreateFooterButtonStyle( NeutralButtonColorHex ) );
		button.AddThemeStyleboxOverride( "hover", CreateFooterButtonStyle( NeutralButtonHoverColorHex ) );
		button.AddThemeStyleboxOverride( "pressed", CreateFooterButtonStyle( ToggleCheckedColorHex ) );
		button.AddThemeStyleboxOverride( "hover_pressed", CreateFooterButtonStyle( ToggleCheckedColorHex ) );
		button.AddThemeStyleboxOverride( "focus", CreateFooterButtonStyle( NeutralButtonHoverColorHex ) );
		button.AddThemeStyleboxOverride( "focus_pressed", CreateFooterButtonStyle( ToggleCheckedColorHex ) );
		button.AddThemeFontSizeOverride( "font_size", OptionTextFontSize );
		button.AddThemeConstantOverride( "outline_size", BoldOutlineSize );
		button.AddThemeColorOverride( "font_color", new Color( ActiveTabTextColorHex ) );
		button.AddThemeColorOverride( "font_hover_color", new Color( ActiveTabTextColorHex ) );
		button.AddThemeColorOverride( "font_pressed_color", new Color( ActiveTabTextColorHex ) );
		button.AddThemeColorOverride( "font_focus_color", new Color( ActiveTabTextColorHex ) );
		button.AddThemeColorOverride( "font_outline_color", new Color( ActiveTabTextColorHex ) );
	}

	private static Label CreateHint( string text )
	{
		var label = new Label
		{
			Text = text,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		};
		label.AddThemeFontSizeOverride( "font_size", HintFontSize );
		label.AddThemeColorOverride( "font_color", new Color( HintTextColorHex ) );
		return label;
	}

	private static CheckBox CreateCheckBoxRow( VBoxContainer parent, string labelText )
	{
		var checkbox = new CheckBox { Text = labelText };
		checkbox.AddThemeColorOverride( "font_color", new Color( ActiveTabTextColorHex ) );
		checkbox.AddThemeColorOverride( "font_pressed_color", new Color( ActiveTabTextColorHex ) );
		checkbox.AddThemeFontSizeOverride( "font_size", OptionTextFontSize );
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
		label.AddThemeColorOverride( "font_color", new Color( ActiveTabTextColorHex ) );
		label.AddThemeFontSizeOverride( "font_size", OptionTextFontSize );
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
		value.AddThemeFontSizeOverride( "font_size", OptionTextFontSize );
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
		label.AddThemeColorOverride( "font_color", new Color( ActiveTabTextColorHex ) );
		label.AddThemeFontSizeOverride( "font_size", OptionTextFontSize );
		row.AddChild( label );

		var option = new OptionButton
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		option.AddThemeFontSizeOverride( "font_size", OptionTextFontSize );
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
	}
}
