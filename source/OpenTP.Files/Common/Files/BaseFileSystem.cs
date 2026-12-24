using System.Text;

namespace OpenTP;

public class BaseFileSystem
{
	private string basePath;
	private List<string> searchRoots;
	private List<string> modRoots;
	private readonly Dictionary<string, Type> archiveHandlers = new( StringComparer.OrdinalIgnoreCase );
	private readonly Dictionary<string, IArchive> archiveCache = new();

	/// <param name="disabledMods">Folder names under mods/ to leave unmounted.</param>
	public BaseFileSystem( string relativePath, IReadOnlySet<string>? disabledMods = null )
	{
		if ( !Directory.Exists( relativePath ) )
			Directory.CreateDirectory( relativePath );

		basePath = Path.GetFullPath( relativePath, Directory.GetCurrentDirectory() );
		searchRoots = DiscoverSearchRoots( basePath, disabledMods );
		modRoots = searchRoots.Where( root => root != basePath ).ToList();
	}

	/// <summary>Mods over one or more data folders, the first one having priority.</summary>
	public BaseFileSystem( IReadOnlyList<string> dataRoots, IReadOnlyList<string> mods )
	{
		basePath = "";
		searchRoots = modRoots = new();
		SetRoots( dataRoots, mods );
	}

	/// <summary>Changes the mounted folders in place: whoever holds this file system follows.</summary>
	public void SetRoots( IReadOnlyList<string> dataRoots, IReadOnlyList<string> mods )
	{
		basePath = Path.GetFullPath( dataRoots[0] );
		modRoots = mods.Select( path => Path.GetFullPath( path ) ).ToList();
		searchRoots = modRoots.Concat( dataRoots.Select( path => Path.GetFullPath( path ) ) ).ToList();
	}

	public IReadOnlyList<string> ModRoots => modRoots;

	/// <summary>Paths starting with a key are read from that data folder before the others.</summary>
	public Dictionary<string, string> Pinned { get; } = new( StringComparer.OrdinalIgnoreCase );

	public IReadOnlyList<string> MountedRoots => searchRoots;

	public void RegisterArchiveHandler<T>( string extension ) where T : IArchive
	{
		archiveHandlers[extension] = typeof( T );
	}

	public string ReadAllText( string relativePath )
	{
		using var stream = OpenRead( relativePath );
		using var reader = new StreamReader( stream, Encoding.ASCII );
		return reader.ReadToEnd();
	}

	public byte[] ReadAllBytes( string relativePath )
	{
		using var stream = OpenRead( relativePath );
		using var ms = new MemoryStream();
		stream.CopyTo( ms );
		return ms.ToArray();
	}

	public bool FileExists( string relativePath )
	{
		foreach ( var candidate in EnumerateCandidates( relativePath ) )
		{
			if ( !string.IsNullOrEmpty( candidate.ArchivePath ) )
			{
				var archive = GetArchive( candidate.ArchivePath );
				if ( archive != null )
				{
					try
					{
						if ( archive.GetFile( candidate.InternalPath ) != null )
							return true;
					}
					catch ( FileNotFoundException )
					{
					}
					catch ( DirectoryNotFoundException )
					{
					}
				}
				continue;
			}

			if ( File.Exists( candidate.AbsolutePath ) )
				return true;
		}

		return false;
	}

	public bool DirectoryExists( string relativePath )
	{
		foreach ( var candidate in EnumerateCandidates( relativePath ) )
		{
			if ( !string.IsNullOrEmpty( candidate.ArchivePath ) )
			{
				var archive = GetArchive( candidate.ArchivePath );
				if ( archive != null &&
					 ( archive.GetDirectories( candidate.InternalPath ).Length > 0 ||
					   archive.GetFiles( candidate.InternalPath ).Length > 0 ) )
					return true;
				continue;
			}

			if ( Directory.Exists( candidate.AbsolutePath ) )
				return true;
		}

		return false;
	}

