using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenTP.Simulation.Rides;

// The arenas of placed rides (bumper boats and cars): NativeBumperWorld runs them, the ride's
// supplemental mesh is drawn once per vehicle.
public partial class LevelLoader
{
	private ParkBumpers? _bumpers;

	private ParkBumpers Bumpers
	{
		get
		{
			if ( _bumpers == null || !IsInstanceValid( _bumpers ) || _bumpers.IsQueuedForDeletion() )
				AddChild( _bumpers = new ParkBumpers { Name = "bumpers", Level = this } );
			return _bumpers;
		}
	}

	/// <summary>The settings of a ride whose arena is ported, else null.</summary>
	internal TpiObjectInfo? ArenaRide( Node3D attraction )
		=> _objectCatalog.Get( attraction.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata is
			{ Bumper: { WhichTrackType: 0, BumperType: -1 or -3 or -6 or -14 } } info &&
			info.SupplementalMeshes.Length > 0 ? info : null;

	internal bool HasArena( Node3D attraction ) => attraction.HasMeta( "footprint" ) && ArenaRide( attraction ) != null;

	internal int? Bump( Node3D attraction, int command, int value )
		=> HasArena( attraction ) ? Bumpers.Call( attraction, command, value ) : null;

	internal bool TryGetArenaRider( Node3D attraction, int person, out Vector3 global )
	{
		global = default;
		return _bumpers != null && IsInstanceValid( _bumpers ) && _bumpers.TryGetRider( attraction, person, out global );
	}
}

/// <summary>Ticks the arenas at the game's 31 ms and keeps one mesh per vehicle.</summary>
public sealed partial class ParkBumpers : Node3D
{
	private const double TickSeconds = 0.031;
	// The templates' native tile (x, y) is grid tile (y + 4, x), as for the visitors.
	private const int ColumnShift = 4;

	private sealed class Arena( Node3D root, NativeBumperWorld.Ride ride, TpiObjectInfo info )
	{
		public readonly Node3D Root = root;
		public readonly NativeBumperWorld.Ride Ride = ride;
		public readonly TpiObjectInfo Info = info;
		public MeshInstance3D? Template;
		public byte[]? Bytes;
		public OpenTP.ModelFile? Model;
		public Vector3[]? Surface;
	}

	internal LevelLoader Level { get; init; } = null!;
	private readonly NativeBumperWorld _world = new( new OpenTP.Simulation.Staff.ParkMapRandom(
		unchecked((uint)System.DateTime.Now.Ticks) ) );
	private readonly Dictionary<ulong, Arena> _arenas = [];
	private readonly Dictionary<NativeBumperWorld.Vehicle, Node3D> _boats = [];
	private double _sinceTick;

	private Arena? Find( Node3D root )
	{
		if ( _arenas.TryGetValue( root.GetInstanceId(), out var arena ) )
			return arena;
		if ( Level.ArenaRide( root ) is not { } info )
			return null;

		var cells = root.GetMeta( "footprint" ).AsGodotArray<Vector2I>();
		int middleX = (cells.Min( c => c.Y ) + cells.Max( c => c.Y ) + 1) * NativeBumperWorld.UnitsPerTile / 2;
		int middleY = (cells.Min( c => c.X ) + cells.Max( c => c.X ) + 1 - 2 * ColumnShift) * NativeBumperWorld.UnitsPerTile / 2;
		// 00669aa0 comes to the middle of the 5x5 shape in all four rotations.
		if ( _world.Create( info.Bumper!.BumperType, middleX - 0x600, middleY - 0x600 ) is not { } ride )
			return null;
		_world.SetSpeed( ride, info.Upgrades.FirstOrDefault()?.InitSpeed is > 0 and var speed ? speed : 50 );

		arena = new Arena( root, ride, info );
		var name = info.SupplementalMeshes[0];
		arena.Template = root.FindChildren( "*", "MeshInstance3D", true, false ).OfType<MeshInstance3D>()
			.FirstOrDefault( node => node.GetMeta( "dbg_model", "" ).AsString().Equals( name, System.StringComparison.OrdinalIgnoreCase ) );
		if ( arena.Template == null )
			GD.PushWarning( $"[Bumpers] '{root.Name}': no mesh '{name}', vehicles are not drawn" );
		var wad = root.GetMeta( "dbg_catalog_wad", "" ).AsString();
		var path = $"levels/{Level.CurrentLevel}/{root.GetMeta( "dbg_catalog_subdir", "rides" ).AsString()}/{wad}.wad/{name}";
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		if ( fs.FileExists( path ) )
		{
			arena.Bytes = fs.ReadAllBytes( path );
			arena.Model = new OpenTP.ModelFile( new System.IO.MemoryStream( arena.Bytes ) );
		}

		_arenas.Add( root.GetInstanceId(), arena );
		return arena;
	}

