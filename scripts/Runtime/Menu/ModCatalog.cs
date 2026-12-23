using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

/// <summary>A folder of mods/, described by its optional mod.json.</summary>
public sealed record ModInfo( string Folder, string Name, string Description, string Version, string? Icon, bool Broken );

/// <summary>
/// Reads the manifests of mods/:
/// <c>{ "name": "...", "description": "...", "version": "1.0", "icon": "icon.png" }</c>.
/// Every field is optional.
/// </summary>
public static class ModCatalog
{
	public const string Manifest = "mod.json";

	public static List<ModInfo> Scan( string modsDirectory )
		=> Directory.Exists( modsDirectory )
			? Directory.GetDirectories( modsDirectory ).Select( Read )
				.OrderBy( mod => mod.Folder, StringComparer.OrdinalIgnoreCase ).ToList()
			: new List<ModInfo>();

	public static ModInfo Read( string directory )
	{
		string folder = Path.GetFileName( directory );
		var mod = new ModInfo( folder, folder, "", "", null, false );
		string manifest = Path.Combine( directory, Manifest );
		string? icon = "icon.png";
		if ( File.Exists( manifest ) )
		{
			try
			{
				using var json = JsonDocument.Parse( File.ReadAllText( manifest ),
					new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip } );
				string? Field( string name )
					=> json.RootElement.TryGetProperty( name, out var value ) && value.ValueKind != JsonValueKind.Null
						? value.ToString() : null;
				mod = mod with
				{
					Name = Field( "name" ) is { Length: > 0 } title ? title : folder,
					Description = Field( "description" ) ?? "",
					Version = Field( "version" ) ?? "",
				};
				icon = Field( "icon" ) ?? icon;
			}
			catch ( Exception e ) when ( e is JsonException or InvalidOperationException or IOException )
			{
				mod = mod with { Broken = true };
			}
		}
		// The picture has to be one of the mod's own files.
		string root = Path.GetFullPath( directory ) + Path.DirectorySeparatorChar;
		string picture = Path.GetFullPath( Path.Combine( directory, icon ) );
		return picture.StartsWith( root, StringComparison.Ordinal ) && File.Exists( picture )
			? mod with { Icon = picture }
			: mod;
	}
}
