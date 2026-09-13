namespace OpenTP.Simulation.Staff;

/// <summary>
/// Park statistics field updated by Staff_ReceiveBaseMessage's month branch.
/// The original field is ParkMap statistics offset +0x1fa58 from the object
/// returned by 0064eac0.
/// </summary>
public sealed class StaffMonthlyPayrollState
{
	public int TotalStaffWages { get; set; }
}

/// <summary>
/// External calls surrounding the direct statistics mutation in
/// Staff_ReceiveBaseMessage (Game.exe:006265d8-00626615).
/// </summary>
public interface IStaffMonthlyPayrollEnvironment
{
	void Call0064ebe0( int monthlyWage );
	void FinanceWithdraw( int monthlyWage );
	void ApplyMonthlySalaryEffects0062cda0();
}

/// <summary>
/// Exact event-0x0c payroll sequence shared by all six staff types. Each staff
/// object is an independent message-bus subscriber, so this processes one
/// employee and deliberately performs no aggregation.
/// </summary>
public static class StaffMonthlyPayrollCore
{
	public static void ProcessMonthChanged(
		StaffMonthlyPayrollState state,
		int monthlyWage,
		IStaffMonthlyPayrollEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		environment.Call0064ebe0( monthlyWage );
		environment.FinanceWithdraw( monthlyWage );
		state.TotalStaffWages = unchecked(state.TotalStaffWages + monthlyWage);
		environment.ApplyMonthlySalaryEffects0062cda0();
	}
}
