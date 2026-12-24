using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTP;

internal sealed class LevelWadInstaller
{
	private readonly ILevelLoadInstallerHost _host;
	private readonly LevelRuntimeAttachmentInstaller _runtimeAttachmentInstaller;

	public LevelWadInstaller( ILevelLoadInstallerHost host, LevelRuntimeAttachmentInstaller runtimeAttachmentInstaller )
	{
		_host = host;
		_runtimeAttachmentInstaller = runtimeAttachmentInstaller;
	}

	public InstalledLevelWad? Install( LevelWadInstallRequest request )
	{
		var fs = _host.FileSystem;
		var wadName = System.IO.Path.GetFileNameWithoutExtension( request.WadAbsolutePath );
		// Ground and GroundC are editing tools (GroundC carries m_erase).
		// End is installed on demand by StartCelebration, never at park startup.
		if ( request.Label == "feature" && request.WhichUiTypeFilter == 4 &&
		     wadName.ToLowerInvariant() is "ground" or "groundc" or "end" )
			return null;
		var wadVfsPath = fs.GetRelativePath( request.WadAbsolutePath ).TrimStart( '/' );
		var companionDir = $"{request.VfsBase}/{wadName}";
		var samPath = _host.ResolveCaseInsensitiveCompanionPath( companionDir, $"{wadName}.sam" );
		var objectInfo = fs.FileExists( samPath ) ? SamLoader.LoadObject( samPath ) : null;

		if ( request.SpecialOnly && ( objectInfo == null || !objectInfo.IsSpecial ) )
			return null;
		if ( request.WhichUiTypeFilter >= 0 && ( objectInfo == null || objectInfo.WhichUiType != request.WhichUiTypeFilter ) )
			return null;

		var wadOwnTex = _host.LoadAllTexturesFromWad( wadVfsPath );
		var wadTexNames = new HashSet<string>( wadOwnTex.Keys, StringComparer.OrdinalIgnoreCase );
		var localTex = new Dictionary<string, ImageTexture>( request.TerrainTextures, StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in wadOwnTex )
			localTex[kv.Key] = kv.Value;

		var itemNode = BuildSubdirectoryItemNode( wadName, objectInfo, request.VisibilityPredicate );
		if ( request.Label is "feature" or "sideshow" ) itemNode.SetMeta( "dbg_uses_catalog_clips", true );
		request.Parent.AddChild( itemNode );

		// An explicit zero override is distinct from an absent SAM key.
		// A fixed model at the world origin already carries its own elevation.
		ApplySamPosition( objectInfo, itemNode, request.Label, wadName );
		if ( objectInfo?.DontApplyOffset != true || itemNode.Position != Godot.Vector3.Zero )
			SnapNodeToTerrainHeight( itemNode );
		ApplyModelSceneRotation( fs, wadVfsPath, objectInfo, itemNode, request.Label, wadName );

		bool hasRse = fs.FileExists( _host.ResolveCaseInsensitiveCompanionPath( companionDir, $"{wadName}.RSE" ) );
		bool hasHmp = fs.FileExists( _host.ResolveCaseInsensitiveCompanionPath( companionDir, $"{wadName}.hmp" ) );

		bool autoPlayFeatureCompactAnimations = false;
		bool controllerDriven = hasRse || hasHmp;
		bool autoStartTextureAnimations = request.Label == "feature" || hasRse || hasHmp;
		bool skipRideTemplateMeshes = request.Label == "ride" && objectInfo?.Bumper?.WhichTrackType > 0;
		int animationsBefore = _host.CompactAnimationCount;
		string[]? supplementalMeshes = objectInfo != null && objectInfo.SupplementalMeshes.Length > 0
			? objectInfo.SupplementalMeshes
			: null;

		_host.LoadWadMeshes(
			wadVfsPath,
			localTex,
			itemNode,
			$"{request.Label}/{wadName}",
			rseControlled: controllerDriven,
			autoPlayCompactAnimations: autoPlayFeatureCompactAnimations,
			texAnimEnabled: autoStartTextureAnimations,
			wadTexNames: wadTexNames,
			supplementalMeshNames: supplementalMeshes,
			skipRideTemplateMeshes: skipRideTemplateMeshes,
			runtimeWadStem: wadName );

		var installedWad = new InstalledLevelWad(
			RootNode: itemNode,
			WadName: wadName,
			Label: request.Label,
			ObjectInfo: objectInfo,
			VfsBase: request.VfsBase,
			WadVfsPath: wadVfsPath,
			HasRse: hasRse,
			HasHmp: hasHmp,
			AnimationsBefore: animationsBefore,
			AnimationsAfter: _host.CompactAnimationCount,
			ControllerDriven: controllerDriven );

		_runtimeAttachmentInstaller.Attach( installedWad );

		var sgnPath = _host.ResolveCaseInsensitiveCompanionPath( companionDir, $"{wadName}.sgn" );
		var sgn = _host.TryLoadSgnFile( sgnPath, wadName );
		// A gate to another park ships no sign of its own: its board is lettered like
		// the park's entrance.
		if ( sgn == null && objectInfo?.GateTo > 0 )
		{
			var gates = companionDir[..companionDir.LastIndexOf( '/' )]
				.Replace( "obstacles", "features", StringComparison.OrdinalIgnoreCase ) + "/Gates.wad";
			sgn = _host.TryLoadSgnFile( _host.ResolveCaseInsensitiveCompanionPath( gates, "gates.sgn" ), wadName );
		}

		if ( sgn != null )
			_host.ApplySignsToChildren( itemNode, wadName, sgn, objectInfo?.Name );

		return installedWad;
	}

