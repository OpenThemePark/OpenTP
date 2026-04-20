using Godot;
using System.Collections.Generic;

public enum TerrainPathTileKind
{
	Normal,
	Queue,
}

[System.Flags]
public enum TerrainPathConnectionFlags
{
	None = 0,
	North = 1 << 0,
	West = 1 << 1,
	South = 1 << 2,
	East = 1 << 3,
}

public readonly record struct TerrainPathPlacement(
	Vector2I Coord,
	TerrainPathTileKind Kind = TerrainPathTileKind.Normal,
	TerrainPathConnectionFlags ExtraConnections = TerrainPathConnectionFlags.None );

public interface IGameClock
{
	float GameSpeedMultiplier { get; set; }
	int CurrentGameDay { get; }
	float CurrentDayFraction { get; }
	float TotalGameTime { get; }
	string CurrentTimeString { get; }
	string CurrentDateString { get; }

	void SetGameDay( int day );
	void ResetGameTime();
}

public interface ILevelAnimationService
{
	void TriggerObstacleAnimation( Node3D obstacleNode );
	void PlayAnimation( Node metadataNode );
	void StopAnimation( Node metadataNode );
	bool IsAnimationPlaying( Node metadataNode );
	bool CanControlAnimation( Node metadataNode );
	bool HasAnimationsUnder( Node root );
	bool AreAnyAnimationsPlayingUnder( Node root );
	void SetAnimationsPlayingUnder( Node root, bool isPlaying );
	void SeekAnimation( Node metadataNode, float fraction );
	void SeekAnimationBatch( List<(Node MetadataNode, float Fraction)> parts );
}

public readonly record struct DestroyPlacedContentResult( int PathsRemoved, int ObjectsRemoved, int ObjectTilesCleared )
{
	public int TotalRemoved => PathsRemoved + ObjectTilesCleared;
	public bool RemovedAnyPaths => PathsRemoved > 0;
	public bool RemovedAnyObjects => ObjectsRemoved > 0;
}

public interface IParkTerrainRuntime
{
	Node3D SceneRoot { get; }

	bool CanPlaceObject( TpiObjectInfo obj, int tileX, int tileY );
	bool PlaceObjectFootprint( TpiObjectInfo obj, int tileX, int tileY );
	void RegisterPlacedObject( Node3D root, TpiObjectInfo obj, int tileX, int tileY );
	bool CanPlacePathTiles( IReadOnlyList<Vector2I> coords );
	int PlacePathTiles( IReadOnlyList<Vector2I> coords );
	int PlacePathTiles( IReadOnlyList<TerrainPathPlacement> placements );
	DestroyPlacedContentResult DestroyPlacedContentInRect( Vector2I a, Vector2I b );
	bool CanPurchaseLandInRect( Vector2I a, Vector2I b );
	int PurchaseLandInRect( Vector2I a, Vector2I b );
	bool TryProjectMouseToTerrainTileWorld( Camera3D? camera, Vector2 mousePosition, out Vector2I mapCoord, out Vector3 worldCenter );
	bool TryGetTerrainTileWorldCenter( int tx, int ty, out Vector3 worldCenter );
}
