using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private readonly HashSet<(string File, string Texture)> _reportedMissingTextures = new();
	private readonly HashSet<string> _reportedMeshErrors = new();

	private void LoadWadMeshes(
		string wadVfsBase,
		Dictionary<string, ImageTexture> texCache,
		Node3D parent,
		string label,
		bool baseOnly = false,
		bool rseControlled = false,
		bool autoPlayCompactAnimations = false,
		bool firstOnly = false,
		bool texAnimEnabled = false,
		System.Collections.Generic.HashSet<string>? wadTexNames = null,
		string[]? supplementalMeshNames = null,
		bool skipRideTemplateMeshes = false,
		string? runtimeWadStem = null,
		bool catalogMode = false,
		string[]? explicitMeshList = null,
		List<SpawnedModelInfo>? spawnedModels = null )
	{
		foreach ( var _ in LoadWadMeshSteps( wadVfsBase, texCache, parent, label, baseOnly, rseControlled, autoPlayCompactAnimations, firstOnly, texAnimEnabled, wadTexNames, supplementalMeshNames, skipRideTemplateMeshes, runtimeWadStem, catalogMode, explicitMeshList, spawnedModels ) ) { }
	}

	/// <summary>One step per model file, so a preview can spread the work over frames.</summary>
	private IEnumerable<int> LoadWadMeshSteps(
		string wadVfsBase,
		Dictionary<string, ImageTexture> texCache,
		Node3D parent,
		string label,
		bool baseOnly = false,
		bool rseControlled = false,
		bool autoPlayCompactAnimations = false,
		bool firstOnly = false,
		bool texAnimEnabled = false,
		System.Collections.Generic.HashSet<string>? wadTexNames = null,
		string[]? supplementalMeshNames = null,
		bool skipRideTemplateMeshes = false,
		string? runtimeWadStem = null,
		bool catalogMode = false,
		string[]? explicitMeshList = null,
		List<SpawnedModelInfo>? spawnedModels = null,
		Dictionary<string, OpenTP.ModelFile>? parsedModels = null )
	{
		var qickloadPath = $"{wadVfsBase}/qickload.txt";
		if ( explicitMeshList == null && !_fs.FileExists( qickloadPath ) )
		{
			GD.PrintErr( $"[LevelLoader] qickload.txt not found in {wadVfsBase}" );
			yield break;
		}

		var meshList = (explicitMeshList ?? _fs.ReadAllText( qickloadPath )
				.Split( '\n', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries ))
			.Where( entry => !entry.EndsWith( "newenv.MD2", System.StringComparison.OrdinalIgnoreCase ) )
			.Where( entry => !baseOnly || IsBaseTerrainEntry( System.IO.Path.GetFileName( entry ) ) )
			.Take( firstOnly ? 1 : int.MaxValue )
			.ToArray();
		var meshStemHints = new HashSet<string>(
			meshList.Select( file => System.IO.Path.GetFileNameWithoutExtension( file ) ?? string.Empty ),
			System.StringComparer.OrdinalIgnoreCase );

		var pairStems = new HashSet<string>( meshStemHints.Select( NormalizePreviewPairStem ), System.StringComparer.OrdinalIgnoreCase );
		var meshByStem = new Dictionary<string, SpawnedModelInfo>( System.StringComparer.OrdinalIgnoreCase );
		var pendingCompact = new Dictionary<string, List<(string FileName, OpenTP.ModelFile.CompactAnimationData Anim)>>( System.StringComparer.OrdinalIgnoreCase );
		var pendingUnknownConstruct = new Dictionary<string, List<(string FileName, OpenTP.ModelFile.UnknownConstructAnimationData Anim)>>( System.StringComparer.OrdinalIgnoreCase );
		var pendingTexSwap = new Dictionary<string, List<(string FileName, OpenTP.ModelFile.UnknownAnimationTiming Timing, System.Collections.Generic.HashSet<string>? WadTexNames)>>( System.StringComparer.OrdinalIgnoreCase );
		var animatedInstances = new HashSet<MeshInstance3D>();

		int loaded = 0;
		int animated = 0;
		int failed = 0;

		foreach ( var fileName in meshList )
		{
			yield return 0;
			var stem = System.IO.Path.GetFileNameWithoutExtension( fileName );

			if ( ShouldSkipMeshEntry( stem, catalogMode, skipRideTemplateMeshes ) ||
			     (explicitMeshList == null && IsPairedPreview( stem, meshStemHints, pairStems )) )
				continue;
			
			var path = $"{wadVfsBase}/{fileName}";
			if ( !_fs.FileExists( path ) )
			{
				failed++;
				continue;
			}

			try
			{
				var model = parsedModels != null && parsedModels.TryGetValue( path, out var parsed )
					? parsed
					: new OpenTP.ModelFile( new System.IO.MemoryStream( _fs.ReadAllBytes( path ) ) );
				if ( HandleCompactAnimationModel( model, fileName, stem, parent, meshByStem, meshStemHints, pendingCompact, animatedInstances, rseControlled, autoPlayCompactAnimations ) )
				{
					animated++;
					continue;
				}

				if ( HandleUnknownConstructModel( model, fileName, stem, parent, meshByStem, meshStemHints, pendingUnknownConstruct ) )
				{
					animated++;
					continue;
				}

				if ( HandleTextureSwapModel( model, fileName, stem, parent, texCache, meshByStem, meshStemHints, pendingTexSwap, texAnimEnabled, wadTexNames ) )
				{
					animated++;
					continue;
				}

				var modelTextures = ResolveSharedModelTextures( path, model, texCache );
				if ( SpawnModel( model, fileName, modelTextures, parent, out var spawned ) )
				{
					loaded++;
					meshByStem[stem] = spawned!;
					spawnedModels?.Add( spawned! );
					BindDeferredAnimations( stem, spawned!, pendingCompact, pendingUnknownConstruct, pendingTexSwap, animatedInstances, modelTextures, rseControlled, autoPlayCompactAnimations );
				}
				else
				{
					failed++;
				}
			}
			catch ( System.Exception ex )
			{
				if ( OS.IsStdOutVerbose() || ex is not System.IO.InvalidDataException || _reportedMeshErrors.Add( ex.Message ) )
					GD.Print( $"[LevelLoader] Skipped {fileName}: {ex.Message}" );
				failed++;
			}
		}

		LogUnresolvedCompactAnimations( parent, label, pendingCompact );
		LogUnresolvedUnknownConstructAnimations( parent, label, pendingUnknownConstruct );
		LogUnresolvedTextureSwapAnimations( parent, label, pendingTexSwap );
		ResolveSupplementalMeshAnchors( parent, meshByStem, supplementalMeshNames );
	}

	private static bool ShouldSkipMeshEntry(
		string stem,
		bool catalogMode,
		bool skipRideTemplateMeshes )
	{
		if ( catalogMode && stem.Contains( "trck", System.StringComparison.OrdinalIgnoreCase ) )
			return true;

		return skipRideTemplateMeshes && ( stem.Contains( "trck", System.StringComparison.OrdinalIgnoreCase ) ||
			stem.Contains( "pylon", System.StringComparison.OrdinalIgnoreCase ) );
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
		=> OpenTP.ModelTransformComposer.TryResolveSupplementalPlacement(
			meshByStem.Select( pair => new OpenTP.ModelTransformComposer.ScenePlacement(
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

	internal static Transform3D ConvertGamePlacementToGodotTransform( System.Numerics.Matrix4x4 placementTransform )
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
		OpenTP.ModelFile model,
		string fileName,
		string stem,
		Node3D parent,
		Dictionary<string, SpawnedModelInfo> meshByStem,
		HashSet<string> meshStemHints,
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.CompactAnimationData Anim)>> pendingCompact,
		HashSet<MeshInstance3D> animatedInstances,
		bool rseControlled,
		bool autoPlayCompactAnimations )
	{
		if ( model.CompactAnimation == null )
			return false;

		var baseStem = TryGetCompactAnimationBaseStem( stem )
			?? FindCompanionBaseStem( stem, meshByStem, meshStemHints );
		if ( baseStem == null )
		{
			const string error = "no base stem match";
			GD.PrintErr( $"[LevelLoader] {fileName}: {error} — attached to parent '{parent.Name}'" );
			AttachCompactAnimationMetadata( parent, fileName, model.CompactAnimation, status: "unresolved", error: error );
			return true;
		}

		if ( meshByStem.TryGetValue( baseStem, out var baseMesh ) )
		{
			BindCompactAnimationToSpawnedMesh( baseMesh, fileName, baseStem, model.CompactAnimation, animatedInstances, rseControlled, autoPlayCompactAnimations );
			return true;
		}

		QueuePendingCompactAnimation( pendingCompact, baseStem, fileName, model.CompactAnimation );
		return true;
	}

	private bool HandleTextureSwapModel(
		OpenTP.ModelFile model,
		string fileName,
		string stem,
		Node3D parent,
		Dictionary<string, ImageTexture> texCache,
		Dictionary<string, SpawnedModelInfo> meshByStem,
		HashSet<string> meshStemHints,
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.UnknownAnimationTiming Timing, System.Collections.Generic.HashSet<string>? WadTexNames)>> pendingTexSwap,
		bool texAnimEnabled,
		System.Collections.Generic.HashSet<string>? wadTexNames )
	{
		if ( model.TextureAnimationTiming == null )
			return false;

		var baseStem = TryGetCompactAnimationBaseStem( stem )
			?? FindCompanionBaseStem( stem, meshByStem, meshStemHints );

		if ( IsConstructCompactAnimationFile( fileName ) )
		{
			if ( baseStem != null && meshByStem.TryGetValue( baseStem, out var constructBaseMesh ) )
			{
				if ( !TryBindUnknownConstructAnimation( constructBaseMesh, fileName, model.TextureAnimationTiming, model.UnknownConstructAnimation, baseStem ) )
				{
					AttachTextureSwapAnimationMetadata(
						parent,
						fileName,
						model.TextureAnimationTiming,
						status: "decode-unknown",
						error: "timed construct companion could not bind fallback build animation",
						baseStem: baseStem );
				}
			}
			else
			{
				AttachTextureSwapAnimationMetadata(
					parent,
					fileName,
					model.TextureAnimationTiming,
					status: "decode-unknown",
					error: "timed companion decode fell back to unknown timing; construct suffix indicates this is not a texture-swap animation",
					baseStem: baseStem );
			}
			return true;
		}

		if ( !texAnimEnabled )
		{
			const string error = "texture-swap timing found but texAnimEnabled=false";
			GD.PrintErr( $"[LevelLoader] {fileName}: {error}" );
			AttachTextureSwapAnimationMetadata( parent, fileName, model.TextureAnimationTiming, status: "disabled", error: error, baseStem: baseStem );
			return true;
		}

		if ( baseStem == null )
		{
			const string error = "texture-swap timing found but no base stem match";
			GD.PrintErr( $"[LevelLoader] {fileName}: {error} — dropped (unrecognised suffix pattern)" );
			AttachTextureSwapAnimationMetadata( parent, fileName, model.TextureAnimationTiming, status: "unresolved", error: error );
			return true; // consumed — don't pass to SpawnModel (TEXSWAP files have no geometry)
		}

		if ( meshByStem.TryGetValue( baseStem, out var baseMesh ) )
		{
			if ( !TryBindTextureSwapAnimation( baseMesh.Instance, model.TextureAnimationTiming, texCache, fileName, wadTexNames, out var failureReason ) )
				AttachTextureSwapAnimationMetadata( baseMesh.Instance, fileName, model.TextureAnimationTiming, status: "bind-failed", error: failureReason, baseStem: baseStem );
		}
		else
		{
			QueuePendingTextureSwap( pendingTexSwap, baseStem, fileName, model.TextureAnimationTiming, wadTexNames );
		}

		return true;
	}

	private bool HandleUnknownConstructModel(
		OpenTP.ModelFile model,
		string fileName,
		string stem,
		Node3D parent,
		Dictionary<string, SpawnedModelInfo> meshByStem,
		HashSet<string> meshStemHints,
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.UnknownConstructAnimationData Anim)>> pendingUnknownConstruct )
	{
		if ( model.UnknownConstructAnimation == null || !IsConstructCompactAnimationFile( fileName ) )
			return false;

		var baseStem = TryGetCompactAnimationBaseStem( stem )
			?? FindCompanionBaseStem( stem, meshByStem, meshStemHints );
		var timing = new OpenTP.ModelFile.UnknownAnimationTiming
		{
			FrameCount = model.UnknownConstructAnimation.FrameCount,
			FrameDurationMs = model.UnknownConstructAnimation.FrameDurationMs,
		};

		if ( baseStem == null )
		{
			const string error = "construct companion found but no base stem match";
			GD.PrintErr( $"[LevelLoader] {fileName}: {error} — attached to parent '{parent.Name}'" );
			AttachTextureSwapAnimationMetadata( parent, fileName, timing, status: "unresolved", error: error );
			return true;
		}

		if ( meshByStem.TryGetValue( baseStem, out var baseMesh ) )
		{
			if ( !TryBindUnknownConstructAnimation( baseMesh, fileName, timing, model.UnknownConstructAnimation, baseStem ) )
			{
				AttachTextureSwapAnimationMetadata(
					parent,
					fileName,
					timing,
					status: "decode-unknown",
					error: "construct companion could not bind fallback build animation",
					baseStem: baseStem );
			}
			return true;
		}

		QueuePendingUnknownConstruct( pendingUnknownConstruct, baseStem, fileName, model.UnknownConstructAnimation );
		return true;
	}

	private void BindDeferredAnimations(
		string stem,
		SpawnedModelInfo spawned,
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.CompactAnimationData Anim)>> pendingCompact,
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.UnknownConstructAnimationData Anim)>> pendingUnknownConstruct,
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.UnknownAnimationTiming Timing, System.Collections.Generic.HashSet<string>? WadTexNames)>> pendingTexSwap,
		HashSet<MeshInstance3D> animatedInstances,
		Dictionary<string, ImageTexture> texCache,
		bool rseControlled,
		bool autoPlayCompactAnimations )
	{
		if ( pendingCompact.TryGetValue( stem, out var deferredCompact ) )
		{
			foreach ( var entry in deferredCompact )
				BindCompactAnimationToSpawnedMesh( spawned, entry.FileName, stem, entry.Anim, animatedInstances, rseControlled, autoPlayCompactAnimations );
			pendingCompact.Remove( stem );
		}

		if ( pendingUnknownConstruct.TryGetValue( stem, out var deferredUnknownConstruct ) )
		{
			foreach ( var entry in deferredUnknownConstruct )
			{
				var timing = new OpenTP.ModelFile.UnknownAnimationTiming
				{
					FrameCount = entry.Anim.FrameCount,
					FrameDurationMs = entry.Anim.FrameDurationMs,
				};
				if ( !TryBindUnknownConstructAnimation( spawned, entry.FileName, timing, entry.Anim, stem ) )
				{
					AttachTextureSwapAnimationMetadata(
						spawned.Instance,
						entry.FileName,
						timing,
						status: "decode-unknown",
						error: "deferred construct companion could not bind fallback build animation",
						baseStem: stem );
				}
			}
			pendingUnknownConstruct.Remove( stem );
		}

		if ( pendingTexSwap.TryGetValue( stem, out var deferredTextureSwaps ) )
		{
			foreach ( var entry in deferredTextureSwaps )
			{
				if ( !TryBindTextureSwapAnimation( spawned.Instance, entry.Timing, texCache, entry.FileName, entry.WadTexNames, out var failureReason ) )
					AttachTextureSwapAnimationMetadata( spawned.Instance, entry.FileName, entry.Timing, status: "bind-failed", error: failureReason, baseStem: stem );
			}
			pendingTexSwap.Remove( stem );
		}
	}

	private void BindCompactAnimationToSpawnedMesh(
		SpawnedModelInfo spawned,
		string fileName,
		string stem,
		OpenTP.ModelFile.CompactAnimationData animation,
		HashSet<MeshInstance3D> animatedInstances,
		bool rseControlled,
		bool autoPlayCompactAnimations )
	{
		bool alreadyBound = animatedInstances.Contains( spawned.Instance );
		// Keep alternate preview clips available without starting multiple
		// animations on a single mesh.
		if ( alreadyBound && spawned.Instance.GetParent()?.GetMeta( "dbg_uses_catalog_clips", false ).AsBool() == true )
			autoPlayCompactAnimations = false;
		else if ( alreadyBound && !rseControlled )
		{
			const string error = "already has an animation (enable RSE VM for multi-state)";
			AttachCompactAnimationMetadata( spawned.Instance, fileName, animation, status: "skipped-existing", error: error, baseStem: stem );
			return;
		}

		var metadataNode = AttachCompactAnimationMetadata( spawned.Instance, fileName, animation );
		if ( TryBindCompactTerrainAnimation( spawned, fileName, animation, metadataNode, rseControlled, autoPlayCompactAnimations ) )
			animatedInstances.Add( spawned.Instance );
		else
		{
			metadataNode.SetMeta( "dbg_anim_status", "bind-failed" );
			metadataNode.SetMeta( "dbg_anim_error", "compact animation bind failed" );
		}
	}

	private static void QueuePendingCompactAnimation(
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.CompactAnimationData Anim)>> pendingCompact,
		string baseStem,
		string fileName,
		OpenTP.ModelFile.CompactAnimationData animation )
	{
		if ( !pendingCompact.TryGetValue( baseStem, out var pending ) )
		{
			pending = new();
			pendingCompact[baseStem] = pending;
		}

		pending.Add( (fileName, animation) );
	}

	private static void QueuePendingUnknownConstruct(
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.UnknownConstructAnimationData Anim)>> pendingUnknownConstruct,
		string baseStem,
		string fileName,
		OpenTP.ModelFile.UnknownConstructAnimationData animation )
	{
		if ( !pendingUnknownConstruct.TryGetValue( baseStem, out var pending ) )
		{
			pending = new();
			pendingUnknownConstruct[baseStem] = pending;
		}

		pending.Add( (fileName, animation) );
	}

	private static void QueuePendingTextureSwap(
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.UnknownAnimationTiming Timing, System.Collections.Generic.HashSet<string>? WadTexNames)>> pendingTexSwap,
		string baseStem,
		string fileName,
		OpenTP.ModelFile.UnknownAnimationTiming timing,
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
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.CompactAnimationData Anim)>> pendingCompact )
	{
		foreach ( var (baseStem, deferred) in pendingCompact )
		{
			foreach ( var entry in deferred )
				AttachCompactAnimationMetadata( parent, entry.FileName, entry.Anim, status: "unresolved", error: "no base mesh found in load group", baseStem: baseStem );

			GD.Print( $"[LevelLoader] UNRESOLVED stem '{baseStem}': no base mesh found in '{label}' for {deferred.Count} M file(s) — check qickload.txt for name mismatches" );
		}
	}

	private static void LogUnresolvedTextureSwapAnimations(
		Node3D parent,
		string label,
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.UnknownAnimationTiming Timing, System.Collections.Generic.HashSet<string>? WadTexNames)>> pendingTexSwap )
	{
		foreach ( var (baseStem, deferred) in pendingTexSwap )
		{
			foreach ( var entry in deferred )
			{
				AttachTextureSwapAnimationMetadata(
					parent,
					entry.FileName,
					entry.Timing,
					status: "unresolved",
					error: "no base mesh found in load group",
					baseStem: baseStem );
			}

			GD.Print( $"[LevelLoader] UNRESOLVED texture-swap stem '{baseStem}': no base mesh found in '{label}' for {deferred.Count} companion file(s) — check qickload.txt for name mismatches" );
		}
	}

	private static void LogUnresolvedUnknownConstructAnimations(
		Node3D parent,
		string label,
		Dictionary<string, List<(string FileName, OpenTP.ModelFile.UnknownConstructAnimationData Anim)>> pendingUnknownConstruct )
	{
		foreach ( var (baseStem, deferred) in pendingUnknownConstruct )
		{
			foreach ( var entry in deferred )
			{
				AttachTextureSwapAnimationMetadata(
					parent,
					entry.FileName,
					new OpenTP.ModelFile.UnknownAnimationTiming
					{
						FrameCount = entry.Anim.FrameCount,
						FrameDurationMs = entry.Anim.FrameDurationMs,
					},
					status: "unresolved",
					error: "no base mesh found in load group",
					baseStem: baseStem );
			}

			GD.Print( $"[LevelLoader] UNRESOLVED construct stem '{baseStem}': no base mesh found in '{label}' for {deferred.Count} construct companion file(s)" );
		}
	}

	// The terrain mesh and its own idle clips (basem.MD2, basem1.MD2: rivers, waterfalls).
	private static bool IsBaseTerrainEntry( string fileName )
		=> System.Text.RegularExpressions.Regex.IsMatch( fileName, @"^base(m\d*)?\.md2$",
			System.Text.RegularExpressions.RegexOptions.IgnoreCase );
}
