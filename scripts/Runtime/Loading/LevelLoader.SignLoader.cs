using Godot;
using OpenTWI.Files;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Sign loading partial for LevelLoader.
/// Loads SGN (Sign Definition) files inline during WAD spawning and attaches
/// a <see cref="SignTextRenderer"/> to render font-based text on sign surfaces.
/// </summary>
public partial class LevelLoader
{
	private const string DebugSignText = "Hello\nWorld";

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
				
				int fontSize = GuessFontSizeHint( rec.FontMetrics, System.Math.Max( rec.Width, 64 ), (int)sgn.Header.Height );
				GD.Print( $"[LevelLoader] SGN {wadName} font size hint: {fontSize}" );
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
	/// whose texture name appears to be the primary text-bearing sign surface, then spawn a
	/// <see cref="SignTextRenderer"/> child that renders the text on the next frame.
	/// </summary>
	internal void ApplySignsToChildren( Node3D root, string objectName, SgnFile sgn, string? displayName = null )
	{
		var groups = new Dictionary<(MeshInstance3D Mesh, string GroupKey), List<(MeshInstance3D Mesh, int SurfaceIndex, string SurfaceName, int Score, int Sequence)>>(
			new SignSurfaceGroupComparer() );

		foreach ( var mesh in EnumerateDescendants<MeshInstance3D>( root ) )
		{
			if ( !mesh.HasMeta( "SurfaceNames" ) )
				continue;

			var surfaceNames = mesh.GetMeta( "SurfaceNames" ).AsString().Split( '|' );
			for ( int i = 0; i < surfaceNames.Length; i++ )
			{
				int score = ScoreSignSurface( surfaceNames[i] );
				if ( score <= 0 )
					continue;

				string groupKey = GetSignSurfaceGroupKey( surfaceNames[i] );
				int sequence = GetSignSurfaceSequence( surfaceNames[i] );
				var key = (mesh, groupKey);
				if ( !groups.TryGetValue( key, out var list ) )
				{
					list = new();
					groups[key] = list;
				}

				list.Add( (mesh, i, surfaceNames[i], score, sequence) );
			}
		}

		if ( groups.Count == 0 )
		{
			GD.Print( $"[LevelLoader] {objectName}: SGN present but no sign surfaces found" );
			return;
		}

		var bestGroup = groups
			.OrderByDescending( pair => pair.Value.Sum( entry => entry.Score ) + ((pair.Value.Count > 1) ? 150 : 0) )
			.ThenByDescending( pair => pair.Value.Count )
			.First().Value
			.OrderBy( entry => entry.Sequence )
			.ThenBy( entry => entry.SurfaceName, System.StringComparer.OrdinalIgnoreCase )
			.ToList();

		var targets = bestGroup
			.Select( entry => (entry.Mesh, entry.SurfaceIndex) )
			.ToList();

		var record = sgn.Records.FirstOrDefault();
		int w = SanitizeTextureDimension( (int)sgn.Header.Width, 512 );
		int h = SanitizeTextureDimension( (int)sgn.Header.Height, 256 );
		bool spansMultipleSurfaces = targets.Count > 1;
		int textWidth = spansMultipleSurfaces
			? w
			: record != null && record.Width > 0
				? System.Math.Clamp( record.Width, 64, w )
				: System.Math.Clamp( w / 2, 64, w );
		int offsetX = spansMultipleSurfaces ? 0 : record?.OffsetX ?? 0;
		int offsetY = record?.OffsetY ?? 0;
		int fontSize = GuessFontSizeHint( record?.FontMetrics, textWidth, h );
		var (textColor, outlineColor, outlineSize) = ResolveSignPalette( sgn );
		string signText = DebugSignText;

		// Resolve font path from the already-loaded font cache. Filename is usually the most stable key.
		string? fontPath = null;
		if ( !string.IsNullOrWhiteSpace( sgn.Header.FontFilename ) )
			fontPath = GetFontPath( System.IO.Path.GetFileNameWithoutExtension( sgn.Header.FontFilename ) );
		if ( fontPath == null )
			fontPath = GetFontPath( sgn.Header.FontName );
		if ( fontPath == null && !string.IsNullOrEmpty( sgn.Header.FontFilename ) )
			fontPath = GetFontPath( sgn.Header.FontFilename );

		var renderer = new SignTextRenderer
		{
			Name                = $"{objectName}_sign",
			Text                = signText,
			FontPath            = fontPath ?? "",
			Width               = w,
			Height              = h,
			Targets             = targets,
			SplitAcrossTargets  = spansMultipleSurfaces,
			TextColor           = textColor,
			OutlineColor        = outlineColor,
			OutlineSize         = outlineSize,
			FontSize            = fontSize,
			TextRect            = new Rect2I( (w - textWidth) / 2 + offsetX, offsetY, textWidth, h ),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment   = VerticalAlignment.Center,
		};
		AddChild( renderer );

		foreach ( var surfaceGroup in targets.GroupBy( target => target.Mesh ) )
			SuppressTextureSwapAnimators( surfaceGroup.Key, surfaceGroup.Select( target => target.SurfaceIndex ).ToHashSet() );

		GD.Print( $"[LevelLoader] {objectName}: queued sign render for '{signText.Replace( '\n', ' ' )}' on {targets.Count} surface(s) ({w}x{h}, textWidth={textWidth}, fontSize={fontSize})" );
	}

	private static int SanitizeTextureDimension( int value, int fallback )
	{
		if ( value <= 0 )
			return fallback;

		return System.Math.Clamp( value, 64, 1024 );
	}

