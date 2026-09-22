namespace OpenTP.Simulation.Audio;

public sealed class SoundPlayAtPositionState
{
	public int ModeGateAt00adf07c { get; set; }
	public int RendererInitializedAt00adf088 { get; set; }
}

public readonly record struct SoundPlayAtPositionRequest(
	int VtableAddressAt0000,
	int CategoryHandleAt0004,
	int SoundIdAt0008,
	float XAt000c,
	float YAt0010,
	float ZAt0014,
	int ZeroAt0018 );

public interface ISoundPlayAtPositionEnvironment
{
	int DispatchDeviceVirtualMethod08( int dispatchParameter, SoundPlayAtPositionRequest request );
}

/// <summary>Exact positioned category-sound wrapper at Game.exe:00652860-006528e7.</summary>
public static class SoundPlayAtPositionCore
{
	public const int RequestVtableAddress = 0x0093ed3c;

	public static int Play(
		SoundPlayAtPositionState state,
		int dispatchParameter,
		int categoryHandle,
		int soundId,
		int x,
		int y,
		int z,
		ISoundPlayAtPositionEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		if ( state.ModeGateAt00adf07c == 0 ||
			state.RendererInitializedAt00adf088 == 0 ||
			soundId == 0 )
		{
			return 0;
		}

		var request = new SoundPlayAtPositionRequest(
			RequestVtableAddress,
			categoryHandle,
			soundId,
			(float)x,
			(float)y,
			(float)z,
			0 );
		return environment.DispatchDeviceVirtualMethod08( dispatchParameter, request );
	}
}
