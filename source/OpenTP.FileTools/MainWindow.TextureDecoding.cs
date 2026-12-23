using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	private bool IsTextureFile( string? path )
	{
		if ( string.IsNullOrWhiteSpace( path ) )
			return false;

		string ext = Path.GetExtension( path );
		return TextureFileExtensions.Contains( ext, StringComparer.OrdinalIgnoreCase );
	}

	private Bitmap LoadBitmapFromTextureFile( byte[] data, string extensionOrName, int maxDimension = 0 )
	{
		string ext = extensionOrName.StartsWith( ".", StringComparison.Ordinal )
			? extensionOrName
			: Path.GetExtension( extensionOrName );

		if ( ext.Equals( ".fsh", StringComparison.OrdinalIgnoreCase ) || ext.Equals( ".wct", StringComparison.OrdinalIgnoreCase ) )
		{
			return LoadEaTextureBitmap( data, ext, maxDimension );
		}

		if ( ext.Equals( ".tga", StringComparison.OrdinalIgnoreCase ) )
			return DecodeTga( data, maxDimension );

		using var imageStream = new MemoryStream( data, writable: false );
		return ScaleBitmapIfNeeded( new Bitmap( imageStream ), maxDimension );
	}

	private Bitmap LoadEaTextureBitmap( byte[] data, string extensionOrName, int maxDimension )
	{
		if ( IsShpiContainer( data ) )
			return CreateBitmapFromTextureData( new ShpiFile( data ).Data, maxDimension );

		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var texture = new TextureFile( stream );
			return CreateBitmapFromTextureData( texture.Data, maxDimension );
		}
		catch when (
			extensionOrName.Equals( ".fsh", StringComparison.OrdinalIgnoreCase ) ||
			extensionOrName.Equals( ".wct", StringComparison.OrdinalIgnoreCase ) )
		{
			return CreateBitmapFromTextureData( new ShpiFile( data ).Data, maxDimension );
		}
	}

	private static bool IsShpiContainer( byte[] data )
	{
		return data.Length >= 4 &&
			   data[0] == (byte)'S' &&
			   data[1] == (byte)'H' &&
			   data[2] == (byte)'P' &&
			   data[3] == (byte)'I';
	}

	private Bitmap CreateBitmapFromTextureData( TextureData data, int maxDimension )
	{
		int width = data.Width;
		int height = data.Height;
		byte[] rgba = data.Data;

		if ( maxDimension > 0 )
		{
			int currentMax = Math.Max( width, height );
			if ( currentMax > maxDimension )
			{
				double scale = maxDimension / (double)currentMax;
				int scaledWidth = Math.Max( 1, (int)Math.Round( width * scale ) );
				int scaledHeight = Math.Max( 1, (int)Math.Round( height * scale ) );
				rgba = ResizeRgbaNearest( rgba, width, height, scaledWidth, scaledHeight );
				width = scaledWidth;
				height = scaledHeight;
			}
		}

		return CreateBitmapFromRgba( rgba, width, height );
	}

	private static byte[] ResizeRgbaNearest( byte[] source, int sourceWidth, int sourceHeight, int targetWidth, int targetHeight )
	{
		if ( sourceWidth == targetWidth && sourceHeight == targetHeight )
			return source;

		var resized = new byte[targetWidth * targetHeight * 4];
		for ( int y = 0; y < targetHeight; y++ )
		{
			int sourceY = Math.Min( sourceHeight - 1, (int)( y * (long)sourceHeight / targetHeight ) );
			for ( int x = 0; x < targetWidth; x++ )
			{
				int sourceX = Math.Min( sourceWidth - 1, (int)( x * (long)sourceWidth / targetWidth ) );
				int src = (sourceY * sourceWidth + sourceX) * 4;
				int dst = (y * targetWidth + x) * 4;
				resized[dst + 0] = source[src + 0];
				resized[dst + 1] = source[src + 1];
				resized[dst + 2] = source[src + 2];
				resized[dst + 3] = source[src + 3];
			}
		}

		return resized;
	}

	private Bitmap DecodeTga( byte[] data, int maxDimension )
	{
		using var stream = new MemoryStream( data, writable: false );
		using var reader = new BinaryReader( stream );

		byte idLength = reader.ReadByte();
		byte colorMapType = reader.ReadByte();
		byte imageType = reader.ReadByte();
		reader.ReadBytes( 5 );
		reader.ReadUInt16();
		reader.ReadUInt16();
		ushort width = reader.ReadUInt16();
		ushort height = reader.ReadUInt16();
		byte bitsPerPixel = reader.ReadByte();
		byte descriptor = reader.ReadByte();

		if ( colorMapType != 0 || imageType != 2 || (bitsPerPixel != 24 && bitsPerPixel != 32) )
			throw new InvalidDataException( "Only uncompressed true-color TGA is supported." );

		if ( idLength > 0 )
			reader.ReadBytes( idLength );

		bool topOrigin = (descriptor & 0x20) != 0;
		int bytesPerPixel = bitsPerPixel / 8;
		var rgba = new byte[width * height * 4];

		for ( int y = 0; y < height; y++ )
		{
			int targetY = topOrigin ? y : (height - 1 - y);
			for ( int x = 0; x < width; x++ )
			{
				byte b = reader.ReadByte();
				byte g = reader.ReadByte();
				byte r = reader.ReadByte();
				byte a = bytesPerPixel == 4 ? reader.ReadByte() : (byte)255;
				int dst = (targetY * width + x) * 4;
				rgba[dst + 0] = r;
				rgba[dst + 1] = g;
				rgba[dst + 2] = b;
				rgba[dst + 3] = a;
			}
		}

		// Skia 11.0 cannot CreateScaledBitmap from a WriteableBitmap. Resize the
		// decoded pixels first, using the same path as FSH/WCT thumbnails.
		return CreateBitmapFromTextureData( new TextureData( width, height, rgba ), maxDimension );
	}

	private Bitmap CreateBitmapFromRgba( byte[] rgba, int width, int height )
	{
		var bitmap = new WriteableBitmap(
			new PixelSize( width, height ),
			new Vector( 96, 96 ),
			PixelFormat.Rgba8888,
			AlphaFormat.Unpremul );

		using var locked = bitmap.Lock();
		int srcStride = width * 4;
		if ( locked.RowBytes == srcStride )
		{
			Marshal.Copy( rgba, 0, locked.Address, rgba.Length );
		}
		else
		{
			// Bitmap row stride differs from source (alignment padding) — copy row-by-row.
			for ( int y = 0; y < height; y++ )
				Marshal.Copy( rgba, y * srcStride, locked.Address + y * (nint)locked.RowBytes, srcStride );
		}
		return bitmap;
	}

	private static Bitmap ScaleBitmapIfNeeded( Bitmap bitmap, int maxDimension )
	{
		if ( maxDimension <= 0 )
			return bitmap;

		int width = bitmap.PixelSize.Width;
		int height = bitmap.PixelSize.Height;
		int currentMax = Math.Max( width, height );
		if ( currentMax <= maxDimension )
			return bitmap;

		double scale = maxDimension / (double)currentMax;
		var scaledSize = new PixelSize(
			Math.Max( 1, (int)Math.Round( width * scale ) ),
			Math.Max( 1, (int)Math.Round( height * scale ) ) );
		var scaled = bitmap.CreateScaledBitmap( scaledSize, BitmapInterpolationMode.HighQuality );
		bitmap.Dispose();
		return scaled;
	}
}
