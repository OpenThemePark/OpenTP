using Godot;
using System.Collections.Generic;

// levels/{level}/scape.omp, read by 006a6110: the park's fixed river, waterfall and
// sea sounds and its splash particles.
public partial class LevelLoader
{
	private void SpawnScape( string levelName, Node3D parent )
	{
		var path = $"levels/{levelName}/scape.omp";
		if ( !_fs.FileExists( path ) ) return;
		try
		{
			var scape = new ScapeSounds { Name = "Scape" };
			parent.AddChild( scape );
			scape.Spawn( new OpenTP.ScapeFile( _fs.ReadAllBytes( path ) ), ParkAudio );
		}
		catch ( System.Exception e )
		{
			GD.PushWarning( $"Park scape {levelName}: {e.Message}" );
		}
	}
}

internal sealed partial class ScapeSounds : Node3D
{
	private readonly List<(ParkSoundEmitter Emitter, Rect2 Area, float Height)> _areas = new();

	internal void Spawn( OpenTP.ScapeFile file, ParkSoundBank? bank )
	{
		var random = new ParticleSprite.Stream();
		int slot = 0;
		foreach ( var entry in file.Entries )
		{
			var position = World( entry.X, entry.Y, entry.Z );
			if ( entry.Kind == OpenTP.ScapeFile.RecordKind.Particle )
			{
				if ( !ParticleSprite.Valid( entry.Id ) ) continue;
				var particles = new ParticleSprite { Name = $"Particle_{entry.Id}_{slot++}", Position = position };
				AddChild( particles );
				particles.Configure( entry.Id, random );
				continue;
			}
			// Global cat_ambient is bank 8, the park's own is bank 4. Several records
			// name ids with no sample in the shipped banks; those are silent.
			int kind = entry.LevelBank ? 4 : 8;
			if ( bank?.Select( kind, entry.Id ) == null ) continue;

			// Type 1 hands Size*2 to the request; taken here as the full-volume distance.
			var emitter = new ParkSoundEmitter { Name = $"Sound_{entry.Id}_{slot}", Bank = bank, Position = position };
			float range = entry.Size * 2 / 1024f;
			if ( range > 0 )
			{
				emitter.UnitSize = range;
				emitter.FootprintRadius = range;
			}
			AddChild( emitter );
			emitter.ObjectCue( OpenTP.RseOpcode.ADDOBJ, kind, 0, entry.Id, slot++ );

			if ( entry.Kind != OpenTP.ScapeFile.RecordKind.AreaSound ) continue;
			var from = World( entry.X, 0, entry.Z );
			var to = World( entry.X + entry.SpanX, 0, entry.Z + entry.SpanZ );
			var area = new Rect2( from.X, from.Z, to.X - from.X, to.Z - from.Z ).Abs();
			_areas.Add( (emitter, area, position.Y) );
		}
		SetProcess( _areas.Count != 0 );
	}

	// An area sound is heard from the point of its rectangle nearest the listener.
	public override void _Process( double delta )
	{
		var camera = GetViewport().GetCamera3D();
		if ( camera == null ) return;
		var listener = camera.GlobalPosition;
		foreach ( var (emitter, area, height) in _areas )
			emitter.GlobalPosition = new Vector3(
				Mathf.Clamp( listener.X, area.Position.X, area.End.X ),
				height,
				Mathf.Clamp( listener.Z, area.Position.Y, area.End.Y ) );
	}

	private static Vector3 World( int x, int y, int z ) => new( x / 1024f, y / 1024f, -z / 1024f );
}
