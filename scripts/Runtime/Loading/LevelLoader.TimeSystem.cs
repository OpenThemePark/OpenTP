using Godot;

/// <summary>
/// Godot bridge for the in-game date/time display.
/// The current 5-second/day advancement is a placeholder; native clock scheduling is not yet connected.
/// </summary>
public partial class LevelLoader
{
	/// <summary>Game speed multiplier. 1.0 = normal, 2.0 = 2x speed, 0.5 = half speed.</summary>
	[Export]
	public float GameSpeedMultiplier
	{
		get => _clockModule.GameSpeedMultiplier;
		set => _clockModule.GameSpeedMultiplier = value;
	}

	/// <summary>Gets the current game day (0-indexed). Day 0 = first game day.</summary>
	public int CurrentGameDay => _clockModule.CurrentGameDay;

	/// <summary>Gets the fractional part of the current game day (0.0-1.0).</summary>
	public float CurrentDayFraction => _clockModule.CurrentDayFraction;

	/// <summary>Gets the total elapsed game time in days.</summary>
	public float TotalGameTime => _clockModule.TotalGameTime;

	/// <summary>
	/// Gets the human-readable date string.
	/// Native GameTime_Construct seeds the default funny-time origin to 2000-01-01 (Game.exe:0x00607e90).
	/// </summary>
	public string CurrentDateString => _clockModule.CurrentDateString;

	/// <summary>
	/// Gets the in-game time as a formatted string (e.g., "Day 5").
	/// </summary>
	public string CurrentTimeString => _clockModule.CurrentTimeString;

	/// <summary>Sets the game time to a specific day.</summary>
	public void SetGameDay( int day ) => _clockModule.SetGameDay( day );

	/// <summary>Resets the game time to day 0.</summary>
	public void ResetGameTime() => _clockModule.ResetGameTime();
}
