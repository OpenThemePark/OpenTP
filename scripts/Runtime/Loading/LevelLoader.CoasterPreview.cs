using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Saved coaster designs drawn with the coaster's own pylon, track and car models. Cells,
/// levels and order come from the file and heights from the pylon pieces; the curve between
/// pylons is a stand-in, special pylons are drawn as standard ones and nobody rides.
/// </summary>
public partial class LevelLoader
{
	/// <summary>A design the player can take: its file, sign name and listed price.</summary>
	public sealed record CoasterDesign( string File, string Name, int Cost );

	private sealed record CoasterModels( MeshInstance3D[] Cap, MeshInstance3D[] Stack, MeshInstance3D[] Track,
		MeshInstance3D[] Car, MeshInstance3D[] Loop );

	// A loop's pylons carry bit 6 of their flags, the one it starts from bit 7 too.
	internal const int LoopStart = 0xC0, LoopEnd = 0x40;
	private const float LoopRadius = 14f;

	internal static int LoopOf( int flags ) => (flags & 0xC0) switch { LoopStart => 1, LoopEnd => 2, _ => 0 };

	/// <summary>The design the next placed coaster is built with, chosen in the build window.</summary>
	public string? ChosenCoasterDesign
	{
		get => _chosenCoaster;
		set
		{
			_chosenCoaster = value;
			_chosenDesign = value == null ? null : ReadCoaster( value );
		}
	}

	private string? _chosenCoaster;
	private OpenTP.CosFile? _chosenDesign;

	/// <summary>
	/// The ground the chosen design takes beside a ride's own, under its pylons, and its price.
	/// Nothing when no design is chosen for this ride.
	/// </summary>
	public (IReadOnlyList<Vector2I> Cells, int Cost) CoasterPlan( int objectId, Vector2I anchor, IEnumerable<Vector2I> building )
	{
		if ( _chosenDesign is not { } design || design.ObjectId != objectId )
			return ([], 0);
		var cells = design.Pylons.Select( p => anchor + new Vector2I( p.Cell.X, p.Cell.Y ) ).Distinct().Except( building ).ToList();
		return (cells, design.Cost);
	}

	// The player's designs, by the Info.Id of the ride each is built from.
	private static IEnumerable<(string File, OpenTP.CosFile Design)> InstalledCoasterDesigns()
	{
		if ( GameData.DataDirectory( OpenTP.GameTitle.Inc ) is not { } data )
			yield break;
		foreach ( var file in new[] { "my coasters", "My Coasters" }.Select( folder => Path.Combine( data, folder ) )
			.Where( Directory.Exists ).SelectMany( folder => Directory.GetFiles( folder, "*.cos" ) )
			.Distinct( StringComparer.Ordinal ).Order( StringComparer.Ordinal ) )
			if ( ReadCoaster( file ) is { } design )
				yield return (file, design);
	}

	public IReadOnlyList<CoasterDesign> CoasterDesignsFor( int objectId )
		=> InstalledCoasterDesigns().Where( d => d.Design.ObjectId == objectId )
			.Select( d => new CoasterDesign( d.File, $"{d.Design.NameFirst} {d.Design.NameSecond}".Trim(), d.Design.Cost ) )
			.ToList();

	/// <summary>The designs for this park's rides.</summary>
	public string[] CoasterDesigns()
	{
		int park = CurrentLevel.ToLowerInvariant() switch { "science" => 1, "water" => 2, "arabian" => 3, _ => 0 };
		return InstalledCoasterDesigns().Where( d => d.Design.ObjectId / 1000 == park ).Select( d => d.File ).ToArray();
	}

	private static OpenTP.CosFile? ReadCoaster( string file )
	{
		try
		{
			return OpenTP.CosFile.Parse( File.ReadAllBytes( file ) );
		}
		catch ( Exception e ) when ( e is IOException or InvalidDataException )
		{
			GD.PushWarning( $"[coaster] {file}: {e.Message}" );
			return null;
		}
	}

	/// <summary>The park's money, for the headless test.</summary>
	public int ParkBalance => Finance?.Balance ?? 0;

