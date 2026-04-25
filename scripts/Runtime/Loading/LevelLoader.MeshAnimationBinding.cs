using System;
using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private static readonly HashSet<string> ScrollingTextures =
		new( System.StringComparer.OrdinalIgnoreCase )
		{ "river2", "river3", "river4", "waterfall", "wfall", "lakesurf", "lake", "wr_water3", "dk_water3" };

	private static bool IsScrollingTexture( string name ) => ScrollingTextures.Contains( name );

	private static bool TryGetCompactAnimationMarker( string stem, out int markerIndex, out char marker )
	{
		markerIndex = -1;
		marker = '\0';
		if ( stem.Length == 0 )
			return false;

		int index = stem.Length - 1;
		while ( index >= 0 && char.IsDigit( stem[index] ) )
			index--;

		if ( index <= 0 )
			return false;

		char suffix = char.ToLowerInvariant( stem[index] );
		if ( suffix != 'm' && suffix != 'c' && suffix != 'i' && suffix != 'x' )
			return false;

		markerIndex = index;
		marker = suffix;
		return true;
	}

	private static string? TryGetCompactAnimationBaseStem( string stem )
	{
		if ( !TryGetCompactAnimationMarker( stem, out int markerIndex, out _ ) )
			return null;

		return stem[..markerIndex];
	}

	private static bool IsIdleCompactAnimationFile( string fileName )
	{
		var stem = System.IO.Path.GetFileNameWithoutExtension( fileName );
		return TryGetCompactAnimationMarker( stem, out _, out char marker ) && marker == 'm';
	}

	private static bool IsConstructCompactAnimationFile( string fileName )
	{
		var stem = System.IO.Path.GetFileNameWithoutExtension( fileName );
		return TryGetCompactAnimationMarker( stem, out _, out char marker ) && marker == 'c';
	}

	/// <summary>
	/// Finds a base mesh for a companion animation file by stripping 1-4 trailing characters.
	/// This lets animation companions bind even when they appear before the base mesh in qickload.txt.
	/// </summary>
	private static string? FindCompanionBaseStem(
		string stem,
		Dictionary<string, SpawnedModelInfo> meshByStem,
		HashSet<string> meshStemHints )
	{
		for ( int strip = 1; strip <= 4; strip++ )
		{
			if ( stem.Length <= strip )
				break;
			var candidate = stem[..^strip];
			if ( meshByStem.ContainsKey( candidate ) || meshStemHints.Contains( candidate ) )
				return candidate;
		}

		return null;
	}

	private static Node AttachCompactAnimationMetadata(
		Node target,
		string fileName,
		OpenTP.ModelFile.CompactAnimationData anim,
		string status = "discovered",
		string? error = null,
		string? baseStem = null )
	{
		var animNode = new Node
		{
			Name = $"{System.IO.Path.GetFileNameWithoutExtension( fileName )}_compact_anim"
		};
		animNode.SetMeta( "dbg_model", fileName );
		animNode.SetMeta( "dbg_anim_file", fileName );
		animNode.SetMeta( "dbg_anim_kind", "compact" );
		animNode.SetMeta( "dbg_anim_frames", anim.FrameCount );
		animNode.SetMeta( "dbg_anim_frame_ms", anim.FrameDurationMs );
		animNode.SetMeta( "dbg_anim_scale_16_16", anim.PlaybackScale16_16 );
		animNode.SetMeta( "dbg_anim_segments", anim.SegmentCount );
		animNode.SetMeta( "dbg_anim_vertices", anim.TotalAffectedVertices );
		animNode.SetMeta( "dbg_anim_segment_table", anim.SegmentTableOffset );
		animNode.SetMeta( "dbg_anim_payload_table", anim.PayloadTableOffset );
		animNode.SetMeta( "dbg_anim_scalar_table", anim.ScalarTableOffset );
		animNode.SetMeta( "dbg_anim_current_frame", -1 );
		animNode.SetMeta( "dbg_anim_status", status );
		if ( !string.IsNullOrWhiteSpace( error ) )
			animNode.SetMeta( "dbg_anim_error", error );
		if ( !string.IsNullOrWhiteSpace( baseStem ) )
			animNode.SetMeta( "dbg_anim_base_stem", baseStem );
		target.AddChild( animNode );

		return animNode;
	}

	private static Node AttachTextureSwapAnimationMetadata(
		Node target,
		string fileName,
		OpenTP.ModelFile.UnknownAnimationTiming timing,
		string status,
		string? error = null,
		string? baseStem = null )
	{
		var animNode = new Node
		{
			Name = $"{System.IO.Path.GetFileNameWithoutExtension( fileName )}_texswap_diag"
		};
		animNode.SetMeta( "dbg_anim_file", fileName );
		animNode.SetMeta( "dbg_anim_kind", "texture-swap" );
		animNode.SetMeta( "dbg_anim_frames", timing.FrameCount );
		animNode.SetMeta( "dbg_anim_frame_ms", timing.FrameDurationMs );
		animNode.SetMeta( "dbg_anim_current_frame", -1 );
		animNode.SetMeta( "dbg_anim_status", status );
		if ( !string.IsNullOrWhiteSpace( error ) )
			animNode.SetMeta( "dbg_anim_error", error );
		if ( !string.IsNullOrWhiteSpace( baseStem ) )
			animNode.SetMeta( "dbg_anim_base_stem", baseStem );
		target.AddChild( animNode );
		return animNode;
	}

	private bool TryBindTextureSwapAnimation(
		MeshInstance3D baseMesh,
		OpenTP.ModelFile.UnknownAnimationTiming timing,
		Dictionary<string, ImageTexture> texCache,
		string mFileName,
		System.Collections.Generic.HashSet<string>? wadTexNames,
		out string? failureReason )
	{
		failureReason = null;
		var mesh = baseMesh.Mesh as ArrayMesh;
		if ( mesh == null )
		{
			failureReason = $"base mesh '{baseMesh.Name}' has no ArrayMesh";
			GD.PrintErr( $"[LevelLoader] {System.IO.Path.GetFileName( mFileName )}: {failureReason}" );
			return false;
		}

		// Retrieve surface names from metadata (stored as pipe-separated string when mesh was created)
		var surfaceNamesStr = baseMesh.GetMeta( "SurfaceNames", "" ).AsString();
		var surfaceNamesArray = string.IsNullOrEmpty( surfaceNamesStr ) 
			? new string[mesh.GetSurfaceCount()]
			: surfaceNamesStr.Split( '|' );
		
		var allSurfaceNames = new System.Collections.Generic.List<string>();
		var swapSurfaces = new List<(int SurfaceIdx, string BaseName, int StartNum)>();
		for ( int surfaceIndex = 0; surfaceIndex < mesh.GetSurfaceCount(); surfaceIndex++ )
		{
			// Get surface name from stored metadata, or fall back to SurfaceGetName
			string? textureName = null;
			if ( surfaceIndex < surfaceNamesArray.Length && !string.IsNullOrEmpty( surfaceNamesArray[surfaceIndex] ) )
				textureName = surfaceNamesArray[surfaceIndex];
			if ( string.IsNullOrEmpty( textureName ) )
				textureName = mesh.SurfaceGetName( surfaceIndex );
				
			allSurfaceNames.Add( textureName ?? "(unnamed)" );
			if ( string.IsNullOrEmpty( textureName ) )
				continue;

			int i = textureName.Length - 1;
			while ( i >= 0 && char.IsDigit( textureName[i] ) )
				i--;
			if ( i < 0 || i == textureName.Length - 1 )
				continue;

			string baseName = textureName[..(i + 1)];
			if ( !int.TryParse( textureName[(i + 1)..], out int startNum ) )
				continue;

			// When WAD-local texture names are known, skip surfaces whose start texture
			// isn't WAD-specific (e.g. shared path tiles like ns_path01 that happen to
			// be sequential but are not animation frames).
			if ( wadTexNames != null )
			{
				string startKey2 = $"{baseName}{startNum:D2}";
				string startKey1 = $"{baseName}{startNum}";
				if ( !wadTexNames.Contains( startKey2 ) && !wadTexNames.Contains( startKey1 ) )
					continue;
			}

			swapSurfaces.Add( (surfaceIndex, baseName, startNum) );
		}

		if ( swapSurfaces.Count == 0 )
		{
			failureReason = $"no sequential-texture surfaces found on '{baseMesh.Name}' (found {allSurfaceNames.Count} surfaces: {string.Join( ", ", allSurfaceNames )})";
			return false;
		}

		var groups = new Dictionary<string, List<(int SurfaceIdx, int StartNum)>>();
		foreach ( var (surfaceIndex, baseName, startNum) in swapSurfaces )
		{
			if ( !groups.TryGetValue( baseName, out var list ) )
			{
				list = new();
				groups[baseName] = list;
			}

			list.Add( (surfaceIndex, startNum) );
		}

		int createdAnimators = 0;
		foreach ( var (baseName, surfaces) in groups )
		{
			if ( CreateTextureSwapAnimator( baseMesh, timing, texCache, mFileName, baseName, surfaces ) )
				createdAnimators++;
		}

		if ( createdAnimators == 0 )
		{
			failureReason = $"no usable texture-swap groups were created on '{baseMesh.Name}'";
			return false;
		}

		return true;
	}

	private bool CreateTextureSwapAnimator(
		MeshInstance3D baseMesh,
		OpenTP.ModelFile.UnknownAnimationTiming timing,
		Dictionary<string, ImageTexture> texCache,
		string mFileName,
		string baseName,
		List<(int SurfaceIdx, int StartNum)> surfaces )
	{
		int startNum = surfaces.Count > 0 ? surfaces.Min( surface => surface.StartNum ) : 1;

		int maxFrames = timing.FrameCount > 0 ? timing.FrameCount : 99;
		var frames = new List<ImageTexture>();
		for ( int frameNumber = startNum; frameNumber <= startNum + maxFrames - 1; frameNumber++ )
		{
			ImageTexture? texture;
			if ( !texCache.TryGetValue( $"{baseName}{frameNumber:D2}", out texture ) )
				texCache.TryGetValue( $"{baseName}{frameNumber}", out texture );

			if ( texture == null )
				break;

			frames.Add( texture );
		}

		if ( frames.Count < 2 )
		{
			return false;
		}

		int frameDurationMs = System.Math.Max( 1, timing.FrameDurationMs );
		var animator = new TextureSwapAnimator
		{
			Name = $"{System.IO.Path.GetFileNameWithoutExtension( mFileName )}_{baseName}_texswap",
			Target = baseMesh,
			SurfaceIndices = surfaces.Select( surface => surface.SurfaceIdx ).ToArray(),
			Frames = frames.ToArray(),
			FrameDurationMs = frameDurationMs,
			PlaybackSpeedMultiplier = AnimationSpeedMultiplier,
			IsPlaying = AnimatingTextures,
		};
		animator.SetMeta( "dbg_anim_file", mFileName );
		animator.SetMeta( "dbg_anim_kind", "texture-swap" );
		animator.SetMeta( "dbg_anim_frames", frames.Count );
		animator.SetMeta( "dbg_anim_frame_ms", frameDurationMs );
		animator.SetMeta( "dbg_anim_current_frame", 0 );
		animator.SetMeta( "dbg_anim_base_name", baseName );
		animator.SetMeta( "dbg_anim_status", "bound" );
		baseMesh.AddChild( animator );

		GD.Print( $"[LevelLoader] {System.IO.Path.GetFileName( mFileName )}: texture swap '{baseName}' {frames.Count} frames × {frameDurationMs}ms on '{baseMesh.Name}'" );
		return true;
	}
}
