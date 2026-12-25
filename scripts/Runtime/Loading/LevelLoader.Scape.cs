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
	private sealed record Place( Rect2 Area, float Height, float Range );
	private readonly Dictionary<(int Kind, int Id), (ParkSoundEmitter Emitter, List<Place> Places)> _sounds = new();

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

			// One voice per sound, at whichever of its places is nearest. A shore is a
			// row of records with one short loop: played together they stay in phase,
			// add up and drive the limiter into noise. OpenTPI's own mixing choice; how
			// the original's mixer shares voices between them was not traced.
			if ( !_sounds.TryGetValue( (kind, entry.Id), out var sound ) )
			{
				var emitter = new ParkSoundEmitter { Name = $"Sound_{entry.Id}_{kind}", Bank = bank, Position = position };
				_sounds[(kind, entry.Id)] = sound = (emitter, new());
				AddChild( emitter );
				emitter.ObjectCue( OpenTP.RseOpcode.ADDOBJ, kind, 0, entry.Id, slot++ );
			}

			// Type 1 hands Size*2 to the request; taken here as the full-volume distance.
			var area = new Rect2( position.X, position.Z, 0, 0 );
			if ( entry.Kind == OpenTP.ScapeFile.RecordKind.AreaSound )
			{
				var from = World( entry.X, 0, entry.Z );
				var to = World( entry.X + entry.SpanX, 0, entry.Z + entry.SpanZ );
				area = new Rect2( from.X, from.Z, to.X - from.X, to.Z - from.Z ).Abs();
			}
			sound.Places.Add( new Place( area, position.Y, entry.Size * 2 / 1024f ) );
		}
		SetProcess( _sounds.Count != 0 );
	}

	// Each sound is heard from the point nearest the listener among all its places.
	public override void _Process( double delta )
	{
		var camera = GetViewport().GetCamera3D();
		if ( camera == null ) return;
		var listener = camera.GlobalPosition;
		foreach ( var (emitter, places) in _sounds.Values )
		{
			float best = float.MaxValue;
			var at = emitter.GlobalPosition;
			float range = 0;
			foreach ( var place in places )
			{
				var point = new Vector3(
					Mathf.Clamp( listener.X, place.Area.Position.X, place.Area.End.X ),
					place.Height,
					Mathf.Clamp( listener.Z, place.Area.Position.Y, place.Area.End.Y ) );
				float distance = listener.DistanceSquaredTo( point );
				if ( distance >= best ) continue;
				(best, at, range) = (distance, point, place.Range);
			}
			emitter.GlobalPosition = at;
			if ( range <= 0 ) continue;
			emitter.UnitSize = range;
			emitter.FootprintRadius = range;
		}
	}

	private static Vector3 World( int x, int y, int z ) => new( x / 1024f, y / 1024f, -z / 1024f );
}
