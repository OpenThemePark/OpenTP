using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public sealed partial class IncAttractDialog
{
	private int[] _catalogResearch = [];

	private void PopulateTabs(string? initialSubDir = null)
	{
		_catalogResearch = _loader.Visitors?.Research.Capture().Done ?? [];
		foreach (var child in _catalogTabStrip.GetChildren())
			child.QueueFree();

		_suppressTabChange = true;
		foreach (var child in _tabContainer.GetChildren())
		{
			_tabContainer.RemoveChild(child);
			child.QueueFree();
		}
		_suppressTabChange = false;
		_currentSelection = null;

		_tabEntries.Clear();
		_tabIndexBySubDir.Clear();
		_catalogTabButtons.Clear();

		int tabIndex = 0;

		foreach (var category in Categories)
		{
			var entries = LoadCategoryEntries(category);
			if (entries.Count == 0)
				continue;

			int currentTab = tabIndex;

			var tree = new Tree
			{
				Name                = category.Label,
				HideRoot            = true,
				SelectMode          = Tree.SelectModeEnum.Row,
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				SizeFlagsVertical   = SizeFlags.ExpandFill,
				Columns             = 3,
			};
			tree.SetColumnTitle(0, UiText.Line(276));
			tree.SetColumnTitle(1, UiText.Line(277));
			tree.SetColumnTitle(2, GameOptions.Language == GameLanguage.French ? "Qté" : "Qty");
			tree.SetColumnTitlesVisible(true);
			tree.SetColumnExpand(0, true);
			tree.SetColumnExpand(1, false);
			tree.SetColumnExpand(2, false);
			tree.SetColumnCustomMinimumWidth(1, _scale.I(70));
			tree.SetColumnCustomMinimumWidth(2, _scale.I(34));
			// Large lines, readable from the sofa and on a handheld.
			tree.AddThemeFontSizeOverride("font_size", _scale.I(11));
			tree.AddThemeFontSizeOverride("title_button_font_size", _scale.I(10));
			tree.AddThemeConstantOverride("v_separation", _scale.I(6));
			tree.AddThemeStyleboxOverride("panel", IncWindowSkin.Box(Colors.Black, _scale.I(5), 0));
			// Column titles as the blue blocks of the load and save window.
			var title = IncWindowSkin.Box(UiTheme.Color("catalogue/column_header"), _scale.I(4), _scale.I(4));
			title.SetBorderWidthAll(_scale.I(1));
			title.BorderColor = Colors.Black;
			foreach (var state in new[] { "title_button_normal", "title_button_hover", "title_button_pressed" })
				tree.AddThemeStyleboxOverride(state, title);
			tree.AddThemeColorOverride("title_button_color", Colors.White);

			var treeRoot = tree.CreateItem();
			for (int i = 0; i < entries.Count; i++)
			{
				var entry = entries[i];
				var metadata = entry.Definition.Metadata!;
				var name = entry.Title;
				var price = ParkCursorController.IsLandPurchaseDefinition(entry.Definition) ? _loader.LandCellPrice.ToString("N0")
					: metadata.Upgrades.Length > 0 ? metadata.Upgrades[0].CostOfUpgrade.ToString("N0") : "N/A";

				var item = tree.CreateItem(treeRoot);
				item.SetText(0, name);
				if (entry.Tickets == 0 && metadata.ResearchGroup != 0 &&
					OpenTP.GameFolders.TitleOfLevel(_loader.CurrentLevel) == OpenTP.GameTitle.Inc &&
					UiText.ObjectSign(metadata.Id)?.Replace('\n', ' ') is { Length: > 0 } sign && sign != name)
					item.SetTooltipText(0, sign);
				item.SetText(1, entry.Tickets > 0 ? $"{entry.Tickets} ticket{(entry.Tickets == 1 ? "" : "s")}" : price);
				// Mystery rides stand out: their name and price in tickets.
				for (int column = 0; entry.Tickets > 0 && column < 2; column++)
					item.SetCustomColor(column, UiTheme.Color("catalogue/mystery"));
				int owned = Owned(entry.Definition);
				item.SetText(2, owned > 0 ? "✔" : "");
				item.SetCustomColor(2, UiTheme.Color( "catalogue/set_custom_color_2" ));
				item.SetTooltipText(2, owned.ToString());
				item.SetMetadata(0, i);
				AddDesignLines(tree, item, i, metadata.Id);
			}

			tree.ItemSelected += () =>
			{
				if (_suppressSelectionChange) return;

				var selected = tree.GetSelected();
				if (selected == null) return;

				int idx = (int)selected.GetMetadata(0);
				_selectedDesign = selected.GetMetadata(1).VariantType == Variant.Type.String ? (string)selected.GetMetadata(1) : null;
				if (_tabEntries.TryGetValue(currentTab, out var list) && idx >= 0 && idx < list.Count)
				{
					_currentSelection = list[idx];
					TryShowEntryPreview(_currentSelection);
				}
			};

			var pageMargin = new MarginContainer { Name = category.Label };
			pageMargin.AddChild(tree);
			_tabContainer.AddChild(pageMargin);

			_tabEntries[currentTab] = entries;
			_tabIndexBySubDir[category.SubDir] = currentTab;
			_tabContainer.SetTabTitle(currentTab, category.Label);
			_catalogTabStrip.AddChild(IncWindowSkin.Folder(CreateCatalogTabButton(category, currentTab), _scale.F(1)));
			tabIndex++;
		}

		if (tabIndex == 0)
		{
			_catalogLevel = _loader.CurrentLevel;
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
		if (!_catalogBuilt) return true;
		// The same dialog can be reopened after completion or loading another save.
		if (!_catalogResearch.SequenceEqual(_loader.Visitors?.Research.Capture().Done ?? [])) return true;
		if (!string.Equals(_catalogLevel, _loader.CurrentLevel, StringComparison.OrdinalIgnoreCase)) return true;
		return false;
	}

	private void RefreshOpenDialog()
	{
		if (!_panel.Visible) return;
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

	private IncMd2Button CreateCatalogTabButton(CategoryDef category, int tabIndex)
	{
		// Tab MD2 files use a 6-state filmstrip; state 0=normal, 2=hover, 4=active, 5=active+hover.
		var tabSize = _scale.V( 60, 60 );
		var button  = IncMd2Button.CreateFromMd2(
			_loader,
			md2File:  $"{category.TabTexture}.MD2",
			size:     tabSize,
			tooltip:  category.Label,
			sound:    UiSoundPlayer.UiSound.Select );
		button.Name = category.Label;

		button.Pressed += () =>
		{
			if (_tabContainer.CurrentTab == tabIndex)
			{
				UpdateCatalogTabButtons(tabIndex);
				return;
			}

			_suppressTabChange = true;
			_tabContainer.CurrentTab = tabIndex;
			_suppressTabChange = false;
			UpdateCatalogTabButtons(tabIndex);
			ShowFirstEntryForTab(tabIndex);
		};

		_catalogTabButtons[tabIndex] = button;
		return button;
	}

	/// <summary>How many of an object stand in the park.</summary>
	private int Owned(IGameObject definition)
		=> _loader.PlacedAttractions().Count(root => root.GetMeta("dbg_catalog_id", "").AsString() == definition.Id);

	private void UpdateCatalogTabButtons(int activeTab)
	{
		// "Buy Ride", "Buy Sideshow", ... after the chosen category.
		var chosen = _catalogTabButtons.TryGetValue(activeTab, out var tab) ? tab.Name.ToString() : "";
		int caption = chosen switch { "Showcase" => 273, "Shops" => 272, "Facilities" => 275, "Features" => 274, _ => 271 };
		_titleLabel.Text = UiText.Line(caption);

		foreach (var pair in _catalogTabButtons)
		{
			pair.Value.SetActive(pair.Key == activeTab);
			IncWindowSkin.Select(pair.Value, pair.Key == activeTab, _scale.F(1));
		}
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
				if (GetTreeForTab(tabIndex) is Tree tree)
				{
					var first = tree.GetRoot()?.GetFirstChild();
					if (first != null)
						tree.SetSelected(first, 0);
				}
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

	private Tree? GetTreeForTab(int tabIndex)
	{
		if (_tabContainer.GetChildOrNull<Control>(tabIndex) is not Control pageRoot)
			return null;
		return FindTreeRecursive(pageRoot);
	}

	private static Tree? FindTreeRecursive(Node node)
	{
		foreach (var child in node.GetChildren())
		{
			if (child is Tree t) return t;
			var nested = FindTreeRecursive(child);
			if (nested != null) return nested;
		}
		return null;
	}

	private List<CatalogEntry> LoadCategoryEntries(CategoryDef category)
	{
		var box = _loader.ObjectCatalog.Get("rides/mystery");
		return _loader.ObjectCatalog.GetBySubDir(category.SubDir)
			// "Buy Land" is marked hidden in its SAM (WhichUIType 4) but is picked here.
			.Where(o => ParkCursorController.IsLandPurchaseDefinition(o) || LobbyProgress.InCatalogue(o, _loader))
			.Select(o => (Item: o, Cost: LobbyProgress.TicketPrice(o)))
			.Where(x => x.Cost == 0 || (box != null && x.Item.Category == ObjectCategory.Ride))
			// What still needs research is not for sale yet.
			.Where(x => x.Item.Metadata is not { } info || _loader.Visitors?.IsAvailable(info) != false)
			.Select(x => new CatalogEntry(x.Item, x.Cost, x.Cost > 0 ? box! : x.Item))
			.OrderByDescending(entry => entry.Tickets)
			.ThenBy(entry => entry.Title, StringComparer.OrdinalIgnoreCase)
			.ToList();
	}
}
