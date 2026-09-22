namespace OpenTP.Simulation.Weather;

public readonly record struct WeatherVector4( float X, float Y, float Z, float W );

public sealed class LightningRibbonVertex
{
	public WeatherVector4 PositionAt0000 { get; set; }
	public int ColorAt0010 { get; set; }
	public float UAt0018 { get; set; }
	public float VAt001c { get; set; }
}

public sealed class LightningPrimitiveAccumulatorState
{
	public const int MaximumSupportedDepth = 16;

	public LightningPrimitiveAccumulatorState()
	{
		PrimitiveCountsAt9da4 = new int[MaximumSupportedDepth];
		CurrentPointsAt9de4 = new WeatherVector4[MaximumSupportedDepth];
		OffsetsAtA0e4 = new (float X, float Y)[MaximumSupportedDepth];
		CornerAAt9ee4 = new WeatherVector4[MaximumSupportedDepth];
		CornerBAt9ef4 = new WeatherVector4[MaximumSupportedDepth];
	}

	public float NormalizationDivisorAtA16c { get; set; }
	public float VMinimumAtA170 { get; set; }
	public float ULeftAtA174 { get; set; }
	public float VMaximumAtA178 { get; set; }
	public float URightAtA17c { get; set; }
	public int CurrentDepthAtA188 { get; set; }
	public int VisualColorAtA19c { get; set; }
	public int[] PrimitiveCountsAt9da4 { get; }
	public WeatherVector4[] CurrentPointsAt9de4 { get; }
	public (float X, float Y)[] OffsetsAtA0e4 { get; }
	public WeatherVector4[] CornerAAt9ee4 { get; }
	public WeatherVector4[] CornerBAt9ef4 { get; }
}

public interface ILightningPrimitiveAccumulatorEnvironment
{
	WeatherVector4 TransformPoint006e0ba0( WeatherVector3 value );
	int Submit006c24d0( LightningRibbonVertex[] vertices, int parameter2, int stride, int parameter4, byte parameter5 );
}

/// <summary>Segment accumulator and submit boundary at Game.exe:006eaf60-006eb6c9.</summary>
public static class LightningPrimitiveAccumulatorCore
{
	public static int Emit(
		LightningPrimitiveAccumulatorState state,
		WeatherVector3? first,
		WeatherVector3? second,
		ILightningPrimitiveAccumulatorEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		if ( first is not null && second is not null && first.Value == second.Value )
			return 1;

		int depth = state.CurrentDepthAtA188;
		int oldCount = state.PrimitiveCountsAt9da4[depth];
		state.PrimitiveCountsAt9da4[depth] = unchecked(oldCount + 1);
		if ( oldCount == 0 )
			return InitializeFirstSegment( state, depth, first, second, environment );

		return ContinueSegment( state, depth, first, second, environment );
	}

	private static int InitializeFirstSegment(
		LightningPrimitiveAccumulatorState state,
		int depth,
		WeatherVector3? first,
		WeatherVector3? second,
		ILightningPrimitiveAccumulatorEnvironment environment )
	{
		if ( first is null || second is null )
			return 1;

		WeatherVector4 transformedFirst = environment.TransformPoint006e0ba0( first.Value );
		WeatherVector4 transformedSecond = environment.TransformPoint006e0ba0( second.Value );
		state.CurrentPointsAt9de4[depth] = transformedSecond;
		float offsetX = transformedFirst.X - transformedSecond.X;
		float offsetY = transformedFirst.Y - transformedSecond.Y;
		float lengthSquared = offsetX * offsetX + offsetY * offsetY;
		if ( lengthSquared == 0.0f )
			return 1;

		float scale = state.NormalizationDivisorAtA16c / ((depth + 1) * MathF.Sqrt( lengthSquared ));
		offsetX *= scale;
		offsetY *= scale;
		state.OffsetsAtA0e4[depth] = (offsetX, offsetY);
		state.CornerAAt9ee4[depth] = new WeatherVector4( transformedSecond.X + offsetY, transformedSecond.Y - offsetX, transformedSecond.Z, transformedSecond.W );
		state.CornerBAt9ef4[depth] = new WeatherVector4( transformedSecond.X - offsetY, transformedSecond.Y + offsetX, transformedSecond.Z, transformedSecond.W );
		return 1;
	}

	private static int ContinueSegment(
		LightningPrimitiveAccumulatorState state,
		int depth,
		WeatherVector3? first,
		WeatherVector3? second,
		ILightningPrimitiveAccumulatorEnvironment environment )
	{
		if ( second is null )
			return 1;

		WeatherVector4 transformed = environment.TransformPoint006e0ba0( second.Value );
		WeatherVector4 previous = state.CurrentPointsAt9de4[depth];
		float deltaX = transformed.X - previous.X;
		float deltaY = transformed.Y - previous.Y;
		float lengthSquared = deltaX * deltaX + deltaY * deltaY;
		if ( lengthSquared == 0.0f )
			return 1;

		float scale = state.NormalizationDivisorAtA16c / (MathF.Sqrt( lengthSquared ) * (depth + 1));
		float normalizedX = deltaX * scale;
		float normalizedY = deltaY * scale;
		float combinedX = normalizedX + state.OffsetsAtA0e4[depth].X;
		float combinedY = normalizedY + state.OffsetsAtA0e4[depth].Y;
		if ( combinedX * combinedX + combinedY * combinedY == 0.0f )
			return 1;

		WeatherVector4 cornerA = state.CornerAAt9ee4[depth];
		WeatherVector4 cornerB = state.CornerBAt9ef4[depth];
		float cornerScale = state.NormalizationDivisorAtA16c / (MathF.Sqrt( combinedX * combinedX + combinedY * combinedY ) * (depth + 1));
		float perpendicularX = combinedX * cornerScale;
		float perpendicularY = combinedY * cornerScale;
		WeatherVector4 nextA = new( previous.X + perpendicularY, previous.Y - perpendicularX, transformed.Z, transformed.W );
		WeatherVector4 nextB = new( previous.X - perpendicularY, previous.Y + perpendicularX, transformed.Z, transformed.W );
		state.OffsetsAtA0e4[depth] = (normalizedX, normalizedY);
		state.CurrentPointsAt9de4[depth] = transformed;
		state.CornerAAt9ee4[depth] = nextA;
		state.CornerBAt9ef4[depth] = nextB;

		LightningRibbonVertex[] vertices =
		[
			CreateVertex( cornerA, state.VisualColorAtA19c, state.ULeftAtA174, state.VMaximumAtA178 ),
			CreateVertex( cornerB, state.VisualColorAtA19c, state.URightAtA17c, state.VMaximumAtA178 ),
			CreateVertex( nextB, state.VisualColorAtA19c, state.URightAtA17c, state.VMinimumAtA170 ),
		];
		return environment.Submit006c24d0( vertices, 4, 0x20, 0, 0 ) == 0 ? 0 : 1;
	}

	private static LightningRibbonVertex CreateVertex( WeatherVector4 position, int color, float u, float v ) => new()
	{
		PositionAt0000 = position,
		ColorAt0010 = color,
		UAt0018 = u,
		VAt001c = v,
	};
}
