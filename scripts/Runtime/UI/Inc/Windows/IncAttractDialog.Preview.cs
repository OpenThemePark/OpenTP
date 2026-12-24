using Godot;
using System;

public sealed partial class IncAttractDialog
{
	// Only the latest selection is shown; earlier builds still finish into the cache.
	private int _previewRequest;

	private async void TryShowEntryPreview(CatalogEntry entry)
	{
		int request = ++_previewRequest;
		try
		{
			ShowEntryDetails(entry);
			var definition = entry.Preview;
			// The preview stays black until the model is ready.
			_emptyPreviewLabel.Visible = false;
			await _loader.PrepareCatalogPreviewAsync(definition.SubDir, definition.WadName);
			if (request != _previewRequest || !IsInstanceValid(this)) return;
			ShowEntryPreview(entry);
		}
		catch (Exception ex)
		{
			if (request != _previewRequest) return;
			GD.PrintErr($"[IncAttractDialog] Preview failed for {entry.Definition.SubDir}/{entry.Definition.WadName}: {ex.Message}");
			ShowPreviewError(entry, ex.Message);
		}
	}

	private void ShowEntryDetails(CatalogEntry entry)
	{
		var metadata = entry.Definition.Metadata!;
		_currentSelection = entry;
		_selectedNameLabel.Text = entry.Title;

		_shapePreview.SetShape(entry.Tickets > 0 ? string.Empty : metadata.Shape);
		if (entry.Tickets > 0) ClearStats();
		else UpdateStats(entry.Definition);
		UpdateTicketButton();

		bool hidden = entry.Tickets > 0;
		var description = hidden || metadata.RideTypeStringIndex <= 0 ? "" : UiText.Letter("OBJECT_DESC", metadata.RideTypeStringIndex);
		_description.Text = description;
		var weather = metadata.Weather;
		_weather[0].Visible = !hidden && (weather.ClosedDuringRain || weather.RainPercentage < 100);
		_weather[1].Visible = !hidden && (weather.ClosedDuringSnow || weather.SnowPercentage < 100);
		_weather[2].Visible = !hidden && weather.StormPercentage < 100;

		ReleasePreviewChildren();
		SyncPreviewViewportUpdateMode();
	}

	private void ShowEntryPreview(CatalogEntry entry)
	{
		var previewNode = _loader.BuildCatalogPreviewNode(entry.Preview.SubDir, entry.Preview.WadName);
		_previewPivot.AddChild(previewNode);
		_previewPivot.Rotation = Vector3.Zero;
		_currentPreviewNode = previewNode;

		_emptyPreviewLabel.Text = "Preview unavailable.";
		_emptyPreviewLabel.Visible = !TryFramePreview(previewNode);
		SyncPreviewViewportUpdateMode();
	}

	private void ShowPreviewError(CatalogEntry entry, string reason)
	{
		ReleasePreviewChildren();

		_selectedNameLabel.Text = entry.Title;
		_currentPreviewNode = null;
		_shapePreview.SetShape(string.Empty);

		_emptyPreviewLabel.Text = $"Preview unavailable: {reason}";
		_emptyPreviewLabel.Visible = true;
	}

	private void ClearPreview()
	{
		_previewRequest++;
		ReleasePreviewChildren();

		_selectedNameLabel.Text = "Select an item";
		_currentPreviewNode = null;
		_shapePreview.SetShape(string.Empty);
		ClearStats();

		_emptyPreviewLabel.Text = "Choose an attraction to preview it here.";
		_emptyPreviewLabel.Visible = true;
	}

	private void ReleasePreviewChildren()
	{
		foreach (var child in _previewPivot.GetChildren())
		{
			if (child is Node3D previewChild)
				_loader.ReleaseCatalogPreviewNode(previewChild);
			child.QueueFree();
		}

		_currentPreviewNode = null;
	}

