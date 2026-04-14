using Godot;
using System;
using System.Collections.Generic;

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
		request.Parent.AddChild( itemNode );

		ApplySpecialRotations( wadName, itemNode );
		ApplySamPosition( objectInfo, itemNode, request.Label, wadName );

		bool hasRse = fs.FileExists( _host.ResolveCaseInsensitiveCompanionPath( companionDir, $"{wadName}.RSE" ) );
		bool hasHmp = fs.FileExists( _host.ResolveCaseInsensitiveCompanionPath( companionDir, $"{wadName}.hmp" ) );

		// Fixed level features are expected to visibly animate by default in the park,
		// so they follow the direct compact-animation loop path even if authoring ships
		// with HMP/RSE companions. Interactive obstacle/shop states still use controllers.
		bool autoPlayFeatureCompactAnimations = request.Label == "feature";
		bool controllerDriven = request.UseRseControl && !autoPlayFeatureCompactAnimations && ( hasRse || hasHmp );
		bool autoStartTextureAnimations = request.Label == "feature" || hasRse || hasHmp;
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
			texAnimEnabled: autoStartTextureAnimations,
			wadTexNames: wadTexNames,
			supplementalMeshNames: supplementalMeshes );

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
			itemNode.SetMeta( "dbg_is_outside_feature", objectInfo.IsOutsideFeature );
		}

		return itemNode;
	}

	private static void ApplySpecialRotations( string wadName, Node3D itemNode )
	{
		if ( wadName.Equals( "swamp", StringComparison.OrdinalIgnoreCase ) )
			itemNode.RotationDegrees = new Vector3( 90, 0, 0 );
	}

	private static void ApplySamPosition( TpiObjectInfo? obj, Node3D node, string label, string wadName )
	{
		if ( obj == null )
			return;

		bool hasOverride = obj.EngineMapOffsetX != 0 || obj.EngineMapOffsetY != 0;
		int tileX = hasOverride ? obj.EngineMapOffsetX : obj.MapOffsetX;
		int tileY = hasOverride ? obj.EngineMapOffsetY : obj.MapOffsetY;
		if ( tileX == 0 && tileY == 0 )
			return;

		const float tileSize = TileGrid.TileWorldSize;
		float worldX = tileX * tileSize;
		float worldZ = -( tileY * tileSize );
		node.Position = new Vector3( worldX, 0, worldZ );
		GD.Print( $"[LevelLoader] {label}/{wadName}: tile ({tileX},{tileY}) → world ({worldX:F0},{worldZ:F0})"
			+ ( hasOverride ? " [override]" : " [mapoffset]" ) );
	}
}
