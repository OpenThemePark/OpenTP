using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AColor = Avalonia.Media.Color;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	private const int BaseMapWidth = 128;
	private const int BaseMapHeight = 128;
	private const int BaseMapHeaderSize = 0x44;
	private const int LndPaletteOffset = 0x14;
	private const int LndBodyOffset = 0x414;

	private void ShowTerrainMapPreview( byte[] data, string name )
	{
		try
		{
			if ( !TryGetBaseMapTiles( data, out var tiles, out var sourceDescription ) )
			{
				SetTextPreview( BuildHexDump( data ) );
				return;
			}

			var counts = CountBytes( tiles );
			var boundary = FindBoundaryRect( tiles );
			var displayRect = boundary ?? new ParkRect( 0, 0, BaseMapWidth - 1, BaseMapHeight - 1 );

			var layout = new DockPanel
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
				Text = $"{name} - TP2M park/build mask ({sourceDescription})",
				Foreground = Brushes.Gainsboro,
				FontFamily = "Monospace",
				FontSize = 14,
			} );
			header.Children.Add( new TextBlock
			{
				Text = boundary is { } rect
					? $"Boundary rectangle: x={rect.X0}..{rect.X1}, y={rect.Y0}..{rect.Y1} ({rect.Width} x {rect.Height}). Tile data at 0x{BaseMapHeaderSize:X}."
					: $"No boundary rectangle found. Tile data at 0x{BaseMapHeaderSize:X}.",
				Foreground = Brushes.Gray,
				FontFamily = "Monospace",
			} );
			header.Children.Add( new TextBlock
			{
				Text = $"Parsed grid: exactly {BaseMapWidth}x{BaseMapHeight} ({BaseMapWidth * BaseMapHeight:N0}) tile bytes; TP2M header and END trailer bytes are not interpreted as tiles.",
				Foreground = Brushes.Gray,
				FontFamily = "Monospace",
			} );
			header.Children.Add( new TextBlock
			{
				Text = $"Viewport: park boundary crop x={displayRect.X0}..{displayRect.X1}, y={displayRect.Y0}..{displayRect.Y1}; origin shown as game coords with (0,0) at bottom-left.",
				Foreground = Brushes.Gray,
				FontFamily = "Monospace",
			} );
			header.Children.Add( new TextBlock
			{
				Text = "Interpretation: base.map tells the park/build mask and blocked/render classes; it does not name the terrain texture family. The family list comes from base.MD2 materials/texture frames.",
				Foreground = Brushes.Gray,
				TextWrapping = TextWrapping.Wrap,
			} );
			DockPanel.SetDock( header, Dock.Top );
			layout.Children.Add( header );

			var legend = BuildLegendPanel( new[]
			{
				( "0x00 Empty/buildable", MapTileColor( 0x00 ) ),
				( "0x01 Boundary", MapTileColor( 0x01 ) ),
				( "0x03 Path", MapTileColor( 0x03 ) ),
				( "0x08 Entrance", MapTileColor( 0x08 ) ),
				( "0x10 Water", MapTileColor( 0x10 ) ),
				( "0x11 Water edge", MapTileColor( 0x11 ) ),
				( "0x90.. obstacle", MapTileColor( 0x90 ) ),
				( "other raw byte", MapTileColor( 0x55 ) ),
			}, counts );
			DockPanel.SetDock( legend, Dock.Right );
			layout.Children.Add( legend );

			var grid = new ByteGridPreviewControl(
				tiles,
				BaseMapWidth,
				BaseMapHeight,
				(x, y, value) => MapTileColor( value, x, y, boundary ) )
			{
				Crop = displayRect,
				Orientation = ByteGridPreviewOrientation.GameRotateLeft,
				CellSize = 8,
			};
			var cursorInfo = new TextBlock
			{
				Text = "Tile: move cursor over map",
				Foreground = Brushes.Gainsboro,
				FontFamily = "Monospace",
				Margin = new Thickness( 12, 6, 12, 0 ),
			};
			grid.TileHoverChanged += info =>
			{
				cursorInfo.Text = info is { } tile
					? $"Tile: x={tile.X}, y={tile.Y}, raw=0x{tile.Value:X2} ({MapTileLabel( tile.Value, tile.X, tile.Y, boundary )})"
					: "Tile: outside map";
			};
			var mapPanel = new StackPanel();
			mapPanel.Children.Add( cursorInfo );
			mapPanel.Children.Add( grid );
			layout.Children.Add( new ScrollViewer
			{
				HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Content = mapPanel,
			} );

			PreviewArea.Content = layout;
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[MAP preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowLndPreview( byte[] data, string name )
	{
		try
		{
			if ( data.Length < LndBodyOffset || data[0] != 0x03 )
			{
				SetTextPreview( $"[LND preview error: not a recognized version-3 base.lnd]\n\n{BuildHexDump( data )}" );
				return;
			}

			var parameters = data.Skip( 1 ).Take( 10 ).ToArray();
			var palette = data.Skip( LndPaletteOffset ).Take( 256 * 4 ).ToArray();
			var body = data.Skip( LndBodyOffset ).ToArray();

			var layout = new DockPanel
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
				Text = $"{name} - LND terrain surface control",
				Foreground = Brushes.Gainsboro,
				FontFamily = "Monospace",
				FontSize = 14,
			} );
			header.Children.Add( new TextBlock
			{
				Text = $"version=0x{data[0]:X2}; params=[{string.Join( ", ", parameters.Select( b => b.ToString() ) )}]; palette=0x{LndPaletteOffset:X}; body=0x{LndBodyOffset:X} ({body.Length:N0} bytes)",
				Foreground = Brushes.Gray,
				FontFamily = "Monospace",
			} );
			header.Children.Add( new TextBlock
			{
				Text = "Interpretation: LND is not a simple one-byte tile map and does not name the texture family. It carries palette/control image data that appears to drive terrain-surface colour and base-variant selection.",
				Foreground = Brushes.Gray,
				TextWrapping = TextWrapping.Wrap,
			} );
			DockPanel.SetDock( header, Dock.Top );
			layout.Children.Add( header );

			var side = new StackPanel
			{
				Width = 310,
				Margin = new Thickness( 8, 8, 12, 8 ),
				Spacing = 8,
			};
			side.Children.Add( new TextBlock
			{
				Text = "Legend",
				Foreground = Brushes.Gainsboro,
				FontWeight = FontWeight.Bold,
			} );
			side.Children.Add( new TextBlock
			{
				Text = "Top: 256-entry LND palette at 0x14.\nBottom: candidate RGBA/control plane from 0x414+offset.\nUse 85x96 for TPW park boundary rects; use 96x85 to inspect swapped axes.",
				Foreground = Brushes.Gray,
				TextWrapping = TextWrapping.Wrap,
			} );
			side.Children.Add( BuildMiniLegendSwatch( "alpha / every fourth byte often acts like image alpha/control", AColor.FromRgb( 180, 180, 180 ) ) );
			side.Children.Add( BuildMiniLegendSwatch( "visible color channels are shown literally as RGB", AColor.FromRgb( 95, 186, 0 ) ) );
			DockPanel.SetDock( side, Dock.Right );
			layout.Children.Add( side );

			var content = new StackPanel
			{
				Margin = new Thickness( 12 ),
				Spacing = 10,
			};

			content.Children.Add( new TextBlock
			{
				Text = "Palette",
				Foreground = Brushes.Gainsboro,
				FontWeight = FontWeight.Bold,
			} );
			content.Children.Add( new RgbaGridPreviewControl( palette, 16, 16 )
			{
				CellSize = 18,
			} );

			var bodyHeader = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Spacing = 8,
				VerticalAlignment = VerticalAlignment.Center,
			};
			bodyHeader.Children.Add( new TextBlock
			{
				Text = "Body plane",
				Foreground = Brushes.Gainsboro,
				FontWeight = FontWeight.Bold,
				VerticalAlignment = VerticalAlignment.Center,
			} );

			var offsetBox = new ComboBox
			{
				Width = 170,
				ItemsSource = BuildLndOffsetOptions( body.Length ),
				SelectedIndex = 0,
			};
			var dimensionBox = new ComboBox
			{
				Width = 120,
				ItemsSource = new[] { "85 x 96", "96 x 85", "128 x 128" },
				SelectedIndex = 0,
			};
			var bodyGrid = new RgbaGridPreviewControl( body, 85, 96 )
			{
				CellSize = 7,
			};
			var bodyInfo = new TextBlock
			{
				Foreground = Brushes.Gray,
				FontFamily = "Monospace",
			};

			void RefreshBodyGrid()
			{
				var option = offsetBox.SelectedItem as LndOffsetOption ?? new LndOffsetOption( "0x000000", 0 );
				(int width, int height) = dimensionBox.SelectedIndex switch
				{
					1 => (96, 85),
					2 => (128, 128),
					_ => (85, 96),
				};

				bodyGrid.Source = body;
				bodyGrid.SourceOffset = option.Offset;
				bodyGrid.GridWidth = width;
				bodyGrid.GridHeight = height;
				bodyGrid.Width = width * bodyGrid.CellSize;
				bodyGrid.Height = height * bodyGrid.CellSize;
				bodyGrid.InvalidateVisual();
				bodyInfo.Text = $"offset=0x{option.Offset:X}; dimensions={width}x{height}; bytes shown={Math.Min( Math.Max( body.Length - option.Offset, 0 ), width * height * 4 ):N0}";
			}

			offsetBox.SelectionChanged += ( _, _ ) => RefreshBodyGrid();
			dimensionBox.SelectionChanged += ( _, _ ) => RefreshBodyGrid();
			bodyHeader.Children.Add( new TextBlock { Text = "offset:", Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center } );
			bodyHeader.Children.Add( offsetBox );
			bodyHeader.Children.Add( new TextBlock { Text = "layout:", Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center } );
			bodyHeader.Children.Add( dimensionBox );
			content.Children.Add( bodyHeader );
			content.Children.Add( bodyInfo );
			content.Children.Add( bodyGrid );
			RefreshBodyGrid();

			layout.Children.Add( new ScrollViewer
			{
				HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Content = content,
			} );

			PreviewArea.Content = layout;
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[LND preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static bool TryGetBaseMapTiles( byte[] data, out byte[] tiles, out string sourceDescription )
	{
		tiles = Array.Empty<byte>();
		sourceDescription = "";
		if ( data.Length == BaseMapWidth * BaseMapHeight )
		{
			tiles = data.ToArray();
			sourceDescription = "raw 128x128";
			return true;
		}

		if ( data.Length >= BaseMapHeaderSize + BaseMapWidth * BaseMapHeight &&
		     data[0] == (byte)'T' && data[1] == (byte)'P' && data[2] == (byte)'2' && data[3] == (byte)'M' )
		{
			tiles = data.Skip( BaseMapHeaderSize ).Take( BaseMapWidth * BaseMapHeight ).ToArray();
			sourceDescription = "TP2M";
			return true;
		}

		return false;
	}

	private static Dictionary<byte, int> CountBytes( byte[] values )
	{
		var counts = new Dictionary<byte, int>();
		foreach ( byte value in values )
			counts[value] = counts.TryGetValue( value, out int count ) ? count + 1 : 1;
		return counts;
	}

	private static ParkRect? FindBoundaryRect( byte[] tiles )
	{
		var rowCount = new int[BaseMapHeight];
		var colCount = new int[BaseMapWidth];
		for ( int y = 0; y < BaseMapHeight; y++ )
		for ( int x = 0; x < BaseMapWidth; x++ )
		{
			if ( tiles[y * BaseMapWidth + x] == 0x01 )
			{
				rowCount[y]++;
				colCount[x]++;
			}
		}

		int maxCount = 0;
		for ( int i = 0; i < BaseMapHeight; i++ ) if ( rowCount[i] > maxCount ) maxCount = rowCount[i];
		for ( int i = 0; i < BaseMapWidth; i++ ) if ( colCount[i] > maxCount ) maxCount = colCount[i];
		if ( maxCount == 0 )
			return null;

		int threshold = Math.Max( 5, (int)( maxCount * 0.45f ) );
		int minY = -1, maxY = -1, minX = -1, maxX = -1;
		for ( int y = 0; y < BaseMapHeight; y++ ) { if ( rowCount[y] >= threshold ) { minY = y; break; } }
		for ( int y = BaseMapHeight - 1; y >= 0; y-- ) { if ( rowCount[y] >= threshold ) { maxY = y; break; } }
		for ( int x = 0; x < BaseMapWidth; x++ ) { if ( colCount[x] >= threshold ) { minX = x; break; } }
		for ( int x = BaseMapWidth - 1; x >= 0; x-- ) { if ( colCount[x] >= threshold ) { maxX = x; break; } }

		return minX >= 0 && maxX >= minX && minY >= 0 && maxY >= minY
			? new ParkRect( minX, minY, maxX, maxY )
			: null;
	}

	private static StackPanel BuildLegendPanel( IEnumerable<(string Label, AColor Color)> entries, Dictionary<byte, int> counts )
	{
		var panel = new StackPanel
		{
			Width = 260,
			Margin = new Thickness( 8, 10, 12, 8 ),
			Spacing = 6,
		};
		panel.Children.Add( new TextBlock
		{
			Text = "Legend",
			Foreground = Brushes.Gainsboro,
			FontWeight = FontWeight.Bold,
		} );
		foreach ( var (label, color) in entries )
			panel.Children.Add( BuildMiniLegendSwatch( label, color ) );

		var countText = new StringBuilder();
		countText.AppendLine( "Counts:" );
		foreach ( var pair in counts.OrderByDescending( pair => pair.Value ).ThenBy( pair => pair.Key ).Take( 16 ) )
			countText.AppendLine( $"0x{pair.Key:X2}: {pair.Value:N0}" );
		panel.Children.Add( new TextBlock
		{
			Text = countText.ToString(),
			Foreground = Brushes.Gray,
			FontFamily = "Monospace",
			Margin = new Thickness( 0, 8, 0, 0 ),
		} );

		return panel;
	}

	private static Control BuildMiniLegendSwatch( string label, AColor color )
	{
		var panel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Spacing = 6,
		};
		panel.Children.Add( new Border
		{
			Width = 18,
			Height = 18,
			Background = new SolidColorBrush( color ),
			BorderBrush = new SolidColorBrush( AColor.Parse( "#333333" ) ),
			BorderThickness = new Thickness( 1 ),
		} );
		panel.Children.Add( new TextBlock
		{
			Text = label,
			Foreground = Brushes.Gainsboro,
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			MaxWidth = 220,
		} );
		return panel;
	}

	private static IReadOnlyList<LndOffsetOption> BuildLndOffsetOptions( int bodyLength )
	{
		int[] candidates =
		{
			0x000000,
			0x003C2D,
			0x007F80,
			0x00FF00,
			0x017E80,
			0x01FE00,
			0x027D80,
			0x02FD00,
			0x037C80,
			0x03FC00,
			0x047B80,
			0x080000,
		};
		return candidates
			.Where( offset => offset >= 0 && offset < bodyLength )
			.Select( offset => new LndOffsetOption( $"0x{offset:X6}", offset ) )
			.ToArray();
	}

	private static AColor MapTileColor( byte value, int x = -1, int y = -1, ParkRect? boundary = null )
	{
		if ( value == 0x01 && boundary is { } rect && !IsBoundaryEdgeTile( x, y, rect ) )
			return AColor.Parse( "#B05E2B" );

		return value switch
		{
			0x00 => AColor.Parse( "#47683D" ),
			0x01 => AColor.Parse( "#8A7464" ),
			0x03 => AColor.Parse( "#3D7FD6" ),
			0x08 => AColor.Parse( "#F2C14E" ),
			0x10 => AColor.Parse( "#245BBD" ),
			0x11 => AColor.Parse( "#2F2F34" ),
			>= 0x90 and <= 0x95 => AColor.Parse( "#C6A15B" ),
			_ => AColor.FromRgb( value, value, value ),
		};
	}

	private static string MapTileLabel( byte value, int x = -1, int y = -1, ParkRect? boundary = null )
	{
		if ( value == 0x01 && boundary is { } rect && !IsBoundaryEdgeTile( x, y, rect ) )
			return "internal 0x01 (not outer boundary)";

		return value switch
		{
			0x00 => "empty/buildable",
			0x01 => "boundary",
			0x03 => "path",
			0x08 => "entrance",
			0x10 => "water",
			0x11 => "water edge",
			>= 0x90 and <= 0x95 => "obstacle",
			_ => "unknown",
		};
	}

	private static bool IsBoundaryEdgeTile( int x, int y, ParkRect rect )
		=> x == rect.X0 || x == rect.X1 || y == rect.Y0 || y == rect.Y1;

	private sealed record LndOffsetOption( string Label, int Offset )
	{
		public override string ToString() => Label;
	}
}

