using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;

public partial class LevelLoader
{
	private SciencePlane? _plane;
	internal void DrawScienceFlight( bool restored ) => _plane?.Draw( restored );
	internal GodotRideVM? ScienceStation => _plane?.Station;
	private FlyingRideAngleCore? _flightAngles;
	private void ReleaseScienceFlight()
	{
		_plane?.End();
		_plane = null;
		_flightAngles?.Dispose();
		_flightAngles = null;
	}

	private static string? ScienceAngleLibrary()
	{
		string? path = System.Environment.GetEnvironmentVariable( "OPENTPI_FLYINGRIDE_ANGLE_LIBRARY" );
		if ( string.IsNullOrEmpty( path ) )
			path = ProjectSettings.GlobalizePath( "res://native/libopentpi_flyingride_angle.so" );
		return FlyingRideAngleCore.IsSupportedPlatform && File.Exists( path ) ? path : null;
	}

	// Science's fixed site is present before purchase. 005e8302 changes
	// VAR_SPECIAL on the existing context, without registering a new plane.
	private void BindScienceFlight()
	{
		if ( CurrentLevel != "science" || IsWorldPark || Visitors == null || _terrainHeightField == null ||
			GetNodeOrNull<Node3D>( "rides/tourride" ) is not { } site || !site.HasMeta( SpecialFootprintMeta ) ||
			site.GetNodeOrNull<GodotRideVM>( "tourride_rse" ) is not { IsUnbuiltSpecial: true } vm ) return;
		var cells = site.GetMeta( SpecialFootprintMeta ).AsGodotArray<Vector2I>();
		int x = cells.Min( c => c.Y ) - _bbMinTy;
		int z = cells.Min( c => c.X ) - _bbMinTx;
		if ( cells.Count != 35 || x != 78 || z != 23 || !Mathf.IsZeroApprox( site.Rotation.Y ) ) return;
		if ( ScienceAngleLibrary() is not { } path )
		{
			GD.PushWarning( "[High Flyer] Native x87 angle provider unavailable." );
			return;
		}

		FlyingRideAngleCore? angle = null;
		Node3D? model = null;
		try
		{
			const string folder = "levels/science/rides/tourride";
			byte[] Read( string name ) => _fs.ReadAllBytes( ResolveVfsPath( $"{folder}/{name}" ) );
			var bytes = Read( "tourride.MD2" );
			var station = new OpenTP.ModelFile( new MemoryStream( bytes ) );
			if ( !station.TryGetMarker( bytes, 0x800, 99, out var point ) ) return;
			var local = ToLocal( site.ToGlobal( GameToGodot( point + OpenTP.ModelTransformComposer.FootprintRecentering( station.Meshes ) ) ) );
			var marker = new FlyingRideTourPosition( local.X, local.Y, -local.Z );
			var surface = OpenTP.FlyingRideTerrainSource.FromBytes( bytes, Read( "tourride.hmp" ), 5, 7 );
			var planeBytes = Read( "plane.MD2" );
			var plane = new OpenTP.ModelFile( new MemoryStream( planeBytes ) );
			var seats = new Vector3[10];
			for ( int i = 0; i < seats.Length; ++i )
			{
				if ( !plane.TryGetMarker( planeBytes, 0x80, i + 1, out var seat ) ) return;
				seats[i] = GameToGodot( seat );
			}
			angle = FlyingRideAngleCore.Load( path );
			model = new Node3D { Name = "ScienceFlight", Visible = false };
			var textures = new Dictionary<string, ImageTexture>( GetOrBuildTerrainTextureCache(), StringComparer.OrdinalIgnoreCase );
			foreach ( var pair in GetOrLoadWadTextureCache( folder + ".wad" ) ) textures[pair.Key] = pair.Value;
			if ( !SpawnModel( plane, "plane.MD2", textures, model, out _ ) ) return;
			var view = model;
			// 005dc73b / 005dd830, LDMTEJBO +184, and 006a9464. The 14
			// original Science parks all use the same fixed station registry.
			var binding = ScienceTourScript.Registry;
			var flight = new ScienceTourFlight( binding, Visitors.MapRandom,
				(table, random) => new SciencePlane( table, random, angle, _terrainHeightField, binding,
					marker, view, seats, this, site, vm ) );
			var host = (SciencePlane)flight.Environment;
			host.Terrain.BindStation( surface, x, z, site.Position.Y );
			if ( !vm.BindScienceTour( flight, host.Reattach ) ) return;
			foreach ( var mesh in site.FindChildren( "*", "MeshInstance3D", true, false ).OfType<MeshInstance3D>() )
				if ( mesh.GetMeta( "dbg_model", "" ).AsString().Equals( "plane.MD2", StringComparison.OrdinalIgnoreCase ) )
					mesh.Visible = false;
			AddChild( model );
			_plane = host;
			host.Begin( flight );
			_flightAngles = angle;
			model = null;
			angle = null;
			GD.Print( $"[High Flyer] Bound Science station {marker}, map {host.Map}" );
		}
		catch ( Exception error ) when ( error is IOException or InvalidDataException or DllNotFoundException or
			BadImageFormatException or EntryPointNotFoundException or NotSupportedException or ArgumentException )
		{
			GD.PushWarning( $"[High Flyer] {error.Message}" );
		}
		finally
		{
			model?.Free();
			angle?.Dispose();
		}
	}

