using OpenTP.Simulation.Audio;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class SoundPlayAtPositionCoreTests
{
	[Theory]
	[InlineData( 0, 1, 2 )]
	[InlineData( 1, 0, 2 )]
	[InlineData( 1, 1, 0 )]
	public void AnyZeroGateReturnsZeroWithoutDispatch( int modeGate, int initialized, int soundId )
	{
		var state = new SoundPlayAtPositionState
		{
			ModeGateAt00adf07c = modeGate,
			RendererInitializedAt00adf088 = initialized,
		};
		var environment = new CapturedEnvironment( 9 );

		int result = SoundPlayAtPositionCore.Play( state, 3, 4, soundId, 5, 6, 7, environment );

		Assert.Equal( 0, result );
		Assert.Empty( environment.Calls );
	}

	[Fact]
	public void BuildsExactRequestAndPropagatesDeviceResult()
	{
		var state = new SoundPlayAtPositionState
		{
			ModeGateAt00adf07c = -1,
			RendererInitializedAt00adf088 = 2,
		};
		var environment = new CapturedEnvironment( 47 );

		int result = SoundPlayAtPositionCore.Play(
			state,
			12,
			unchecked((int)0xdeadbeefu),
			0x20,
			16_777_217,
			-3,
			5,
			environment );

		Assert.Equal( 47, result );
		Assert.Equal( 12, environment.DispatchParameter );
		Assert.Equal(
			new SoundPlayAtPositionRequest(
				0x0093ed3c,
				unchecked((int)0xdeadbeefu),
				0x20,
				16_777_216.0f,
				-3.0f,
				5.0f,
				0 ),
			environment.Request );
	}

	private sealed class CapturedEnvironment : ISoundPlayAtPositionEnvironment
	{
		private readonly int _result;

		public CapturedEnvironment( int result ) => _result = result;

		public List<string> Calls { get; } = [];
		public int DispatchParameter { get; private set; }
		public SoundPlayAtPositionRequest Request { get; private set; }

		public int DispatchDeviceVirtualMethod08( int dispatchParameter, SoundPlayAtPositionRequest request )
		{
			Calls.Add( "dispatch" );
			DispatchParameter = dispatchParameter;
			Request = request;
			return _result;
		}
	}
}
