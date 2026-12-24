using Godot;
using System;
using System.IO;
using System.Linq;

/// <summary>
/// A preview of a saved coaster design: a post per pylon and a rail through them in file
/// order. Cells and levels come from the file; the level height and the curve are stand-ins,
/// and the ride's own models are not drawn yet.
/// </summary>
public partial class LevelLoader
{
	private const float CoasterGround = 6f, CoasterLevel = 8f;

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

		var holder = new Node3D { Name = "coaster_preview" };
		AddChild( holder );
		var post = new StandardMaterial3D { AlbedoColor = new Color( 0.75f, 0.75f, 0.8f ) };
		var rail = new StandardMaterial3D { AlbedoColor = new Color( 0.9f, 0.2f, 0.15f ) };

		var tops = design.Pylons.Select( pylon =>
		{
			var foot = holder.ToLocal( MapTileCentre( origin + new Vector2I( pylon.Cell.X, pylon.Cell.Y ) ) );
			float height = CoasterGround + pylon.Kind * CoasterLevel;
			holder.AddChild( new MeshInstance3D
			{
				Mesh = new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.9f, Height = height },
				MaterialOverride = post,
				Position = foot + Vector3.Up * (height / 2),
			} );
			return foot + Vector3.Up * height;
		} ).ToArray();

		var curve = new Curve3D();
		for ( int i = 0; i <= tops.Length; i++ )
		{
			var tangent = (tops[(i + 1) % tops.Length] - tops[(i - 1 + tops.Length) % tops.Length]) / 6;
			curve.AddPoint( tops[i % tops.Length], -tangent, tangent );
		}
		var points = curve.TessellateEvenLength( 6, 2f );
		for ( int i = 1; i < points.Length; i++ )
		{
			var piece = points[i] - points[i - 1];
			if ( piece.LengthSquared() < 0.01f )
				continue;
			holder.AddChild( new MeshInstance3D
			{
				Mesh = new BoxMesh { Size = new Vector3( 1.6f, 0.5f, piece.Length() ) },
				MaterialOverride = rail,
				Transform = new Transform3D( Basis.LookingAt( piece.Normalized(),
					Math.Abs( piece.Normalized().Y ) > 0.99f ? Vector3.Right : Vector3.Up ), (points[i] + points[i - 1]) / 2 ),
			} );
		}
		return $"{design.NameFirst} {design.NameSecond}".Trim() + $" ({design.Pylons.Count} pylons)";
	}

	public void HideCoasterDesign()
	{
		if ( GetNodeOrNull( "coaster_preview" ) is not { } old )
			return;
		RemoveChild( old );
		old.QueueFree();
	}
}
