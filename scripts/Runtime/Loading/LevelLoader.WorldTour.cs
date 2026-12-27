using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;

public partial class LevelLoader
{
	private readonly Dictionary<Node3D, JurassicBirds> _jurassic = new();
	private readonly FlyingRideIslandTable _tourOwners = new();
	private ScienceTourTerrain? _tourGround;
	private FlyingRideAngleCore? _tourAngles;

	internal bool IsJurassicTour( TpiObjectInfo info ) => IsWorldPark && CurrentLevel == "jungle" &&
		info is { Id: 1170, IsSpecial: false, HasQueue: true, RunsContinuously: true, SupplementalMeshes.Length: > 0 } &&
		info.SupplementalMeshes[0].Equals( "Bird.md2", StringComparison.OrdinalIgnoreCase );

	// 0052bd10..0052bd52 and 0055ab50..0055abe3. Each extreme is a
	// fence post, not the last occupied ground cell. Keep a 3.5-tile inset.
	private FlyingRideNavigationMap JurassicBounds()
	{
		var posts = _landRail.Keys.Select( RelativeLandPoint ).ToArray();
		var field = _terrainHeightField!;
		return new( posts.Min( p => p.X ) * 3000 + 0x2904, posts.Max( p => p.X ) * 3000 - 0x2904,
			posts.Min( p => p.Y ) * 3000 + 0x2904, posts.Max( p => p.Y ) * 3000 - 0x2904, field.Width, field.Depth );
	}

	private void UpdateTourGround()
	{
		if ( _tourGround == null ) return;
		_tourGround.SetWorldBounds( JurassicBounds() );
		_tourGround.ClearOwners();
		foreach ( var pair in _jurassic ) pair.Value.BindHeight( _tourGround );
	}

	private void EndWorldTours()
	{
		_tourGround = null;
		foreach ( var site in _jurassic.Keys.ToArray() ) EndWorldTour( site );
		_tourAngles?.Dispose();
		_tourAngles = null;
	}

	internal void EndWorldTour( Node3D site )
	{
		if ( !_jurassic.Remove( site, out var birds ) ) return;
		birds.End();
		if ( _landRail.Count != 0 && _terrainHeightField != null ) UpdateTourGround();
	}