	/// <summary>The BUMP calls of the ride script (006a9804).</summary>
	public int? Call( Node3D root, int command, int value )
	{
		if ( Find( root ) is not { } arena )
			return null;
		// The template is the model, not a boat of its own.
		if ( arena.Template != null )
			arena.Template.Visible = false;
		var ride = arena.Ride;
		switch ( command )
		{
			case 1: return _world.Board( ride, value ) ? 1 : 0;
			case 2: return _world.TakeLeaver( ride );
			case 3: _world.Start( ride ); break;
			case 4: return _world.AddVehicle( ride ) != null ? 1 : 0;
			case 6: _world.Close( ride ); break;
			case 7: _world.Open( ride ); break;
			case 8: ride.Condition = value != 0 ? 2 : 0; break;
			case 9: ride.Condition = value != 0 ? 1 : 0; break;
			case 10: _world.KillAll( ride ); break;
			case 11: return ride.Vehicles;
			case 12: return _world.Seat( ride ) ? 1 : 0;
			case 13: ride.Duration = value * 30; return value;
			// 006a9a6a hands the negated argument over as it is.
			case 14: ride.Duration = -value; return value;
			case 16: return _world.RemoveVehicle( ride ) ? 1 : 0;
			// 5 reads a counter and 17 sets the speed from the script; neither is ported.
			default: return null;
		}

		return 0;
	}

	public override void _Process( double delta )
	{
		foreach ( var (id, arena) in _arenas.Where( pair => !IsInstanceValid( pair.Value.Root ) ||
			pair.Value.Root.IsQueuedForDeletion() ).ToList() )
		{
			_world.Remove( arena.Ride );
			_arenas.Remove( id );
		}

		_sinceTick = System.Math.Min( _sinceTick + delta, 8 * TickSeconds );
		for ( ; _sinceTick >= TickSeconds; _sinceTick -= TickSeconds )
			_world.Tick();
		Draw( (float)(_sinceTick / TickSeconds) );
	}

	private void Draw( float alpha )
	{
		if ( !Level.TryGetParkGround( out int minColumn, out int minRow, out _, out _, out _ ) )
			return;
		var alive = new HashSet<NativeBumperWorld.Vehicle>();
		foreach ( var vehicle in _world.Slots )
		{
			if ( vehicle == null || _arenas.Values.FirstOrDefault( a => a.Ride == vehicle.Ride ) is not { Template: { } template } arena )
				continue;
			alive.Add( vehicle );
			if ( !_boats.TryGetValue( vehicle, out var boat ) )
			{
				boat = new Node3D { Name = $"boat_{vehicle.Slot}" };
				var mesh = (MeshInstance3D)template.Duplicate();
				mesh.Transform = Transform3D.Identity;
				mesh.Visible = true;
				boat.AddChild( mesh );
				AddChild( boat );
				_boats.Add( vehicle, boat );
			}

			// 00695b70 draws each vehicle its velocity ahead by the time since the tick.
			float x = (vehicle.X + vehicle.Vx * alpha) / NativeBumperWorld.UnitsPerTile;
			float y = (vehicle.Y + vehicle.Vy * alpha) / NativeBumperWorld.UnitsPerTile;
			var local = new Vector3( (x - minRow) * TileGrid.TileWorldSize, 0, -(y + ColumnShift - minColumn) * TileGrid.TileWorldSize );
			var global = Level.GlobalTransform * local;
			global.Y = arena.Root.GlobalPosition.Y;
			boat.GlobalTransform = Float( arena, vehicle, global );
		}

		foreach ( var (vehicle, boat) in _boats.Where( pair => !alive.Contains( pair.Key ) ).ToList() )
		{
			boat.QueueFree();
			_boats.Remove( vehicle );
		}
	}

