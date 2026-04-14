using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Threading;
using OpenTPW;

namespace OpenTWI.FileTools;

public enum NodeKind { Folder, WadArchive, WadFolder, WadFile, File }

public sealed class TreeNodeVM : INotifyPropertyChanged
{
	private static readonly IBrush FolderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#C79557" ) );
	private static readonly IBrush WadBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#82AAFF" ) );
	private static readonly IBrush WadFolderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#B7864A" ) );

	public string Name { get; }
	public NodeKind Kind { get; }
	public TreeNodeVM? Parent { get; }
	public string? FullPath { get; }
	public string? WadDiskPath { get; }
	public string? InternalPath { get; }

	public ObservableCollection<TreeNodeVM> Children { get; } = new();

	public event PropertyChangedEventHandler? PropertyChanged;
	public static Action<string>? StatusUpdate;

	private bool _isExpanded;
	private bool _childrenLoaded;

	private bool IsExpandable => Kind is NodeKind.Folder or NodeKind.WadArchive or NodeKind.WadFolder;

	public string DisplayName => Name;

	public IBrush NodeColor => Kind switch
	{
		NodeKind.Folder when TryGetLevelTheme( out var folderTheme ) => folderTheme.Brush,
		NodeKind.Folder => FolderBrush,
		NodeKind.WadArchive => WadBrush,
		NodeKind.WadFolder when TryGetLevelTheme( out var wadTheme ) => wadTheme.Brush,
		NodeKind.WadFolder => WadFolderBrush,
		_ => FileColor( Name ),
	};

	public bool IsLevelFolder => (Kind is NodeKind.Folder or NodeKind.WadFolder) && HasLevelsAncestor();

	public bool TryGetLevelTheme( out LevelThemeInfo theme )
	{
		if ( !IsLevelFolder )
		{
			theme = default;
			return false;
		}

		var levelRoot = GetLevelRootFolderName();
		if ( levelRoot == null )
		{
			theme = default;
			return false;
		}

		return LevelThemeInfo.TryCreate( levelRoot, out theme );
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

	public TreeNodeVM( string name, NodeKind kind, string? fullPath, TreeNodeVM? parent = null )
	{
		Name = name;
		Kind = kind;
		FullPath = fullPath;
		Parent = parent;
		if ( IsExpandable )
			Children.Add( new TreeNodeVM( "…", NodeKind.File, null ) );
	}

	public TreeNodeVM( string name, NodeKind kind, string wadDiskPath, string internalPath, TreeNodeVM? parent = null )
	{
		Name = name;
		Kind = kind;
		WadDiskPath = wadDiskPath;
		InternalPath = internalPath;
		Parent = parent;
		if ( IsExpandable )
			Children.Add( new TreeNodeVM( "…", NodeKind.File, null ) );
	}

	public static ArchiveFile? FindWadFile( ArchiveDirectory root, string internalPath )
	{
		ArchiveItem? current = root;
		foreach ( var part in internalPath.Split( '/' ) )
		{
			if ( current is not ArchiveDirectory directory )
				return null;

			current = directory.Children.FirstOrDefault( child =>
				string.Equals( child.Name, part, StringComparison.OrdinalIgnoreCase ) );
			if ( current == null )
				return null;
		}

		return current as ArchiveFile;
	}

	private static IBrush FileColor( string name )
	{
		var ext = Path.GetExtension( name ).ToLowerInvariant();
		return ext switch
		{
			".fsh" or ".wct" or ".tga" or ".png" or ".jpg" or ".jpeg" or ".bmp" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#69FF47" ) ),
			".md2" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#18FFFF" ) ),
			".map" or ".lnd" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#C792EA" ) ),
			".str" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#FFCB6B" ) ),
			".sam" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#7FDBCA" ) ),
			".plb" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#FFB86C" ) ),
			".rss" or ".txt" or ".tct" or ".csv" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#B0BEC5" ) ),
			".sdt" or ".mp2" or ".wav" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#F78C6C" ) ),
			".dat" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#FFCB6B" ) ),
			".rse" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#FF5370" ) ),
			".hmp" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#FF9580" ) ),
			".tpc" or ".fpc" or ".esp" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#ADDB67" ) ),
			".tpws" or ".tpwi" or ".lays" or ".gms" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#89DDFF" ) ),
			_ => new SolidColorBrush( Avalonia.Media.Color.Parse( "#D9D9D9" ) ),
		};
	}

	private bool HasLevelsAncestor()
	{
		for ( TreeNodeVM? current = this; current != null; current = current.Parent )
		{
			if ( string.Equals( current.Name, "levels", StringComparison.OrdinalIgnoreCase ) )
				return true;
		}

		return false;
	}

	private string? GetLevelRootFolderName()
	{
		string? lastLevelChild = null;
		for ( TreeNodeVM? current = this; current != null; current = current.Parent )
		{
			if ( string.Equals( current.Name, "levels", StringComparison.OrdinalIgnoreCase ) )
				return lastLevelChild;

			lastLevelChild = current.Name;
		}

		return null;
	}

	private async Task LoadChildrenAsync()
	{
		_childrenLoaded = true;
		var kindLabel = Kind switch
		{
			NodeKind.Folder => "folder",
			NodeKind.WadArchive => "archive",
			NodeKind.WadFolder => "WAD folder",
			_ => "items",
		};
		StatusUpdate?.Invoke( $"Loading {kindLabel} {Name}..." );

		List<TreeNodeVM> loadedChildren;
		try
		{
			loadedChildren = await Task.Run( () => FileBrowserNodeLoader.LoadChildren( this ) );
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
}

public readonly record struct LevelThemeInfo( string Badge, IBrush Brush )
{
	public static bool TryCreate( string levelName, out LevelThemeInfo theme )
	{
		theme = levelName.ToLowerInvariant() switch
		{
			"hallow" => new LevelThemeInfo( "theme_halloween", new SolidColorBrush( Avalonia.Media.Color.Parse( "#D96B27" ) ) ),
			"fantasy" => new LevelThemeInfo( "theme_fantasy", new SolidColorBrush( Avalonia.Media.Color.Parse( "rgb(76, 207, 58)" ) ) ),
			"space" => new LevelThemeInfo( "theme_space", new SolidColorBrush( Avalonia.Media.Color.Parse( "#a215b4" ) ) ),
			"water" => new LevelThemeInfo( "theme_water", new SolidColorBrush( Avalonia.Media.Color.Parse( "#5FA8D3" ) ) ),
			"science" => new LevelThemeInfo( "theme_science", new SolidColorBrush( Avalonia.Media.Color.Parse( "#8FD694" ) ) ),
			"arabian" => new LevelThemeInfo( "theme_arabian", new SolidColorBrush( Avalonia.Media.Color.Parse( "#D9A35F" ) ) ),
			"wIntro" => new LevelThemeInfo( "theme_intro", new SolidColorBrush( Avalonia.Media.Color.Parse( "#D9A35F" ) ) ),
			"jungle" => new LevelThemeInfo( "theme_jungle", new SolidColorBrush( Avalonia.Media.Color.Parse( "#7a7a7a" ) ) ),
			_ => default,
		};

		return theme != default;
	}
}