internal readonly record struct ParkRect( int X0, int Y0, int X1, int Y1 )
{
	public int Width => X1 - X0 + 1;
	public int Height => Y1 - Y0 + 1;
}

internal readonly record struct ByteGridHoverInfo( int X, int Y, byte Value );

internal enum ByteGridPreviewOrientation
{
	BottomLeft,
	GameRotateLeft,
}

internal sealed class ByteGridPreviewControl : Control
{
	private readonly byte[] _values;
	private readonly Func<int, int, byte, AColor> _colorForValue;
	private int _cellSize = 8;
	private ParkRect _crop;
	private ByteGridPreviewOrientation _orientation = ByteGridPreviewOrientation.BottomLeft;
	private (int X, int Y)? _hoveredTile;

	public ByteGridPreviewControl( byte[] values, int gridWidth, int gridHeight, Func<int, int, byte, AColor> colorForValue )
	{
		_values = values;
		GridWidth = gridWidth;
		GridHeight = gridHeight;
		_colorForValue = colorForValue;
		_crop = new ParkRect( 0, 0, gridWidth - 1, gridHeight - 1 );
		Width = gridWidth * CellSize;
		Height = gridHeight * CellSize;
		ClipToBounds = true;
	}

	public event Action<ByteGridHoverInfo?>? TileHoverChanged;

