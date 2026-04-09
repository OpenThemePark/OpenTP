using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Media.Imaging;
using OpenTPW;

namespace OpenTWI.FileTools;

public partial class MainWindow
{
	private static readonly string[] TextureDirectoryNames = { "textures", "stexture" };
	private static readonly string[] TextureFileExtensions = { ".fsh", ".wct", ".tga", ".png", ".jpg", ".jpeg", ".bmp" };
	private readonly Dictionary<string, Dictionary<string, MeshPreviewTextureLookup>> _sharedMeshPreviewTextureCaches = new( StringComparer.OrdinalIgnoreCase );

	private enum MeshPreviewTextureSource
	{
		Local,
		Shared,
	}

	private sealed class MeshPreviewTextureEntry
	{
		public string Key { get; init; } = string.Empty;
		public Func<byte[]> ReadData { get; init; } = static () => Array.Empty<byte>();
		public string SourceInfo { get; init; } = string.Empty;
		public string DisplaySource { get; init; } = string.Empty;
		public MeshPreviewTextureSource Source { get; init; }
		public string Extension { get; init; } = string.Empty;
		public string? DiskPath { get; init; }
		public string? WadDiskPath { get; init; }
		public string? InternalPath { get; init; }
	}

	private sealed class MeshPreviewTextureLookup
	{
		public Bitmap? Bitmap { get; init; }
		public string SourceInfo { get; init; } = string.Empty;
		public string DisplaySource { get; init; } = string.Empty;
		public MeshPreviewTextureSource Source { get; init; }
		public string? DiskPath { get; init; }
		public string? WadDiskPath { get; init; }
		public string? InternalPath { get; init; }
	}

	private Dictionary<string, MeshPreviewTextureLookup> BuildMeshPreviewTextureCache(
		IEnumerable<ModelFile> models,
		TreeNodeVM node,
		WadArchive? openWad )
	{
		var needed = models
			.SelectMany( model => model.Meshes )
			.SelectMany( mesh => mesh.Materials ?? Array.Empty<ModelFile.MaterialData>() )
			.Select( material => NormalizeTextureLookupKey( material.Name ) )
			.Where( name => !string.IsNullOrWhiteSpace( name ) )
			.Distinct( StringComparer.OrdinalIgnoreCase )
			.ToHashSet( StringComparer.OrdinalIgnoreCase );

		var cache = new Dictionary<string, MeshPreviewTextureLookup>( StringComparer.OrdinalIgnoreCase );
		if ( needed.Count == 0 )
			return cache;

		var unresolved = new HashSet<string>( needed, StringComparer.OrdinalIgnoreCase );
		foreach ( var entry in EnumerateLocalPreviewTextures( node, openWad, unresolved ) )
		{
			if ( TryAddTextureLookup( cache, entry, out var resolvedKey ) )
			{
				unresolved.Remove( resolvedKey );
				if ( unresolved.Count == 0 )
					return cache;
			}
		}

		foreach ( var pair in GetOrBuildSharedMeshPreviewTextureCache( node, unresolved ) )
		{
			if ( unresolved.Contains( pair.Key ) && !cache.ContainsKey( pair.Key ) )
			{
				cache[pair.Key] = pair.Value;
				unresolved.Remove( pair.Key );
				if ( unresolved.Count == 0 )
					break;
			}
		}

		return cache;
	}

	private IReadOnlyDictionary<string, MeshPreviewTextureLookup> GetOrBuildSharedMeshPreviewTextureCache(
		TreeNodeVM node,
		IReadOnlySet<string> needed )
	{
		var cacheKey = BuildSharedTextureCacheKey( node );
		if ( string.IsNullOrEmpty( cacheKey ) )
			return new Dictionary<string, MeshPreviewTextureLookup>( StringComparer.OrdinalIgnoreCase );

		if ( !_sharedMeshPreviewTextureCaches.TryGetValue( cacheKey, out var cached ) )
		{
			cached = new Dictionary<string, MeshPreviewTextureLookup>( StringComparer.OrdinalIgnoreCase );
			_sharedMeshPreviewTextureCaches[cacheKey] = cached;
		}

		if ( needed.Count == 0 )
			return cached;

		var missing = needed
			.Where( key => !cached.ContainsKey( key ) )
			.ToHashSet( StringComparer.OrdinalIgnoreCase );
		if ( missing.Count == 0 )
			return cached;

		foreach ( var entry in EnumerateSharedPreviewTextures( node, missing ) )
		{
			if ( TryAddTextureLookup( cached, entry, out var resolvedKey ) )
			{
				missing.Remove( resolvedKey );
				if ( missing.Count == 0 )
					break;
			}
		}

		return cached;
	}

