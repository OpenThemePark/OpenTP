using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	private TreeNodeVM? _rootNode;
	private TreeNodeVM? _thumbnailCurrentNode;
	private TreeNodeVM? _currentSelectionNode;
	private readonly List<TreeNodeVM> _navigationHistory = new();
	private int _navigationHistoryIndex = -1;
	private int _previewRequestId;
	private int _thumbnailRequestId;
	private bool _suppressTreeSelectionChanged;
	private string? _rootPath;

	private void RefreshTree( string rootPath )
	{
		if ( !Directory.Exists( rootPath ) )
		{
			StatusBar.Text = $"Directory not found: {rootPath}";
			return;
		}

		_rootPath = rootPath;
		UpdateWindowTitle( rootPath );
		_rootNode = new TreeNodeVM( Path.GetFileName( rootPath ), NodeKind.Folder, rootPath );
		StatusBar.Text = $"Loading: {rootPath}";
		_rootNode.IsExpanded = true;
		FileTree.ItemsSource = new[] { _rootNode };
		FilterBox.Text = string.Empty;
		_thumbnailCurrentNode = _rootNode;
		_currentSelectionNode = null;
		_navigationHistory.Clear();
		ClearThumbnailCaches();
		_sharedMeshPreviewTextureCaches.Clear();
		_navigationHistoryIndex = -1;
		_previewRequestId = 0;
		_thumbnailRequestId = 0;
		UpdateHistoryButtons();
		_ = NavigateToNodeAsync( _rootNode );
	}

	private void SetStatus( string text )
	{
		if ( Dispatcher.UIThread.CheckAccess() )
			StatusBar.Text = text;
		else
			Dispatcher.UIThread.Post( () => StatusBar.Text = text );
	}

	private async void OnTreeSelectionChanged( object? sender, SelectionChangedEventArgs e )
	{
		if ( _suppressTreeSelectionChanged )
			return;

		if ( FileTree.SelectedItem is TreeNodeVM node )
			await NavigateToNodeAsync( node );
		else
		{
			PreviewArea.Content = null;
			PreviewHeader.Text = string.Empty;
			ClearRseCodex();
		}
	}

	private void OnFilterChanged( object? sender, TextChangedEventArgs e )
	{
		var text = FilterBox.Text?.Trim() ?? string.Empty;
		if ( string.IsNullOrEmpty( text ) )
		{
			FilterResults.IsVisible = false;
			TreeScroll.IsVisible = true;
			StatusBar.Text = _rootNode != null ? $"Browsing: {_rootPath}" : "Ready.";
			return;
		}

		TreeScroll.IsVisible = false;
		FilterResults.IsVisible = true;

		var results = new List<TreeNodeVM>();
		if ( _rootNode != null )
			CollectMatches( _rootNode, text, results, maxDepth: 4 );

		FilterResults.ItemsSource = results;
		StatusBar.Text = $"{results.Count} match(es) for \"{text}\"";
	}

	private static void CollectMatches( TreeNodeVM node, string filter, List<TreeNodeVM> results, int maxDepth )
	{
		if ( node.Kind is NodeKind.File or NodeKind.WadFile )
		{
			if ( node.Name.Contains( filter, StringComparison.OrdinalIgnoreCase ) )
				results.Add( node );
			return;
		}

		if ( maxDepth <= 0 )
			return;

		if ( !node.IsExpanded )
			node.IsExpanded = true;

		foreach ( var child in node.Children )
			CollectMatches( child, filter, results, maxDepth - 1 );
	}

	private async void OnFilterResultSelected( object? sender, SelectionChangedEventArgs e )
	{
		if ( FilterResults.SelectedItem is TreeNodeVM node )
			await NavigateToNodeAsync( node );
	}

	private async void OnBackClicked( object? sender, RoutedEventArgs e )
	{
		if ( _navigationHistoryIndex <= 0 )
			return;

		_navigationHistoryIndex--;
		UpdateHistoryButtons();
		await NavigateToNodeAsync( _navigationHistory[_navigationHistoryIndex], recordHistory: false );
	}

	private async void OnForwardClicked( object? sender, RoutedEventArgs e )
	{
		if ( _navigationHistoryIndex < 0 || _navigationHistoryIndex >= _navigationHistory.Count - 1 )
			return;

		_navigationHistoryIndex++;
		UpdateHistoryButtons();
		await NavigateToNodeAsync( _navigationHistory[_navigationHistoryIndex], recordHistory: false );
	}

	private async Task NavigateToNodeAsync( TreeNodeVM node, bool recordHistory = true )
	{
		_currentSelectionNode = node;
		int previewRequestId = unchecked( ++_previewRequestId );
		if ( recordHistory )
			RecordNavigationHistory( node );

		SelectTreeNode( node );

		if ( node.Kind is NodeKind.Folder or NodeKind.WadArchive or NodeKind.WadFolder )
		{
			PreviewArea.Content = null;
			PreviewHeader.Text = string.Empty;
			ClearRseCodex();
			await LoadThumbnailsAsync( node );
			StatusBar.Text = $"Browsing: {GetNodeDisplayPath( node )}";
			return;
		}

		if ( node.Parent != null )
			await LoadThumbnailsAsync( node.Parent );

		StatusBar.Text = "Loading preview...";
		await Task.Yield();
		await ShowPreviewAsync( node, previewRequestId );
	}

	private bool IsPreviewRequestCurrent( int requestId, TreeNodeVM node )
	{
		return requestId == _previewRequestId &&
		       _currentSelectionNode != null &&
		       NodeMatches( _currentSelectionNode, node );
	}

	private void RecordNavigationHistory( TreeNodeVM node )
	{
		if ( _navigationHistoryIndex >= 0 && NodeMatches( _navigationHistory[_navigationHistoryIndex], node ) )
		{
			UpdateHistoryButtons();
			return;
		}

		if ( _navigationHistoryIndex < _navigationHistory.Count - 1 )
			_navigationHistory.RemoveRange( _navigationHistoryIndex + 1, _navigationHistory.Count - _navigationHistoryIndex - 1 );

		_navigationHistory.Add( node );
		_navigationHistoryIndex = _navigationHistory.Count - 1;
		UpdateHistoryButtons();
	}

	private void UpdateHistoryButtons()
	{
		BackButton.IsEnabled = _navigationHistoryIndex > 0;
		ForwardButton.IsEnabled = _navigationHistoryIndex >= 0 && _navigationHistoryIndex < _navigationHistory.Count - 1;
	}

	private void SelectTreeNode( TreeNodeVM node )
	{
		_suppressTreeSelectionChanged = true;
		try
		{
			ExpandAncestors( node );
			FileTree.SelectedItem = node;
		}
		finally
		{
			_suppressTreeSelectionChanged = false;
		}
	}

	private void ExpandAncestors( TreeNodeVM node )
	{
		var ancestors = new Stack<TreeNodeVM>();
		for ( TreeNodeVM? current = node.Parent; current != null; current = current.Parent )
			ancestors.Push( current );

		while ( ancestors.Count > 0 )
		{
			var ancestor = ancestors.Pop();
			ancestor.IsExpanded = true;
			EnsureChildrenLoaded( ancestor );
		}
	}

	private static bool NodeMatches( TreeNodeVM left, TreeNodeVM right )
	{
		if ( left.Kind != right.Kind )
			return false;

		if ( left.Kind is NodeKind.WadFile or NodeKind.WadFolder )
		{
			return string.Equals( left.WadDiskPath, right.WadDiskPath, StringComparison.OrdinalIgnoreCase ) &&
			       string.Equals( left.InternalPath, right.InternalPath, StringComparison.OrdinalIgnoreCase );
		}

		return string.Equals( left.FullPath, right.FullPath, StringComparison.OrdinalIgnoreCase );
	}

	private static string GetNodeDisplayPath( TreeNodeVM node )
	{
		return node.Kind is NodeKind.WadFile or NodeKind.WadFolder
			? $"{node.WadDiskPath}::{node.InternalPath}"
			: node.FullPath ?? node.Name;
	}

	private string GetRelativeNodePath( TreeNodeVM node )
	{
		if ( _rootNode?.FullPath == null )
			return GetNodeDisplayPath( node );

		if ( node.Kind is NodeKind.WadFile or NodeKind.WadFolder )
		{
			var wadRelative = Path.GetRelativePath( _rootNode.FullPath, node.WadDiskPath! )
				.Replace( '\\', '/' );
			return string.IsNullOrWhiteSpace( node.InternalPath )
				? wadRelative
				: $"{wadRelative}::{node.InternalPath}";
		}

		if ( string.IsNullOrEmpty( node.FullPath ) )
			return node.Name;

		var relative = Path.GetRelativePath( _rootNode.FullPath, node.FullPath )
			.Replace( '\\', '/' );
		return string.IsNullOrWhiteSpace( relative ) || relative == "."
			? _rootNode.Name
			: relative;
	}

	private void EnsureChildrenLoaded( TreeNodeVM node )
	{
		if ( node.Kind is not (NodeKind.Folder or NodeKind.WadArchive or NodeKind.WadFolder) )
			return;

		if ( node.Children.Count == 1 && node.Children[0].Name == "…" )
		{
			var children = FileBrowserNodeLoader.LoadChildren( node );
			node.Children.Clear();
			foreach ( var child in children )
				node.Children.Add( child );
		}
	}

	private TreeNodeVM? FindNodeForDiskPath( string fullPath )
	{
		if ( _rootNode?.FullPath == null )
			return null;

		var rootPath = Path.GetFullPath( _rootNode.FullPath );
		var targetPath = Path.GetFullPath( fullPath );
		var pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
		if ( string.Equals( rootPath, targetPath, pathComparison ) )
			return _rootNode;

		var relative = Path.GetRelativePath( rootPath, targetPath );
		if ( relative == ".." ||
		     relative.StartsWith( $"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal ) ||
		     relative.StartsWith( $"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal ) )
			return null;

		TreeNodeVM current = _rootNode;
		foreach ( var part in relative.Split( new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries ) )
		{
			EnsureChildrenLoaded( current );
			var next = current.Children.FirstOrDefault( child => string.Equals( child.Name, part, StringComparison.OrdinalIgnoreCase ) );
			if ( next == null )
				return null;
			current = next;
		}

		return current;
	}

	private TreeNodeVM? FindNodeForWadPath( string wadDiskPath, string? internalPath )
	{
		var wadNode = FindNodeForDiskPath( wadDiskPath );
		if ( wadNode == null || string.IsNullOrWhiteSpace( internalPath ) )
			return wadNode;

		TreeNodeVM current = wadNode;
		foreach ( var part in internalPath.Split( '/', StringSplitOptions.RemoveEmptyEntries ) )
		{
			EnsureChildrenLoaded( current );
			var next = current.Children.FirstOrDefault( child => string.Equals( child.Name, part, StringComparison.OrdinalIgnoreCase ) );
			if ( next == null )
				return null;
			current = next;
		}

		return current;
	}

	private async Task NavigateToTextureLookupAsync( MeshPreviewTextureLookup resolved )
	{
		TreeNodeVM? fileNode = resolved.WadDiskPath != null
			? FindNodeForWadPath( resolved.WadDiskPath, resolved.InternalPath )
			: resolved.DiskPath != null
				? FindNodeForDiskPath( resolved.DiskPath )
				: null;

		if ( fileNode != null )
		{
			await NavigateToNodeAsync( fileNode );
			return;
		}

		if ( resolved.DiskPath != null && File.Exists( resolved.DiskPath ) )
		{
			await NavigateToNodeAsync( new TreeNodeVM(
				Path.GetFileName( resolved.DiskPath ),
				NodeKind.File,
				resolved.DiskPath ) );
			return;
		}

		if ( resolved.WadDiskPath != null && resolved.InternalPath != null && File.Exists( resolved.WadDiskPath ) )
		{
			await NavigateToNodeAsync( new TreeNodeVM(
				Path.GetFileName( resolved.InternalPath ),
				NodeKind.WadFile,
				resolved.WadDiskPath,
				resolved.InternalPath ) );
		}
	}
}