	private sealed class SciencePlane( FlyingRideIslandTable table, FlyingRideMapRandomState random,
		FlyingRideAngleCore angle, OpenTP.TerrainHeightField ground, ScienceTourFlight.Binding registry,
		FlyingRideTourPosition marker, Node3D model, Vector3[] seats, LevelLoader level, Node3D site, GodotRideVM vm )
		: ScienceTourEnvironment( table, random, angle, ground, registry.StationAsset, marker, 0 )
	{
		private ScienceTourFlight _flight = null!;
		private readonly Dictionary<int, int> _passengers = [];
		private bool _disposed;

		public void Begin( ScienceTourFlight flight )
		{
			_flight = flight;
			level.Calendar.RideScriptTick += Script;
			level.Calendar.FlyingRideTick += Move;
			site.TreeExiting += level.ReleaseScienceFlight;
		}

		public void End()
		{
			if ( _disposed ) return;
			_disposed = true;
			level.Calendar.RideScriptTick -= Script;
			level.Calendar.FlyingRideTick -= Move;
			if ( IsInstanceValid( site ) ) site.TreeExiting -= level.ReleaseScienceFlight;
			_flight.Destroy();
			if ( IsInstanceValid( model ) ) model.QueueFree();
		}

		public GodotRideVM? Station => !_disposed && !vm.IsUnbuiltSpecial ? vm : null;
		private void Script( int count ) => vm.StepScienceTour( count, level.Visitors?.SpeedOf( site ) ?? 60 );
		private void Move()
		{
			if ( level.HoldingRestoredFrame ) return;
			_flight.TickMovement();
		}

		public void Draw( bool restored )
		{
			if ( _disposed ) return;
			var frame = restored ? ScienceTourPresentation.Read( _flight )
				: ScienceTourPresentation.Draw( _flight, level.Calendar.FlightElapsedMilliseconds );
			if ( frame is not { } pose ) return;
			var m = pose.GodotMatrix();
			var basis = new Basis( new Vector3( m.M11, m.M12, m.M13 ),
				new Vector3( m.M21, m.M22, m.M23 ), new Vector3( m.M31, m.M32, m.M33 ) );
			model.Transform = new Transform3D( basis, new Vector3( m.M41, m.M42, m.M43 ) );
		}

		public ScienceTourFlight.Handles Reattach( ScienceTourFlight.Reattachment state )
		{
			_passengers.Clear();
			foreach ( var rider in state.Passengers ) AttachModelPart( state.Previous.Model, rider.PartOrdinal, rider.Person );
			model.Visible = state.Previous.Model != 0;
			return state.Previous;
		}

		public bool Rider( Node3D root, int person, out Vector3 global )
		{
			global = default;
			if ( _disposed || root != site || !model.Visible ) return false;
			foreach ( var (ordinal, id) in _passengers )
				if ( id == person ) { global = model.ToGlobal( seats[ordinal - 1] ); return true; }
			return false;
		}

		// 006b2080 creates just one model for this script. Only the logical
		// slot survives a checkpoint. Godot node IDs are never serialized.
		public override int CreateModel( ushort type )
		{
			if ( type != registry.EntitySlot ) throw new InvalidDataException( "Unknown Science plane." );
			model.Visible = true;
			return 1;
		}
		public override int FindModelPart( int handle, int category, int ordinal )
			=> category == 0x80 && ordinal > 0 && ordinal <= seats.Length ? ordinal : -1;
		public override void AttachModelPart( int handle, int part, int payload ) => _passengers[part] = payload;
		public override void RemoveModelPart( int handle, int part ) => _passengers.Remove( part );
		public override void ReleaseModel( int handle )
		{
			_passengers.Clear();
			if ( IsInstanceValid( model ) ) model.Visible = false;
		}
		public override void ConfigureModel( int handle, int animation, int a, int b ) => model.SetMeta( "tour_animation", animation );
		// Science EventMap.RSE resolves sound slots 0 and 10 to zero.
		public override int CreateResource( int template, FlyingRideVector position ) => 0;
		public override int ResolveResource( int type, int selector ) => 0;
		public override int AdjustResource( int handle, int resource, int amount ) => 0;
		public override int MoveResource( int handle, int x, int y, int z ) => 0;
		public override int CreateController( int type, int x, int y, int z, int flags ) => 0;
		public override void ReleaseResource( int handle ) { }
		public override void PlayModeSound( int x, int y, int z ) { }
	}
}
