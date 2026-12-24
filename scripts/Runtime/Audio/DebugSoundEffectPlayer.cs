using Godot;
using OpenTP;
using System;
using System.Collections.Generic;
using System.Linq;

public sealed partial class DebugSoundEffectPlayer : Node
{
	private const int PoolSize = 10;
	private readonly AudioStreamPlayer[] _pool = new AudioStreamPlayer[PoolSize];
	private readonly Dictionary<(string BankPath, int Index), AudioStream> _streamCache = new();
	private readonly Dictionary<string, SdtArchive> _archiveCache = new( StringComparer.OrdinalIgnoreCase );
	private int _poolNext;

	public override void _Ready()
	{
		Name = "DebugSoundEffectPlayer";
		ProcessMode = ProcessModeEnum.Always;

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
		var files = GetFiles( bankPath );
		if ( index < 0 || index >= files.Count )
			return;

		var key = ( bankPath, index );
		if ( !_streamCache.TryGetValue( key, out var stream ) )
		{
			stream = Mp2Audio.Stream( files[index].SoundData );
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