	private bool TryAddTextureLookup(
		Dictionary<string, MeshPreviewTextureLookup> cache,
		MeshPreviewTextureEntry entry,
		out string normalizedKey )
	{
		normalizedKey = NormalizeTextureLookupKey( entry.Key );
		if ( string.IsNullOrWhiteSpace( normalizedKey ) || cache.ContainsKey( normalizedKey ) )
			return false;

		try
		{
			cache[normalizedKey] = new MeshPreviewTextureLookup
			{
				Bitmap = LoadBitmapFromTextureFile( entry.ReadData(), entry.Extension ),
				SourceInfo = entry.SourceInfo,
				DisplaySource = entry.DisplaySource,
				Source = entry.Source,
				DiskPath = entry.DiskPath,
				WadDiskPath = entry.WadDiskPath,
				InternalPath = entry.InternalPath,
			};
			return true;
		}
		catch
		{
			return false;
		}
	}

	private IEnumerable<MeshPreviewTextureEntry> EnumerateLocalPreviewTextures(
		TreeNodeVM node,
		WadArchive? openWad,
		IReadOnlySet<string> needed )
	{
		if ( node.Kind == NodeKind.WadFile && openWad != null )
		{
			foreach ( var entry in EnumerateLocalPreviewTexturesFromWad( node, openWad, needed ) )
				yield return entry;
			yield break;
		}

		if ( string.IsNullOrEmpty( node.FullPath ) )
			yield break;

		foreach ( var entry in EnumerateLocalPreviewTexturesFromDirectory( Path.GetDirectoryName( node.FullPath )!, needed ) )
			yield return entry;
	}

	private IEnumerable<MeshPreviewTextureEntry> EnumerateLocalPreviewTexturesFromDirectory(
		string directory,
		IReadOnlySet<string> needed )
	{
		foreach ( var dir in EnumerateLocalTextureDirectories( directory ).Distinct( StringComparer.OrdinalIgnoreCase ) )
		{
			foreach ( var file in SafeEnumerateFiles( dir ) )
			{
				if ( !IsTextureFile( file ) )
					continue;
				var key = NormalizeTextureLookupKey( file );
				if ( !needed.Contains( key ) )
					continue;

				yield return new MeshPreviewTextureEntry
				{
					Key = key,
					ReadData = () => File.ReadAllBytes( file ),
					SourceInfo = file,
					DisplaySource = BuildDirectoryDisplayName( Path.GetDirectoryName( file ) ),
					Source = MeshPreviewTextureSource.Local,
					Extension = Path.GetExtension( file ),
					DiskPath = file,
				};
			}
		}
	}

	private IEnumerable<MeshPreviewTextureEntry> EnumerateLocalPreviewTexturesFromWad(
		TreeNodeVM node,
		WadArchive wad,
		IReadOnlySet<string> needed )
	{
		var internalDir = GetDirectoryPart( node.InternalPath );
		var candidateDirectories = new List<(ArchiveDirectory Directory, string? InternalPath)>();
		var current = string.IsNullOrEmpty( internalDir ) ? wad.Root : FileBrowserNodeLoader.FindWadDirectory( wad.Root, internalDir );
		if ( current != null )
			candidateDirectories.Add( (current, internalDir) );

		if ( current != null )
		{
			foreach ( var childName in TextureDirectoryNames )
			{
				var child = current.Children
					.OfType<ArchiveDirectory>()
					.FirstOrDefault( dir => string.Equals( dir.Name, childName, StringComparison.OrdinalIgnoreCase ) );
				if ( child != null )
					candidateDirectories.Add( (child, JoinInternalPath( internalDir, child.Name )) );
			}
		}

		foreach ( var rootChildName in TextureDirectoryNames )
		{
			var child = wad.Root.Children
				.OfType<ArchiveDirectory>()
				.FirstOrDefault( dir => string.Equals( dir.Name, rootChildName, StringComparison.OrdinalIgnoreCase ) );
			if ( child != null )
				candidateDirectories.Add( (child, child.Name) );
		}

		foreach ( var candidate in candidateDirectories.DistinctBy( pair => pair.InternalPath ?? string.Empty, StringComparer.OrdinalIgnoreCase ) )
		{
			foreach ( var file in EnumerateTextureFilesFromWadDirectory( candidate.Directory ) )
			{
				var key = NormalizeTextureLookupKey( file.Name );
				if ( !needed.Contains( key ) )
					continue;
				var internalPath = JoinInternalPath( candidate.InternalPath, file.Name );
				yield return new MeshPreviewTextureEntry
				{
					Key = key,
					ReadData = file.GetData,
					SourceInfo = $"{node.WadDiskPath}::{internalPath}",
					DisplaySource = BuildDirectoryDisplayName( candidate.InternalPath ),
					Source = MeshPreviewTextureSource.Local,
					Extension = Path.GetExtension( file.Name ?? string.Empty ),
					WadDiskPath = node.WadDiskPath,
					InternalPath = internalPath,
				};
			}
		}
	}

