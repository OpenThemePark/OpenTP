using Godot;
using OpenTP.Files;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Sign loading partial for LevelLoader.
/// Loads SGN (Sign Definition) files inline during WAD spawning and attaches
/// a <see cref="SignTextRenderer"/> to render font-based text on sign surfaces.
/// </summary>
public partial class LevelLoader
{
	private string _parkName = "";
	private (Node3D Root, string Name, SgnFile Sign)? _gateSign;
	private readonly Dictionary<string, FontFile> _signFonts = new(System.StringComparer.OrdinalIgnoreCase);
	[Export] public string ParkName
	{
		get => _parkName;
		set
		{
			_parkName = value?.Trim() ?? "";
			if (_gateSign is {} gate && IsInstanceValid(gate.Root) && gate.Root.IsInsideTree())
				ApplySignsToChildren(gate.Root, gate.Name, gate.Sign);
		}
	}

	private FontFile? LoadSignFont(string filename)
	{
		if (string.IsNullOrWhiteSpace(filename) || System.IO.Path.GetFileName(filename) != filename) return null;
		if (_signFonts.TryGetValue(filename, out var cached)) return cached;
		string path = $"fonts/{filename}";
		if (!_fs.FileExists(path)) return null;
		var font = new FontFile { Data = _fs.ReadAllBytes(path), Antialiasing = TextServer.FontAntialiasing.Gray };
		if (font.GetFontName().Length == 0) return null;
		_signFonts[filename] = font;
		return font;
	}
	private void ApplyCatalogSign(Node3D root, IGameObject definition)
	{
		var dir = $"{ResolveCategoryDir(definition.SubDir)}/{definition.WadName}";
		var path = ResolveCaseInsensitiveCompanionPath(dir, $"{definition.WadName}.sgn");
		var sgn = TryLoadSgnFile(path, definition.WadName);
		if (sgn != null)
			ApplySignsToChildren(root, definition.WadName, sgn,
				UiText.ObjectSign(definition.Metadata?.Id ?? 0) ?? definition.Metadata?.Name);
	}

	private int _signGateId;
	private readonly System.Runtime.CompilerServices.ConditionalWeakTable<SgnFile, byte[]> _signSources = new();
	private string _signLevel = "";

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
			_signSources.Add(sgn, stream.ToArray());
			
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
		if (DisplayServer.GetName() == "headless") return;
		var groups = new Dictionary<(MeshInstance3D Mesh, string GroupKey), List<(MeshInstance3D Mesh, int SurfaceIndex, string SurfaceName, int Score, int Sequence)>>(
			new SignSurfaceGroupComparer() );

