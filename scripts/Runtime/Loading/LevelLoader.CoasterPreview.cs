using Godot;
using System;
using System.IO;
using System.Linq;

/// <summary>
/// A preview of a saved coaster design with the coaster's own pylon and track models. Cells,
/// levels and order come from the file and the heights from the pylon's marker nodes; the
/// curve between pylons is a stand-in, and special pylons are drawn as standard ones.
/// </summary>
public partial class LevelLoader
{
	// stdpylon.MD2: TrackDummyCentre stands at 8.73; each level adds the cc_stack piece, whose
	// StackHeightNode is 18.88 higher.
	private const float PylonTop = 8.73f, PylonLevel = 18.88f;

	/// <summary>The designs of the player's Inc install for this park's coasters.</summary>
	public string[] CoasterDesigns()
	{
		if ( GameData.DataDirectory( OpenTP.GameTitle.Inc ) is not { } data )
			return [];
		int park = CurrentLevel.ToLowerInvariant() switch { "science" => 1, "water" => 2, "arabian" => 3, _ => 0 };
		return new[] { "my coasters", "My Coasters" }.Select( folder => Path.Combine( data, folder ) )
			.Where( Directory.Exists ).SelectMany( folder => Directory.GetFiles( folder, "*.cos" ) )
			.Distinct( StringComparer.Ordinal ).Order( StringComparer.Ordinal )
			.Where( file => Read( file ) is { } design && design.ObjectId / 1000 == park ).ToArray();
	}

	private static OpenTP.CosFile? Read( string file )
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

	/// <summary>Draws one design with its origin cell on a map tile, replacing the last one.</summary>
	public string ShowCoasterDesign( int index, Vector2I origin )
	{
		HideCoasterDesign();
		var files = CoasterDesigns();
		if ( files.Length == 0 || Read( files[Mathf.PosMod( index, files.Length )] ) is not { } design )
			return "";

		if ( ModelsOfCoaster( design.ObjectId ) is not var (cap, stack, trackParts, carParts) )
			return "";
		var holder = new Node3D { Name = "coaster_preview" };
		AddChild( holder );

		var trackBox = Bounds( trackParts );
		var capCentre = Bounds( cap ).GetCenter() with { Y = 0 };

		var tops = design.Pylons.Select( pylon =>
		{
			var foot = holder.ToLocal( MapTileCentre( origin + new Vector2I( pylon.Cell.X, pylon.Cell.Y ) ) );
			var turn = new Transform3D( new Basis( Vector3.Up, pylon.ValueE0 ), foot ) *
				new Transform3D( Basis.Identity, -capCentre );
			for ( int level = 0; level < pylon.Kind; level++ )
				Stamp( holder, stack, turn.Translated( Vector3.Up * (level * PylonLevel - PylonTop) ) );
			Stamp( holder, cap, turn.Translated( Vector3.Up * (pylon.Kind * PylonLevel) ) );
			// The rail's underside rests on the pylon.
			return foot + Vector3.Up * (PylonTop + pylon.Kind * PylonLevel + trackBox.Size.Y / 2);
		} ).ToArray();

		var curve = new Curve3D();
		for ( int i = 0; i <= tops.Length; i++ )
		{
			var tangent = (tops[(i + 1) % tops.Length] - tops[(i - 1 + tops.Length) % tops.Length]) / 6;
			curve.AddPoint( tops[i % tops.Length], -tangent, tangent );
		}
		float length = curve.GetBakedLength();
		int pieces = Mathf.Max( 1, Mathf.RoundToInt( length / (trackBox.Size.Z / 2) ) );
		for ( int i = 0; i < pieces; i++ )
		{
			var from = curve.SampleBaked( length * i / pieces, true );
			var to = curve.SampleBaked( length * (i + 1) / pieces, true );
			var piece = to - from;
			if ( piece.LengthSquared() < 0.01f )
				continue;
			var facing = Basis.LookingAt( piece.Normalized(),
				Math.Abs( piece.Normalized().Y ) > 0.99f ? Vector3.Right : Vector3.Up );
			Stamp( holder, trackParts, new Transform3D( facing * Basis.FromScale( new Vector3( 1, 1, piece.Length() / trackBox.Size.Z ) ),
				(from + to) / 2 ) * new Transform3D( Basis.Identity, -trackBox.GetCenter() ) );
		}
		// Five cars, as the game groups them, down in the trough of the track.
		var carBox = Bounds( carParts );
		var seat = new Vector3( -carBox.GetCenter().X, -trackBox.Size.Y / 2 - carBox.Position.Y + 1f, -carBox.GetCenter().Z );
		var cars = Enumerable.Range( 0, 5 ).Select( _ =>
		{
			var car = new Node3D();
			Stamp( car, carParts, new Transform3D( Basis.Identity, seat ) );
			return car;
		} ).ToArray();
		var train = new CoasterTrain();
		holder.AddChild( train );
		train.Init( curve, cars, carBox.Size.Z + 0.5f );

		foreach ( var part in cap.Concat( stack ).Concat( trackParts ).Concat( carParts ) )
			part.Free();
		return $"{design.NameFirst} {design.NameSecond}".Trim() + $" ({design.Pylons.Count} pylons)";
	}

	/// <summary>The meshes of the pylon and track models in a coaster's archive.</summary>
	private (MeshInstance3D[] Cap, MeshInstance3D[] Stack, MeshInstance3D[] Track, MeshInstance3D[] Car)? ModelsOfCoaster( int objectId )
	{
		// A design may name a variant the catalogue does not sell; any coaster of the park will do.
		var coasters = _objectCatalog.GetAll()
			.Where( o => !string.IsNullOrEmpty( o.WadPath ) && _fs.FileExists( $"{o.WadPath}/stdpylon.MD2" ) )
			.OrderBy( o => o.Metadata?.Id == objectId ? 0 : 1 ).FirstOrDefault();
		if ( coasters == null )
			return null;

		var textures = new System.Collections.Generic.Dictionary<string, ImageTexture>(
			GetOrBuildTerrainTextureCache(), StringComparer.OrdinalIgnoreCase );
		foreach ( var entry in GetOrLoadWadTextureCache( coasters.WadPath ) )
			textures[entry.Key] = entry.Value;

		// The loader merges a model into one instance: one part at a time is spawned by leaving
		// the others without faces, which keeps the transform hierarchy whole.
		MeshInstance3D[] Part( string file, string? name )
		{
			var model = new OpenTP.ModelFile( new MemoryStream( _fs.ReadAllBytes( $"{coasters.WadPath}/{file}" ) ) );
			foreach ( var mesh in model.Meshes )
				if ( name != null && !mesh.Name.TrimEnd( '\0' ).Equals( name, StringComparison.OrdinalIgnoreCase ) )
					mesh.Indices = [];
			// Kept off the tree: the stamps copy the mesh and its transform.
			var template = new Node3D();
			SpawnModel( model, file, textures, template, out _ );
			var parts = template.GetChildren().OfType<MeshInstance3D>().ToArray();
			foreach ( var part in parts )
				template.RemoveChild( part );
			template.Free();
			return parts;
		}

		var models = (Part( "stdpylon.MD2", "cc_pylon" ), Part( "stdpylon.MD2", "cc_stack" ), Part( "track.MD2", null ), Part( "car.MD2", null ));
		return models is ([_, ..], [_, ..], [_, ..], [_, ..]) ? models : null;
	}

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

	public void HideCoasterDesign()
	{
		if ( GetNodeOrNull( "coaster_preview" ) is not { } old )
			return;
		RemoveChild( old );
		old.QueueFree();
	}
}
