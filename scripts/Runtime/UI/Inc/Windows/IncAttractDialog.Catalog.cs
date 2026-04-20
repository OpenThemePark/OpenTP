using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public sealed partial class IncAttractDialog
{
	private void PopulateTabs(string? initialSubDir = null)
	{
		foreach (var child in _catalogTabStrip.GetChildren())
			child.QueueFree();

		foreach (var child in _tabContainer.GetChildren())
			child.QueueFree();

		_tabEntries.Clear();
		_tabIndexBySubDir.Clear();
		_catalogTabButtons.Clear();

		bool hideUiType4 = _hideUiType4Check.ButtonPressed;
		int tabIndex = 0;

		foreach (var category in Categories)
		{
			var entries = LoadCategoryEntries(category, hideUiType4);
			if (entries.Count == 0)
				continue;

			int currentTab = tabIndex;

			var itemList = new ItemList
			{
				Name = category.Label,
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				SizeFlagsVertical = SizeFlags.ExpandFill,
				SelectMode = ItemList.SelectModeEnum.Single,
			};

			itemList.ItemSelected += index =>
			{
				if (_suppressSelectionChange)
					return;

				if (_tabEntries.TryGetValue(currentTab, out var list) && index >= 0 && index < list.Count)
				{
					_currentSelection = list[(int)index];
					TryShowEntryPreview(_currentSelection);
				}
			};

			foreach (var entry in entries)
			{
				var metadata = entry.Definition.Metadata!;
				var name = string.IsNullOrWhiteSpace(metadata.Name) ? entry.Definition.WadName : metadata.Name;
				var price = metadata.Upgrades.Length > 0 ? metadata.Upgrades[0].CostOfUpgrade.ToString("N0") : "N/A";
				itemList.AddItem($"{name}  {price}");
			}

			var pageMargin = new MarginContainer
			{
				Name = category.Label,
			};
			pageMargin.AddThemeConstantOverride("margin_top", _scale.I(10));
			pageMargin.AddThemeConstantOverride("margin_right", _scale.I(12));
			pageMargin.AddThemeConstantOverride("margin_bottom", _scale.I(12));

			var page = new VBoxContainer
			{
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				SizeFlagsVertical = SizeFlags.ExpandFill,
			};
			page.AddThemeConstantOverride("separation", _scale.I(6));
			page.AddChild(CreateHeaderRow());
			page.AddChild(itemList);

			pageMargin.AddChild(page);
			_tabContainer.AddChild(pageMargin);

			_tabEntries[currentTab] = entries;
			_tabIndexBySubDir[category.SubDir] = currentTab;
			_tabContainer.SetTabTitle(currentTab, category.Label);
			_catalogTabStrip.AddChild(CreateCatalogTabButton(category, currentTab));
			tabIndex++;
		}

		if (tabIndex == 0)
		{
			_catalogLevel = _loader.CurrentLevel;
			_catalogHideUiType4 = hideUiType4;
			_catalogBuilt = true;
			var empty = new RichTextLabel
			{
				Name = "Empty",
				Text = $"No attractable items found for level '{_loader.CurrentLevel}'.",
				FitContent = true,
			};
			_tabContainer.AddChild(empty);
			_tabContainer.SetTabTitle(0, "Empty");
			ClearPreview();
			return;
		}

		_catalogLevel = _loader.CurrentLevel;
		_catalogHideUiType4 = hideUiType4;
		_catalogBuilt = true;
		SelectTab(initialSubDir, preview: true);
	}

	private void EnsureCatalogReady(string? initialSubDir)
	{
		if (NeedsCatalogRefresh())
		{
			PopulateTabs(initialSubDir);
			return;
		}

		if (string.IsNullOrWhiteSpace(initialSubDir))
			return;

		var currentSubDir = GetCurrentTabSubDir();
		if (!string.Equals(currentSubDir, initialSubDir, StringComparison.OrdinalIgnoreCase))
			SelectTab(initialSubDir, preview: true);
	}

	private bool NeedsCatalogRefresh()
	{
		if (!_catalogBuilt)
			return true;

		if (!string.Equals(_catalogLevel, _loader.CurrentLevel, StringComparison.OrdinalIgnoreCase))
			return true;

		return _catalogHideUiType4 != _hideUiType4Check.ButtonPressed;
	}

	private void RefreshOpenDialog()
	{
		if (!_panel.Visible)
			return;

		PopulateTabs(GetCurrentTabSubDir());
	}

	private void SelectTab(string? subDir, bool preview = true)
	{
		int idx = 0;
		if (!string.IsNullOrWhiteSpace(subDir) && _tabIndexBySubDir.TryGetValue(subDir, out int found))
			idx = found;

		_suppressTabChange = true;
		_tabContainer.CurrentTab = idx;
		_suppressTabChange = false;
		UpdateCatalogTabButtons(idx);

		ShowFirstEntryForTab(idx, preview);
	}

	private TextureButton CreateCatalogTabButton(CategoryDef category, int tabIndex)
	{
		var normal = GameUiTextures.LoadOptional($"{category.TabTexture}") ?? GameUiTextures.Load(category.TabTexture);
		var hover = GameUiTextures.LoadOptional($"{category.TabTexture}h") ?? normal;
		var pressed = GameUiTextures.Load($"{category.TabTexture}d");
		var disabled = GameUiTextures.LoadOptional($"{category.TabTexture}g") ?? normal;

		// Crop 42x44 from the center of 64x64 textures (offset by 11,10)
		var offsetX = 11;
		var offsetY = 10;
		var cropSize = new Vector2I(42, 44);

		var atlasNormal = normal != null ? new AtlasTexture { Atlas = normal, Region = new Rect2I(offsetX, offsetY, cropSize.X, cropSize.Y) } : null;
		var atlasHover = hover != null ? new AtlasTexture { Atlas = hover, Region = new Rect2I(offsetX, offsetY, cropSize.X, cropSize.Y) } : atlasNormal;
		var atlasPressed = pressed != null ? new AtlasTexture { Atlas = pressed, Region = new Rect2I(offsetX, offsetY, cropSize.X, cropSize.Y) } : null;
		var atlasDisabled = disabled != null ? new AtlasTexture { Atlas = disabled, Region = new Rect2I(offsetX, offsetY, cropSize.X, cropSize.Y) } : atlasNormal;

		var button = new TextureButton
		{
			Name = category.Label,
			TooltipText = category.Label,
			ToggleMode = true,
			IgnoreTextureSize = false,
			StretchMode = TextureButton.StretchModeEnum.KeepAspect,
			SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
			TextureNormal = atlasNormal,
			TextureHover = atlasHover,
			TexturePressed = atlasPressed,
			TextureDisabled = atlasDisabled,
		};

		button.CustomMinimumSize = _scale.V(42, 44);

		// Remove any spacing/margins from button
		button.AddThemeConstantOverride("margin_left", 0);
		button.AddThemeConstantOverride("margin_right", 0);
		button.AddThemeConstantOverride("margin_top", 0);
		button.AddThemeConstantOverride("margin_bottom", 0);

		button.Pressed += () =>
		{
			if (_tabContainer.CurrentTab == tabIndex)
			{
				UpdateCatalogTabButtons(tabIndex);
				return;
			}

			UiSoundPlayer.Play(UiSoundPlayer.UiSound.Select);
			_suppressTabChange = true;
			_tabContainer.CurrentTab = tabIndex;
			_suppressTabChange = false;
			UpdateCatalogTabButtons(tabIndex);
			ShowFirstEntryForTab(tabIndex);
		};

		_catalogTabButtons[tabIndex] = button;
		return button;
	}

	private void UpdateCatalogTabButtons(int activeTab)
	{
		foreach (var pair in _catalogTabButtons)
			pair.Value.ButtonPressed = pair.Key == activeTab;
	}

	private string? GetCurrentTabSubDir()
	{
		if (_tabEntries.TryGetValue(_tabContainer.CurrentTab, out var entries) && entries.Count > 0)
			return entries[0].Definition.SubDir;

		return null;
	}

	private void ShowFirstEntryForTab(int tabIndex, bool preview = true)
	{
		if (_tabEntries.TryGetValue(tabIndex, out var entries) && entries.Count > 0)
		{
			try
			{
				_suppressSelectionChange = true;
				if (GetItemListForTab(tabIndex) is ItemList list && list.ItemCount > 0)
					list.Select(0);
			}
			finally
			{
				_suppressSelectionChange = false;
			}

			_currentSelection = entries[0];
			if (preview)
				TryShowEntryPreview(entries[0]);
			return;
		}

		ClearPreview();
	}

	private ItemList? GetItemListForTab(int tabIndex)
	{
		if (_tabContainer.GetChildOrNull<Control>(tabIndex) is not Control pageRoot)
			return null;

		return FindItemListRecursive(pageRoot);
	}

	private ItemList? FindItemListRecursive(Node node)
	{
		foreach (var child in node.GetChildren())
		{
			if (child is ItemList itemList)
				return itemList;

			var nested = FindItemListRecursive(child);
			if (nested != null)
				return nested;
		}

		return null;
	}

	private List<CatalogEntry> LoadCategoryEntries(CategoryDef category, bool hideUiType4)
	{
		return _loader.ObjectCatalog
			.GetBySubDir(category.SubDir)
			.Where(o => o.Metadata != null)
			.Where(o => !hideUiType4 || o.Metadata!.WhichUiType != 4)
			.OrderBy(
				o => string.IsNullOrWhiteSpace(o.Metadata!.Name) ? o.WadName : o.Metadata.Name,
				StringComparer.OrdinalIgnoreCase)
			.Select(o => new CatalogEntry(o))
			.ToList();
	}
}
