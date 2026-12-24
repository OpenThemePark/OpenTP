using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

public partial class LevelLoader
{
	// Rendering-only admission of the shipped TXT layout. Native references and
	// intentionally disconnected behavior: docs/decompile/lobby-rendering.md.
	// The islands serve both the lobby and the main menu's pictures.
	private void LoadLobbyPreview( bool menu = false )
	{
		_objectCatalog.Clear();
		_floorTilesByMapCoord.Clear();
		_terrainModule.ClearLoadedTerrain( "lobby" );
		_bbMinTx = _bbMinTy = _bbMaxTx = _bbMaxTy = 0;
		_entranceWorld = new Vector2( -1, -1 );
		// The islands are Theme Park World's: without it the menu has none.
		if ( !GameData.Has( OpenTP.GameTitle.World ) )
		{
			AddChild( new MainMenu( this, new List<LobbyController.Island>() ) );
			return;
		}
		var positions = new Dictionary<int, Vector2>();
		foreach ( Match match in Regex.Matches( _fs.ReadAllText( "lobby.wad/lobby.txt" ),
			@"ISLANDCAMERAPOSITION\((\d+),([^,]+),([^\)]+)\)" ) )
			positions.Add( int.Parse( match.Groups[1].Value, CultureInfo.InvariantCulture ),
				new Vector2( LobbyNumber( match.Groups[2].Value ), LobbyNumber( match.Groups[3].Value ) ) );

		if ( !_globalFontsLoaded )
		{
			LoadGlobalFonts(); // Signs look their font up by path.
			_globalFontsLoaded = true;
		}
		const string terrainPath = "lobby.wad/terrain";
		_terrainTextureCache = LoadAllTexturesFromWad( terrainPath );
		var terrain = AddNamedChild( "terrain" );
		LoadWadMeshes( terrainPath, _terrainTextureCache, terrain, "lobby/base",
			explicitMeshList: new[] { "Base.MD2" } );
		var skyEntries = new List<LobbySkyPreview.Entry>();
		var islands = new List<LobbyController.Island>();
		var flyers = new LobbyFlyers( this );
		var settings = _fs.ReadAllText( "lobby.wad/lobby.txt" );
		float Setting( string name )
		{
			var match = Regex.Match( settings, name + @"[\s(,=]+([0-9.]+)" );
			return match.Success ? LobbyNumber( match.Groups[1].Value )
				: throw new System.IO.InvalidDataException( $"Missing lobby setting {name}" );
		}
		foreach ( var file in _fs.GetFiles( "lobby.wad" ).OrderBy( p => p, StringComparer.OrdinalIgnoreCase ) )
		{
			if ( !file.EndsWith( ".txt", StringComparison.OrdinalIgnoreCase ) ) continue;
			var text = _fs.ReadAllText( file );
			var island = Regex.Match( text,
				@"ISLAND\((\d+),""([^""]+)"",""([^""]+)"",""([^""]+)"",""([^""]+)"",([^,]+),([^\)]+)\)" );
			if ( !island.Success ) continue;
			int id = int.Parse( island.Groups[1].Value, CultureInfo.InvariantCulture );
			if ( !positions.TryGetValue( id, out var position ) )
				throw new System.IO.InvalidDataException( $"No lobby position for island {id}: {file}" );
			var sourcePath = island.Groups[2].Value.Replace( '\\', '/' );
			if ( !sourcePath.StartsWith( "data/", StringComparison.OrdinalIgnoreCase ) )
				throw new System.IO.InvalidDataException( $"Unsupported lobby asset path: {sourcePath}" );
			// Use the actual directory inside the archive, not a levels/lobby alias.
			var modelPath = sourcePath[5..].Replace( "lobby/", "lobby.wad/", StringComparison.OrdinalIgnoreCase );
			float angle = LobbyNumber( island.Groups[6].Value );
			float focusHeight = LobbyNumber( island.Groups[7].Value );
			var origin = new Vector3( position.X, 0, -position.Y );
			var node = new Node3D
			{
				Name = System.IO.Path.GetFileNameWithoutExtension( file ),
				Position = origin,
				RotationDegrees = new Vector3( 0, -angle, 0 ),
			};
			terrain.AddChild( node );
			node.SetMeta( "lobby_source", file );
			node.SetMeta( "lobby_id", id );
			node.SetMeta( "lobby_focus_height", focusHeight );
			string isle = island.Groups[3].Value, gate = island.Groups[4].Value;
			var meshes = new List<string> { isle + ".MD2", gate + ".MD2" };
			// Island idle clips M1/M2, gate clips M1 (open) and M2 (close). Unparsed ones are skipped.
			foreach ( var clip in new[] { isle + "M1", isle + "M2", gate + "M1", gate + "M2" } )
				if ( _fs.FileExists( $"{modelPath}/{clip}.MD2" ) )
					meshes.Add( clip + ".MD2" );
			int clipsBefore = _compactTerrainAnimations.Count;
			LoadWadMeshes( modelPath, _terrainTextureCache, node, $"lobby/{node.Name}",
				rseControlled: true, explicitMeshList: meshes.ToArray() );
			var park = node.Name.ToString().ToLowerInvariant();
			var entry = new LobbyController.Island( park, island.Groups[5].Value, id,
				origin + Vector3.Up * focusHeight, Mathf.DegToRad( angle ), LobbyKeyCost( park ), Colors.Black )
			{
				Lightning = (int)LobbyValue( text, "LIGHTNING" ),
				Rainy = LobbyValue( text, "RAINY" ) > 0,
			};
			foreach ( var clip in _compactTerrainAnimations.Skip( clipsBefore )
				.OrderBy( a => a.AnimationFileName, StringComparer.OrdinalIgnoreCase ) )
			{
				var file_ = System.IO.Path.GetFileNameWithoutExtension( clip.AnimationFileName );
				if ( file_.StartsWith( gate, StringComparison.OrdinalIgnoreCase ) ) entry.GateClips.Add( clip.MetadataNode );
				else entry.IdleClips.Add( clip.MetadataNode );
			}
			// Flyers register their own clips in the same list. Collect island clips first.
			LoadLobbyFlyers( text, terrain, flyers, origin );
			var sky = Regex.Match( text, @"SKYCOLOUR\((\d+),(\d+),(\d+)\)" );
			if ( !sky.Success )
				throw new System.IO.InvalidDataException( $"Missing lobby SKYCOLOUR: {file}" );
			entry = entry with { Sky = new Color( LobbyNumber( sky.Groups[1].Value ) / 255f,
				LobbyNumber( sky.Groups[2].Value ) / 255f, LobbyNumber( sky.Groups[3].Value ) / 255f ) };
			islands.Add( entry );
			// The name board: the gate's sign file, or else the island's.
			var sgnPath = _fs.FileExists( $"{modelPath}/{gate}.sgn" ) ? $"{modelPath}/{gate}.sgn" : $"{modelPath}/{isle}.sgn";
			if ( TryLoadSgnFile( sgnPath, park ) is { } sign )
				ApplySignsToChildren( node, park, sign, entry.Name );
			skyEntries.Add( new LobbySkyPreview.Entry( id, entry.Focus, entry.Sky ) );
		}

		AddChild( flyers );
		if ( menu )
		{
			islands.Sort( ( a, b ) => a.Id.CompareTo( b.Id ) );
			AddChild( new MainMenu( this, islands ) );
		}
		else if ( islands.Count > 0 )
		{
			islands.Sort( ( a, b ) => a.Id.CompareTo( b.Id ) );
			var controller = new LobbyController( this, islands, Setting( "SPINSPEED" ),
				Setting( "SPINRADIUS" ), Setting( "VERTICALOFFSET" ), Setting( "ISLANDFOV" ) );
			controller.Init(); // _Ready runs inside AddChild and needs these.
			controller.Atmosphere.Flyers = flyers.Count;
			AddChild( controller );
			var environment = GetParent().GetNodeOrNull<WorldEnvironment>( "WorldEnvironment" )?.Environment;
			if ( environment != null )
			{
				var sky = new LobbySkyPreview( controller.LobbyCamera, environment, GetParent().GetNodeOrNull<Node3D>( "SkyBox" ), skyEntries )
					{ Name = "LobbySky" };
				AddChild( sky );
				controller.Atmosphere.Sky = sky;
			}
		}
		GD.Print( $"[LevelLoader] Lobby TXT layout: {islands.Count} islands, {_terrainTextureCache.Count} textures" );
	}

