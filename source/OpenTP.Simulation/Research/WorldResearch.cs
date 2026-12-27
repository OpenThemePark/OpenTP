namespace OpenTP.Simulation.Research;

/// <summary>Theme Park World staff and research values from Standard.sam.</summary>
public sealed record WorldResearchSettings( int AverageGrade, int PayMultiplier, int[] BaseWages,
	int[] Abilities, int StartingWorkLoad, int[] Effort, int[] TechPercentages )
	: OpenTP.Simulation.Staff.WorldStaffPay( AverageGrade, PayMultiplier, BaseWages )
{
	// 00502960 and 005064f0. The native researcher contributes while walking.
	public static bool Contributes( uint turn, int state ) => turn % 20 == 0 && state is not (2 or 3 or 4 or 5 or 7);

	// 00503430 computes in x87, then pushes a single-precision argument to 00504630.
	public static float Gain( int effort, int total, int rate, int ability ) =>
		effort <= 0 || total <= 0 ? 0f : (float)((double)effort / total * rate * ability * (double)0.01f);

	// 00503b80. A category advances independently, counting only projects in
	// groups that are already available, including the ones now complete.
	public int AvailableGroup( IEnumerable<(int Group, bool Done)> projects )
	{
		int group = 0;
		while ( group < TechPercentages.Length && group < 7 )
		{
			int total = 0, finished = 0;
			foreach ( var project in projects )
				if ( project.Group <= group )
				{
					total++;
					if ( project.Done ) finished++;
				}
			if ( (total == 0 ? 0 : finished * 100 / total) < TechPercentages[group] ) break;
			++group;
		}
		return group;
	}
}

public sealed partial class ResearchLab
{
	/// <summary>One World researcher, called independently for each worker.
	/// The UI supplies the active projects. Wages are paid by the monthly payroll.</summary>
	public void TickWorld( uint turn, int grade, WorldResearchSettings settings, Func<int, int> category )
	{
		if ( turn % 20 != 0 || (uint)grade >= settings.Abilities.Length || WorkRate <= 0 ) return;
		Span<int> weights = stackalloc int[Teams];
		weights.Clear();
		int total = 0;
		for ( int i = 0; i < Teams; ++i )
		{
			if ( _projects[i] is not { } project || project.Progress >= project.Goal ) continue;
			int kind = category( project.ObjectId );
			if ( (uint)kind >= settings.Effort.Length ) continue;
			weights[i] = Math.Clamp( settings.Effort[kind], 0, 100 );
			total += weights[i];
		}
		for ( int i = 0; i < Teams; ++i )
		{
			if ( weights[i] == 0 || _projects[i] is not { } project ) continue;
			project.Progress += WorldResearchSettings.Gain( weights[i], total, WorkRate, settings.Abilities[grade] );
			if ( project.Progress < project.Goal ) continue;
			_done.Add( project.ObjectId );
			_projects[i] = null;
		}
	}
}
