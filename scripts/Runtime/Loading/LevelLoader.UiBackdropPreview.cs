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

		// ── Build a single quad from mesh[displayState] in LOCAL space ────────
		int meshIdx = Mathf.Clamp( displayState, 0, stateCount - 1 );
		var godotMesh = BuildUiLocalMesh( model.Meshes[meshIdx] );
		if ( godotMesh != null )
		{
			var instance = new MeshInstance3D { Mesh = godotMesh, Name = md2FileName };
			instance.SetSurfaceOverrideMaterial( 0, stateMaterials[0] );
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

	private static ArrayMesh? BuildUiLocalMesh( OpenTP.ModelFile.Mesh m )
	{
		if ( m.Vertices.Length == 0 || m.Indices == null || m.Indices.Length == 0 )
			return null;

		var vertices = new Vector3[m.Vertices.Length];
		var uvs      = new Vector2[m.Vertices.Length];
		var normals  = new Vector3[m.Vertices.Length];
		var colors   = new Color[m.Vertices.Length];

		for ( int i = 0; i < m.Vertices.Length; i++ )
		{
			var p = m.Vertices[i].Position;
			// Local positions only — no world-chain transform.
			vertices[i] = GameToGodot( new System.Numerics.Vector3( p.X, p.Y, p.Z ) );

			if ( m.TexCoords != null && i < m.TexCoords.Length )
			{
				var uv = m.TexCoords[i];
				uvs[i] = new Vector2( uv.X, uv.Y );
			}
			normals[i] = Vector3.Back; // UI quads face the camera (+Z direction)
			colors[i]  = Colors.White;
		}

		var indices = new int[m.Indices.Length];
		for ( int i = 0; i < m.Indices.Length; i++ )
			indices[i] = (int)m.Indices[i];

		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(
			Mesh.PrimitiveType.Triangles,
			BuildSurfaceArrays( vertices, uvs, normals, indices ) );
		return mesh;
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