	private void UpdateStats(IGameObject obj)
	{
		var meta = obj.Metadata;
		if (meta == null) { ClearStats(); return; }

		_excitementBar.SetValue(meta.Usage.ExcitementLevel / 100f);
		_capacityValueLabel.Text = meta.Usage.MaxCapacity > 0 ? meta.Usage.MaxCapacity.ToString() : "—";

		float wearRate = meta.Upgrades.Length > 0 ? meta.Upgrades[0].WearRate : 0;
		_reliabilityBar.SetValue(Mathf.Clamp(1f - wearRate / 8f, 0f, 1f));
		_lifespanBar.SetValue(Mathf.Clamp(meta.WorkingLife / 800f, 0f, 1f));

		_ownedValueLabel.Text = Owned(obj).ToString();
	}

	private void ClearStats()
	{
		_excitementBar.SetValue(0f);
		_reliabilityBar.SetValue(0f);
		_lifespanBar.SetValue(0f);
		_capacityValueLabel.Text = "—";
		_ownedValueLabel.Text = "—";
	}

	private void UpdateTicketButton()
	{
		_shownBalance = LobbyProgress.GoldenTickets;
		UpdateDesignButton();
		int cost = _currentSelection?.Tickets ?? 0;
		_placeButton.Visible = cost == 0;
		_revealButton.Visible = cost > 0;
		if (cost == 0) return;
		int balance = _shownBalance;
		_revealButton.Disabled = balance < cost;
		_revealButton.Text = French
			? $"Débloquer · {cost} ticket{(cost == 1 ? "" : "s")} d’or ({balance} en poche)"
			: $"Unlock · {cost} golden ticket{(cost == 1 ? "" : "s")} ({balance} owned)";
	}

	private void RevealRide()
	{
		if (_currentSelection is not { Tickets: > 0 } entry ||
		    _loader.ObjectCatalog.Get(entry.Definition.Id) != entry.Definition ||
		    !LobbyProgress.TryReveal(entry.Definition)) return;

		UiSoundPlayer.Play(UiSoundPlayer.UiSound.GoldTicket);
		PopulateTabs("rides");
		int tab = _tabContainer.CurrentTab;
		int index = _tabEntries[tab].FindIndex(e => e.Definition == entry.Definition);
		if (index >= 0 && GetTreeForTab(tab) is Tree tree)
		{
			tree.SetSelected(tree.GetRoot().GetChild(index), 0);
			tree.ScrollToItem(tree.GetSelected());
		}
	}

	private void OnPlacePressed()
	{
		if (_currentSelection == null || _currentSelection.Tickets > 0) return;
		if (CanPlace?.Invoke(_currentSelection.Definition) == false)
		{
			UiSoundPlayer.Play(UiSoundPlayer.UiSound.Error); // cat_ui sound 0x1d
			return;
		}
		GD.Print($"[IncAttractDialog] Place request for {_currentSelection.Definition.DisplayName}");
		CloseDialog();
		_loader.ChosenCoasterDesign = SelectedDesign;
		PlaceRequested?.Invoke(_currentSelection.Definition);
	}

	private bool TryFramePreview(Node3D previewNode)
	{
		if (!LevelLoader.TryGetCachedPreviewBounds(previewNode, out var merged) &&
			!TryGetMergedMeshBounds(previewNode, out merged))
		{
			_emptyPreviewLabel.Visible = true;
			return false;
		}

		var center = merged.Position + merged.Size * 0.5f;
		previewNode.Position = -center;

		float radius = Mathf.Max(
			Mathf.Max(merged.Size.X, merged.Size.Y),
			Mathf.Max(merged.Size.Z, 1f));

		_previewCamera.LookAtFromPosition(
			new Vector3(0f, radius * 2.0f, radius * 2.0f),
			Vector3.Zero,
			Vector3.Up);
		UiViewportHelper.QueueViewportRender(_previewViewport);

		_emptyPreviewLabel.Visible = false;
		return true;
	}

	private static bool TryGetMergedMeshBounds(Node3D root, out Aabb merged)
		=> UiViewportHelper.TryGetMergedMeshBounds(root, out merged);
}
