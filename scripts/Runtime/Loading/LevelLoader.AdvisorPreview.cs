using System.Linq;
using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	private Node3D BuildAdvisorModel()
	{
		var root = new Node3D { Name = "advisor_preview" };
		if ( _fs == null )
			return root;

		var advisorBase = ResolveVfsPath( "global/Advisor" );
		if ( !VfsDirExists( advisorBase ) )
		{
			GD.PrintErr( $"[LevelLoader] Advisor preview source not found: {advisorBase}" );
			return root;
		}

		var localTex = new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );
		MergeInto( localTex, LoadTextureDir( advisorBase ), overwrite: true );
		MergeInto( localTex, LoadTextureDir( $"{advisorBase}/textures" ), overwrite: true );

		root.SetMeta( "advisor_dialogue", true );
		LoadWadMeshes(
			advisorBase,
			localTex,
			root,
			"advisor-preview",
			rseControlled: true, autoPlayCompactAnimations: false,
			texAnimEnabled: true );

		root.SetMeta( "dbg_preview_source", advisorBase );
		root.SetMeta( "dbg_preview_kind", "advisor" );
		return root;
	}

	private AdvisorDialogue? _advisorDialogue;

	// Load once on first use, outside normal park startup. Keep only the
	// encoded SP samples, not the bank stream or the decoded PCM.
	private Dictionary<int, byte[]>? _advisorSpeech;
	private Dictionary<int, byte[]> AdvisorSpeech()
	{
		if ( _advisorSpeech != null ) return _advisorSpeech;
		using var bank = new OpenTP.SdtArchive( new System.IO.MemoryStream( _fs.ReadAllBytes( "global/Speech/speechHD.SDT" ) ) );
		var samples = new Dictionary<int, byte[]>();
		foreach ( var clip in bank.soundFiles )
		{
			string name = System.IO.Path.GetFileNameWithoutExtension( clip.Name );
			if ( name.StartsWith( "SP_", System.StringComparison.OrdinalIgnoreCase ) && int.TryParse( name[3..], out int id ) )
				samples.TryAdd( id, clip.SoundData );
		}
		return _advisorSpeech = samples;
	}

	internal IEnumerable<int> AdvisorSpeechIds() => AdvisorSpeech().Keys.OrderBy( id => id );

	public void StopAdvisor() => _advisorDialogue?.Stop();

	public string CallAdvisor( int speechId )
	{
		// Theme Park World numbers its clips on three digits, Inc on four.
		string stem = GameData.Active == OpenTP.GameTitle.World ? $"sp_{speechId:D3}" : $"SP_{speechId:D4}";
		try
		{
			string path = ResolveVfsPath( $"global/Speech/lips.wad/{stem}.LIP" );
			if ( !_fs.FileExists( path ) )
				path = ResolveVfsPath( $"global/Speech/lips/{stem}.LIP" );
			var lips = AdvisorDialogue.ReadLips( _fs.ReadAllBytes( path ) );
			if ( !AdvisorSpeech().TryGetValue( speechId, out var sample ) || CameraIntro.Decode( sample ) is not { } voice )
				return $"{stem} — voix indisponible";
			if ( _advisorDialogue == null )
			{
				var dialogue = new AdvisorDialogue { Name = "AdvisorDialogue", Layer = 110 };
				AddChild( dialogue );
				try { dialogue.Setup( this, BuildAdvisorModel() ); }
				catch { dialogue.QueueFree(); throw; }
				_advisorDialogue = dialogue;
			}
			_advisorDialogue.Play( voice, lips, speechId );
			return $"{stem} · {voice.GetLength():0.0} s";
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[Advisor] {stem}: {ex}" );
			return $"{stem} — données indisponibles";
		}
	}
}
