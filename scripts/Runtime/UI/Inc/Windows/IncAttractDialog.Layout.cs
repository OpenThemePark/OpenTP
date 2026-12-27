using Godot;

public sealed partial class IncAttractDialog
{
	private void Build()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		_panel = new Control
		{
			Visible = false,
			ClipContents = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		ApplyPanelPadding();
		AddChild(_panel);

		IncWindowSkin.Backdrop(_panel);

		var panelMargin = new MarginContainer();
		panelMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		panelMargin.AddThemeConstantOverride("margin_left",   _scale.I(DialogContentPadding));
		panelMargin.AddThemeConstantOverride("margin_top",    _scale.I(12));
		panelMargin.AddThemeConstantOverride("margin_right",  _scale.I(DialogContentPadding));
		panelMargin.AddThemeConstantOverride("margin_bottom", _scale.I(DialogContentPadding));
		_panel.AddChild(panelMargin);

		var outer = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		outer.AddThemeConstantOverride("separation", _scale.I(8));
		panelMargin.AddChild(outer);

		BuildTopRow(outer);

		_split = new HSplitContainer
		{
			SizeFlagsHorizontal    = SizeFlags.ExpandFill,
			SizeFlagsVertical      = SizeFlags.ExpandFill,
			DraggerVisibility      = SplitContainer.DraggerVisibilityEnum.Hidden,
		};
		_split.AddThemeConstantOverride("separation", _scale.I(SplitGutter));
		outer.AddChild(_split);

		// Category tabs resting on the plain sheet that holds the list; the chosen object's
		// picture and figures stand beside it.
		var folder = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		folder.AddThemeConstantOverride("separation", 0);
		_split.AddChild(folder);
		_catalogTabStrip = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
		_catalogTabStrip.AddThemeConstantOverride("separation", _scale.I(3));
		// The shoulder buttons change tab: their pictures stand on each side.
		var tabRow = new HBoxContainer();
		tabRow.AddThemeConstantOverride("separation", _scale.I(8));
		folder.AddChild(tabRow);
		TextureRect Shoulder(string name) => new()
		{
			Texture = GD.Load<Texture2D>($"res://content/input/ps_{name}.png"), CustomMinimumSize = _scale.V(24, 24),
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
		};
		tabRow.AddChild(Shoulder("l1"));
		tabRow.AddChild(_catalogTabStrip);
		tabRow.AddChild(Shoulder("r1"));
		var sheet = IncWindowSkin.Sheet(_scale.F(1));
		folder.AddChild(sheet);
		// The same rim as the picture and the figures have.
		if (sheet.GetThemeStylebox("panel") is StyleBoxFlat frame)
		{
			frame.SetContentMarginAll(UiTheme.Size("screen_rim"));
			// The shoulder picture stands before the first tab: this corner shows, so it is rounded.
			frame.CornerRadiusTopLeft = frame.CornerRadiusTopRight;
		}

		BuildCatalogSide(sheet);
		BuildDetailSide(_split);
		CallDeferred(nameof(ApplySplitLayout));
	}

	private void ApplyPanelPadding()
	{
		if (_panel == null)
			return;

		_panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_panel.OffsetLeft = _scale.F( 85f );
		_panel.OffsetRight = -_panel.OffsetLeft;
		_panel.OffsetTop = _scale.F( 41f );
		_panel.OffsetBottom = -_panel.OffsetTop;
	}

	private void ApplySplitLayout()
	{
		if (_split == null || !GodotObject.IsInstanceValid(_split))
			return;

		float available = Mathf.Max(0f, _split.Size.X - _split.GetThemeConstant("separation"));
		int catalogWidth = Mathf.RoundToInt(available * CatalogWidthRatio);
		_split.SplitOffsets = new[] { catalogWidth };
	}

	// ── Top row ───────────────────────────────────────────────────────────────

	private void BuildTopRow(VBoxContainer outer)
	{
		// The title stands on the window itself: no plate under it.
		var topRow = new HBoxContainer();
		topRow.AddThemeConstantOverride("separation", _scale.I(8));
		outer.AddChild(topRow);

		_titleLabel = IncWindowSkin.Title("", _scale.F(1), 26);
		topRow.AddChild(_titleLabel);
		topRow.AddChild(IncWindowSkin.Close(_scale.F(32), CloseDialog));

	}

	// A dark screen with the rim of the game's windows.
	private StyleBoxFlat Framed(Color fill, int padding)
	{
		var box = IncWindowSkin.Box(fill, _scale.I(6), _scale.I(padding));
		box.SetBorderWidthAll(UiTheme.Size("screen_rim"));
		UiTheme.Follow(this, () => box.BorderColor = UiTheme.Color("window/screen_rim"));
		return box;
	}