	private static float LobbyValue( string text, string name )
	{
		var match = Regex.Match( text, name + @"\((\d+)\)" );
		return match.Success ? LobbyNumber( match.Groups[1].Value ) : 0f;
	}

	// FLYINGMESH(directory, model, count, box x, box y, box z, speed), 50 above the island.
	private void LoadLobbyFlyers( string text, Node3D parent, LobbyFlyers flyers, Vector3 origin )
	{
		foreach ( Match entry in Regex.Matches( text,
			@"FLYINGMESH\(""[^""]+"",""([^""]+)"",(\d+),([^,]+),([^,]+),([^,]+),([^\)]+)\)" ) )
		{
			const string path = "lobby.wad/terrain";
			string model = entry.Groups[1].Value;
			var meshes = new[] { model + ".MD2", model + "m1.MD2" };
			var box = new Vector3( LobbyNumber( entry.Groups[3].Value ), LobbyNumber( entry.Groups[4].Value ),
				LobbyNumber( entry.Groups[5].Value ) );
			for ( int i = 0; i < int.Parse( entry.Groups[2].Value, CultureInfo.InvariantCulture ); i++ )
			{
				var body = new Node3D { Name = $"{model}_{i}" };
				parent.AddChild( body );
				int before = _compactTerrainAnimations.Count;
				LoadWadMeshes( path, _terrainTextureCache, body, "lobby/fly", rseControlled: true, explicitMeshList: meshes );
				flyers.Add( body, _compactTerrainAnimations.Skip( before ).FirstOrDefault()?.MetadataNode,
					origin + Vector3.Up * 50f, box, LobbyNumber( entry.Groups[6].Value ) );
			}
		}
	}

	/// <summary>The online lobby's globe, for the multiplayer picture. Its plane and pins are not shown.</summary>
	internal Node3D LoadGlobeScene( Node parent )
	{
		const string path = "lobby.wad/globe";
		var globe = new Node3D { Name = "globe" };
		parent.AddChild( globe );
		LoadWadMeshes( path, LoadAllTexturesFromWad( path ), globe, "lobby/globe", autoPlayCompactAnimations: true,
			explicitMeshList: new[] { "globe.MD2" } );
		return globe;
	}

	// Keys.CostToEnter of the park. TPI's executable does not read it; it is the TPW rule.
	private int LobbyKeyCost( string park )
	{
		var path = $"levels/{park}/global.sam";
		var match = _fs.FileExists( path )
			? Regex.Match( _fs.ReadAllText( path ), @"^\s*Keys\.CostToEnter\s+(\d+)", RegexOptions.Multiline )
			: Match.Empty;
		return match.Success ? int.Parse( match.Groups[1].Value, CultureInfo.InvariantCulture ) : 0;
	}

	private static float LobbyNumber( string value ) => float.Parse( value, CultureInfo.InvariantCulture );
}
