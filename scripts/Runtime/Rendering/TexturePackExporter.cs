using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

/// <summary>Writes every original picture once, named for the flat texture pack, with a searchable page.</summary>
public partial class TexturePackExporter : RefCounted
{
	private sealed record Picture( string Key, int Width, int Height, List<string> Uses );

	private readonly SortedDictionary<string, Picture> _pictures = new( StringComparer.Ordinal );
	// Archive path without extension, lower case, to key: used to convert path overrides.
	private readonly Dictionary<string, string> _keyByPath = new();
	private int _unreadable;

	/// <param name="adopt">Folder under mods/ whose path overrides are converted to flat names, or empty.</param>
	public string Export( string dataDirectory, string output, string adopt )
	{
		TpiLoader.Init( dataDirectory );
		Directory.CreateDirectory( output );
		// Godot must not import thousands of reference pictures.
		File.WriteAllText( Path.Combine( output, ".gdignore" ), "" );
		var root = Path.GetFullPath( dataDirectory );
		// What the engine reads: the game data, then each mod archive over it (highest name wins).
		var sources = new Dictionary<string, Func<byte[]>>( StringComparer.OrdinalIgnoreCase );
		Collect( root, sources, archivesOnly: false );
		var mods = Path.Combine( root, "mods" );
		if ( Directory.Exists( mods ) )
			foreach ( var mod in Directory.GetDirectories( mods ).OrderBy( Path.GetFileName, StringComparer.OrdinalIgnoreCase ) )
				Collect( mod, sources, archivesOnly: true );
		foreach ( var (path, read) in sources.OrderBy( e => e.Key, StringComparer.OrdinalIgnoreCase ) )
			Add( path, read, sources.ContainsKey, output );

		var report = adopt.Length == 0 ? "" : Adopt( Path.Combine( root, "mods", adopt ) );
		WritePage( root, output );
		return $"{_pictures.Count} pictures, {_pictures.Values.Sum( p => p.Uses.Count )} uses, {_unreadable} unreadable{report}\n{Path.Combine( output, "index.html" )}";
	}

	private static bool IsTexture( string name ) =>
		Path.GetExtension( name ).ToLowerInvariant() is ".tga" or ".fsh" or ".wct";

	private static void Collect( string root, Dictionary<string, Func<byte[]>> sources, bool archivesOnly )
	{
		foreach ( var file in Directory.EnumerateFiles( root, "*", SearchOption.AllDirectories ) )
		{
			var relative = Path.GetRelativePath( root, file ).Replace( '\\', '/' );
			var parts = relative.Split( '/' );
			if ( parts[0] == "mods" || parts.Any( p => p.StartsWith( '.' ) ) ) continue;
			if ( !file.EndsWith( ".wad", StringComparison.OrdinalIgnoreCase ) )
			{
				if ( !archivesOnly && IsTexture( file ) ) sources[relative] = () => File.ReadAllBytes( file );
				continue;
			}
			var archive = new OpenTP.WadArchive( file );
			void Walk( string directory )
			{
				foreach ( var name in archive.GetFiles( directory ) )
				{
					if ( !IsTexture( name ) ) continue;
					var inner = directory.Length == 0 ? name : $"{directory}/{name}";
					sources[$"{relative}/{inner}"] = () => archive.GetFile( inner ).GetData();
				}
				foreach ( var child in archive.GetDirectories( directory ) )
					Walk( directory.Length == 0 ? child : $"{directory}/{child}" );
			}
			Walk( "" );
		}
	}

	private void Add( string path, Func<byte[]> read, Func<string, bool> exists, string output )
	{
		if ( TexturePack.BigPath( path, exists ) != null ) return;
		try
		{
			var (width, height, rgba) = TexturePack.Decode( read(), path );
			var key = TexturePack.Key( path, width, height, rgba );
			if ( !_pictures.TryGetValue( key, out var picture ) )
			{
				_pictures[key] = picture = new Picture( key, width, height, new List<string>() );
				using var image = Godot.Image.CreateFromData( width, height, false, Godot.Image.Format.Rgba8, rgba );
				image.SavePng( Path.Combine( output, key + ".png" ) );
			}
			picture.Uses.Add( path );
			_keyByPath[Path.ChangeExtension( path, null ).ToLowerInvariant()] = key;
		}
		catch ( Exception e )
		{
			_unreadable++;
			GD.Print( $"[TexturePackExporter] {path}: {e.Message}" );
		}
	}

