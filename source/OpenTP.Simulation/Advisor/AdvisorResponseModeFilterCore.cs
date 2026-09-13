namespace OpenTP.Simulation.Advisor;

/// <summary>
/// External queries made by Advisor_IsResponseModeAvailable (0071bdc0).
/// Address-based names are retained until the queried scenario modes are typed.
/// Implementations must preserve side effects because Prepare0064ed60 is called
/// again before each 005d07xx query reached by the original control flow.
/// </summary>
public interface IAdvisorResponseModeEnvironment
{
	int CurrentGameMode { get; }
	bool Query005beea0();
	bool Query005beee0();
	void Prepare0064ed60();
	bool Query005d0770();
	bool Query005d0790();
	bool Query005d07c0();
	bool Query005d07f0();
}

/// <summary>Exact branch/call order of Advisor_IsResponseModeAvailable (0071bdc0).</summary>
public static class AdvisorResponseModeFilterCore
{
	public static bool IsAvailable( int descriptorMode, IAdvisorResponseModeEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( environment );

		if ( environment.CurrentGameMode == 3 )
			return descriptorMode == 3;
		if ( environment.Query005beea0() )
			return descriptorMode == 5;
		if ( environment.Query005beee0() )
			return descriptorMode == 7;

		environment.Prepare0064ed60();
		if ( !environment.Query005d0770() )
		{
			if ( descriptorMode == 2 )
				return true;
			if ( descriptorMode == 0 && environment.CurrentGameMode == 0 )
				return true;
			return descriptorMode == 1 && environment.CurrentGameMode == 2;
		}

		environment.Prepare0064ed60();
		if ( environment.Query005d0790() && descriptorMode == 5 )
			return true;
		environment.Prepare0064ed60();
		if ( environment.Query005d07c0() && descriptorMode == 4 )
			return true;
		environment.Prepare0064ed60();
		return environment.Query005d07f0() && descriptorMode == 6;
	}
}
