namespace OpenTP.Simulation.Weather;

public sealed class LightningBranchGeneratorState
{
	public const int MaximumSupportedDepth = 16;

	public LightningBranchGeneratorState()
	{
		DirectionsAt3020 = new WeatherVector3[MaximumSupportedDepth];
		PrimitiveCountsAt9da4 = new int[MaximumSupportedDepth];
	}

	public float BaseThresholdAtA180 { get; set; }
	public float RandomAmplitudeAtA184 { get; set; }
	public int CurrentDepthAtA188 { get; set; }
	public int MaximumDepthAtA1a0 { get; set; }
	public int CurrentDirectionIndexAt9da0 { get; set; }
	public uint VisualSeedAtA198 { get; set; }
	public float PointScaleAt3310 { get; set; }
	public WeatherVector3[] DirectionsAt3020 { get; }
	public int[] PrimitiveCountsAt9da4 { get; }
}

public interface ILightningBranchGeneratorEnvironment
{
	bool EmitPrimitive006eaf60( WeatherVector3? start, WeatherVector3 end );
}

/// <summary>Exact recursive visual-segment generator at Game.exe:006ebd10-006ec148.</summary>
public static class LightningBranchGeneratorCore
{
	public static int Generate(
		LightningBranchGeneratorState state,
		WeatherVector3 first,
		WeatherVector3 second,
		ILightningBranchGeneratorEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		uint visualSeed = state.VisualSeedAtA198;
		WeatherVector3 point = LightningBranchPointCore.Generate(
			second, first, state.PointScaleAt3310, ref visualSeed );
		uint gateRandom = LightningBranchPointCore.NextVisualRandom( ref visualSeed );
		state.VisualSeedAtA198 = visualSeed;
		if ( (gateRandom & 0x1ffu) < 9 && state.CurrentDepthAtA188 < state.MaximumDepthAtA1a0 )
		{
			state.CurrentDepthAtA188 = unchecked(state.CurrentDepthAtA188 + 1);
			state.PrimitiveCountsAt9da4[state.CurrentDepthAtA188] = 0;

			float depthScale = 1.0f / (state.CurrentDepthAtA188 * 96.0f);
			float deltaX = second.X - first.X;
			float deltaY = second.Y - first.Y;
			float deltaZ = second.Z - first.Z;
			float length = MathF.Sqrt( deltaX * deltaX + deltaY * deltaY + deltaZ * deltaZ );
			if ( length != 0.0f )
			{
				deltaX /= length;
				deltaY /= length;
				deltaZ /= length;
			}

			float distanceScale = ((LightningBranchPointCore.NextVisualRandom( ref visualSeed ) & 0x3ffu) + 512u) * depthScale * 2.5f;
			float directionScale = ((LightningBranchPointCore.NextVisualRandom( ref visualSeed ) & 0x3ffu) + 512u) * depthScale;
			WeatherVector3 direction = state.DirectionsAt3020[state.CurrentDirectionIndexAt9da0];
			float offsetX = deltaX * distanceScale + direction.X * directionScale;
			float offsetY = deltaY * distanceScale + direction.Y * directionScale;
			float offsetZ = deltaZ * distanceScale + direction.Z * directionScale;
			if ( direction.X * offsetX + direction.Y * offsetY + direction.Z * offsetZ < 0.0f )
			{
				offsetX = offsetX * 0.5f + direction.X * directionScale * 0.5f;
				offsetY = offsetY * 0.5f + direction.Y * directionScale * 0.5f;
				offsetZ = offsetZ * 0.5f + direction.Z * directionScale * 0.5f;
			}

			WeatherVector3 candidate = new( first.X + offsetX, first.Y + offsetY, first.Z + offsetZ );
			state.VisualSeedAtA198 = visualSeed;
			if ( Generate( state, candidate, first, environment ) == 0 )
				return 0;
			visualSeed = state.VisualSeedAtA198;
			if ( !environment.EmitPrimitive006eaf60( null, candidate ) )
				return 0;
			state.CurrentDepthAtA188 = unchecked(state.CurrentDepthAtA188 - 1);
		}

		uint thresholdRandom = LightningBranchPointCore.NextVisualRandom( ref visualSeed );
		state.VisualSeedAtA198 = visualSeed;
		float threshold = state.BaseThresholdAtA180 +
			((int)(thresholdRandom & 0xfffu) - 2048) * state.RandomAmplitudeAtA184 * (1.0f / 2048.0f);
		if ( ProcessSegment( state, point, second, threshold, environment ) == 0 )
			return 0;
		return ProcessSegment( state, first, point, threshold, environment );
	}

	private static int ProcessSegment(
		LightningBranchGeneratorState state,
		WeatherVector3 first,
		WeatherVector3 second,
		float threshold,
		ILightningBranchGeneratorEnvironment environment )
	{
		float deltaX = second.X - first.X;
		float deltaY = second.Y - first.Y;
		float deltaZ = second.Z - first.Z;
		float distanceSquared = deltaX * deltaX + deltaY * deltaY + deltaZ * deltaZ;
		if ( !(threshold > distanceSquared) )
			return Generate( state, first, second, environment );
		return environment.EmitPrimitive006eaf60( first, second ) ? 1 : 0;
	}
}
