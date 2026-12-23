using Godot;
using System.Collections.Generic;
using System.Linq;

// The queue models of a park come from its queue.wad, one per neighbour layout.
public partial class LevelLoader
{
	private readonly Dictionary<string, Node3D> _queuePieceTemplates = new( System.StringComparer.OrdinalIgnoreCase );

	internal IGameObject? CatalogObject( string objectId ) => _objectCatalog.Get( objectId );

	// Game.exe places queue pieces as tile objects (0065CEA0), turned clockwise by a
	// quarter-turn angle and draped on the ground.
	internal Node3D? SpawnQueuePiece( string piece, int degrees, Vector3 centre, Node3D parent )
	{
		var template = QueuePieceTemplate( piece );
		if ( template == null || InstantiateTemplateClone( template, cloneAnimations: true ) is not { } model )
			return null;

		var node = new Node3D();
		parent.AddChild( node );
		var turn = new Node3D { RotationDegrees = new Vector3( 0, degrees, 0 ) };
		node.AddChild( turn );
		turn.AddChild( model );

		var toTemplate = template.GlobalTransform.AffineInverse();
		var floor = template.FindChildren( "*", "MeshInstance3D", true, false ).OfType<MeshInstance3D>()
			.Where( m => m.Mesh != null )
			.Select( m => toTemplate * m.GlobalTransform * m.GetAabb() )
			.OrderByDescending( box => box.Size.X * box.Size.Z )
			.FirstOrDefault();
		var middle = floor.GetCenter();
		model.Position = new Vector3( -middle.X, -floor.Position.Y, -middle.Z );

		float level = centre.Y;
		if ( TryGetTerrainHeightAtWorldXZ( centre.X, centre.Z, out float height ) ) level = height;
		node.GlobalPosition = new Vector3( centre.X, level + PlacedObjectLiftY, centre.Z );
		DrapeOnTerrain( node, level );
		return node;
	}

	private Node3D? QueuePieceTemplate( string piece )
	{
		var key = $"{CurrentLevel}/{piece}";
		if ( _queuePieceTemplates.TryGetValue( key, out var cached ) && IsInstanceValid( cached ) )
			return cached;

		var wad = ResolveWadPath( $"levels/{CurrentLevel}/queue.wad" );
		var own = GetOrLoadWadTextureCache( wad );
		var textures = new Dictionary<string, ImageTexture>( GetOrBuildTerrainTextureCache(), System.StringComparer.OrdinalIgnoreCase );
		foreach ( var (name, texture) in own )
			textures[name] = texture;

		var template = new Node3D { Name = $"queue_{piece}", ProcessMode = ProcessModeEnum.Disabled };
		EnsurePlacementTemplateRoot().AddChild( template );
		LoadWadMeshes( wad, textures, template, $"queue/{piece}", texAnimEnabled: true,
			wadTexNames: new HashSet<string>( own.Keys, System.StringComparer.OrdinalIgnoreCase ),
			explicitMeshList: [$"{piece}.MD2"] );
		if ( template.GetChildCount() == 0 )
		{
			GD.PrintErr( $"[LevelLoader] Queue piece '{piece}' could not be loaded from {wad}" );
			template.QueueFree();
			return null;
		}
		_queuePieceTemplates[key] = template;
		return template;
	}

	private void DrapeOnTerrain( Node3D root, float level )
	{
		foreach ( var node in root.FindChildren( "*", "MeshInstance3D", true, false ) )
		{
			if ( node is not MeshInstance3D { Mesh: ArrayMesh mesh } instance ) continue;
			var place = instance.GlobalTransform;
			var intoMesh = place.Basis.Inverse();
			var offsets = new Vector3[mesh.GetSurfaceCount()][];
			bool moved = false;
			for ( int s = 0; s < offsets.Length; s++ )
			{
				var vertices = mesh.SurfaceGetArrays( s )[(int)Mesh.ArrayType.Vertex].AsVector3Array();
				offsets[s] = new Vector3[vertices.Length];
				for ( int i = 0; i < vertices.Length; i++ )
				{
					var world = place * vertices[i];
					if ( !TryGetTerrainHeightAtWorldXZ( world.X, world.Z, out float ground ) ) continue;
					float delta = ground - level;
					if ( Mathf.Abs( delta ) < 0.001f ) continue;
					offsets[s][i] = intoMesh * new Vector3( 0, delta, 0 );
					moved = true;
				}
			}
			if ( !moved ) continue;
			instance.Mesh = mesh = (ArrayMesh)mesh.Duplicate();
			RewriteGrounded( instance, mesh, offsets );
		}
	}
}
