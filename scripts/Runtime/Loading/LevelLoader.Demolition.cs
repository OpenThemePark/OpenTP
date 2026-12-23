using Godot;

public partial class LevelLoader
{
    internal void DemolishPlacedObject(Node3D root, int effect, int tiles)
    {
        var position = root.GlobalPosition;
        root.Hide();
        root.ProcessMode = ProcessModeEnum.Disabled;
        ReleaseCatalogPreviewNode(root);
        root.QueueFree();

        // The burst belongs to the level so it outlives the removed object.
        RseParticles.Demolish(this, position, effect, Mathf.Clamp(Mathf.Sqrt(tiles) * 2f, 1.5f, 14f));
    }
}
