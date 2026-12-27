using Godot;
public partial class LevelLoader
{
	/// <summary>The park account, or null outside a playable park (lobby, menu, wIntro).</summary>
	public ParkFinance? Finance { get; private set; }

	/// <summary>Hiring pool and employees, or null outside a playable park.</summary>
	public ParkStaff? Staff { get; private set; }
	/// <summary>The visitors of the loaded park, or null.</summary>
	public ParkVisitors? Visitors { get; private set; }
	internal event System.Action<int, bool>? RideBoarded;
	internal void NotifyBoarding( int typeId, bool photo ) => RideBoarded?.Invoke( typeId, photo );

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
		EndWorldTours();
		ReleaseScienceFlight();
		_clockModule.ResetGameTime();
		var messages = _clockModule.Calendar.Messages;
		messages.Clear();
		_incWeather = null;
		Finance = parkName != null && SamLoader.LoadEconomyTuning( parkName ) is { } tuning
			? new ParkFinance( tuning )
			: null;
		if ( Finance != null )
		{
			messages.Register( Finance );
			SetupIncWeather( parkName! );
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
		if ( Visitors != null && Godot.GodotObject.IsInstanceValid( Visitors ) )
			Visitors.QueueFree();
		Visitors = Finance != null ? ParkVisitors.Create( this, parkName!, Finance ) : null;
		if ( parkName == "science" ) BindScienceFlight();
		if ( Finance != null )
			Godot.GD.Print( $"[Finance] '{parkName}': cash {Finance.Balance}, admission {Finance.Account.AdmissionFee}" );
	}

	/// <summary>The park clock that drives the turns.</summary>
	internal OpenTP.Simulation.Timing.ParkCalendarClock Calendar => _clockModule.Calendar;

	internal bool IsVisitorPath( int tx, int ty ) => _terrainModule.IsVisitorPath( tx, ty );

	internal System.Collections.Generic.IEnumerable<(Node3D Root, TpiObjectInfo Object,
		System.Collections.Generic.IReadOnlyList<Vector2I> Cells, Vector2I Entrance, Vector2I? Path, Vector2I? Exit)>
		QueueLayouts() => _terrainModule.QueueLayouts();

	/// <summary>Days of park time since the attraction was built.</summary>
	internal int AttractionAge( Node3D attraction )
	{
		var built = attraction.GetMeta( "built_at_ticks", 0L ).AsInt64();
		return (int)((ParkTimeTicks - built) / 864_000_000_000L);
	}

	/// <summary>The placed attractions as the park score reads them.</summary>
	internal System.Collections.Generic.List<OpenTP.Simulation.Visitors.ScoredAttraction> ScoredAttractions(
		System.Func<string, (int Value, int DecayDays, int[] NewBonus)> defaults )
	{
		var placed = System.Linq.Enumerable.ToList( _terrainModule.PlacedAttractions() );
		var now = ParkTimeTicks;
		// A day of park time in FILETIME ticks.
		int Days( long built ) => (int)((now - built) / 864_000_000_000L);
		var scored = new System.Collections.Generic.List<OpenTP.Simulation.Visitors.ScoredAttraction>();
		foreach ( var (root, info, anchor, built) in placed )
		{
			var category = defaults( info.Category );
			int instances = 0;
			long first = built;
			foreach ( var other in placed )
				if ( other.Object.Id == info.Id && other.Object.Category == info.Category )
				{
					instances++;
					first = System.Math.Min( first, other.Built );
				}

			// Shops and features never count; only rides and sideshows take a queue.
			var kind = info.Category.ToLowerInvariant() switch { "rides" => 0, "sideshow" => 2, _ => 1 };
			// 005dfc90 follows the queue from the door (005e0550). For a
			// sideshow without a built queue SyncStalls supplies its front tile.
			var ride = Visitors?.RideAt( root );
			bool queue = info.HasQueue ? _terrainModule.IsQueueConnected( anchor ) : ride != null;
			bool usable = queue && (ride == null || ride.Queue.HasRoom) &&
				GetRideStatus( root ) is not (RideStatus.Closed or RideStatus.Condemned);
			scored.Add( new( kind, info.Bumper?.WhichTrackType ?? 0,
				info.HasAttractionValue ? info.AttractionValue : category.Value,
				info.NewAttractionDecayTime ?? category.DecayDays,
				info.AttractionBonus.Length > 0 ? info.AttractionBonus : category.NewBonus,
				Days( built ), Days( first ), instances, usable ) );
		}

		return scored;
	}

}
public partial class LevelLoader
{
	/// <summary>Every placed object with its settings and anchor tile.</summary>
	internal System.Collections.Generic.IEnumerable<(Node3D Root, TpiObjectInfo Object, Vector2I Anchor, long Built)> Placed()
		=> _terrainModule.PlacedAttractions();
}