	// The pad button that does what the control beside it does.
	private TextureRect PadPicture(string prompt) => new()
	{
		Texture = GD.Load<Texture2D>(GameOptions.PadIcon(prompt)), CustomMinimumSize = _scale.V(20, 20),
		ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
		SizeFlagsVertical = SizeFlags.ShrinkCenter,
	};

	// ── Catalog side (left) ───────────────────────────────────────────────────

	private void BuildCatalogSide(Control split)
	{
		var outer = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		outer.AddThemeConstantOverride("separation", 0);
		split.AddChild(outer);

		// Dark list panel
		var listPanel = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		listPanel.AddThemeStyleboxOverride("panel", CreateFlatStylebox(Colors.Black));
		outer.AddChild(listPanel);

		var listMargin = new MarginContainer();
		listMargin.AddThemeConstantOverride("margin_left",   0);
		listMargin.AddThemeConstantOverride("margin_top",    0);
		listMargin.AddThemeConstantOverride("margin_right",  0);
		listMargin.AddThemeConstantOverride("margin_bottom", 0);
		listPanel.AddChild(listMargin);

		_tabContainer = new TabContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
			ClipContents        = true,
			TabsVisible         = false,
		};
		_tabContainer.TabChanged += tab =>
		{
			if (_suppressTabChange) return;
			UiSoundPlayer.Play(UiSoundPlayer.UiSound.Select);
			UpdateCatalogTabButtons((int)tab);
			ShowFirstEntryForTab((int)tab);
		};
		listMargin.AddChild(_tabContainer);
	}

	// ── Detail side (right) ───────────────────────────────────────────────────

	private void BuildDetailSide(HSplitContainer split)
	{
		var side = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		side.AddThemeConstantOverride("separation", _scale.I(6));
		split.AddChild(side);

		// Name over the picture.
		_selectedNameLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center, ClipText = true };
		_selectedNameLabel.AddThemeFontSizeOverride("font_size", _scale.I(12));
		_selectedNameLabel.AddThemeColorOverride("font_color", Colors.White);

		// 3D preview (square)
		var aspect = new AspectRatioContainer
		{
			Ratio               = 1.0f,
			StretchMode         = AspectRatioContainer.StretchModeEnum.Fit,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		var inset = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		foreach (var edge in new[] { "margin_left", "margin_right" })
			inset.AddThemeConstantOverride(edge, _scale.I(30));
		side.AddChild(inset);
		inset.AddChild(aspect);

		aspect.CustomMinimumSize = new Vector2(0, _scale.F(120));
		var previewPanel = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		aspect.AddChild(previewPanel);
		previewPanel.AddThemeStyleboxOverride("panel", Framed(Colors.Black, 3));

		var previewLayer = new Control
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
			ClipContents        = true,
		};
		previewPanel.AddChild(previewLayer);

		_previewViewport = new SubViewport
		{
			Size                   = new Vector2I(512, 512),
			TransparentBg          = false,
			HandleInputLocally     = false,
			Disable3D              = false,
			RenderTargetUpdateMode = GameOptions.AnimateMenus ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Once,
			OwnWorld3D             = true,
		};

		var viewportContainer = new SubViewportContainer
		{
			Stretch             = true,
			MouseFilter         = MouseFilterEnum.Ignore,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		viewportContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		viewportContainer.AddChild(_previewViewport);
		previewLayer.AddChild(viewportContainer);

		int shapePreviewMargin = _scale.I(8);
		int shapePreviewSize = _scale.I(72);
		_shapePreview = new ShapeFootprintControl(_scale)
		{
			AnchorLeft   = 0f, AnchorTop    = 1f,
			AnchorRight  = 0f, AnchorBottom = 1f,
			OffsetLeft   =  shapePreviewMargin,
			OffsetTop    = -(shapePreviewSize + shapePreviewMargin),
			OffsetRight  =  shapePreviewSize + shapePreviewMargin,
			OffsetBottom = -shapePreviewMargin,
		};
		previewLayer.AddChild(_shapePreview);

		var sceneRoot = new Node3D();
		_previewViewport.AddChild(sceneRoot);
		sceneRoot.AddChild(new WorldEnvironment
		{
			Environment = new Godot.Environment
			{
				BackgroundMode     = Godot.Environment.BGMode.Color,
				BackgroundColor    = Colors.Black,
				AmbientLightSource = Godot.Environment.AmbientSource.Color,
				AmbientLightColor  = new Color(1f, 1f, 1f),
				AmbientLightEnergy = 0.9f,
			}
		});
		_previewCamera = new Camera3D
		{
			Current          = true,
			Position         = new Vector3(0f, 18f, 60f),
			RotationDegrees  = new Vector3(12f, 0f, 0f),
			Fov              = 35f,
		};
		sceneRoot.AddChild(_previewCamera);
		_previewPivot = new Node3D();
		sceneRoot.AddChild(_previewPivot);

		_emptyPreviewLabel = new Label
		{
			Text                = "Choose an attraction to preview it here.",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment   = VerticalAlignment.Center,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
			MouseFilter         = MouseFilterEnum.Ignore,
		};
		_emptyPreviewLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_emptyPreviewLabel.AddThemeColorOverride("font_color", UiTheme.Color( "catalogue/empty_preview_label_font_color" ));
		previewLayer.AddChild(_emptyPreviewLabel);
		previewLayer.AddChild(_selectedNameLabel);
		_selectedNameLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
		_selectedNameLabel.OffsetTop = _scale.F(4);

		// Stats grid
		var statsFrame = new PanelContainer();
		statsFrame.AddThemeStyleboxOverride("panel", Framed(UiTheme.Color("catalogue/stats_frame_panel"), 6));
		var figures = new VBoxContainer();
		statsFrame.AddChild(figures);
		figures.AddChild(BuildStatsPanel());
		_description = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(0, _scale.F(30)) };
		_description.AddThemeFontSizeOverride("font_size", _scale.I(11));
		_description.AddThemeColorOverride("font_color", Colors.White);
		figures.AddChild(_description);
		side.AddChild(statsFrame);

		// Action buttons
		var buttonRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.Fill };
		buttonRow.AddThemeConstantOverride("separation", _scale.I(6));
		side.AddChild(buttonRow);

		var buttonSpacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		buttonRow.AddChild(buttonSpacer);

		// What the weather does to the chosen object.
		foreach (var (model, index) in new[] { ("clim_rain.MD2", 0), ("clim_snow.MD2", 1), ("clim_storm.MD2", 2) })
		{
			_weather[index] = new TextureRect { Texture = IncWindowSkin.Picture(_loader, model), Visible = false,
				CustomMinimumSize = _scale.V(30, 30), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
			buttonRow.AddChild(_weather[index]);
		}
		buttonRow.MoveChild(_weather[0], 0);
		buttonRow.MoveChild(_weather[1], 1);
		buttonRow.MoveChild(_weather[2], 2);

		_revealButton = new Button { Name = "RevealRide", Visible = false };
		_revealButton.Pressed += RevealRide;
		buttonRow.AddChild(_revealButton);
		_placeButton = IncButton.Create(_loader, "okay", _scale.V(32, 32), "Place selected object");
		_placeButton.Pressed += OnPlacePressed;
		buttonRow.AddChild(PadPicture("cross"));
		buttonRow.AddChild(_placeButton);

	}

	private Control BuildStatsPanel()
	{
		var stats = new VBoxContainer();
		stats.AddThemeConstantOverride("separation", 0);

		_excitementBar   = new RatingBarControl(_scale);
		_reliabilityBar  = new RatingBarControl(_scale);
		_lifespanBar     = new RatingBarControl(_scale);

		_capacityValueLabel = new Label { Text = "—" };
		_capacityValueLabel.AddThemeFontSizeOverride("font_size", _scale.I(11));
		_capacityValueLabel.AddThemeColorOverride("font_color", UiTheme.Color( "catalogue/capacity_value_label_font_color" ));

		_ownedValueLabel = new Label { Text = "0" };
		_ownedValueLabel.AddThemeFontSizeOverride("font_size", _scale.I(11));
		_ownedValueLabel.AddThemeColorOverride("font_color", UiTheme.Color( "catalogue/owned_value_label_font_color" ));

		stats.AddChild(BuildStatRow(UiText.Line(279),       _ownedValueLabel));
		stats.AddChild(BuildStatRow(UiText.Line(280),  _excitementBar));
		stats.AddChild(BuildStatRow(UiText.Line(281),    _capacityValueLabel));
		stats.AddChild(BuildStatRow(UiText.Line(282), _reliabilityBar));
		stats.AddChild(BuildStatRow(UiText.Line(283),    _lifespanBar));

		return stats;
	}

	private Control BuildStatRow(string labelText, Control valueControl)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", _scale.I(6));

		var lbl = new Label
		{
			Text                = labelText,
			CustomMinimumSize   = new Vector2(_scale.F(118), 0),
			VerticalAlignment   = VerticalAlignment.Center,
		};
		lbl.AddThemeFontSizeOverride("font_size", _scale.I(11));
		lbl.AddThemeColorOverride("font_color", Colors.White);
		row.AddChild(lbl);
		row.AddChild(valueControl);

		return row;
	}

	// ── Helpers ───────────────────────────────────────────────────────────────

	private StyleBoxFlat CreateFlatStylebox(Color bgColor, Color? borderColor = null, int borderWidth = 0)
	{
		return new StyleBoxFlat
		{
			BgColor           = bgColor,
			BorderWidthLeft   = borderWidth,
			BorderWidthTop    = borderWidth,
			BorderWidthRight  = borderWidth,
			BorderWidthBottom = borderWidth,
			BorderColor       = borderColor ?? Colors.Transparent,
		};
	}
}
