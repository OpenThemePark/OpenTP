using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using OpenTPW;

namespace OpenTWI.FileTools;

// ── Tree node view-model ──────────────────────────────────────────────────────

public enum NodeKind { Folder, WadArchive, WadFolder, WadFile, File }

public sealed class TreeNodeVM : INotifyPropertyChanged
{
	public string  Name         { get; }
	public NodeKind Kind        { get; }
	public TreeNodeVM? Parent   { get; }
	public string? FullPath     { get; }  // disk path for Folder / WadArchive / File
	public string? WadDiskPath  { get; }  // disk path to the .wad (WadFolder / WadFile)
	public string? InternalPath { get; }  // path inside the WAD  (WadFolder / WadFile)

	public ObservableCollection<TreeNodeVM> Children { get; } = new();

	public event PropertyChangedEventHandler? PropertyChanged;
	public static Action<string>? StatusUpdate;

	private bool _isExpanded;
	private bool _childrenLoaded;

	private bool IsExpandable =>
		Kind is NodeKind.Folder or NodeKind.WadArchive or NodeKind.WadFolder;

	public string DisplayName => Name;

	public IBrush NodeColor => Kind switch
	{
		NodeKind.Folder     => new SolidColorBrush( Avalonia.Media.Color.Parse( "#82AAFF" ) ),
		NodeKind.WadArchive => new SolidColorBrush( Avalonia.Media.Color.Parse( "#FFB86C" ) ),
		NodeKind.WadFolder  => new SolidColorBrush( Avalonia.Media.Color.Parse( "#C3A66E" ) ),
		_                   => FileColor( Name ),
	};

	private static IBrush FileColor( string name )
	{
		var ext = Path.GetExtension( name ).ToLowerInvariant();
		return ext switch
		{
			".fsh" or ".wct" or ".tga" or ".png" or ".jpg" or ".jpeg" or ".bmp"
				=> new SolidColorBrush(Avalonia.Media.Color.Parse( "#69FF47" ) ),  // green — images
			".md2"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#18FFFF" ) ),  // cyan — models
			".map"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#C792EA" ) ),  // purple — maps
			".str"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#FFCB6B" ) ),  // yellow — strings
			".sam"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#7FDBCA" ) ),  // aqua-green — SAM config
			".rss" or ".txt" or ".tct" or ".csv"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#B0BEC5" ) ),  // grey-blue — text
			".sdt" or ".mp2" or ".wav"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#F78C6C" ) ),  // orange — audio
			".dat"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#FFCB6B" ) ),  // yellow — data tables
			".rse"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#FF5370" ) ),  // red — scripts
			".hmp"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#FF9580" ) ),  // salmon — animation maps
			".tpc" or ".fpc" or ".esp"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#ADDB67" ) ),  // lime — sprites
			".tpws" or ".tpwi" or ".lays"
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#89DDFF" ) ),  // sky — saves
			_
				=> new SolidColorBrush( Avalonia.Media.Color.Parse( "#D9D9D9" ) ),  // default
		};
	}

	public bool IsExpanded
	{
		get => _isExpanded;
		set
		{
			if ( value && !_childrenLoaded && IsExpandable )
				_ = LoadChildrenAsync();
			_isExpanded = value;
			PropertyChanged?.Invoke( this, new PropertyChangedEventArgs( nameof( IsExpanded ) ) );
		}
	}

	// ── Constructors ─────────────────────────────────────────────────────────

	/// <summary>For Folder / File / WadArchive nodes (live on real FS).</summary>
	public TreeNodeVM( string name, NodeKind kind, string? fullPath, TreeNodeVM? parent = null )
	{
		Name = name; Kind = kind; FullPath = fullPath; Parent = parent;
		if ( IsExpandable )
			Children.Add( new TreeNodeVM( "…", NodeKind.File, null ) ); // expand hint
	}

	/// <summary>For WadFolder / WadFile nodes (live inside a WAD).</summary>
	public TreeNodeVM( string name, NodeKind kind, string wadDiskPath, string internalPath, TreeNodeVM? parent = null )
	{
		Name = name; Kind = kind; WadDiskPath = wadDiskPath; InternalPath = internalPath; Parent = parent;
		if ( IsExpandable )
			Children.Add( new TreeNodeVM( "…", NodeKind.File, null ) );
	}

	// ── Lazy child loading ────────────────────────────────────────────────────