	// 00695b70: the yaw is the heading less half a turn; the height and tilt come from the
	// surface of the ride's model, sampled a vehicle radius ahead, behind and to each side.
	// Not ported: the bob of the type -1 boats.
	private Transform3D Float( Arena arena, NativeBumperWorld.Vehicle vehicle, Vector3 at )
	{
		var yaw = new Basis( Vector3.Up, Mathf.Pi - vehicle.Heading * Mathf.Tau / 512 );
		var reach = (float)arena.Ride.VehicleRadius / NativeBumperWorld.UnitsPerTile * TileGrid.TileWorldSize;
		var ahead = yaw * Vector3.Back * reach;
		var side = yaw * Vector3.Right * reach;
		arena.Surface ??= Surface( arena.Root );
		float Height( Vector3 offset ) => SurfaceHeight( arena.Surface, at + offset ) ?? at.Y;
		float front = Height( ahead ), back = Height( -ahead ), right = Height( side ), left = Height( -side );
		at.Y = (front + back + right + left) / 4;
		var forward = 2 * ahead + Vector3.Up * (front - back);
		var across = 2 * side + Vector3.Up * (right - left);
		var up = forward.Cross( across ).Normalized();
		var tilt = up.Y > 0 ? new Basis( new Quaternion( Vector3.Up, up ) ) : Basis.Identity;
		return new Transform3D( tilt * yaw, at );
	}

	// The triangles of the ride's model, without the vehicle template.
	private static Vector3[] Surface( Node3D root )
		=> root.FindChildren( "*", "MeshInstance3D", true, false ).OfType<MeshInstance3D>()
			.Where( node => node.Visible && node.Mesh != null && node.GetMeta( "dbg_model", "" ).AsString().Length > 0 )
			.SelectMany( node => node.Mesh.GetFaces().Select( vertex => node.GlobalTransform * vertex ) )
			.ToArray();

	private static float? SurfaceHeight( Vector3[] triangles, Vector3 at )
	{
		float? height = null;
		var from = new Vector3( at.X, at.Y + 1000, at.Z );
		for ( int i = 0; i + 2 < triangles.Length; i += 3 )
		{
			var hit = Geometry3D.RayIntersectsTriangle( from, Vector3.Down, triangles[i], triangles[i + 1], triangles[i + 2] );
			if ( hit.VariantType == Variant.Type.Nil )
				hit = Geometry3D.RayIntersectsTriangle( from, Vector3.Down, triangles[i], triangles[i + 2], triangles[i + 1] );
			if ( hit.VariantType != Variant.Type.Nil && !(hit.AsVector3().Y <= height) )
				height = hit.AsVector3().Y;
		}

		return height;
	}

	/// <summary>Where a person aboard sits: the seat marker of the vehicle's model.</summary>
	public bool TryGetRider( Node3D root, int person, out Vector3 global )
	{
		global = default;
		if ( !_arenas.TryGetValue( root.GetInstanceId(), out var arena ) )
			return false;
		foreach ( var (vehicle, boat) in _boats )
		{
			int seat = vehicle.Ride == arena.Ride ? vehicle.Riders.IndexOf( person ) : -1;
			if ( seat < 0 )
				continue;
			var marker = System.Numerics.Vector3.Zero;
			arena.Model?.TryGetMarker( arena.Bytes!, 0x80, seat + 1, out marker );
			global = boat.GlobalTransform * LevelLoader.GameToGodot( marker );
			return true;
		}

		return false;
	}
}
