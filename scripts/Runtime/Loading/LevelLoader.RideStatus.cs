using Godot;
using OpenTP.Simulation.Visitors;
using System.Collections.Generic;
using System.Linq;

public enum RideStatus
{
	Open,
	Closed,
	BrokenDown,
	Condemned,
	Upgrading,
}

// Status of a placed attraction: the script variables its animations follow, and the
// panel wall with the matching miscmesh.wad picture.
public partial class LevelLoader
{
	/// <summary>Placed attractions, in placement order.</summary>
	public IEnumerable<Node3D> PlacedAttractions()
		=> FindChildren( "*", "Node3D", true, false ).OfType<Node3D>().Where( n => n.HasMeta( "footprint" ) );

	public RideStatus GetRideStatus( Node3D attraction )
		=> (RideStatus)attraction.GetMeta( "ride_status", (int)RideStatus.Open ).AsInt32();

	internal ParkMissions? ActiveChallenges { get; set; }

	internal bool CanToggleRide( Node3D root, RideStatus status )
	{
		// 0057d3f3, 0057d42c. Do not block the automatic end-of-challenge transition.
		var info = RideDialog.Settings( this, root );
		if ( !IsWorldPark && ActiveChallenges?.CounterLocked( info ) == true ) return false;
		return status == RideStatus.Open || status == RideStatus.Closed &&
			(info is not { HasQueue: true } || _terrainModule.CanReopenQueue( root ));
	}

