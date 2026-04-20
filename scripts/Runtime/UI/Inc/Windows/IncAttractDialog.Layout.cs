using Godot;

public sealed partial class IncAttractDialog
{
	private void Build()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		_panel = new PanelContainer
		{
			Visible = false,
			ClipContents = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		ApplyPanelPadding();
		AddChild(_panel);

		BuildWindowBackdrop(_panel);

		var panelMargin = new MarginContainer();
		panelMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		panelMargin.AddThemeConstantOverride("margin_left", _scale.I(DialogContentPadding));
		panelMargin.AddThemeConstantOverride("margin_top", _scale.I(12));
		panelMargin.AddThemeConstantOverride("margin_right", _scale.I(DialogContentPadding));
		panelMargin.AddThemeConstantOverride("margin_bottom", _scale.I(DialogContentPadding));
		_panel.AddChild(panelMargin);

		var outer = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		outer.AddThemeConstantOverride("separation", _scale.I(12));
		panelMargin.AddChild(outer);

		BuildTopRow(outer);

		_split = new HSplitContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			DraggerVisibility = SplitContainer.DraggerVisibilityEnum.Hidden,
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
		_panel.OffsetLeft = _scale.I(150);
		_panel.OffsetTop = _scale.I(64);
		_panel.OffsetRight = -_scale.I(DialogContentPadding);
		_panel.OffsetBottom = -_scale.I(70);
	}

	private void ApplySplitLayout()
	{
		if (_split == null || !GodotObject.IsInstanceValid(_split))
			return;

		float availableWidth = Mathf.Max(0f, _split.Size.X - _split.GetThemeConstant("separation"));
		int catalogWidth = Mathf.RoundToInt(availableWidth * CatalogWidthRatio);
		_split.SplitOffsets = new[] { catalogWidth };
	}

	private StyleBoxTexture CreateTextureStylebox(string stem, int contentMargin)
	{
		var texture = GameUiTextures.Load(stem);
		return new StyleBoxTexture
		{
			Texture = texture,
			TextureMarginLeft = _scale.I(10),
			TextureMarginTop = _scale.I(10),
			TextureMarginRight = _scale.I(10),
			TextureMarginBottom = _scale.I(10),
			ExpandMarginLeft = _scale.I(10),
			ExpandMarginTop = _scale.I(10),
			ExpandMarginRight = _scale.I(10),
			ExpandMarginBottom = _scale.I(10),
			ContentMarginLeft = _scale.I(contentMargin),
			ContentMarginTop = _scale.I(contentMargin),
			ContentMarginRight = _scale.I(contentMargin),
			ContentMarginBottom = _scale.I(contentMargin),
		};
	}

	private StyleBoxFlat CreateFlatStylebox(Color bgColor, Color? borderColor = null, int borderWidth = 0)
	{
		return new StyleBoxFlat
		{
			BgColor = bgColor,
			BorderWidthLeft = borderWidth,
			BorderWidthTop = borderWidth,
			BorderWidthRight = borderWidth,
			BorderWidthBottom = borderWidth,
			BorderColor = borderColor ?? Colors.Transparent,
		};
	}

