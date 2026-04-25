using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	private static readonly string[] TextureSubdirs =
		{ "", "textures", "pathtex", "spathtex" };

	private Dictionary<string, ImageTexture> GetOrBuildTerrainTextureCache()
	{
		if ( _terrainTextureCache != null )
			return _terrainTextureCache;

		if ( string.IsNullOrWhiteSpace( CurrentLevel ) )
			return new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );

		_terrainTextureCache = BuildTerrainTextureCache( CurrentLevel, $"levels/{CurrentLevel}/terrain.wad" );
		return _terrainTextureCache;
	}

	private Dictionary<string, ImageTexture> GetOrLoadWadTextureCache( string wadBase )
	{
		if ( string.IsNullOrWhiteSpace( wadBase ) )
			return new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );

		if ( _wadTextureCache.TryGetValue( wadBase, out var cached ) )
			return cached;

		cached = LoadAllTexturesFromWad( wadBase );
		_wadTextureCache[wadBase] = cached;
		return cached;
	}

	/// <summary>
	/// Loads all textures from a WAD — root and all known texture subdirs.
	/// </summary>
	private Dictionary<string, ImageTexture> LoadAllTexturesFromWad( string wadBase )
	{
		var cache = new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );
		foreach ( var sub in TextureSubdirs )
		{
			var dir = sub.Length == 0 ? wadBase : $"{wadBase}/{sub}";
			foreach ( var kv in LoadTextureDir( dir ) )
				cache[kv.Key] = kv.Value;
		}
		return cache;
	}

	private Dictionary<string, ImageTexture> LoadTextureDir( string vfsDir )
	{
		var cache = new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );

		IEnumerable<string> files;
		try { files = _fs.GetFiles( vfsDir ); }
		catch { return cache; }

		foreach ( var f in files )
		{
			var ext = System.IO.Path.GetExtension( f );
			bool isFsh = ext.Equals( ".fsh", System.StringComparison.OrdinalIgnoreCase )
					  || ext.Equals( ".wct", System.StringComparison.OrdinalIgnoreCase );
			bool isRaster = ext.Equals( ".tga", System.StringComparison.OrdinalIgnoreCase )
						 || ext.Equals( ".png", System.StringComparison.OrdinalIgnoreCase );
			if ( !isFsh && !isRaster ) continue;

			var name = System.IO.Path.GetFileNameWithoutExtension( f );
			var tex  = isFsh ? TpiLoader.LoadTexture( f ) : TpiLoader.LoadTgaTexture( f );
			if ( tex != null )
				cache[name] = tex;
		}
		return cache;
	}

	// Resolves a WAD path case-insensitively (e.g. sharetex.wad → Sharetex.wad on Linux).
	private string ResolveWadPath( string p )
		=> ResolveVfsPath( p );

	private string ResolveVfsPath( string p )
	{
		var abs = _fs.GetAbsolutePath( p );
		var dir = System.IO.Path.GetDirectoryName( abs ) ?? string.Empty;
		var name = System.IO.Path.GetFileName( abs );
		if ( !System.IO.Directory.Exists( dir ) )
			return p;

		var fileMatch = System.IO.Directory.GetFiles( dir )
			.FirstOrDefault( f => System.IO.Path.GetFileName( f )
				.Equals( name, System.StringComparison.OrdinalIgnoreCase ) );
		if ( fileMatch != null )
			return _fs.GetRelativePath( fileMatch ).TrimStart( '/' );

		var dirMatch = System.IO.Directory.GetDirectories( dir )
			.FirstOrDefault( d => System.IO.Path.GetFileName( d )
				.Equals( name, System.StringComparison.OrdinalIgnoreCase ) );
		return dirMatch != null
			? _fs.GetRelativePath( dirMatch ).TrimStart( '/' )
			: p;
	}

	private bool VfsDirExists( string path )
	{
		try
		{
			if ( _fs.GetFiles( path ).Length > 0 ) return true;
			if ( _fs.GetDirectories( path ).Length > 0 ) return true;
		}
		catch { }

		// Case-insensitive fallback for Linux filesystems
		try
		{
			var abs    = _fs.GetAbsolutePath( path );
			var parent = System.IO.Path.GetDirectoryName( abs );
			var name   = System.IO.Path.GetFileName( abs );
			if ( parent != null && System.IO.Directory.Exists( parent ) )
				return System.IO.Directory.GetDirectories( parent )
					.Any( d => System.IO.Path.GetFileName( d )
						.Equals( name, System.StringComparison.OrdinalIgnoreCase ) );
		}
		catch { }

		return false;
	}
}