	private IEnumerable<MeshPreviewTextureEntry> EnumerateSharedPreviewTextures(
		TreeNodeVM node,
		IReadOnlySet<string> needed )
	{
		var startDirectory = node.Kind == NodeKind.WadFile
			? Path.GetDirectoryName( node.WadDiskPath! )
			: Path.GetDirectoryName( node.FullPath! );
		if ( string.IsNullOrEmpty( startDirectory ) )
			yield break;

		foreach ( var sharetexPath in EnumerateSharetexCandidates( startDirectory ) )
		{
			if ( Directory.Exists( sharetexPath ) )
			{
				foreach ( var entry in EnumerateSharedPreviewTexturesFromDirectory( sharetexPath, needed ) )
					yield return entry;
			}
			else if ( File.Exists( sharetexPath ) )
			{
				using var wad = new WadArchive( sharetexPath );
				foreach ( var entry in EnumerateSharedPreviewTexturesFromWad( sharetexPath, wad, needed ) )
					yield return entry;
			}
		}
	}

	private IEnumerable<MeshPreviewTextureEntry> EnumerateSharedPreviewTexturesFromDirectory(
		string sharetexDirectory,
		IReadOnlySet<string> needed )
	{
		foreach ( var dir in EnumerateSharedTextureDirectories( sharetexDirectory ) )
		{
			foreach ( var file in SafeEnumerateFiles( dir ) )
			{
				if ( !IsTextureFile( file ) )
					continue;
				var key = NormalizeTextureLookupKey( file );
				if ( !needed.Contains( key ) )
					continue;

				yield return new MeshPreviewTextureEntry
				{
					Key = key,
					ReadData = () => File.ReadAllBytes( file ),
					SourceInfo = file,
					DisplaySource = BuildDirectoryDisplayName( Path.GetDirectoryName( file ) ),
					Source = MeshPreviewTextureSource.Shared,
					Extension = Path.GetExtension( file ),
					DiskPath = file,
				};
			}
		}
	}

	private IEnumerable<MeshPreviewTextureEntry> EnumerateSharedPreviewTexturesFromWad(
		string wadPath,
		WadArchive wad,
		IReadOnlySet<string> needed )
	{
		var candidateDirectories = new List<(ArchiveDirectory Directory, string? InternalPath)> { (wad.Root, null) };
		foreach ( var childName in TextureDirectoryNames )
		{
			var child = wad.Root.Children
				.OfType<ArchiveDirectory>()
				.FirstOrDefault( dir => string.Equals( dir.Name, childName, StringComparison.OrdinalIgnoreCase ) );
			if ( child != null )
				candidateDirectories.Add( (child, child.Name) );
		}

		foreach ( var candidate in candidateDirectories.DistinctBy( pair => pair.InternalPath ?? string.Empty, StringComparer.OrdinalIgnoreCase ) )
		{
			foreach ( var file in EnumerateTextureFilesFromWadDirectory( candidate.Directory ) )
			{
				var key = NormalizeTextureLookupKey( file.Name );
				if ( !needed.Contains( key ) )
					continue;
				var internalPath = JoinInternalPath( candidate.InternalPath, file.Name );
				yield return new MeshPreviewTextureEntry
				{
					Key = key,
					ReadData = file.GetData,
					SourceInfo = $"{wadPath}::{internalPath}",
					DisplaySource = BuildDirectoryDisplayName( candidate.InternalPath ),
					Source = MeshPreviewTextureSource.Shared,
					Extension = Path.GetExtension( file.Name ?? string.Empty ),
					WadDiskPath = wadPath,
					InternalPath = internalPath,
				};
			}
		}
	}

