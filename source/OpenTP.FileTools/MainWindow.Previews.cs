using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using OpenTP.Files;
using AColor = Avalonia.Media.Color;

namespace OpenTP.FileTools;

public class SdtTrackViewModel
{
	public required string Name { get; init; }
	public string? Speaker { get; init; }
	public string? Description { get; init; }
	public string? Category { get; init; }
	public required string Type { get; init; }
	public required string Bytes { get; init; }
	public required MP2File SoundFile { get; init; }
}

public class StrEntryViewModel
{
	public int Index { get; init; }
	public required string Text { get; init; }
}

public class SamFlatEntry
{
	public string Key { get; set; } = "";
	public string Value { get; set; } = "";
}

public class SamTreeNode
{
	public required string Label { get; init; }
	public string Value { get; set; } = "";
	public bool IsLeaf { get; set; }
	public List<SamTreeNode> Children { get; } = new();
}

public sealed class HoardingClickPreview
{
	public required int Index { get; init; }
	public required int RawX { get; init; }
	public required int RawY { get; init; }
	public required int MapX { get; init; }
	public required int MapY { get; init; }
}

public partial class MainWindow
{
	private static readonly Lazy<IReadOnlyDictionary<byte, char>> LocaleMultibyteTable = new( BuildLocaleMultibyteTable );
	private static readonly Regex SamIntegerRegex = new( @"^\s*(?<key>[A-Za-z0-9_\.\[\]]+)\s+(?<value>-?\d+)\b", RegexOptions.Compiled | RegexOptions.Multiline );