	private static Node3D BuildSubdirectoryItemNode(
		string wadName,
		TpiObjectInfo? objectInfo,
		Func<TpiObjectInfo?, bool>? visibilityPredicate )
	{
		var itemNode = new Node3D
		{
			Name = wadName,
			Visible = visibilityPredicate == null || visibilityPredicate( objectInfo ),
		};

		if ( objectInfo != null )
		{
			itemNode.SetMeta( "dbg_sam_id", objectInfo.Id );
			itemNode.SetMeta( "dbg_sam_name", objectInfo.Name );
			itemNode.SetMeta( "dbg_sam_category", objectInfo.Category );
			itemNode.SetMeta( "dbg_ui_type", objectInfo.WhichUiType );
			itemNode.SetMeta( "dbg_is_obstacle", objectInfo.IsObstacle );
			itemNode.SetMeta( "dbg_is_camera_path", objectInfo.IsCameraPath );
			itemNode.SetMeta( "gate_to", objectInfo.GateTo );
			itemNode.SetMeta( "dbg_is_outside_feature", objectInfo.IsOutsideFeature );
			if ( objectInfo.IsObstacle )
			{
				itemNode.SetMeta( "dbg_obstacle_wad", wadName );
				itemNode.SetMeta( "dbg_delete_after_use", objectInfo.Obstacle?.DeleteAfterUse == true );
			}
		}

		return itemNode;
	}

	private static void ApplyModelSceneRotation(
		BaseFileSystem fs,
		string wadVfsPath,
		TpiObjectInfo? obj,
		Node3D itemNode,
		string label,
		string wadName )
	{
		// World-space obstacles already include the scene basis in their
		// composed MD2 transforms. A rotating part cannot define world up.
		if ( obj?.DontApplyOffset != true || obj.IsObstacle )
			return;
		if ( IsGateLikeObject( obj, wadName ) )
			return;

		if ( !TryResolveWorldSpaceSceneRotation( fs, wadVfsPath, out var rotationDegrees ) )
			return;

		itemNode.RotationDegrees = rotationDegrees;
		GD.Print( $"[LevelLoader] {label}/{wadName}: applied world-space scene rotation {rotationDegrees}" );
	}

	private static bool IsGateLikeObject( TpiObjectInfo? obj, string wadName )
	{
		if ( obj?.Name?.Contains( "gate", StringComparison.OrdinalIgnoreCase ) == true )
			return true;

		return wadName.Contains( "gate", StringComparison.OrdinalIgnoreCase );
	}

	private void ApplySamPosition( TpiObjectInfo? obj, Node3D node, string label, string wadName )
	{
		if ( obj == null )
			return;

		bool hasOverride = obj.HasEngineMapOffsetOverride;
		int engineX = hasOverride ? obj.EngineMapOffsetX : obj.MapOffsetX;
		int engineY = hasOverride ? obj.EngineMapOffsetY : obj.MapOffsetY;
		if ( engineX == 0 && engineY == 0 )
			return;

		var position = _host.EngineOffsetsToLocalOrigin( engineX, engineY );
		node.Position = position;
		if ( OS.IsStdOutVerbose() )
			GD.Print( $"[LevelLoader] {label}/{wadName}: engine offset ({engineX},{engineY}) → world ({position.X:F0},{position.Z:F0})"
				+ ( hasOverride ? " [override]" : " [mapoffset]" ) );
	}