	private void BuildWindowBackdrop(Control parent)
	{
		var viewportContainer = new SubViewportContainer
		{
			Stretch = true,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		viewportContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		parent.AddChild(viewportContainer);

		_windowViewport = new SubViewport
		{
			Size = new Vector2I(1024, 768),
			TransparentBg = true,
			HandleInputLocally = false,
			Disable3D = false,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
			OwnWorld3D = true,
		};
		viewportContainer.AddChild(_windowViewport);

		var sceneRoot = new Node3D();
		_windowViewport.AddChild(sceneRoot);

		sceneRoot.AddChild(new WorldEnvironment
		{
			Environment = new Godot.Environment
			{
				BackgroundMode = Godot.Environment.BGMode.Color,
				BackgroundColor = new Color(0f, 0f, 0f, 0f),
				AmbientLightSource = Godot.Environment.AmbientSource.Color,
				AmbientLightColor = new Color(1f, 1f, 1f),
				AmbientLightEnergy = 1.0f,
			}
		});

		_windowBackdropCamera = new Camera3D
		{
			Current = true,
			Position = new Vector3(0f, 0f, 180f),
			Fov = 28f,
		};
		sceneRoot.AddChild(_windowBackdropCamera);

		_windowBackdropPivot = new Node3D();
		sceneRoot.AddChild(_windowBackdropPivot);

		var backdropNode = _loader.BuildUiWindowPreviewNode();
		backdropNode.Scale = Vector3.One * WindowBackdropScale;
		_windowBackdropNode = backdropNode;
		_windowBackdropPivot.AddChild(backdropNode);
		FrameWindowBackdrop(backdropNode);
		CallDeferred(nameof(SyncWindowBackdropViewport));
	}

	private Control CreateHeaderCell(string label, int minWidth)
	{
		var wrapper = new MarginContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		wrapper.AddThemeConstantOverride("margin_right", _scale.I(4));

		var panel = new PanelContainer
		{
			CustomMinimumSize = _scale.V(minWidth, 24),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		panel.AddThemeStyleboxOverride("panel", CreateTextureStylebox("b_header", 6));

		var text = new Label
		{
			Text = label,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		text.AddThemeColorOverride("font_color", Colors.White);
		panel.AddChild(text);

		wrapper.AddChild(panel);
		return wrapper;
	}

	private Control CreateHeaderRow()
	{
		var rowMargin = new MarginContainer();
		rowMargin.AddThemeConstantOverride("margin_left", _scale.I(8));
		rowMargin.AddThemeConstantOverride("margin_bottom", _scale.I(10));

		var row = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		row.AddThemeConstantOverride("separation", _scale.I(20));

		row.AddChild(CreateHeaderCell("Object", 140));
		row.AddChild(CreateHeaderCell("Price", 45));
		row.AddChild(CreateHeaderCell(".", 16));
		row.AddChild(CreateHeaderCell(".", 16));

		rowMargin.AddChild(row);
		return rowMargin;
	}

	private void BuildTopRow(VBoxContainer outer)
	{
		var topRow = new HBoxContainer();
		topRow.AddThemeConstantOverride("separation", _scale.I(8));
		outer.AddChild(topRow);

		var title = new Label
		{
			Text = "Attractions",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		title.AddThemeFontSizeOverride("font_size", _scale.I(26));
		title.AddThemeColorOverride("font_color", new Color(0.95f, 0.92f, 0.75f));
		topRow.AddChild(title);

		_hideUiType4Check = new CheckBox
		{
			Text = "Hide UI type 4",
			ButtonPressed = true,
		};
		_hideUiType4Check.Toggled += _ => RefreshOpenDialog();
		topRow.AddChild(_hideUiType4Check);

		var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		topRow.AddChild(spacer);

		var helpButton = IncButton.Create("help", _scale.V(32, 32), "Help (not implemented)");
		topRow.AddChild(helpButton);

		var closeBtn = IncButton.Create("close", _scale.V(32, 32), "Close");
		closeBtn.Pressed += CloseDialog;
		topRow.AddChild(closeBtn);
	}

	private void BuildCatalogSide(HSplitContainer split)
	{
		var sideFrame = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		split.AddChild(sideFrame);

		var side = new MarginContainer();
		side.AddThemeConstantOverride("margin_left", _scale.I(10));
		side.AddThemeConstantOverride("margin_top", _scale.I(10));
		side.AddThemeConstantOverride("margin_right", _scale.I(10));
		side.AddThemeConstantOverride("margin_bottom", _scale.I(10));
		sideFrame.AddChild(side);

		var content = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		content.AddThemeConstantOverride("separation", _scale.I(8));
		side.AddChild(content);

		_catalogTabStrip = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
		};
		_catalogTabStrip.AddThemeConstantOverride("separation", 0);
		_catalogTabStrip.AddThemeConstantOverride("margin_left", 0);
		_catalogTabStrip.AddThemeConstantOverride("margin_right", 0);
		_catalogTabStrip.AddThemeConstantOverride("margin_top", 0);
		_catalogTabStrip.AddThemeConstantOverride("margin_bottom", 0);
		content.AddChild(_catalogTabStrip);

		_tabContainer = new TabContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			ClipContents = true,
			TabsVisible = false,
		};
		_tabContainer.TabChanged += tab =>
		{
			if (_suppressTabChange)
				return;

			UiSoundPlayer.Play(UiSoundPlayer.UiSound.Select);
			UpdateCatalogTabButtons((int)tab);
			ShowFirstEntryForTab((int)tab);
		};

		content.AddChild(_tabContainer);
	}

	private void BuildDetailSide(HSplitContainer split)
	{
		var side = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		side.AddThemeConstantOverride("separation", _scale.I(10));
		split.AddChild(side);

		var framePanel = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		side.AddChild(framePanel);
		var frameContent = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		frameContent.AddThemeConstantOverride("separation", _scale.I(8));

		_selectedNameLabel = new Label
		{
			Text = "Select an item",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		};
		_selectedNameLabel.AddThemeFontSizeOverride("font_size", _scale.I(22));
		_selectedNameLabel.AddThemeColorOverride("font_color", new Color(0.93f, 0.92f, 0.9f));

		// RatioContainer so that the preview area is always square, matching the aspect ratio of the in-game viewport.
		var aspect = new AspectRatioContainer
		{
			Ratio = 1.0f,
			StretchMode = AspectRatioContainer.StretchModeEnum.Fit,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		frameContent.AddChild(aspect);

		var previewPanel = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		aspect.AddChild(previewPanel);

		var previewLayer = new Control
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			ClipContents = true,
		};
		previewPanel.AddChild(previewLayer);
		previewPanel.AddChild(_selectedNameLabel);

		_previewViewport = new SubViewport
		{
			Size = new Vector2I(512, 512),
			TransparentBg = false,
			HandleInputLocally = false,
			Disable3D = false,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
			OwnWorld3D = true,
		};

		var viewportContainer = new SubViewportContainer
		{
			Stretch = true,
			MouseFilter = MouseFilterEnum.Ignore,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		viewportContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		viewportContainer.AddChild(_previewViewport);
		previewLayer.AddChild(viewportContainer);

		_shapePreview = new ShapeFootprintControl(_scale)
		{
			AnchorLeft = 0f,
			AnchorTop = 1f,
			AnchorRight = 0f,
			AnchorBottom = 1f,
			OffsetLeft = _scale.I(8),
			OffsetTop = -_scale.I(116),
			OffsetRight = _scale.I(116),
			OffsetBottom = -_scale.I(8),
		};
		previewLayer.AddChild(_shapePreview);

		var sceneRoot = new Node3D();
		_previewViewport.AddChild(sceneRoot);

		sceneRoot.AddChild(new WorldEnvironment
		{
			Environment = new Godot.Environment
			{
				BackgroundMode = Godot.Environment.BGMode.Color,
				BackgroundColor = Colors.Black,
				AmbientLightSource = Godot.Environment.AmbientSource.Color,
				AmbientLightColor = new Color(1f, 1f, 1f),
				AmbientLightEnergy = 0.9f,
			}
		});

		_previewCamera = new Camera3D
		{
			Current = true,
			Position = new Vector3(0f, 18f, 60f),
			RotationDegrees = new Vector3(12f, 0f, 0f),
			Fov = 35f,
		};
		sceneRoot.AddChild(_previewCamera);

		_previewPivot = new Node3D();
		sceneRoot.AddChild(_previewPivot);

		_emptyPreviewLabel = new Label
		{
			Text = "Choose an attraction to preview it here.",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		_emptyPreviewLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_emptyPreviewLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.62f, 0.72f));
		previewLayer.AddChild(_emptyPreviewLabel);

		var buttonRow = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.Fill,
		};
		buttonRow.AddThemeConstantOverride("separation", _scale.I(8));
		side.AddChild(buttonRow);

		var buttonSpacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		buttonRow.AddChild(buttonSpacer);

		var placeButton = IncButton.Create("okay", _scale.V(32, 32), "Place selected object");
		placeButton.Pressed += OnPlacePressed;
		buttonRow.AddChild(placeButton);

		var cancelButton = IncButton.Create("cancel", _scale.V(32, 32), "Close");
		cancelButton.Pressed += CloseDialog;
		buttonRow.AddChild(cancelButton);
	}
}
