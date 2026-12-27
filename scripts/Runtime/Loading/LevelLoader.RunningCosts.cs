using Godot;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Timing;

public partial class LevelLoader
{
	/// <summary>
	/// The month branch of Ride_ReceiveMessage (005defff) for every placed attraction: one that
	/// has been open (+0x12d) pays its current running cost (+0x84, set from config +0x2b4 in
	/// 005db1b0), unless it is shut (+0xa0 = 1) or condemned (4).
	/// </summary>
	private sealed class AttractionRunningCosts( LevelLoader loader, ParkFinance finance )
		: IParkMessageReceiver, IRideMonthlyAccountingEnvironment
	{
		public ushort EntityId => ParkFinance.AttractionsEntityId;

		public void ReceiveParkMessage( int messageCode, GameTimeCalendarFields date )
		{
			if ( messageCode != 0x0c ) return;
			// Fixed sites live under rides/, not placed_objects/. The registry
			// contains both after construction, with each anchor exactly once.
			foreach ( var (attraction, info, _, _) in loader.Placed() )
			{
				if ( info.Upgrades.Length == 0 )
					continue;
				// Rides open once their queue is connected; everything else opens as it is built.
				if ( info.HasQueue && !attraction.GetMeta( "has_opened", false ).AsBool() )
					continue;
				var state = new RideMonthlyAccountingState
				{
					RunningCostAt0084 = info.Upgrades[loader.Visitors?.RideAt( attraction )?.Upgrade.Level ?? 0].RunningCost,
					OperationalStateAt00a0 = loader.GetRideStatus( attraction ) switch
					{
						RideStatus.Closed => 1,
						RideStatus.BrokenDown => 2,
						RideStatus.Condemned => 4,
						_ => 0,
					},
				};
				RideMonthlyAccountingCore.ProcessMonthChanged( state, finance.RunningCosts, this );
				// 005def22 gates on the first opening. 005df04c sets the flag even if now shut.
				if ( !loader.IsWorldPark && info.Bumper?.WhichTrackType == 3 && state.BeenAroundAtLeastAMonthAt0040 != 0 )
					attraction.SetMeta( TrackMonthMeta, true );
			}
		}

		// 0064ebe0 only fetches the bank account.
		public void Call0064ebe0( int amount ) { }

		public void FinanceWithdraw( int amount ) => finance.Withdraw( amount );
	}
}
