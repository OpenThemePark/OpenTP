using Godot;
using OpenTP;
using System;
using System.IO;

// tp.exe 004b8ee0 and 004b8fd0. Keep World sprites separate from Inc's VFS.
internal sealed partial class WorldKeyParticles : Control
{
	private readonly ParticleSprite _emitter = new();
	private readonly (PlbFile.Entry Entry, Texture2D[] Frames)[] _effects = new (PlbFile.Entry, Texture2D[])[2];
	private Texture2D[]? _frames;

	public void LoadBank( string root )
	{
		Name = "KeyParticles";
		TextureFilter = TextureFilterEnum.Linear;
		MouseFilter = MouseFilterEnum.Ignore;
		Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
		AddChild( _emitter );
		using var file = File.OpenRead( GameFolders.Resolve( root, "Particle/Tp2.plb" ) );
		var library = new PlbFile( file );
		using var wad = new WadArchive( GameFolders.Resolve( root, "esprites.wad" ) );
		const string path = "Generic/Particles/SPR_PA";
		var esp = wad.GetFile( path + ".ESP" ).GetData();
		using var stream = wad.OpenFile( path + ".TPC" );
		var sprites = new TPCFile( stream );
		for ( int i = 0; i < 2; i++ )
		{
			var entry = library.Entries[97+i];
			int seq = 0x10e + 4 * BitConverter.ToUInt16( entry.RawData, 0x94 );
			int first = BitConverter.ToUInt16( esp, seq );
			int count = BitConverter.ToUInt16( entry.RawData, 0x96 );
			if ( entry.Name != (i == 0 ? "KeySparkle" : "KeyPuff") || count == 0 || count > esp[seq+2] )
				throw new InvalidDataException( "Unexpected World key particle definition" );
			var frames = new Texture2D[count];
			for ( int j = 0; j < count; j++ )
			{
				var frame = sprites.Frames[first+j];
				using var image = Image.CreateFromData( frame.Width, frame.Height, false, Image.Format.Rgba8, sprites.DecodeFrame( first+j ) );
				frames[j] = ImageTexture.CreateFromImage( image );
			}
			_effects[i] = (entry, frames);
		}
	}

	public bool Finished => _emitter.OverlayFinished;

	public void Play( bool puff )
	{
		var effect = _effects[puff ? 1 : 0];
		_frames = effect.Frames;
		_emitter.StartOverlay( effect.Entry );
		SetMeta( "particle_id", effect.Entry.Index );
		Show();
		QueueRedraw();
	}

	public override void _Process( double delta )
	{
		if ( IsVisibleInTree() && _frames != null && _emitter.AdvanceEmitter( delta ) ) QueueRedraw();
	}

	public override void _Draw()
	{
		// Project the sparkle emitter's +/-1564 span onto the combined key and price.
		if ( _frames != null ) _emitter.DrawOverlay( this, _frames, 426f * 64 / 1564, 4f );
	}
}
