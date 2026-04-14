using Godot;
using System.Collections.Generic;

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

public interface IParkTerrainRuntime
{
	Node3D SceneRoot { get; }

	int PlacePathTiles( IReadOnlyList<Vector2I> coords );
	int DestroyPlacedContentInRect( Vector2I a, Vector2I b );
	bool TryProjectMouseToTerrainTileWorld( Camera3D? camera, Vector2 mousePosition, out Vector2I mapCoord, out Vector3 worldCenter );
	bool TryGetTerrainTileWorldCenter( int tx, int ty, out Vector3 worldCenter );
}