	private IEnumerable<string> EnumerateLocalTextureDirectories( string directory )
	{
		yield return directory;

		foreach ( var childName in TextureDirectoryNames )
		{
			var child = SafeEnumerateDirectories( directory )
				.FirstOrDefault( dir => string.Equals( Path.GetFileName( dir ), childName, StringComparison.OrdinalIgnoreCase ) );
			if ( child != null )
				yield return child;
		}

		var parent = Path.GetDirectoryName( directory );
		if ( string.IsNullOrEmpty( parent ) )
			yield break;

		foreach ( var childName in TextureDirectoryNames )
		{
			var candidate = SafeEnumerateDirectories( parent )
				.FirstOrDefault( dir => string.Equals( Path.GetFileName( dir ), childName, StringComparison.OrdinalIgnoreCase ) );
			if ( candidate != null )
				yield return candidate;
		}
	}

	private IEnumerable<string> EnumerateSharedTextureDirectories( string sharetexDirectory )
	{
		yield return sharetexDirectory;

		foreach ( var childName in TextureDirectoryNames )
		{
			var child = SafeEnumerateDirectories( sharetexDirectory )
				.FirstOrDefault( dir => string.Equals( Path.GetFileName( dir ), childName, StringComparison.OrdinalIgnoreCase ) );
			if ( child != null )
				yield return child;
		}
	}

	private IEnumerable<string> EnumerateSharetexCandidates( string startDirectory )
	{
		var current = new DirectoryInfo( startDirectory );
		while ( current != null )
		{
			foreach ( var entry in current.EnumerateFileSystemInfos() )
			{
				if ( string.Equals( entry.Name, "sharetex.wad", StringComparison.OrdinalIgnoreCase ) )
					yield return entry.FullName;
			}
			current = current.Parent;
		}
	}

	private string BuildSharedTextureCacheKey( TreeNodeVM node )
	{
		var startDirectory = node.Kind == NodeKind.WadFile
			? Path.GetDirectoryName( node.WadDiskPath! )
			: Path.GetDirectoryName( node.FullPath! );
		if ( string.IsNullOrEmpty( startDirectory ) )
			return string.Empty;

		return string.Join( "|", EnumerateSharetexCandidates( startDirectory ) );
	}

	private static string NormalizeTextureLookupKey( string? name )
	{
		if ( string.IsNullOrWhiteSpace( name ) )
			return string.Empty;

		return Path.GetFileNameWithoutExtension( name.Trim() );
	}

	private IEnumerable<ArchiveFile> EnumerateTextureFilesFromWadDirectory( ArchiveDirectory directory )
	{
		foreach ( var child in directory.Children )
		{
			if ( child is ArchiveFile file && IsTextureFile( file.Name ) )
				yield return file;
		}
	}

	private string? GetDirectoryPart( string? internalPath )
	{
		if ( string.IsNullOrWhiteSpace( internalPath ) )
			return null;
		int slash = internalPath.LastIndexOf( '/' );
		return slash >= 0 ? internalPath[..slash] : null;
	}

	private string BuildDirectoryDisplayName( string? directoryPath )
	{
		if ( string.IsNullOrWhiteSpace( directoryPath ) )
			return "(root)";

		var normalized = directoryPath
			.Replace( '\\', '/' )
			.TrimEnd( '/' );
		var lastSlash = normalized.LastIndexOf( '/' );
		return lastSlash >= 0 ? normalized[(lastSlash + 1)..] : normalized;
	}

	private string JoinInternalPath( string? directory, string? name )
	{
		if ( string.IsNullOrWhiteSpace( directory ) )
			return name ?? string.Empty;
		if ( string.IsNullOrWhiteSpace( name ) )
			return directory;
		return $"{directory}/{name}";
	}

	private IEnumerable<string> SafeEnumerateFiles( string directory )
	{
		try
		{
			return Directory.EnumerateFiles( directory );
		}
		catch
		{
			return Array.Empty<string>();
		}
	}

	private IEnumerable<string> SafeEnumerateDirectories( string directory )
	{
		try
		{
			return Directory.EnumerateDirectories( directory );
		}
		catch
		{
			return Array.Empty<string>();
		}
	}

}