	public int GridWidth { get; }
	public int GridHeight { get; }
	public ParkRect Crop
	{
		get => _crop;
		init
		{
			_crop = value;
			UpdateSize();
		}
	}

	public ByteGridPreviewOrientation Orientation
	{
		get => _orientation;
		init
		{
			_orientation = value;
			UpdateSize();
		}
	}

	public int CellSize
	{
		get => _cellSize;
		init
		{
			_cellSize = value;
			UpdateSize();
		}
	}

	public IReadOnlyList<Point>? OverlayPolyline { get; init; }
	public bool OverlayPolylineClosed { get; init; }
	public IReadOnlyList<Point>? OverlayPoints { get; init; }

	public override void Render( DrawingContext context )
	{
		base.Render( context );
		int displayWidth = DisplayWidth;
		int displayHeight = DisplayHeight;
		for ( int screenY = 0; screenY < displayHeight; screenY++ )
		for ( int screenX = 0; screenX < displayWidth; screenX++ )
		{
			(int x, int y) = DisplayToTile( screenX, screenY );
			int index = y * GridWidth + x;
			if ( index >= _values.Length )
				continue;

			var brush = new SolidColorBrush( _colorForValue( x, y, _values[index] ) );
			context.FillRectangle( brush, new Rect( screenX * CellSize, screenY * CellSize, CellSize, CellSize ) );
		}
		var border = new Pen( new SolidColorBrush( AColor.Parse( "#333333" ) ), 1 );
		context.DrawRectangle( null, border, new Rect( 0, 0, displayWidth * CellSize, displayHeight * CellSize ) );

		var gridLine = new Pen( new SolidColorBrush( AColor.FromArgb( 80, 0, 0, 0 ) ), 1 );
		for ( int x = 1; x < displayWidth; x++ )
			context.DrawLine( gridLine, new Point( x * CellSize, 0 ), new Point( x * CellSize, displayHeight * CellSize ) );
		for ( int y = 1; y < displayHeight; y++ )
			context.DrawLine( gridLine, new Point( 0, y * CellSize ), new Point( displayWidth * CellSize, y * CellSize ) );

		if ( OverlayPolyline is { Count: > 1 } polyline )
		{
			var pen = new Pen( new SolidColorBrush( AColor.Parse( "#F6D365" ) ), 2 );
			for ( int i = 1; i < polyline.Count; i++ )
				context.DrawLine( pen, TileCenterToScreen( polyline[i - 1] ), TileCenterToScreen( polyline[i] ) );

			if ( OverlayPolylineClosed )
				context.DrawLine( pen, TileCenterToScreen( polyline[^1] ), TileCenterToScreen( polyline[0] ) );
		}

		if ( OverlayPoints is { Count: > 0 } overlayPoints )
		{
			var fill = new SolidColorBrush( AColor.Parse( "#FF6B6B" ) );
			var borderPen = new Pen( new SolidColorBrush( AColor.Parse( "#FFF1A8" ) ), 1.5 );
			double radius = Math.Max( 2, CellSize * 0.28 );
			foreach ( var point in overlayPoints )
			{
				var center = TileCenterToScreen( point );
				context.DrawEllipse( fill, borderPen, center, radius, radius );
			}
		}

		if ( _hoveredTile is { } tile )
		{
			(int screenX, int screenY) = TileToDisplay( tile.X, tile.Y );
			var hoverBorder = new Pen( new SolidColorBrush( AColor.Parse( "#F8E16C" ) ), 2 );
			context.DrawRectangle( null, hoverBorder, new Rect( screenX * CellSize + 1, screenY * CellSize + 1, CellSize - 2, CellSize - 2 ) );
		}
	}