	private async Task LoadChildrenAsync()
	{
		_childrenLoaded = true;
		var kindLabel = Kind switch
		{
			NodeKind.Folder     => "folder",
			NodeKind.WadArchive => "archive",
			NodeKind.WadFolder  => "WAD folder",
			_                   => "items",
		};
		StatusUpdate?.Invoke( $"Loading {kindLabel} {Name}..." );

		List<TreeNodeVM> loadedChildren;
		try
		{
			loadedChildren = await Task.Run( LoadChildrenNodes );
		}
		catch ( Exception ex )
		{
			await Dispatcher.UIThread.InvokeAsync( () =>
			{
				Children.Clear();
				Children.Add( new TreeNodeVM( $"[Error: {ex.Message}]", NodeKind.File, null ) );
			} );
			StatusUpdate?.Invoke( $"Load error: {ex.Message}" );
			return;
		}

		await Dispatcher.UIThread.InvokeAsync( () =>
		{
			Children.Clear();
			foreach ( var child in loadedChildren )
				Children.Add( child );
		} );

		StatusUpdate?.Invoke( $"Loaded {loadedChildren.Count} items from {Name}" );
	}

	private List<TreeNodeVM> LoadChildrenNodes()
	{
		var list = new List<TreeNodeVM>();
		switch ( Kind )
		{
			case NodeKind.Folder:
				foreach ( var path in Directory.GetDirectories( FullPath! ).OrderBy( d => d ) )
					list.Add( new TreeNodeVM( Path.GetFileName( path )!, NodeKind.Folder, path, this ) );

				foreach ( var file in Directory.GetFiles( FullPath! ).OrderBy( f => f ) )
				{
					var fname = Path.GetFileName( file )!;
					var kind  = fname.EndsWith( ".wad", StringComparison.OrdinalIgnoreCase )
						? NodeKind.WadArchive : NodeKind.File;
					list.Add( new TreeNodeVM( fname, kind, file, this ) );
				}
				break;

			case NodeKind.WadArchive:
			case NodeKind.WadFolder:
				{
					var wadPath = Kind == NodeKind.WadArchive ? FullPath! : WadDiskPath!;
					using var wad = new WadArchive( wadPath );
					var dir = string.IsNullOrEmpty( InternalPath )
						? wad.Root
						: FindWadDir( wad.Root, InternalPath );
					if ( dir == null )
						return list;

					foreach ( var child in dir.Children )
					{
						if ( child is ArchiveDirectory sub )
						{
							var childPath = string.IsNullOrEmpty( InternalPath )
								? sub.Name! : $"{InternalPath}/{sub.Name}";
							list.Add( new TreeNodeVM( sub.Name!, NodeKind.WadFolder, wadPath, childPath, this ) );
						}
						else if ( child is ArchiveFile f )
						{
							var childPath = string.IsNullOrEmpty( InternalPath )
								? f.Name! : $"{InternalPath}/{f.Name}";
							list.Add( new TreeNodeVM( f.Name!, NodeKind.WadFile, wadPath, childPath, this ) );
						}
					}
				}
				break;
		}
		return list;
	}

	private void LoadFolderChildren()
	{
		foreach ( var dir in Directory.GetDirectories( FullPath! ).OrderBy( d => d ) )
			Children.Add( new TreeNodeVM( Path.GetFileName( dir ), NodeKind.Folder, dir, this ) );

		foreach ( var file in Directory.GetFiles( FullPath! ).OrderBy( f => f ) )
		{
			var fname = Path.GetFileName( file );
			var kind  = fname.EndsWith( ".wad", StringComparison.OrdinalIgnoreCase )
				? NodeKind.WadArchive : NodeKind.File;
			Children.Add( new TreeNodeVM( fname, kind, file, this ) );
		}
	}

	private void LoadWadChildren( string? internalPath )
	{
		var wadPath = Kind == NodeKind.WadArchive ? FullPath! : WadDiskPath!;
		using var wad = new WadArchive( wadPath );
		var dir = string.IsNullOrEmpty( internalPath )
			? wad.Root
			: FindWadDir( wad.Root, internalPath );
		if ( dir == null ) return;

		foreach ( var child in dir.Children )
		{
			if ( child is ArchiveDirectory sub )
			{
				var childPath = string.IsNullOrEmpty( internalPath )
					? sub.Name! : $"{internalPath}/{sub.Name!}";
				Children.Add( new TreeNodeVM( sub.Name!, NodeKind.WadFolder, wadPath, childPath, this ) );
			}
			else if ( child is ArchiveFile f )
			{
				var childPath = string.IsNullOrEmpty( internalPath )
					? f.Name! : $"{internalPath}/{f.Name!}";
				Children.Add( new TreeNodeVM( f.Name!, NodeKind.WadFile, wadPath, childPath, this ) );
			}
		}
	}

