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

	/// <summary>
	/// A Theme Park World park introduces itself: its own costumed advisor
	/// (levels/park/advisor.wad) says the park's only clip (levels/park/speech, sp_001).
	/// </summary>
	public void PresentPark()
	{
		if ( !GameOptions.EnableAdvisor || GameData.Active != OpenTP.GameTitle.World )
			return;
		var folder = $"levels/{CurrentLevel}";
		if ( !_fs.FileExists( $"{folder}/speech/speechHD.SDT" ) )
			return;
		try
		{
			using var bank = new OpenTP.SdtArchive( new System.IO.MemoryStream( _fs.ReadAllBytes( $"{folder}/speech/speechHD.SDT" ) ) );
			if ( CameraIntro.Decode( bank.soundFiles[0].SoundData ) is not { } voice )
				return;
			var lips = AdvisorDialogue.ReadLips( _fs.ReadAllBytes( $"{folder}/speech/lips/sp_001.LIP" ) );

			// The park's archive only holds its costume; face and ticket come from the global one.
			var textures = new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );
			var shared = ResolveVfsPath( "global/Advisor" );
			MergeInto( textures, LoadTextureDir( shared ), overwrite: true );
			MergeInto( textures, LoadTextureDir( $"{shared}/textures" ), overwrite: true );
			MergeInto( textures, LoadAllTexturesFromWad( $"{folder}/advisor.wad" ), overwrite: true );
			var model = new Node3D { Name = "park_advisor" };
			model.SetMeta( "advisor_dialogue", true );
			LoadWadMeshes( $"{folder}/advisor.wad", textures, model, "advisor-park",
				rseControlled: true, autoPlayCompactAnimations: false, texAnimEnabled: true );

			// Its own dialogue: the next call goes back to the global model.
			_advisorDialogue?.QueueFree();
			var dialogue = new AdvisorDialogue { Name = "ParkIntroduction", Layer = AdvisorDialogue.UnderWindows };
			AddChild( dialogue );
			dialogue.Setup( this, model );
			dialogue.Present( voice, lips );
			_parkPresenter = dialogue;
			_advisorDialogue = null;

			// Escape (a pad's circle) sends the presenter away.
			System.Action close = null!;
			close = () =>
			{
				UiWindowStack.Remove( close );
				if ( IsInstanceValid( dialogue ) ) dialogue.QueueFree();
			};
			UiWindowStack.Push( close, blocksCamera: false );
			dialogue.VisibilityChanged += () => { if ( !dialogue.Visible ) close(); };
			dialogue.TreeExiting += () => UiWindowStack.Remove( close );
			GD.Print( $"[Advisor] {CurrentLevel} introduction, {voice.GetLength():0.0} s" );
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[Advisor] {CurrentLevel} introduction: {ex}" );
		}
	}

	private AdvisorDialogue? _parkPresenter;

	private AudioStreamPlayer? _speech;
	private CanvasLayer? _director;

	// The letter already contains its sender. Only a notice gets a HUD portrait.
	// Keep the framed mugshot clear of the HUD and transparent to input.
	private readonly OpenTP.Simulation.Missions.ChallengeSpeech _challengeSpeech = new();

	internal void PlayChallengeNotice( ParkChallenge challenge, bool? result = null )
		=> _challengeSpeech.Play( challenge.Sender, result, id => PlayDirector( id, challenge.Sender ) );

	internal void PlayChallengeSpeech( ParkChallenge challenge ) => PlaySpeech( challenge.Speech );

	private bool PlayDirector( int id, int sender )
	{
		// 0071627a -> 0054d3e0 selects the director. 007163cc hides the advisor.
		PlaySpeech( id );
		if ( _speech == null || !IsInstanceValid( _speech ) || !_speech.Playing || sender is < 2 or > 6 )
			return false;
		_director = new CanvasLayer { Name = "ChallengeSender", Layer = AdvisorDialogue.UnderWindows };
		AddChild( _director );
		var holder = new Control { Name = "Portrait", MouseFilter = Control.MouseFilterEnum.Ignore, Size = new Vector2( 414, 414 ) };
		_director.AddChild( holder );
		_director.SetMeta( "sender", sender );
		_director.SetMeta( "speech", id );
		new PersonnelModels( this, holder ).Portrait( sender - 1, 0, 0, 414, 25, 26, 363, 362 );
		var viewport = GetViewport();
		void Layout()
		{
			var size = viewport.GetVisibleRect().Size;
			float scale = 0.8f * Mathf.Min( size.X / 3072f, size.Y / 2048f );
			holder.Scale = Vector2.One * scale;
			holder.Position = size - new Vector2( 437 * scale, 437 * scale + new GameUiScale( 2f ).F( IncHudOverlay.BarHeight ) );
		}
		Layout();
		viewport.SizeChanged += Layout;
		holder.TreeExiting += () => viewport.SizeChanged -= Layout;
		return true;
	}

	private void HideDirector()
	{
		if ( _director != null && IsInstanceValid( _director ) )
		{
			_director.Hide();
			// Release the name immediately when replay replaces a speaking sender.
			RemoveChild( _director );
			_director.QueueFree();
		}
		_director = null;
	}

	/// <summary>A speech clip on its own, for a window whose sender is not the advisor.</summary>
	internal void PlaySpeech( int speechId )
	{
		StopSpeech();
		StopAdvisor();
		if ( !GameOptions.EnableAdvisor || !AdvisorSpeech().TryGetValue( speechId, out var sample ) ||
			 CameraIntro.Decode( sample ) is not { } voice )
			return;
		if ( _speech == null || !IsInstanceValid( _speech ) )
		{
			AddChild( _speech = new AudioStreamPlayer { Name = "WindowSpeech", ProcessMode = ProcessModeEnum.Always } );
			_speech.Finished += HideDirector;
		}
		_speech.SetMeta( "speech", speechId );
		_speech.Stream = voice;
		_speech.Play();
	}

	internal void StopSpeech()
	{
		HideDirector();
		if ( _speech != null && IsInstanceValid( _speech ) )
			_speech.Stop();
	}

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
			if ( _parkPresenter != null && IsInstanceValid( _parkPresenter ) )
				_parkPresenter.QueueFree();
			_parkPresenter = null;
			if ( _advisorDialogue == null || !IsInstanceValid( _advisorDialogue ) )
			{
				var dialogue = new AdvisorDialogue { Name = "AdvisorDialogue", Layer = AdvisorDialogue.UnderWindows };
				AddChild( dialogue );
				try { dialogue.Setup( this, BuildAdvisorModel() ); }
				catch { dialogue.QueueFree(); throw; }
				_advisorDialogue = dialogue;
			}
			StopSpeech();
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
