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

		// Solid background so the window is visible even when the MD2 backdrop hasn't framed yet.
		var bg = new Panel();
		bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		bg.AddThemeStyleboxOverride("panel", new StyleBoxFlat
		{
			BgColor                  = new Color(0.22f, 0.36f, 0.58f),
			CornerRadiusTopLeft      = _scale.I(10),
			CornerRadiusTopRight     = _scale.I(10),
			CornerRadiusBottomLeft   = _scale.I(10),
			CornerRadiusBottomRight  = _scale.I(10),
		});
		_panel.AddChild(bg);

		BuildWindowBackdrop(_panel);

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

		BuildCatalogSide(_split);
		BuildDetailSide(_split);
		CallDeferred(nameof(ApplySplitLayout));
	}

	private void ApplyPanelPadding()
	{
		if (_panel == null)
			return;

		_panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_panel.OffsetLeft   =  _scale.I(150);
		_panel.OffsetTop    =  _scale.I(64);
		_panel.OffsetRight  = -_scale.I(DialogContentPadding);
		_panel.OffsetBottom = -_scale.I(70);
	}

	private void ApplySplitLayout()
	{
		if (_split == null || !GodotObject.IsInstanceValid(_split))
			return;

		float available = Mathf.Max(0f, _split.Size.X - _split.GetThemeConstant("separation"));
		int catalogWidth = Mathf.RoundToInt(available * CatalogWidthRatio);
		_split.SplitOffsets = new[] { catalogWidth };
	}

	// ── Window backdrop ───────────────────────────────────────────────────────

	private void BuildWindowBackdrop(Control parent)
	{
		_windowBackdropNode = _loader.BuildUiWindowPreviewNode();
		_windowBackdropNode.Scale = Vector3.One * WindowBackdropScale;
		(_windowViewport, _windowBackdropCamera) = UiViewportHelper.AddMd2Backdrop(parent, _windowBackdropNode);
		FrameWindowBackdrop(_windowBackdropNode);
		CallDeferred(nameof(SyncWindowBackdropViewport));
	}

	// ── Top row ───────────────────────────────────────────────────────────────

	private void BuildTopRow(VBoxContainer outer)
	{
		var topRow = new HBoxContainer();
		topRow.AddThemeConstantOverride("separation", _scale.I(8));
		outer.AddChild(topRow);

		var title = new Label { Text = "Attractions", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		title.AddThemeFontSizeOverride("font_size", _scale.I(26));
		title.AddThemeColorOverride("font_color", new Color(0.95f, 0.92f, 0.75f));
		topRow.AddChild(title);

		var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		topRow.AddChild(spacer);

		var helpButton = IncButton.Create(_loader, "help", _scale.V(32, 32), "Help");
		topRow.AddChild(helpButton);

		var closeBtn = IncButton.Create(_loader, "close", _scale.V(32, 32), "Close");
		closeBtn.Pressed += CloseDialog;
		topRow.AddChild(closeBtn);
	}

	// ── Catalog side (left) ───────────────────────────────────────────────────

	private void BuildCatalogSide(HSplitContainer split)
	{
		var outer = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		outer.AddThemeConstantOverride("separation", 0);
		split.AddChild(outer);

		// Category tab strip (circular icon buttons)
		_catalogTabStrip = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
		_catalogTabStrip.AddThemeConstantOverride("separation", 0);
		outer.AddChild(_catalogTabStrip);

		// Dark list panel
		var listPanel = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		listPanel.AddThemeStyleboxOverride("panel", CreateFlatStylebox(new Color(0.10f, 0.12f, 0.18f)));
		outer.AddChild(listPanel);

		var listMargin = new MarginContainer();
		listMargin.AddThemeConstantOverride("margin_left",   _scale.I(6));
		listMargin.AddThemeConstantOverride("margin_top",    _scale.I(6));
		listMargin.AddThemeConstantOverride("margin_right",  _scale.I(6));
		listMargin.AddThemeConstantOverride("margin_bottom", _scale.I(6));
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

		// 3D preview (square)
		var aspect = new AspectRatioContainer
		{
			Ratio               = 1.0f,
			StretchMode         = AspectRatioContainer.StretchModeEnum.Fit,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		side.AddChild(aspect);

		var previewPanel = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical   = SizeFlags.ExpandFill,
		};
		aspect.AddChild(previewPanel);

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
		_emptyPreviewLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.62f, 0.72f));
		previewLayer.AddChild(_emptyPreviewLabel);

		// Name label (below preview)
		_selectedNameLabel = new Label
		{
			Text         = "Select an item",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		};
		_selectedNameLabel.AddThemeFontSizeOverride("font_size", _scale.I(16));
		_selectedNameLabel.AddThemeColorOverride("font_color", new Color(0.93f, 0.92f, 0.9f));
		side.AddChild(_selectedNameLabel);

		// Stats grid
		side.AddChild(BuildStatsPanel());

		// Action buttons
		var buttonRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.Fill };
		buttonRow.AddThemeConstantOverride("separation", _scale.I(6));
		side.AddChild(buttonRow);

		var buttonSpacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		buttonRow.AddChild(buttonSpacer);

		_revealButton = new Button { Name = "RevealRide", Visible = false };
		_revealButton.Pressed += RevealRide;
		buttonRow.AddChild(_revealButton);
		_placeButton = IncButton.Create(_loader, "okay", _scale.V(32, 32), "Place selected object");
		_placeButton.Pressed += OnPlacePressed;
		buttonRow.AddChild(_placeButton);

		var cancelButton = IncButton.Create(_loader, "cancel", _scale.V(32, 32), "Close");
		cancelButton.Pressed += CloseDialog;
		buttonRow.AddChild(cancelButton);
	}

	private Control BuildStatsPanel()
	{
		var stats = new VBoxContainer();
		stats.AddThemeConstantOverride("separation", _scale.I(4));

		_excitementBar   = new RatingBarControl(_scale);
		_reliabilityBar  = new RatingBarControl(_scale);
		_lifespanBar     = new RatingBarControl(_scale);

		_capacityValueLabel = new Label { Text = "—" };
		_capacityValueLabel.AddThemeFontSizeOverride("font_size", _scale.I(11));
		_capacityValueLabel.AddThemeColorOverride("font_color", new Color(0.85f, 0.92f, 1f));

		_ownedValueLabel = new Label { Text = "0" };
		_ownedValueLabel.AddThemeFontSizeOverride("font_size", _scale.I(11));
		_ownedValueLabel.AddThemeColorOverride("font_color", new Color(0.85f, 0.92f, 1f));

		stats.AddChild(BuildStatRow("Owned",       _ownedValueLabel));
		stats.AddChild(BuildStatRow("Excitement",  _excitementBar));
		stats.AddChild(BuildStatRow("Capacity",    _capacityValueLabel));
		stats.AddChild(BuildStatRow("Reliability", _reliabilityBar));
		stats.AddChild(BuildStatRow("Lifespan",    _lifespanBar));

		return stats;
	}

	private Control BuildStatRow(string labelText, Control valueControl)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", _scale.I(6));

		var lbl = new Label
		{
			Text                = labelText,
			CustomMinimumSize   = new Vector2(_scale.F(72), 0),
			VerticalAlignment   = VerticalAlignment.Center,
		};
		lbl.AddThemeFontSizeOverride("font_size", _scale.I(11));
		lbl.AddThemeColorOverride("font_color", new Color(0.7f, 0.78f, 0.88f));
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
