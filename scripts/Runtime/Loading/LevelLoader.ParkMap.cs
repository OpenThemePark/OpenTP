using Godot;

/// <summary>What the park map reads of a tile.</summary>
public partial class LevelLoader
{
	internal bool IsQueueTile( Vector2I tile ) => _terrainModule.IsQueueCell( tile );

	internal bool IsWaterOrWallTile( Vector2I tile ) => _terrainModule.IsWaterOrWall( tile ) && !IsOpenDeck( tile );
}
