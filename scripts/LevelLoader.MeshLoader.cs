using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	// Textures whose UV scrolls over time (water/river surfaces).
	private static readonly System.Collections.Generic.HashSet<string> ScrollingTextures =
		new( System.StringComparer.OrdinalIgnoreCase )
		{ "river2", "river3", "river4", "waterfall", "wfall", "lakesurf", "lake", "wr_water3", "dk_water3" };

	// Surfaces using these textures are placeholder sign panels — hidden in all levels.
	private static readonly System.Collections.Generic.HashSet<string> HiddenTextures =
		new( System.StringComparer.OrdinalIgnoreCase ) { "sign1", "sign2" };

	private static bool IsHiddenTexture( string name ) => HiddenTextures.Contains( name );

	private static bool IsScrollingTexture( string name ) => ScrollingTextures.Contains( name );

	private static string? TryGetCompactAnimationBaseStem( string stem )
	{
		if ( stem.Length == 0 ) return null;
		int i = stem.Length - 1;
		while ( i >= 0 && char.IsDigit( stem[i] ) ) i--;
		if ( i <= 0 || char.ToLowerInvariant( stem[i] ) != 'm' ) return null;
		return stem[..i];
	}

	private static Node AttachCompactAnimationMetadata( Node target, string fileName, OpenTPW.ModelFile.CompactAnimationData anim )
	{
		var animNode = new Node
		{
			Name = $"{System.IO.Path.GetFileNameWithoutExtension( fileName )}_compact_anim"
		};
		animNode.SetMeta( "dbg_model", fileName );
		animNode.SetMeta( "dbg_anim_frames", anim.FrameCount );
		animNode.SetMeta( "dbg_anim_frame_ms", anim.FrameDurationMs );
		animNode.SetMeta( "dbg_anim_scale_16_16", anim.PlaybackScale16_16 );
		animNode.SetMeta( "dbg_anim_segments", anim.SegmentCount );
		animNode.SetMeta( "dbg_anim_vertices", anim.TotalAffectedVertices );
		animNode.SetMeta( "dbg_anim_segment_table", anim.SegmentTableOffset );
		animNode.SetMeta( "dbg_anim_payload_table", anim.PayloadTableOffset );
		animNode.SetMeta( "dbg_anim_scalar_table", anim.ScalarTableOffset );
		animNode.SetMeta( "dbg_anim_current_frame", -1 );
		target.AddChild( animNode );

		GD.Print( $"[LevelLoader] compact MD2 animation {fileName}: {anim.FrameCount} frame(s), {anim.FrameDurationMs} ms, {anim.SegmentCount} range(s), {anim.TotalAffectedVertices} affected vertices" );
		return animNode;
	}

	// ── WAD mesh loader ───────────────────────────────────────────────────────

	private void LoadWadMeshes( string wadVfsBase, Dictionary<string, ImageTexture> texCache,
		Node3D parent, string label, bool baseOnly = false, bool rseControlled = false )
	{
		var qickloadPath = $"{wadVfsBase}/qickload.txt";
		if ( !_fs.FileExists( qickloadPath ) )
		{
			GD.PrintErr( $"[LevelLoader] qickload.txt not found in {wadVfsBase}" );
			return;
		}

		var meshList = _fs.ReadAllText( qickloadPath )
			.Split( '\n', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries )
			.Where( x => !x.EndsWith( "newenv.MD2", System.StringComparison.OrdinalIgnoreCase ) )
			.Where( x => !baseOnly ||
				System.IO.Path.GetFileName( x ).Equals( "base.MD2", System.StringComparison.OrdinalIgnoreCase ) )
			.ToArray();

		GD.Print( $"[LevelLoader] {label}: {meshList.Length} mesh(es)" );

		var meshByStem      = new Dictionary<string, SpawnedModelInfo>( System.StringComparer.OrdinalIgnoreCase );
		var pendingCompact  = new Dictionary<string, List<(string FileName, OpenTPW.ModelFile.CompactAnimationData Anim)>>( System.StringComparer.OrdinalIgnoreCase );
		var pendingTexSwap  = new Dictionary<string, List<(string FileName, OpenTPW.ModelFile.UnknownAnimationTiming Timing)>>( System.StringComparer.OrdinalIgnoreCase );

		// When RSE-controlled, ALL M files for the same base are bound independently
		// (each represents one moving part driven by the VM).  Without RSE, only the
		// first M file auto-plays (legacy behaviour).
		var animatedInstances = new System.Collections.Generic.HashSet<MeshInstance3D>();

		int loaded = 0, animated = 0, failed = 0;
		foreach ( var fileName in meshList )
		{
			var stem = System.IO.Path.GetFileNameWithoutExtension( fileName );
			var path = $"{wadVfsBase}/{fileName}";
			if ( !_fs.FileExists( path ) ) { failed++; continue; }

			try
			{
				var model = new OpenTPW.ModelFile( new System.IO.MemoryStream( _fs.ReadAllBytes( path ) ) );
				if ( model.CompactAnimation != null )
				{
					var baseStem = TryGetCompactAnimationBaseStem( stem );
					if ( baseStem == null )
					{
						GD.Print( $"[LevelLoader] {fileName}: no M-suffix stem — attached to parent '{label}'" );
						AttachCompactAnimationMetadata( parent, fileName, model.CompactAnimation );
						animated++;
						continue;
					}

					if ( meshByStem.TryGetValue( baseStem, out var baseMesh ) )
					{
						bool alreadyBound = animatedInstances.Contains( baseMesh.Instance );
						if ( alreadyBound && !rseControlled )
						{
							// Legacy: only one auto-playing animation per mesh.
							GD.Print( $"[LevelLoader] {fileName}: skipped — '{baseStem}' already has an animation (enable RSE VM for multi-state)" );
							AttachCompactAnimationMetadata( baseMesh.Instance, fileName, model.CompactAnimation );
						}
						else
						{
							var metadataNode = AttachCompactAnimationMetadata( baseMesh.Instance, fileName, model.CompactAnimation );
							if ( TryBindCompactTerrainAnimation( baseMesh, fileName, model.CompactAnimation, metadataNode, rseControlled ) )
								animatedInstances.Add( baseMesh.Instance );
							else
								GD.Print( $"[LevelLoader] {fileName}: bind failed, leaving '{baseStem}' static" );
						}
					}
					else
					{
						if ( !pendingCompact.TryGetValue( baseStem, out var list ) )
						{
							list = new();
							pendingCompact[baseStem] = list;
						}
						list.Add( (fileName, model.CompactAnimation) );
					}

					animated++;
					continue;
				}

				// Texture-swap animation M-file (e.g. waterm.MD2)
				if ( model.TextureAnimationTiming != null )
				{
					var baseStem = TryGetCompactAnimationBaseStem( stem );
					if ( baseStem != null && meshByStem.TryGetValue( baseStem, out var baseMesh ) )
					{
						TryBindTextureSwapAnimation( baseMesh.Instance, model.TextureAnimationTiming, texCache, fileName );
					}
					else if ( baseStem != null )
					{
						// Base mesh not yet loaded — defer until it appears.
						if ( !pendingTexSwap.TryGetValue( baseStem, out var tsList ) )
						{
							tsList = new();
							pendingTexSwap[baseStem] = tsList;
						}
						tsList.Add( (fileName, model.TextureAnimationTiming) );
					}
					animated++;
					// Do NOT spawn as a regular mesh — the file is compact-anim-format, not geometry.
					continue;
				}

				if ( SpawnModel( model, fileName, texCache, parent, out var spawned ) )
				{
					loaded++;
					meshByStem[stem] = spawned!;

					if ( pendingCompact.TryGetValue( stem, out var deferred ) )
					{
						foreach ( var entry in deferred )
						{
							bool alreadyBound = animatedInstances.Contains( spawned!.Instance );
							if ( alreadyBound && !rseControlled )
							{
								GD.Print( $"[LevelLoader] {entry.FileName}: skipped — '{stem}' already has an animation (enable RSE VM for multi-state)" );
								AttachCompactAnimationMetadata( spawned!.Instance, entry.FileName, entry.Anim );
							}
							else
							{
								var metadataNode = AttachCompactAnimationMetadata( spawned!.Instance, entry.FileName, entry.Anim );
								if ( TryBindCompactTerrainAnimation( spawned!, entry.FileName, entry.Anim, metadataNode, rseControlled ) )
									animatedInstances.Add( spawned!.Instance );
								else
									GD.Print( $"[LevelLoader] {entry.FileName}: bind failed, leaving '{stem}' static" );
							}
						}
						pendingCompact.Remove( stem );
					}

					if ( pendingTexSwap.TryGetValue( stem, out var tsDeferred ) )
					{
						foreach ( var entry in tsDeferred )
							TryBindTextureSwapAnimation( spawned!.Instance, entry.Timing, texCache, entry.FileName );
						pendingTexSwap.Remove( stem );
					}
				}
				else failed++;
			}
			catch ( System.Exception ex )
			{
				GD.Print( $"[LevelLoader] Skipped {fileName}: {ex.Message}" );
				failed++;
			}
		}

		foreach ( var (baseStem, deferred) in pendingCompact )
		{
			foreach ( var entry in deferred )
				AttachCompactAnimationMetadata( parent, entry.FileName, entry.Anim );
			GD.Print( $"[LevelLoader] UNRESOLVED stem '{baseStem}': no base mesh found in '{label}' for {deferred.Count} M file(s) — check qickload.txt for name mismatches" );
		}

		GD.Print( $"[LevelLoader] {label}: {loaded} mesh(es), {animated} compact animation file(s), {failed} skipped" );
	}

	// ── Texture-swap animation binding ───────────────────────────────────────

	private static void TryBindTextureSwapAnimation(
		MeshInstance3D baseMesh,
		OpenTPW.ModelFile.UnknownAnimationTiming timing,
		Dictionary<string, ImageTexture> texCache,
		string mFileName )
	{
		// Find surfaces whose material uses a texture matching a sequential pattern (e.g. watr01).
		var mesh = baseMesh.Mesh as ArrayMesh;
		if ( mesh == null ) return;

		// Collect all (surfaceIndex, textureName) pairs
		var swapSurfaces = new System.Collections.Generic.List<(int SurfaceIdx, string BaseName, int StartNum)>();

		for ( int s = 0; s < mesh.GetSurfaceCount(); s++ )
		{
			// Surface name was set to the texture name when the mesh was built — use it directly
			// instead of a fragile reverse-lookup through the Variant/GodotObject layer.
			string texName = mesh.SurfaceGetName( s );
			if ( string.IsNullOrEmpty( texName ) )
			{
				// Fallback for meshes built before surface naming was added: skip.
				continue;
			}

			// Detect trailing digit suffix: e.g. "watr01" → base="watr", startNum=1
			int i = texName.Length - 1;
			while ( i >= 0 && char.IsDigit( texName[i] ) ) i--;
			if ( i < 0 || i == texName.Length - 1 ) continue;

			string baseName = texName[..(i + 1)];
			if ( int.TryParse( texName[(i + 1)..], out int startNum ) )
				swapSurfaces.Add( (s, baseName, startNum) );
		}

		if ( swapSurfaces.Count == 0 )
		{
			GD.Print( $"[LevelLoader] {System.IO.Path.GetFileName( mFileName )}: no sequential-texture surfaces found on '{baseMesh.Name}'" );
			return;
		}

		// Group by base name — each group gets its own animator
		var groups = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<(int SurfaceIdx, int StartNum)>>();
		foreach ( var (s, bn, n) in swapSurfaces )
		{
			if ( !groups.TryGetValue( bn, out var list ) ) { list = new(); groups[bn] = list; }
			list.Add( (s, n) );
		}

		foreach ( var (baseName, surfaces) in groups )
		{
			// Start from the lowest frame number detected in any surface for this base.
			int startNum = surfaces.Count > 0 ? surfaces.Min( s => s.StartNum ) : 1;

			// Collect all available frames in order starting from startNum.
			// Try zero-padded first (watr01, tv00) then unpadded (ansign1, bolt1).
			var frames = new System.Collections.Generic.List<ImageTexture>();
			for ( int n = startNum; n <= 99; n++ )
			{
				ImageTexture? t;
				if ( !texCache.TryGetValue( $"{baseName}{n:D2}", out t ) )
					texCache.TryGetValue( $"{baseName}{n}", out t );
				if ( t == null ) break;
				frames.Add( t );
			}

			if ( frames.Count < 2 )
			{
				GD.Print( $"[LevelLoader] {System.IO.Path.GetFileName( mFileName )}: only {frames.Count} frame(s) for '{baseName}', skipping" );
				continue;
			}

			// Use the M-file's per-frame duration directly.
			// Multiplying by FrameCount/frames.Count was over-stretching the cycle.
			int frameDurationMs = System.Math.Max( 1, timing.FrameDurationMs );

			var animator = new TextureSwapAnimator
			{
				Name           = $"{System.IO.Path.GetFileNameWithoutExtension( mFileName )}_{baseName}_texswap",
				Target         = baseMesh,
				SurfaceIndices = surfaces.Select( s => s.SurfaceIdx ).ToArray(),
				Frames         = frames.ToArray(),
				FrameDurationMs= frameDurationMs,
			};
			// Debug metadata — discovered by BuildAnimButtons in DebugMenu.
			animator.SetMeta( "dbg_anim_file",          mFileName );
			animator.SetMeta( "dbg_anim_kind",          "texture-swap" );
			animator.SetMeta( "dbg_anim_frames",        frames.Count );
			animator.SetMeta( "dbg_anim_frame_ms",      frameDurationMs );
			animator.SetMeta( "dbg_anim_current_frame", 0 );
			animator.SetMeta( "dbg_anim_base_name",     baseName );
			baseMesh.AddChild( animator );

			GD.Print( $"[LevelLoader] {System.IO.Path.GetFileName( mFileName )}: texture swap '{baseName}' {frames.Count} frames × {frameDurationMs}ms on '{baseMesh.Name}'" );
		}
	}

	// ── WAD subdirectory loader (obstacles / features / rides / hoardings) ────

	private void LoadHoardings( string wadVfsPath, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
	{
		var localTex = new Dictionary<string, ImageTexture>( terrainTex, System.StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in LoadTextureDir($"{wadVfsPath}/textures") )
			localTex[kv.Key] = kv.Value;
		LoadWadMeshes( wadVfsPath, localTex, parent, "hoardings" );
	}

	private void LoadObstacles( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> LoadWadSubdirectory( vfsBase, terrainTex, parent, "obstacle",
			// Show if no SAM (obstacle folder = obstacle), or SAM explicitly says so.
			visibilityPredicate: o => o == null || o.IsObstacle || o.IsCameraPath);

	private void LoadFeatures( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> LoadWadSubdirectory( vfsBase, terrainTex, parent, "feature",
			visibilityPredicate: o => o?.IsOutsideFeature == true || o?.WhichUiType == 4 || o.Name.Contains("Gates"));

	private void LoadRides( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> LoadWadSubdirectory( vfsBase, terrainTex, parent, "ride" );

	/// <summary>
	/// Loads every WAD in a subdirectory, optionally filtered by SAM flags.
	/// specialOnly=true  → skip WADs without IsSpecial=1 (player-placeable rides).
	/// </summary>
	private void LoadWadSubdirectory( string vfsBase, Dictionary<string, ImageTexture> terrainTex,
		Node3D parent, string label, bool specialOnly = false, int whichUiTypeFilter = -1,
		System.Func<TpiObjectInfo?, bool>? visibilityPredicate = null )
	{
		var absDir = _fs.GetAbsolutePath( vfsBase );
		if ( !System.IO.Directory.Exists( absDir ) )
		{
			GD.Print( $"[LevelLoader] No {label} dir at {vfsBase}" );
			return;
		}

		foreach ( var wadAbsPath in System.IO.Directory.GetFiles( absDir, "*.wad" ) )
		{
			var wadName    = System.IO.Path.GetFileNameWithoutExtension( wadAbsPath );
			var wadVfsPath = _fs.GetRelativePath( wadAbsPath ).TrimStart( '/' );

			TpiObjectInfo? obj = null;
			var samPath = $"{vfsBase}/{wadName}/{wadName}.sam";
			if ( _fs.FileExists( samPath ) )
				obj = SamLoader.LoadObject( samPath );

			if ( specialOnly     && ( obj == null || !obj.IsSpecial ) ) continue;
			if ( whichUiTypeFilter >= 0 && ( obj == null || obj.WhichUiType != whichUiTypeFilter ) ) continue;

			var localTex = new Dictionary<string, ImageTexture>( terrainTex, System.StringComparer.OrdinalIgnoreCase );
			foreach ( var kv in LoadAllTexturesFromWad( wadVfsPath ) ) localTex[kv.Key] = kv.Value;

			var itemNode = new Node3D
			{
				Name    = wadName,
				Visible = visibilityPredicate == null || visibilityPredicate( obj ),
			};

			if ( obj != null )
			{
				itemNode.SetMeta( "dbg_sam_id",       obj.Id );
				itemNode.SetMeta( "dbg_sam_name",     obj.Name );
				itemNode.SetMeta( "dbg_sam_category", obj.Category );
			}

			if ( wadName.Equals( "water", System.StringComparison.OrdinalIgnoreCase ) )
				itemNode.RotationDegrees = new Vector3( 90, 0, 90 );
			else if ( wadName.Equals( "swamp", System.StringComparison.OrdinalIgnoreCase ) )
				itemNode.RotationDegrees = new Vector3( 90, 0, 0 );

			ApplySamPosition( obj, itemNode, label, wadName );

			parent.AddChild( itemNode );

			// Check for RSE script — if present, M-file animations are RSE-controlled.
			var rsePath = $"{vfsBase}/{wadName}/{wadName}.RSE";
			bool hasRse = _fs.FileExists( rsePath );

			int animsBefore = _compactTerrainAnimations.Count;
			LoadWadMeshes( wadVfsPath, localTex, itemNode, $"{label}/{wadName}", rseControlled: hasRse );

			if ( hasRse && _compactTerrainAnimations.Count > animsBefore )
			{
				// Parse RSE to extract variable names / debug info.
				OpenTPW.RseFile? rse = null;
				try
				{
					rse = new OpenTPW.RseFile( new System.IO.MemoryStream( _fs.ReadAllBytes( rsePath ) ) );
				}
				catch ( System.Exception ex )
				{
					GD.Print( $"[LevelLoader] RSE parse error for {wadName}: {ex.Message}" );
				}

				// Parse HMP if present.
				var hmpPath = $"{vfsBase}/{wadName}/{wadName}.hmp";
				OpenTPW.HmpFile? hmp = null;
				if ( _fs.FileExists( hmpPath ) )
				{
					try
					{
						hmp = new OpenTPW.HmpFile( new System.IO.MemoryStream( _fs.ReadAllBytes( hmpPath ) ) );
					}
					catch ( System.Exception ex )
					{
						GD.Print( $"[LevelLoader] HMP parse error for {wadName}: {ex.Message}" );
					}
				}

				string varNames = rse != null ? string.Join( ", ", rse.VariableNames ) : "?";
				string hmpInfo  = hmp  != null
					? $"parts={hmp.NumMovingParts} idle={hmp.IdleStepCount} trans={hmp.TransitionStepCount} held={hmp.HeldStepCount}"
					: "none";
				GD.Print( $"[LevelLoader] RSE '{wadName}': vars=[{varNames}]  hmp=[{hmpInfo}]  anims={_compactTerrainAnimations.Count - animsBefore}" );

				if ( hmp != null && hmp.IdleStepCount > 0 )
				{
					// Build part bindings: RSE-controlled animations in load order → HMP part indices.
					var newAnims = _compactTerrainAnimations.GetRange( animsBefore, _compactTerrainAnimations.Count - animsBefore );
					var bindings = new System.Collections.Generic.List<(Node MetadataNode, int PartIndex)>();
					for ( int i = 0; i < newAnims.Count; i++ )
						bindings.Add( (newAnims[i].MetadataNode, i) );

					var hmpAnim = new HmpAnimator
					{
						Name         = $"{wadName}_hmp",
						LevelLoader  = this,
						HmpData      = hmp,
						StepRateMs   = AnimationTickMs,
					};
					foreach ( var b in bindings )
						hmpAnim.PartBindings.Add( b );

					itemNode.AddChild( hmpAnim );
					GD.Print( $"[LevelLoader] HmpAnimator '{wadName}': {bindings.Count} binding(s)  idle={hmp.IdleStepCount} trans={hmp.TransitionStepCount} held={hmp.HeldStepCount}" );

					// Attach RSE VM if we have a parsed script.
					if ( rse != null )
					{
						var vm = new GodotRideVM
						{
							Name    = $"{wadName}_rse",
							RseData = rse,
							HmpAnim = hmpAnim,
						};
						itemNode.AddChild( vm );
						GD.Print( $"[LevelLoader] GodotRideVM '{wadName}': {rse.VariableCount} vars  script='{( rse.Strings.Length > 0 ? rse.Strings[0] : "?" )}'" );
					}
				}
				else
				{
					// No HMP or empty idle table — fall back to ObstacleController trigger.
					var controller = new ObstacleController { LevelLoader = this };
					itemNode.AddChild( controller );
					GD.Print( $"[LevelLoader] ObstacleController (no HMP) attached to '{wadName}'" );
				}
			}
		}
	}

	private void ApplySamPosition( TpiObjectInfo? obj, Node3D node, string label, string wadName )
	{
		if ( obj == null ) return;
		bool hasOverride = obj.EngineMapOffsetX != 0 || obj.EngineMapOffsetY != 0;
		int  tileX       = hasOverride ? obj.EngineMapOffsetX : obj.MapOffsetX;
		int  tileY       = hasOverride ? obj.EngineMapOffsetY : obj.MapOffsetY;
		if ( tileX == 0 && tileY == 0 ) return;

		const float TS = TileGrid.TileWorldSize;
		float wx =   tileX * TS;
		float wz = -(tileY * TS);
		node.Position = new Vector3( wx, 0, wz );
		GD.Print( $"[LevelLoader] {label}/{wadName}: tile ({tileX},{tileY}) → world ({wx:F0},{wz:F0})"
			+ ( hasOverride ? " [override]" : " [mapoffset]" ) );
	}

	// ── MD2 mesh → Godot MeshInstance3D ──────────────────────────────────────

	private bool SpawnModel( OpenTPW.ModelFile model, string fileName,
		Dictionary<string, ImageTexture> texCache, Node3D parent, out SpawnedModelInfo? spawned )
	{
		spawned = null;
		var bV    = new Dictionary<string, List<Vector3>>( System.StringComparer.OrdinalIgnoreCase );
		var bLocal = new Dictionary<string, List<System.Numerics.Vector3>>( System.StringComparer.OrdinalIgnoreCase );
		var bMesh = new Dictionary<string, List<int>>( System.StringComparer.OrdinalIgnoreCase );
		var bUV   = new Dictionary<string, List<Vector2>>( System.StringComparer.OrdinalIgnoreCase );
		var bN    = new Dictionary<string, List<Vector3>>( System.StringComparer.OrdinalIgnoreCase );
		var bIdx  = new Dictionary<string, List<int>>    ( System.StringComparer.OrdinalIgnoreCase );
		var bindingNames = new List<string>();
		var bindingLocalIndices = new List<int>();
		var bindingTransforms = new List<System.Numerics.Matrix4x4>();
		var bindingMeshIndices = new List<int>();
		var bindingLocalPositions = new List<System.Numerics.Vector3>();
		var sourceMeshTransforms = new List<System.Numerics.Matrix4x4>();

		for ( int meshIndex = 0; meshIndex < model.Meshes.Count; meshIndex++ )
		{
			var mesh = model.Meshes[meshIndex];
			if ( mesh.Vertices.Length == 0 || mesh.Indices == null || mesh.Indices.Length == 0 )
				continue;

			while ( sourceMeshTransforms.Count <= meshIndex )
				sourceMeshTransforms.Add( System.Numerics.Matrix4x4.Identity );
			sourceMeshTransforms[meshIndex] = mesh.TransformMatrix;

			var vertMat = new string[mesh.Vertices.Length];
			var vertLoc = new int   [mesh.Vertices.Length];

			for ( int i = 0; i < mesh.Vertices.Length; i++ )
			{
				int ti    = (int)mesh.Vertices[i].TextureIndex;
				var tName = mesh.Materials != null && ti < mesh.Materials.Length
					? mesh.Materials[ti].Name?.TrimEnd( '\0' ) ?? "" : "";

				if ( !bV.ContainsKey( tName ) )
				{
					bV[tName] = new(); bLocal[tName] = new(); bMesh[tName] = new(); bUV[tName] = new(); bN[tName] = new(); bIdx[tName] = new();
				}

				vertMat[i] = tName;
				vertLoc[i] = bV[tName].Count;

				var p  = mesh.Vertices[i].Position;
				var local = new System.Numerics.Vector3( p.X, p.Y, p.Z );
				var wp = System.Numerics.Vector3.Transform(
					local, mesh.TransformMatrix );
				bV[tName].Add( new Vector3( wp.X, wp.Y, -wp.Z ) );
				bLocal[tName].Add( local );
				bMesh[tName].Add( meshIndex );

				var uv = mesh.TexCoords != null && i < mesh.TexCoords.Length ? mesh.TexCoords[i] : default;
				bUV[tName].Add( new Vector2( uv.X, 1.0f - uv.Y ) );

				if ( mesh.Normals != null && i < mesh.Normals.Length )
				{
					var n  = mesh.Normals[i];
					var wn = System.Numerics.Vector3.TransformNormal(
						new System.Numerics.Vector3( n.X, n.Y, n.Z ), mesh.TransformMatrix );
					bN[tName].Add( new Vector3( wn.X, wn.Y, -wn.Z ) );
				}
				else bN[tName].Add( Vector3.Up );

				bindingNames.Add( tName );
				bindingLocalIndices.Add( vertLoc[i] );
				bindingMeshIndices.Add( meshIndex );
				bindingLocalPositions.Add( local );
				bindingTransforms.Add( mesh.TransformMatrix );
			}

			for ( int f = 0; f < mesh.Indices.Length; f += 3 )
			{
				int ia = (int)mesh.Indices[f], ib = (int)mesh.Indices[f + 1], ic = (int)mesh.Indices[f + 2];
				var t  = vertMat[ia];
				bIdx[t].Add( vertLoc[ia] ); bIdx[t].Add( vertLoc[ib] ); bIdx[t].Add( vertLoc[ic] );
			}
		}

		if ( bV.Count == 0 ) return false;

		var combined = new ArrayMesh();
		var surfaces = new List<SurfaceAnimationBuffer>();
		var surfaceIndexByName = new Dictionary<string, int>( System.StringComparer.OrdinalIgnoreCase );

		foreach ( var texName in bV.Keys )
		{
			if ( IsHiddenTexture( texName ) ) continue;
			var vertices = bV[texName].ToArray();
			var localVertices = bLocal[texName].ToArray();
			var meshIndices = bMesh[texName].ToArray();
			var uvs = bUV[texName].ToArray();
			var normals = bN[texName].ToArray();
			var indices = bIdx[texName].ToArray();
			combined.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles,
				BuildSurfaceArrays( vertices, uvs, normals, indices ) );
			combined.SurfaceSetName( surfaces.Count, texName );

			var mat = new ShaderMaterial { Shader = TerrainShader };
			if ( texCache.TryGetValue( texName, out var tex ) )
			{
				mat.SetShaderParameter( "Color", tex );
			}
			else
			{
				if ( texName.Length > 0 )
					GD.Print( $"[LevelLoader] MISS '{texName}' in {fileName}" );
				mat.SetShaderParameter( "Color", MakeSolidColour( 200, 200, 200 ) );
			}

			if ( IsScrollingTexture( texName ) )
			{
				mat.Shader = WaterSurfaceShader;
				mat.SetShaderParameter( "Scroll", texName.Contains( "water3" )
					? new Vector2( 0.4f, 0f ) : new Vector2( -1f, 0f ) );
			}

			surfaceIndexByName[texName] = surfaces.Count;
			surfaces.Add( new SurfaceAnimationBuffer
			{
				BaseVertices = vertices,
				BaseLocalVertices = localVertices,
				SourceMeshIndices = meshIndices,
				Uvs = uvs,
				Indices = indices,
				BaseNormals = normals,
				Material = mat,
			} );
		}

		var inst = new MeshInstance3D { Mesh = combined, Name = fileName };
		for ( int i = 0; i < surfaces.Count; i++ )
			inst.SetSurfaceOverrideMaterial( i, surfaces[i].Material );
		inst.SetMeta( "dbg_model", fileName );
		inst.SetMeta( "dbg_textures", string.Join( ", ", bV.Keys ) );
		parent.AddChild( inst );

		var bindings = new CompactVertexBinding[bindingNames.Count];
		for ( int i = 0; i < bindings.Length; i++ )
		{
			if ( !surfaceIndexByName.TryGetValue( bindingNames[i], out var surfaceIndex ) )
				surfaceIndex = -1;
			bindings[i] = new CompactVertexBinding( surfaceIndex, bindingLocalIndices[i], bindingMeshIndices[i], bindingLocalPositions[i], bindingTransforms[i] );
		}

		spawned = new SpawnedModelInfo
		{
			Instance = inst,
			Mesh = combined,
			Surfaces = surfaces.ToArray(),
			SequentialBindings = bindings,
			SourceMeshTransforms = sourceMeshTransforms.ToArray(),
		};
		return true;
	}

	internal static ImageTexture MakeSolidColour( byte r, byte g, byte b )
	{
		var img = Image.CreateFromData( 1, 1, false, Image.Format.Rgba8, new byte[] { r, g, b, 255 } );
		return ImageTexture.CreateFromImage( img );
	}
}
