using OpenTP.Simulation.Staff;

namespace OpenTP.Simulation.Missions;

/// <summary>Inc challenge 5. tools/native_challenge_5.py runs the two original entity scans.</summary>
public struct StaffChallenge()
{
	public int EntertainerExperience { get; private set; }
	public int Minimum { get; private set; } = 100;

	public void Include( SimulationStaffRole role, int experience, byte happiness )
	{
		// 005b32f0 returns the highest raw experience, not a head count or percent.
		if ( role == SimulationStaffRole.Entertainer && experience > EntertainerExperience )
			EntertainerExperience = experience;
		// 005afed0 accepts all six employee types, with a starting minimum of 100.
		if ( role is SimulationStaffRole.Mechanic or SimulationStaffRole.Handyman or
			SimulationStaffRole.Entertainer or SimulationStaffRole.Researcher or
			SimulationStaffRole.Guard or SimulationStaffRole.Gardener )
			Minimum = Math.Min( Minimum, (int)happiness );
	}
}
