using System;
using System.IO;
using System.Linq;
using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	private static readonly string[] TextureSubdirs =
		{ "spathtex", "gtexture", "", "textures", "pathtex" };

	// Some WADs contain a copy of a model but omit its textures. A matching
	// filename alone is insufficient: different parks reuse names for different art.
	private Dictionary<string, ImageTexture> ResolveSharedModelTextures(
		string path, OpenTP.ModelFile model, Dictionary<string, ImageTexture> local )
	{
		if ( model.Meshes == null ) return local;
		HashSet<string>? missing = null;
		foreach ( var mesh in model.Meshes )
		{
			if ( mesh.Materials == null ) continue;
			foreach ( var material in mesh.Materials )
			{
				var name = material.Name;
				if ( !string.IsNullOrWhiteSpace( name ) && !local.ContainsKey( name ) )
					(missing ??= new( StringComparer.OrdinalIgnoreCase )).Add( name );
			}
		}
		if ( missing == null ) return local;

		var parts = path.TrimStart( '/' ).Split( '/' );
		if ( parts.Length != 5 || !parts[0].Equals( "levels", StringComparison.OrdinalIgnoreCase ) )
			return local;

		var result = local;
		byte[]? original = null;
		var level = $"levels/{parts[1]}";
		var siblings = _fs.GetDirectories( $"{level}/{parts[2]}" )
			.Where( dir => !Path.GetFileName( dir ).Equals( Path.GetFileNameWithoutExtension( parts[3] ), StringComparison.OrdinalIgnoreCase ) );
		var otherParks = _fs.GetDirectories( "levels" )
			.Where( dir => !dir.Equals( level, StringComparison.OrdinalIgnoreCase ) )
			.Select( dir => $"{dir}/{parts[2]}/{parts[3]}" );

		foreach ( var wad in siblings.OrderBy( x => x, StringComparer.OrdinalIgnoreCase )
			.Concat( otherParks.OrderBy( x => x, StringComparer.OrdinalIgnoreCase ) ) )
		{
			try
			{
				var copy = _fs.GetFiles( wad ).FirstOrDefault( f =>
					Path.GetFileName( f ).Equals( parts[4], StringComparison.OrdinalIgnoreCase ) );
				if ( copy == null ) continue;
				original ??= _fs.ReadAllBytes( path );
				if ( !original.AsSpan().SequenceEqual( _fs.ReadAllBytes( copy ) ) ) continue;

				var dirs = TextureSubdirs.Reverse().Select( sub => sub.Length == 0 ? wad : $"{wad}/{sub}" );
				var park = Path.GetDirectoryName( Path.GetDirectoryName( wad ) );
				if ( !level.Equals( park, StringComparison.OrdinalIgnoreCase ) )
					dirs = dirs.Append( ResolveWadPath( $"{park}/sharetex.wad" ) );

				foreach ( var dir in dirs )
				{
					var files = _fs.GetFiles( dir ).Where( f =>
						missing.Contains( Path.GetFileNameWithoutExtension( f ) ) ).ToArray();
					if ( files.Length == 0 ) continue;
					foreach ( var (name, texture) in DecodeTextureBatch( files, null ) )
					{
						// Keep borrowed textures scoped to this model.
						if ( result == local ) result = new( local, local.Comparer );
						result[name] = texture;
						if ( OS.IsStdOutVerbose() ) GD.Print( $"[LevelLoader] Shared texture {name} from {dir} for {path}" );
						missing.Remove( name );
						if ( missing.Count == 0 ) return result;
					}
				}
			}
			catch ( IOException ex )
			{
				GD.PushWarning( $"[LevelLoader] Cannot check shared model in {wad}: {ex.Message}" );
			}
		}
		return result;
	}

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
	private Dictionary<string, ImageTexture> LoadAllTexturesFromWad( string wadBase, Dictionary<string, ImageTexture>? existing = null )
	{
		var cache = new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );
		foreach ( var sub in TextureSubdirs )
		{
			var dir = sub.Length == 0 ? wadBase : $"{wadBase}/{sub}";
			foreach ( var kv in LoadTextureDir( dir, existing ) )
				cache[kv.Key] = kv.Value;
		}
		return cache;
	}

	private Dictionary<string, ImageTexture> LoadTextureDir( string vfsDir, Dictionary<string, ImageTexture>? existing = null )
	{
		var cache = new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );

		string[] files;
		try { files = _fs.GetFiles( vfsDir ); }
		catch { return cache; }
		return DecodeTextureBatch(files, existing);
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