	private void SnapNodeToTerrainHeight( Node3D node )
	{
		var position = node.Position;
		if ( !_host.TryGetTerrainHeightAtWorldXZ( position.X, position.Z, out float terrainY ) )
			return;

		node.Position = new Godot.Vector3( position.X, terrainY, position.Z );
	}

	private static bool TryResolveWorldSpaceSceneRotation(
		BaseFileSystem fs,
		string wadVfsPath,
		out Godot.Vector3 rotationDegrees )
	{
		rotationDegrees = Godot.Vector3.Zero;
		var qickloadPath = $"{wadVfsPath}/qickload.txt";
		if ( !fs.FileExists( qickloadPath ) )
			return false;

		var meshList = fs.ReadAllText( qickloadPath )
			.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

		foreach ( var entry in meshList )
		{
			if ( !entry.EndsWith( ".MD2", StringComparison.OrdinalIgnoreCase ) ||
			     entry.EndsWith( "newenv.MD2", StringComparison.OrdinalIgnoreCase ) )
				continue;

			var modelPath = $"{wadVfsPath}/{entry}";
			if ( !fs.FileExists( modelPath ) )
				continue;

			try
			{
				using var stream = new System.IO.MemoryStream( fs.ReadAllBytes( modelPath ) );
				var model = new OpenTP.ModelFile( stream );
				if ( model.Meshes.Count == 0 )
					continue;
				// A model that ships a route is already in world coordinates, and
				// its moving body cannot define which way is up.
				if ( model.Meshes.Any( mesh => mesh.Route != null ) )
					return false;
				if ( TryResolveWorldSpaceSceneRotation( model.Meshes, out rotationDegrees ) )
					return true;
			}
			catch
			{
			}
		}

		return false;
	}


	private static bool TryResolveWorldSpaceSceneRotation(
		IReadOnlyList<OpenTP.ModelFile.Mesh> meshes,
		out Godot.Vector3 rotationDegrees )
	{
		rotationDegrees = Godot.Vector3.Zero;
		if ( meshes.Count == 0 )
			return false;

		int rootIndex = FindSceneRootMeshIndex( meshes );
		if ( rootIndex < 0 || rootIndex >= meshes.Count )
			return false;

		var normalizedLocalTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( meshes );
		if ( rootIndex >= normalizedLocalTransforms.Length )
			return false;

		var transform = normalizedLocalTransforms[rootIndex];
		var up = new System.Numerics.Vector3( transform.M21, transform.M22, transform.M23 );
		if ( up.LengthSquared() <= 0.0001f )
			return false;

		up = System.Numerics.Vector3.Normalize( up );
		float absX = MathF.Abs( up.X );
		float absY = MathF.Abs( up.Y );
		float absZ = MathF.Abs( up.Z );

		if ( absY >= absX && absY >= absZ )
			return false;

		if ( absZ >= absX )
		{
			rotationDegrees = new Godot.Vector3( up.Z > 0f ? -90f : 90f, 0f, 0f );
			return true;
		}

		rotationDegrees = new Godot.Vector3( 0f, 0f, up.X > 0f ? 90f : -90f );
		return true;
	}

	private static int FindSceneRootMeshIndex( IReadOnlyList<OpenTP.ModelFile.Mesh> meshes )
	{
		int bestIndex = -1;
		int bestDescendants = -1;
		int bestVertices = -1;

		for ( int meshIndex = 0; meshIndex < meshes.Count; meshIndex++ )
		{
			var mesh = meshes[meshIndex];
			if ( mesh.ParentIndex >= 0 || mesh.Vertices == null || mesh.Vertices.Length == 0 )
				continue;

			int descendants = CountDescendants( meshes, meshIndex );
			int vertices = mesh.Vertices.Length;
			if ( descendants > bestDescendants ||
			     ( descendants == bestDescendants && vertices > bestVertices ) )
			{
				bestIndex = meshIndex;
				bestDescendants = descendants;
				bestVertices = vertices;
			}
		}

		return bestIndex;
	}

	private static int CountDescendants( IReadOnlyList<OpenTP.ModelFile.Mesh> meshes, int rootIndex )
	{
		int count = 0;
		for ( int meshIndex = 0; meshIndex < meshes.Count; meshIndex++ )
		{
			int current = meshes[meshIndex].ParentIndex;
			while ( current >= 0 && current < meshes.Count )
			{
				if ( current == rootIndex )
				{
					count++;
					break;
				}

				current = meshes[current].ParentIndex;
			}
		}

		return count;
	}
}
