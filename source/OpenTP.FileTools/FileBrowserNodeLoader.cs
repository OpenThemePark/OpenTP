using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenTP.FileTools;

internal static class FileBrowserNodeLoader
{
	public static List<TreeNodeVM> LoadChildren( TreeNodeVM node )
	{
		var children = new List<TreeNodeVM>();
		switch ( node.Kind )
		{
			case NodeKind.Folder:
				foreach ( var directory in Directory.GetDirectories( node.FullPath! ).Where( path => !string.Equals( Path.GetFileName( path ), ".thumb", StringComparison.OrdinalIgnoreCase ) ).OrderBy( path => path ) )
					children.Add( new TreeNodeVM( Path.GetFileName( directory )!, NodeKind.Folder, directory, node ) );

				foreach ( var file in Directory.GetFiles( node.FullPath! ).OrderBy( path => path ) )
				{
					if ( file.EndsWith( ".import", StringComparison.OrdinalIgnoreCase ) )
						continue;

					var kind = file.EndsWith( ".wad", StringComparison.OrdinalIgnoreCase )
						? NodeKind.WadArchive
						: NodeKind.File;
					children.Add( new TreeNodeVM( Path.GetFileName( file )!, kind, file, node ) );
				}
				break;

			case NodeKind.WadArchive:
			case NodeKind.WadFolder:
				var wadPath = node.Kind == NodeKind.WadArchive ? node.FullPath! : node.WadDiskPath!;
				using ( var wad = new WadArchive( wadPath ) )
				{
					var directory = string.IsNullOrEmpty( node.InternalPath )
						? wad.Root
						: FindWadDirectory( wad.Root, node.InternalPath );
					if ( directory == null )
						return children;

					foreach ( var child in directory.Children.OrderBy( item => item.Name, StringComparer.OrdinalIgnoreCase ) )
					{
						var childPath = string.IsNullOrEmpty( node.InternalPath )
							? child.Name!
							: $"{node.InternalPath}/{child.Name}";
						if ( child is ArchiveDirectory )
							children.Add( new TreeNodeVM( child.Name!, NodeKind.WadFolder, wadPath, childPath, node ) );
						else if ( child is ArchiveFile )
							children.Add( new TreeNodeVM( child.Name!, NodeKind.WadFile, wadPath, childPath, node ) );
					}
				}
				break;
		}

		return children;
	}

	public static ArchiveDirectory? FindWadDirectory( ArchiveDirectory root, string? internalPath )
	{
		if ( string.IsNullOrWhiteSpace( internalPath ) )
			return root;

		ArchiveDirectory current = root;
		foreach ( var part in internalPath.Split( '/', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var next = current.Children
				.OfType<ArchiveDirectory>()
				.FirstOrDefault( directory => string.Equals( directory.Name, part, StringComparison.OrdinalIgnoreCase ) );
			if ( next == null )
				return null;
			current = next;
		}

		return current;
	}
}
