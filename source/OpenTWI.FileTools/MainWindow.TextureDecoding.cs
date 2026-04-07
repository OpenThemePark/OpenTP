using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using OpenTPW;

namespace OpenTWI.FileTools;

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
			return ScaleBitmapIfNeeded( DecodeTga( data ), maxDimension );

		using var imageStream = new MemoryStream( data, writable: false );
		return ScaleBitmapIfNeeded( new Bitmap( imageStream ), maxDimension );
	}

	private Bitmap LoadEaTextureBitmap( byte[] data, string extensionOrName, int maxDimension )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var texture = new TextureFile( stream );
			return ScaleBitmapIfNeeded(
				CreateBitmapFromRgba( texture.Data.Data, texture.Data.Width, texture.Data.Height ),
				maxDimension );
		}
		catch when ( extensionOrName.Equals( ".fsh", StringComparison.OrdinalIgnoreCase ) )
		{
			using var stream = new MemoryStream( data, writable: false );
			var shpi = new ShpiFile( stream );
			return ScaleBitmapIfNeeded(
				CreateBitmapFromRgba( shpi.Data.Data, shpi.Data.Width, shpi.Data.Height ),
				maxDimension );
		}
	}

	private Bitmap DecodeTga( byte[] data )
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

		return CreateBitmapFromRgba( rgba, width, height );
	}

	private Bitmap CreateBitmapFromRgba( byte[] rgba, int width, int height )
	{
		var bitmap = new WriteableBitmap(
			new PixelSize( width, height ),
			new Vector( 96, 96 ),
			PixelFormat.Rgba8888,
			AlphaFormat.Unpremul );

		using var locked = bitmap.Lock();
		Marshal.Copy( rgba, 0, locked.Address, rgba.Length );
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