	// Copies each path override to its flat name, then parks the old file outside any data path.
	private string Adopt( string pack )
	{
		if ( !Directory.Exists( pack ) ) return $"\nno pack at {pack}";
		var flat = Path.Combine( pack, "textures" );
		Directory.CreateDirectory( flat );
		File.WriteAllText( Path.Combine( flat, ".gdignore" ), "" );
		int converted = 0;
		var left = new List<string>();
		var installed = new HashSet<string>( TexturePack.ReplacementFiles( flat )
			.Select( file => Path.GetFileNameWithoutExtension( file ) ), StringComparer.OrdinalIgnoreCase );
		foreach ( var file in TexturePack.ReplacementFiles( pack ).ToArray() )
		{
			var relative = Path.GetRelativePath( pack, file ).Replace( '\\', '/' );
			if ( relative.StartsWith( "textures/" ) || relative.StartsWith( "_old/" ) ) continue;
			var stem = Path.ChangeExtension( relative, null ).ToLowerInvariant();
			// A file dropped beside the archive's textures/ folder was meant for it.
			var beside = $"{Path.GetDirectoryName( stem )?.Replace( '\\', '/' )}/textures/{Path.GetFileName( stem )}";
			if ( !_keyByPath.TryGetValue( stem, out var key ) && !_keyByPath.TryGetValue( beside, out key ) )
			{
				left.Add( relative );
				continue;
			}
			var target = Path.Combine( flat, key + Path.GetExtension( file ).ToLowerInvariant() );
			// Two different replacements for one picture: keep the second as a path override.
			if ( !installed.Add( key ) && (!File.Exists( target ) || !File.ReadAllBytes( target ).AsSpan().SequenceEqual( File.ReadAllBytes( file ) )) )
			{
				left.Add( relative );
				continue;
			}
			File.Copy( file, target, true );
			var old = Path.Combine( pack, "_old", relative );
			Directory.CreateDirectory( Path.GetDirectoryName( old )! );
			File.Move( file, old, true );
			if ( File.Exists( file + ".import" ) ) File.Move( file + ".import", old + ".import", true );
			converted++;
		}
		return $"\n{converted} pack file(s) converted to {flat}" +
			(left.Count == 0 ? "" : $"\nleft in place: {string.Join( ", ", left )}");
	}

	private void WritePage( string dataDirectory, string output )
	{
		var packed = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		var mods = Path.Combine( dataDirectory, "mods" );
		if ( Directory.Exists( mods ) )
			foreach ( var pack in Directory.GetDirectories( mods ) )
				if ( Directory.Exists( Path.Combine( pack, "textures" ) ) )
					foreach ( var file in TexturePack.ReplacementFiles( Path.Combine( pack, "textures" ) ) )
						packed.Add( Path.GetFileNameWithoutExtension( file ) );

		var data = JsonSerializer.Serialize( _pictures.Values.Select( p => new
		{
			k = p.Key, s = $"{p.Width}x{p.Height}", u = p.Uses, p = packed.Contains( p.Key )
		} ) );
		File.WriteAllText( Path.Combine( output, "index.html" ), $$"""
			<!doctype html>
			<meta charset="utf-8">
			<title>Textures OpenTPI</title>
			<style>
			body { font: 13px sans-serif; background: #222; color: #ddd; margin: 16px }
			header { position: sticky; top: 0; background: #222; padding: 8px 0 }
			input[type=search] { width: 320px; padding: 6px }
			main { display: grid; grid-template-columns: repeat(auto-fill, minmax(170px, 1fr)); gap: 10px }
			figure { margin: 0; background: #333; padding: 8px; overflow-wrap: anywhere }
			img { width: 100%; height: 140px; object-fit: contain; image-rendering: pixelated; background: repeating-conic-gradient(#555 0 25%, #444 0 50%) 0 0/16px 16px }
			figure.packed { outline: 2px solid #5c5 }
			small { color: #999; display: block }
			</style>
			<header><input type="search" id="q" placeholder="ticket, walrus, water..." autofocus>
			<label><input type="checkbox" id="mine"> dans mon pack</label> <span id="n"></span></header>
			<main id="m"></main>
			<script>
			const all = {{data}};
			const m = document.getElementById('m'), q = document.getElementById('q'), mine = document.getElementById('mine');
			const cards = all.map(t => {
			  const f = document.createElement('figure');
			  if (t.p) f.className = 'packed';
			  const i = document.createElement('img'); i.loading = 'lazy'; i.src = t.k + '.png';
			  const c = document.createElement('figcaption'); c.textContent = t.k + '.png';
			  const s = document.createElement('small');
			  const places = [...new Set(t.u.map(u => u.replace(/^levels\//, '').replace(/\/(textures|pathtex|gtexture)\/[^/]*$/, '')))];
			  s.textContent = t.s + ' · ' + places.slice(0, 4).join(', ') + (places.length > 4 ? ' +' + (places.length - 4) : '');
			  s.title = t.u.join('\n');
			  f.append(i, c, s); m.append(f);
			  return [f, (t.k + ' ' + t.u.join(' ')).toLowerCase(), t.p];
			});
			function show() {
			  const words = q.value.toLowerCase().split(/\s+/).filter(Boolean);
			  let n = 0;
			  for (const [f, text, packed] of cards) {
			    const ok = words.every(w => text.includes(w)) && (!mine.checked || packed);
			    f.hidden = !ok; if (ok) n++;
			  }
			  document.getElementById('n').textContent = n + ' images';
			}
			q.oninput = mine.onchange = show; show();
			</script>
			""" );
	}
}
