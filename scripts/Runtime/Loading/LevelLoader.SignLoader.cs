using Godot;
using OpenTWI.Files;
using System.Collections.Generic;

/// <summary>
/// Sign loading partial for LevelLoader.
/// Loads SGN (Sign Definition) files inline during WAD spawning and attaches
/// a <see cref="SignTextRenderer"/> to render font-based text on sign surfaces.
/// </summary>
public partial class LevelLoader
{
	/// <summary>
	/// Load an SGN file from the VFS. Returns null on failure or if not found.
	/// </summary>
	internal SgnFile? TryLoadSgnFile( string sgnVfsPath, string wadName )
	{
		if ( !_fs.FileExists( sgnVfsPath ) )
			return null;

		try
		{
			using var stream = new System.IO.MemoryStream( _fs.ReadAllBytes( sgnVfsPath ) );
			var sgn = SgnFile.Parse( stream );
			
			GD.Print( $"[LevelLoader] SGN {wadName}: font={sgn.Header.FontName} ({sgn.Header.Width}x{sgn.Header.Height}) | filename={sgn.Header.FontFilename}" );
			if ( sgn.Records.Count > 0 )
			{
				var rec = sgn.Records[0];
				GD.Print( $"[LevelLoader] SGN {wadName} Record[0]: width={rec.Width} offset=({rec.OffsetX},{rec.OffsetY},{rec.OffsetZ})" );
				
				// Try to extract font size from metrics (if available)
				if ( rec.FontMetrics.Length >= 4 )
				{
					int fontSize = System.BitConverter.ToInt32( rec.FontMetrics, 0 );
					GD.Print( $"[LevelLoader] SGN {wadName} font size hint: {fontSize}" );
				}
			}
			else
			{
				GD.PrintErr( $"[LevelLoader] SGN {wadName}: no valid records found" );
			}
			return sgn;
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[LevelLoader] Failed to parse SGN {wadName}: {ex.Message}" );
			return null;
		}
	}

	/// <summary>
	/// Scan all MeshInstance3D descendants of <paramref name="root"/> for surfaces
	/// whose texture name contains "sign" (case-insensitive), then spawn a
	/// <see cref="SignTextRenderer"/> child that renders the text on the next frame.
	/// </summary>
	internal void ApplySignsToChildren( Node3D root, string objectName, SgnFile sgn )
	{
		var targets = new List<(MeshInstance3D Mesh, int SurfaceIndex)>();

		foreach ( var mesh in EnumerateDescendants<MeshInstance3D>( root ) )
		{
			if ( !mesh.HasMeta( "SurfaceNames" ) )
				continue;

			var surfaceNames = mesh.GetMeta( "SurfaceNames" ).AsString().Split( '|' );
			for ( int i = 0; i < surfaceNames.Length; i++ )
			{
				// Collect ALL sign surfaces (sign01, sign02, etc) — render text to ALL of them
				if ( IsSignSurface( surfaceNames[i] ) )
				{
					targets.Add( (mesh, i) );
					GD.Print( $"[LevelLoader] {objectName}: will render text to sign surface '{surfaceNames[i]}'" );
				}
			}
			
			// Stop mesh iteration if we already have sign surfaces
			if ( targets.Count > 0 )
				break;
		}

		if ( targets.Count == 0 )
		{
			GD.Print( $"[LevelLoader] {objectName}: SGN present but no sign surfaces found" );
			return;
		}

		// Get mesh dimensions from AABB (first target mesh)
		var firstMesh = targets[0].Mesh;
		var aabb = firstMesh.GetMesh().GetAabb();
		float meshWidth = (float)aabb.Size.X;
		float meshHeight = (float)aabb.Size.Y;
		
		// SGN width/height are percentages (0-100), default to 100% (full size)
		float widthPercent = sgn.Header.Width > 0 ? sgn.Header.Width : 100f;
		float heightPercent = sgn.Header.Height > 0 ? sgn.Header.Height : 100f;

		// Calculate actual texture dimensions based on mesh size and percentages
		int w = (int)(meshWidth * (widthPercent / 100f));
		int h = (int)(meshHeight * (heightPercent / 100f));
		
		// Clamp to reasonable minimums (for rendering/readability)
		w = System.Math.Max( w, 128 );
		h = System.Math.Max( h, 128 );
		
		GD.Print( $"[LevelLoader] {objectName}: mesh AABB {meshWidth}x{meshHeight}, SGN {widthPercent}%x{heightPercent}% -> texture {w}x{h}" );

		// Resolve font path from the already-loaded font cache.
		string? fontPath = GetFontPath( sgn.Header.FontName );
		if ( fontPath == null && !string.IsNullOrEmpty( sgn.Header.FontFilename ) )
			fontPath = GetFontPath( System.IO.Path.GetFileNameWithoutExtension( sgn.Header.FontFilename ) );

		var renderer = new SignTextRenderer
		{
			Name                = $"{objectName}_sign",
			Text                = objectName,
			FontPath            = fontPath ?? "",
			Width               = w,
			Height              = h,
			Targets             = targets,
			TextColor           = Colors.White,       // Default: white text
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment   = VerticalAlignment.Center,
		};
		AddChild( renderer );

		GD.Print( $"[LevelLoader] {objectName}: queued sign render on {targets.Count} surface(s) as unified texture, font={sgn.Header.FontName}" );
	}

	private static bool IsSignSurface( string name ) =>
		name.Contains( "sign", System.StringComparison.OrdinalIgnoreCase );
}
