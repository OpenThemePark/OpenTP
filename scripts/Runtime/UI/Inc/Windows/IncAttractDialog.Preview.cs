using Godot;
using System;
using System.Collections.Generic;

public sealed partial class IncAttractDialog
{
	private void TryShowEntryPreview(CatalogEntry entry)
	{
		try
		{
			ShowEntryPreview(entry);
		}
		catch (Exception ex)
		{
			GD.PrintErr($"[IncAttractDialog] Preview failed for {entry.Definition.SubDir}/{entry.Definition.WadName}: {ex.Message}");
			ShowPreviewError(entry, ex.Message);
		}
	}

	private void ShowEntryPreview(CatalogEntry entry)
	{
		var metadata = entry.Definition.Metadata!;
		_currentSelection = entry;
		_selectedNameLabel.Text = entry.Definition.DisplayName;

		_shapePreview.SetShape(metadata.Shape);

		foreach (var child in _previewPivot.GetChildren())
			child.QueueFree();

		var previewNode = _loader.BuildCatalogPreviewNode(entry.Definition.SubDir, entry.Definition.WadName);
		_previewPivot.AddChild(previewNode);
		_previewPivot.Rotation = Vector3.Zero;
		_currentPreviewNode = previewNode;

		if (!TryFramePreview(previewNode))
			_selectedMetaLabel.Text += "  |  no renderable mesh";

		_emptyPreviewLabel.Visible = false;
	}

	private void ShowPreviewError(CatalogEntry entry, string reason)
	{
		foreach (var child in _previewPivot.GetChildren())
			child.QueueFree();

		var metadata = entry.Definition.Metadata;
		_selectedNameLabel.Text = entry.Definition.DisplayName;
		_currentPreviewNode = null;
		_shapePreview.SetShape(string.Empty);

		_emptyPreviewLabel.Text = $"Preview unavailable: {reason}";
		_emptyPreviewLabel.Visible = true;
	}

	private void ClearPreview()
	{
		foreach (var child in _previewPivot.GetChildren())
			child.QueueFree();

		_selectedNameLabel.Text = "Select an item";
		_currentPreviewNode = null;
		_shapePreview.SetShape(string.Empty);

		_emptyPreviewLabel.Text = "Choose an attraction to preview it here.";
		_emptyPreviewLabel.Visible = true;
	}

	private void OnPlacePressed()
	{
		if (_currentSelection == null)
			return;

		GD.Print($"[IncAttractDialog] Place request for {_currentSelection.Definition.DisplayName}");
		CloseDialog();
		PlaceRequested?.Invoke(_currentSelection.Definition);
	}

	private void FrameWindowBackdrop(Node3D backdropNode)
	{
		if (!TryGetMergedMeshBounds(backdropNode, out var merged))
			return;

		var center = merged.Position + merged.Size * 0.5f;
		backdropNode.Position = -center;

		float halfWidth = Mathf.Max(merged.Size.X * 0.5f, 1f);
		float halfHeight = Mathf.Max(merged.Size.Y * 0.5f, 1f);
		float halfDepth = Mathf.Max(merged.Size.Z * 0.5f, 1f);
		float aspect = _windowViewport.Size.Y > 0
			? Mathf.Max(1f, (float)_windowViewport.Size.X / _windowViewport.Size.Y)
			: 1f;
		float verticalFov = Mathf.DegToRad(_windowBackdropCamera.Fov);
		float horizontalFov = 2f * Mathf.Atan(Mathf.Tan(verticalFov * 0.5f) * aspect);
		float distanceForHeight = halfHeight / Mathf.Tan(verticalFov * 0.5f);
		float distanceForWidth = halfWidth / Mathf.Tan(horizontalFov * 0.5f);
		float distance = Mathf.Max(distanceForHeight, distanceForWidth);
		distance = (distance + halfDepth) * 1.05f;

		_windowBackdropCamera.Position = new Vector3(0f, 0f, distance);
		_windowBackdropCamera.LookAt(Vector3.Zero, Vector3.Up);
	}

	private void SyncWindowBackdropViewport()
	{
		if (_panel == null || _windowViewport == null)
			return;

		var size = _panel.Size;
		int width = Mathf.Max(1, Mathf.RoundToInt(size.X));
		int height = Mathf.Max(1, Mathf.RoundToInt(size.Y));
		_windowViewport.Size = new Vector2I(width, height);

		if (_windowBackdropNode != null && GodotObject.IsInstanceValid(_windowBackdropNode))
			FrameWindowBackdrop(_windowBackdropNode);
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

		_previewCamera.Position = new Vector3(0f, radius * 2.0f, radius * 2.0f);
		_previewCamera.LookAt(Vector3.Zero, Vector3.Up);

		_emptyPreviewLabel.Visible = false;
		return true;
	}

	private static bool TryGetMergedMeshBounds(Node3D root, out Aabb merged)
	{
		bool found = false;
		merged = default;
		var rootInverse = root.Transform.AffineInverse();

		foreach (var mesh in EnumerateMeshInstances(root))
		{
			var localTransform = rootInverse * mesh.Transform;
			var aabb = TransformAabb(localTransform, mesh.GetAabb());
			merged = found ? merged.Merge(aabb) : aabb;
			found = true;
		}

		return found;
	}

	private static Aabb TransformAabb(Transform3D t, Aabb local)
	{
		Vector3 min = local.Position;
		Vector3 max = local.End;

		var corners = new[]
		{
			t * new Vector3(min.X, min.Y, min.Z),
			t * new Vector3(max.X, min.Y, min.Z),
			t * new Vector3(min.X, max.Y, min.Z),
			t * new Vector3(max.X, max.Y, min.Z),
			t * new Vector3(min.X, min.Y, max.Z),
			t * new Vector3(max.X, min.Y, max.Z),
			t * new Vector3(min.X, max.Y, max.Z),
			t * new Vector3(max.X, max.Y, max.Z),
		};

		var wMin = corners[0];
		var wMax = corners[0];

		for (int i = 1; i < corners.Length; i++)
		{
			wMin = wMin.Min(corners[i]);
			wMax = wMax.Max(corners[i]);
		}

		return new Aabb(wMin, wMax - wMin);
	}

	private static IEnumerable<MeshInstance3D> EnumerateMeshInstances(Node node)
	{
		foreach (var child in node.GetChildren())
		{
			if (child is MeshInstance3D m)
				yield return m;

			foreach (var nested in EnumerateMeshInstances(child))
				yield return nested;
		}
	}
}
