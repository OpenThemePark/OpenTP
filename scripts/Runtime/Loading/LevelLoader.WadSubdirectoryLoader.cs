using System;
using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private void LoadHoardings( string wadVfsPath, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
	{
		var localTex = new Dictionary<string, ImageTexture>( terrainTex, System.StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in LoadTextureDir( $"{wadVfsPath}/textures" ) )
			localTex[kv.Key] = kv.Value;
		LoadWadMeshes( wadVfsPath, localTex, parent, "hoardings" );
	}

	private void LoadObstacles( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> LoadWadSubdirectory( vfsBase, terrainTex, parent, "obstacle",
			visibilityPredicate: o => o?.IsObstacle == true || o?.IsCameraPath == true );

	private void LoadFeatures( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> LoadWadSubdirectory( vfsBase, terrainTex, parent, "feature",
			visibilityPredicate: o => o?.IsOutsideFeature == true || o?.WhichUiType == 4 || o?.Name.Contains( "Gates" ) == true || o?.IsCameraPath == true);

	private void LoadRides( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> LoadWadSubdirectory( vfsBase, terrainTex, parent, "ride", specialOnly: true, useRseControl: false );

	private void LoadShops( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> LoadWadSubdirectory( vfsBase, terrainTex, parent, "shop", specialOnly: true, useRseControl: true );

	private void LoadWadSubdirectory(
		string vfsBase,
		Dictionary<string, ImageTexture> terrainTex,
		Node3D parent,
		string label,
		bool specialOnly = false,
		int whichUiTypeFilter = -1,
		bool useRseControl = true,
		System.Func<TpiObjectInfo?, bool>? visibilityPredicate = null )
	{
		var absDir = _fs.GetAbsolutePath( vfsBase );
		if ( !System.IO.Directory.Exists( absDir ) )
		{
			GD.Print( $"[LevelLoader] No {label} dir at {vfsBase}" );
			return;
		}

		foreach ( var wadAbsPath in System.IO.Directory.GetFiles( absDir, "*.wad" ) )
			LoadSubdirectoryWad( wadAbsPath, vfsBase, terrainTex, parent, label, specialOnly, whichUiTypeFilter, useRseControl, visibilityPredicate );
	}

	private void LoadSubdirectoryWad(
		string wadAbsPath,
		string vfsBase,
		Dictionary<string, ImageTexture> terrainTex,
		Node3D parent,
		string label,
		bool specialOnly,
		int whichUiTypeFilter,
		bool useRseControl,
		System.Func<TpiObjectInfo?, bool>? visibilityPredicate )
	{
		var wadName = System.IO.Path.GetFileNameWithoutExtension( wadAbsPath );
		var wadVfsPath = _fs.GetRelativePath( wadAbsPath ).TrimStart( '/' );
		var samPath = ResolveCaseInsensitiveCompanionPath( $"{vfsBase}/{wadName}", $"{wadName}.sam" );
		var objectInfo = _fs.FileExists( samPath ) ? SamLoader.LoadObject( samPath ) : null;

		if ( specialOnly && (objectInfo == null || !objectInfo.IsSpecial) )
			return;
		if ( whichUiTypeFilter >= 0 && (objectInfo == null || objectInfo.WhichUiType != whichUiTypeFilter) )
			return;

		var wadOwnTex = LoadAllTexturesFromWad( wadVfsPath );
		var wadTexNames = new System.Collections.Generic.HashSet<string>( wadOwnTex.Keys, System.StringComparer.OrdinalIgnoreCase );
		var localTex = new Dictionary<string, ImageTexture>( terrainTex, System.StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in wadOwnTex )
			localTex[kv.Key] = kv.Value;

		var itemNode = BuildSubdirectoryItemNode( wadName, objectInfo, visibilityPredicate );
		parent.AddChild( itemNode );

		ApplySpecialRotations( wadName, itemNode );
		ApplySamPosition( objectInfo, itemNode, label, wadName );

		var rsePath = ResolveCaseInsensitiveCompanionPath( $"{vfsBase}/{wadName}", $"{wadName}.RSE" );
		bool hasRse = _fs.FileExists( rsePath );
		var hmpPath = ResolveCaseInsensitiveCompanionPath( $"{vfsBase}/{wadName}", $"{wadName}.hmp" );
		bool hasHmp = _fs.FileExists( hmpPath );
		// Fixed level features are expected to visibly animate by default in the park,
		// so they follow the direct compact-animation loop path even if authoring ships
		// with HMP/RSE companions. Interactive obstacle/shop states still use controllers.
		bool autoPlayFeatureCompactAnimations = label == "feature";
		bool controllerDriven = useRseControl && !autoPlayFeatureCompactAnimations && ( hasRse || hasHmp );
		bool autoStartTextureAnimations = label == "feature" || hasRse || hasHmp;
		int animationsBefore = _compactTerrainAnimations.Count;
		var supplementalMeshes = objectInfo?.SupplementalMeshes.Length > 0 ? objectInfo.SupplementalMeshes : null;
		LoadWadMeshes(
			wadVfsPath,
			localTex,
			itemNode,
			$"{label}/{wadName}",
			rseControlled: controllerDriven,
			texAnimEnabled: autoStartTextureAnimations,
			wadTexNames: wadTexNames,
			supplementalMeshNames: supplementalMeshes );

		// Attach object interactor after meshes are spawned so it can cache them on _Ready().
		var interactor = new ObjectInteractor();
		itemNode.AddChild( interactor );

		if ( controllerDriven && _compactTerrainAnimations.Count > animationsBefore )
			AttachAnimationControllers( vfsBase, wadName, itemNode, animationsBefore );

		var sgnPath = ResolveCaseInsensitiveCompanionPath( $"{vfsBase}/{wadName}", $"{wadName}.sgn" );
		var sgn = TryLoadSgnFile( sgnPath, wadName );
		if ( sgn != null )
			ApplySignsToChildren( itemNode, wadName, sgn );
	}

	private static Node3D BuildSubdirectoryItemNode(
		string wadName,
		TpiObjectInfo? objectInfo,
		System.Func<TpiObjectInfo?, bool>? visibilityPredicate )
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
		if ( wadName.Equals( "water", System.StringComparison.OrdinalIgnoreCase ) )
			itemNode.RotationDegrees = new Vector3( 90, 0, 90 );
		else if ( wadName.Equals( "swamp", System.StringComparison.OrdinalIgnoreCase ) )
			itemNode.RotationDegrees = new Vector3( 90, 0, 0 );
	}

	private void AttachAnimationControllers( string vfsBase, string wadName, Node3D itemNode, int animationsBefore )
	{
		var companionDir = $"{vfsBase}/{wadName}";
		var rsePath = ResolveCaseInsensitiveCompanionPath( companionDir, $"{wadName}.RSE" );
		OpenTPW.RseFile? rse = TryLoadRseFile( rsePath, wadName );

		var hmpPath = ResolveCaseInsensitiveCompanionPath( companionDir, $"{wadName}.hmp" );
		OpenTPW.HmpFile? hmp = TryLoadHmpFile( hmpPath, wadName );

		LogAnimationControllerSetup( wadName, rse, hmp, _compactTerrainAnimations.Count - animationsBefore );

		if ( hmp != null && hmp.IdleStepCount > 0 )
		{
			AttachHmpAnimator( wadName, itemNode, animationsBefore, hmp, rse );
			return;
		}

		var controller = new ObstacleController { LevelLoader = this };
		itemNode.AddChild( controller );
		GD.Print( $"[LevelLoader] ObstacleController (no HMP) attached to '{wadName}'" );
	}

	private OpenTPW.RseFile? TryLoadRseFile( string rsePath, string wadName )
	{
		if ( string.IsNullOrEmpty( rsePath ) || !_fs.FileExists( rsePath ) )
			return null;

		try
		{
			return new OpenTPW.RseFile( new System.IO.MemoryStream( _fs.ReadAllBytes( rsePath ) ) );
		}
		catch ( System.Exception ex )
		{
			GD.Print( $"[LevelLoader] RSE parse error for {wadName}: {ex.Message}" );
			return null;
		}
	}

	private OpenTPW.HmpFile? TryLoadHmpFile( string hmpPath, string wadName )
	{
		if ( string.IsNullOrEmpty( hmpPath ) || !_fs.FileExists( hmpPath ) )
			return null;

		try
		{
			return new OpenTPW.HmpFile( new System.IO.MemoryStream( _fs.ReadAllBytes( hmpPath ) ) );
		}
		catch ( System.Exception ex )
		{
			GD.Print( $"[LevelLoader] HMP parse error for {wadName}: {ex.Message}" );
			return null;
		}
	}

	private static void LogAnimationControllerSetup( string wadName, OpenTPW.RseFile? rse, OpenTPW.HmpFile? hmp, int animationCount )
	{
		string variableNames = rse != null ? string.Join( ", ", rse.VariableNames ) : "?";
		string hmpInfo = hmp != null
			? $"parts={hmp.NumMovingParts} idle={hmp.IdleStepCount} trans={hmp.TransitionStepCount} held={hmp.HeldStepCount}"
			: "none";
		GD.Print( $"[LevelLoader] anim-control '{wadName}': vars=[{variableNames}]  hmp=[{hmpInfo}]  anims={animationCount}" );
	}

	private void AttachHmpAnimator(
		string wadName,
		Node3D itemNode,
		int animationsBefore,
		OpenTPW.HmpFile hmp,
		OpenTPW.RseFile? rse )
	{
		var newAnimations = _compactTerrainAnimations.GetRange( animationsBefore, _compactTerrainAnimations.Count - animationsBefore );
		var bindings = new List<(Node MetadataNode, int PartIndex)>();
		for ( int i = 0; i < newAnimations.Count; i++ )
			bindings.Add( (newAnimations[i].MetadataNode, i) );

		if ( hmp.NumMovingParts != bindings.Count )
		{
			GD.Print( $"[LevelLoader] HMP binding mismatch for '{wadName}': expected {hmp.NumMovingParts} moving part(s), bound {bindings.Count}" );
		}
		else
		{
			GD.Print( $"[LevelLoader] HMP binding coverage for '{wadName}': bound all {bindings.Count} moving part(s)" );
		}

		var hmpAnim = new HmpAnimator
		{
			Name = $"{wadName}_hmp",
			LevelLoader = this,
			HmpData = hmp,
			StepRateMs = AnimationTickMs,
			AnimationsEnabled = EnableAnimations,
		};
		foreach ( var binding in bindings )
			hmpAnim.PartBindings.Add( binding );

		itemNode.AddChild( hmpAnim );
		GD.Print( $"[LevelLoader] HmpAnimator '{wadName}': {bindings.Count} binding(s)  idle={hmp.IdleStepCount} trans={hmp.TransitionStepCount} held={hmp.HeldStepCount}" );

		if ( rse == null )
			return;

		var vm = new GodotRideVM
		{
			Name = $"{wadName}_rse",
			RseData = rse,
			HmpAnim = hmpAnim,
		};
		itemNode.AddChild( vm );
		GD.Print( $"[LevelLoader] GodotRideVM '{wadName}': {rse.VariableCount} vars  script='{(rse.Strings.Length > 0 ? rse.Strings[0] : "?")}'" );
	}
	private void ApplySamPosition( TpiObjectInfo? obj, Node3D node, string label, string wadName )
	{
		if ( obj == null )
			return;

		bool hasOverride = obj.EngineMapOffsetX != 0 || obj.EngineMapOffsetY != 0;
		int tileX = hasOverride ? obj.EngineMapOffsetX : obj.MapOffsetX;
		int tileY = hasOverride ? obj.EngineMapOffsetY : obj.MapOffsetY;
		if ( tileX == 0 && tileY == 0 )
			return;

		const float TS = TileGrid.TileWorldSize;
		float worldX = tileX * TS;
		float worldZ = -(tileY * TS);
		node.Position = new Vector3( worldX, 0, worldZ );
		GD.Print( $"[LevelLoader] {label}/{wadName}: tile ({tileX},{tileY}) → world ({worldX:F0},{worldZ:F0})"
			+ ( hasOverride ? " [override]" : " [mapoffset]" ) );
	}

	private string ResolveCaseInsensitiveCompanionPath( string vfsDirectory, string fileName )
	{
		var directPath = $"{vfsDirectory}/{fileName}";
		if ( _fs.FileExists( directPath ) )
			return directPath;

		var absDirectory = _fs.GetAbsolutePath( vfsDirectory );
		if ( !System.IO.Directory.Exists( absDirectory ) )
			return directPath;

		var match = System.IO.Directory
			.EnumerateFiles( absDirectory )
			.FirstOrDefault( path =>
				string.Equals( System.IO.Path.GetFileName( path ), fileName, StringComparison.OrdinalIgnoreCase ) );
		if ( match == null )
			return directPath;

		return _fs.GetRelativePath( match ).TrimStart( '/' );
	}
}