	/// <summary>Draws one of the park's designs on a map tile, replacing the last preview.</summary>
	public string ShowCoasterDesign( int index, Vector2I origin )
	{
		HideCoasterDesign();
		var files = CoasterDesigns();
		if ( files.Length == 0 || ReadCoaster( files[Mathf.PosMod( index, files.Length )] ) is not { } design ||
			 DrawCoaster( design.ObjectId, design.Pylons, origin ) is not { } holder )
			return "";
		holder.Name = "coaster_preview";
		return $"{design.NameFirst} {design.NameSecond}".Trim() + $" ({design.Pylons.Count} pylons)";
	}

	public void HideCoasterDesign()
	{
		if ( GetNodeOrNull( "coaster_preview" ) is not { } old )
			return;
		RemoveChild( old );
		old.QueueFree();
	}

	/// <summary>
	/// Builds the chosen design with a ride just placed, gone with it. The design's cells are
	/// read from the ride's anchor tile, which is not yet traced in Game.exe.
	/// </summary>
	public bool BuildChosenCoaster( Node3D ride, int objectId, Vector2I anchor )
	{
		if ( _chosenDesign is not { } design || design.ObjectId != objectId || DrawCoaster( design.ObjectId, design.Pylons, anchor ) is not { } holder )
			return false;
		TieToRide( holder, ride, anchor );
		return true;
	}

	private readonly Dictionary<ulong, CoasterTrain> _trains = new();

	/// <summary>The train of a placed ride's track, if it has one.</summary>
	public CoasterTrain? TrainOf( Node3D ride ) => _trains.GetValueOrDefault( ride.GetInstanceId() );

	private void TieToRide( Node3D track, Node3D ride, Vector2I anchor )
	{
		var id = ride.GetInstanceId();
		ride.SetMeta( TrackMeta, track.GetMeta( TrackMeta ) );
		if ( track.GetNodeOrNull<CoasterTrain>( "train" ) is { } train )
		{
			train.Park( track.ToLocal( MapTileCentre( anchor ) ) );
			_trains[id] = train;
		}
		ride.TreeExiting += () =>
		{
			_trains.Remove( id );
			if ( IsInstanceValid( track ) )
				track.QueueFree();
		};
	}