	private static string GetSignSurfaceGroupKey( string surfaceName )
	{
		if ( string.IsNullOrWhiteSpace( surfaceName ) )
			return string.Empty;

		int index = surfaceName.Length - 1;
		while ( index >= 0 && char.IsDigit( surfaceName[index] ) )
			index--;
		if ( index < surfaceName.Length - 1 )
			return surfaceName[..(index + 1)].ToLowerInvariant();
		return surfaceName.ToLowerInvariant();
	}

	private static int GetSignSurfaceSequence( string surfaceName )
	{
		if ( string.IsNullOrWhiteSpace( surfaceName ) )
			return int.MaxValue;

		int index = surfaceName.Length - 1;
		while ( index >= 0 && char.IsDigit( surfaceName[index] ) )
			index--;
		if ( index == surfaceName.Length - 1 )
			return 0;
		if ( int.TryParse( surfaceName[(index + 1)..], out int parsed ) )
			return parsed;
		return int.MaxValue;
	}

	private static int ScoreSignSurface( string name )
	{
		if ( string.IsNullOrWhiteSpace( name ) || !name.Contains( "sign", System.StringComparison.OrdinalIgnoreCase ) )
			return int.MinValue;

		int score = 10;

		if ( name.Contains( "ansign2", System.StringComparison.OrdinalIgnoreCase ) || name.Contains( "sign2", System.StringComparison.OrdinalIgnoreCase ) )
			score += 120;
		else if ( name.Contains( "ansign1", System.StringComparison.OrdinalIgnoreCase ) || name.Contains( "sign1", System.StringComparison.OrdinalIgnoreCase ) )
			score += 100;
		else if ( name.Equals( "sign", System.StringComparison.OrdinalIgnoreCase ) )
			score += 90;
		else
			score += 60;

		if ( name.Contains( "bak", System.StringComparison.OrdinalIgnoreCase ) || name.Contains( "back", System.StringComparison.OrdinalIgnoreCase ) )
			score -= 200;
		if ( name.Contains( "post", System.StringComparison.OrdinalIgnoreCase ) || name.Contains( "pole", System.StringComparison.OrdinalIgnoreCase ) )
			score -= 80;
		if ( name.Contains( "shadow", System.StringComparison.OrdinalIgnoreCase ) )
			score -= 40;

		return score;
	}

	private static int GuessFontSizeHint( byte[]? fontMetrics, int textWidth, int textureHeight )
	{
		int fallback = System.Math.Clamp( System.Math.Min( textWidth / 3, textureHeight / 5 ), 18, 64 );
		if ( fontMetrics == null || fontMetrics.Length < sizeof( float ) )
			return fallback;

		float best = 0f;
		for ( int offset = 0; offset <= fontMetrics.Length - sizeof( float ); offset += sizeof( float ) )
		{
			float value = System.BitConverter.ToSingle( fontMetrics, offset );
			if ( !float.IsFinite( value ) )
				continue;
			if ( value < 8f || value > 96f )
				continue;
			if ( value > best )
				best = value;
		}

		if ( best <= 0f )
			return fallback;

		return System.Math.Clamp( (int)System.MathF.Round( best ), 18, 96 );
	}

	private static (Color TextColor, Color OutlineColor, int OutlineSize) ResolveSignPalette( SgnFile sgn )
	{
		string fontKey = $"{sgn.Header.FontName} {sgn.Header.FontFilename}".ToLowerInvariant();
		if ( fontKey.Contains( "atmosphere" ) || fontKey.Contains( "atmoi" ) )
			return ( new Color( 0.58f, 0.84f, 0.98f, 1f ), new Color( 0.16f, 0.29f, 0.43f, 1f ), 3 );
		if ( fontKey.Contains( "arial" ) )
			return ( new Color( 0.97f, 0.88f, 0.72f, 1f ), new Color( 0.47f, 0.18f, 0.12f, 1f ), 3 );

		return ( new Color( 0.96f, 0.93f, 0.84f, 1f ), new Color( 0.18f, 0.13f, 0.1f, 1f ), 2 );
	}

	private static void SuppressTextureSwapAnimators( MeshInstance3D mesh, HashSet<int> signSurfaceIndices )
	{
		foreach ( var child in mesh.GetChildren() )
		{
			if ( child is not TextureSwapAnimator animator )
				continue;

			var remaining = animator.SurfaceIndices
				.Where( surfaceIndex => !signSurfaceIndices.Contains( surfaceIndex ) )
				.ToArray();
			if ( remaining.Length == animator.SurfaceIndices.Length )
				continue;

			animator.SurfaceIndices = remaining;
			animator.IsPlaying = false;
			animator.SetMeta( "dbg_sign_override", true );
			if ( remaining.Length == 0 )
				animator.QueueFree();
		}
	}

	private sealed class SignSurfaceGroupComparer : IEqualityComparer<(MeshInstance3D Mesh, string GroupKey)>
	{
		public bool Equals( (MeshInstance3D Mesh, string GroupKey) x, (MeshInstance3D Mesh, string GroupKey) y ) =>
			ReferenceEquals( x.Mesh, y.Mesh ) &&
			string.Equals( x.GroupKey, y.GroupKey, System.StringComparison.Ordinal );

		public int GetHashCode( (MeshInstance3D Mesh, string GroupKey) obj ) =>
			System.HashCode.Combine( obj.Mesh.GetInstanceId(), obj.GroupKey );
	}
}
