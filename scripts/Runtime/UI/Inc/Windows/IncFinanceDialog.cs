using Godot;
using OpenTP.Simulation.Finance;
using OpenTP.Simulation.Staff;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The finance screens. Financial Statistics shows the figures the account and the park keep;
/// takings per kind are not recorded yet. Loans uses the ported finance object (005c0fc0,
/// 005c10f0). Share Portfolio and Staff Finance Controls show what exists and change nothing.
/// </summary>
internal sealed partial class IncFinanceDialog : IncParkWindow
{
	public enum Page { Statistics, Loans, Shares, Wages }

	private Page _page;
	private int? _loan;

	public void Open( Page page )
	{
		_page = page;
		_loan = null;
		Open();
	}

	protected override IReadOnlyList<TabDef> Tabs => _page == Page.Loans
		? new[] { new TabDef( "AvailableLoans", S( 403 ) ), new TabDef( "OutstandingLoans", S( 404 ) ) }
		: System.Array.Empty<TabDef>();

	protected override string Caption => _page switch
	{
		Page.Loans => S( 843 ),
		Page.Shares => S( 844 ),
		Page.Wages => S( 260 ),
		_ => S( 386 ),
	};

	protected override string Explanation => _page switch
	{
		Page.Loans => T( "Take a loan to get its amount at once. It is repaid every month; you can also repay all that remains.",
			"Contractez un prêt pour toucher son montant. Il est remboursé chaque mois ; vous pouvez aussi solder le reste." ),
		Page.Shares => T( "Shares are not simulated yet.", "Les actions ne sont pas encore simulées." ),
		Page.Wages => T( "The wages of your staff, by type. Changing them needs the strike and negotiation rules, which are not simulated yet.",
			"Les salaires du personnel, par métier. Les modifier demande les règles de grève et de négociation, pas encore simulées." ),
		_ => T( "Figures marked n/a are not recorded yet.", "Les chiffres marqués n/a ne sont pas encore comptabilisés." ),
	};

	private BankAccountCore Account => Level.Finance!.Account;

	protected override void Fill( VBoxContainer content )
	{
		switch ( _page )
		{
			case Page.Loans: Loans( content ); break;
			case Page.Shares: Shares( content ); break;
			case Page.Wages: Wages( content ); break;
			default: Statistics( content ); break;
		}
	}