	// Bind before the dispatcher starts using the queue. An unlinked station
	// has no passengers, no script clock and consumes no map random values.
	internal void BindWorldTour( Node3D site, TpiObjectInfo info, int serial )
	{
		if ( !IsJurassicTour( info ) || _jurassic.ContainsKey( site ) || _terrainHeightField == null ||
			Visitors == null || !site.HasMeta( "footprint" ) || _landRail.Count == 0 || _jurassic.Count >= 99 ||
			site.GetChildren().OfType<GodotRideVM>().FirstOrDefault( child => child.IsJurassicScript ) is not { } vm ||
			_terrainModule.PlacedTurns( site ) is not int turns || ScienceAngleLibrary() is not { } path ) return;
		var cells = site.GetMeta( "footprint" ).AsGodotArray<Vector2I>();
		if ( cells.Count == 0 ) return;
		int x = cells.Min( c => c.Y ) - _landOrigin.Y;
		int z = cells.Min( c => c.X ) - _landOrigin.X;
		if ( x < 0 || z < 0 || x + 3 > _terrainHeightField.Width || z + 3 > _terrainHeightField.Depth ) return;
		// 00554318 reads script serial and two resource handles. OpenTP
		// assigns the local ride ID and station cell as persistent keys.
		var registry = new WorldTourFlight.Binding( serial, checked((ushort)(1 + x + z * 128)), AngleOfTurns( turns ) );
		Node3D? models = null;
		try
		{
			const string folder = "levels/jungle/rides/tourride";
			byte[] Read( string name ) => _fs.ReadAllBytes( ResolveCaseInsensitiveCompanionPath( folder, name ) );
			var bytes = Read( "Tourride.MD2" );
			var station = new OpenTP.ModelFile( new MemoryStream( bytes ) );
			if ( !station.TryGetMarker( bytes, 0x800, 99, out var point ) ) return;
			var local = ToLocal( site.ToGlobal( GameToGodot( point + OpenTP.ModelTransformComposer.FootprintRecentering( station.Meshes ) ) ) );
			var marker = new FlyingRideTourPosition( local.X, local.Y, -local.Z );
			var height = OpenTP.FlyingRideTerrainSource.FromBytes( bytes, Read( "tourride.hmp" ), 3, 3 );
			var birdBytes = Read( "Bird.MD2" );
			var bird = new OpenTP.ModelFile( new MemoryStream( birdBytes ) );
			var seats = new (Transform3D Frame, uint Flags)[WorldTourFlight.Seats];
			for ( int i = 0; i < seats.Length; ++i )
			{
				if ( !bird.TryGetMarkerTransform( birdBytes, 0x80, i + 1, out var seat, out uint flags ) ) return;
				seats[i] = (ConvertGamePlacementToGodotTransform( seat ), flags);
			}
			_tourAngles ??= FlyingRideAngleCore.Load( path );
			_tourGround ??= new ScienceTourTerrain( _tourOwners, _terrainHeightField, JurassicBounds() );
			var textures = new Dictionary<string, ImageTexture>( GetOrBuildTerrainTextureCache(), StringComparer.OrdinalIgnoreCase );
			foreach ( var pair in GetOrLoadWadTextureCache( folder + ".wad" ) ) textures[pair.Key] = pair.Value;
			models = new Node3D { Name = $"JurassicTours_{serial}" };
			// tp.exe 0055aa80 starts a clip on the bird itself. The file
			// table at 006fe6bc is the same as RseClips (00462392..00462508).
			var motions = new Dictionary<int, (string File, OpenTP.ModelFile.CompactAnimationData Data)>();
			foreach ( int id in new[] { 0, 3, 4, 5, 6, 9, 10, 11 } )
			{
				string file = OpenTP.RseClips.FileNames( "Bird", id, 0 ).Last();
				var source = new OpenTP.ModelFile( new MemoryStream( Read( file ) ) );
				if ( source.CompactAnimation is { } animation ) motions.Add( id, (file, animation) );
			}
			var clips = new Dictionary<(int Handle, int Animation), Node>();
			for ( int i = 1; i <= WorldTourFlight.MaxBirds; i++ )
			{
				var model = new Node3D { Name = $"Bird_{i}", Visible = false };
				models.AddChild( model );
				if ( !SpawnModel( bird, "Bird.MD2", textures, model, out var spawned ) || spawned == null ) return;
				var animated = new HashSet<MeshInstance3D>();
				foreach ( var (id, clip) in motions )
				{
					int before = _compactTerrainAnimations.Count;
					BindCompactAnimationToSpawnedMesh( spawned, clip.File, "Bird", clip.Data, animated, true, false );
					if ( before < _compactTerrainAnimations.Count ) clips.Add( (i, id), _compactTerrainAnimations[before].MetadataNode );
				}
			}
			var birds = new JurassicBirds( this, site, vm, _tourOwners, Visitors.MapRandom, _tourAngles, _tourGround,
				height, x, z, registry, marker, models, seats, clips );
			if ( !birds.Begin( _tourOwners, Visitors.MapRandom ) ) return;
			foreach ( var mesh in site.FindChildren( "*", "MeshInstance3D", true, false ).OfType<MeshInstance3D>() )
				if ( mesh.GetMeta( "dbg_model", "" ).AsString().Equals( "Bird.MD2", StringComparison.OrdinalIgnoreCase ) )
					mesh.Visible = false;
			_jurassic.Add( site, birds );
			UpdateTourGround();
			AddChild( models );
			models = null;
			GD.Print( $"[Jurassic Tours] Ride {serial} at {x},{z} angle {registry.Degrees} marker {marker} map {_tourGround.Map}" );
		}
		catch ( Exception error ) when ( error is IOException or InvalidDataException or DllNotFoundException or
			BadImageFormatException or EntryPointNotFoundException or NotSupportedException or ArgumentException )
		{
			GD.PushWarning( $"[Jurassic Tours] {error.Message}" );
		}
		finally
		{
			if ( models != null ) { ReleaseCatalogPreviewNode( models ); models.Free(); }
		}
	}

