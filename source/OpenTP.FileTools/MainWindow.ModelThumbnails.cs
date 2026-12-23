using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	private static bool IsModelThumbnailNode( TreeNodeVM node ) =>
		node.Kind == NodeKind.WadArchive ||
		(node.Kind is NodeKind.File or NodeKind.WadFile &&
		 Path.GetExtension( node.Name ).Equals( ".md2", StringComparison.OrdinalIgnoreCase ));

	private string GetModelThumbnailCachePath( TreeNodeVM node )
	{
		string source = node.WadDiskPath ?? node.FullPath!;
		string directory = Path.GetDirectoryName( source )!;
		// Stat only the texture search locations, never hash or decode whole archives.
		var dependencies = new SortedSet<string>( StringComparer.Ordinal );
		if ( node.Kind == NodeKind.File )
			foreach ( var dir in EnumerateLocalTextureDirectories( directory ) )
				foreach ( var file in SafeEnumerateFiles( dir ).Where( IsTextureFile ) )
					dependencies.Add( file );
		foreach ( var candidate in EnumerateSharetexCandidates( directory ) )
		{
			if ( File.Exists( candidate ) ) dependencies.Add( candidate );
			else if ( Directory.Exists( candidate ) )
				foreach ( var dir in EnumerateSharedTextureDirectories( candidate ) )
					foreach ( var file in SafeEnumerateFiles( dir ).Where( IsTextureFile ) )
						dependencies.Add( file );
		}
		var stamp = new StringBuilder();
		foreach ( var path in dependencies )
		{
			var info = new FileInfo( path );
			stamp.Append( path ).Append( ':' ).Append( info.Length ).Append( ':' )
				.Append( info.LastWriteTimeUtc.Ticks ).Append( '\n' );
		}
		return ModelThumbnailCache.GetCachePath( source, node.InternalPath ?? "@" + node.Kind, stamp.ToString() );
	}

	// Called on a worker; only the short Control/raster pass is dispatched to the UI thread.
	private async Task<Bitmap?> LoadModelThumbnailAsync( TreeNodeVM node, string cachePath )
	{
		var cached = ModelThumbnailCache.TryRead( cachePath );
		if ( cached != null )
		{
			try
			{
				using var stream = new MemoryStream( cached, writable: false );
				return new Bitmap( stream );
			}
			catch { /* Truncated/invalid PNG: regenerate rather than poison the failure cache. */ }
		}

		WadArchive? wad = null;
		var textures = new Dictionary<string, Bitmap>( StringComparer.OrdinalIgnoreCase );
		try
		{
			ModelFile? model = null;
			TreeNodeVM modelNode = node;
			if ( node.Kind == NodeKind.WadArchive )
			{
				wad = new WadArchive( node.FullPath! );
				string stem = Path.GetFileNameWithoutExtension( node.Name );
				foreach ( var (file, path) in EnumerateThumbnailModels( wad.Root )
					.OrderBy( entry => ThumbnailModelRank( entry.Path, stem ) )
					.ThenBy( entry => entry.Path, StringComparer.OrdinalIgnoreCase ) )
				{
					try
					{
						using var stream = new MemoryStream( file.GetData(), writable: false );
						var candidate = new ModelFile( stream );
						if ( !candidate.Meshes.Any( mesh => mesh.Vertices.Length > 0 && mesh.Indices.Length >= 3 ) ) continue;
						model = candidate;
						modelNode = new TreeNodeVM( file.Name!, NodeKind.WadFile, node.FullPath!, path );
						break;
					}
					catch { /* Animation-only or unsupported entry: try the next geometry. */ }
				}
			}
			else if ( node.Kind == NodeKind.WadFile )
			{
				wad = new WadArchive( node.WadDiskPath! );
				var file = TreeNodeVM.FindWadFile( wad.Root, node.InternalPath! );
				if ( file == null ) return null;
				using var stream = new MemoryStream( file.GetData(), writable: false );
				model = new ModelFile( stream );
			}
			else
			{
				using var stream = File.OpenRead( node.FullPath! );
				model = new ModelFile( stream );
			}
			if ( model == null || !model.Meshes.Any( mesh => mesh.Indices.Length >= 3 ) ) return null;

			var needed = model.Meshes.SelectMany( mesh => mesh.Materials )
				.Select( material => NormalizeTextureLookupKey( material.Name ) )
				.Where( key => !string.IsNullOrEmpty( key ) ).ToHashSet( StringComparer.OrdinalIgnoreCase );
			// Own these bitmaps locally; do not race the interactive preview's shared cache.
			foreach ( var entry in EnumerateLocalPreviewTextures( modelNode, wad, needed )
				.Concat( EnumerateSharedPreviewTextures( modelNode, needed ) ) )
			{
				if ( !needed.Contains( entry.Key ) ) continue;
				try
				{
					textures[entry.Key] = LoadBitmapFromTextureFile( entry.ReadData(), entry.Extension, 256 );
					needed.Remove( entry.Key );
				}
				catch { /* Missing/unsupported texture: retain shaded geometry. */ }
				if ( needed.Count == 0 ) break;
			}

			var bitmap = await Dispatcher.UIThread.InvokeAsync( () =>
			{
				var view = new MeshViewControl();
				view.SetModel( model, textures );
				return view.RenderThumbnail( 192 );
			} );
			try
			{
				using var png = new MemoryStream();
				bitmap.Save( png );
				ModelThumbnailCache.TryWrite( cachePath, png.ToArray() );
				return bitmap;
			}
			catch { bitmap.Dispose(); throw; }
		}
		finally
		{
			foreach ( var bitmap in textures.Values ) bitmap.Dispose();
			wad?.Dispose();
		}
	}

	private static int ThumbnailModelRank( string path, string archiveStem )
	{
		string stem = Path.GetFileNameWithoutExtension( path );
		if ( stem.Equals( archiveStem, StringComparison.OrdinalIgnoreCase ) ) return 0;
		if ( stem.Equals( archiveStem + "m", StringComparison.OrdinalIgnoreCase ) ) return 1;
		return 2;
	}

	private static IEnumerable<(ArchiveFile File, string Path)> EnumerateThumbnailModels( ArchiveDirectory directory, string prefix = "" )
	{
		foreach ( var child in directory.Children )
		{
			string path = prefix + child.Name;
			if ( child is ArchiveDirectory dir )
			{
				foreach ( var entry in EnumerateThumbnailModels( dir, path + "/" ) ) yield return entry;
			}
			else if ( child is ArchiveFile file && Path.GetExtension( path ).Equals( ".md2", StringComparison.OrdinalIgnoreCase ) )
				yield return (file, path);
		}
	}
}