		foreach ( var mesh in EnumerateDescendants<MeshInstance3D>( root ) )
		{
			if ( !mesh.HasMeta( "SurfaceNames" ) )
				continue;

			var surfaceNames = mesh.GetMeta( "SurfaceNames" ).AsString().Split( '|' );
			// A gate to another park has painted "iwsign" panels beside its blank boards.
			bool gateBoards = root.GetMeta( "gate_to", 0 ).AsInt32() > 0;
			for ( int i = 0; i < surfaceNames.Length; i++ )
			{
				int score = ScoreSignSurface( surfaceNames[i] );
				if ( score <= 0 || gateBoards && surfaceNames[i].StartsWith( "iw", System.StringComparison.OrdinalIgnoreCase ) )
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

		var ordered = groups
			.OrderByDescending( pair => pair.Value.Sum( entry => entry.Score ) + ((pair.Value.Count > 1) ? 150 : 0) )
			.ThenByDescending( pair => pair.Value.Count )
			.Select( pair => pair.Value
				.OrderBy( entry => entry.Sequence )
				.ThenBy( entry => entry.SurfaceName, System.StringComparer.OrdinalIgnoreCase )
				.Select( entry => (entry.Mesh, entry.SurfaceIndex) )
				.ToList() )
			.ToList();

		// A model may carry several boards; each sign1/sign2 pair is a board of its own.
		var boards = ordered.Where( board => board.Count > 1 ).ToList();
		if ( boards.Count == 0 )
			boards.Add( ordered[0] );
		foreach ( var board in boards )
			AddSignBoard( root, objectName, sgn, displayName, board );
	}

	private void AddSignBoard( Node3D root, string objectName, SgnFile sgn, string? displayName,
		List<(MeshInstance3D Mesh, int SurfaceIndex)> targets )
	{

		var record = sgn.Records.FirstOrDefault();
		int w = SanitizeTextureDimension( (int)sgn.Header.Width, 512 );
		int h = SanitizeTextureDimension( (int)sgn.Header.Height, 256 );
		bool spansMultipleSurfaces = targets.Count > 1;
		// Adjacent UV panels share one canvas. SGN's negative LOGFONT height
		// is not a screen-space Y coordinate.
		int textWidth = spansMultipleSurfaces ? checked(w * 2) : w;
		int fontSize = record?.OffsetY is < 0 and >= -1024 ? -record.OffsetY : h / 2;
		var (textColor, outlineColor, outlineSize) = ResolveSignPalette( sgn );
		bool gate = _signGateId > 0 && root.HasMeta("dbg_sam_id") &&
			root.GetMeta("dbg_sam_id").AsInt32() == _signGateId;
		if (root.HasMeta("dbg_sam_id")) displayName = UiText.ObjectSign(root.GetMeta("dbg_sam_id").AsInt32()) ?? displayName;
		// Its board names the park it leads to, after that park's entrance (id x601). The
		// obstacle's own name is its operation's; the original board was not observed.
		int leadsTo = root.GetMeta("gate_to", 0).AsInt32();
		if (leadsTo > 0) displayName = UiText.ObjectSign(leadsTo * 1000 + 601) ?? displayName;
		if (gate) _gateSign = (root, objectName, sgn);
		string signText = gate
			? (string.IsNullOrWhiteSpace(ParkName) ? IslandName(_signLevel) ?? UiText.ObjectSign(_signGateId) ?? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(_signLevel) : ParkName)
			: (string.IsNullOrWhiteSpace(displayName) ? objectName : displayName.Trim());

		// Resolve font path from the already-loaded font cache. Filename is usually the most stable key.
		string? fontPath = null;
		if ( !string.IsNullOrWhiteSpace( sgn.Header.FontFilename ) )
			fontPath = GetFontPath( System.IO.Path.GetFileNameWithoutExtension( sgn.Header.FontFilename ) );
		if ( fontPath == null )
			fontPath = GetFontPath( sgn.Header.FontName );
		if ( fontPath == null && !string.IsNullOrEmpty( sgn.Header.FontFilename ) )
			fontPath = GetFontPath( sgn.Header.FontFilename );

		_signSources.TryGetValue(sgn, out var raw);
		// SGN v101 stores a second face/file pair at 0x1c5/0x205.
		string secondFile = raw is { Length: >= 0x245 }
			? System.Text.Encoding.ASCII.GetString(raw, 0x205, 64).Split('\0')[0] : "";
		// Screenshot-based substitute for the two verified Science boards.
		// The installed game's GDI font selection has not been traced.
		bool matchReference = _signLevel.Equals("science", System.StringComparison.OrdinalIgnoreCase)
			&& (gate || objectName.Equals("bellows", System.StringComparison.OrdinalIgnoreCase));
		var referenceFace = matchReference ? LoadSignFont("ARIAL.TTF") : null;
		var renderer = new SignTextRenderer
		{
			Name                = $"{objectName}_sign",
			Text                = signText,
			StyleData           = raw,
			SecondFont          = referenceFace ?? LoadSignFont(secondFile),
			FontPath            = fontPath ?? "",
			SignFont            = referenceFace ?? LoadSignFont(sgn.Header.FontFilename),
			Width               = textWidth,
			Height              = h,
			Targets             = targets,
			SplitAcrossTargets  = spansMultipleSurfaces,
			TextColor           = textColor,
			OutlineColor        = outlineColor,
			OutlineSize         = outlineSize,
			FontSize            = fontSize,
			TextRect            = new Rect2I( 0, 0, textWidth, h ),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment   = VerticalAlignment.Center,
		};
		AddChild( renderer );

		foreach ( var surfaceGroup in targets.GroupBy( target => target.Mesh ) )
			SuppressTextureSwapAnimators( surfaceGroup.Key, surfaceGroup.Select( target => target.SurfaceIndex ).ToHashSet() );

		if ( OS.IsStdOutVerbose() )
			GD.Print( $"[LevelLoader] {objectName}: queued sign render for '{signText.Replace( '\n', ' ' )}' on {targets.Count} surface(s) ({textWidth}x{h}, font={renderer.SignFont?.GetFontName() ?? fontPath}, fontSize={fontSize})" );
	}

	// The island parks are named by their lobby record. Their gate ids are those of the
	// Theme Park Inc parks, so the sign table would give them the wrong name.
	private string? IslandName( string level )
	{
		var path = $"lobby.wad/{level.ToLowerInvariant()}.txt";
		if ( !_fs.FileExists( path ) )
			return null;
		var island = System.Text.RegularExpressions.Regex.Match( _fs.ReadAllText( path ),
			@"ISLAND\(\d+,""[^""]+"",""[^""]+"",""[^""]+"",""([^""]+)""" );
		return island.Success ? island.Groups[1].Value : null;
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
