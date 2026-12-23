using System;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	private void ShowTpcPreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var tpc = new OpenTP.TPCFile( stream );
			ShowTpcFilePreview( tpc, name, esp: null );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[TPC preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowEspPreview( byte[] data, string name, string? sourcePath )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var esp = new OpenTP.ESPFile( stream );

			OpenTP.TPCFile? tpc = TryLoadCompanionTpc( esp.SpriteName, sourcePath );

			if ( tpc != null )
				ShowTpcFilePreview( tpc, name, esp );
			else
				ShowEspTextOnly( esp, name );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[ESP preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static OpenTP.TPCFile? TryLoadCompanionTpc( string spriteName, string? sourcePath )
	{
		if ( sourcePath == null )
			return null;

		var dir = Path.GetDirectoryName( sourcePath ) ?? "";
		foreach ( var ext in new[] { ".tpc", ".TPC", ".fpc", ".FPC" } )
		{
			var path = Path.Combine( dir, spriteName + ext );
			if ( !File.Exists( path ) )
				continue;
			try
			{
				return new OpenTP.TPCFile( path );
			}
			catch
			{
			}
		}

		return null;
	}

	private void ShowTpcFilePreview( OpenTP.TPCFile tpc, string name, OpenTP.ESPFile? esp )
	{
		var root = new StackPanel { Spacing = 0 };

		// ── toolbar ────────────────────────────────────────────────────────
		var exportButton = new Button
		{
			Content = "Export sheet PNG…",
			Margin = new Thickness( 12, 12, 0, 0 ),
		};

		double zoom = 2.0;
		var zoomText = new TextBlock
		{
			Text = "200%",
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = Brushes.Gainsboro,
			FontFamily = "Monospace",
			Margin = new Thickness( 8, 0, 0, 0 ),
		};

		Bitmap? sheet = tpc.Frames.Count > 0 ? BuildTpcSheetBitmap( tpc ) : null;

		var image = new Image
		{
			Source = sheet,
			Stretch = Stretch.None,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness( 12 ),
		};

		void ApplyZoom()
		{
			if ( sheet == null ) return;
			image.Width = sheet.PixelSize.Width * zoom;
			image.Height = sheet.PixelSize.Height * zoom;
			zoomText.Text = $"{zoom * 100:0}%";
		}

		exportButton.Click += async (_, __) =>
		{
			if ( sheet != null )
				await ExportToPng( sheet, Path.GetFileNameWithoutExtension( name ) + "_sheet.png" );
		};

		var zoomOut = new Button { Content = "−", Width = 32, Margin = new Thickness( 8, 12, 0, 0 ) };
		var zoomReset = new Button { Content = "100%", Margin = new Thickness( 8, 12, 0, 0 ) };
		var zoomIn = new Button { Content = "+", Width = 32, Margin = new Thickness( 8, 12, 0, 0 ) };
		zoomOut.Click += (_, __) => { zoom = Math.Max( 0.25, zoom / 1.25 ); ApplyZoom(); };
		zoomReset.Click += (_, __) => { zoom = 1.0; ApplyZoom(); };
		zoomIn.Click += (_, __) => { zoom = Math.Min( 8.0, zoom * 1.25 ); ApplyZoom(); };

		var toolbar = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness( 0, 0, 0, 4 ),
			Children = { exportButton, zoomOut, zoomReset, zoomIn, zoomText },
		};
		root.Children.Add( toolbar );

		// ── metadata ───────────────────────────────────────────────────────
		var meta = BuildSpriteMetaBlock( tpc, esp );
		root.Children.Add( meta );

		// ── sheet ──────────────────────────────────────────────────────────
		if ( sheet != null )
		{
			ApplyZoom();
			root.Children.Add( new ScrollViewer
			{
				Content = image,
				HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
				Margin = new Thickness( 0 ),
			} );
		}
		else
		{
			root.Children.Add( new TextBlock
			{
				Text = "(no frames)",
				Foreground = Brushes.Gray,
				Margin = new Thickness( 12, 4, 12, 0 ),
			} );
		}

		PreviewArea.Content = new ScrollViewer
		{
			Content = root,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
		};
	}

	private static Control BuildSpriteMetaBlock( OpenTP.TPCFile tpc, OpenTP.ESPFile? esp )
	{
		var sb = new StringBuilder();

		sb.AppendLine( $"Frames: {tpc.Frames.Count}   Header (dirs×states): {tpc.Cols}×{tpc.Rows}" );

		if ( tpc.Frames.Count > 0 )
		{
			var maxW = tpc.Frames.Max( f => (int)f.Width );
			var maxH = tpc.Frames.Max( f => (int)f.Height );
			sb.AppendLine( $"Max frame: {maxW}×{maxH}" );
		}

		if ( esp != null )
		{
			sb.AppendLine( $"Sprite: {esp.SpriteName}   Animations: {esp.Animations.Count}" );
			for ( int i = 0; i < esp.Animations.Count; i++ )
				if ( esp.Animations[i].FramesPerDirection > 0 )
					sb.AppendLine( DescribeAnimation( i, esp.Animations[i] ) );
		}

		return new TextBox
		{
			Text = sb.ToString().TrimEnd(),
			IsReadOnly = true,
			FontFamily = "Monospace",
			FontSize = 12,
			TextWrapping = TextWrapping.NoWrap,
			AcceptsReturn = true,
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#0C0C0C" ) ),
			Foreground = Brushes.LightGray,
			BorderThickness = new Thickness( 0 ),
			Padding = new Thickness( 12, 6, 12, 6 ),
			MaxHeight = 200,
		};
	}

	private void ShowEspTextOnly( OpenTP.ESPFile esp, string name )
	{
		var sb = new StringBuilder();
		sb.AppendLine( name );
		sb.AppendLine( $"Sprite: {esp.SpriteName}" );
		sb.AppendLine( $"Animations: {esp.Animations.Count}" );
		sb.AppendLine();
		for ( int i = 0; i < esp.Animations.Count; i++ )
			if ( esp.Animations[i].FramesPerDirection > 0 )
				sb.AppendLine( DescribeAnimation( i, esp.Animations[i] ) );
		SetTextPreview( sb.ToString() );
	}

	private static string DescribeAnimation( int id, OpenTP.ESPFile.Animation animation )
		=> $"  [{id,2}] {animation.FramesPerDirection,3} frame(s) x {animation.Directions} direction(s) from {animation.FirstFrame}";

	private Bitmap BuildTpcSheetBitmap( OpenTP.TPCFile tpc )
	{
		// Cols/Rows in the header encode animation metadata, not display grid.
		int cols = (int)Math.Ceiling( Math.Sqrt( tpc.Frames.Count ) );
		int rows = (int)Math.Ceiling( (double)tpc.Frames.Count / cols );

		// Align all frames by their draw-offset pivot (typically the character's feet).
		// anchor = max left/top extent so every sprite fits within its cell.
		int anchorX = 0, anchorY = 0;
		int rightExt = 1, botExt = 1;
		foreach ( var f in tpc.Frames )
		{
			if ( -f.DrawOffsetX > anchorX ) anchorX = -f.DrawOffsetX;
			if ( -f.DrawOffsetY > anchorY ) anchorY = -f.DrawOffsetY;
			if ( f.DrawOffsetX + f.Width  > rightExt ) rightExt = f.DrawOffsetX + f.Width;
			if ( f.DrawOffsetY + f.Height > botExt   ) botExt   = f.DrawOffsetY + f.Height;
		}
		int cellW = anchorX + rightExt;
		int cellH = anchorY + botExt;
		// Fallback to frame-size centering if offsets are all zero
		if ( cellW <= 1 || cellH <= 1 )
		{
			foreach ( var f in tpc.Frames )
			{
				if ( f.Width  > cellW ) cellW = f.Width;
				if ( f.Height > cellH ) cellH = f.Height;
			}
			anchorX = cellW / 2;
			anchorY = cellH / 2;
		}

		int sheetW = cols * cellW;
		int sheetH = rows * cellH;
		var sheet = new byte[sheetW * sheetH * 4];

		// Checkerboard background to show transparency
		for ( int py = 0; py < sheetH; py++ )
			for ( int px = 0; px < sheetW; px++ )
			{
				int idx = (py * sheetW + px) * 4;
				bool checker = ((px / 8 + py / 8) & 1) == 0;
				byte v = checker ? (byte)60 : (byte)44;
				sheet[idx] = v; sheet[idx + 1] = v; sheet[idx + 2] = v; sheet[idx + 3] = 255;
			}

		for ( int fi = 0; fi < tpc.Frames.Count; fi++ )
		{
			int col = fi % cols;
			int row = fi / cols;
			var frame = tpc.Frames[fi];
			var pixels = tpc.DecodeFrame( fi );

			// Place sprite so its draw-offset pivot lands at (anchorX, anchorY) in the cell.
			int baseX = col * cellW + anchorX + frame.DrawOffsetX;
			int baseY = row * cellH + anchorY + frame.DrawOffsetY;

			for ( int fy = 0; fy < frame.Height; fy++ )
				for ( int fx = 0; fx < frame.Width; fx++ )
				{
					int src = (fy * frame.Width + fx) * 4;
					if ( pixels[src + 3] == 0 ) continue;

					int dx = baseX + fx;
					int dy = baseY + fy;
					if ( (uint)dx >= (uint)sheetW || (uint)dy >= (uint)sheetH ) continue;

					int dst = (dy * sheetW + dx) * 4;
					sheet[dst + 0] = pixels[src + 0];
					sheet[dst + 1] = pixels[src + 1];
					sheet[dst + 2] = pixels[src + 2];
					sheet[dst + 3] = 255;
				}
		}

		return CreateBitmapFromRgba( sheet, sheetW, sheetH );
	}
}
