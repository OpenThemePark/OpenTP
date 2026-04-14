using Godot;

public sealed class GameUiContext
{
	public required Node Root { get; init; }
	public required LevelLoader Loader { get; init; }
	public required IGameClock Clock { get; init; }
	public required ILevelAnimationService Animations { get; init; }
	public required IParkTerrainRuntime Terrain { get; init; }
	public required ParkCamera? ParkCamera { get; init; }
	public required CamcorderCamera? CamcorderCamera { get; init; }
	public required float UiScale { get; init; }
}