	/// <summary>A NaN turn faces the pylon along the rail. An open track has no train yet.</summary>
	private Node3D? DrawCoaster( int objectId, IReadOnlyList<OpenTP.CosPylon> pylons, Vector2I origin, bool closed = true )
	{
		if ( ModelsOfCoaster( objectId ) is not { } models || pylons.Count < 2 )
			return null;
		var holder = new Node3D { Name = "coaster" };
		AddChild( holder, forceReadableName: true );
		Remember( holder, pylons, closed );

		var capBox = Bounds( models.Cap );
		var capCentre = capBox.GetCenter() with { Y = 0 };
		// The pylon's top carries the track; a stacked level is as high as its own piece, and
		// the rides without one repeat the pylon.
		var stack = models.Stack.Length > 0 ? models.Stack : models.Cap;
		var stackBox = Bounds( stack );
		float top = capBox.End.Y, level = stackBox.Size.Y;
		var trackBox = models.Track.Length > 0 ? Bounds( models.Track ) : new Aabb( new( -1, -0.5f, -5 ), new( 2, 1, 10 ) );

		var feet = pylons.Select( pylon =>
			holder.ToLocal( MapTileCentre( origin + new Vector2I( pylon.Cell.X, pylon.Cell.Y ) ) ) ).ToArray();
		int Next( int i, int by ) => closed ? Mathf.PosMod( i + by, feet.Length ) : Math.Clamp( i + by, 0, feet.Length - 1 );
		var tops = pylons.Select( ( pylon, at ) =>
		{
			var foot = feet[at];
			var along = feet[Next( at, 1 )] - feet[Next( at, -1 )];
			float yaw = float.IsNaN( pylon.ValueE0 ) ? Mathf.Atan2( along.X, along.Z ) : pylon.ValueE0;
			var turn = new Transform3D( new Basis( Vector3.Up, yaw ), foot ) *
				new Transform3D( Basis.Identity, -capCentre );
			for ( int i = 0; i < pylon.Kind; i++ )
				Stamp( holder, stack, turn.Translated( Vector3.Up * (i * level - stackBox.Position.Y) ) );
			Stamp( holder, LoopOf( pylon.Flags ) != 0 && models.Loop.Length > 0 ? models.Loop : models.Cap,
				turn.Translated( Vector3.Up * (pylon.Kind * level) ) );
			return foot + Vector3.Up * (top + pylon.Kind * level + trackBox.Size.Y / 2);
		} ).ToArray();

		var curve = new Curve3D();
		var loops = new List<(Vector3 From, Vector3 To)>();
		for ( int i = 0; i < (closed ? tops.Length + 1 : tops.Length); i++ )
		{
			var tangent = (tops[Next( i % tops.Length, 1 )] - tops[Next( i % tops.Length, -1 )]) / 6;
			int here = i % tops.Length, after = (here + 1) % tops.Length;
			if ( LoopOf( pylons[here].Flags ) != 1 || LoopOf( pylons[after].Flags ) != 2 || i == tops.Length )
			{
				// The end of a loop leaves it the way it was going.
				if ( here > 0 && LoopOf( pylons[here].Flags ) == 2 && LoopOf( pylons[here - 1].Flags ) == 1 )
					tangent = LoopSpeed( tops[here - 1], tops[here], 1 ) / (3 * LoopSteps);
				curve.AddPoint( tops[here], -tangent, tangent );
				continue;
			}
			var (a, b) = (tops[here], tops[after]);
			for ( int step = 0; step < LoopSteps; step++ )
			{
				float t = step / (float)LoopSteps;
				var speed = LoopSpeed( a, b, t ) / (3 * LoopSteps);
				curve.AddPoint( LoopPoint( a, b, t ), step == 0 ? -tangent : -speed, speed );
			}
			loops.Add( (a, b) );
		}
		var track = models.Track;
		MeshInstance3D? plain = null;
		if ( track.Length == 0 )
		{
			// Water rides generate their trough from cross-sections, not traced yet.
			plain = new MeshInstance3D
			{
				Mesh = new BoxMesh { Size = trackBox.Size },
				MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color( 0.45f, 0.3f, 0.2f ) },
			};
			track = [plain];
		}
		float length = curve.GetBakedLength();
		var spans = loops.Select( l => (From: curve.GetClosestOffset( l.From ), To: curve.GetClosestOffset( l.To ),
			Way: ((l.To - l.From) with { Y = 0 }).Normalized()) ).ToArray();
		// Upside down at the top of a loop, level everywhere else.
		Vector3 Up( float at )
		{
			foreach ( var span in spans )
				if ( at > span.From && at < span.To )
				{
					float turned = Mathf.Tau * (at - span.From) / (span.To - span.From);
					return Vector3.Up * Mathf.Cos( turned ) - span.Way * Mathf.Sin( turned );
				}
			return Vector3.Up;
		}
		int pieces = Mathf.Max( 1, Mathf.RoundToInt( length / (trackBox.Size.Z / 2) ) );
		for ( int i = 0; i < pieces; i++ )
		{
			var from = curve.SampleBaked( length * i / pieces, true );
			var to = curve.SampleBaked( length * (i + 1) / pieces, true );
			var piece = to - from;
			if ( piece.LengthSquared() < 0.01f )
				continue;
			var facing = Facing( piece.Normalized(), Up( length * (i + 0.5f) / pieces ) );
			Stamp( holder, track, new Transform3D( facing * Basis.FromScale( new Vector3( 1, 1, piece.Length() / trackBox.Size.Z ) ),
				(from + to) / 2 ) * new Transform3D( Basis.Identity, -trackBox.GetCenter() ) );
		}

		if ( closed && models.Car.Length > 0 )
		{
			// Five cars, as the game groups them, down in the trough of the track.
			var carBox = Bounds( models.Car );
			var seat = new Vector3( -carBox.GetCenter().X, -trackBox.Size.Y / 2 - carBox.Position.Y + 1f, -carBox.GetCenter().Z );
			var cars = Enumerable.Range( 0, 5 ).Select( _ =>
			{
				var car = new Node3D();
				Stamp( car, models.Car, new Transform3D( Basis.Identity, seat ) );
				return car;
			} ).ToArray();
			var train = new CoasterTrain();
			holder.AddChild( train );
			train.Init( curve, cars, carBox.Size.Z + 0.5f, Up );
		}

