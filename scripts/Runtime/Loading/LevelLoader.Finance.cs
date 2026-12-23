public partial class LevelLoader
{
	/// <summary>The park account, or null outside a playable park (lobby, menu, wIntro).</summary>
	public ParkFinance? Finance { get; private set; }

	/// <summary>Hiring pool and employees, or null outside a playable park.</summary>
	public ParkStaff? Staff { get; private set; }

	/// <summary>
	/// Whether a placed object has UsageInfo.ThinkingSpace (entity flag 0x200, set in 005db1b0),
	/// without which no researcher can be hired.
	/// </summary>
	public bool HasResearchRoom()
	{
		if ( GetNodeOrNull<Godot.Node3D>( "placed_objects" ) is not { } placed )
			return false;
		foreach ( var node in placed.FindChildren( "*", "Node3D", true, false ) )
			if ( node.HasMeta( "dbg_catalog_id" ) && !node.IsQueuedForDeletion() &&
				ObjectCatalog.Get( (string)node.GetMeta( "dbg_catalog_id" ) )?.Metadata?.Usage.ThinkingSpace == true )
				return true;
		return false;
	}

	/// <summary>Funny time elapsed since the park opened, in FILETIME ticks.</summary>
	public long ParkTimeTicks => _clockModule.Calendar.ElapsedTicks;

	/// <summary>A fresh account from the Standard.sam files and a calendar back to the opening day.</summary>
	private void ResetFinance( string? parkName )
	{
		_clockModule.ResetGameTime();
		var messages = _clockModule.Calendar.Messages;
		messages.Clear();
		Finance = parkName != null && SamLoader.LoadEconomyTuning( parkName ) is { } tuning
			? new ParkFinance( tuning )
			: null;
		if ( Finance != null )
		{
			messages.Register( Finance );
			messages.Register( new AttractionRunningCosts( this, Finance ) );
			var account = Finance;
			// After the calendar messages of this turn, and only if the park is still loaded.
			account.WentBankrupt += () => Godot.Callable.From( () =>
			{
				if ( Finance == account )
					EndPark( ParkOutcome.Bankrupt );
			} ).CallDeferred();
		}
		Staff = Finance != null && SamLoader.LoadStaffSettings( parkName! ) is { } staff
			? new ParkStaff( parkName!, staff.Candidates, staff.Pool, unchecked((uint)System.DateTime.Now.Ticks),
				Finance, messages )
			: null;
		if ( Finance != null )
			Godot.GD.Print( $"[Finance] '{parkName}': cash {Finance.Balance}, admission {Finance.Account.AdmissionFee}" );
	}
}
