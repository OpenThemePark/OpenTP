using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OpenTWI.FileTools;

public partial class MainWindow
{
	private void ShowFshPreview( byte[] data, string name )
	{
		try
		{
			var bitmap = LoadBitmapFromTextureFile( data, name );
			ShowBitmapPreview( bitmap, $"{bitmap.PixelSize.Width}x{bitmap.PixelSize.Height}" );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[Texture preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowTgaPreview( byte[] data )
	{
		try
		{
			var bitmap = LoadBitmapFromTextureFile( data, ".tga" );
			ShowBitmapPreview( bitmap, $"{bitmap.PixelSize.Width}x{bitmap.PixelSize.Height}" );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[TGA preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowRawImagePreview( byte[] data, string ext, string name )
	{
		try
		{
			var bitmap = LoadBitmapFromTextureFile( data, ext );
			ShowBitmapPreview( bitmap, $"{bitmap.PixelSize.Width}x{bitmap.PixelSize.Height}" );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[Image preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowBitmapPreview( Bitmap bitmap, string description )
	{
		var exportButton = new Button
		{
			Content = "Export PNG…",
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness( 12, 12, 12, 8 ),
		};
		exportButton.Click += async (_, __) => await ExportToPng( bitmap, PreviewHeader.Text );

		double zoom = 1.0;
		var zoomText = new TextBlock
		{
			Text = "100%",
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = Brushes.Gainsboro,
			FontFamily = "Monospace",
			Margin = new Thickness( 8, 0, 0, 0 ),
		};

		var image = new Image
		{
			Source = bitmap,
			Stretch = Stretch.None,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness( 12 ),
			Width = bitmap.PixelSize.Width,
			Height = bitmap.PixelSize.Height,
		};

		void ApplyZoom()
		{
			image.Width = bitmap.PixelSize.Width * zoom;
			image.Height = bitmap.PixelSize.Height * zoom;
			zoomText.Text = $"{zoom * 100:0}%";
		}

		var zoomOutButton = new Button
		{
			Content = "−",
			Width = 32,
			Margin = new Thickness( 8, 12, 0, 8 ),
		};
		zoomOutButton.Click += (_, __) =>
		{
			zoom = Math.Max( 0.25, zoom / 1.25 );
			ApplyZoom();
		};

		var zoomResetButton = new Button
		{
			Content = "100%",
			Margin = new Thickness( 8, 12, 0, 8 ),
		};
		zoomResetButton.Click += (_, __) =>
		{
			zoom = 1.0;
			ApplyZoom();
		};

		var zoomInButton = new Button
		{
			Content = "+",
			Width = 32,
			Margin = new Thickness( 8, 12, 0, 8 ),
		};
		zoomInButton.Click += (_, __) =>
		{
			zoom = Math.Min( 8.0, zoom * 1.25 );
			ApplyZoom();
		};

		var toolbar = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Children =
			{
				exportButton,
				zoomOutButton,
				zoomResetButton,
				zoomInButton,
				zoomText,
			},
		};

		var dock = new DockPanel();
		DockPanel.SetDock( toolbar, Dock.Top );
		dock.Children.Add( toolbar );

		var info = new TextBlock
		{
			Text = description,
			FontFamily = "Monospace",
			Foreground = Brushes.Gray,
			Margin = new Thickness( 12, 0, 12, 8 ),
		};
		DockPanel.SetDock( info, Dock.Top );
		dock.Children.Add( info );
		dock.Children.Add( new ScrollViewer
		{
			Content = image,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
		} );
		ApplyZoom();
		PreviewArea.Content = dock;
	}

	private Bitmap BuildMapBitmap( byte[] values, int width, int height )
	{
		var rgba = new byte[width * height * 4];
		for ( int i = 0; i < values.Length && i < width * height; i++ )
		{
			var color = GetTileColor( values[i] );
			int dst = i * 4;
			rgba[dst + 0] = color.R;
			rgba[dst + 1] = color.G;
			rgba[dst + 2] = color.B;
			rgba[dst + 3] = color.A;
		}

		return CreateBitmapFromRgba( rgba, width, height );
	}

	private Bitmap BuildPathTileBitmap( IReadOnlyList<(int x, int y)> tiles )
	{
		const int size = 128;
		var rgba = Enumerable.Repeat( (byte)18, size * size * 4 ).ToArray();
		for ( int i = 3; i < rgba.Length; i += 4 )
			rgba[i] = 255;

		foreach ( var (x, y) in tiles )
		{
			if ( x < 0 || x >= size || y < 0 || y >= size )
				continue;

			int dst = (y * size + x) * 4;
			rgba[dst + 0] = 0x4E;
			rgba[dst + 1] = 0xD6;
			rgba[dst + 2] = 0x73;
			rgba[dst + 3] = 0xFF;
		}

		return CreateBitmapFromRgba( rgba, size, size );
	}

	private static Avalonia.Media.Color GetTileColor( byte value )
	{
		return value switch
		{
			0 => Avalonia.Media.Color.Parse( "#395c32" ),
			1 => Avalonia.Media.Color.Parse( "#6d6258" ),
			3 => Avalonia.Media.Color.Parse( "#3d7fd6" ),
			17 => Avalonia.Media.Color.Parse( "#2f2f34" ),
			144 => Avalonia.Media.Color.Parse( "#c6b38a" ),
			_ => Avalonia.Media.Color.FromRgb( value, value, value ),
		};
	}
}