	protected override void OnPointerMoved( PointerEventArgs e )
	{
		base.OnPointerMoved( e );
		var position = e.GetPosition( this );
		int screenX = (int)( position.X / CellSize );
		int screenY = (int)( position.Y / CellSize );
		if ( screenX < 0 || screenY < 0 || screenX >= DisplayWidth || screenY >= DisplayHeight )
		{
			ClearHover();
			return;
		}

		(int x, int y) = DisplayToTile( screenX, screenY );
		int index = y * GridWidth + x;
		if ( x < 0 || y < 0 || x >= GridWidth || y >= GridHeight || index < 0 || index >= _values.Length )
		{
			ClearHover();
			return;
		}

		var tile = (x, y);
		if ( _hoveredTile == tile )
			return;

		_hoveredTile = tile;
		TileHoverChanged?.Invoke( new ByteGridHoverInfo( x, y, _values[index] ) );
		InvalidateVisual();
	}

	protected override void OnPointerExited( PointerEventArgs e )
	{
		base.OnPointerExited( e );
		ClearHover();
	}

	private int DisplayWidth => _orientation == ByteGridPreviewOrientation.GameRotateLeft ? _crop.Height : _crop.Width;
	private int DisplayHeight => _orientation == ByteGridPreviewOrientation.GameRotateLeft ? _crop.Width : _crop.Height;