		plain?.Free();
		foreach ( var part in models.Cap.Concat( models.Stack ).Concat( models.Track ).Concat( models.Car ).Concat( models.Loop ) )
			part.Free();
		return holder;
	}

	/// <summary>The pieces in a ride's own archive; they are named differently from ride to ride.</summary>
	private CoasterModels? ModelsOfCoaster( int objectId )
	{
		var ride = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == objectId );
		if ( ride == null || string.IsNullOrEmpty( ride.WadPath ) )
			return null;

		var textures = new Dictionary<string, ImageTexture>( GetOrBuildTerrainTextureCache(), StringComparer.OrdinalIgnoreCase );
		foreach ( var entry in GetOrLoadWadTextureCache( ride.WadPath ) )
			textures[entry.Key] = entry.Value;

		// The loader merges a model into one instance: one part at a time is spawned by leaving
		// the others without faces, which keeps the transform hierarchy whole.
		MeshInstance3D[] Part( Func<string, bool> wanted, params string[] files )
		{
			var file = files.FirstOrDefault( name => _fs.FileExists( $"{ride.WadPath}/{name}" ) );
			if ( file == null )
				return [];
			var model = new OpenTP.ModelFile( new MemoryStream( _fs.ReadAllBytes( $"{ride.WadPath}/{file}" ) ) );
			bool any = false;
			foreach ( var mesh in model.Meshes )
				if ( wanted( mesh.Name.TrimEnd( '\0' ).ToLowerInvariant() ) )
					any = true;
				else
					mesh.Indices = [];
			if ( !any )
				return [];
			// Kept off the tree: the stamps copy the mesh and its transform.
			var template = new Node3D();
			SpawnModel( model, file, textures, template, out _ );
			var parts = template.GetChildren().OfType<MeshInstance3D>().ToArray();
			foreach ( var part in parts )
				template.RemoveChild( part );
			template.Free();
			return parts;
		}

		string[] pylons = ["stdpylon.MD2", "pylon.MD2", "pole.MD2"];
		var cap = Part( name => name.Contains( "pylon" ), pylons );
		if ( cap.Length == 0 )
			return null;
		return new CoasterModels( cap, Part( name => name is "cc_stack" or "stack", pylons ),
			Part( _ => true, "track.MD2" ), Part( _ => true, "car.MD2", "cart.MD2" ),
			Part( name => name.Contains( "pylon" ), "looppylon.MD2", "loopyl.MD2", "lppylon.MD2" ) );
	}

	private const int LoopSteps = 12;

	// A turn of the circle while moving from one pylon to the other. The original's own loop
	// spline is not traced.
	private static Vector3 LoopPoint( Vector3 a, Vector3 b, float t )
	{
		var way = ((b - a) with { Y = 0 }).Normalized();
		return a.Lerp( b, t ) + way * LoopRadius * Mathf.Sin( Mathf.Tau * t ) +
			Vector3.Up * LoopRadius * (1 - Mathf.Cos( Mathf.Tau * t )) +
			// Aside, so that the way up and the way down do not cross.
			way.Cross( Vector3.Up ) * 4f * Mathf.Sin( Mathf.Pi * t );
	}

	private static Vector3 LoopSpeed( Vector3 a, Vector3 b, float t )
		=> (LoopPoint( a, b, t + 0.001f ) - LoopPoint( a, b, t - 0.001f )) / 0.002f;

	internal static Basis Facing( Vector3 forward, Vector3 up )
		=> Basis.LookingAt( forward, Math.Abs( forward.Dot( up.Normalized() ) ) > 0.99f ? Vector3.Right : up );

	private static Aabb Bounds( MeshInstance3D[] parts )
		=> parts.Select( part => part.Transform * part.Mesh.GetAabb() ).Aggregate( (a, b) => a.Merge( b ) );

	private static void Stamp( Node3D holder, MeshInstance3D[] parts, Transform3D at )
	{
		foreach ( var part in parts )
		{
			var copy = (MeshInstance3D)part.Duplicate( 0 );
			holder.AddChild( copy );
			copy.Transform = at * part.Transform;
		}
	}
}
