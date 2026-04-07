using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private void LoadWadMeshes(
		string wadVfsBase,
		Dictionary<string, ImageTexture> texCache,
		Node3D parent,
		string label,
		bool baseOnly = false,
		bool rseControlled = false,
		bool firstOnly = false,
		bool texAnimEnabled = false,
		System.Collections.Generic.HashSet<string>? wadTexNames = null,
		string[]? supplementalMeshNames = null,
		bool catalogMode = false,
		string[]? explicitMeshList = null )
	{
		var qickloadPath = $"{wadVfsBase}/qickload.txt";
		if ( explicitMeshList == null && !_fs.FileExists( qickloadPath ) )
		{
			GD.PrintErr( $"[LevelLoader] qickload.txt not found in {wadVfsBase}" );
			return;
		}

		var meshList = (explicitMeshList ?? _fs.ReadAllText( qickloadPath )
				.Split( '\n', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries ))
			.Where( entry => !entry.EndsWith( "newenv.MD2", System.StringComparison.OrdinalIgnoreCase ) )
			.Where( entry => !baseOnly ||
				System.IO.Path.GetFileName( entry ).Equals( "base.MD2", System.StringComparison.OrdinalIgnoreCase ) )
			.Take( firstOnly ? 1 : int.MaxValue )
			.ToArray();

		GD.Print( $"[LevelLoader] {label}: {meshList.Length} mesh(es)" );

		var meshByStem = new Dictionary<string, SpawnedModelInfo>( System.StringComparer.OrdinalIgnoreCase );
		var pendingCompact = new Dictionary<string, List<(string FileName, OpenTPW.ModelFile.CompactAnimationData Anim)>>( System.StringComparer.OrdinalIgnoreCase );
		var pendingTexSwap = new Dictionary<string, List<(string FileName, OpenTPW.ModelFile.UnknownAnimationTiming Timing, System.Collections.Generic.HashSet<string>? WadTexNames)>>( System.StringComparer.OrdinalIgnoreCase );
		var animatedInstances = new HashSet<MeshInstance3D>();

		int loaded = 0;
		int animated = 0;
		int failed = 0;

		foreach ( var fileName in meshList )
		{
			var stem = System.IO.Path.GetFileNameWithoutExtension( fileName );
			
			// Skip track meshes in catalog mode (they're just node definitions, not visual)
			if (stem.Contains("trck") )
				continue;
			
			var path = $"{wadVfsBase}/{fileName}";
			if ( !_fs.FileExists( path ) )
			{
				failed++;
				continue;
			}

			try
			{
				var model = new OpenTPW.ModelFile( new System.IO.MemoryStream( _fs.ReadAllBytes( path ) ) );
				if ( HandleCompactAnimationModel( model, fileName, stem, parent, meshByStem, pendingCompact, animatedInstances, rseControlled ) )
				{
					animated++;
					continue;
				}

				if ( HandleTextureSwapModel( model, fileName, stem, texCache, meshByStem, pendingTexSwap, texAnimEnabled, wadTexNames ) )
				{
					animated++;
					continue;
				}

				if ( SpawnModel( model, fileName, texCache, parent, out var spawned ) )
				{
					loaded++;
					meshByStem[stem] = spawned!;
					BindDeferredAnimations( stem, spawned!, pendingCompact, pendingTexSwap, animatedInstances, texCache, rseControlled );
				}
				else
				{
					failed++;
				}
			}
			catch ( System.Exception ex )
			{
				GD.Print( $"[LevelLoader] Skipped {fileName}: {ex.Message}" );
				failed++;
			}
		}

		LogUnresolvedCompactAnimations( parent, label, pendingCompact );
		ResolveSupplementalMeshAnchors( parent, meshByStem, supplementalMeshNames );
		GD.Print( $"[LevelLoader] {label}: {loaded} mesh(es), {animated} compact animation file(s), {failed} skipped" );
	}

	private void ResolveSupplementalMeshAnchors(
		Node3D parent,
		Dictionary<string, SpawnedModelInfo> meshByStem,
		string[]? supplementalMeshNames )
	{
		if ( supplementalMeshNames == null || supplementalMeshNames.Length == 0 )
			return;

		foreach ( var fileName in supplementalMeshNames )
		{
			var supplementalStem = System.IO.Path.GetFileNameWithoutExtension( fileName );
			if ( string.IsNullOrWhiteSpace( supplementalStem ) )
				continue;
			if ( !meshByStem.TryGetValue( supplementalStem, out var supplemental ) )
				continue;

			if ( TryResolveSupplementalPlacement( meshByStem, supplementalStem, supplemental, out var placementTransform, out var anchorModelName, out var anchorMeshName, out var attachmentMeshName ) )
			{
				supplemental.Instance.Transform = ConvertGamePlacementToGodotTransform( placementTransform );
				supplemental.Instance.Visible = true;
				supplemental.Instance.SetMeta( "supplemental_anchor_model", anchorModelName );
				supplemental.Instance.SetMeta( "supplemental_anchor_mesh", anchorMeshName );
				supplemental.Instance.SetMeta( "supplemental_attachment_mesh", attachmentMeshName );
			}
			else if ( supplemental.Instance.GetParent() == parent )
			{
				supplemental.Instance.Visible = false;
				supplemental.Instance.SetMeta( "supplemental_hidden_unanchored", true );
			}
		}
	}

	private static bool TryResolveSupplementalPlacement(
		Dictionary<string, SpawnedModelInfo> meshByStem,
		string supplementalStem,
		SpawnedModelInfo supplemental,
		out System.Numerics.Matrix4x4 placementTransform,
		out string anchorModelName,
		out string anchorMeshName,
		out string attachmentMeshName )
		=> OpenTPW.ModelTransformComposer.TryResolveSupplementalPlacement(
			meshByStem.Select( pair => new OpenTPW.ModelTransformComposer.ScenePlacement(
				pair.Key,
				pair.Value.SourceMeshNames,
				pair.Value.SourceMeshTransforms ) ),
			supplementalStem,
			supplemental.SourceMeshNames,
			supplemental.SourceMeshTransforms,
			supplemental.MeshParentIndices,
			out placementTransform,
			out anchorModelName,
			out anchorMeshName,
			out attachmentMeshName );

	private static Transform3D ConvertGamePlacementToGodotTransform( System.Numerics.Matrix4x4 placementTransform )
	{
		var flipZ = new System.Numerics.Matrix4x4(
			1f, 0f, 0f, 0f,
			0f, 1f, 0f, 0f,
			0f, 0f, -1f, 0f,
			0f, 0f, 0f, 1f );
		var godotPlacement = flipZ * placementTransform * flipZ;
		var xAxis = new Vector3( godotPlacement.M11, godotPlacement.M12, godotPlacement.M13 );
		var yAxis = new Vector3( godotPlacement.M21, godotPlacement.M22, godotPlacement.M23 );
		var zAxis = new Vector3( godotPlacement.M31, godotPlacement.M32, godotPlacement.M33 );
		var origin = new Vector3( godotPlacement.M41, godotPlacement.M42, godotPlacement.M43 );
		return new Transform3D( new Basis( xAxis, yAxis, zAxis ), origin );
	}

	private bool HandleCompactAnimationModel(
		OpenTPW.ModelFile model,
		string fileName,
		string stem,
		Node3D parent,
		Dictionary<string, SpawnedModelInfo> meshByStem,
		Dictionary<string, List<(string FileName, OpenTPW.ModelFile.CompactAnimationData Anim)>> pendingCompact,
		HashSet<MeshInstance3D> animatedInstances,
		bool rseControlled )
	{
		if ( model.CompactAnimation == null )
			return false;

		var baseStem = TryGetCompactAnimationBaseStem( stem )
			?? FindTextureSwapBaseStem( stem, meshByStem );
		if ( baseStem == null )
		{
			GD.Print( $"[LevelLoader] {fileName}: no base stem match — attached to parent '{parent.Name}'" );
			AttachCompactAnimationMetadata( parent, fileName, model.CompactAnimation );
			return true;
		}

		if ( meshByStem.TryGetValue( baseStem, out var baseMesh ) )
		{
			BindCompactAnimationToSpawnedMesh( baseMesh, fileName, baseStem, model.CompactAnimation, animatedInstances, rseControlled );
			return true;
		}

		QueuePendingCompactAnimation( pendingCompact, baseStem, fileName, model.CompactAnimation );
		return true;
	}

	private bool HandleTextureSwapModel(
		OpenTPW.ModelFile model,
		string fileName,
		string stem,
		Dictionary<string, ImageTexture> texCache,
		Dictionary<string, SpawnedModelInfo> meshByStem,
		Dictionary<string, List<(string FileName, OpenTPW.ModelFile.UnknownAnimationTiming Timing, System.Collections.Generic.HashSet<string>? WadTexNames)>> pendingTexSwap,
		bool texAnimEnabled,
		System.Collections.Generic.HashSet<string>? wadTexNames )
	{
		if ( model.TextureAnimationTiming == null )
			return false;

		if ( !texAnimEnabled )
		{
			GD.Print( $"[LevelLoader] {fileName}: texture-swap timing found but texAnimEnabled=false, skipping" );
			return true;
		}

		// Try m-suffix first (e.g. waterm), then prefix-strip for c/e/i/s etc. (e.g. tvsimc → tvsim)
		var baseStem = TryGetCompactAnimationBaseStem( stem )
			?? FindTextureSwapBaseStem( stem, meshByStem );

		if ( baseStem == null )
		{
			GD.Print( $"[LevelLoader] {fileName}: texture-swap timing found but no base stem match — dropped (unrecognised suffix pattern)" );
			return true; // consumed — don't pass to SpawnModel (TEXSWAP files have no geometry)
		}

		if ( meshByStem.TryGetValue( baseStem, out var baseMesh ) )
		{
			TryBindTextureSwapAnimation( baseMesh.Instance, model.TextureAnimationTiming, texCache, fileName, wadTexNames );
		}
		else
		{
			QueuePendingTextureSwap( pendingTexSwap, baseStem, fileName, model.TextureAnimationTiming, wadTexNames );
		}

		return true;
	}

	private void BindDeferredAnimations(
		string stem,
		SpawnedModelInfo spawned,
		Dictionary<string, List<(string FileName, OpenTPW.ModelFile.CompactAnimationData Anim)>> pendingCompact,
		Dictionary<string, List<(string FileName, OpenTPW.ModelFile.UnknownAnimationTiming Timing, System.Collections.Generic.HashSet<string>? WadTexNames)>> pendingTexSwap,
		HashSet<MeshInstance3D> animatedInstances,
		Dictionary<string, ImageTexture> texCache,
		bool rseControlled )
	{
		if ( pendingCompact.TryGetValue( stem, out var deferredCompact ) )
		{
			foreach ( var entry in deferredCompact )
				BindCompactAnimationToSpawnedMesh( spawned, entry.FileName, stem, entry.Anim, animatedInstances, rseControlled );
			pendingCompact.Remove( stem );
		}

		if ( pendingTexSwap.TryGetValue( stem, out var deferredTextureSwaps ) )
		{
			foreach ( var entry in deferredTextureSwaps )
				TryBindTextureSwapAnimation( spawned.Instance, entry.Timing, texCache, entry.FileName, entry.WadTexNames );
			pendingTexSwap.Remove( stem );
		}
	}

	private void BindCompactAnimationToSpawnedMesh(
		SpawnedModelInfo spawned,
		string fileName,
		string stem,
		OpenTPW.ModelFile.CompactAnimationData animation,
		HashSet<MeshInstance3D> animatedInstances,
		bool rseControlled )
	{
		bool alreadyBound = animatedInstances.Contains( spawned.Instance );
		if ( alreadyBound && !rseControlled )
		{
			GD.Print( $"[LevelLoader] {fileName}: skipped — '{stem}' already has an animation (enable RSE VM for multi-state)" );
			AttachCompactAnimationMetadata( spawned.Instance, fileName, animation );
			return;
		}

		var metadataNode = AttachCompactAnimationMetadata( spawned.Instance, fileName, animation );
		if ( TryBindCompactTerrainAnimation( spawned, fileName, animation, metadataNode, rseControlled ) )
			animatedInstances.Add( spawned.Instance );
		else
			GD.Print( $"[LevelLoader] {fileName}: bind failed, leaving '{stem}' static" );
	}

	private static void QueuePendingCompactAnimation(
		Dictionary<string, List<(string FileName, OpenTPW.ModelFile.CompactAnimationData Anim)>> pendingCompact,
		string baseStem,
		string fileName,
		OpenTPW.ModelFile.CompactAnimationData animation )
	{
		if ( !pendingCompact.TryGetValue( baseStem, out var pending ) )
		{
			pending = new();
			pendingCompact[baseStem] = pending;
		}

		pending.Add( (fileName, animation) );
	}

	private static void QueuePendingTextureSwap(
		Dictionary<string, List<(string FileName, OpenTPW.ModelFile.UnknownAnimationTiming Timing, System.Collections.Generic.HashSet<string>? WadTexNames)>> pendingTexSwap,
		string baseStem,
		string fileName,
		OpenTPW.ModelFile.UnknownAnimationTiming timing,
		System.Collections.Generic.HashSet<string>? wadTexNames )
	{
		if ( !pendingTexSwap.TryGetValue( baseStem, out var pending ) )
		{
			pending = new();
			pendingTexSwap[baseStem] = pending;
		}

		pending.Add( (fileName, timing, wadTexNames) );
	}

	private static void LogUnresolvedCompactAnimations(
		Node3D parent,
		string label,
		Dictionary<string, List<(string FileName, OpenTPW.ModelFile.CompactAnimationData Anim)>> pendingCompact )
	{
		foreach ( var (baseStem, deferred) in pendingCompact )
		{
			foreach ( var entry in deferred )
				AttachCompactAnimationMetadata( parent, entry.FileName, entry.Anim );

			GD.Print( $"[LevelLoader] UNRESOLVED stem '{baseStem}': no base mesh found in '{label}' for {deferred.Count} M file(s) — check qickload.txt for name mismatches" );
		}
	}
}
