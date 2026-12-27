using Godot;
using GameFolders = OpenTP.GameFolders;
using ModelFile = OpenTP.ModelFile;
using ParkSnapshot = OpenTP.ParkSnapshot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public partial class LevelLoader
{
	private bool _atlasTravelPending;

	internal Node3D BuildParkAtlasModel()
	{
		var scene = new Node3D { Name = "AtlasModel" };
		var atm = ResolveWadPath( $"levels/{CurrentLevel}/features/atm.wad" );
		var desk = ResolveWadPath( $"levels/{CurrentLevel}/features/atmdesk.wad" );
		try
		{
			var modelPath = ResolveVfsPath( $"{atm}/atm.md2" );
			var model = new ModelFile( new MemoryStream( _fs.ReadAllBytes( modelPath ) ) );
			var textures = AtlasTextures( atm, modelPath, model );
			var groups = Enumerable.Range( 0, ParkAtlas.MeshRoots.Length ).Select( _ => new HashSet<int>() ).ToArray();
			var common = new HashSet<int>();

			for ( int index = 0; index < model.Meshes.Count; index++ )
			{
				int root = index;
				while ( model.Meshes[root].ParentIndex is var parent && parent >= 0 && parent < root )
					root = parent;
				var name = model.Meshes[root].Name ?? "";
				int zone = Array.FindIndex( ParkAtlas.MeshRoots, tag => name.StartsWith( tag, StringComparison.OrdinalIgnoreCase ) );
				(zone >= 0 ? groups[zone] : common).Add( index );
			}

			var table = new Node3D { Name = "Tabletop" };
			scene.AddChild( table );
			SpawnModel( model, "ATMCommon", textures, table, out _, common );
			for ( int zone = 0; zone < groups.Length; zone++ )
				if ( SpawnModel( model, $"AtlasZone{zone}", textures, table, out var item, groups[zone] ) && item != null )
					item.Instance.SetMeta( "atlas_zone", zone );

			var deskPath = ResolveVfsPath( $"{desk}/atmdesk.md2" );
			if ( _fs.FileExists( deskPath ) )
			{
				var deskModel = new ModelFile( new MemoryStream( _fs.ReadAllBytes( deskPath ) ) );
				SpawnModel( deskModel, "ATMDesk", AtlasTextures( desk, deskPath, deskModel ), scene, out _ );
			}
		}
		catch ( Exception ex )
		{
			GD.PushWarning( $"[ParkAtlas] Could not load the miniature for {CurrentLevel}: {ex.Message}" );
		}
		return scene;
	}

	private Dictionary<string, ImageTexture> AtlasTextures( string wad, string modelPath, ModelFile model )
	{
		var local = ResolveSharedModelTextures( modelPath, model, GetOrLoadWadTextureCache( wad ) );
		var textures = new Dictionary<string, ImageTexture>( GetOrBuildTerrainTextureCache(), StringComparer.OrdinalIgnoreCase );
		foreach ( var (name, texture) in local )
			textures[name] = texture;
		return textures;
	}

	/// <summary>Keep one travel checkpoint per player and park, separate from named saves.</summary>
	internal bool TravelToAtlasZone( int zone )
	{
		if ( _atlasTravelPending || !CanSave || !ParkAtlas.HasPark( CurrentLevel ) ||
			!ParkAtlas.IsOpen( zone, ParkMissions.MissionsDone() ) )
			return false;

		string park = ParkAtlas.ParkOfZone( zone );
		if ( park == CurrentLevel )
		{
			FocusAtlasZone( zone );
			return true;
		}

		string? player = PlayerName;
		bool campaign = Campaign;
		string folder = SaveDirectory( campaign ? player ?? "OpenTP" : FreeSaveFolder );
		string destination = AtlasCheckpoint( folder, park );
		string source = AtlasCheckpoint( folder, CurrentLevel );
		string temp = source + "." + Guid.NewGuid().ToString( "N" ) + ".tmp";
		ParkSnapshot? save = null;

		try
		{
			if ( File.Exists( destination ) )
			{
				save = ReadSave( destination );
				if ( save == null || !park.Equals( save.Level, StringComparison.OrdinalIgnoreCase ) )
					return false;
			}
			else
			{
				string savedPark = Path.Combine( folder, park );
				destination = Directory.Exists( savedPark )
					? Directory.EnumerateFiles( savedPark, "*" + ParkSnapshot.Extension, GameFolders.AnyCase )
						.MaxBy( File.GetLastWriteTimeUtc ) ?? ""
					: "";
				if ( destination.Length != 0 )
				{
					save = ReadSave( destination );
					if ( save == null || !park.Equals( save.Level, StringComparison.OrdinalIgnoreCase ) )
						return false;
				}
			}

			if ( CaptureSave() is not { } current ) return false;
			Directory.CreateDirectory( Path.GetDirectoryName( source )! );
			File.WriteAllText( temp, current.ToJson() );
			File.Move( temp, source, overwrite: true );
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException )
		{
			GD.PushWarning( $"[ParkAtlas] The park could not be saved for travel: {ex.Message}" );
			return false;
		}
		finally
		{
			try { File.Delete( temp ); }
			catch ( IOException ) { }
			catch ( UnauthorizedAccessException ) { }
		}

		_atlasTravelPending = true;
		Callable.From( () =>
		{
			try
			{
				EnterFromFiles( player, park, destination, save, campaign );
				FocusAtlasZone( zone );
			}
			finally
			{
				_atlasTravelPending = false;
			}
		} ).CallDeferred();
		return true;
	}

	private static string AtlasCheckpoint( string folder, string park )
		=> Path.Combine( folder, park, ".travel", "park" + ParkSnapshot.Extension );

	private void FocusAtlasZone( int zone )
	{
		var target = new Vector3( ParkEntranceWorld.X, 0, ParkEntranceWorld.Y );
		// The native camera table is filled at runtime. Use the already restored
		// land of the mission that opened this destination as OpenTP's focus.
		int mission = ParkAtlas.UnlockStep( zone ) - 1;
		var region = _previewRegions.Find( entry => entry.Number == mission && entry.Open );
		if ( !ParkAtlas.IsEntrance( zone ) && region != null &&
			(region.BuildLocks.Count > 0 ? region.BuildLocks : region.TerrainLocks) is { Count: > 0 } cells )
		{
			var center = new Vector2( (float)cells.Average( cell => cell.X ), (float)cells.Average( cell => cell.Y ) );
			var tile = cells.MinBy( cell => center.DistanceSquaredTo( new Vector2( cell.X, cell.Y ) ) );
			if ( _terrainModule.TryGetTerrainTileWorldCenter( tile.X, tile.Y, out var world ) )
				target = world;
		}
		GetParent().GetNodeOrNull<ParkCamera>( "Camera" )?.FocusOn( target );
	}
}