	public Stream OpenWrite( string relativePath )
	{
		var absolutePath = GetAbsolutePath( relativePath );
		var (archivePath, _) = FindArchivePath( absolutePath );

		if ( !string.IsNullOrEmpty( archivePath ) )
		{
			throw new NotImplementedException( "Can't write to archives" );
		}

		string? directoryName = Path.GetDirectoryName( absolutePath );
		if ( !Directory.Exists( directoryName ) && directoryName != null )
			Directory.CreateDirectory( directoryName );

		return File.OpenWrite( absolutePath );
	}

	public Stream OpenRead( string relativePath )
	{
		foreach ( var candidate in EnumerateCandidates( relativePath ) )
		{
			if ( !string.IsNullOrEmpty( candidate.ArchivePath ) )
			{
				var archive = GetArchive( candidate.ArchivePath );
				if ( archive != null && Holds( archive, candidate.InternalPath ) )
					return archive.OpenFile( candidate.InternalPath );
				continue;
			}

			if ( File.Exists( candidate.AbsolutePath ) )
				return File.Open( candidate.AbsolutePath, FileMode.Open, FileAccess.Read, FileShare.Read );
		}

		var absolutePath = GetAbsolutePath( relativePath );
		var (archivePath, internalPath) = FindArchivePath( absolutePath );
		if ( !string.IsNullOrEmpty( archivePath ) )
		{
			var archive = GetArchive( archivePath );
			return archive?.OpenFile( internalPath ) ?? Stream.Null;
		}

		return File.Open( absolutePath, FileMode.Open, FileAccess.Read, FileShare.Read );
	}

	public long GetSize( string relativePath )
	{
		foreach ( var candidate in EnumerateCandidates( relativePath ) )
		{
			if ( !string.IsNullOrEmpty( candidate.ArchivePath ) )
			{
				var archive = GetArchive( candidate.ArchivePath );
				if ( archive != null && Holds( archive, candidate.InternalPath ) )
					return archive.GetFileSize( candidate.InternalPath );
				continue;
			}

			if ( File.Exists( candidate.AbsolutePath ) )
				return new FileInfo( candidate.AbsolutePath ).Length;
		}

		return new FileInfo( GetAbsolutePath( relativePath ) ).Length;
	}

	public DateTime GetModifiedTime( string relativePath )
	{
		foreach ( var candidate in EnumerateCandidates( relativePath ) )
		{
			if ( !string.IsNullOrEmpty( candidate.ArchivePath ) )
			{
				var archive = GetArchive( candidate.ArchivePath );
				if ( archive != null && Holds( archive, candidate.InternalPath ) )
					return archive.GetModifiedTime();
				continue;
			}

			if ( File.Exists( candidate.AbsolutePath ) )
				return new FileInfo( candidate.AbsolutePath ).LastWriteTime;
		}

		return new FileInfo( GetAbsolutePath( relativePath ) ).LastWriteTime;
	}

	public string[] GetFiles( string relativePath )
	{
		return GetFileSystemEntries( relativePath, false );
	}

	public string[] GetDirectories( string relativePath )
	{
		return GetFileSystemEntries( relativePath, true );
	}

	private string[] GetFileSystemEntries( string relativePath, bool directories )
	{
		var results = new List<string>();
		var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );

