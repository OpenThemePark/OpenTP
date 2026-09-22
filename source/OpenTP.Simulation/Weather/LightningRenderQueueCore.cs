namespace OpenTP.Simulation.Weather;

public sealed class LightningRenderQueueEntry
{
	public WeatherVector3 StartAt0000 { get; set; }
	public WeatherVector3 EndAt000c { get; set; }
	public WeatherVector3 DirectionAt0018 { get; set; }
	public int LifetimeMillisecondsAt0024 { get; set; }
	public int UnwrittenAt0028 { get; set; }
	public uint VisualSeedAt002c { get; set; }
}

public sealed class LightningRenderQueueState
{
	public const int Capacity = 16;

	public LightningRenderQueueState()
	{
		for ( int index = 0; index < Entries.Length; index++ )
			Entries[index] = new LightningRenderQueueEntry();
	}

	public LightningRenderQueueEntry[] Entries { get; } = new LightningRenderQueueEntry[Capacity];
	public int RendererInitializationFlagAt0004 { get; set; }
	public int CountAt3308 { get; set; }
	public int FrameDeltaMillisecondsAt9d9c { get; set; }
	public int CurrentQueueIndexAt9da0 { get; set; }
	public uint VisualSeedAtA198 { get; set; }
	public int VisualColorAtA19c { get; set; }
	public int VisualModeAtA1a0 { get; set; }
}

public interface ILightningRenderQueueEnvironment
{
	uint ReadTimestampCounterLow007070a0();
}

/// <summary>Exact lightning-bolt queue producer at Game.exe:006edc50-006edd7e.</summary>
public static class LightningRenderQueueCore
{
	public static int Enqueue(
		LightningRenderQueueState state,
		WeatherLightningGeometry geometry,
		int lifetimeMilliseconds,
		int generateVisualSeed,
		ILightningRenderQueueEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		int index = state.CountAt3308;
		if ( index >= LightningRenderQueueState.Capacity )
			return 1;

		LightningRenderQueueEntry entry = state.Entries[index];
		entry.StartAt0000 = geometry.First;
		entry.EndAt000c = geometry.Second;
		entry.LifetimeMillisecondsAt0024 = lifetimeMilliseconds;
		entry.VisualSeedAt002c = generateVisualSeed == 0
			? 0u
			: environment.ReadTimestampCounterLow007070a0() | 1u;

		float directionX = (float)((double)geometry.First.X - geometry.Second.X);
		float directionY = (float)((double)geometry.First.Y - geometry.Second.Y);
		float directionZ = (float)((double)geometry.First.Z - geometry.Second.Z);
		double squaredZ = (double)directionZ * directionZ;
		double squaredY = (double)directionY * directionY;
		double squaredX = (double)directionX * directionX;
		double length = Math.Sqrt((squaredZ + squaredY) + squaredX);
		if ( length != 0.0 )
		{
			double inverseLength = 1.0 / length;
			directionX = (float)(directionX * inverseLength);
			directionY = (float)(directionY * inverseLength);
			directionZ = (float)(directionZ * inverseLength);
		}
		entry.DirectionAt0018 = new WeatherVector3( directionX, directionY, directionZ );
		state.CountAt3308 = unchecked(state.CountAt3308 + 1);
		return 1;
	}
}
