using Godot;
using OpenTP.Files;
using System;
using System.Collections.Generic;

internal interface ILevelLoadInstallerHost
{
	OpenTP.BaseFileSystem FileSystem { get; }
	ILevelAnimationService AnimationService { get; }
	float AnimationTickMs { get; }
	float AnimationSpeedMultiplier { get; }
	bool AnimationsEnabled { get; }
	int CompactAnimationCount { get; }

	Dictionary<string, ImageTexture> LoadAllTexturesFromWad( string wadBase );
	void LoadWadMeshes(
		string wadVfsBase,
		Dictionary<string, ImageTexture> texCache,
		Node3D parent,
		string label,
		bool baseOnly = false,
		bool rseControlled = false,
		bool autoPlayCompactAnimations = false,
		bool firstOnly = false,
		bool texAnimEnabled = false,
		HashSet<string>? wadTexNames = null,
		string[]? supplementalMeshNames = null,
		bool skipRideTemplateMeshes = false,
		string? runtimeWadStem = null,
		bool catalogMode = false,
		string[]? explicitMeshList = null );
	string ResolveCaseInsensitiveCompanionPath( string vfsDirectory, string fileName );
	SgnFile? TryLoadSgnFile( string sgnVfsPath, string wadName );
	void ApplySignsToChildren( Node3D root, string objectName, SgnFile sgn, string? displayName = null );
	OpenTP.RseFile? TryLoadRseFile( string rsePath, string wadName );
	OpenTP.HmpFile? TryLoadHmpFile( string hmpPath, string wadName );
	IReadOnlyList<Node> GetCompactAnimationMetadataNodes( int startIndex, int count );
	bool StartRseCompactAnimation( Node metadataNode );
	bool LoopRseCompactAnimation( Node metadataNode );
	bool IsRseCompactAnimationPlaying( Node metadataNode );
	void FinishRseCompactAnimationLoop( Node metadataNode );
	bool TryGetTerrainHeightAtWorldXZ( float worldX, float worldZ, out float worldY );
	Vector3 EngineOffsetsToLocalOrigin( int engineX, int engineY );
}

internal sealed record LevelCategoryInstallRequest(
	string VfsBase,
	Dictionary<string, ImageTexture> TerrainTextures,
	Node3D Parent,
	string Label,
	bool SpecialOnly = false,
	int WhichUiTypeFilter = -1,
	Func<TpiObjectInfo?, bool>? VisibilityPredicate = null );

internal sealed record LevelWadInstallRequest(
	string WadAbsolutePath,
	string VfsBase,
	Dictionary<string, ImageTexture> TerrainTextures,
	Node3D Parent,
	string Label,
	bool SpecialOnly,
	int WhichUiTypeFilter,
	Func<TpiObjectInfo?, bool>? VisibilityPredicate );

internal sealed record InstalledLevelWad(
	Node3D RootNode,
	string WadName,
	string Label,
	TpiObjectInfo? ObjectInfo,
	string VfsBase,
	string WadVfsPath,
	bool HasRse,
	bool HasHmp,
	int AnimationsBefore,
	int AnimationsAfter,
	bool ControllerDriven );
