using System;
using System.IO;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	private void ShowFontPreview( byte[] data, string name )
	{
		try
		{
			// Load only these bytes: do not install fonts or silently substitute a system font.
			using var fontData = SKData.CreateCopy( data );
			using var typeface = SKTypeface.FromData( fontData )
				?? throw new InvalidDataException( "Invalid or unsupported font." );
			using var paint = new SKPaint { Typeface = typeface, IsAntialias = true, Color = SKColors.White };
			string[] lines = {
				"ABCDEFGHIJKLMNOPQRSTUVWXYZ",
				"abcdefghijklmnopqrstuvwxyz",
				"0123456789  !?.,:; +−= @#%&()",
				"ÀÂÄÇÉÈÊËÎÏÔÖÙÛÜŸ àâäçéèêëîïôöùûüÿ œæ",
				"Theme Park Inc — Bienvenue dans votre parc !"
			};
			float[] sizes = { 16, 24, 36, 48 };
			float width = 800, height = 24;
			foreach ( float size in sizes )
			{
				paint.TextSize = size;
				foreach ( string line in lines ) width = Math.Max( width, paint.MeasureText( line ) + 48 );
				height += lines.Length * size * 1.5f + 32;
			}
			using var surface = SKSurface.Create( new SKImageInfo( (int)Math.Ceiling( Math.Min( width, 4096 ) ), (int)Math.Ceiling( height ) ) );
			var canvas = surface.Canvas;
			canvas.Clear( new SKColor( 28, 28, 28 ) );
			float y = 24;
			foreach ( float size in sizes )
			{
				paint.TextSize = size;
				foreach ( string line in lines )
				{
					y += size * 1.5f;
					canvas.DrawText( line, 24, y, paint );
				}
				y += 32;
			}
			using var image = surface.Snapshot();
			using var png = image.Encode( SKEncodedImageFormat.Png, 100 );
			using var stream = png.AsStream();
			var bitmap = new Bitmap( stream );
			ShowBitmapPreview( bitmap, $"{name} — {typeface.FamilyName} | {typeface.GlyphCount} glyphes | 16 / 24 / 36 / 48 px" );
			// Existing bitmap preview owns its image until it leaves the visual tree.
			if ( PreviewArea.Content is Avalonia.Controls.Control preview )
				preview.DetachedFromVisualTree += (_, _) => bitmap.Dispose();
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[Font preview error: {ex.Message}]" );
		}
	}
}