	private void Statistics( VBoxContainer content )
	{
		var columns = Row( 16 );
		columns.SizeFlagsVertical = SizeFlags.ExpandFill;
		content.AddChild( columns );

		var totals = Figures( Screen( columns ) );
		Figure( totals, S( 387 ), () => Money( Level.Finance!.Balance ), 28 );
		Figure( totals, T( "Profit this year", "Bénéfice de l'année" ), () => Money( Account.ProfitThisYear ), 28 );
		Figure( totals, S( 388 ), () => NotAvailable, 28 );
		Figure( totals, S( 389 ), () => NotAvailable, 28 );
		Figure( totals, S( 404 ), () => Money( Account.GetTotalRemainingPayoff() ), 28 );

		var takings = Screen( columns );
		takings.AddChild( Text( S( 400 ), 26, Blue ) );
		var income = Figures( takings );
		foreach ( int caption in new[] { 390, 391, 392, 393, 394 } )
			Figure( income, S( caption ), () => NotAvailable );
		takings.AddChild( new HSeparator() );
		takings.AddChild( Text( $"{S( 395 )} ({T( "since opening", "depuis l'ouverture" )})", 26, Blue ) );
		var spent = Figures( takings );
		Figure( spent, S( 396 ), () => NotAvailable );
		Figure( spent, S( 397 ), () => Money( Level.Finance!.RunningCosts.TotalRideCostsAt20f28 ) );
		Figure( spent, S( 398 ), () => Money( Level.Staff?.Payroll.TotalStaffWages ?? 0 ) );
	}

	private void Loans( VBoxContainer content )
	{
		bool taken = Tab == 1;
		_loan = null;
		IEnumerable<int> Slots() => Enumerable.Range( 0, BankAccountCore.LoanCount )
			.Where( i => taken ? Account.Loans[i].Bought != 0 : Account.Loans[i].Bought == 0 && Account.Loans[i].Available != 0 );

		var action = Push( taken ? "RepayLoan" : "TakeLoan", S( taken ? 416 : 420 ), null );
		var columns = taken
			? new[] { (S( 407 ), 0), (S( 413 ), 170), (S( 411 ), 180), (S( 414 ), 180), (S( 415 ), 190) }
			: new[] { (S( 407 ), 0), (S( 408 ), 180), (S( 409 ), 150), (S( 410 ), 150), (S( 411 ), 180), (S( 412 ), 170) };
		Table( content, "Loans", columns, () => Slots().Select( i =>
		{
			var loan = Account.Loans[i];
			var lender = UiText.Personnel( "LOANNAMES", loan.LenderNameIndex );
			return (i, taken
				? new[] { lender, $"$ {loan.Amount}", $"$ {loan.MonthlyRepayment}", $"{loan.RepaymentPeriod - loan.MonthsRepaid}",
					$"$ {Account.GetRemainingPayoff( i )}" }
				: new[] { lender, $"{loan.RepaymentPeriod}", $"$ {loan.Amount}", $"{loan.AprPercent} %", $"$ {loan.MonthlyRepayment}",
					$"$ {loan.MonthlyRepayment * loan.RepaymentPeriod}" });
		} ).ToList(), key =>
		{
			_loan = key;
			action.Disabled = key == null;
		} );

		var footer = Row( 16 );
		content.AddChild( footer );
		var balance = Text( "", 28, Colors.White );
		balance.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		footer.AddChild( balance );
		Live( () => balance.Text = $"{S( 387 )} : {Money( Level.Finance!.Balance )}" +
			(Slots().Any() ? "" : $"    ·    {S( 284 )}") );
		action.Disabled = true;
		action.CustomMinimumSize = new Vector2( 320, 64 );
		footer.AddChild( action );
		action.Pressed += () =>
		{
			if ( _loan is not { } index )
				return;
			var loan = Account.Loans[index];
			var lender = UiText.Personnel( "LOANNAMES", loan.LenderNameIndex );
			if ( !taken )
				Confirm( $"{S( 421 )} $ {loan.Amount}\n\n{lender}", () =>
				{
					Account.TakeLoan( index );
					Callable.From( Rebuild ).CallDeferred();
				} );
			else
				Confirm( $"{S( 418 )} : {lender}\n\n$ {Account.GetRemainingPayoff( index )}", () =>
				{
					if ( !Account.PayOffLoan( index, Level.Finance!.CurrentTurn ) )
						Tell( $"{S( 419 )} $ {Account.GetRemainingPayoff( index )}" );
					else
						Callable.From( Rebuild ).CallDeferred();
				} );
		};
	}

	private void Shares( VBoxContainer content )
	{
		var grid = Figures( Screen( content ) );
		foreach ( int caption in new[] { 466, 467, 468, 471 } )
			Figure( grid, S( caption ), () => NotAvailable, 30 );
	}

	private void Wages( VBoxContainer content )
	{
		var roles = new (SimulationStaffRole Role, int Wage)[]
		{
			(SimulationStaffRole.Mechanic, 265), (SimulationStaffRole.Handyman, 266), (SimulationStaffRole.Gardener, 267),
			(SimulationStaffRole.Guard, 268), (SimulationStaffRole.Entertainer, 269), (SimulationStaffRole.Researcher, 270),
		};
		IEnumerable<StaffMember> Of( SimulationStaffRole role ) => Level.Staff?.Members.Where( m => m.Role == role )
			?? Enumerable.Empty<StaffMember>();

		Table( content, "Wages",
			new[] { (S( 982 ), 0), (S( 363 ), 200), (S( 220 ), 220), (T( "Average", "Moyenne" ), 180), (S( 237 ), 180) },
			() => roles.Select( ( entry, i ) => (i, new[]
			{
				S( entry.Wage ), $"{Of( entry.Role ).Count()}", $"$ {Of( entry.Role ).Sum( m => m.MonthlyWage )}",
				Of( entry.Role ).Any() ? $"$ {(int)Of( entry.Role ).Average( m => m.MonthlyWage )}" : "—", NotAvailable,
			}) ).ToList() );

		var adjust = Row( 12 );
		content.AddChild( adjust );
		var caption = Text( S( 261 ), 26, Colors.White );
		caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		adjust.AddChild( caption );
		foreach ( int id in new[] { 262, 263, 264 } )
		{
			var button = Push( $"Adjust{id}", S( id ), null );
			button.Disabled = true;
			adjust.AddChild( button );
		}
	}
}
