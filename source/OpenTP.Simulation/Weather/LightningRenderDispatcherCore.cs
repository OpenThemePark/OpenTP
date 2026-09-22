namespace OpenTP.Simulation.Weather;

public sealed class LightningRenderFrame
{
	public uint FlagsAt001c { get; set; }
	public int ModeAt0030 { get; set; }
	public float WidthAt0034 { get; set; }
	public float HeightAt0038 { get; set; }
	public float UAt003c { get; set; }
	public float VAt0040 { get; set; }
}

public interface ILightningRenderDispatcherEnvironment : ILightningPrimitiveAccumulatorEnvironment
{
	bool Allocate006c1960( int textureHandleAt330c, int parameter2, int parameter3, int parameter4, int mode );
	void Flush006c2960( int parameter );
	int Finish006c2110( int parameter );
}

/// <summary>Visual renderer dispatch at Game.exe:006ec260-006ec34f.</summary>
public static class LightningRenderDispatcherCore
{
	public static int Render(
		LightningBranchGeneratorState branchState,
		LightningPrimitiveAccumulatorState primitiveState,
		WeatherVector3 first,
		WeatherVector3 second,
		ILightningRenderDispatcherEnvironment environment,
		int textureHandleAt330c = 0,
		LightningRenderFrame? frameAt334c = null )
	{
		ArgumentNullException.ThrowIfNull( branchState );
		ArgumentNullException.ThrowIfNull( primitiveState );
		ArgumentNullException.ThrowIfNull( environment );

		int mode = 0;
		if ( frameAt334c is not null && (frameAt334c.FlagsAt001c & 0x1000u) != 0 && frameAt334c.ModeAt0030 != 0 )
		{
			mode = frameAt334c.ModeAt0030;
			primitiveState.VMinimumAtA170 = frameAt334c.UAt003c;
			primitiveState.ULeftAtA174 = frameAt334c.VAt0040;
			primitiveState.VMaximumAtA178 = frameAt334c.WidthAt0034 + primitiveState.VMinimumAtA170;
			primitiveState.URightAtA17c = frameAt334c.HeightAt0038 + primitiveState.ULeftAtA174;
		}
		else
		{
			primitiveState.VMinimumAtA170 = 0.0f;
			primitiveState.ULeftAtA174 = 0.0f;
			primitiveState.VMaximumAtA178 = 0.0f;
			primitiveState.URightAtA17c = 0.0f;
		}

		if ( !environment.Allocate006c1960( textureHandleAt330c, 4, 0x1c4, 0x200d52, mode ) )
			return 1;

		branchState.CurrentDepthAtA188 = 0;
		branchState.PrimitiveCountsAt9da4[0] = 0;
		primitiveState.CurrentDepthAtA188 = 0;
		primitiveState.PrimitiveCountsAt9da4[0] = 0;
		var branchEnvironment = new PrimitiveBridge( primitiveState, environment );
		if ( LightningBranchGeneratorCore.Generate( branchState, first, second, branchEnvironment ) == 0 )
			return 0;
		if ( LightningPrimitiveAccumulatorCore.Emit( primitiveState, null, first, environment ) == 0 )
			return 0;

		environment.Flush006c2960( 0 );
		return environment.Finish006c2110( 0 );
	}

	private sealed class PrimitiveBridge( LightningPrimitiveAccumulatorState state, ILightningPrimitiveAccumulatorEnvironment environment )
		: ILightningBranchGeneratorEnvironment
	{
		public bool EmitPrimitive006eaf60( WeatherVector3? start, WeatherVector3 end ) =>
			LightningPrimitiveAccumulatorCore.Emit( state, start, end, environment ) != 0;
	}
}