		// A folder belongs to one game: the first data folder holding it is listed, mods over it.
		// Merging both games mixes same-named assets, such as the two advisors' textures.
		bool listed = false;
		foreach ( var candidate in EnumerateCandidates( relativePath ) )
		{
			bool isMod = modRoots.Contains( candidate.Root );
			if ( listed && !isMod )
				continue;

			if ( !string.IsNullOrEmpty( candidate.ArchivePath ) )
			{
				var archive = GetArchive( candidate.ArchivePath );
				if ( archive == null )
					continue;

				string[] entries;
				try
				{
					var files = archive.GetFiles( candidate.InternalPath );
					var folders = archive.GetDirectories( candidate.InternalPath );
					listed |= !isMod && (files.Length > 0 || folders.Length > 0);
					entries = directories ? folders : files;
				}
				catch ( Exception ex ) when ( ex is FileNotFoundException or DirectoryNotFoundException )
				{
					continue;
				}

				foreach ( var entry in entries )
				{
					var combined = CombineRelativePath( relativePath, entry );
					if ( seen.Add( combined ) )
						results.Add( combined );
				}

				continue;
			}

			if ( !Directory.Exists( candidate.AbsolutePath ) )
				continue;
			listed |= !isMod;

			if ( directories )
			{
				foreach ( var directory in Directory.GetDirectories( candidate.AbsolutePath ) )
				{
					var combined = CombineRelativePath( relativePath, Path.GetFileName( directory ) );
					if ( seen.Add( combined ) )
						results.Add( combined );
				}

				foreach ( var archiveFile in Directory.GetFiles( candidate.AbsolutePath ) )
				{
					if ( !archiveHandlers.ContainsKey( Path.GetExtension( archiveFile ) ) )
						continue;

					var combined = CombineRelativePath( relativePath, Path.GetFileNameWithoutExtension( archiveFile ) );
					if ( seen.Add( combined ) )
						results.Add( combined );
				}
			}
			else
			{
				foreach ( var file in Directory.GetFiles( candidate.AbsolutePath ) )
				{
					if ( archiveHandlers.ContainsKey( Path.GetExtension( file ) ) )
						continue;

					var combined = CombineRelativePath( relativePath, Path.GetFileName( file ) );
					if ( seen.Add( combined ) )
						results.Add( combined );
				}
			}
		}

