using Godot;

// Explicit aliases — Godot, System.Numerics, and OpenTP all define Vector2/Vector3
using GVec2 = Godot.Vector2;
using GVec3 = Godot.Vector3;
using TPVec2 = OpenTP.Vector2;
using TPVec3 = OpenTP.Vector3;

/// <summary>
/// Static helpers that bridge the OpenTP/OpenTWI file parsers to Godot types.
/// Call TpiLoader.Init() before any other method.
/// </summary>
public static class TpiLoader
{
	private static OpenTP.BaseFileSystem? _fs;
	private const string MissingTexturePath = "generic/defaulttexture/NotFound.tga";

	/// <summary>Mount the game data directory (contains .wad files and loose assets).</summary>
	public static void Init( string dataPath )
	{
		// Logger must be set before any parser is called — parsers call Log.Info() etc.
		OpenTP.Common.GlobalNamespace.Log = new OpenTP.Logger();
		OpenTP.Logger.OnLog = ( _, msg ) => GD.Print( $"[Parser] {msg}" );

		_fs = new OpenTP.BaseFileSystem( dataPath );
		_fs.RegisterArchiveHandler<OpenTP.WadArchive>( ".wad" );
		OpenTP.Common.GlobalNamespace.FileSystem = _fs;
		GD.Print( $"[TpiLoader] Mounted: {dataPath}" );
		var fullDataPath = System.IO.Path.GetFullPath( dataPath );
		foreach ( var root in _fs.MountedRoots )
		{
			if ( string.Equals( root, fullDataPath, System.StringComparison.OrdinalIgnoreCase ) )
				continue;

			GD.Print( $"[TpiLoader] Mod override root: {root}" );
		}
	}

	/// <summary>Load a WAD-hosted or loose texture as an ImageTexture.
	/// Supports .wct (OpenTP custom wavelet format) and .fsh/.wct SHPI containers.</summary>
	public static ImageTexture? LoadTexture( string path )
	{
		if ( _fs == null ) { GD.PrintErr( "[TpiLoader] Not initialised" ); return null; }
		try
		{
			var resolvedPath = ResolveTexturePath( path );
			var bytes = _fs.ReadAllBytes( resolvedPath );

			if ( resolvedPath.EndsWith( ".png", System.StringComparison.OrdinalIgnoreCase ) || IsPng( bytes ) )
			{
				var png = new Image();
				png.LoadPngFromBuffer( bytes );
				return ImageTexture.CreateFromImage( png );
			}

			if ( resolvedPath.EndsWith( ".tga", System.StringComparison.OrdinalIgnoreCase ) )
			{
				var tga = new Image();
				tga.LoadTgaFromBuffer( bytes );
				return ImageTexture.CreateFromImage( tga );
			}

			OpenTP.TextureData data;

			// Detect SHPI container (EA .fsh format) vs the custom Bullfrog .wct wavelet format
			if ( bytes.Length >= 4 &&
				 bytes[0] == (byte)'S' && bytes[1] == (byte)'H' &&
				 bytes[2] == (byte)'P' && bytes[3] == (byte)'I' )
			{
				data = new OpenTP.ShpiFile( bytes ).Data;
			}
			else
			{
				data = new OpenTP.TextureFile( new System.IO.MemoryStream( bytes ) ).Data;
			}

			var img = Image.CreateFromData( data.Width, data.Height, false, Image.Format.Rgba8, data.Data );
			return ImageTexture.CreateFromImage( img );
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[TpiLoader] LoadTexture failed for {path}: {ex.Message}" );
			return TryLoadMissingTextureFallback( path );
		}
	}

	public static bool TextureExists( string path )
	{
		if ( _fs == null )
			return false;

		return _fs.FileExists( ResolveTexturePath( path ) );
	}

	/// <summary>Load a TGA/PNG image from the VFS as an ImageTexture.</summary>
	public static ImageTexture? LoadTgaTexture( string path )
	{
		if ( _fs == null ) return null;
		try
		{
			var bytes = _fs.ReadAllBytes( path );
			var img = new Image();
			if ( path.EndsWith( ".tga", System.StringComparison.OrdinalIgnoreCase ) )
				img.LoadTgaFromBuffer( bytes );
			else
				img.LoadPngFromBuffer( bytes );
			return ImageTexture.CreateFromImage( img );
		}
		catch
		{
			return TryLoadMissingTextureFallback( path );
		}
	}

	/// <summary>Load a TPC/FPC sprite sheet frame as an ImageTexture.</summary>
	public static ImageTexture? LoadTpcFrame( string path, int frameIndex = 0 )
	{
		if ( _fs == null ) { GD.PrintErr( "[TpiLoader] Not initialised" ); return null; }
		try
		{
			var bytes = _fs.ReadAllBytes( path );
			var tpc = new OpenTP.TPCFile( new System.IO.MemoryStream( bytes ) );
			OpenTP.TPCFile? fpc = TryLoadCompanionFpc( path );
			var rgba = tpc.DecodeCompositeFrame( frameIndex, fpc, out var frame );
			var img = Image.CreateFromData( frame.Width, frame.Height, false, Image.Format.Rgba8, rgba );
			return ImageTexture.CreateFromImage( img );
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[TpiLoader] LoadTpcFrame failed for {path}[{frameIndex}]: {ex.Message}" );
			return null;
		}
	}

