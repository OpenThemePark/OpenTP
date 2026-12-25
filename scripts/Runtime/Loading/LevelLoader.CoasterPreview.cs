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

	private sealed record CoasterModels( MeshInstance3D[] Cap, MeshInstance3D[] Stack, MeshInstance3D[] Car,
		MeshInstance3D[] Loop );

	// A loop's pylons carry bit 6 of their flags, the one it starts from bit 7 too.
	internal const int LoopStart = 0xC0, LoopEnd = 0x40;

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
		// A design is priced with its ride, which is paid as any object is.
		var ride = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == objectId )?.Metadata;
		return (cells, Math.Max( 0, design.Cost - (ride == null ? 0 : ParkFinance.CataloguePrice( ride )) ));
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
		if ( ModelsOfCoaster( objectId ) is not var (models, textures) || pylons.Count < 2 )
			return null;
		var shape = ShapeOfTrack( objectId );
		var holder = new Node3D { Name = "coaster" };
		AddChild( holder, forceReadableName: true );
		Remember( holder, pylons, closed );

		Vector3 Ground( int x, int y ) => holder.ToLocal( MapTileCentre( origin + new Vector2I( x, y ) ) );
		// The design's cells: its angles are measured from the second axis towards the first.
		var flat = new Vector3( 1, 0, 1 );
		var east = ((Ground( 1, 0 ) - Ground( 0, 0 )) * flat).Normalized();
		var south = ((Ground( 0, 1 ) - Ground( 0, 0 )) * flat).Normalized();
		var feet = pylons.Select( pylon => Ground( pylon.Cell.X, pylon.Cell.Y ) ).ToArray();
		var heights = PylonHeights( shape, pylons );
		var tops = feet.Select( ( foot, i ) => foot + Vector3.Up * heights[i] ).ToArray();
		int Next( int i, int by ) => closed ? Mathf.PosMod( i + by, tops.Length ) : Math.Clamp( i + by, 0, tops.Length - 1 );

		var ways = pylons.Select( ( pylon, i ) =>
		{
			if ( float.IsNaN( pylon.ValueE0 ) )
				return (tops[Next( i, 1 )] - tops[Next( i, -1 )]).Normalized();
			var level = east * Mathf.Sin( pylon.ValueE0 ) + south * Mathf.Cos( pylon.ValueE0 );
			// A positive pitch goes down.
			return level * Mathf.Cos( pylon.ValueDC ) + Vector3.Down * Mathf.Sin( pylon.ValueDC );
		} ).ToArray();

		var capBox = Bounds( models.Cap );
		var capCentre = capBox.GetCenter() with { Y = 0 };
		var stack = models.Stack.Length > 0 ? models.Stack : models.Cap;
		var stackBox = Bounds( stack );
		// One pylon a cell, up to the highest rail it carries: its head's top at the rail, the
		// rest of the height filled with the stack piece, stretched to fit.
		foreach ( var cell in Enumerable.Range( 0, pylons.Count ).GroupBy( i => (pylons[i].Cell.X, pylons[i].Cell.Y) ) )
		{
			int i = cell.MaxBy( j => heights[j] );
			var along = (ways[i] * flat).Normalized();
			// The track runs along the model's first axis (TrackDummyIn and TrackDummyOut).
			var turn = new Transform3D( new Basis( Vector3.Up, Mathf.Atan2( -along.Z, along.X ) ), feet[i] ) *
				new Transform3D( Basis.Identity, -capCentre );
			var head = LoopOf( pylons[i].Flags ) != 0 && models.Loop.Length > 0 ? models.Loop : models.Cap;
			float headTop = Bounds( head ).End.Y, gap = heights[i] - headTop;
			if ( gap <= 0 )
			{
				Stamp( holder, head, turn * new Transform3D( Basis.FromScale( new Vector3( 1, heights[i] / headTop, 1 ) ), Vector3.Zero ) );
				continue;
			}
			int count = Mathf.CeilToInt( gap / stackBox.Size.Y );
			float squeeze = gap / (count * stackBox.Size.Y);
			for ( int piece = 0; piece < count; piece++ )
				Stamp( holder, stack, turn * new Transform3D( Basis.FromScale( new Vector3( 1, squeeze, 1 ) ),
					Vector3.Up * ((piece * stackBox.Size.Y - stackBox.Position.Y) * squeeze) ) );
			Stamp( holder, head, turn.Translated( Vector3.Up * gap ) );
		}

		// The rail is a Bezier whose control points stand a third of a tangent from each pylon:
		// fCurviness times the gap, and on a loop's pylons straight up, then straight down
		// (GetTangentsFromZVector), 2.1 gaps towards the other loop pylon and 1.7 away.
		var banks = AutoBanks( shape, pylons, tops, east, south, closed );
		var curve = new Curve3D();
		var marks = new List<(float At, float Bank, bool Loop)>();
		for ( int i = 0; i < (closed ? tops.Length + 1 : tops.Length); i++ )
		{
			int here = i % tops.Length, loop = LoopOf( pylons[here].Flags );
			var way = loop switch { 1 => Vector3.Up, 2 => Vector3.Down, _ => ways[here] };
			float Reach( int towards ) => tops[here].DistanceTo( tops[towards] ) / 3 *
				(loop == 0 ? Curviness : LoopOf( pylons[towards].Flags ) != 0 ? 2.1f : 1.7f);
			curve.AddPoint( tops[here], -way * Reach( Next( here, -1 ) ), way * Reach( Next( here, 1 ) ) );
			marks.Add( (curve.GetBakedLength(), banks[here], loop != 0) );
		}

		// The floor's own up is carried along the rail, so a loop turns it over, and is brought
		// back level, leaning as the pylons bank, outside the loops.
		float length = curve.GetBakedLength();
		var ups = new Vector3[Mathf.Max( 2, Mathf.CeilToInt( length / 1.5f ) ) + 1];
		var up = Vector3.Up;
		int mark = 1;
		for ( int i = 0; i < ups.Length; i++ )
		{
			float at = length * i / (ups.Length - 1);
			while ( mark < marks.Count - 1 && marks[mark].At < at )
				mark++;
			var forward = (curve.SampleBaked( Mathf.Min( at + 0.5f, length ), true ) -
				curve.SampleBaked( Mathf.Max( at - 0.5f, 0 ), true )).Normalized();
			up -= forward * forward.Dot( up );
			up = up.LengthSquared() < 0.0001f ? Vector3.Up : up.Normalized();
			var (from, to) = (marks[mark - 1], marks[mark]);
			if ( !from.Loop || !to.Loop )
			{
				float bank = Mathf.Lerp( from.Bank, to.Bank, (at - from.At) / Mathf.Max( 0.01f, to.At - from.At ) );
				// A quarter turn from the way ahead, the side a positive turn goes to.
				var side = east * -forward.Dot( south ) + south * forward.Dot( east );
				var level = Vector3.Up * Mathf.Cos( bank ) + side * Mathf.Sin( bank );
				level -= forward * forward.Dot( level );
				if ( level.LengthSquared() > 0.05f && level.Normalized().Dot( up ) > -0.9f )
					up = up.Lerp( level.Normalized(), 0.15f ).Normalized();
				else if ( level.LengthSquared() > 0.05f )
					up = up.Rotated( forward, 0.2f );
			}
			ups[i] = up;
		}
		Vector3 Up( float at ) => ups[Mathf.Clamp( Mathf.RoundToInt( at / length * (ups.Length - 1) ), 0, ups.Length - 1 )];

		foreach ( var part in Sweep( shape, curve, Up, textures ) )
			holder.AddChild( part );

		if ( closed && models.Car.Length > 0 )
		{
			// sTrainType.uiMaxCars of them, on the floor of the track.
			var carBox = Bounds( models.Car );
			var seat = new Vector3( -carBox.GetCenter().X, -carBox.Position.Y, -carBox.GetCenter().Z );
			var cars = Enumerable.Range( 0, shape.Cars ).Select( _ =>
			{
				var car = new Node3D();
				Stamp( car, models.Car, new Transform3D( Basis.Identity, seat ) );
				return car;
			} ).ToArray();
			var train = new CoasterTrain();
			holder.AddChild( train );
			train.Init( curve, cars, carBox.Size.Z + 0.5f, Up, shape.Train );
		}

		foreach ( var part in models.Cap.Concat( models.Stack ).Concat( models.Car ).Concat( models.Loop ) )
			part.Free();
		return holder;
	}

	/// <summary>The pieces in a ride's own archive; they are named differently from ride to ride.</summary>
	private (CoasterModels Parts, Dictionary<string, ImageTexture> Textures)? ModelsOfCoaster( int objectId )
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
		return (new CoasterModels( cap, Part( name => name is "cc_stack" or "stack", pylons ),
			Part( _ => true, "car.MD2", "cart.MD2" ),
			Part( name => name.Contains( "pylon" ), "looppylon.MD2", "loopyl.MD2", "lppylon.MD2" ) ), textures);
	}

	// sCoasterType's default tangent factor (fCurviness).
	private const float Curviness = 1.25f;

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