	private (int X, int Y) DisplayToTile( int screenX, int screenY )
	{
		return _orientation == ByteGridPreviewOrientation.GameRotateLeft
			? ( _crop.X1 - screenY, _crop.Y0 + screenX )
			: ( _crop.X0 + screenX, _crop.Y1 - screenY );
	}

	private (int ScreenX, int ScreenY) TileToDisplay( int tileX, int tileY )
	{
		return _orientation == ByteGridPreviewOrientation.GameRotateLeft
			? ( tileY - _crop.Y0, _crop.X1 - tileX )
			: ( tileX - _crop.X0, _crop.Y1 - tileY );
	}

	private void UpdateSize()
	{
		Width = DisplayWidth * _cellSize;
		Height = DisplayHeight * _cellSize;
	}

	private Point TileCenterToScreen( Point tilePoint )
	{
		double screenX;
		double screenY;
		if ( _orientation == ByteGridPreviewOrientation.GameRotateLeft )
		{
			screenX = tilePoint.Y - _crop.Y0 + 0.5;
			screenY = _crop.X1 - tilePoint.X + 0.5;
		}
		else
		{
			screenX = tilePoint.X - _crop.X0 + 0.5;
			screenY = _crop.Y1 - tilePoint.Y + 0.5;
		}

		return new Point( screenX * CellSize, screenY * CellSize );
	}

