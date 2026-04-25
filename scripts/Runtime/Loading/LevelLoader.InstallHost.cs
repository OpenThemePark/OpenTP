using Godot;
using OpenTP.Files;
using System.Collections.Generic;

public partial class LevelLoader
{
	OpenTP.BaseFileSystem ILevelLoadInstallerHost.FileSystem => _fs;
	ILevelAnimationService ILevelLoadInstallerHost.AnimationService => AnimationService;
	float ILevelLoadInstallerHost.AnimationTickMs => AnimationTickMs;
	float ILevelLoadInstallerHost.AnimationSpeedMultiplier => AnimationSpeedMultiplier;
	bool ILevelLoadInstallerHost.AnimationsEnabled => EnableAnimations;
	int ILevelLoadInstallerHost.CompactAnimationCount => _compactTerrainAnimations.Count;

	Dictionary<string, ImageTexture> ILevelLoadInstallerHost.LoadAllTexturesFromWad( string wadBase )
		=> LoadAllTexturesFromWad( wadBase );

	void ILevelLoadInstallerHost.LoadWadMeshes(
		string wadVfsBase,
		Dictionary<string, ImageTexture> texCache,
		Node3D parent,
		string label,
		bool baseOnly,
		bool rseControlled,
		bool autoPlayCompactAnimations,
		bool firstOnly,
		bool texAnimEnabled,
		HashSet<string>? wadTexNames,
		string[]? supplementalMeshNames,
		bool skipRideTemplateMeshes,
		string? runtimeWadStem,
		bool catalogMode,
		string[]? explicitMeshList )
	{
		LoadWadMeshes(
			wadVfsBase,
			texCache,
			parent,
			label,
			baseOnly,
			rseControlled,
			autoPlayCompactAnimations,
			firstOnly,
			texAnimEnabled,
			wadTexNames,
			supplementalMeshNames,
			skipRideTemplateMeshes,
			runtimeWadStem,
			catalogMode,
			explicitMeshList,
			_terrainModels );
	}

	string ILevelLoadInstallerHost.ResolveCaseInsensitiveCompanionPath( string vfsDirectory, string fileName )
		=> ResolveCaseInsensitiveCompanionPath( vfsDirectory, fileName );

	SgnFile? ILevelLoadInstallerHost.TryLoadSgnFile( string sgnVfsPath, string wadName )
		=> TryLoadSgnFile( sgnVfsPath, wadName );

	void ILevelLoadInstallerHost.ApplySignsToChildren( Node3D root, string objectName, SgnFile sgn, string? displayName )
		=> ApplySignsToChildren( root, objectName, sgn, displayName );

	OpenTP.RseFile? ILevelLoadInstallerHost.TryLoadRseFile( string rsePath, string wadName )
		=> TryLoadRseFile( rsePath, wadName );

	OpenTP.HmpFile? ILevelLoadInstallerHost.TryLoadHmpFile( string hmpPath, string wadName )
		=> TryLoadHmpFile( hmpPath, wadName );

	IReadOnlyList<Node> ILevelLoadInstallerHost.GetCompactAnimationMetadataNodes( int startIndex, int count )
	{
		var nodes = new List<Node>();
		if ( count <= 0 || startIndex < 0 || startIndex >= _compactTerrainAnimations.Count )
			return nodes;

		int endExclusive = System.Math.Min( _compactTerrainAnimations.Count, startIndex + count );
		for ( int i = startIndex; i < endExclusive; i++ )
			nodes.Add( _compactTerrainAnimations[i].MetadataNode );
		return nodes;
	}

	bool ILevelLoadInstallerHost.TryGetTerrainHeightAtWorldXZ( float worldX, float worldZ, out float worldY )
		=> TryGetTerrainHeightAtWorldXZ( worldX, worldZ, out worldY );
}