	public void SetRideStatus( Node3D attraction, RideStatus status )
	{
		if ( !attraction.HasMeta( "footprint" ) )
			return;
		bool initial = !attraction.HasMeta( "ride_status" );
		attraction.SetMeta( "ride_status", (int)status );

		// The script reads VAR_RIDECLOSED and VAR_BREAKSTAT and answers in VAR_BROKEN. It tests
		// "closed" first, so a ride has to stay open to the script while it breaks down.
		// The game fills capacity and duration from the ride's upgrade level. With no capacity
		// some scripts never reach their breakdown test.
		var info = _objectCatalog.Get( attraction.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata;
		var level = info?.Upgrades.FirstOrDefault();
		foreach ( var vm in attraction.GetChildren().OfType<GodotRideVM>() )
		{
			if ( !IsWorldPark && info != null && info.Category.Equals( "rides", System.StringComparison.OrdinalIgnoreCase ) )
			{
				// The purchase writes these variables once. Closing or repairing
				// the attraction must retain the player's settings.
				if ( initial && level != null )
				{
					var usage = info.Usage;
					var defaults = NativeRideUpgrade.InitialSettings(
						new( level.CostOfUpgrade, level.DurationOfUpgrade, level.InitSpeed, level.InitCapacity, level.InitDuration ),
						new( usage.MinCapacity, usage.MaxCapacity, usage.MinDuration, usage.MaxDuration ) );
					if ( defaults.Capacity is int seats ) vm.SetVar( "VAR_CAPACITY", seats );
					if ( defaults.Duration is int duration ) vm.SetVar( "VAR_DURATION", duration );
				}
			}
			else if ( level != null && vm.GetVar( "VAR_CAPACITY", -1 ) == 0 )
			{
				vm.SetVar( "VAR_CAPACITY", level.InitCapacity );
				vm.SetVar( "VAR_DURATION", level.InitDuration );
			}
			vm.SetVar( "VAR_RIDECLOSED", status is RideStatus.Open or RideStatus.BrokenDown ? 0 : 1 );
			vm.SetVar( "VAR_BREAKSTAT", status == RideStatus.BrokenDown ? 1 : 0 );
		}

		if ( status == RideStatus.Open )
		{
			attraction.GetChildren().OfType<RideHoarding>().FirstOrDefault()?.Lower();
			return;
		}

		// Picture order of 004AA970: closed, hoarding (broken down), condemned, upgrade.
		var name = status switch
		{
			RideStatus.BrokenDown => "Hoarding",
			RideStatus.Condemned => "Condemn",
			RideStatus.Upgrading => "Upgrade",
			_ => "Closed",
		};
		WallIn( attraction, name, attraction.GetMeta( "footprint" ).AsGodotArray<Vector2I>() );
	}

	private void WallIn( Node3D attraction, string picture, Godot.Collections.Array<Vector2I> footprint, bool standing = false )
	{
		var textures = GetOrLoadWadTextureCache( ResolveWadPath( $"levels/{CurrentLevel}/miscmesh.wad" ) );
		textures.TryGetValue( picture, out var texture );
		var hoarding = attraction.GetChildren().OfType<RideHoarding>().FirstOrDefault();
		if ( hoarding == null )
		{
			hoarding = new RideHoarding { Name = "hoarding", TopLevel = true };
			attraction.AddChild( hoarding );
			hoarding.GlobalTransform = Transform3D.Identity;
			var edges = HoardingEdges( attraction, footprint, out var centre );
			hoarding.Build( edges, centre );
		}
		hoarding.Raise( texture, standing );
	}

	// One panel per side of a footprint tile that has no footprint tile beyond it (004A8D60).
	private List<(Vector3, Vector3, Vector3)> HoardingEdges( Node3D attraction, Godot.Collections.Array<Vector2I> footprint, out Vector3 centre )
	{
		const float half = TileGrid.TileWorldSize / 2;
		var cells = new HashSet<Vector2I>( footprint );
		var plate = attraction.GetMeta( "plate_points", System.Array.Empty<Vector3>() ).AsVector3Array();
		var edges = new List<(Vector3, Vector3, Vector3)>();
		var bounds = new List<Vector3>();
		foreach ( var cell in cells )
		{
			if ( !_terrainModule.TryGetTerrainTileWorldCenter( cell.X, cell.Y, out var tile ) )
				continue;
			bounds.Add( tile );

			// How far a tile corner is pulled toward the object's ground plate: half way to
			// its nearest vertex, or 0.3 inward for a single tile.
			Vector3 Inset( Vector3 corner )
			{
				if ( cells.Count == 1 )
					return new Vector3( Mathf.Sign( tile.X - corner.X ), 0, Mathf.Sign( tile.Z - corner.Z ) ) * 0.3f;
				if ( plate.Length == 0 )
					return Vector3.Zero;
				var nearest = plate.MinBy( p => new Vector2( p.X - corner.X, p.Z - corner.Z ).LengthSquared() );
				return new Vector3( nearest.X - corner.X, 0, nearest.Z - corner.Z ) * 0.5f;
			}

			// A map coordinate is (row, column): rows run toward -Z, columns toward +X.
			static Vector2I Step( Vector3 toward ) => new( Mathf.RoundToInt( -toward.Z ), Mathf.RoundToInt( toward.X ) );
			foreach ( var outward in new[] { Vector3.Right, Vector3.Left, Vector3.Forward, Vector3.Back } )
			{
				if ( cells.Contains( cell + Step( outward ) ) )
					continue;
				var right = Vector3.Up.Cross( outward );
				var middle = tile + outward * half;
				Vector3 a = middle - right * half, b = middle + right * half;
				// Both ends keep the same distance from the tile side, taken at one corner.
				var across = outward * Inset( a.X + a.Z < b.X + b.Z ? a : b ).Dot( outward );

				// An end only moves along the side at a corner of the footprint.
				Vector3 End( Vector3 corner, Vector3 toward )
				{
					var end = corner + across;
					if ( !cells.Contains( cell + Step( toward ) ) )
						end += toward * Inset( corner ).Dot( toward );
					end.Y = TryGetTerrainHeightAtWorldXZ( corner.X, corner.Z, out float y ) ? y : tile.Y;
					return end;
				}
				edges.Add( (middle, End( a, -right ), End( b, right )) );
			}
		}
		centre = bounds.Count == 0 ? Vector3.Zero : new Vector3(
			(bounds.Min( p => p.X ) + bounds.Max( p => p.X )) / 2, 0,
			(bounds.Min( p => p.Z ) + bounds.Max( p => p.Z )) / 2 );
		return edges;
	}
}
