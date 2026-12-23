using Godot;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

/// <summary>
/// Flat texture pack. <c>mods/&lt;pack&gt;/textures/**/name_xxxxxxxx.webp (or .png)</c> replaces every
/// original picture with that name and those pixels, whatever archive holds it.
/// Path overrides (<c>mods/&lt;pack&gt;/levels/...</c>) are more specific and win.
/// </summary>
public static class TexturePack
{
	// The small copies of textures, gtexture and pathtex follow their big original.
	private static readonly (string Small, string Big)[] SmallFolders =
		{ ("stexture", "textures"), ("sgtextur", "gtexture"), ("spathtex", "pathtex") };

	private static readonly Dictionary<string, string> Files = new( StringComparer.OrdinalIgnoreCase );
	private static OpenTP.BaseFileSystem? _fs;

	public static bool Active => Files.Count > 0;

	// Prefer WebP within one pack, keeping the existing priority between mods.
	public static IEnumerable<string> ReplacementFiles( string folder )
	{
		var png = new List<string>();
		foreach ( var file in Directory.EnumerateFiles( folder, "*", SearchOption.AllDirectories ) )
		{
			if ( file.EndsWith( ".webp", StringComparison.OrdinalIgnoreCase ) ) yield return file;
			else if ( file.EndsWith( ".png", StringComparison.OrdinalIgnoreCase ) ) png.Add( file );
		}
		foreach ( var file in png ) yield return file;
	}

	public static ImageTexture LoadReplacement( byte[] bytes )
	{
		using var image = new Godot.Image();
		bool webp = bytes.Length >= 12 && bytes.AsSpan( 0, 4 ).SequenceEqual( "RIFF"u8 )
			&& bytes.AsSpan( 8, 4 ).SequenceEqual( "WEBP"u8 );
		var error = webp ? image.LoadWebpFromBuffer( bytes ) : image.LoadPngFromBuffer( bytes );
		if ( error != Error.Ok ) throw new InvalidDataException( $"Invalid texture ({error})" );
		return ImageTexture.CreateFromImage( image );
	}

	public static void Init( IEnumerable<string> modRoots, OpenTP.BaseFileSystem fs )
	{
		_fs = fs;
		Files.Clear();
		foreach ( var root in modRoots )
		{
			string folder = Path.Combine( root, "textures" );
			if ( !Directory.Exists( folder ) ) continue;
			foreach ( var file in ReplacementFiles( folder ) )
				Files.TryAdd( Path.GetFileNameWithoutExtension( file ), file );
		}
		if ( Files.Count > 0 ) GD.Print( $"[TexturePack] {Files.Count} replacement(s)" );
	}

	/// <summary>File name of an original picture: its own name, then a print of its pixels.</summary>
	public static string Key( string path, int width, int height, ReadOnlySpan<byte> rgba )
	{
		using var hash = IncrementalHash.CreateHash( HashAlgorithmName.SHA256 );
		Span<byte> size = stackalloc byte[8];
		BinaryPrimitives.WriteInt32LittleEndian( size, width );
		BinaryPrimitives.WriteInt32LittleEndian( size[4..], height );
		hash.AppendData( size );
		hash.AppendData( rgba );
		var print = Convert.ToHexString( hash.GetHashAndReset(), 0, 4 ).ToLowerInvariant();
		return $"{Path.GetFileNameWithoutExtension( path ).ToLowerInvariant()}_{print}";
	}

	/// <summary>Decodes an original .tga, .fsh or .wct exactly as the loaders do.</summary>
	public static (int Width, int Height, byte[] Rgba) Decode( byte[] bytes, string path )
	{
		if ( path.EndsWith( ".tga", StringComparison.OrdinalIgnoreCase ) )
		{
			using var image = new Godot.Image();
			if ( image.LoadTgaFromBuffer( bytes ) != Error.Ok ) throw new InvalidDataException( "unreadable TGA" );
			image.Convert( Godot.Image.Format.Rgba8 );
			return (image.GetWidth(), image.GetHeight(), image.GetData());
		}
		var data = bytes.AsSpan().StartsWith( "SHPI"u8 ) ? new OpenTP.ShpiFile( bytes ).Data :
			new OpenTP.TextureFile( new MemoryStream( bytes, false ) ).Data;
		return (data.Width, data.Height, data.Data);
	}

	/// <summary>The big original of a small copy, or null.</summary>
	public static string? BigPath( string path, Func<string, bool> exists )
	{
		string normalized = path.Replace( '\\', '/' );
		foreach ( var (small, big) in SmallFolders )
		{
			int at = normalized.LastIndexOf( $"/{small}/", StringComparison.OrdinalIgnoreCase );
			if ( at < 0 ) continue;
			string stem = $"{normalized[..at]}/{big}/{Path.GetFileNameWithoutExtension( normalized )}";
			foreach ( var extension in new[] { ".fsh", ".wct", ".tga" } )
				if ( exists( stem + extension ) ) return stem + extension;
		}
		return null;
	}

	/// <summary>The pack picture standing in for a decoded original, or null.</summary>
	public static ImageTexture? Replace( string path, int width, int height, byte[] rgba )
	{
		if ( Files.Count == 0 || _fs == null ) return null;
		try
		{
			if ( BigPath( path, _fs.FileExists ) is {} big )
				(path, (width, height, rgba)) = (big, Decode( _fs.ReadAllBytes( big ), big ));
			if ( !Files.TryGetValue( Key( path, width, height, rgba ), out var file ) ) return null;
			return LoadReplacement( File.ReadAllBytes( file ) );
		}
		catch ( Exception e )
		{
			GD.PrintErr( $"[TexturePack] {path}: {e.Message}" );
			return null;
		}
	}
}