	private static OpenTP.TPCFile? TryLoadCompanionFpc( string tpcPath )
	{
		if ( _fs == null )
			return null;

		string directory = System.IO.Path.GetDirectoryName( tpcPath )?.Replace( '\\', '/' ) ?? string.Empty;
		string stem = System.IO.Path.GetFileNameWithoutExtension( tpcPath );
		foreach ( string ext in new[] { ".fpc", ".FPC" } )
		{
			string candidate = string.IsNullOrEmpty( directory ) ? stem + ext : directory + "/" + stem + ext;
			if ( _fs.FileExists( candidate ) )
				return new OpenTP.TPCFile( new System.IO.MemoryStream( _fs.ReadAllBytes( candidate ) ) );
		}

		return null;
	}

	/// <summary>Load an MD2 model directly from an absolute file path (bypasses VFS).</summary>
	public static ArrayMesh? LoadMeshFromFile( string absolutePath )
	{
		try
		{
			return BuildMesh( new OpenTP.ModelFile( absolutePath ) );
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[TpiLoader] LoadMeshFromFile failed for {absolutePath}: {ex.Message}" );
			return null;
		}
	}

	/// <summary>Load a WAD-hosted MD2 model as an ArrayMesh (Y↔Z swap applied).</summary>
	public static ArrayMesh? LoadMesh( string path )
	{
		if ( _fs == null ) { GD.PrintErr( "[TpiLoader] Not initialised" ); return null; }
		try
		{
			var bytes = _fs.ReadAllBytes( path );
			return BuildMesh( new OpenTP.ModelFile( new System.IO.MemoryStream( bytes ) ) );
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[TpiLoader] LoadMesh failed for {path}: {ex.Message}" );
			return null;
		}
	}

	private static ArrayMesh BuildMesh( OpenTP.ModelFile model )
	{
		var combined = new ArrayMesh();
		foreach ( OpenTP.ModelFile.Mesh mesh in model.Meshes )
		{
			var arrays = new Godot.Collections.Array();
			arrays.Resize( (int)Godot.Mesh.ArrayType.Max );

			var verts = new GVec3[mesh.Vertices.Length];
			var uvs   = new GVec2[mesh.Vertices.Length];

			for ( int i = 0; i < mesh.Vertices.Length; i++ )
			{
				TPVec3 p = mesh.Vertices[i].Position;
				verts[i] = new GVec3( p.X, p.Y, -p.Z );
				TPVec2 uv = mesh.TexCoords[i];
				uvs[i] = new GVec2( uv.X, uv.Y );
			}

			arrays[(int)Godot.Mesh.ArrayType.Vertex] = verts;
			arrays[(int)Godot.Mesh.ArrayType.TexUV]  = uvs;

			if ( mesh.Normals?.Length > 0 )
			{
				var norms = new GVec3[mesh.Normals.Length];
				for ( int i = 0; i < mesh.Normals.Length; i++ )
				{
					TPVec3 n = mesh.Normals[i];
					norms[i] = new GVec3( n.X, n.Y, -n.Z );
				}
				arrays[(int)Godot.Mesh.ArrayType.Normal] = norms;
			}

			if ( mesh.Indices?.Length > 0 )
			{
				var idx = new int[mesh.Indices.Length];
				for ( int i = 0; i < mesh.Indices.Length; i++ )
					idx[i] = (int)mesh.Indices[i];
				arrays[(int)Godot.Mesh.ArrayType.Index] = idx;
			}

			combined.AddSurfaceFromArrays( Godot.Mesh.PrimitiveType.Triangles, arrays );
		}
		return combined;
	}

	private static string ResolveTexturePath( string path )
	{
		if ( _fs == null )
			return path;

		string normalized = path.Replace( '\\', '/' );
		string extension = System.IO.Path.GetExtension( normalized );
		string directory = System.IO.Path.GetDirectoryName( normalized )?.Replace( '\\', '/' ) ?? string.Empty;
		string stem = System.IO.Path.GetFileNameWithoutExtension( normalized );

		foreach ( var candidateExtension in new[] { ".png", ".tga", extension, ".fsh", ".wct" } )
		{
			if ( string.IsNullOrEmpty( candidateExtension ) )
				continue;

			string candidate = string.IsNullOrEmpty( directory )
				? $"{stem}{candidateExtension}"
				: $"{directory}/{stem}{candidateExtension}";
			if ( _fs.FileExists( candidate ) )
				return candidate;
		}

		return normalized;
	}

	public static ImageTexture? LoadMissingTexture()
	{
		if ( _fs == null )
			return null;

		try
		{
			if ( !_fs.FileExists( MissingTexturePath ) )
				return null;

			var bytes = _fs.ReadAllBytes( MissingTexturePath );
			var img = new Image();
			img.LoadTgaFromBuffer( bytes );
			return ImageTexture.CreateFromImage( img );
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[TpiLoader] Missing-texture fallback failed for {MissingTexturePath}: {ex.Message}" );
			return null;
		}
	}

	private static ImageTexture? TryLoadMissingTextureFallback( string originalPath )
	{
		if ( string.Equals( originalPath.Replace( '\\', '/' ), MissingTexturePath, System.StringComparison.OrdinalIgnoreCase ) )
			return null;

		var fallback = LoadMissingTexture();
		if ( fallback != null )
			GD.Print( $"[TpiLoader] Using missing-texture fallback for {originalPath} -> {MissingTexturePath}" );
		return fallback;
	}

	private static bool IsPng( byte[] bytes )
	{
		return bytes.Length >= 8 &&
			   bytes[0] == 0x89 &&
			   bytes[1] == (byte)'P' &&
			   bytes[2] == (byte)'N' &&
			   bytes[3] == (byte)'G' &&
			   bytes[4] == 0x0D &&
			   bytes[5] == 0x0A &&
			   bytes[6] == 0x1A &&
			   bytes[7] == 0x0A;
	}
}
