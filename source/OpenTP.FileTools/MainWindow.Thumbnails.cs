using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System.Threading;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	private double _thumbnailSize = 96;

	private void OnThumbnailSizeChanged( object? sender, Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e )
	{
		_thumbnailSize = Math.Clamp( e.NewValue, 48, 192 );
		if ( ThumbnailPanel == null ) return; // XAML can raise this before the panel exists.
		foreach ( var button in ThumbnailPanel.Children.OfType<Button>() )
		{
			if ( button.Content is not StackPanel content || content.Children.Count == 0 ) continue;
			button.Width = _thumbnailSize + 12;
			button.Height = _thumbnailSize + (content.Children.Count > 2 ? 52 : 32);
			content.Children[0].Width = _thumbnailSize;
			content.Children[0].Height = _thumbnailSize;
		}
	}

	private const int MaxConcurrentThumbnailLoads = 4;
	private static readonly SemaphoreSlim ThumbnailLoadSemaphore = new( MaxConcurrentThumbnailLoads, MaxConcurrentThumbnailLoads );
	private readonly Dictionary<string, Bitmap> _thumbnailBitmapCache = new( StringComparer.Ordinal );
	private readonly HashSet<string> _thumbnailFailureCache = new( StringComparer.Ordinal );
	private readonly Dictionary<string, WadArchive> _wadArchiveCache = new( StringComparer.OrdinalIgnoreCase );
	private readonly object _thumbnailCacheLock = new();

	private void SetupContextMenus()
	{
		FileTree.ContextMenu = BuildContextMenu();
		ThumbnailPanel.ContextMenu = BuildContextMenu( true );
		ThumbnailScroll.ContextMenu = BuildContextMenu( true );
	}

	private ContextMenu BuildContextMenu( bool thumbnailMenu = false )
	{
		var extract = new MenuItem { Header = "Extract Selected…" };
		extract.Click += async (_, __) =>
		{
			var node = GetSelectedNode();
			if ( node != null )
				await ExtractNodeAsync( node );
		};

		var extractArchive = new MenuItem { Header = "Extract WAD…" };
		extractArchive.Click += async (_, __) =>
		{
			var node = GetSelectedNode();
			if ( node == null )
				return;
			if ( node.Kind is not NodeKind.WadArchive and not NodeKind.WadFolder )
			{
				SetStatus( "Select a .wad or WAD folder to extract." );
				return;
			}

			await ExtractNodeAsync( node );
		};

		var packFolder = new MenuItem { Header = "Pack Folder to WAD…" };
		packFolder.Click += (_, __) => OnRepackFolderAsWadClicked( _, __ );

		var items = new List<object> { extract, extractArchive, packFolder };
		if ( thumbnailMenu )
		{
			var byName = new MenuItem { Header = "Nom" };
			var byType = new MenuItem { Header = "Type" };
			byName.Click += (_, __) => { _sortThumbnailsByType = false; SortThumbnailTiles(); };
			byType.Click += (_, __) => { _sortThumbnailsByType = true; SortThumbnailTiles(); };
			items.Add( new Separator() );
			items.Add( new MenuItem { Header = "Trier par", ItemsSource = new[] { byName, byType } } );
		}
		return new ContextMenu { ItemsSource = items };
	}

	private bool _sortThumbnailsByType;

	private void SortThumbnailTiles()
	{
		// Reorder existing controls: keep decoded images and pending load identities intact.
		var tiles = ThumbnailPanel.Children.OfType<Button>()
			.OrderBy( b => ((TreeNodeVM)b.Tag!).Kind is NodeKind.Folder or NodeKind.WadFolder ? 0 : 1 )
			.ThenBy( b => _sortThumbnailsByType ? Path.GetExtension( ((TreeNodeVM)b.Tag!).Name ) : string.Empty, StringComparer.OrdinalIgnoreCase )
			.ThenBy( b => ((TreeNodeVM)b.Tag!).Name, StringComparer.OrdinalIgnoreCase )
			.ToArray();
		ThumbnailPanel.Children.Clear();
		foreach ( var tile in tiles ) ThumbnailPanel.Children.Add( tile );
	}

	private TreeNodeVM? GetSelectedNode()
	{
		if ( FileTree.SelectedItem is TreeNodeVM treeNode )
			return treeNode;
		return _currentSelectionNode ?? _thumbnailCurrentNode;
	}

	private async Task LoadThumbnailsAsync( TreeNodeVM node )
	{
		int thumbnailRequestId = unchecked( ++_thumbnailRequestId );
		_thumbnailCurrentNode = node;
		UpdateThumbnailBreadcrumb( node );
		ThumbnailCount.Text = "Loading…";

		List<TreeNodeVM> children;
		try
		{
			children = await Task.Run( () => FileBrowserNodeLoader.LoadChildren( node ) );
		}
		catch ( Exception ex )
		{
			ThumbnailPanel.Children.Clear();
			ThumbnailCount.Text = "error";
			SetStatus( $"Thumbnail load failed: {ex.Message}" );
			return;
		}

		if ( thumbnailRequestId != _thumbnailRequestId ) return;
		ClearThumbnailPanelImages();
		ThumbnailPanel.Children.Clear();

		foreach ( var child in children )
		{
			var tile = child.Kind switch
			{
				NodeKind.Folder or NodeKind.WadArchive or NodeKind.WadFolder => BuildFolderTile( child ),
				_ => BuildFileTile( child ),
			};
			ThumbnailPanel.Children.Add( tile );
		}

		SortThumbnailTiles();
		ThumbnailCount.Text = $"{children.Count} item(s)";
		foreach ( var fileNode in children.Where( child => child.Kind is NodeKind.File or NodeKind.WadFile or NodeKind.WadArchive ) )
			_ = LoadThumbnailImageAsync( fileNode, thumbnailRequestId );
	}

	private Button BuildFolderTile( TreeNodeVM node )
	{
		var badgeKey = GetTileBadgeLabel( node );
		var badge = string.Equals( badgeKey, "DIR", StringComparison.Ordinal )
			? BuildPlainFolderSurface()
			: BuildBadgeSurface( badgeKey, ThemeFolderStyle( node ) );
		var button = BuildBaseTile( GetTileTitle( node ), null, badge );
		button.Tag = node;
		button.Name = GetThumbnailKey( node );
		button.Background = Brushes.Transparent;
		button.BorderBrush = Brushes.Transparent;
		button.BorderThickness = new Thickness( 0 );
		button.Padding = new Thickness( 2 );
		button.Click += (_, __) => SelectThumbnailNode( node );
		button.AddHandler( InputElement.DoubleTappedEvent, async (_, __) => await NavigateToNodeAsync( node ) );
		return button;
	}

	private Button BuildFileTile( TreeNodeVM node )
	{
		bool thumbnailable = IsTextureFile( node.Name ) || IsModelThumbnailNode( node );
		var badgeSub = thumbnailable ? null : GetTileBadgeSubtitle( node );
		var badge = BuildBadgeSurfaceOrPlaceholder(
			thumbnailable ? null : GetTileBadgeLabel( node ),
			new SolidColorBrush( Avalonia.Media.Color.Parse( "#1d1d1d" ) ),
			badgeSub );
		var button = BuildBaseTile( GetTileTitle( node ), null, badge );
		button.Name = GetThumbnailKey( node );
		button.Tag = node;
		button.Click += async (_, __) => await NavigateToNodeAsync( node );
		return button;
	}

	private string GetThumbnailKey( TreeNodeVM node )
	{
		// Internal paths repeat across WADs: include the archive identity.
		var identity = $"{node.Kind}|{node.WadDiskPath ?? node.FullPath}|{node.InternalPath}|{node.Name}";
		return "thumb_" + Convert.ToHexString( System.Security.Cryptography.SHA256.HashData( System.Text.Encoding.UTF8.GetBytes( identity ) ) );
	}

	private void UpdateThumbnailBreadcrumb( TreeNodeVM node )
	{
		ThumbnailBreadcrumb.Children.Clear();

		var segments = new Stack<TreeNodeVM>();
		for ( TreeNodeVM? current = node; current != null; current = current.Parent )
			segments.Push( current );

		bool first = true;
		while ( segments.Count > 0 )
		{
			var segment = segments.Pop();
			if ( !first )
			{
				ThumbnailBreadcrumb.Children.Add( new TextBlock
				{
					Text = "/",
					Foreground = Brushes.DimGray,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness( 6, 0 ),
				} );
			}

			var button = new Button
			{
				Content = new TextBlock
				{
					Text = segment.Name,
					FontFamily = "Monospace",
					FontSize = 13,
					Foreground = Brushes.DarkGray,
					VerticalAlignment = VerticalAlignment.Center,
				},
				Background = Brushes.Transparent,
				BorderBrush = Brushes.Transparent,
				BorderThickness = new Thickness( 0 ),
				Padding = new Thickness( 0 ),
				Margin = new Thickness( 0 ),
				MinWidth = 0,
			};
			button.Click += async (_, __) => await NavigateToNodeAsync( segment );
			ThumbnailBreadcrumb.Children.Add( button );
			first = false;
		}
	}

	private void SelectThumbnailNode( TreeNodeVM node )
	{
		_currentSelectionNode = node;
		SelectTreeNode( node );
		StatusBar.Text = $"Selected: {GetNodeDisplayPath( node )}";
	}

	private Button BuildBaseTile( string title, string? subtitle, string? badgeText, IBrush badgeBackground )
	{
		return BuildBaseTile( title, subtitle, BuildBadgeSurfaceOrPlaceholder( badgeText, badgeBackground ) );
	}

	private Button BuildBaseTile( string title, string? subtitle, Control badge )
	{
		var content = new StackPanel { Spacing = 6 };
		content.Children.Add( new Viewbox { Width = _thumbnailSize, Height = _thumbnailSize, Stretch = Stretch.Uniform, Child = badge } );
		content.Children.Add( new TextBlock
		{
			Text = title,
			TextAlignment = TextAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			MaxHeight = 40,
		} );
		if ( !string.IsNullOrWhiteSpace( subtitle ) )
		{
			content.Children.Add( new TextBlock
			{
				Text = subtitle,
				TextAlignment = TextAlignment.Center,
				Foreground = Brushes.Gray,
				FontFamily = "Monospace",
			} );
		}

		return new Button
		{
			Width = _thumbnailSize + 12,
			Height = _thumbnailSize + (string.IsNullOrWhiteSpace( subtitle ) ? 32 : 52),
			Margin = new Thickness( 4 ),
			Padding = new Thickness( 6 ),
			Content = content,
		};
	}

	private Control BuildBadgeSurfaceOrPlaceholder( string? badgeText, IBrush badgeBackground, string? badgeSubtitle = null )
	{
		if ( !string.IsNullOrWhiteSpace( badgeText ) )
			return BuildBadgeSurface( badgeText, badgeBackground, badgeSubtitle );

		return new Border
		{
			Width = 96,
			Height = 96,
			Background = badgeBackground,
			CornerRadius = new CornerRadius( 6 ),
			HorizontalAlignment = HorizontalAlignment.Center,
		};
	}

	private async Task LoadThumbnailImageAsync( TreeNodeVM node, int thumbnailRequestId )
	{
		bool modelThumbnail = IsModelThumbnailNode( node );
		if ( !IsTextureFile( node.Name ) && !modelThumbnail )
			return;

		string key = GetThumbnailKey( node );
		if ( !modelThumbnail && TryGetCachedThumbnailBitmap( key, out var cachedBitmap ) )
		{
			await ApplyThumbnailBitmapAsync( key, cachedBitmap, thumbnailRequestId );
			return;
		}

		if ( !modelThumbnail && IsThumbnailMarkedFailed( key ) )
			return;

		Bitmap? bitmap = null;
		try
		{
			await ThumbnailLoadSemaphore.WaitAsync();
			try
			{
				if ( thumbnailRequestId != _thumbnailRequestId || _thumbnailCurrentNode == null || (node.Parent != null && !NodeMatches( _thumbnailCurrentNode, node.Parent )) )
					return;

				bitmap = await Task.Run( async () =>
				{
					if ( modelThumbnail )
					{
						string cachePath = GetModelThumbnailCachePath( node );
						if ( TryGetCachedThumbnailBitmap( cachePath, out var cachedModel ) ) return cachedModel;
						if ( IsThumbnailMarkedFailed( cachePath ) ) return null;
						var model = await LoadModelThumbnailAsync( node, cachePath );
						if ( model == null ) { MarkThumbnailFailed( cachePath ); return null; }
						return CacheThumbnailBitmap( cachePath, model );
					}
					byte[] data;
					if ( node.Kind == NodeKind.WadFile )
					{
						var wad = GetOrOpenCachedWadArchive( node.WadDiskPath! );
						var file = TreeNodeVM.FindWadFile( wad.Root, node.InternalPath! );
						if ( file == null )
							return null;
						data = file.GetData();
					}
					else
					{
						data = File.ReadAllBytes( node.FullPath! );
					}

					return LoadBitmapFromTextureFile( data, node.Name, 96 );
				} );
			}
			finally
			{
				ThumbnailLoadSemaphore.Release();
			}

			if ( bitmap == null )
			{
				MarkThumbnailFailed( key );
				return;
			}

			if ( !modelThumbnail ) bitmap = CacheThumbnailBitmap( key, bitmap );

			await ApplyThumbnailBitmapAsync( key, bitmap, thumbnailRequestId );
		}
		catch
		{
			MarkThumbnailFailed( key );
		}
	}

	private void ClearThumbnailPanelImages()
	{
		foreach ( var button in ThumbnailPanel.Children.OfType<Button>() )
		{
			if ( button.Content is not StackPanel content || content.Children.Count == 0 )
				continue;
			if ( content.Children[0] is not Viewbox { Child: Border border } || border.Child is not Image image )
				continue;
			image.Source = null;
			border.Child = null;
		}
	}

	private async Task ApplyThumbnailBitmapAsync( string key, Bitmap bitmap, int thumbnailRequestId )
	{
		await Dispatcher.UIThread.InvokeAsync( () =>
		{
			if ( thumbnailRequestId != _thumbnailRequestId )
				return;

			var button = ThumbnailPanel.Children.OfType<Button>().FirstOrDefault( child => string.Equals( child.Name, key, StringComparison.Ordinal ) );
			if ( button?.Content is not StackPanel content || content.Children.Count == 0 )
				return;

			if ( content.Children[0] is not Viewbox surface ) return;
			surface.Child = new Border
			{
				Width = 96,
				Height = 96,
				CornerRadius = new CornerRadius( 6 ),
				ClipToBounds = true,
				Child = new Image
				{
					Source = bitmap,
					Stretch = Stretch.UniformToFill,
					Width = 96,
					Height = 96,
				},
			};
		} );
	}

	private bool TryGetCachedThumbnailBitmap( string key, out Bitmap bitmap )
	{
		lock ( _thumbnailCacheLock )
			return _thumbnailBitmapCache.TryGetValue( key, out bitmap! );
	}

	private Bitmap CacheThumbnailBitmap( string key, Bitmap bitmap )
	{
		lock ( _thumbnailCacheLock )
		{
			if ( _thumbnailBitmapCache.TryGetValue( key, out var cached ) )
			{
				bitmap.Dispose();
				return cached;
			}

			_thumbnailBitmapCache[key] = bitmap;
			_thumbnailFailureCache.Remove( key );
			return bitmap;
		}
	}

	private bool IsThumbnailMarkedFailed( string key )
	{
		lock ( _thumbnailCacheLock )
			return _thumbnailFailureCache.Contains( key );
	}

	private void MarkThumbnailFailed( string key )
	{
		lock ( _thumbnailCacheLock )
			_thumbnailFailureCache.Add( key );
	}

	private WadArchive GetOrOpenCachedWadArchive( string wadPath )
	{
		lock ( _thumbnailCacheLock )
		{
			if ( !_wadArchiveCache.TryGetValue( wadPath, out var wad ) )
			{
				wad = new WadArchive( wadPath );
				_wadArchiveCache[wadPath] = wad;
			}

			return wad;
		}
	}

	private void ClearThumbnailCaches()
	{
		lock ( _thumbnailCacheLock )
		{
			foreach ( var bitmap in _thumbnailBitmapCache.Values )
				bitmap.Dispose();
			_thumbnailBitmapCache.Clear();
			_thumbnailFailureCache.Clear();

			foreach ( var wad in _wadArchiveCache.Values )
				wad.Dispose();
			_wadArchiveCache.Clear();
		}
	}

	private string GetTileTitle( TreeNodeVM node )
	{
		return node.Name;
	}

	private string GetTileBadgeLabel( TreeNodeVM node )
	{
		if ( node.Name == ".." )
			return "↑";

		if ( node.Kind is NodeKind.Folder or NodeKind.WadFolder )
		{
			var folderBadge = node.Name.ToLowerInvariant() switch
			{
				"rides" => "folder_rides",
				"shops" => "folder_shops",
				"sideshow" => "folder_sideshow",
				"sound" => "folder_sound",
				"sky" => "folder_sky",
				"speech" => "folder_speech",
				_ => null,
			};
			if ( folderBadge != null )
				return folderBadge;

			if ( node.TryGetLevelTheme( out var theme ) && node.Parent != null
				&& string.Equals( node.Parent.Name, "levels", StringComparison.OrdinalIgnoreCase ) )
				return theme.Badge;

			return "DIR";
		}

		return node.Kind switch
		{
			NodeKind.File or NodeKind.WadFile when string.Equals( Path.GetExtension( node.Name ), ".md2", StringComparison.OrdinalIgnoreCase ) => "3D",
			NodeKind.File or NodeKind.WadFile when string.Equals( Path.GetExtension( node.Name ), ".sam", StringComparison.OrdinalIgnoreCase ) => "file_sam",
			NodeKind.WadArchive => "WAD",
			_ => Path.GetExtension( node.Name ).TrimStart( '.' ) switch
			{
				"" => "FILE",
				var ext => ext.ToUpperInvariant(),
			},
		};
	}

	private static string? GetTileBadgeSubtitle( TreeNodeVM node )
	{
		if ( node.Kind is not (NodeKind.File or NodeKind.WadFile) )
			return null;
		if ( !string.Equals( Path.GetExtension( node.Name ), ".md2", StringComparison.OrdinalIgnoreCase ) )
			return null;

		var stem = Path.GetFileNameWithoutExtension( node.Name );
		if ( stem.Length < 2 )
			return null;

		return stem[^1] switch
		{
			'c' or 'C' => "Construct",
			'm' or 'M' => "Main",
			'b' or 'B' => "Broken",
			'r' or 'R' => "Repair",
			'o' or 'O' => "Opening",
			'l' or 'L' => "L",
			's' or 'S' => "S",
			'e' or 'E' => "E",
			_ => null,
		};
	}

	private IBrush ThemeFolderStyle( TreeNodeVM node )
	{
		if ( node.Kind == NodeKind.WadArchive )
			return new SolidColorBrush( Avalonia.Media.Color.Parse( "#243a60" ) );

		if ( node.Kind is NodeKind.Folder or NodeKind.WadFolder )
		{
			return node.Name.ToLowerInvariant() switch
			{
				"rides" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#5C2F49" ) ),
				"shops" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#7A4A1E" ) ),
				"sideshow" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#6A2F2F" ) ),
				"sound" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#2C4F72" ) ),
				"sky" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#C26B4A" ) ),
				"speech" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#8A4F68" ) ),
				_ when node.TryGetLevelTheme( out var theme ) && node.Parent != null
					&& string.Equals( node.Parent.Name, "levels", StringComparison.OrdinalIgnoreCase ) => theme.Brush,
				_ => new SolidColorBrush( Avalonia.Media.Color.Parse( "#4a321f" ) ),
			};
		}

		if ( node.Kind is NodeKind.File or NodeKind.WadFile )
		{
			var ext = Path.GetExtension( node.Name ).ToLowerInvariant();
			return ext switch
			{
				".sam" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#555A2B" ) ),
				".plb" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#5b341d" ) ),
				".rse" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#5a1f2d" ) ),
				".md2" => new SolidColorBrush( Avalonia.Media.Color.Parse( "#183f46" ) ),
				_ => new SolidColorBrush( Avalonia.Media.Color.Parse( "#1d1d1d" ) ),
			};
		}

		return new SolidColorBrush( Avalonia.Media.Color.Parse( "#4a321f" ) );
	}

	private async Task ExtractNodeAsync( TreeNodeVM node )
	{
		switch ( node.Kind )
		{
			case NodeKind.Folder:
				await ExtractFolderAsync( node );
				break;
			case NodeKind.File:
				await ExtractFileAsync( node.Name, File.ReadAllBytes( node.FullPath! ) );
				break;
			case NodeKind.WadArchive:
			case NodeKind.WadFolder:
				await ExtractArchiveAsync( node );
				break;
			case NodeKind.WadFile:
				using ( var wad = new WadArchive( node.WadDiskPath! ) )
				{
					var file = TreeNodeVM.FindWadFile( wad.Root, node.InternalPath! );
					if ( file != null )
						await ExtractFileAsync( node.Name, file.GetData() );
				}
				break;
		}
	}

	private Control BuildBadgeSurface( string badgeKey, IBrush badgeBackground, string? badgeSubtitle = null )
	{
		if ( TryLoadBadgeBitmap( badgeKey, out var bitmap ) )
		{
			return new Border
			{
				Width = 96,
				Height = 96,
				Background = badgeBackground,
				CornerRadius = new CornerRadius( 6 ),
				HorizontalAlignment = HorizontalAlignment.Center,
				Padding = new Thickness( 16 ),
				Child = new Image
				{
					Source = bitmap,
					Stretch = Stretch.Uniform,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
				},
			};
		}

		var badgeLabel = new TextBlock
		{
			Text = GetBadgeFallbackText( badgeKey ),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			FontFamily = "Monospace",
			FontSize = badgeKey.Length > 3 ? 18 : 26,
			Foreground = Brushes.Gainsboro,
			TextAlignment = TextAlignment.Center,
			TextWrapping = TextWrapping.NoWrap,
		};

		Control badgeContent = badgeLabel;
		if ( !string.IsNullOrWhiteSpace( badgeSubtitle ) )
		{
			var stack = new StackPanel
			{
				Spacing = 2,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
			};
			stack.Children.Add( badgeLabel );
			stack.Children.Add( new TextBlock
			{
				Text = badgeSubtitle,
				HorizontalAlignment = HorizontalAlignment.Center,
				FontFamily = "Monospace",
				FontSize = 11,
				Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#8a9bb0" ) ),
				TextAlignment = TextAlignment.Center,
				TextWrapping = TextWrapping.NoWrap,
			} );
			badgeContent = stack;
		}

		return new Border
		{
			Width = 96,
			Height = 96,
			Background = badgeBackground,
			CornerRadius = new CornerRadius( 6 ),
			HorizontalAlignment = HorizontalAlignment.Center,
			Child = badgeContent,
		};
	}

	private static Control BuildPlainFolderSurface()
	{
		var bodyBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#B68C4B" ) );
		var tabBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#C79B55" ) );
		var outlineBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#8F6A35" ) );

		var layout = new Grid
		{
			Width = 96,
			Height = 96,
			HorizontalAlignment = HorizontalAlignment.Center,
		};

		layout.Children.Add( new Border
		{
			Width = 84,
			Height = 52,
			Background = bodyBrush,
			BorderBrush = outlineBrush,
			BorderThickness = new Thickness( 1 ),
			CornerRadius = new CornerRadius( 4 ),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness( 0, 14, 0, 0 ),
		} );

		layout.Children.Add( new Border
		{
			Width = 34,
			Height = 12,
			Background = tabBrush,
			BorderBrush = outlineBrush,
			BorderThickness = new Thickness( 1 ),
			CornerRadius = new CornerRadius( 4, 4, 0, 0 ),
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness( 10, 20, 0, 0 ),
		} );

		return layout;
	}

	private bool TryLoadBadgeBitmap( string badgeKey, out Bitmap? bitmap )
	{
		bitmap = null;
		if ( badgeKey.Contains( ' ' ) || badgeKey.Contains( '.' ) || badgeKey == "WAD" || badgeKey == "DIR" || badgeKey == "FILE" || badgeKey == "3D" )
			return false;

		try
		{
			var uri = new Uri( $"avares://OpenTP.FileTools/Assets/Badges/{badgeKey}.png" );
			using var stream = AssetLoader.Open( uri );
			bitmap = new Bitmap( stream );
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static string GetBadgeFallbackText( string badgeKey )
	{
		return badgeKey switch
		{
			"theme_halloween" => "HAL",
			"theme_fantasy" => "FAN",
			"theme_space" => "SPC",
			"theme_water" => "WTR",
			"theme_science" => "SCI",
			"theme_arabian" => "ARA",
			"theme_intro" => "INT",
			"theme_jungle" => "JNG",
			"folder_rides" => "RIDE",
			"folder_shops" => "SHOP",
			"folder_sideshow" => "SHOW",
			"folder_sound" => "SND",
			"folder_sky" => "SKY",
			"folder_speech" => "SPK",
			"file_sam" => "SAM",
			_ => badgeKey,
		};
	}

	private async Task ExtractFileAsync( string fileName, byte[] data )
	{
		var storageFile = await StorageProvider.SaveFilePickerAsync( new FilePickerSaveOptions
		{
			Title = "Extract file",
			SuggestedFileName = fileName,
		} );
		var outputPath = storageFile?.TryGetLocalPath();
		if ( string.IsNullOrEmpty( outputPath ) )
			return;
		await File.WriteAllBytesAsync( outputPath, data );
		SetStatus( $"Extracted to {outputPath}" );
	}
}