	// ── WAD path helpers ──────────────────────────────────────────────────────

	private static ArchiveDirectory? FindWadDir( ArchiveDirectory root, string path )
	{
		var cur = root;
		foreach ( var part in path.Split( '/' ) )
		{
			var next = cur.Children
				.OfType<ArchiveDirectory>()
				.FirstOrDefault( d => string.Equals( d.Name, part, StringComparison.OrdinalIgnoreCase ) );
			if ( next == null ) return null;
			cur = next;
		}
		return cur;
	}

	/// <summary>Find a file inside an open WadArchive by internal path.</summary>
	public static ArchiveFile? FindWadFile( ArchiveDirectory root, string internalPath )
	{
		ArchiveItem? cur = root;
		foreach ( var part in internalPath.Split( '/' ) )
		{
			if ( cur is not ArchiveDirectory dir ) return null;
			cur = dir.Children.FirstOrDefault( c =>
				string.Equals( c.Name, part, StringComparison.OrdinalIgnoreCase ) );
			if ( cur == null ) return null;
		}
		return cur as ArchiveFile;
	}
}

// ── Main window ───────────────────────────────────────────────────────────────

public partial class MainWindow : Avalonia.Controls.Window
{
	public MainWindow()
	{
		InitializeComponent();
		TreeNodeVM.StatusUpdate = SetStatus;
		SetupContextMenus();

		// Default data path: repo-root/OGData/Data relative to the solution dir
		var solutionDir = Path.GetFullPath( Path.Combine(
			AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		var defaultData = Path.Combine( solutionDir, "OGData", "Data" );
		if ( !Directory.Exists( defaultData ) )
			defaultData = "";

		DataPathBox.Text = defaultData;
		if ( !string.IsNullOrEmpty( defaultData ) )
			RefreshTree( defaultData );
	}

	// ── Toolbar ───────────────────────────────────────────────────────────────

	private async void OnBrowseClicked( object? sender, RoutedEventArgs e )
	{
		var dlg = await StorageProvider.OpenFolderPickerAsync( new FolderPickerOpenOptions
		{
			Title           = "Select game Data/ folder",
			AllowMultiple   = false,
		} );
		if ( dlg.Count == 0 ) return;
		var path = dlg[0].TryGetLocalPath();
		if ( path == null ) return;
		DataPathBox.Text = path;
		RefreshTree( path );
	}

	// ── Tree ──────────────────────────────────────────────────────────────────

	private TreeNodeVM?            _rootNode;
	private TreeNodeVM?            _thumbnailCurrentNode;
	private readonly Stack<TreeNodeVM> _thumbnailNavStack = new();
	private bool                   _thumbnailNavigating  = false;

	private void RefreshTree( string rootPath )
	{
		if ( !Directory.Exists( rootPath ) )
		{
			StatusBar.Text = $"Directory not found: {rootPath}";
			return;
		}
		_rootNode = new TreeNodeVM( Path.GetFileName( rootPath ), NodeKind.Folder, rootPath );
		StatusBar.Text = $"Loading: {rootPath}";
		_rootNode.IsExpanded = true;
		FileTree.ItemsSource = new[] { _rootNode };
		FilterBox.Text = "";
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
		if ( _thumbnailNavigating ) return;

		var node = FileTree.SelectedItem as TreeNodeVM;
		if ( node == null )
		{
			PreviewArea.Content = null;
			PreviewHeader.Text  = "";
			return;
		}

		// Folder / archive selected via tree → reset nav stack, populate thumbnails
		if ( node.Kind is NodeKind.Folder or NodeKind.WadArchive or NodeKind.WadFolder )
		{
			PreviewArea.Content = null;
			PreviewHeader.Text  = "";
			_thumbnailNavStack.Clear();
			if ( node.Parent != null )
				_thumbnailNavStack.Push( node.Parent );
			await LoadThumbnailsAsync( node );
			return;
		}

		if ( node.Kind is not (NodeKind.File or NodeKind.WadFile) )
		{
			PreviewArea.Content = null;
			return;
		}

		StatusBar.Text = "Loading preview...";
		await Task.Yield();
		ShowPreview( node );
	}

	// ── Filter ────────────────────────────────────────────────────────────────

	private void OnFilterChanged( object? sender, Avalonia.Controls.TextChangedEventArgs e )
	{
		var text = FilterBox.Text?.Trim() ?? "";
		if ( string.IsNullOrEmpty( text ) )
		{
			FilterResults.IsVisible = false;
			TreeScroll.IsVisible    = true;
			StatusBar.Text = _rootNode != null ? $"Browsing: {DataPathBox.Text}" : "Ready.";
			return;
		}

		TreeScroll.IsVisible    = false;
		FilterResults.IsVisible = true;

		// Collect all file nodes matching the filter (force-load up to 4 levels)
		var results = new List<TreeNodeVM>();
		if ( _rootNode != null )
			CollectMatches( _rootNode, text, results, maxDepth: 4 );

		FilterResults.ItemsSource = results.Select( n => n ).ToList();
		StatusBar.Text = $"{results.Count} match(es) for \"{text}\"";
	}

	private static void CollectMatches( TreeNodeVM node, string filter,
		List<TreeNodeVM> results, int maxDepth )
	{
		if ( node.Kind is NodeKind.File or NodeKind.WadFile )
		{
			if ( node.Name.Contains( filter, StringComparison.OrdinalIgnoreCase ) )
				results.Add( node );
			return;
		}

		if ( maxDepth <= 0 ) return;

		// Ensure children are loaded
		if ( !node.IsExpanded )
			node.IsExpanded = true;

		foreach ( var child in node.Children )
			CollectMatches( child, filter, results, maxDepth - 1 );
	}

	private async void OnFilterResultSelected( object? sender, SelectionChangedEventArgs e )
	{
		if ( FilterResults.SelectedItem is TreeNodeVM node )
		{
			StatusBar.Text = "Loading preview...";
			await Task.Yield();
			ShowPreview( node );
		}
	}

	// ── Preview routing ───────────────────────────────────────────────────────

	private void ShowPreview( TreeNodeVM node )
	{
		byte[] data;
		WadArchive? openWad = null;
		try
		{
			if ( node.Kind == NodeKind.WadFile )
			{
				openWad = new WadArchive( node.WadDiskPath! );
				var file = TreeNodeVM.FindWadFile( openWad.Root, node.InternalPath! );
				if ( file == null )
				{
					openWad.Dispose();
					SetTextPreview( "[File not found inside WAD]" );
					return;
				}
				data = file.GetData();
			}
			else
			{
				data = File.ReadAllBytes( node.FullPath! );
			}
		}
		catch ( Exception ex )
		{
			openWad?.Dispose();
			SetTextPreview( $"[Read error: {ex.Message}]" );
			return;
		}

		var ext = Path.GetExtension( node.Name ).ToLowerInvariant();
		try
		{
		switch ( ext )
		{
			case ".md2":
				ShowMeshPreview( data, node, openWad );
				break;

			case ".fsh":
			case ".wct":
				ShowFshPreview( data, node.Name );
				break;

			case ".tga":
				ShowTgaPreview( data );
				break;

			case ".png":
			case ".jpg":
			case ".jpeg":
			case ".bmp":
				ShowRawImagePreview( data, ext, node.Name );
				break;

			case ".str":
				ShowStringFilePreview( data, node.Name );
				break;

			case ".map":
				ShowMapPreview( data, node.Name );
				break;

			case ".sdt":
				ShowSdtPreview( data );
				break;

			case ".txt":
			case ".rss":
			case ".sam":
				SetTextPreview( Encoding.UTF8.GetString( data ) );
				break;

			case ".rse":
				ShowRsePreview( data, node.Name );
				break;

			case ".hmp":
				ShowHmpPreview( data, node.Name );
				break;

			case ".tpws":
			case ".tpwi":
			case ".lays":
				ShowTpwsPreview( data, node.Name );
				break;

			case ".dat":
				// MBToUni.dat / UniToMB.dat start with "BFMU"
				if ( data.Length >= 4 && data[0] == 'B' && data[1] == 'F' && data[2] == 'M' && data[3] == 'U' )
					ShowBfmuPreview( data );
				else if ( data.Length > 0 && !Array.Exists( data, b => b == 0 ) )
					SetTextPreview( Encoding.UTF8.GetString( data ) );
				else
					SetTextPreview( BuildHexDump( data ) );
				break;

			default:
				// Heuristic: if no null bytes assume it is readable text
				if ( data.Length > 0 && !Array.Exists( data, b => b == 0 ) )
					SetTextPreview( Encoding.UTF8.GetString( data ) );
				else
					SetTextPreview( BuildHexDump( data ) );
				break;
		}
		}
		finally
		{
			openWad?.Dispose();
		}
		PreviewHeader.Text = node.Name;
		StatusBar.Text = $"{node.Name}  ({data.Length:N0} bytes)";
	}
}
