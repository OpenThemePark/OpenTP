using System;
using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private static readonly HashSet<string> ScrollingTextures =
		new( System.StringComparer.OrdinalIgnoreCase )
		{ "river2", "river3", "river4", "waterfall", "wfall", "lakesurf", "lake", "wr_water3", "dk_water3" };

	private static readonly HashSet<string> HiddenTextures =
		new( System.StringComparer.OrdinalIgnoreCase ) { "sign1", "sign2" };

	private static bool IsHiddenTexture( string name ) => HiddenTextures.Contains( name );

	private static bool IsScrollingTexture( string name ) => ScrollingTextures.Contains( name );

	private static string? TryGetCompactAnimationBaseStem( string stem )
	{
		if ( stem.Length == 0 )
			return null;

		int index = stem.Length - 1;
		while ( index >= 0 && char.IsDigit( stem[index] ) )
			index--;

		if ( index <= 0 || char.ToLowerInvariant( stem[index] ) != 'm' )
			return null;

		return stem[..index];
	}

	private static bool IsIdleCompactAnimationFile( string fileName )
	{
		var stem = System.IO.Path.GetFileNameWithoutExtension( fileName );
		return TryGetCompactAnimationBaseStem( stem ) != null;
	}

	/// <summary>
	/// Finds a base mesh for a texture-swap companion file by stripping 1–4 trailing characters.
	/// Handles suffixes like c/e/i/s (tvsim → tvsimc) and longer patterns.
	/// Returns the base stem if found in <paramref name="meshByStem"/>, otherwise null.
	/// </summary>
	private static string? FindTextureSwapBaseStem( string stem, Dictionary<string, SpawnedModelInfo> meshByStem )
	{
		for ( int strip = 1; strip <= 4; strip++ )
		{
			if ( stem.Length <= strip )
				break;
			var candidate = stem[..^strip];
			if ( meshByStem.ContainsKey( candidate ) )
				return candidate;
		}

		return null;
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

	private void TryBindTextureSwapAnimation(
		MeshInstance3D baseMesh,
		OpenTPW.ModelFile.UnknownAnimationTiming timing,
		Dictionary<string, ImageTexture> texCache,
		string mFileName,
		System.Collections.Generic.HashSet<string>? wadTexNames = null )
	{
		var mesh = baseMesh.Mesh as ArrayMesh;
		if ( mesh == null )
			return;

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
			string textureName = null;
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
			GD.Print( $"[LevelLoader] {System.IO.Path.GetFileName( mFileName )}: no sequential-texture surfaces found on '{baseMesh.Name}' (found {allSurfaceNames.Count} surfaces: {string.Join( ", ", allSurfaceNames )})" );
			return;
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

		foreach ( var (baseName, surfaces) in groups )
			CreateTextureSwapAnimator( baseMesh, timing, texCache, mFileName, baseName, surfaces );
	}

	private void CreateTextureSwapAnimator(
		MeshInstance3D baseMesh,
		OpenTPW.ModelFile.UnknownAnimationTiming timing,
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
			GD.Print( $"[LevelLoader] {System.IO.Path.GetFileName( mFileName )}: only {frames.Count} frame(s) for '{baseName}', skipping" );
			return;
		}

		int frameDurationMs = System.Math.Max( 1, timing.FrameDurationMs );
		var animator = new TextureSwapAnimator
		{
			Name = $"{System.IO.Path.GetFileNameWithoutExtension( mFileName )}_{baseName}_texswap",
			Target = baseMesh,
			SurfaceIndices = surfaces.Select( surface => surface.SurfaceIdx ).ToArray(),
			Frames = frames.ToArray(),
			FrameDurationMs = frameDurationMs,
			IsPlaying = EnableAnimations,
		};
		animator.SetMeta( "dbg_anim_file", mFileName );
		animator.SetMeta( "dbg_anim_kind", "texture-swap" );
		animator.SetMeta( "dbg_anim_frames", frames.Count );
		animator.SetMeta( "dbg_anim_frame_ms", frameDurationMs );
		animator.SetMeta( "dbg_anim_current_frame", 0 );
		animator.SetMeta( "dbg_anim_base_name", baseName );
		baseMesh.AddChild( animator );

		GD.Print( $"[LevelLoader] {System.IO.Path.GetFileName( mFileName )}: texture swap '{baseName}' {frames.Count} frames × {frameDurationMs}ms on '{baseMesh.Name}'" );
	}
}
