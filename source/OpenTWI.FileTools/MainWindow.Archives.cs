using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using OpenTPW;

namespace OpenTWI.FileTools;

public partial class MainWindow
{
	private async void OnExtractSelectedClicked( object? sender, RoutedEventArgs e )
	{
		var node = GetSelectedNode();
		if ( node == null )
		{
			SetStatus( "Select a file, folder, or WAD item to extract." );
			return;
		}

		await ExtractNodeAsync( node );
	}

	private async void OnExtractArchiveClicked( object? sender, RoutedEventArgs e )
	{
		var node = GetSelectedNode();
		if ( node == null )
		{
			SetStatus( "Select a .wad or WAD folder to extract." );
			return;
		}

		if ( node.Kind is not NodeKind.WadArchive and not NodeKind.WadFolder )
		{
			SetStatus( "Selected item is not a WAD archive or WAD folder." );
			return;
		}

		await ExtractNodeAsync( node );
	}

	private async void OnRepackFolderAsWadClicked( object? sender, RoutedEventArgs e )
	{
		string? sourceFolder = null;
		if ( GetSelectedNode() is { Kind: NodeKind.Folder, FullPath: not null } selectedFolder )
			sourceFolder = selectedFolder.FullPath;

		if ( string.IsNullOrWhiteSpace( sourceFolder ) )
		{
			var folders = await StorageProvider.OpenFolderPickerAsync( new FolderPickerOpenOptions
			{
				Title = "Select folder to repack as WAD",
				AllowMultiple = false,
			} );
			sourceFolder = folders.FirstOrDefault()?.TryGetLocalPath();
		}

		if ( string.IsNullOrWhiteSpace( sourceFolder ) || !Directory.Exists( sourceFolder ) )
		{
			SetStatus( "WAD repack cancelled." );
			return;
		}

		var storageFile = await StorageProvider.SaveFilePickerAsync( new FilePickerSaveOptions
		{
			Title = "Save WAD archive",
			SuggestedFileName = $"{Path.GetFileName( sourceFolder )}.wad",
		} );
		var outputPath = storageFile?.TryGetLocalPath();
		if ( string.IsNullOrWhiteSpace( outputPath ) )
		{
			SetStatus( "WAD repack cancelled." );
			return;
		}

		if ( !outputPath.EndsWith( ".wad", StringComparison.OrdinalIgnoreCase ) )
			outputPath += ".wad";

		try
		{
			await Task.Run( () => WadArchiveWriter.WriteFromDirectory( sourceFolder, outputPath ) );
			SetStatus( $"Packed {sourceFolder} -> {outputPath}" );
		}
		catch ( Exception ex )
		{
			SetStatus( $"WAD repack failed: {ex.Message}" );
		}
	}

	private void OnExitClicked( object? sender, RoutedEventArgs e )
	{
		Close();
	}

	private async Task ExtractArchiveAsync( TreeNodeVM node )
	{
		var folders = await StorageProvider.OpenFolderPickerAsync( new FolderPickerOpenOptions
		{
			Title = node.Kind == NodeKind.WadArchive ? "Choose folder for extracted WAD" : "Choose folder for extracted WAD folder",
			AllowMultiple = false,
		} );
		var baseFolder = folders.FirstOrDefault()?.TryGetLocalPath();
		if ( string.IsNullOrWhiteSpace( baseFolder ) )
			return;

		if ( node.Kind == NodeKind.WadArchive )
		{
			string rootFolderName = Path.GetFileNameWithoutExtension( node.Name );
			baseFolder = Path.Combine( baseFolder, rootFolderName );
		}

		Directory.CreateDirectory( baseFolder );

		using var wad = new WadArchive( node.Kind == NodeKind.WadArchive ? node.FullPath! : node.WadDiskPath! );
		var root = node.Kind == NodeKind.WadArchive
			? wad.Root
			: FileBrowserNodeLoader.FindWadDirectory( wad.Root, node.InternalPath );

		if ( root == null )
			throw new DirectoryNotFoundException( $"Unable to locate '{node.InternalPath}' inside {node.WadDiskPath}." );

		await Task.Run( () => ExtractArchiveDirectory( root, baseFolder ) );
		SetStatus( $"Extracted {node.Name} -> {baseFolder}" );
	}

	private static void ExtractArchiveDirectory( ArchiveDirectory directory, string destinationDirectory )
	{
		Directory.CreateDirectory( destinationDirectory );

		foreach ( var child in directory.Children )
		{
			string childPath = Path.Combine( destinationDirectory, child.Name! );
			switch ( child )
			{
				case ArchiveDirectory subDirectory:
					ExtractArchiveDirectory( subDirectory, childPath );
					break;
				case ArchiveFile file:
					Directory.CreateDirectory( Path.GetDirectoryName( childPath )! );
					File.WriteAllBytes( childPath, file.GetData() );
					break;
			}
		}
	}

	private async Task ExtractFolderAsync( TreeNodeVM node )
	{
		var folders = await StorageProvider.OpenFolderPickerAsync( new FolderPickerOpenOptions
		{
			Title = "Choose destination folder",
			AllowMultiple = false,
		} );
		var destinationRoot = folders.FirstOrDefault()?.TryGetLocalPath();
		if ( string.IsNullOrWhiteSpace( destinationRoot ) )
			return;

		string outputPath = Path.Combine( destinationRoot, node.Name );
		await Task.Run( () => CopyDirectoryRecursive( node.FullPath!, outputPath ) );
		SetStatus( $"Extracted {node.FullPath} -> {outputPath}" );
	}

	private static void CopyDirectoryRecursive( string sourceDirectory, string destinationDirectory )
	{
		Directory.CreateDirectory( destinationDirectory );

		foreach ( var file in Directory.GetFiles( sourceDirectory ) )
			File.Copy( file, Path.Combine( destinationDirectory, Path.GetFileName( file ) ), overwrite: true );

		foreach ( var subDirectory in Directory.GetDirectories( sourceDirectory ) )
		{
			string childDestination = Path.Combine( destinationDirectory, Path.GetFileName( subDirectory ) );
			CopyDirectoryRecursive( subDirectory, childDestination );
		}
	}
}