	private void ClearHover()
	{
		if ( _hoveredTile == null )
			return;

		_hoveredTile = null;
		TileHoverChanged?.Invoke( null );
		InvalidateVisual();
	}
}

internal sealed class RgbaGridPreviewControl : Control
{
	private int _cellSize = 8;

	public RgbaGridPreviewControl( byte[] source, int gridWidth, int gridHeight )
	{
		Source = source;
		GridWidth = gridWidth;
		GridHeight = gridHeight;
		Width = gridWidth * CellSize;
		Height = gridHeight * CellSize;
	}

	public byte[] Source { get; set; }
	public int SourceOffset { get; set; }
	public int GridWidth { get; set; }
	public int GridHeight { get; set; }
	public int CellSize
	{
		get => _cellSize;
		set
		{
			_cellSize = value;
			Width = GridWidth * _cellSize;
			Height = GridHeight * _cellSize;
			InvalidateVisual();
		}
	}

	public override void Render( DrawingContext context )
	{
		base.Render( context );
		for ( int y = 0; y < GridHeight; y++ )
		for ( int x = 0; x < GridWidth; x++ )
		{
			int index = SourceOffset + (y * GridWidth + x) * 4;
			AColor color = index + 2 < Source.Length
				? AColor.FromRgb( Source[index], Source[index + 1], Source[index + 2] )
				: AColor.Parse( "#222222" );
			var brush = new SolidColorBrush( color );
			context.FillRectangle( brush, new Rect( x * CellSize, y * CellSize, CellSize, CellSize ) );
		}
		var border = new Pen( new SolidColorBrush( AColor.Parse( "#333333" ) ), 1 );
		context.DrawRectangle( null, border, new Rect( 0, 0, GridWidth * CellSize, GridHeight * CellSize ) );
	}
}
