using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	// ── Stateful MD2 node ────────────────────────────────────────────────────

	/// <summary>
	/// Loads a 6-state MD2 UI element (button or tab) and returns a display-ready Node3D
	/// plus all 6 state materials for runtime switching via <see cref="Md2StateControl"/>.
	///
	/// Key design: vertex positions are taken from LOCAL mesh space only (world-chain
	/// transforms are NOT applied). Every state quad is ±51 game-units around its own
	/// origin, so the result is always centered near (0,0,0) regardless of the MD2's
	/// in-game placement offset. FrameToMeshBounds then frames it correctly.
	///
	/// This also avoids the surface-merge bug: b_cancel and b_close have mesh[0] and
	/// mesh[1] sharing the same texture name, so SpawnModel merges them into one surface
	/// showing two quads. Building from local mesh data produces exactly one quad.
	/// </summary>
	public (Node3D Root, Material?[] StateMaterials) BuildUiMd2StateNode(
		string md2FileName, int displayState = 0 )
	{
		var stem = System.IO.Path.GetFileNameWithoutExtension( md2FileName );
		var root = new Node3D { Name = $"ui_state_{stem}" };

		if ( _fs == null )
			return (root, System.Array.Empty<Material?>());

		var vfsPath = $"ui.wad/{md2FileName}";
		if ( !_fs.FileExists( vfsPath ) )
			return (root, System.Array.Empty<Material?>());

		var model = new OpenTP.ModelFile(
			new System.IO.MemoryStream( _fs.ReadAllBytes( vfsPath ) ) );

		if ( model.Meshes.Count == 0 )
			return (root, System.Array.Empty<Material?>());

		var texCache = GetOrLoadWadTextureCache( "ui.wad" );

		// ── Extract one material per state ────────────────────────────────────
		int stateCount = model.Meshes.Count;
		var stateMaterials = new Material?[stateCount];
		for ( int i = 0; i < stateCount; i++ )
		{
			var matName = model.Meshes[i].Materials != null && model.Meshes[i].Materials.Length > 0
				? model.Meshes[i].Materials[0].Name?.TrimEnd( '\0' ) ?? string.Empty
				: string.Empty;
			if ( !string.IsNullOrEmpty( matName ) && texCache.TryGetValue( matName, out var tex ) )
				stateMaterials[i] = BuildUiStateMaterial( tex );
		}
		// Fill nulls (e.g. disabled shares texture with normal) with the nearest non-null.
		for ( int i = 1; i < stateCount; i++ )
			stateMaterials[i] ??= stateMaterials[0];

		// ── Build only mesh[displayState], but with the same transform/UV rules
		//    as the normal MD2 spawning path used by !window and !frame.
		int meshIdx = Mathf.Clamp( displayState, 0, stateCount - 1 );
		var godotMesh = BuildUiSingleStateMesh( model, meshIdx, texCache, out var surfaceMaterials );
		if ( godotMesh != null )
		{
			var instance = new MeshInstance3D { Mesh = godotMesh, Name = md2FileName };
			for ( int surfaceIndex = 0; surfaceIndex < surfaceMaterials.Count; surfaceIndex++ )
				instance.SetSurfaceOverrideMaterial( surfaceIndex, surfaceMaterials[surfaceIndex] );
			root.AddChild( instance );
		}

		return (root, stateMaterials);
	}

	/// <summary>
	/// Builds a single display mesh from an arbitrary UI MD2.  Many UI files are state
	/// chains without the b_ prefix (filebutok, mb_cancel, filetab, compass buttons);
	/// showing the combined model displays every state at once.  This keeps only the
	/// requested/default mesh and uses the same UI-local orientation as state buttons.
	/// </summary>
	public Node3D BuildUiMd2DefaultPreviewNode( string md2FileName, int displayState = 0 )
	{
		var (root, _) = BuildUiMd2StateNode( md2FileName, displayState );
		root.Name = $"ui_{System.IO.Path.GetFileNameWithoutExtension( md2FileName )}_preview";
		return root;
	}

	private static StandardMaterial3D BuildUiStateMaterial( ImageTexture tex )
		=> new StandardMaterial3D
		{
			AlbedoTexture = tex,
			ShadingMode   = StandardMaterial3D.ShadingModeEnum.Unshaded,
			Transparency  = StandardMaterial3D.TransparencyEnum.Alpha,
			CullMode      = StandardMaterial3D.CullModeEnum.Disabled,
			TextureFilter = StandardMaterial3D.TextureFilterEnum.NearestWithMipmaps,
		};

	private ArrayMesh? BuildUiSingleStateMesh(
		OpenTP.ModelFile model,
		int meshIndex,
		Dictionary<string, ImageTexture> texCache,
		out List<Material?> surfaceMaterials )
	{
		surfaceMaterials = new List<Material?>();
		if ( meshIndex < 0 || meshIndex >= model.Meshes.Count )
			return null;

		var m = model.Meshes[meshIndex];
		if ( m.Vertices.Length == 0 || m.Indices == null || m.Indices.Length == 0 )
			return null;

		bool flipV = ShouldFlipUiStateMeshV( m );
		var localTransforms = NormalizeModelLocalTransforms( model.Meshes );
		var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
		var meshParentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
		var worldTransforms = ComposeModelMeshTransforms( localTransforms, meshParentIndices, inheritParentBasis, meshes: model.Meshes );
		var worldTransform = worldTransforms[meshIndex];

		var verticesByTexture = new Dictionary<string, List<Vector3>>( System.StringComparer.OrdinalIgnoreCase );
		var uvsByTexture = new Dictionary<string, List<Vector2>>( System.StringComparer.OrdinalIgnoreCase );
		var normalsByTexture = new Dictionary<string, List<Vector3>>( System.StringComparer.OrdinalIgnoreCase );
		var indicesByTexture = new Dictionary<string, List<int>>( System.StringComparer.OrdinalIgnoreCase );
		var localIndexByTexture = new Dictionary<string, int[]>( System.StringComparer.OrdinalIgnoreCase );

		for ( int vertexIndex = 0; vertexIndex < m.Vertices.Length; vertexIndex++ )
		{
			string textureName = GetUiMeshVertexTextureName( m, vertexIndex );
			EnsureUiPreviewSurfaceBuffers( textureName, m.Vertices.Length, verticesByTexture, uvsByTexture, normalsByTexture, indicesByTexture, localIndexByTexture );
			localIndexByTexture[textureName][vertexIndex] = verticesByTexture[textureName].Count;

			var pos = m.Vertices[vertexIndex].Position;
			var local = new System.Numerics.Vector3( pos.X, pos.Y, pos.Z );
			verticesByTexture[textureName].Add( TransformModelPoint( local, worldTransform ) );

			var uv = m.TexCoords != null && vertexIndex < m.TexCoords.Length ? m.TexCoords[vertexIndex] : default;
			uvsByTexture[textureName].Add( new Vector2( uv.X, flipV ? 1.0f - uv.Y : uv.Y ) );

			if ( m.Normals != null && vertexIndex < m.Normals.Length )
			{
				var normal = m.Normals[vertexIndex];
				normalsByTexture[textureName].Add( TransformModelNormal(
					new System.Numerics.Vector3( normal.X, normal.Y, normal.Z ),
					worldTransform ) );
			}
			else
			{
				normalsByTexture[textureName].Add( Vector3.Up );
			}
		}

		for ( int index = 0; index + 2 < m.Indices.Length; index += 3 )
		{
			int ia = (int)m.Indices[index];
			int ib = (int)m.Indices[index + 1];
			int ic = (int)m.Indices[index + 2];
			string textureName = GetUiMeshVertexTextureName( m, ia );
			indicesByTexture[textureName].Add( localIndexByTexture[textureName][ia] );
			indicesByTexture[textureName].Add( localIndexByTexture[textureName][ib] );
			indicesByTexture[textureName].Add( localIndexByTexture[textureName][ic] );
		}

		var mesh = new ArrayMesh();
		foreach ( var textureName in verticesByTexture.Keys )
		{
			var vertices = verticesByTexture[textureName].ToArray();
			var indices = indicesByTexture[textureName].ToArray();
			if ( vertices.Length == 0 || indices.Length == 0 )
				continue;

			mesh.AddSurfaceFromArrays(
				Mesh.PrimitiveType.Triangles,
				BuildSurfaceArrays(
					vertices,
					uvsByTexture[textureName].ToArray(),
					normalsByTexture[textureName].ToArray(),
					indices ) );
			mesh.SurfaceSetName( mesh.GetSurfaceCount() - 1, textureName );
			surfaceMaterials.Add( texCache.TryGetValue( textureName, out var tex ) ? BuildUiStateMaterial( tex ) : null );
		}

		return mesh.GetSurfaceCount() > 0 ? mesh : null;
	}

	private static bool ShouldFlipUiStateMeshV( OpenTP.ModelFile.Mesh mesh )
	{
		if ( mesh.Vertices.Length == 0 )
			return true;

		var bounds = GetUiStateMeshLocalBounds( mesh );
		float sizeX = bounds.Size.X;
		float sizeY = bounds.Size.Y;
		float sizeZ = bounds.Size.Z;

		return !( sizeY < sizeX * 0.1f && sizeZ > sizeX * 0.1f );
	}

	private static Aabb GetUiStateMeshLocalBounds( OpenTP.ModelFile.Mesh mesh )
	{
		var first = mesh.Vertices[0].Position;
		var min = new Vector3( first.X, first.Y, first.Z );
		var max = min;
		for ( int i = 1; i < mesh.Vertices.Length; i++ )
		{
			var pos = mesh.Vertices[i].Position;
			var vertex = new Vector3( pos.X, pos.Y, pos.Z );
			min = min.Min( vertex );
			max = max.Max( vertex );
		}

		return new Aabb( min, max - min );
	}

	private static string GetUiMeshVertexTextureName( OpenTP.ModelFile.Mesh mesh, int vertexIndex )
	{
		int textureIndex = vertexIndex >= 0 && vertexIndex < mesh.Vertices.Length
			? (int)mesh.Vertices[vertexIndex].TextureIndex
			: 0;
		return mesh.Materials != null && textureIndex >= 0 && textureIndex < mesh.Materials.Length
			? mesh.Materials[textureIndex].Name?.TrimEnd( '\0' ) ?? string.Empty
			: string.Empty;
	}

	private static void EnsureUiPreviewSurfaceBuffers(
		string textureName,
		int sourceVertexCount,
		Dictionary<string, List<Vector3>> verticesByTexture,
		Dictionary<string, List<Vector2>> uvsByTexture,
		Dictionary<string, List<Vector3>> normalsByTexture,
		Dictionary<string, List<int>> indicesByTexture,
		Dictionary<string, int[]> localIndexByTexture )
	{
		if ( verticesByTexture.ContainsKey( textureName ) )
			return;

		verticesByTexture[textureName] = new List<Vector3>();
		uvsByTexture[textureName] = new List<Vector2>();
		normalsByTexture[textureName] = new List<Vector3>();
		indicesByTexture[textureName] = new List<int>();
		localIndexByTexture[textureName] = new int[sourceVertexCount];
	}

	// ── State-stripped preview helpers (kept for backwards compat in debug builder) ─


	public Node3D BuildUiWindowPreviewNode()
	{
		var root = new Node3D { Name = "ui_window_preview" };
		if ( _fs == null )
			return root;

		var texCache = GetOrLoadWadTextureCache( "ui.wad" );
		LoadWadMeshes(
			"ui.wad",
			texCache,
			root,
			"ui/window",
			explicitMeshList: new[] { "!window.MD2" } );

		return root;
	}

	/// <summary>
	/// Builds a 3D scene root containing !cbut.MD2 — the column-header button primitive
	/// used by list dialogs such as Attraction List.
	/// </summary>
	public Node3D BuildUiCbutPreviewNode()
	{
		var root = new Node3D { Name = "ui_cbut_preview" };
		if ( _fs == null ) return root;
		var texCache = GetOrLoadWadTextureCache( "ui.wad" );
		LoadWadMeshes( "ui.wad", texCache, root, "ui/cbut",
			explicitMeshList: new[] { "!cbut.MD2" } );
		return root;
	}

	/// <summary>
	/// Builds a 3D scene root containing !frame.MD2 — the inner content frame used by
	/// dialogs such as Park Awards (slot 0x36B2).
	/// </summary>
	public Node3D BuildUiFramePreviewNode()
	{
		var root = new Node3D { Name = "ui_frame_preview" };
		if ( _fs == null ) return root;

		var texCache = GetOrLoadWadTextureCache( "ui.wad" );
		LoadWadMeshes( "ui.wad", texCache, root, "ui/frame",
			explicitMeshList: new[] { "!frame.MD2" } );
		return root;
	}

	/// <summary>
	/// Builds a 3D scene root containing any single MD2 from ui.wad.
	/// meshName is the bare filename, e.g. "checkbox.MD2" or "!slider.MD2".
	/// </summary>
	public Node3D BuildUiMd2PreviewNode( string meshName )
	{
		var stem = System.IO.Path.GetFileNameWithoutExtension( meshName );
		var root = new Node3D { Name = $"ui_{stem}_preview" };
		if ( _fs == null ) return root;
		var texCache = GetOrLoadWadTextureCache( "ui.wad" );
		LoadWadMeshes( "ui.wad", texCache, root, $"ui/{stem}",
			explicitMeshList: new[] { meshName } );
		return root;
	}

	/// <summary>
	/// Builds a 3D scene root containing only the normal (default) state of a b_-prefixed button MD2.
	/// b_ buttons store 6 state meshes in one file (normal, disabled, hilite, hidown, helddown, down),
	/// chained as parents with each state offset ~166-170 game units in X from the previous.
	/// In-game only the active state is in the camera frame; this preview strips to surface 0 only.
	/// stem is the bare name without b_ prefix, e.g. "okay", "cancel", "close".
	/// </summary>
	public Node3D BuildUiButtonPreviewNode( string stem )
	{
		return BuildUiMd2DefaultPreviewNode( $"b_{stem}.MD2" );
	}

	/// <summary>
	/// Returns all MD2 filenames available in the ui.wad root directory, sorted.
	/// </summary>
	public string[] ListUiMd2Names()
	{
		if ( _fs == null ) return System.Array.Empty<string>();
		return _fs.GetFiles( "ui" )
			.Where( p => p.EndsWith( ".MD2", System.StringComparison.OrdinalIgnoreCase ) )
			.Select( System.IO.Path.GetFileName )
			.Where( n => n != null )
			.Select( n => n! )
			.OrderBy( n => n, System.StringComparer.OrdinalIgnoreCase )
			.ToArray();
	}

	/// <summary>
	/// Returns the cached ui.wad texture dictionary (loads once per loader lifetime).
	/// </summary>
	public Dictionary<string, ImageTexture> GetUiWadTextures()
		=> GetOrLoadWadTextureCache( "ui.wad" );

	/// <summary>
	/// Builds a 3D scene root containing award.MD2 textured with the specific award slot FSH.
	/// awardIndex is 0-based (slot 0 → award01.fsh).
	/// </summary>
	public Node3D BuildAwardIconNode( Dictionary<string, ImageTexture> uiTexCache, int awardIndex )
	{
		var root = new Node3D { Name = $"award_icon_{awardIndex}" };
		if ( _fs == null ) return root;

		// award.MD2 material may be named "award01" or "award" — cover both.
		var slotKey = $"award{awardIndex + 1:D2}";
		var filtered = new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );
		if ( uiTexCache.TryGetValue( slotKey, out var tex ) )
		{
			filtered[slotKey] = tex;
			filtered["award"] = tex;
		}

		LoadWadMeshes( "ui.wad", filtered, root, $"ui/award_{awardIndex}",
			explicitMeshList: new[] { "award.MD2" } );
		return root;
	}

	/// <summary>
	/// Builds a 3D scene root containing awardglow.MD2 with its base frame (awardglow1.fsh).
	/// Also returns the spawned MeshInstance3D and the 3 frame textures for manual ping-pong.
	/// </summary>
	public (Node3D Root, MeshInstance3D? Mesh, ImageTexture?[] Frames) BuildAwardGlowNode(
		Dictionary<string, ImageTexture> uiTexCache )
	{
		var root = new Node3D { Name = "award_glow" };
		if ( _fs == null )
			return (root, null, System.Array.Empty<ImageTexture?>());

		// Pass only awardglow frames so the base material binds to awardglow1.
		var filtered = new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );
		for ( int i = 1; i <= 3; i++ )
			if ( uiTexCache.TryGetValue( $"awardglow{i}", out var t ) )
				filtered[$"awardglow{i}"] = t;

		LoadWadMeshes( "ui.wad", filtered, root, "ui/awardglow",
			explicitMeshList: new[] { "awardglow.MD2" } );

		MeshInstance3D? mesh = null;
		foreach ( var child in root.GetChildren() )
			if ( child is MeshInstance3D mi ) { mesh = mi; break; }

		var frames = new ImageTexture?[3];
		for ( int i = 0; i < 3; i++ )
			filtered.TryGetValue( $"awardglow{i + 1}", out frames[i] );

		return (root, mesh, frames);
	}
}
