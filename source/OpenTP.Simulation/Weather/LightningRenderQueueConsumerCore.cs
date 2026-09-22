namespace OpenTP.Simulation.Weather;

public interface ILightningRenderQueueConsumerEnvironment
{
	bool PrepareRenderer006ec3a0();
	uint ReadTimestampCounterLow007070a0();
	uint NextCrtRand00870d38();
	int ConvertVisualBrightnessAdjustmentWithX87( int signedLifetimeRemainder, bool highRange );
	bool RenderLightningSegment006ec260( WeatherVector3 end, WeatherVector3 start );
}

/// <summary>
/// Exact queue-consumer control flow at Game.exe:006ec4c0-006ec64d.
/// The x87 brightness conversion and final renderer call remain explicit boundaries.
/// </summary>
public static class LightningRenderQueueConsumerCore
{
	public static int Tick( LightningRenderQueueState state, ILightningRenderQueueConsumerEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		if ( state.RendererInitializationFlagAt0004 != 0 && !environment.PrepareRenderer006ec3a0() )
			return 0;

		for ( int index = state.CountAt3308 - 1; index >= 0; index-- )
		{
			LightningRenderQueueEntry entry = state.Entries[index];
			entry.LifetimeMillisecondsAt0024 = unchecked(
				entry.LifetimeMillisecondsAt0024 - state.FrameDeltaMillisecondsAt9d9c );
			if ( entry.LifetimeMillisecondsAt0024 <= 0 )
			{
				int lastIndex = unchecked(state.CountAt3308 - 1);
				state.CountAt3308 = lastIndex;
				if ( index != lastIndex )
					CopyEntry( state.Entries[lastIndex], entry );
				continue;
			}

			state.CurrentQueueIndexAt9da0 = index;
			if ( entry.VisualSeedAt002c == 0 )
			{
				state.VisualSeedAtA198 = environment.ReadTimestampCounterLow007070a0();
				state.VisualColorAtA19c = -1;
				state.VisualModeAtA1a0 = 0;
			}
			else
			{
				state.VisualSeedAtA198 = entry.VisualSeedAt002c;
				int signedRemainder = entry.LifetimeMillisecondsAt0024 % 500;
				bool highRange = (float)signedRemainder * 0.002f >= 0.9f;
				int adjustment = environment.ConvertVisualBrightnessAdjustmentWithX87( signedRemainder, highRange );
				int baseBrightness = highRange ? 0xff : 0xc0;
				uint brightness = unchecked((uint)(baseBrightness - adjustment +
					(int)(environment.NextCrtRand00870d38() & 0x3f)));
				state.VisualModeAtA1a0 = 4;
				state.VisualColorAtA19c = unchecked((int)PackColor( brightness ));
			}

			if ( !environment.RenderLightningSegment006ec260( entry.EndAt000c, entry.StartAt0000 ) )
				return 0;
		}

		return 1;
	}

	private static uint PackColor( uint brightness ) => unchecked(
		(((brightness | 0xffffff00u) << 8) | brightness) << 8 | brightness );

	private static void CopyEntry( LightningRenderQueueEntry source, LightningRenderQueueEntry destination )
	{
		destination.StartAt0000 = source.StartAt0000;
		destination.EndAt000c = source.EndAt000c;
		destination.DirectionAt0018 = source.DirectionAt0018;
		destination.LifetimeMillisecondsAt0024 = source.LifetimeMillisecondsAt0024;
		destination.UnwrittenAt0028 = source.UnwrittenAt0028;
		destination.VisualSeedAt002c = source.VisualSeedAt002c;
	}
}