	private void ShowSamPreview( byte[] data, string name, string? sourcePath = null )
	{
		try
		{
			var text = Encoding.UTF8.GetString( data );
			var treeNodes = ParseSamTree( text );
			var rawText = CreateMonospaceBlock( text );
			bool hasVisual = TryBuildSamVisualPreview( text, name, sourcePath, out var visualPreview );

			var rootNode = new Grid
			{
				RowDefinitions = new RowDefinitions( "Auto,*" ),
				Margin = new Thickness( 12 ),
			};

			var header = new Grid
			{
				ColumnDefinitions = new ColumnDefinitions( hasVisual ? "*,Auto,Auto,Auto" : "*,Auto,Auto" ),
				Margin = new Thickness( 0, 0, 0, 10 ),
			};

			var label = new TextBlock
			{
				Text = name,
				FontWeight = FontWeight.Bold,
				VerticalAlignment = VerticalAlignment.Center,
			};
			header.Children.Add( label );

			var treeButton = new Button
			{
				Content = "Tree",
				Margin = new Thickness( 8, 0, 6, 0 ),
				MinWidth = 64,
			};
			Grid.SetColumn( treeButton, hasVisual ? 2 : 1 );
			header.Children.Add( treeButton );

			var textButton = new Button
			{
				Content = "Text",
				MinWidth = 64,
			};
			Grid.SetColumn( textButton, hasVisual ? 3 : 2 );
			header.Children.Add( textButton );

			Button? visualButton = null;
			if ( hasVisual )
			{
				visualButton = new Button
				{
					Content = "Visual",
					Margin = new Thickness( 8, 0, 6, 0 ),
					MinWidth = 72,
				};
				Grid.SetColumn( visualButton, 1 );
				header.Children.Add( visualButton );
			}

			Grid.SetRow( header, 0 );
			rootNode.Children.Add( header );

			var contentHost = new ContentControl
			{
				HorizontalContentAlignment = HorizontalAlignment.Stretch,
				VerticalContentAlignment = VerticalAlignment.Stretch,
			};
			Grid.SetRow( contentHost, 1 );
			rootNode.Children.Add( contentHost );

			Control BuildTreeView()
			{
				var headerRow = new Grid
				{
					ColumnDefinitions = new ColumnDefinitions( "2*,3*" ),
					Margin = new Thickness( 0, 0, 0, 6 ),
				};
				headerRow.Children.Add( new TextBlock
				{
					Text = "Key",
					FontFamily = "Monospace",
					FontWeight = FontWeight.SemiBold,
					Foreground = Brushes.LightGray,
				} );
				var valueHeader = new TextBlock
				{
					Text = "Value",
					FontFamily = "Monospace",
					FontWeight = FontWeight.SemiBold,
					Foreground = Brushes.LightGray,
				};
				Grid.SetColumn( valueHeader, 1 );
				headerRow.Children.Add( valueHeader );

				var tree = new TreeView
				{
					ItemsSource = treeNodes.Select( BuildSamTreeItem ).ToArray(),
				};

				var layout = new Grid
				{
					RowDefinitions = new RowDefinitions( "Auto,*" ),
				};
				layout.Children.Add( headerRow );
				var treeScroll = new ScrollViewer
				{
					Content = tree,
					HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
					VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				};
				Grid.SetRow( treeScroll, 1 );
				layout.Children.Add( treeScroll );
				return layout;
			}

			void SetMode( string mode )
			{
				contentHost.Content = mode switch
				{
					"visual" when visualPreview != null => visualPreview,
					"tree" => BuildTreeView(),
					_ => rawText,
				};
				if ( visualButton != null )
					visualButton.IsEnabled = mode != "visual";
				treeButton.IsEnabled = mode != "tree";
				textButton.IsEnabled = mode != "text";
			}

			if ( visualButton != null )
				visualButton.Click += (_, __) => SetMode( "visual" );
			treeButton.Click += (_, __) => SetMode( "tree" );
			textButton.Click += (_, __) => SetMode( "text" );
			SetMode( hasVisual ? "visual" : "tree" );

			PreviewArea.Content = rootNode;
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[SAM preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private bool TryBuildSamVisualPreview( string text, string name, string? sourcePath, out Control? visualPreview )
	{
		visualPreview = null;
		if ( string.Equals( name, "Hoardings.sam", StringComparison.OrdinalIgnoreCase ) ||
		     string.Equals( name, "EndHoardings.sam", StringComparison.OrdinalIgnoreCase ) )
		{
			visualPreview = BuildHoardingsSamVisualPreview( text, name, sourcePath );
			return visualPreview != null;
		}

		if ( IsMissionSam( name ) )
		{
			visualPreview = BuildMissionBoundarySamVisualPreview( text, name, sourcePath );
			return visualPreview != null;
		}

		return visualPreview != null;
	}

	private Control? BuildHoardingsSamVisualPreview( string text, string name, string? sourcePath )
	{
		var values = ParseSamIntegerValues( text );
		var clicks = ParseHoardingClicks( values );
		if ( clicks.Count == 0 )
			return null;

		int originX = 0;
		int originY = 0;
		byte[]? baseMapTiles = null;
		byte[]? hoardingsMapData = null;
		ParkRect? boundary = null;
		string sourceSummary = "polygon only";

		if ( TryResolveSiblingLevelData( sourcePath, out var standardText, out var baseMapData, out var siblingHoardingsMapData ) )
		{
			if ( !string.IsNullOrWhiteSpace( standardText ) )
			{
				var standardValues = ParseSamIntegerValues( standardText );
				originX = GetSamInteger( standardValues, "MapInfo.FixedItemOriginX" );
				originY = GetSamInteger( standardValues, "MapInfo.FixedItemOriginY" );
			}

			if ( baseMapData != null && TryGetBaseMapTiles( baseMapData, out var tiles, out var description ) )
			{
				baseMapTiles = tiles;
				boundary = FindBoundaryRect( tiles );
				sourceSummary = $"overlay on {description} base.map";
			}

			if ( siblingHoardingsMapData is { Length: >= BaseMapWidth * BaseMapHeight } )
			{
				hoardingsMapData = siblingHoardingsMapData;
				sourceSummary += "; hoardings.map comparison available";
			}
		}

		var mappedClicks = clicks
			.Select( entry => new HoardingClickPreview
			{
				Index = entry.Index,
				RawX = entry.RawX,
				RawY = entry.RawY,
				MapX = originX + entry.RawX,
				MapY = originY + entry.RawY,
			} )
			.ToArray();

		var polygonPoints = mappedClicks
			.Select( click => new Point( click.MapX + 0.5, click.MapY + 0.5 ) )
			.ToArray();

		var displayRect = boundary ?? BuildPointBoundingRect( mappedClicks.Select( click => new Point( click.MapX, click.MapY ) ) );
		if ( hoardingsMapData != null && TryBuildHoardingsMapBoundingRect( hoardingsMapData, out var mapMaskRect ) )
			displayRect = UnionParkRect( displayRect, mapMaskRect );
		var hoverSource = baseMapTiles ?? new byte[BaseMapWidth * BaseMapHeight];
		var counts = baseMapTiles != null ? CountBytes( baseMapTiles ) : new Dictionary<byte, int>();

		var root = new DockPanel
		{
			Background = new SolidColorBrush( AColor.Parse( "#101010" ) ),
		};

		var header = new StackPanel
		{
			Margin = new Thickness( 12, 10, 12, 8 ),
			Spacing = 4,
		};
		header.Children.Add( new TextBlock
		{
			Text = $"{name} - level hoarding polygon",
			Foreground = Brushes.Gainsboro,
			FontFamily = "Monospace",
			FontSize = 14,
		} );
		header.Children.Add( new TextBlock
		{
			Text = $"Clicks: {mappedClicks.Length}; origin=({originX}, {originY}); source={sourceSummary}",
			Foreground = Brushes.Gray,
			FontFamily = "Monospace",
		} );
		header.Children.Add( new TextBlock
		{
			Text = "Level hoarding polygon preview. This is separate from Theme Park Inc mission BoundaryClicks, which define park expansion on mission completion.",
			Foreground = Brushes.Gray,
			TextWrapping = TextWrapping.Wrap,
		} );
		if ( hoardingsMapData != null )
		{
			header.Children.Add( new TextBlock
			{
				Text = "Comparison view: left = SAM polygon over base.map. Right = hoardings.map byte mask with the same SAM outline overlaid. Orange tiles mark SAM/map disagreement.",
				Foreground = Brushes.Gray,
				TextWrapping = TextWrapping.Wrap,
			} );
		}
		DockPanel.SetDock( header, Dock.Top );
		root.Children.Add( header );

		var legendEntries = new List<(string Label, AColor Color)>
		{
			( "inside hoarding polygon", AColor.Parse( "#385F38" ) ),
			( "outside / locked by hoarding", AColor.Parse( "#6B2E2E" ) ),
			( "hoarding boundary path", AColor.Parse( "#F6D365" ) ),
			( "authored click anchor", AColor.Parse( "#FF6B6B" ) ),
			( "base.map boundary (if loaded)", MapTileColor( 0x01 ) ),
		};
		if ( hoardingsMapData != null )
		{
			legendEntries.Add( ( "hoardings.map byte = 0", AColor.Parse( "#315B31" ) ) );
			legendEntries.Add( ( "hoardings.map byte != 0", AColor.Parse( "#6B2E2E" ) ) );
			legendEntries.Add( ( "SAM / map disagree", AColor.Parse( "#C78D2A" ) ) );
		}

		var legend = BuildLegendPanel( legendEntries.ToArray(), counts );
		DockPanel.SetDock( legend, Dock.Right );
		root.Children.Add( legend );

		var polygonGrid = new ByteGridPreviewControl(
			hoverSource,
			BaseMapWidth,
			BaseMapHeight,
			(x, y, value) => HoardingPreviewTileColor( x, y, value, baseMapTiles, boundary, polygonPoints ) )
		{
			Crop = displayRect,
			Orientation = ByteGridPreviewOrientation.GameRotateLeft,
			CellSize = 8,
			OverlayPolyline = polygonPoints,
			OverlayPolylineClosed = polygonPoints.Length >= 3,
			OverlayPoints = polygonPoints,
		};

		byte[]? hoardingsMapForComparison = null;
		ByteGridPreviewControl? comparisonGrid = null;
		if ( hoardingsMapData != null )
		{
			hoardingsMapForComparison = hoardingsMapData;
			comparisonGrid = new ByteGridPreviewControl(
				hoverSource,
				BaseMapWidth,
				BaseMapHeight,
				(x, y, value) => HoardingsMapComparisonTileColor( x, y, value, baseMapTiles, boundary, polygonPoints, hoardingsMapForComparison ) )
			{
				Crop = displayRect,
				Orientation = ByteGridPreviewOrientation.GameRotateLeft,
				CellSize = 8,
				OverlayPolyline = polygonPoints,
				OverlayPolylineClosed = polygonPoints.Length >= 3,
				OverlayPoints = polygonPoints,
			};
		}

		var clickGrid = BuildHoardingClickGrid( mappedClicks );
		DockPanel.SetDock( clickGrid, Dock.Bottom );
		root.Children.Add( clickGrid );

		var polygonCursorInfo = new TextBlock
		{
			Text = "SAM polygon: move cursor over map",
			Foreground = Brushes.Gainsboro,
			FontFamily = "Monospace",
			Margin = new Thickness( 12, 6, 12, 0 ),
		};
		polygonGrid.TileHoverChanged += info =>
		{
			if ( info == null )
			{
				polygonCursorInfo.Text = "SAM polygon: outside map";
				return;
			}

			bool inside = IsPointInsidePolygon( polygonPoints, info.Value.X + 0.5, info.Value.Y + 0.5 );
			string baseLabel = baseMapTiles != null
				? MapTileLabel( info.Value.Value, info.Value.X, info.Value.Y, boundary )
				: "no base.map loaded";
			polygonCursorInfo.Text =
				$"SAM polygon: x={info.Value.X}, y={info.Value.Y}, inside={inside}, base={(baseMapTiles != null ? $"0x{info.Value.Value:X2} ({baseLabel})" : baseLabel)}";
		};

		var previewsPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Spacing = 12,
			Margin = new Thickness( 12, 0, 12, 12 ),
		};

		var polygonPanel = new StackPanel
		{
			Spacing = 6,
		};
		polygonPanel.Children.Add( new TextBlock
		{
			Text = "SAM polygon overlay",
			Foreground = Brushes.Gainsboro,
			FontFamily = "Monospace",
		} );
		polygonPanel.Children.Add( polygonCursorInfo );
		polygonPanel.Children.Add( polygonGrid );
		previewsPanel.Children.Add( polygonPanel );

		if ( comparisonGrid != null )
		{
			var hoardingsMap = hoardingsMapForComparison!;
			var comparisonCursorInfo = new TextBlock
			{
				Text = "hoardings.map: move cursor over map",
				Foreground = Brushes.Gainsboro,
				FontFamily = "Monospace",
				Margin = new Thickness( 12, 6, 12, 0 ),
			};
			comparisonGrid.TileHoverChanged += info =>
			{
				if ( info == null )
				{
					comparisonCursorInfo.Text = "hoardings.map: outside map";
					return;
				}

				bool inside = IsPointInsidePolygon( polygonPoints, info.Value.X + 0.5, info.Value.Y + 0.5 );
				byte mapValue = hoardingsMap[info.Value.Y * BaseMapWidth + info.Value.X];
				bool disagreement = (mapValue == 0) != inside;
				string baseLabel = baseMapTiles != null
					? MapTileLabel( info.Value.Value, info.Value.X, info.Value.Y, boundary )
					: "no base.map loaded";
				comparisonCursorInfo.Text =
					$"hoardings.map: x={info.Value.X}, y={info.Value.Y}, byte=0x{mapValue:X2}, samInside={inside}, disagree={disagreement}, base={(baseMapTiles != null ? $"0x{info.Value.Value:X2} ({baseLabel})" : baseLabel)}";
			};

			var comparisonPanel = new StackPanel
			{
				Spacing = 6,
			};
			comparisonPanel.Children.Add( new TextBlock
			{
				Text = "hoardings.map comparison",
				Foreground = Brushes.Gainsboro,
				FontFamily = "Monospace",
			} );
			comparisonPanel.Children.Add( comparisonCursorInfo );
			comparisonPanel.Children.Add( comparisonGrid );
			previewsPanel.Children.Add( comparisonPanel );
		}

		root.Children.Add( new ScrollViewer
		{
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = previewsPanel,
		} );

		return root;
	}

	private Control? BuildMissionBoundarySamVisualPreview( string text, string name, string? sourcePath )
	{
		var values = ParseSamIntegerValues( text );
		var clicks = ParseBoundaryClicks( values );
		if ( clicks.Count == 0 )
			return null;

		int themeId = GetSamInteger( values, "TechLevel.Theme" );
		if ( !values.ContainsKey( "TechLevel.Theme" ) )
			themeId = GetSamInteger( values, "Completion.EndingTheme" );

		string? levelName = themeId switch
		{
			0 => "arabian",
			1 => "science",
			2 => "water",
			_ => null,
		};

		byte[]? baseMapTiles = null;
		ParkRect? boundary = null;
		string sourceSummary = levelName != null
			? $"Theme Park Inc mission boundary for level '{levelName}'"
			: "Theme Park Inc mission boundary";

		if ( levelName != null && TryResolveMissionLevelData( sourcePath, levelName, out var baseMapData ) )
		{
			if ( baseMapData != null && TryGetBaseMapTiles( baseMapData, out var tiles, out var description ) )
			{
				baseMapTiles = tiles;
				boundary = FindBoundaryRect( tiles );
				sourceSummary += $"; overlay on {description} base.map";
			}
		}

		var polygonPoints = clicks
			.Select( click => new Point( click.MapX + 0.5, click.MapY + 0.5 ) )
			.ToArray();

		var displayRect = boundary ?? BuildPointBoundingRect( clicks.Select( click => new Point( click.MapX, click.MapY ) ) );
		var hoverSource = baseMapTiles ?? new byte[BaseMapWidth * BaseMapHeight];
		var counts = baseMapTiles != null ? CountBytes( baseMapTiles ) : new Dictionary<byte, int>();

		var root = new DockPanel
		{
			Background = new SolidColorBrush( AColor.Parse( "#101010" ) ),
		};

		var header = new StackPanel
		{
			Margin = new Thickness( 12, 10, 12, 8 ),
			Spacing = 4,
		};
		header.Children.Add( new TextBlock
		{
			Text = $"{name} - mission boundary polygon",
			Foreground = Brushes.Gainsboro,
			FontFamily = "Monospace",
			FontSize = 14,
		} );
		header.Children.Add( new TextBlock
		{
			Text = $"Clicks: {clicks.Count}; source={sourceSummary}",
			Foreground = Brushes.Gray,
			FontFamily = "Monospace",
		} );
		header.Children.Add( new TextBlock
		{
			Text = "Theme Park Inc only: this polygon comes from mission BoundaryClicks and represents the park boundary after that mission unlocks new land.",
			Foreground = Brushes.Gray,
			TextWrapping = TextWrapping.Wrap,
		} );
		DockPanel.SetDock( header, Dock.Top );
		root.Children.Add( header );

		var legend = BuildLegendPanel( new[]
		{
			( "inside mission boundary", AColor.Parse( "#385F38" ) ),
			( "outside mission boundary", AColor.Parse( "#6B2E2E" ) ),
			( "mission boundary path", AColor.Parse( "#F6D365" ) ),
			( "authored mission click", AColor.Parse( "#FF6B6B" ) ),
			( "base.map boundary (if loaded)", MapTileColor( 0x01 ) ),
		}, counts );
		DockPanel.SetDock( legend, Dock.Right );
		root.Children.Add( legend );

		var grid = new ByteGridPreviewControl(
			hoverSource,
			BaseMapWidth,
			BaseMapHeight,
			(x, y, value) => HoardingPreviewTileColor( x, y, value, baseMapTiles, boundary, polygonPoints ) )
		{
			Crop = displayRect,
			Orientation = ByteGridPreviewOrientation.GameRotateLeft,
			CellSize = 8,
			OverlayPolyline = polygonPoints,
			OverlayPolylineClosed = polygonPoints.Length >= 3,
			OverlayPoints = polygonPoints,
		};

		var clickGrid = BuildHoardingClickGrid( clicks );
		DockPanel.SetDock( clickGrid, Dock.Bottom );
		root.Children.Add( clickGrid );

		var cursorInfo = new TextBlock
		{
			Text = "Mission boundary: move cursor over map",
			Foreground = Brushes.Gainsboro,
			FontFamily = "Monospace",
			Margin = new Thickness( 12, 6, 12, 0 ),
		};
		grid.TileHoverChanged += info =>
		{
			if ( info == null )
			{
				cursorInfo.Text = "Mission boundary: outside map";
				return;
			}

			bool inside = IsPointInsidePolygon( polygonPoints, info.Value.X + 0.5, info.Value.Y + 0.5 );
			string baseLabel = baseMapTiles != null
				? MapTileLabel( info.Value.Value, info.Value.X, info.Value.Y, boundary )
				: "no base.map loaded";
			cursorInfo.Text =
				$"Mission boundary: x={info.Value.X}, y={info.Value.Y}, inside={inside}, base={(baseMapTiles != null ? $"0x{info.Value.Value:X2} ({baseLabel})" : baseLabel)}";
		};

		var mapPanel = new StackPanel();
		mapPanel.Children.Add( cursorInfo );
		mapPanel.Children.Add( grid );
		root.Children.Add( new ScrollViewer
		{
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = mapPanel,
		} );

		return root;
	}

	private static Dictionary<string, int> ParseSamIntegerValues( string text )
	{
		var result = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
		foreach ( Match match in SamIntegerRegex.Matches( text ) )
		{
			string key = match.Groups["key"].Value;
			if ( int.TryParse( match.Groups["value"].Value, out int value ) )
				result[key] = value;
		}

		return result;
	}

	private static int GetSamInteger( IReadOnlyDictionary<string, int> values, string key )
		=> values.TryGetValue( key, out int value ) ? value : 0;

	private static List<HoardingClickPreview> ParseHoardingClicks( IReadOnlyDictionary<string, int> values )
	{
		var result = new List<HoardingClickPreview>();
		for ( int i = 0; ; i++ )
		{
			string xKey = $"HoardingClicks[{i}].Y";
			string yKey = $"HoardingClicks[{i}].X";
			if ( !values.TryGetValue( xKey, out int rawX ) || !values.TryGetValue( yKey, out int rawY ) )
				break;
			if ( rawX == 512 && rawY == 512 )
				continue;

			result.Add( new HoardingClickPreview
			{
				Index = i,
				RawX = rawX,
				RawY = rawY,
				MapX = rawX,
				MapY = rawY,
			} );
		}

		return result;
	}

	private static List<HoardingClickPreview> ParseBoundaryClicks( IReadOnlyDictionary<string, int> values )
	{
		var result = new List<HoardingClickPreview>();
		for ( int i = 0; ; i++ )
		{
			string xKey = $"BoundaryClicks[{i}].X";
			string yKey = $"BoundaryClicks[{i}].Y";
			if ( !values.TryGetValue( xKey, out int rawX ) || !values.TryGetValue( yKey, out int rawY ) )
				break;
			if ( rawX == 512 && rawY == 512 )
				continue;

			result.Add( new HoardingClickPreview
			{
				Index = i,
				RawX = rawX,
				RawY = rawY,
				MapX = rawX,
				MapY = rawY,
			} );
		}

		return result;
	}

	private static bool IsMissionSam( string name )
		=> Regex.IsMatch( name, @"^miss\d{2}\.sam$", RegexOptions.IgnoreCase );

	private static bool TryResolveSiblingLevelData( string? sourcePath, out string? standardText, out byte[]? baseMapData, out byte[]? hoardingsMapData )
	{
		standardText = null;
		baseMapData = null;
		hoardingsMapData = null;
		if ( string.IsNullOrWhiteSpace( sourcePath ) || !File.Exists( sourcePath ) )
			return false;

		string levelDir = Path.GetDirectoryName( sourcePath ) ?? string.Empty;
		if ( levelDir.Length == 0 || !Directory.Exists( levelDir ) )
			return false;

		string? standardPath = FindSiblingPath( levelDir, "Standard.sam" );
		if ( standardPath != null )
			standardText = File.ReadAllText( standardPath );

		string? hoardingsMapPath = FindSiblingPath( levelDir, "hoardings.map" );
		if ( hoardingsMapPath != null && File.Exists( hoardingsMapPath ) )
			hoardingsMapData = File.ReadAllBytes( hoardingsMapPath );

		string? terrainDir = FindSiblingPath( levelDir, "terrain.wad" );
		if ( terrainDir != null )
		{
			if ( Directory.Exists( terrainDir ) )
			{
				string? baseMapPath = FindSiblingPath( terrainDir, "base.map" );
				if ( baseMapPath != null && File.Exists( baseMapPath ) )
					baseMapData = File.ReadAllBytes( baseMapPath );
			}
			else if ( File.Exists( terrainDir ) )
			{
				try
				{
					using var wad = new WadArchive( terrainDir );
					var baseMapFile = TreeNodeVM.FindWadFile( wad.Root, "base.map" );
					if ( baseMapFile != null )
						baseMapData = baseMapFile.GetData();
				}
				catch
				{
				}
			}
		}

		return standardText != null || baseMapData != null || hoardingsMapData != null;
	}

	private static bool TryResolveMissionLevelData( string? sourcePath, string levelName, out byte[]? baseMapData )
	{
		baseMapData = null;
		if ( string.IsNullOrWhiteSpace( sourcePath ) || !File.Exists( sourcePath ) )
			return false;

		var missionsDir = Path.GetDirectoryName( sourcePath );
		var dataDir = missionsDir != null ? Directory.GetParent( missionsDir )?.FullName : null;
		if ( string.IsNullOrWhiteSpace( dataDir ) )
			return false;

		var levelDir = Path.Combine( dataDir, "levels", levelName );
		if ( !Directory.Exists( levelDir ) )
			return false;

		string? terrainDir = FindSiblingPath( levelDir, "terrain.wad" ) ?? FindSiblingPath( levelDir, "terrain" );
		if ( terrainDir == null )
			return false;

		if ( Directory.Exists( terrainDir ) )
		{
			string? baseMapPath = FindSiblingPath( terrainDir, "base.map" );
			if ( baseMapPath != null && File.Exists( baseMapPath ) )
			{
				baseMapData = File.ReadAllBytes( baseMapPath );
				return true;
			}
		}
		else if ( File.Exists( terrainDir ) )
		{
			try
			{
				using var wad = new WadArchive( terrainDir );
				var baseMapFile = TreeNodeVM.FindWadFile( wad.Root, "base.map" );
				if ( baseMapFile != null )
				{
					baseMapData = baseMapFile.GetData();
					return true;
				}
			}
			catch
			{
			}
		}

		return false;
	}

	private static string? FindSiblingPath( string directory, string targetName )
	{
		if ( !Directory.Exists( directory ) )
			return null;

		return Directory.EnumerateFileSystemEntries( directory )
			.FirstOrDefault( entry => string.Equals( Path.GetFileName( entry ), targetName, StringComparison.OrdinalIgnoreCase ) );
	}

	private static ParkRect BuildPointBoundingRect( IEnumerable<Point> points )
	{
		int minX = BaseMapWidth - 1;
		int minY = BaseMapHeight - 1;
		int maxX = 0;
		int maxY = 0;
		bool any = false;
		foreach ( var point in points )
		{
			any = true;
			minX = Math.Min( minX, Math.Clamp( (int)Math.Floor( point.X ), 0, BaseMapWidth - 1 ) );
			minY = Math.Min( minY, Math.Clamp( (int)Math.Floor( point.Y ), 0, BaseMapHeight - 1 ) );
			maxX = Math.Max( maxX, Math.Clamp( (int)Math.Ceiling( point.X ), 0, BaseMapWidth - 1 ) );
			maxY = Math.Max( maxY, Math.Clamp( (int)Math.Ceiling( point.Y ), 0, BaseMapHeight - 1 ) );
		}

		if ( !any )
			return new ParkRect( 0, 0, BaseMapWidth - 1, BaseMapHeight - 1 );

		const int margin = 4;
		return new ParkRect(
			Math.Max( 0, minX - margin ),
			Math.Max( 0, minY - margin ),
			Math.Min( BaseMapWidth - 1, maxX + margin ),
			Math.Min( BaseMapHeight - 1, maxY + margin ) );
	}

	private static ParkRect UnionParkRect( ParkRect a, ParkRect b )
		=> new(
			Math.Min( a.X0, b.X0 ),
			Math.Min( a.Y0, b.Y0 ),
			Math.Max( a.X1, b.X1 ),
			Math.Max( a.Y1, b.Y1 ) );

	private static bool TryBuildHoardingsMapBoundingRect( byte[] data, out ParkRect rect )
	{
		rect = new ParkRect( 0, 0, BaseMapWidth - 1, BaseMapHeight - 1 );
		if ( data.Length < BaseMapWidth * BaseMapHeight )
			return false;

		var counts = CountBytes( data );
		if ( counts.Count == 0 )
			return false;

		byte minorityValue = counts.OrderBy( pair => pair.Value ).First().Key;
		int minX = BaseMapWidth - 1;
		int minY = BaseMapHeight - 1;
		int maxX = 0;
		int maxY = 0;
		bool any = false;
		for ( int y = 0; y < BaseMapHeight; y++ )
		for ( int x = 0; x < BaseMapWidth; x++ )
		{
			if ( data[y * BaseMapWidth + x] != minorityValue )
				continue;

			any = true;
			minX = Math.Min( minX, x );
			minY = Math.Min( minY, y );
			maxX = Math.Max( maxX, x );
			maxY = Math.Max( maxY, y );
		}

		if ( !any )
			return false;

		const int margin = 4;
		rect = new ParkRect(
			Math.Max( 0, minX - margin ),
			Math.Max( 0, minY - margin ),
			Math.Min( BaseMapWidth - 1, maxX + margin ),
			Math.Min( BaseMapHeight - 1, maxY + margin ) );
		return true;
	}

	private static AColor HoardingPreviewTileColor( int x, int y, byte value, byte[]? baseMapTiles, ParkRect? boundary, IReadOnlyList<Point> polygonPoints )
	{
		bool hasPolygon = polygonPoints.Count >= 3;
		bool inside = hasPolygon && IsPointInsidePolygon( polygonPoints, x + 0.5, y + 0.5 );
		AColor baseColor = baseMapTiles != null
			? MapTileColor( value, x, y, boundary )
			: AColor.Parse( "#1A1A1A" );

		if ( !hasPolygon )
			return baseColor;

		return inside
			? BlendColor( baseColor, AColor.Parse( "#4C8C4A" ), 0.28 )
			: BlendColor( baseColor, AColor.Parse( "#8C3B3B" ), 0.58 );
	}

	private static AColor HoardingsMapComparisonTileColor(
		int x,
		int y,
		byte value,
		byte[]? baseMapTiles,
		ParkRect? boundary,
		IReadOnlyList<Point> polygonPoints,
		byte[] hoardingsMapData )
	{
		AColor baseColor = baseMapTiles != null
			? MapTileColor( value, x, y, boundary )
			: AColor.Parse( "#1A1A1A" );

		if ( hoardingsMapData.Length < BaseMapWidth * BaseMapHeight )
			return baseColor;

		bool hasPolygon = polygonPoints.Count >= 3;
		bool samInside = hasPolygon && IsPointInsidePolygon( polygonPoints, x + 0.5, y + 0.5 );
		byte mapValue = hoardingsMapData[y * BaseMapWidth + x];
		bool mapZero = mapValue == 0;
		bool disagreement = hasPolygon && (mapZero != samInside);

		if ( disagreement )
			return BlendColor( baseColor, AColor.Parse( "#C78D2A" ), 0.72 );

		return mapZero
			? BlendColor( baseColor, AColor.Parse( "#4C8C4A" ), 0.28 )
			: BlendColor( baseColor, AColor.Parse( "#8C3B3B" ), 0.58 );
	}

	private static AColor BlendColor( AColor baseColor, AColor overlay, double overlayAmount )
	{
		double t = Math.Clamp( overlayAmount, 0.0, 1.0 );
		byte Mix( byte a, byte b ) => (byte)Math.Clamp( (int)Math.Round( a * (1.0 - t) + b * t ), 0, 255 );
		return AColor.FromRgb(
			Mix( baseColor.R, overlay.R ),
			Mix( baseColor.G, overlay.G ),
			Mix( baseColor.B, overlay.B ) );
	}

	private static bool IsPointInsidePolygon( IReadOnlyList<Point> polygon, double x, double y )
	{
		bool inside = false;
		for ( int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++ )
		{
			double xi = polygon[i].X;
			double yi = polygon[i].Y;
			double xj = polygon[j].X;
			double yj = polygon[j].Y;
			bool intersects = (yi > y) != (yj > y) &&
			                  x < (xj - xi) * (y - yi) / Math.Max( 0.000001, yj - yi ) + xi;
			if ( intersects )
				inside = !inside;
		}

		return inside;
	}

	private static Control BuildHoardingClickGrid( IReadOnlyList<HoardingClickPreview> clicks )
	{
		var grid = new DataGrid
		{
			AutoGenerateColumns = false,
			IsReadOnly = true,
			GridLinesVisibility = DataGridGridLinesVisibility.All,
			HorizontalAlignment = HorizontalAlignment.Stretch,
			VerticalAlignment = VerticalAlignment.Stretch,
			MinHeight = 150,
			MaxHeight = 220,
			Margin = new Thickness( 12, 8, 12, 12 ),
			ItemsSource = clicks,
		};

		grid.Columns.Add( new DataGridTextColumn
		{
			Header = "#",
			Binding = new Avalonia.Data.Binding( "Index" ),
			Width = DataGridLength.Auto,
		} );
		grid.Columns.Add( new DataGridTextColumn
		{
			Header = "Raw X",
			Binding = new Avalonia.Data.Binding( "RawX" ),
			Width = DataGridLength.Auto,
		} );
		grid.Columns.Add( new DataGridTextColumn
		{
			Header = "Raw Y",
			Binding = new Avalonia.Data.Binding( "RawY" ),
			Width = DataGridLength.Auto,
		} );
		grid.Columns.Add( new DataGridTextColumn
		{
			Header = "Map X",
			Binding = new Avalonia.Data.Binding( "MapX" ),
			Width = DataGridLength.Auto,
		} );
		grid.Columns.Add( new DataGridTextColumn
		{
			Header = "Map Y",
			Binding = new Avalonia.Data.Binding( "MapY" ),
			Width = DataGridLength.Auto,
		} );

		return grid;
	}

	private static readonly Regex SamKeyValueSplitter = new( "\\s+", RegexOptions.Compiled );

	private List<SamFlatEntry> ParseSamFlat( string text )
	{
		var lines = text.Replace( "\r\n", "\n" ).Split( '\n' ).Select( l => l.TrimEnd() ).ToArray();
		var entries = new List<SamFlatEntry>();

		for ( int i = 0; i < lines.Length; i++ )
		{
			var line = lines[i].Trim();

			if ( string.IsNullOrEmpty( line ) || line.StartsWith( '#' ) )
				continue;

			if ( line == "---" )
			{
				// Skip block contents for now
				while ( i < lines.Length && lines[i].Trim() != "---" )
					i++;
				continue;
			}

			var parts = SamKeyValueSplitter.Split( line, 2 );
			if ( parts.Length >= 1 )
			{
				var key = parts[0].Trim();
				var value = parts.Length > 1 ? parts[1].Trim() : "";
				if ( key.Length > 0 )
				{
					var keyParts = key.Split( '.' );
					var indent = new string( ' ', Math.Max( 0, keyParts.Length - 1 ) * 2 );
					var indentedKey = indent + keyParts.Last();
					entries.Add( new SamFlatEntry { Key = indentedKey, Value = value } );
				}
			}
		}

		return entries;
	}

	private List<SamTreeNode> ParseSamTree( string text )
	{
		var root = new List<SamTreeNode>();
		var index = new Dictionary<string, SamTreeNode>( StringComparer.OrdinalIgnoreCase );
		var lines = text.Replace( "\r\n", "\n" ).Split( '\n' ).Select( l => l.TrimEnd() ).ToArray();

		for ( int i = 0; i < lines.Length; i++ )
		{
			var line = lines[i].Trim();
			if ( string.IsNullOrEmpty( line ) || line.StartsWith( '#' ) )
				continue;

			if ( line == "---" )
			{
				while ( i + 1 < lines.Length && lines[i + 1].Trim() != "---" )
					i++;
				continue;
			}

			var parts = SamKeyValueSplitter.Split( line, 2 );
			var key = parts[0].Trim();
			var value = parts.Length > 1 ? parts[1].Trim() : "";
			if ( key.Length == 0 )
				continue;

			var keyParts = key.Split( '.', StringSplitOptions.RemoveEmptyEntries );
			if ( keyParts.Length == 0 )
				continue;

			string currentPath = "";
			List<SamTreeNode> currentChildren = root;
			SamTreeNode? currentNode = null;

			for ( int partIndex = 0; partIndex < keyParts.Length; partIndex++ )
			{
				string segment = keyParts[partIndex];
				currentPath = currentPath.Length == 0 ? segment : $"{currentPath}.{segment}";
				if ( !index.TryGetValue( currentPath, out var node ) )
				{
					node = new SamTreeNode
					{
						Label = segment,
					};
					index[currentPath] = node;
					currentChildren.Add( node );
				}

				currentNode = node;
				currentChildren = node.Children;
			}

			if ( currentNode != null )
			{
				currentNode.Value = value;
				currentNode.IsLeaf = true;
			}
		}

		return root;
	}

	private TreeViewItem BuildSamTreeItem( SamTreeNode node )
	{
		var header = new Grid
		{
			ColumnDefinitions = new ColumnDefinitions( "2*,3*" ),
		};
		header.Children.Add( new TextBlock
		{
			Text = node.Label,
			FontFamily = "Monospace",
			Foreground = node.IsLeaf ? Brushes.Gainsboro : Brushes.LightSkyBlue,
		} );
		var valueBlock = new TextBlock
		{
			Text = node.Value,
			FontFamily = "Monospace",
			Foreground = Brushes.Gainsboro,
			TextWrapping = TextWrapping.Wrap,
		};
		Grid.SetColumn( valueBlock, 1 );
		header.Children.Add( valueBlock );

		var item = new TreeViewItem
		{
			Header = header,
			IsExpanded = true,
		};

		if ( node.Children.Count > 0 )
			item.ItemsSource = node.Children.Select( BuildSamTreeItem ).ToArray();

		return item;
	}

	private void ShowStringFilePreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new StringFile( stream );

			var root = new Grid
			{
				RowDefinitions = new RowDefinitions("Auto, *"),
				Margin = new Thickness( 12 ),
			};

			var label = new TextBlock
			{
				Text = $"{name} ({file.Entries.Length} entries)",
				FontWeight = FontWeight.Bold,
			};
			Grid.SetRow( label, 0 );
			root.Children.Add( label );

			var dataGrid = new DataGrid
			{
				AutoGenerateColumns = false,
				IsReadOnly = true,
				GridLinesVisibility = DataGridGridLinesVisibility.All,
				HorizontalAlignment = HorizontalAlignment.Stretch,
				VerticalAlignment = VerticalAlignment.Stretch,
				MinHeight = 180,
			};

			var entries = new List<StrEntryViewModel>();
			for ( int i = 0; i < file.Entries.Length; i++ )
			{
				entries.Add( new StrEntryViewModel
				{
					Index = i,
					Text = file.Entries[i],
				} );
			}

			dataGrid.ItemsSource = entries;

			var indexColumn = new DataGridTextColumn
			{
				Header = "Index",
				Binding = new Avalonia.Data.Binding( "Index" ),
				Width = DataGridLength.Auto,
			};
			dataGrid.Columns.Add( indexColumn );

			var textColumn = new DataGridTextColumn
			{
				Header = "Text",
				Binding = new Avalonia.Data.Binding( "Text" ),
				Width = new DataGridLength( 1, DataGridLengthUnitType.Star ),
			};
			dataGrid.Columns.Add( textColumn );

			Grid.SetRow( dataGrid, 1 );
			root.Children.Add( dataGrid );

			PreviewArea.Content = root;
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[STR preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowSgnPreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = SgnFile.Parse( stream );
			var sb = new StringBuilder();
			sb.AppendLine( name );
			sb.AppendLine( $"Magic: 0x{file.Header.Magic:X2}" );
			sb.AppendLine( $"Reserved: 0x{file.Header.Reserved:X8}" );
			sb.AppendLine( $"Dimensions: {file.Header.Width}x{file.Header.Height}" );
			sb.AppendLine( $"Header font: {file.Header.FontName}" );
			sb.AppendLine( $"Header font file: {file.Header.FontFilename}" );
			sb.AppendLine( $"Valid records: {file.Records.Count}" );
			sb.AppendLine();

			if ( file.Records.Count == 0 )
			{
				sb.AppendLine( "No valid records were detected." );
				SetTextPreview( sb.ToString() );
				return;
			}

			sb.AppendLine( "Records:" );
			for ( int i = 0; i < Math.Min( file.Records.Count, 8 ); i++ )
			{
				var record = file.Records[i];
				sb.AppendLine(
					$"{i,2}: width={record.Width} offset=({record.OffsetX}, {record.OffsetY}, {record.OffsetZ}) " +
					$"font={DisplayOrPlaceholder( record.FontName )} file={DisplayOrPlaceholder( record.FontFilename )} " +
					$"texture_bytes={record.TextureData.Length}" );
			}

			if ( file.Records.Count > 8 )
				sb.AppendLine( $"... {file.Records.Count - 8} more record(s)" );

			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[SGN preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowMapPreview( byte[] data, string name )
	{
		try
		{
			if ( data.Length >= 4 && data[0] == 0x01 && data[1] == 0x2C && data[2] == 0x61 && data[3] == 0xE9 )
			{
				ShowSoundCatBankPreview( data, name );
				return;
			}

			if ( data.Length >= 4 && data[0] == 0x00 && data[1] == 0x2C && data[2] == 0x61 && data[3] == 0xE9 )
			{
				ShowSoundCatSfxPreview( data, name );
				return;
			}

			ShowTerrainMapPreview( data, name );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[MAP preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowSoundCatBankPreview( byte[] data, string name )
	{
		using var stream = new MemoryStream( data, writable: false );
		var file = new SoundCatBankFile( stream );
		var sb = new StringBuilder();
		sb.AppendLine( $"{name} ({file.Entries.Length} bank entries)" );
		sb.AppendLine( $"Valid checksum: {file.IsValid}" );
		sb.AppendLine();
		for ( int i = 0; i < file.Entries.Length; i++ )
			sb.AppendLine( $"{i,3}: {file.Entries[i].ArchivePath}" );
		SetTextPreview( sb.ToString() );
	}

	private void ShowSoundCatSfxPreview( byte[] data, string name )
	{
		using var stream = new MemoryStream( data, writable: false );
		var file = new SoundCatSfxFile( stream );
		var sb = new StringBuilder();
		sb.AppendLine( $"{name} ({file.Entries.Length} SFX entries)" );
		sb.AppendLine( $"Valid checksum: {file.IsValid}" );
		sb.AppendLine();
		for ( int i = 0; i < file.Entries.Length; i++ )
		{
			var entry = file.Entries[i];
			sb.AppendLine( $"{i,3}: min={entry.MinDistance:0.##} max={entry.MaxDistance:0.##} scale={entry.Scale:0.##} refs=[{string.Join( ", ", entry.SoundIndices )}]" );
		}
		SetTextPreview( sb.ToString() );
	}

	private void ShowLocaleTextPreview( byte[] data, string name, string? sourcePath )
	{
		try
		{
			if ( data.Length % 2 != 0 )
			{
				SetTextPreview( $"[Locale text preview error: odd byte count in {name}]\n\n{BuildHexDump( data )}" );
				return;
			}

			var codeUnits = new ushort[data.Length / 2];
			for ( int i = 0; i < codeUnits.Length; i++ )
				codeUnits[i] = BitConverter.ToUInt16( data, i * 2 );

			var rawText = Encoding.Unicode.GetString( data );
			var rawLines = rawText.Replace( "\r\n", "\n" ).Split( '\n' );
			var codeLines = SplitLocaleCodeLines( codeUnits );
			string? pathLabel = sourcePath;
			if ( string.IsNullOrWhiteSpace( pathLabel ) )
				pathLabel = name;
			else
				pathLabel = pathLabel.Replace( '\\', '/' );
			var sb = new StringBuilder();
			sb.AppendLine( $"{name} ({pathLabel})" );
			sb.AppendLine( "Encoding: UTF-16LE locale text" );
			sb.AppendLine( $"Lines: {codeLines.Count}" );
			sb.AppendLine();

			for ( int i = 0; i < codeLines.Count; i++ )
			{
				var codeLine = codeLines[i];
				string rawLine = i < rawLines.Length ? rawLines[i].Replace( "\r", "" ) : string.Empty;
				string mappedLine = DecodeLocaleMultibyteLine( codeLine );

				sb.AppendLine( $"{i + 1,4}: raw   {rawLine}" );
				sb.AppendLine( $"      mb    {mappedLine}" );
				sb.AppendLine( $"      codes {string.Join( " ", codeLine.Select( value => $"{value:X4}" ) )}" );
			}

			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[Locale text preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowBf4Preview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new BF4File( stream );
			var sb = new StringBuilder();
			sb.AppendLine( name );
			sb.AppendLine( $"Magic: {file.Magic}" );
			sb.AppendLine( $"Max glyph size: {file.MaxWidth}x{file.MaxHeight}" );
			sb.AppendLine( $"Glyph offsets: {file.Offsets.Count}" );
			sb.AppendLine( $"Parsed glyphs: {file.Glyphs.Count}" );
			sb.AppendLine();
			sb.AppendLine( "Glyphs:" );

			for ( int i = 0; i < Math.Min( file.Glyphs.Count, 96 ); i++ )
			{
				var glyph = file.Glyphs[i];
				sb.AppendLine(
					$"{i,3}: char=U+{glyph.CharacterCode:X4} {FormatGlyphChar( glyph.CharacterCode ),-8} " +
					$"size={glyph.Width}x{glyph.Height} advance={glyph.Advance} " +
					$"offset=({glyph.OffsetX},{glyph.OffsetY}) data={glyph.BitmapData.Length} " +
					$"unk=[0x{glyph.Unknown0:X4}, 0x{glyph.Unknown1:X8}, 0x{glyph.Unknown2:X8}]" );
			}

			if ( file.Glyphs.Count > 96 )
				sb.AppendLine( $"... {file.Glyphs.Count - 96} more glyph(s)" );

			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[BF4 preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowRsePreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new RseFile( stream );
			var program = RseProgram.Decode( file, true );
			SetRseCodexEntries( name, program.Instructions );
			string identity = BuildInspectedByteIdentity( data, name );
			string disassemblyText = identity + "\n" + BuildRsePreviewText( file, program, name );

			var content = new StackPanel
			{
				Spacing = 0,
			};

			content.Children.Add( new SelectableTextBlock
			{
				Text = identity + "\n" + RseEvidenceScope,
				FontFamily = "Monospace",
				Foreground = Brushes.LightGoldenrodYellow,
				Margin = new Thickness( 0, 0, 0, 12 ),
			} );

			// ─── Header ───────────────────────────────────────────
			content.Children.Add( new TextBlock
			{
				Text = $"═ {name}",
				FontFamily = "Monospace",
				FontSize = 14,
				FontWeight = FontWeight.Bold,
				Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#61AFEF" ) ),
				Margin = new Thickness( 0, 0, 0, 8 ),
			} );

			if ( file.Strings.Length > 0 )
			{
				content.Children.Add( new TextBlock
				{
					Text = $"Script: \"{file.Strings[0]}\"",
					FontFamily = "Monospace",
					FontSize = 12,
					Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#98C379" ) ),
					Margin = new Thickness( 0, 0, 0, 8 ),
				} );
			}

			// ─── Memory layout ─────────────────────────────────────
			content.Children.Add( new TextBlock
			{
				Text = $"vars={file.VariableCount}  stack={file.StackSize}  limbo={file.LimboSize}  bounce={file.BounceSize}  walk={file.WalkSize}  words={file.Words.Length}",
				FontFamily = "Monospace",
				FontSize = 11,
				Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#888888" ) ),
				Margin = new Thickness( 0, 0, 0, 12 ),
			} );

			// ─── Variable Names ────────────────────────────────────
			if ( file.VariableNames.Length > 0 )
			{
				content.Children.Add( new TextBlock
				{
					Text = "Variables:",
					FontFamily = "Monospace",
					FontSize = 12,
					FontWeight = FontWeight.Bold,
					Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#E5C07B" ) ),
					Margin = new Thickness( 0, 0, 0, 4 ),
				} );

				for ( int i = 0; i < file.VariableNames.Length; i++ )
				{
					content.Children.Add( new TextBlock
					{
						Text = $"  [{i:D2}] {file.VariableNames[i]}",
						FontFamily = "Monospace",
						FontSize = 11,
						Foreground = Brushes.Gainsboro,
						Margin = new Thickness( 0, 0, 0, 2 ),
					} );
				}

				content.Children.Add( new TextBlock { Height = 12 } );
			}

			// ─── Disassembly ───────────────────────────────────────
			content.Children.Add( new TextBlock
			{
				Text = "Disassembly:",
				FontFamily = "Monospace",
				FontSize = 12,
				FontWeight = FontWeight.Bold,
				Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#E5C07B" ) ),
				Margin = new Thickness( 0, 0, 0, 6 ),
			} );

			foreach ( var instruction in program.Instructions )
			{
				var operands = instruction.Operands.Select( operand => FormatRseOperand( operand, file ) ).ToList();
				int opcode = (int)instruction.Opcode;
				string mnemonic = RseOpcodeInfo.GetName( opcode );
				string annotation = RseEventAnnotation( opcode, operands );

				var instructionPanel = new StackPanel
				{
					Orientation = Orientation.Horizontal,
					Spacing = 4,
					Margin = new Thickness( 0, 0, 0, 3 ),
				};

				// Offset
				instructionPanel.Children.Add( new TextBlock
				{
					Text = $"[{instruction.WordOffset:D4}]",
					FontFamily = "Monospace",
					FontSize = 11,
					Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#666666" ) ),
					MinWidth = 50,
				} );

				// Opcode/Mnemonic
				instructionPanel.Children.Add( new TextBlock
				{
					Text = mnemonic,
					FontFamily = "Monospace",
					FontSize = 11,
					FontWeight = FontWeight.SemiBold,
					Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#61AFEF" ) ),
					MinWidth = 120,
				} );

				// Operands
				if ( operands.Count > 0 )
				{
					var operandPanel = new StackPanel
					{
						Orientation = Orientation.Horizontal,
						Spacing = 2,
					};

					for ( int i = 0; i < operands.Count; i++ )
					{
						var op = operands[i];
						var color = op.StartsWith( "VAR[" ) ? "#E5C07B" :
									 op.StartsWith( "STR[" ) ? "#98C379" :
									 op.StartsWith( "ADDR[" ) ? "#C678DD" :
									 "#ABB2BF";

						operandPanel.Children.Add( new TextBlock
						{
							Text = op,
							FontFamily = "Monospace",
							FontSize = 11,
							Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( color ) ),
						} );

						if ( i < operands.Count - 1 )
							operandPanel.Children.Add( new TextBlock { Text = ",", Foreground = Brushes.Gray } );
					}

					instructionPanel.Children.Add( operandPanel );
				}

				content.Children.Add( instructionPanel );
				content.Children.Add( new SelectableTextBlock
				{
					Text = BuildRseRawOperands( file, instruction ),
					FontFamily = "Monospace",
					FontSize = 11,
					Foreground = Brushes.Gainsboro,
				} );
				if ( opcode is 7 or 28 or 95 or 96 )
					content.Children.Add( new TextBlock
					{
						Text = DescribeOpcode( instruction.Opcode ),
						MaxWidth = 850,
						TextWrapping = TextWrapping.Wrap,
						Foreground = Brushes.LightSkyBlue,
						Margin = new Thickness( 0, 2, 0, 8 ),
					} );

				// Annotation
				if ( annotation.Length > 0 )
				{
					content.Children.Add( new TextBlock
					{
						Text = $"    ; {annotation}",
						FontFamily = "Monospace",
						FontSize = 10,
						Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#7F8490" ) ),
						Margin = new Thickness( 0, 0, 0, 3 ),
					} );
				}
			}

			var copyButton = new Button
			{
				Content = "Copy",
				HorizontalAlignment = HorizontalAlignment.Right,
				Margin = new Thickness( 0, 0, 0, 8 ),
				Padding = new Thickness( 10, 4 ),
			};
			copyButton.Click += async (_, __) =>
			{
				var topLevel = TopLevel.GetTopLevel( this );
				if ( topLevel?.Clipboard == null )
				{
					StatusBar.Text = "Clipboard unavailable.";
					return;
				}

				await topLevel.Clipboard.SetTextAsync( disassemblyText );
				StatusBar.Text = $"Copied RSE disassembly: {name}";
			};

			var root = new DockPanel
			{
				Margin = new Thickness( 12 ),
				LastChildFill = true,
			};
			DockPanel.SetDock( copyButton, Dock.Top );
			root.Children.Add( copyButton );
			root.Children.Add( new ScrollViewer
			{
				Content = content,
				HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#1a1a1a" ) ),
			} );

			PreviewArea.Content = root;
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[RSE preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static string BuildRsePreviewText( RseFile file, RseProgram program, string name )
	{
		var sb = new StringBuilder();
		sb.AppendLine( RseEvidenceScope );
		sb.AppendLine( $"═ {name}" );

		if ( file.Strings.Length > 0 )
			sb.AppendLine( $"Script: \"{file.Strings[0]}\"" );

		sb.AppendLine( $"vars={file.VariableCount}  stack={file.StackSize}  limbo={file.LimboSize}  bounce={file.BounceSize}  walk={file.WalkSize}  words={file.Words.Length}" );
		sb.AppendLine();

		if ( file.VariableNames.Length > 0 )
		{
			sb.AppendLine( "Variables:" );
			for ( int i = 0; i < file.VariableNames.Length; i++ )
				sb.AppendLine( $"  [{i:D2}] {file.VariableNames[i]}" );
			sb.AppendLine();
		}

		sb.AppendLine( "Disassembly:" );
		foreach ( var instruction in program.Instructions )
		{
			var operands = instruction.Operands.Select( operand => FormatRseOperand( operand, file ) ).ToList();
			int opcode = (int)instruction.Opcode;
			string mnemonic = RseOpcodeInfo.GetName( opcode );
			string annotation = RseEventAnnotation( opcode, operands );
			sb.Append( $"[{instruction.WordOffset:D4}] {mnemonic}" );
			if ( operands.Count > 0 )
				sb.Append( $" {string.Join( ", ", operands )}" );
			sb.AppendLine();
			sb.AppendLine( BuildRseRawOperands( file, instruction ) );
			if ( opcode is 7 or 28 or 95 or 96 )
				sb.AppendLine( DescribeOpcode( instruction.Opcode ) );
			if ( annotation.Length > 0 )
				sb.AppendLine( $"    ; {annotation}" );
		}

		return sb.ToString();
	}

	private static string FormatRseOperand( RseOperand operand, RseFile file )
	{
		if ( operand.Kind == RseOperandKind.Variable )
		{
			int idx = operand.Value;
			string vname = idx >= 0 && idx < file.VariableNames.Length ? file.VariableNames[idx] : $"var{idx}";
			return $"VAR[{idx}:{vname}]";
		}
		int val = operand.Value;
		return operand.Kind switch
		{
			RseOperandKind.String => $"STR[{val}:\"{(val < file.Strings.Length ? file.Strings[val] : "?")}\" ]",
			RseOperandKind.Address => $"ADDR[{val}]",
			_ => val.ToString()
		};
	}

	private static string RseEventAnnotation( int opcode, System.Collections.Generic.List<string> operands )
	{
		// Annotate EVENT and ADDOBJ with known semantic meanings.
		// EVENT exclusively triggers positioned sounds via RSE_EVENT_Dispatch (006ad3c0).
		// eventType selects the sound category bank; param=spline node index; value=sound asset index.
		if ( opcode == 13 || opcode == 14 ) // EVENT / EVENT_EXT
		{
			if ( operands.Count < 3 ) return "";
			if ( !int.TryParse( operands[0], out int type ) ) return "";
			if ( !int.TryParse( operands[1], out int node ) ) return "";
			if ( !int.TryParse( operands[2], out int value ) ) return "";
			return type switch
			{
				1  => $"one-shot sound #{value} at node {node} (pool)",
				2  => $"looping sound #{value} at node {node} (pool, directional)",
				3  => $"sound #{value} at node {node} (cat_rides secondary)",
				4  => $"sound #{value} at node {node} (cat_ambient secondary)",
				5  => $"sound #{value} at node {node} (cat_rides primary)",
				6  => $"sound #{value} at node {node} (cat_kids)",
				7  => $"sound #{value} at node {node} (cat_staff)",
				8  => $"sound #{value} at node {node} (cat_ambient primary)",
				9  => $"sound #{value} at node {node} (cat_ui)",
				10 => $"sound #{value} at node {node} (entity bank)",
				_  => $"sound type={type} node={node} value={value}"
			};
		}
		if ( opcode == 8 ) // ADDOBJ
		{
			if ( operands.Count < 1 ) return "";
			if ( !int.TryParse( operands[0], out int type ) ) return "";
			return type switch
			{
				1  => "OBJ_PTCL / OBJ_SOUND_LOC_AMB",
				3  => "OBJ_SOUND_LOC_RID",
				5  => "OBJ_SOUND_GLO_RID",
				6  => "OBJ_SOUND_GLO_KID",
				7  => "OBJ_SOUND_GLO_STA",
				8  => "OBJ_SOUND_GLO_AMB",
				9  => "OBJ_SOUND_GLO_UI",
				11 => "OBJ_SOUND_GLO_BMP",
				_  => ""
			};
		}
		return "";
	}

	private void ShowHmpPreview( byte[] data, string name )
	{
		try
		{
			if ( IsNativeHmpCache( data ) )
			{
				SetTextPreview( BuildNativeHmpEvidenceText( data, name ) );
				return;
			}

			using var stream = new MemoryStream( data, writable: false );
			var file = new HmpFile( stream );
			var sb = new StringBuilder();
			sb.AppendLine( "Animation-oriented HmpFile branch — not the native terrain byte cache" );
			sb.AppendLine( BuildInspectedByteIdentity( data, name ) );
			sb.AppendLine( $"Objects: {file.NumObjects}" );
			sb.AppendLine( $"Moving parts: {file.NumMovingParts}" );
			sb.AppendLine( $"Total frames: {file.TotalFrames}" );
			sb.AppendLine( $"Idle steps: {file.IdleStepCount}" );
			sb.AppendLine( $"Transition steps: {file.TransitionStepCount}" );
			sb.AppendLine( $"Held steps: {file.HeldStepCount}" );
			sb.AppendLine( $"Bounds min: {file.BoundsMin}" );
			sb.AppendLine( $"Bounds max: {file.BoundsMax}" );
			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[HMP preview error: {ex.Message}]\n{BuildInspectedByteIdentity( data, name )}\nNo substitute cache generated.\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowTpwsPreview( byte[] data, string name, string? sourcePath = null )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new TpwsSaveFile( stream );
			string? parkKey = !string.IsNullOrWhiteSpace( file.InferredLevelKey )
				? file.InferredLevelKey
				: TryInferTpwsLevelKeyFromPath( sourcePath );

			var root = new StackPanel
			{
				Margin = new Thickness( 12 ),
				Spacing = 10,
			};

			var summary = new Grid { ColumnDefinitions = new ColumnDefinitions( "220,*" ) };
			int row = 0;
			AddInfoRow( summary, ref row, "File type", $"0x{file.FileType:X8}" );
			AddInfoRow( summary, ref row, "Version", file.FileVersion.ToString() );
			AddInfoRow( summary, ref row, "Online save", file.IsOnlineSave.ToString() );
			AddInfoRow( summary, ref row, "Park key", !string.IsNullOrWhiteSpace( parkKey ) ? parkKey! : "(unknown)" );
			AddInfoRow( summary, ref row, "Park label", !string.IsNullOrWhiteSpace( parkKey ) ? FormatTpwsLevelKey( parkKey! ) : "(unknown)" );
			AddInfoRow( summary, ref row, "Path tiles", file.PathTiles.Count.ToString() );
			AddInfoRow( summary, ref row, "Object pool offset", file.ObjectPoolOffset.ToString( "X" ) );
			AddInfoRow( summary, ref row, "Total object count", file.TotalObjectCount.ToString() );
			AddInfoRow( summary, ref row, "Secondary object count", file.SecondaryObjectCount.ToString() );
			AddInfoRow( summary, ref row, "Chunks", file.Chunks.Count.ToString() );
			AddInfoRow( summary, ref row, "Sync markers", file.Markers.Count.ToString() );
			AddInfoRow( summary, ref row, "ParkScriptVM magic", string.IsNullOrWhiteSpace( file.ParkScriptVm.InnerMagic ) ? "(none)" : file.ParkScriptVm.InnerMagic! );
			AddInfoRow( summary, ref row, "MessageCentre size", file.MessageCentre.DataLength > 0 ? $"0x{file.MessageCentre.DataLength:X}" : "(missing)" );
			AddInfoRow( summary, ref row, "GameSystem size", file.GameSystem.DataLength > 0 ? $"0x{file.GameSystem.DataLength:X}" : "(missing)" );
			AddInfoRow( summary, ref row, "ParStatus magic", string.IsNullOrWhiteSpace( file.ParStatus.InnerMagic ) ? "(none)" : file.ParStatus.InnerMagic! );
			AddInfoRow( summary, ref row, "ParStatus size", file.ParStatus.DataLength > 0 ? $"0x{file.ParStatus.DataLength:X}" : "(missing)" );
			AddInfoRow( summary, ref row, "Clock raw", file.Clock.RawValue.HasValue ? $"0x{file.Clock.RawValue.Value:X8} ({file.Clock.RawValue.Value})" : "(unparsed)" );
			root.Children.Add( summary );

			root.Children.Add( new TextBlock
			{
				Text = "Chunk summary",
				FontFamily = "Monospace",
				Foreground = Brushes.Gainsboro,
				FontSize = 14,
			} );

			var chunkSb = new StringBuilder();
			chunkSb.AppendLine( "name            data offset   data len   marker" );
			foreach ( var chunk in file.Chunks )
			{
				var markerText = chunk.MarkerOffset >= 0
					? $"{chunk.Marker}@0x{chunk.MarkerOffset:X}"
					: "(none)";
				var suffix = chunk.IncludesLeadingUnmarkedData ? " +leading-unmarked" : "";
				chunkSb.AppendLine(
					$"{chunk.Name,-14}  0x{chunk.DataOffset:X8}  0x{chunk.DataLength:X6}  {markerText}{suffix}" );
			}
			root.Children.Add( CreateMonospaceBlock( chunkSb.ToString() ) );

			root.Children.Add( new TextBlock
			{
				Text = "Decoded chunk probes",
				FontFamily = "Monospace",
				Foreground = Brushes.Gainsboro,
				FontSize = 14,
			} );

			var probeSb = new StringBuilder();
			probeSb.AppendLine( $"World path tiles: {file.World.PathTiles.Count}" );
			probeSb.AppendLine( $"World object pool offset: 0x{file.World.ObjectPoolOffset:X}" );
			probeSb.AppendLine( $"World includes leading unmarked data: {file.World.IncludesLeadingGActionRecData}" );
			probeSb.AppendLine( $"ParkScriptVM inner magic: {( string.IsNullOrWhiteSpace( file.ParkScriptVm.InnerMagic ) ? "(none)" : file.ParkScriptVm.InnerMagic )}" );
			if ( file.ParkScriptVm.HeaderDwords.Count > 0 )
			{
				probeSb.AppendLine( "ParkScriptVM header dwords:" );
				probeSb.AppendLine( string.Join( ", ", file.ParkScriptVm.HeaderDwords.Select( value => $"0x{value:X8}" ) ) );
			}
			probeSb.AppendLine( $"ParStatus inner magic: {( string.IsNullOrWhiteSpace( file.ParStatus.InnerMagic ) ? "(none)" : file.ParStatus.InnerMagic )}" );
			probeSb.AppendLine( $"ParStatus length: 0x{file.ParStatus.DataLength:X}" );
			if ( file.ParStatus.ProbeDwords.Count > 0 )
			{
				probeSb.AppendLine( "ParStatus probe dwords:" );
				probeSb.AppendLine( string.Join( ", ", file.ParStatus.ProbeDwords.Select( value => $"0x{value:X8}" ) ) );
				probeSb.AppendLine( "ParStatus first bytes:" );
				probeSb.AppendLine( BitConverter.ToString( file.ParStatus.LeadingBytes ) );
				probeSb.AppendLine( "ParStatus remains raw until objective/challenge fields are confirmed." );
			}
			if ( file.MessageCentre.HeaderDwords.Count > 0 )
			{
				probeSb.AppendLine( "MessageCentre header dwords:" );
				probeSb.AppendLine( string.Join( ", ", file.MessageCentre.HeaderDwords.Select( value => $"0x{value:X8}" ) ) );
			}
			probeSb.AppendLine( $"Clock raw value: {( file.Clock.RawValue.HasValue ? $"0x{file.Clock.RawValue.Value:X8}" : "(none)" )}" );
			if ( file.GameSystem.Dwords.Count > 0 )
			{
				probeSb.AppendLine( "GameSystem dwords:" );
				probeSb.AppendLine( string.Join( ", ", file.GameSystem.Dwords.Select( value => $"0x{value:X8}" ) ) );
			}
			if ( file.Camera.ProbeInts.Count > 0 )
			{
				probeSb.AppendLine( "Camera probe ints:" );
				probeSb.AppendLine( string.Join( ", ", file.Camera.ProbeInts.Select( value => $"0x{value:X8}" ) ) );
				probeSb.AppendLine( "Camera probe floats:" );
				probeSb.AppendLine( string.Join( ", ", file.Camera.ProbeFloats.Select( value => value.ToString( "F3" ) ) ) );
			}
			if ( file.Sound.AsciiPaths.Count > 0 )
			{
				probeSb.AppendLine( $"Sound inferred level: {( string.IsNullOrWhiteSpace( file.Sound.InferredLevelKey ) ? "(none)" : file.Sound.InferredLevelKey )}" );
				probeSb.AppendLine( "Sound paths:" );
				foreach ( var path in file.Sound.AsciiPaths.Take( 6 ) )
					probeSb.AppendLine( path );
			}
			root.Children.Add( CreateMonospaceBlock( probeSb.ToString() ) );

			if ( file.PathTiles.Count > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = "Path tile preview",
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
					FontSize = 14,
				} );
				root.Children.Add( new Image
				{
					Source = BuildPathTileBitmap( file.PathTiles ),
					Width = 256,
					Height = 256,
					Stretch = Stretch.Uniform,
					HorizontalAlignment = HorizontalAlignment.Left,
				} );
			}

			PreviewArea.Content = new ScrollViewer
			{
				Content = root,
				HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			};
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[TPWS preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static string? TryInferTpwsLevelKeyFromPath( string? sourcePath )
	{
		if ( string.IsNullOrWhiteSpace( sourcePath ) )
			return null;

		var parts = sourcePath.Replace( '\\', '/' ).Split( '/', StringSplitOptions.RemoveEmptyEntries );
		for ( int i = 0; i < parts.Length; i++ )
		{
			if ( !string.Equals( parts[i], "levels", StringComparison.OrdinalIgnoreCase ) &&
			     !string.Equals( parts[i], "save", StringComparison.OrdinalIgnoreCase ) )
				continue;

			if ( i + 1 >= parts.Length )
				continue;

			if ( string.Equals( parts[i], "save", StringComparison.OrdinalIgnoreCase ) && i + 3 < parts.Length && string.Equals( parts[i + 1], "users", StringComparison.OrdinalIgnoreCase ) )
				return parts[i + 3];

			return parts[i + 1];
		}

		return null;
	}

	private static string FormatTpwsLevelKey( string value )
	{
		if ( string.Equals( value, "wIntro", StringComparison.OrdinalIgnoreCase ) )
			return "W Intro";

		var chars = value
			.Select( (ch, index) => index > 0 && char.IsUpper( ch ) ? " " + ch : ch.ToString() );
		var spaced = string.Concat( chars );
		return char.ToUpperInvariant( spaced[0] ) + spaced[1..];
	}

	private void ShowGmsPreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new GmsFile( stream );

			var root = new StackPanel
			{
				Margin = new Thickness( 12 ),
				Spacing = 10,
			};

			var summary = new Grid { ColumnDefinitions = new ColumnDefinitions( "220,*" ) };
			int row = 0;
			AddInfoRow( summary, ref row, "Name", name );
			AddInfoRow( summary, ref row, "File type", "GMS save/meta container" );
			AddInfoRow( summary, ref row, "Size", $"{file.RawData.Length:N0} bytes" );
			AddInfoRow( summary, ref row, "First marker offset", file.FirstMarkerOffset >= 0 ? $"0x{file.FirstMarkerOffset:X}" : "(none)" );
			AddInfoRow( summary, ref row, "Header records", file.HeaderRecords.Count.ToString() );
			AddInfoRow( summary, ref row, "Known markers", file.Markers.Count.ToString() );
			AddInfoRow( summary, ref row, "Fixed sections", file.Sections.Count.ToString() );
			AddInfoRow( summary, ref row, "Shares held", file.CompanyShares.NumberOwned?.ToString() ?? "(unknown)" );
			AddInfoRow( summary, ref row, "Share percentage", file.CompanyShares.SharePercentage.HasValue ? $"{file.CompanyShares.SharePercentage}%" : "(unknown)" );
			AddInfoRow( summary, ref row, "Company", string.IsNullOrWhiteSpace( file.CompanyShares.CompanyName ) ? "(unknown)" : file.CompanyShares.CompanyName! );
			AddInfoRow( summary, ref row, "Share value", file.CompanyShares.CurrentValue.HasValue ? $"${file.CompanyShares.CurrentValue.Value:0.##}" : "(unknown)" );
			AddInfoRow( summary, ref row, "Portfolio value", file.CompanyShares.PortfolioValue.HasValue ? $"${file.CompanyShares.PortfolioValue.Value:0.##}" : "(unknown)" );
			AddInfoRow( summary, ref row, "ASCII strings", file.AsciiStrings.Count.ToString() );
			root.Children.Add( summary );

			root.Children.Add( new TextBlock
			{
				Text = "Confirmed DTOT share data",
				FontFamily = "Monospace",
				Foreground = Brushes.Gainsboro,
				FontSize = 14,
			} );

			var sharesSb = new StringBuilder();
			sharesSb.AppendLine( $"DTOT offset: 0x{file.CompanyShares.SectionOffset:X}" );
			sharesSb.AppendLine( $"DTOT length: 0x{file.CompanyShares.SectionLength:X}" );
			sharesSb.AppendLine( $"Shares held: {file.CompanyShares.NumberOwned?.ToString() ?? "(unknown)"}" );
			sharesSb.AppendLine( $"Share percentage: {( file.CompanyShares.SharePercentage.HasValue ? $"{file.CompanyShares.SharePercentage}%" : "(unknown)" )}" );
			sharesSb.AppendLine( $"Company: {( string.IsNullOrWhiteSpace( file.CompanyShares.CompanyName ) ? "(unknown)" : file.CompanyShares.CompanyName )}" );
			sharesSb.AppendLine( $"Share value: {( file.CompanyShares.CurrentValue.HasValue ? $"${file.CompanyShares.CurrentValue.Value:0.##}" : "(unknown)" )}" );
			sharesSb.AppendLine( $"Portfolio value: {( file.CompanyShares.PortfolioValue.HasValue ? $"${file.CompanyShares.PortfolioValue.Value:0.##}" : "(unknown)" )}" );
			sharesSb.AppendLine( "DTOT raw DWORDs:" );
			if ( file.CompanyShares.RawDwords.Count > 0 )
				sharesSb.AppendLine( string.Join( ", ", file.CompanyShares.RawDwords.Select( value => $"0x{value:X8}" ) ) );
			root.Children.Add( CreateMonospaceBlock( sharesSb.ToString() ) );

			root.Children.Add( new TextBlock
			{
				Text = "RAHS raw data",
				FontFamily = "Monospace",
				Foreground = Brushes.Gainsboro,
				FontSize = 14,
			} );

			var rahsSb = new StringBuilder();
			rahsSb.AppendLine( $"RAHS offset: 0x{file.Rahs.SectionOffset:X}" );
			rahsSb.AppendLine( $"RAHS length: 0x{file.Rahs.SectionLength:X}" );
			rahsSb.AppendLine( $"Entry count: {( file.Rahs.EntryCount.HasValue ? file.Rahs.EntryCount.Value.ToString() : "(unknown)" )}" );
			rahsSb.AppendLine( "RAHS fields remain raw until their semantics are confirmed." );
			if ( file.Rahs.RawWords.Count > 0 )
			{
				rahsSb.AppendLine( "Words:" );
				rahsSb.AppendLine( string.Join( ", ", file.Rahs.RawWords.Select( value => value.ToString() ) ) );
			}
			root.Children.Add( CreateMonospaceBlock( rahsSb.ToString() ) );

			if ( file.Markers.Count > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = "Known markers",
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
					FontSize = 14,
				} );

				var markerText = string.Join(
					Environment.NewLine,
					file.Markers.Select( marker => $"0x{marker.Offset:X4}  {marker.Name}" ) );
				root.Children.Add( CreateMonospaceBlock( markerText ) );
			}

			if ( file.Sections.Count > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = "Fixed sections",
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
					FontSize = 14,
				} );

				var sectionText = string.Join(
					Environment.NewLine,
					file.Sections.Select( section => $"0x{section.Offset:X4}  0x{section.Length:X4}  {section.Name}" ) );
				root.Children.Add( CreateMonospaceBlock( sectionText ) );
			}

			var displayStrings = file.AsciiStrings
				.Where( entry => entry.Text.All( ch => char.IsLetterOrDigit( ch ) || ch == '_' || ch == '-' ) )
				.Take( 24 )
				.ToArray();
			if ( displayStrings.Length > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = "ASCII strings",
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
					FontSize = 14,
				} );

				var stringText = string.Join(
					Environment.NewLine,
					displayStrings.Select( entry => $"0x{entry.Offset:X4}  {entry.Text}" ) );
				root.Children.Add( CreateMonospaceBlock( stringText ) );
			}

			var interestingRecords = file.HeaderRecords
				.Where( record => !record.IsAllZero )
				.Take( 24 )
				.ToArray();
			if ( interestingRecords.Length > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = "Header record preview",
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
					FontSize = 14,
				} );

				var recordSb = new StringBuilder();
				recordSb.AppendLine( "offset    u32[0]      u32[1]      u32[2]      u32[3]" );
				foreach ( var record in interestingRecords )
				{
					recordSb.AppendLine(
						$"0x{record.Offset:X4}  0x{record.Value0:X8}  0x{record.Value1:X8}  0x{record.Value2:X8}  0x{record.Value3:X8}" );
				}

				root.Children.Add( CreateMonospaceBlock( recordSb.ToString() ) );
			}

			root.Children.Add( new TextBlock
			{
				Text = "Hex preview",
				FontFamily = "Monospace",
				Foreground = Brushes.Gainsboro,
				FontSize = 14,
			} );
			root.Children.Add( CreateMonospaceBlock( BuildHexDump( data ) ) );

			PreviewArea.Content = new ScrollViewer
			{
				Content = root,
				HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			};
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[GMS preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static TextBox CreateMonospaceBlock( string text )
	{
		return new TextBox
		{
			Text = text,
			IsReadOnly = true,
			FontFamily = "Monospace",
			TextWrapping = TextWrapping.NoWrap,
			AcceptsReturn = true,
			AcceptsTab = true,
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#101010" ) ),
			Foreground = Brushes.Gainsboro,
			BorderThickness = new Thickness( 0 ),
			Padding = new Thickness( 12 ),
		};
	}

	private void ShowSdtPreview( byte[] data, string? sourcePath )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var archive = new SdtArchive( stream );

			var root = new DockPanel
			{
				Margin = new Thickness( 12 ),
				LastChildFill = true,
			};
			bool showSpeechMetadata = IsSpeechArchive( sourcePath );

			var exportAll = new Button
			{
				Content = "Export all tracks…",
				HorizontalAlignment = HorizontalAlignment.Left,
				Margin = new Thickness( 0, 0, 0, 10 ),
			};
			exportAll.Click += async (_, __) => await SdtExportAllTracks( archive );
			DockPanel.SetDock( exportAll, Dock.Top );
			root.Children.Add( exportAll );

			var dataGrid = new DataGrid
			{
				AutoGenerateColumns = false,
				IsReadOnly = true,
				GridLinesVisibility = DataGridGridLinesVisibility.All,
				HorizontalAlignment = HorizontalAlignment.Stretch,
				VerticalAlignment = VerticalAlignment.Stretch,
				MinHeight = 180,
			};

			Regex digits = new( @"\d+", RegexOptions.Compiled | RegexOptions.CultureInvariant );
			string PadNumbers( string s ) => s == null ? "" : digits.Replace( s, m => m.Value.PadLeft( 10, '0' ) );

			var tracks = new List<SdtTrackViewModel>();
			foreach ( var track in archive.soundFiles
				.OrderBy( t => PadNumbers( t.Name ), StringComparer.OrdinalIgnoreCase )
				.ThenBy( t => t.Name ?? "", StringComparer.OrdinalIgnoreCase ) )
			{
				SpeechTrackCatalog.TryGet( track.Name, out var info );
				var vm = new SdtTrackViewModel
				{
					Name = track.Name ?? "",
					Speaker = showSpeechMetadata ? info.Speaker : null,
					Description = showSpeechMetadata ? info.Description : null,
					Category = showSpeechMetadata ? info.Category : null,
					Type = track.SoundType.ToString(),
					Bytes = $"{track.SoundData.Length:N0}",
					SoundFile = track,
				};
				tracks.Add( vm );
			}

			dataGrid.ItemsSource = tracks;

			var nameColumn = new DataGridTextColumn
			{
				Header = "Track",
				Binding = new Avalonia.Data.Binding( "Name" ),
				Width = new DataGridLength( 2.1, DataGridLengthUnitType.Star ),
			};
			dataGrid.Columns.Add( nameColumn );

			if ( showSpeechMetadata )
			{
				var speakerColumn = new DataGridTextColumn
				{
					Header = "Speaker",
					Binding = new Avalonia.Data.Binding( "Speaker" ),
					Width = new DataGridLength( 1.2, DataGridLengthUnitType.Star ),
				};
				dataGrid.Columns.Add( speakerColumn );

				var descriptionColumn = new DataGridTextColumn
				{
					Header = "Description",
					Binding = new Avalonia.Data.Binding( "Description" ),
					Width = new DataGridLength( 3.4, DataGridLengthUnitType.Star ),
				};
				dataGrid.Columns.Add( descriptionColumn );

				var categoryColumn = new DataGridTextColumn
				{
					Header = "Category",
					Binding = new Avalonia.Data.Binding( "Category" ),
					Width = new DataGridLength( 1.1, DataGridLengthUnitType.Star ),
				};
				dataGrid.Columns.Add( categoryColumn );
			}

			var typeColumn = new DataGridTextColumn
			{
				Header = "Type",
				Binding = new Avalonia.Data.Binding( "Type" ),
				Width = DataGridLength.Auto,
			};
			dataGrid.Columns.Add( typeColumn );

			var bytesColumn = new DataGridTextColumn
			{
				Header = "Bytes",
				Binding = new Avalonia.Data.Binding( "Bytes" ),
				Width = DataGridLength.Auto,
			};
			dataGrid.Columns.Add( bytesColumn );

			var playColumn = new DataGridTemplateColumn
			{
				Header = "",
				Width = DataGridLength.Auto,
			};
			playColumn.CellTemplate = new FuncDataTemplate<SdtTrackViewModel>( (vm, _) =>
			{
				var playButton = new Button
				{
					Content = "Play",
					Margin = new Thickness( 0, 2, 6, 2 ),
				};
				playButton.Click += async (_, __) => await SdtPlayTrack( vm.SoundFile );
				return playButton;
			} );
			dataGrid.Columns.Add( playColumn );

			var exportColumn = new DataGridTemplateColumn
			{
				Header = "",
				Width = DataGridLength.Auto,
			};
			exportColumn.CellTemplate = new FuncDataTemplate<SdtTrackViewModel>( (vm, _) =>
			{
				var exportButton = new Button
				{
					Content = "Export…",
					Margin = new Thickness( 0, 2, 0, 2 ),
				};
				exportButton.Click += async (_, __) => await SdtExportTrack( vm.SoundFile );
				return exportButton;
			} );
			dataGrid.Columns.Add( exportColumn );

			root.Children.Add( dataGrid );
			PreviewArea.Content = root;
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[SDT preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static bool IsSpeechArchive( string? sourcePath )
	{
		if ( string.IsNullOrWhiteSpace( sourcePath ) )
			return false;

		var normalized = sourcePath
			.Replace( '\\', '/' )
			.ToLowerInvariant();
		return normalized.EndsWith( "speechhd.sdt", StringComparison.Ordinal )
			&& normalized.Contains( "speech", StringComparison.Ordinal );
	}

	private void ShowBfmuPreview( byte[] data )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var reader = new BFMUReader( stream );
			var chars = reader.CharacterArray();
			var sb = new StringBuilder();
			sb.AppendLine( $"Character count: {chars.Count}" );
			sb.AppendLine();
			for ( int i = 0; i < chars.Count; i++ )
				sb.AppendLine( $"{i + 1,4}: U+{(int)chars[i]:X4} '{chars[i]}'" );
			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[BFMU preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowBfumPreview( byte[] data )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var reader = new BFUMReader( stream );
			var chars = reader.CharacterArray();
			var sb = new StringBuilder();
			sb.AppendLine( $"Encoding marker: 0x{reader.EncodingMarker:X4}" );
			sb.AppendLine( $"Character count: {reader.CharacterCount}" );
			sb.AppendLine();
			for ( int i = 0; i < chars.Count; i++ )
				sb.AppendLine( $"{i,4}: U+{(int)chars[i]:X4} '{chars[i]}'" );
			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[BFUM preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static bool IsLocaleTextFile( string? path )
	{
		if ( string.IsNullOrWhiteSpace( path ) )
			return false;

		var normalized = path.Replace( '\\', '/' );
		return normalized.IndexOf( "/Language/", StringComparison.OrdinalIgnoreCase ) >= 0
			&& normalized.EndsWith( ".txt", StringComparison.OrdinalIgnoreCase );
	}

	private static List<List<ushort>> SplitLocaleCodeLines( IReadOnlyList<ushort> codeUnits )
	{
		var lines = new List<List<ushort>>();
		var current = new List<ushort>();
		foreach ( var value in codeUnits )
		{
			if ( value == 0x000D )
				continue;

			if ( value == 0x000A )
			{
				lines.Add( current );
				current = new List<ushort>();
				continue;
			}

			current.Add( value );
		}

		if ( current.Count > 0 || lines.Count == 0 )
			lines.Add( current );

		return lines;
	}

	private static string DecodeLocaleMultibyteLine( IEnumerable<ushort> codeLine )
	{
		var sb = new StringBuilder();
		foreach ( var value in codeLine )
		{
			if ( ( value & 0xFF00 ) != 0xFF00 )
			{
				sb.Append( value is >= 32 and < 127 ? (char)value : '?' );
				continue;
			}

			byte code = (byte)( value & 0x00FF );
			if ( LocaleMultibyteTable.Value.TryGetValue( code, out var mapped ) )
				sb.Append( char.IsControl( mapped ) ? '?' : mapped );
			else
				sb.Append( '?' );
		}

		return sb.ToString();
	}

	private static IReadOnlyDictionary<byte, char> BuildLocaleMultibyteTable()
	{
		var map = new Dictionary<byte, char>();
		try
		{
			var data = OpenTP.GameFolders.DefaultDataDirectory( OpenTP.GameTitle.Inc )
				?? OpenTP.GameFolders.DefaultDataDirectory( OpenTP.GameTitle.World );
			string path = data == null ? "" : OpenTP.GameFolders.Resolve( data, "Language/French/MBToUni.dat" );
			if ( !File.Exists( path ) )
				return map;

			using var stream = File.OpenRead( path );
			var reader = new BFMUReader( stream );
			var chars = reader.CharacterArray();
			for ( int i = 0; i < chars.Count && i < 255; i++ )
				map[(byte)( i + 1 )] = chars[i];
		}
		catch
		{
			return map;
		}

		return map;
	}

	private static string FormatGlyphChar( ushort charCode )
	{
		char ch = (char)charCode;
		return char.IsControl( ch ) || char.IsWhiteSpace( ch ) && ch != ' '
			? $"'{GetEscapedChar( ch )}'"
			: $"'{ch}'";
	}

	private static string GetEscapedChar( char ch ) => ch switch
	{
		'\r' => "\\r",
		'\n' => "\\n",
		'\t' => "\\t",
		_ => $"\\u{(int)ch:X4}"
	};
}
