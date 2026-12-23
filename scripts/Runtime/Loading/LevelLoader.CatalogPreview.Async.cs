using Godot;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

// Builds a preview template without stalling the menu: files are read on the main
// thread, textures and MD2 files are decoded on workers, and the meshes are
// spawned a few per frame.
public partial class LevelLoader
{
	private const double PreviewStepBudgetMs = 6;
	private readonly Dictionary<string, Task> _catalogPreviewPreparations = new();
	private int _catalogPreviewGeneration;

	/// <summary>Completes once <see cref="BuildCatalogPreviewNode"/> only has to clone.</summary>
	public Task PrepareCatalogPreviewAsync( string subDir, string wadName )
	{
		var definition = ResolveCatalogDefinition( subDir, wadName );
		if ( definition == null || HasCatalogPreviewTemplate( definition ) )
			return Task.CompletedTask;
		if ( _catalogPreviewPreparations.TryGetValue( definition.Id, out var pending ) && !pending.IsCompleted )
			return pending;
		return _catalogPreviewPreparations[definition.Id] = PrepareCatalogPreview( definition );
	}

	private bool HasCatalogPreviewTemplate( IGameObject definition )
		=> _catalogPreviewTemplateByObjectId.TryGetValue( definition.Id, out var template ) &&
		   GodotObject.IsInstanceValid( template );

	private async Task PrepareCatalogPreview( IGameObject definition )
	{
		// A level change drops every template, including the ones still being built.
		int generation = _catalogPreviewGeneration;
		bool Stale() => generation != _catalogPreviewGeneration || !IsInsideTree();

		await NextFrame();
		if ( Stale() || _fs == null || string.IsNullOrWhiteSpace( definition.WadPath ) ) return;

		await WarmWadTexturesAsync( definition.WadPath, Stale );
		if ( Stale() ) return;

		var parsed = await ParseModelsAsync( definition.WadPath );
		if ( Stale() || HasCatalogPreviewTemplate( definition ) ) return;

		var root = NewCatalogPreviewRoot( definition );
		var budget = Stopwatch.StartNew();
		foreach ( var _ in PopulateCatalogPreviewRoot( root, definition, parsed ) )
		{
			if ( budget.Elapsed.TotalMilliseconds < PreviewStepBudgetMs ) continue;
			PauseCompactAnimationsUnder( root );
			await NextFrame();
			// Placement or a test may have built the same template meanwhile.
			if ( Stale() || HasCatalogPreviewTemplate( definition ) )
			{
				ReleaseCatalogPreviewNode( root );
				root.QueueFree();
				return;
			}
			budget.Restart();
		}
		StoreCatalogPreviewTemplate( definition, root );
	}

	private async Task NextFrame() => await ToSignal( GetTree(), SceneTree.SignalName.ProcessFrame );

	private async Task WarmWadTexturesAsync( string wadPath, System.Func<bool> stale )
	{
		if ( _wadTextureCache.ContainsKey( wadPath ) ) return;

		var cache = new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );
		foreach ( var sub in TextureSubdirs )
		{
			string[] files;
			try { files = _fs.GetFiles( sub.Length == 0 ? wadPath : $"{wadPath}/{sub}" ); }
			catch { continue; }
			var batch = ReadTextureJobs( files, null );
			await Task.Run( () => DecodeTextureJobs( batch ) );
			if ( stale() ) return;
			foreach ( var (name, texture) in CreateTextures( batch ) )
				cache[name] = texture;
		}
		_wadTextureCache.TryAdd( wadPath, cache );
	}

	private async Task<Dictionary<string, OpenTP.ModelFile>> ParseModelsAsync( string wadPath )
	{
		var files = new List<(string Path, byte[] Data)>();
		try
		{
			foreach ( var file in _fs.GetFiles( wadPath ).Where( f => f.EndsWith( ".MD2", System.StringComparison.OrdinalIgnoreCase ) ) )
			{
				var path = $"{wadPath}/{System.IO.Path.GetFileName( file )}";
				files.Add( (path, _fs.ReadAllBytes( path )) );
			}
		}
		catch ( System.IO.IOException ) { /* the loader reads and reports what is missing */ }

		return await Task.Run( () =>
		{
			var parsed = new Dictionary<string, OpenTP.ModelFile>( System.StringComparer.OrdinalIgnoreCase );
			foreach ( var (path, data) in files )
			{
				try { parsed[path] = new OpenTP.ModelFile( new System.IO.MemoryStream( data ) ); }
				catch ( System.Exception ) { /* the loader parses it again and reports why */ }
			}
			return parsed;
		} );
	}
}
