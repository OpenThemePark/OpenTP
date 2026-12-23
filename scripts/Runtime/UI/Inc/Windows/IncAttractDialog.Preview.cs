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
			var definition = entry.Definition;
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
		_selectedNameLabel.Text = entry.Definition.DisplayName;

		_shapePreview.SetShape(metadata.Shape);
		UpdateStats(entry.Definition);

		ReleasePreviewChildren();
		SyncPreviewViewportUpdateMode();
	}

	private void ShowEntryPreview(CatalogEntry entry)
	{
		var previewNode = _loader.BuildCatalogPreviewNode(entry.Definition.SubDir, entry.Definition.WadName);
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

		_selectedNameLabel.Text = entry.Definition.DisplayName;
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

		_ownedValueLabel.Text = "0";
	}

	private void ClearStats()
	{
		_excitementBar.SetValue(0f);
		_reliabilityBar.SetValue(0f);
		_lifespanBar.SetValue(0f);
		_capacityValueLabel.Text = "—";
		_ownedValueLabel.Text = "—";
	}

	private void OnPlacePressed()
	{
		if (_currentSelection == null) return;
		if (CanPlace?.Invoke(_currentSelection.Definition) == false)
		{
			UiSoundPlayer.Play(UiSoundPlayer.UiSound.Error); // cat_ui sound 0x1d
			return;
		}
		GD.Print($"[IncAttractDialog] Place request for {_currentSelection.Definition.DisplayName}");
		CloseDialog();
		PlaceRequested?.Invoke(_currentSelection.Definition);
	}

	private void FrameWindowBackdrop(Node3D backdropNode)
		=> UiViewportHelper.FrameToMeshBounds(_windowViewport, _windowBackdropCamera, backdropNode);

	private void SyncWindowBackdropViewport()
		=> UiViewportHelper.SyncViewportToControl(_panel, _windowViewport, _windowBackdropCamera, _windowBackdropNode);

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