	private sealed class JurassicBirds( LevelLoader park, Node3D site, GodotRideVM vm, FlyingRideIslandTable table,
		FlyingRideMapRandomState random, FlyingRideAngleCore angle, ScienceTourTerrain terrain, OpenTP.FlyingRideTerrainSource height,
		int x, int z, WorldTourFlight.Binding registry, FlyingRideTourPosition marker, Node3D models,
		(Transform3D Frame, uint Flags)[] seats, Dictionary<(int Handle, int Animation), Node> clips )
		: FlyingRideTerrainAngleEnvironment( table, random, FlyingRideNumericAdmission.MaskedExceptionsPrecision53, angle, terrain, terrain )
	{
		private readonly Dictionary<(int Handle, int Seat), int> _passengers = new();
		private readonly Dictionary<int, int> _playing = new();
		private WorldTourFlight _flight = null!;
		private Node3D Bird( int handle ) => models.GetChild<Node3D>( handle - 1 );
		public override FlyingRideNavigationMap Map => terrain.Map;
		public void BindHeight( ScienceTourTerrain ground ) => ground.BindWorldStation( height, x, z, site.Position.Y );
		public bool Begin( FlyingRideIslandTable owners, FlyingRideMapRandomState stream )
		{
			_flight = new WorldTourFlight( registry, owners, stream, this );
			if ( !vm.BindWorldTour( _flight, Reattach, Draw, CaptureClips, RestoreClips ) ) return false;
			park.Calendar.RideScriptTick += Script;
			park.Calendar.FlyingRideTick += Move;
			site.TreeExiting += Exit;
			return true;
		}
		private void Exit() => park.EndWorldTour( site );
		public void End()
		{
			park.Calendar.RideScriptTick -= Script;
			park.Calendar.FlyingRideTick -= Move;
			if ( IsInstanceValid( site ) ) site.TreeExiting -= Exit;
			_flight.Destroy();
			if ( IsInstanceValid( vm ) ) vm.UnbindWorldTour();
			if ( IsInstanceValid( models ) )
			{
				park.ReleaseCatalogPreviewNode( models );
				models.QueueFree();
			}
		}
		private void Move() { if ( !park.HoldingRestoredFrame ) _flight.Tick(); }
		private void Script( int count )
		{
			if ( !park.HoldingRestoredFrame && _flight.ScriptDue( count ) && park.Visitors?.SpeedOf( site ) is int speed )
				vm.StepWorldTour( speed );
		}
		private void Draw( bool restored ) => _flight.Draw( park.Calendar.FlightElapsedMilliseconds, restored, Render );
		private void Render( int handle, ScienceTourPresentation frame )
		{
			var m = frame.GodotMatrix();
			var basis = new Basis( new Vector3( m.M11, m.M12, m.M13 ),
				new Vector3( m.M21, m.M22, m.M23 ), new Vector3( m.M31, m.M32, m.M33 ) );
			Bird( handle ).Transform = new Transform3D( basis, new Vector3( m.M41, m.M42, m.M43 ) );
		}
		public bool Rider( int person, out Vector3 global, out RiderView.Seat? seat )
		{
			foreach ( var (key, id) in _passengers )
			{
				if ( id != person ) continue;
				var marker = seats[key.Seat - 1];
				var frame = Bird( key.Handle ).GlobalTransform * marker.Frame;
				global = frame.Origin;
				seat = new RiderView.Seat( frame.Basis, marker.Flags );
				return true;
			}
			global = default;
			seat = null;
			return false;
		}

		// tp.exe 0044b220 returns part zero for (0x800,99) on Jungle Tourride.MD2.
		public override int ResolveConstructionPart( int asset, int category, int ordinal )
			=> asset == registry.Station && category == 0x800 && ordinal == 99 ? 0 : -1;
		public override FlyingRideTourPosition ReadConstructionPosition( int asset, int part )
			=> asset == registry.Station && part == 0 ? marker : throw new InvalidDataException( "Unknown Jungle station." );
		public override int ReadConstructionAngle( int asset ) => registry.Degrees;
		public override FlyingRideIslandState AllocateIslandImage() => new();
		public override void FreeIslandImage( FlyingRideIslandState image ) { }
		public override int CreateModel( ushort type )
		{
			if ( type != registry.Station ) throw new InvalidDataException( "Unknown Jungle model." );
			for ( int i = 1; i <= WorldTourFlight.MaxBirds; ++i )
				if ( !Bird( i ).Visible ) { Bird( i ).Visible = true; return i; }
			throw new InvalidDataException( "Exceeded Jungle bird capacity." );
		}
		private void Reattach( int handle, int animation, int a, int b )
		{
			Bird( handle ).Visible = true;
			ConfigureModel( handle, animation, a, b );
		}
		public override int FindModelPart( int model, int category, int ordinal )
			=> category == 0x80 && ordinal > 0 && ordinal <= seats.Length ? ordinal : -1;
		public override void AttachModelPart( int model, int part, int payload ) => _passengers[(model, part)] = payload;
		public override void RemoveModelPart( int model, int part ) => _passengers.Remove( (model, part) );
		public override void ReleaseModel( int model )
		{
			for ( int i = 1; i <= seats.Length; ++i ) _passengers.Remove( (model, i) );
			if ( IsInstanceValid( models ) )
			{
				StopClip( model );
				Bird( model ).Visible = false;
			}
		}
		private void StopClip( int handle )
		{
			if ( _playing.Remove( handle, out int id ) && clips.TryGetValue( (handle, id), out var node ) &&
				IsInstanceValid( node ) ) park.StopAnimation( node );
		}
		public override void ConfigureModel( int model, int animation, int section, int loop )
		{
			if ( section != 0 || !clips.TryGetValue( (model, animation), out var clip ) ) return;
			StopClip( model );
			bool started = loop == 0 ? park.StartRseCompactAnimation( clip ) : park._animationModule.LoopRseCompactAnimation( clip );
			if ( started ) _playing[model] = animation;
		}
		private GodotRideVM.ClipState[] CaptureClips()
		{
			var result = new List<GodotRideVM.ClipState>();
			foreach ( var (handle, id) in _playing.OrderBy( p => p.Key ) )
				if ( park.CaptureClip( clips[(handle, id)], handle, id ) is { } clip ) result.Add( clip );
			return result.ToArray();
		}
		private void RestoreClips( GodotRideVM.ClipState[] saved )
		{
			foreach ( var clip in saved )
			{
				if ( !clips.TryGetValue( (clip.Channel, clip.Index), out var node ) || !Bird( clip.Channel ).Visible )
					throw new InvalidDataException( "Unknown Jungle bird clip." );
				if ( !park.EnableAnimations ) continue;
				if ( !_playing.TryGetValue( clip.Channel, out int id ) || id != clip.Index )
					throw new InvalidDataException( "Mismatched Jungle bird clip." );
				park.RestoreClip( node, clip );
			}
		}
		// World EventMap.RSE has its own sound IDs. Do not route them
		// through an Inc bank. No synthetic sound or controller handles.
		public override int CreateResource( int template, FlyingRideVector position ) => 0;
		public override int ResolveResource( int type, int selector ) => 0;
		public override int AdjustResource( int handle, int resource, int amount ) => 0;
		public override int MoveResource( int handle, int x, int y, int z ) => 0;
		public override int CreateController( int type, int x, int y, int z, int flags ) => 0;
		public override void ReleaseResource( int handle ) { }
		public override void ReleaseTail( int handle ) { }
		public override void PlayModeSound( int x, int y, int z ) { }
	}
}
