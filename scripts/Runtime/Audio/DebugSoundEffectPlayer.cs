using Godot;
using OpenTP;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

public sealed partial class DebugSoundEffectPlayer : Node
{
	private const int PoolSize = 10;
	private readonly AudioStreamPlayer[] _pool = new AudioStreamPlayer[PoolSize];
	private readonly Dictionary<(string BankPath, int Index), AudioStream> _streamCache = new();
	private readonly Dictionary<string, SdtArchive> _archiveCache = new( StringComparer.OrdinalIgnoreCase );
	private readonly string _tempDir = System.IO.Path.Combine( System.IO.Path.GetTempPath(), "opentpi_debug_sfx" );
	private bool _ffmpegAvailable;
	private int _poolNext;

	public bool FfmpegAvailable => _ffmpegAvailable;

	public override void _Ready()
	{
		Name = "DebugSoundEffectPlayer";
		ProcessMode = ProcessModeEnum.Always;
		_ffmpegAvailable = CheckFfmpeg();

		for ( int i = 0; i < _pool.Length; i++ )
		{
			_pool[i] = new AudioStreamPlayer
			{
				Bus = "Master",
				ProcessMode = ProcessModeEnum.Always,
				VolumeDb = -2f,
			};
			AddChild( _pool[i] );
		}

		if ( !System.IO.Directory.Exists( _tempDir ) )
			System.IO.Directory.CreateDirectory( _tempDir );
	}

	public IReadOnlyList<MP2File> GetFiles( string bankPath )
	{
		var archive = GetArchive( bankPath );
		if ( archive == null )
			return Array.Empty<MP2File>();
		return archive.soundFiles;
	}

	public void Play( string bankPath, int index )
	{
		if ( !_ffmpegAvailable )
			return;

		var files = GetFiles( bankPath );
		if ( index < 0 || index >= files.Count )
			return;

		var key = ( bankPath, index );
		if ( !_streamCache.TryGetValue( key, out var stream ) )
		{
			stream = ConvertMp2ToOgg( bankPath, index, files[index] );
			if ( stream == null )
				return;
			_streamCache[key] = stream;
		}

		var player = _pool[_poolNext % _pool.Length];
		_poolNext++;
		player.Stream = stream;
		player.Play();
	}

	public void StopAll()
	{
		foreach ( var player in _pool )
			player.Stop();
	}

	private SdtArchive? GetArchive( string bankPath )
	{
		if ( _archiveCache.TryGetValue( bankPath, out var archive ) )
			return archive;

		try
		{
			var fs = (BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem;
			if ( !fs.FileExists( bankPath ) )
				return null;

			using var stream = fs.OpenRead( bankPath );
			archive = new SdtArchive( stream );
			_archiveCache[bankPath] = archive;
			return archive;
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[DebugSoundEffectPlayer] Failed to load {bankPath}: {ex.Message}" );
			return null;
		}
	}

	private AudioStream? ConvertMp2ToOgg( string bankPath, int index, MP2File mp2 )
	{
		var safeBank = new string( bankPath.Select( c => char.IsLetterOrDigit( c ) ? c : '_' ).ToArray() );
		var safeName = new string( mp2.Name.Select( c => char.IsLetterOrDigit( c ) ? c : '_' ).ToArray() );
		string srcPath = System.IO.Path.Combine( _tempDir, $"{safeBank}_{index}_{safeName}.mp2" );
		string oggPath = System.IO.Path.Combine( _tempDir, $"{safeBank}_{index}_{safeName}.ogg" );

		try
		{
			System.IO.File.WriteAllBytes( srcPath, mp2.SoundData );

			var psi = new ProcessStartInfo
			{
				FileName = "ffmpeg",
				Arguments = $"-y -loglevel error -i \"{srcPath}\" -vn -c:a libvorbis -q:a 4 \"{oggPath}\"",
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true,
			};

			using var proc = Process.Start( psi );
			if ( proc == null )
				return null;

			proc.WaitForExit( 8000 );
			if ( proc.ExitCode != 0 || !System.IO.File.Exists( oggPath ) )
			{
				GD.PrintErr( $"[DebugSoundEffectPlayer] ffmpeg failed for {mp2.Name}: {proc.StandardError.ReadToEnd()}" );
				return null;
			}

			var stream = AudioStreamOggVorbis.LoadFromFile( oggPath );
			TryDelete( srcPath );
			TryDelete( oggPath );
			return stream;
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[DebugSoundEffectPlayer] Convert error for {mp2.Name}: {ex.Message}" );
			return null;
		}
		finally
		{
			TryDelete( srcPath );
		}
	}

	private static bool CheckFfmpeg()
	{
		try
		{
			var psi = new ProcessStartInfo
			{
				FileName = "ffmpeg",
				Arguments = "-version",
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true,
			};
			using var p = Process.Start( psi );
			if ( p == null )
				return false;
			p.WaitForExit( 2000 );
			return p.ExitCode == 0;
		}
		catch
		{
			return false;
		}
	}

	private static void TryDelete( string path )
	{
		try
		{
			if ( System.IO.File.Exists( path ) )
				System.IO.File.Delete( path );
		}
		catch
		{
		}
	}

	public override void _Notification( int what )
	{
		if ( what != NotificationPredelete )
			return;

		StopAll();
		foreach ( var archive in _archiveCache.Values )
			archive.Dispose();
		_archiveCache.Clear();
		_streamCache.Clear();
	}
}
