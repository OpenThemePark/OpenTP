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

public readonly record struct DestroyedPlacedObject( string SimulationId, TpiObjectInfo Metadata );

public readonly record struct DestroyPlacedContentResult(
	int PathsRemoved,
	int ObjectsRemoved,
	int ObjectTilesCleared,
	IReadOnlyList<DestroyedPlacedObject>? RemovedObjectDetails = null,
	IReadOnlyList<DemolishedAttraction>? Demolished = null )
{
	public int TotalRemoved => PathsRemoved + ObjectTilesCleared;
	public bool RemovedAnyPaths => PathsRemoved > 0;
	public bool RemovedAnyObjects => ObjectsRemoved > 0;
}

public interface IParkTerrainRuntime
{
	Node3D SceneRoot { get; }

	/// <summary>Tiles an obstacle holds: nothing can be built there.</summary>
	void SetObstacleTiles( string obstacle, IEnumerable<Vector2I> tiles );
	bool CanPlaceObject( TpiObjectInfo obj, int tileX, int tileY );
	bool PlaceObjectFootprint( TpiObjectInfo obj, int tileX, int tileY );
	void RegisterPlacedObject( Node3D root, TpiObjectInfo obj, int tileX, int tileY );
	/// <summary>The quarter turns a placed object stands at, or null if it was not placed on the grid.</summary>
	int? PlacedTurns( Node3D root );
	bool CanPlacePathTiles( IReadOnlyList<Vector2I> coords );
	int PlacePathTiles( IReadOnlyList<Vector2I> coords );
	/// <summary>Tiles of this stroke that are not paths yet.</summary>
	bool CanStandStaff( Vector2I coord );
	bool CanReserve( IReadOnlyList<Vector2I> cells );
	void Reserve( Vector2I anchor, IReadOnlyList<Vector2I> cells );
	int CountNewPathTiles( IReadOnlyList<Vector2I> coords );
	/// <summary>Queue tiles a stroke from the queue's end would add.</summary>
	int CountQueueCells( Vector2I ride, IReadOnlyList<Vector2I> stroke );
	int PlacePathTiles( IReadOnlyList<TerrainPathPlacement> placements );
	bool StartQueue( Vector2I ride, Vector2I cell, Vector2I entrance, Vector2I? exit );
	Vector2I? QueueEnd( Vector2I ride );
	Vector2I? RideExit( Vector2I ride );
	Vector2I? UnfinishedQueueAt( Vector2I tile );
	bool IsQueueConnected( Vector2I ride );
	IEnumerable<(Node3D Root, bool Connected)> QueuedRides();
	IEnumerable<(Vector2I Ride, Vector2I Tile)> UnfinishedQueues();
	IEnumerable<(Vector2I Ride, Vector2I Tile)> UnconnectedExits();
	QueueLayResult PlanQueue( Vector2I ride, IReadOnlyList<Vector2I> stroke );
	QueueLayResult LayQueue( Vector2I ride, IReadOnlyList<Vector2I> stroke );
	bool TryConnectQueues( IReadOnlyCollection<Vector2I> newPaths, ICollection<Vector2I>? unjoined = null );
	bool JoinsOtherPath( IReadOnlyCollection<Vector2I> tiles );
	bool IsNormalPath( Vector2I coord );

	/// <summary>River, lake or wall in base.map: not walked on.</summary>
	bool IsWaterOrWall( Vector2I coord );
	DestroyPlacedContentResult DestroyPlacedContentInRect( Vector2I a, Vector2I b );
	IReadOnlyList<Vector2I> DemolitionExtras( Vector2I a, Vector2I b );
	bool TryGetObjectTop( Vector2I tile, out float worldY );
	bool TryProjectMouseToTerrainTileWorld( Camera3D? camera, Vector2 mousePosition, out Vector2I mapCoord, out Vector3 worldCenter );
	bool TryGetTerrainTileWorldCenter( int tx, int ty, out Vector3 worldCenter );
}
