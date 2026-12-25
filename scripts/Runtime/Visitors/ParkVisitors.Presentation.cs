using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenTP.Simulation.Visitors;

// What the visitors add to the picture and the sound: their thought bubbles, their voices,
// the murmur of the crowd in view, and picking one with the pointer.
public sealed partial class ParkVisitors
{
	// cat_kids 0x5b: a sequence steered by control 7, the people around what is watched.
	private const int KidsBank = 6, CrowdCue = 0x5b, CrowdSlot = 1, CrowdReach = 4;

	// The thoughts sheets Spr_tb and Spr_tc, one picture to an animation, in that order.
	private readonly List<(ImageTexture Texture, int X, int Y, int Width, int Height)> _thoughts = [];
	private ParkSoundEmitter? _crowdSound;
	private int _crowdControl;

	private void LoadThoughts()
	{
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		foreach ( var name in new[] { "Spr_tb", "Spr_tc" } )
		{
			var path = $"esprites.wad/Generic/Thoughts/{name}.tpc";
			if ( !fs.FileExists( path ) )
				return;
			var file = new OpenTP.TPCFile( new System.IO.MemoryStream( fs.ReadAllBytes( path ) ) );
			for ( int index = 0; index < file.Frames.Count; index++ )
			{
				var meta = file.Frames[index];
				var image = Image.CreateFromData( meta.Width, meta.Height, false, Image.Format.Rgba8, file.DecodeFrame( index ) );
				_thoughts.Add( (ImageTexture.CreateFromImage( image ), meta.DrawOffsetX, meta.DrawOffsetY,
					meta.Width, meta.Height) );
			}
		}
	}

	/// <summary>The bubble picture of a thought, or null without one.</summary>
	internal ImageTexture? ThoughtPicture( int thought )
		=> NativeThought.Frame( thought ) is var frame && frame >= 0 && frame < _thoughts.Count
			? _thoughts[frame].Texture : null;

	// 00638960 puts no bubble up while the park is seen from the ground.
	private void DrawThought( NativeVisitor visitor, Body body, bool firstPerson )
	{
		var frame = NativeThought.Frame( visitor.Thought );
		var shown = visitor.ThoughtShown && !firstPerson && visitor.State != NativeVisitorState.Riding &&
			frame >= 0 && frame < _thoughts.Count;
		body.Bubble.Visible = shown;
		if ( !shown )
			return;
		var picture = _thoughts[frame];
		body.Bubble.Texture = picture.Texture;
		body.Bubble.Offset = new Vector2( picture.X, -(picture.Y + picture.Height) );
	}

	public void Voice( NativeVisitor visitor, int sound )
	{
		if ( _level.ParkAudio is not { } bank || !_bodies.TryGetValue( visitor.Id, out var body ) )
			return;
		if ( body.Voice == null )
			AddChild( body.Voice = new ParkSoundEmitter { Name = $"voice_{visitor.Id}", Bank = bank } );
		body.Voice.GlobalPosition = Ground( visitor.Walker.Position );
		body.Voice.OneShot( KidsBank, 0, sound );
	}

	// 006a4fd0 counts the people around the tile watched and 00657080 hands it to the murmur.
	private void MurmurCrowd()
	{
		if ( _level.ParkAudio is not { } bank || bank.Lookup( KidsBank, CrowdCue ) is not { } cue ||
			 Watched() is not { } watched )
			return;

		var people = _visitors.All.Count( visitor => visitor.State != NativeVisitorState.Riding &&
			System.Math.Abs( (visitor.Walker.Position.X >> 16) - watched.X ) <= CrowdReach &&
			System.Math.Abs( (visitor.Walker.Position.Y >> 16) - watched.Y ) <= CrowdReach );
		if ( _crowdSound == null )
		{
			AddChild( _crowdSound = new ParkSoundEmitter { Name = "crowd", Bank = bank, Cinematic = true } );
			_crowdSound.ObjectCue( OpenTP.RseOpcode.ADDOBJ, KidsBank, 0, CrowdCue, CrowdSlot );
		}

		_crowdControl = System.Math.Min( people, 100 );
		_crowdSound.SetParameter( CrowdSlot, cue.Parameter, _crowdControl );
	}

	/// <summary>The people the murmur is set for, for the log and the tools.</summary>
	public int CrowdControl => _crowdControl;

	// The native tile in the middle of the view, or where the camcorder stands.
	private Vector2I? Watched()
	{
		if ( GetViewport().GetCamera3D() is not { } camera )
			return null;
		var point = camera.GlobalPosition;
		if ( camera is not CamcorderCamera )
		{
			var middle = GetViewport().GetVisibleRect().Size / 2;
			Vector3 origin = camera.ProjectRayOrigin( middle ), ray = camera.ProjectRayNormal( middle );
			if ( ray.Y >= -1e-4f )
				return null;
			point = origin - ray * (origin.Y / ray.Y);
		}

		var local = _level.GlobalTransform.AffineInverse() * point;
		return new Vector2I( (int)(local.X / TileGrid.TileWorldSize + _minRow),
			(int)(-local.Z / TileGrid.TileWorldSize + _minColumn - ColumnShift) );
	}

	/// <summary>The visitor drawn under a point of the screen, the nearest first.</summary>
	internal NativeVisitor? PickAt( Camera3D camera, Vector2 screen )
	{
		NativeVisitor? best = null;
		var nearest = float.MaxValue;
		foreach ( var visitor in _visitors.All )
		{
			if ( !_bodies.TryGetValue( visitor.Id, out var body ) || !body.Node.IsVisibleInTree() ||
				 body.Node.Texture is not { } texture || camera.IsPositionBehind( body.Node.GlobalPosition ) )
				continue;
			var feet = camera.UnprojectPosition( body.Node.GlobalPosition );
			var head = camera.UnprojectPosition( body.Node.GlobalPosition +
				camera.GlobalBasis.Y * texture.GetHeight() * PixelSize );
			var height = Mathf.Max( feet.DistanceTo( head ), 24 );
			var box = new Rect2( feet.X - height / 2, feet.Y - height, height, height + 4 );
			var away = camera.GlobalPosition.DistanceSquaredTo( body.Node.GlobalPosition );
			if ( box.HasPoint( screen ) && away < nearest )
				(best, nearest) = (visitor, away);
		}

		return best;
	}
}