		return results.ToArray();
	}

	// An archive without the file throws: the next mounted folder may have it.
	private static bool Holds( IArchive archive, string internalPath )
	{
		try
		{
			return archive.GetFile( internalPath ) != null;
		}
		catch ( Exception ex ) when ( ex is FileNotFoundException or DirectoryNotFoundException )
		{
			return false;
		}
	}

	private IArchive? GetArchive( string archivePath )
	{
		if ( archiveCache.TryGetValue( archivePath, out var archive ) )
		{
			return archive;
		}

		var extension = Path.GetExtension( archivePath );
		if ( archiveHandlers.TryGetValue( extension, out var handlerType ) )
		{
			archive = (IArchive?)Activator.CreateInstance( handlerType, new[] { archivePath } );
			if ( archive != null )
				archiveCache[archivePath] = archive;
			return archive;
		}

		return null;
	}

	private (string ArchivePath, string InternalPath) FindArchivePath( string path )
	{
		var parts = path.Split( Path.DirectorySeparatorChar );
		// Preserve leading separator so absolute paths reconstruct correctly (e.g. /foo/bar)
		var currentPath = new StringBuilder( path.StartsWith( Path.DirectorySeparatorChar ) ? Path.DirectorySeparatorChar.ToString() : "" );

		foreach ( var part in parts )
		{
			if ( string.IsNullOrEmpty( part ) )
				continue;

			if ( currentPath.Length > 0 && currentPath[currentPath.Length - 1] != Path.DirectorySeparatorChar )
			{
				currentPath.Append( Path.DirectorySeparatorChar );
			}

			var named = GameFolders.Child( currentPath.Length > 0 ? currentPath.ToString() : ".", part );
			currentPath.Append( Path.GetFileName( named ) );

			// Check if currentPath is itself a registered archive (e.g. path already has ".wad" extension)
			{
				var currentStr = currentPath.ToString();
				var currentExt = Path.GetExtension( currentStr );
				if ( !string.IsNullOrEmpty( currentExt ) && archiveHandlers.ContainsKey( currentExt ) && File.Exists( currentStr ) )
				{
					var remainingPath = path.Substring( currentStr.Length );
					return (currentStr, remainingPath.TrimStart( Path.DirectorySeparatorChar ));
				}
			}

			foreach ( var handler in archiveHandlers )
			{
				var extension = handler.Key;
				var parent = Path.GetDirectoryName( currentPath.ToString() );
				var potentialArchivePath = string.IsNullOrEmpty( parent )
					? $"{currentPath}{extension}"
					: GameFolders.Child( parent, Path.GetFileName( currentPath.ToString() ) + extension );

				if ( archiveHandlers.ContainsKey( extension ) && File.Exists( potentialArchivePath ) )
				{
					var remainingPath = path.Substring( currentPath.Length );
					return (potentialArchivePath, remainingPath.TrimStart( Path.DirectorySeparatorChar ));
				}
			}

			if ( Directory.Exists( currentPath.ToString() ) )
			{
				continue;
			}
		}

		return (string.Empty, path);
	}

	public string GetAbsolutePath( string relativePath )
	{
		// Always a game's folder: callers enumerate it, and a mod's folder only holds what it
		// replaces. The mod's copy is still the one read, through the relative path.
		foreach ( var candidate in EnumerateCandidates( relativePath ) )
			if ( !modRoots.Contains( candidate.Root ) &&
				 (File.Exists( candidate.AbsolutePath ) || Directory.Exists( candidate.AbsolutePath )) )
				return candidate.AbsolutePath;

		return GameFolders.Resolve( basePath, relativePath );
	}

	public string GetRelativePath( string absolutePath )
	{
		foreach ( var root in searchRoots.OrderByDescending( path => path.Length ) )
		{
			var relative = Path.GetRelativePath( root, absolutePath );
			if ( relative.StartsWith( ".." ) )
				continue;

			return $"/{relative.Replace( "\\", "/" )}";
		}

		var path = Path.GetRelativePath( basePath, absolutePath ).Replace( "\\", "/" );
		return $"/{path}";
	}

	public bool IsArchive( string path )
	{
		var (archivePath, internalPath) = FindArchivePath( path );

		return !string.IsNullOrEmpty( archivePath );
	}

	public FileSystemWatcher CreateWatcher( string relativeDir, string filter )
	{
		var directoryName = GetAbsolutePath( relativeDir );
		var watcher = new FileSystemWatcher( directoryName, filter );

		watcher.NotifyFilter = NotifyFilters.Attributes
							 | NotifyFilters.CreationTime
							 | NotifyFilters.DirectoryName
							 | NotifyFilters.FileName
							 | NotifyFilters.LastAccess
							 | NotifyFilters.LastWrite
							 | NotifyFilters.Security
							 | NotifyFilters.Size;

		watcher.EnableRaisingEvents = true;

		return watcher;
	}

	private static List<string> DiscoverSearchRoots( string basePath, IReadOnlySet<string>? disabledMods )
	{
		var roots = new List<string>();
		var modsPath = Path.Combine( basePath, "mods" );
		if ( Directory.Exists( modsPath ) )
		{
			foreach ( var modDir in Directory.GetDirectories( modsPath )
						 .OrderByDescending( path => Path.GetFileName( path ), StringComparer.OrdinalIgnoreCase ) )
				if ( disabledMods?.Contains( Path.GetFileName( modDir ) ) != true )
					roots.Add( modDir );
		}

		roots.Add( basePath );
		return roots;
	}

	private IEnumerable<(string Root, string AbsolutePath, string ArchivePath, string InternalPath)> EnumerateCandidates( string relativePath )
	{
		var trimmed = relativePath.TrimStart( '/', '\\' );
		var pinned = Pinned.FirstOrDefault( p => trimmed.StartsWith( p.Key, StringComparison.OrdinalIgnoreCase ) ).Value;
		var ordered = pinned == null ? searchRoots
			: modRoots.Append( pinned ).Concat( searchRoots.Except( modRoots ).Where( root => root != pinned ) ).ToList();
		foreach ( var root in ordered )
		{
			var absolutePath = GameFolders.Resolve( root, trimmed );
			// A loose file wins over an archive named like its folder (ui/ beside ui.wad).
			// The archive named outright is of course still read as one.
			var (archivePath, internalPath) = File.Exists( absolutePath ) && !archiveHandlers.ContainsKey( Path.GetExtension( absolutePath ) )
				? (string.Empty, absolutePath) : FindArchivePath( absolutePath );
			yield return (root, absolutePath, archivePath, internalPath);
		}
	}

	private static string CombineRelativePath( string baseRelativePath, string entry )
	{
		if ( string.IsNullOrEmpty( baseRelativePath ) )
			return entry.Replace( "\\", "/" );

		return Path.Combine( baseRelativePath, entry ).Replace( "\\", "/" );
	}
}
