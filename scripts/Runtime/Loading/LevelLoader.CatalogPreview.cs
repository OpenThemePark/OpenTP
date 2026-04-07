using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	public Node3D BuildCatalogPreviewNode( string subDir, string wadName )
	{
		var root = new Node3D { Name = $"{wadName}_preview" };
		if ( _fs == null || string.IsNullOrWhiteSpace( CurrentLevel ) )
			return root;

		var terrainBase = $"levels/{CurrentLevel}/terrain.wad";
		var texCache = BuildTerrainTextureCache( CurrentLevel, terrainBase );
		var wadVfsPath = $"{ResolveCategoryDir( subDir )}/{wadName}.wad";

		var wadOwnTex = LoadAllTexturesFromWad( wadVfsPath );
		var wadTexNames = new System.Collections.Generic.HashSet<string>( wadOwnTex.Keys, System.StringComparer.OrdinalIgnoreCase );
		var localTex = new Dictionary<string, ImageTexture>( texCache, System.StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in wadOwnTex )
			localTex[kv.Key] = kv.Value;
		var samPath = ResolveCaseInsensitiveCompanionPath( $"{ResolveCategoryDir( subDir )}/{wadName}", $"{wadName}.sam" );
		var objectInfo = _fs.FileExists( samPath ) ? SamLoader.LoadObject( samPath, subDir ) : null;

		var previewMeshList = string.Equals( subDir, "rides", System.StringComparison.OrdinalIgnoreCase )
			? TryGetRidePreviewMeshList( wadVfsPath, wadName )
			: null;

		// Load all meshes (not just first) for animation data; enable texture animations always
		LoadWadMeshes( wadVfsPath, localTex, root, $"catalog/{wadName}", 
			firstOnly: false,
			texAnimEnabled: true,
			wadTexNames: wadTexNames,
			supplementalMeshNames: objectInfo?.SupplementalMeshes,
			catalogMode: true,
			explicitMeshList: previewMeshList );
		return root;
	}

	private string[]? TryGetRidePreviewMeshList( string wadVfsPath, string wadName )
	{
		var qickloadPath = $"{wadVfsPath}/qickload.txt";
		if ( !_fs.FileExists( qickloadPath ) )
			return null;

		var meshList = _fs.ReadAllText( qickloadPath )
			.Split( '\n', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries )
			.Where( entry => entry.EndsWith( ".MD2", System.StringComparison.OrdinalIgnoreCase ) )
			.Where( entry => !entry.EndsWith( "newenv.MD2", System.StringComparison.OrdinalIgnoreCase ) )
			.ToArray();

		if ( meshList.Length == 0 )
			return null;

		var stems = new HashSet<string>(
			meshList.Select( file => System.IO.Path.GetFileNameWithoutExtension( file ) ),
			System.StringComparer.OrdinalIgnoreCase );
		var normalizedStems = new HashSet<string>(
			stems.Select( NormalizePreviewPairStem ),
			System.StringComparer.OrdinalIgnoreCase );

		var previewMeshList = meshList
			.Where( file => IsRidePreviewMesh( System.IO.Path.GetFileNameWithoutExtension( file ), stems, normalizedStems ) )
			.ToArray();

		if ( previewMeshList.Length == 0 )
			return null;

		GD.Print( $"[LevelLoader] catalog/{wadName}: using paired p-prefix preview family ({previewMeshList.Length} mesh(es))" );
		return previewMeshList;
	}

	private static bool IsRidePreviewMesh( string stem, HashSet<string> allStems, HashSet<string> normalizedStems )
	{
		if ( string.IsNullOrWhiteSpace( stem ) || stem.Length < 2 )
			return false;
		if ( stem[0] != 'p' && stem[0] != 'P' )
			return false;

		var unprefixedStem = stem.Substring( 1 );
		return allStems.Contains( unprefixedStem ) ||
			   normalizedStems.Contains( NormalizePreviewPairStem( unprefixedStem ) );
	}

	private static string NormalizePreviewPairStem( string stem )
	{
		if ( string.IsNullOrWhiteSpace( stem ) )
			return string.Empty;

		var normalized = stem.ToLowerInvariant();
		for ( int suffixLength = 1; suffixLength < normalized.Length; suffixLength++ )
		{
			if ( normalized[normalized.Length - suffixLength] != 'm' )
				continue;

			bool digitsOnly = true;
			for ( int i = normalized.Length - suffixLength + 1; i < normalized.Length; i++ )
			{
				if ( !char.IsDigit( normalized[i] ) )
				{
					digitsOnly = false;
					break;
				}
			}

			if ( !digitsOnly )
				continue;

			int markerIndex = normalized.Length - suffixLength;
			if ( markerIndex > 0 && (normalized[markerIndex - 1] == '-' || normalized[markerIndex - 1] == '_') )
				return normalized.Remove( markerIndex - 1, 1 );
			break;
		}

		return normalized;
	}

	public string ResolveCategoryDir( string subDir )
	{
		return $"levels/{CurrentLevel}/{subDir}";
	}
}
