namespace OpenTP;

/// <summary>One track of a level; <see cref="Sound"/> counts from 1 in MusicHD.sdt order.</summary>
public readonly record struct MusicSample( int Sound, uint CumulativeWeight, int DurationMs );

/// <summary>Values from <see cref="Low"/> to <see cref="High"/> lead to group <see cref="Group"/>, counted from 1.</summary>
public readonly record struct MusicTransition( int Group, byte Low, byte High );

public sealed record MusicGroup( MusicSample[] Samples, MusicTransition[] Transitions, int FadeInMs, int FadeOutMs );

/// <summary>
/// The park music of a level, cat_musicSFX.map: intensity groups of tracks and, per group, the
/// parameter ranges that lead to the next one. See docs/decompile/subsystem-music.md.
/// </summary>
public sealed class MusicMapFile
{
	// Header, one entry of 24 bytes, then the 20 byte sound definition.
	private const int SoundOffset = 0x34, GroupOffset = 0x48, GroupSize = 0x2a;

	public MusicGroup[] Groups { get; }

	public MusicMapFile( Stream stream )
	{
		var data = new MemoryStream();
		stream.CopyTo( data );
		data.Position = 0;
		using var reader = new BinaryReader( data );

		foreach ( uint magic in SoundCatSfxFile.MagicChecksums )
		{
			if ( reader.ReadUInt32() != magic )
				throw new InvalidDataException( "Not an SFX.map file" );
		}

		data.Position = SoundOffset + 4;
		int count = reader.ReadInt32();
		if ( count <= 0 || GroupOffset + count * GroupSize > data.Length )
			throw new InvalidDataException( $"Unreadable music group count {count}" );

		var heads = new (int Samples, int Transitions, int FadeIn, int FadeOut)[count];
		for ( int i = 0; i < count; i++ )
		{
			long start = data.Position = GroupOffset + i * GroupSize;
			int samples = reader.ReadInt32(), transitions = reader.ReadInt32();
			data.Position = start + 0x16;
			int fadeIn = reader.ReadUInt16();
			data.Position = start + 0x1a;
			heads[i] = (samples, transitions, fadeIn, reader.ReadUInt16());
		}

		data.Position = GroupOffset + count * GroupSize;
		Groups = new MusicGroup[count];
		for ( int i = 0; i < count; i++ )
		{
			var head = heads[i];
			var samples = new MusicSample[head.Samples];
			for ( int s = 0; s < samples.Length; s++ )
			{
				samples[s] = new MusicSample( reader.ReadInt32(), reader.ReadUInt32(), reader.ReadInt32() );
				reader.ReadUInt32(); // Bank, always 1.
			}

			var transitions = new MusicTransition[head.Transitions];
			for ( int t = 0; t < transitions.Length; t++ )
			{
				int group = reader.ReadInt32();
				reader.ReadUInt16();
				transitions[t] = new MusicTransition( group, reader.ReadByte(), reader.ReadByte() );
			}

			Groups[i] = new MusicGroup( samples, transitions, head.FadeIn, head.FadeOut );
		}
	}
}

/// <summary>
/// MusicHD.sdt read by directory position, which is what the map's track numbers count.
/// <see cref="SdtArchive"/> drops unreadable entries and so shifts the ones after them.
/// </summary>
public sealed class MusicTracks
{
	private const int HeaderSize = 40;

	private readonly byte[] _data;
	private readonly (int Start, int Length)[] _tracks;

	public MusicTracks( Stream stream )
	{
		var copy = new MemoryStream();
		stream.CopyTo( copy );
		_data = copy.ToArray();
		int count = _data.Length < 4 ? 0 : BitConverter.ToInt32( _data, 0 );
		if ( count <= 0 || 4 + (long)count * 4 > _data.Length )
			throw new InvalidDataException( "Not a music SDT archive" );

		_tracks = new (int, int)[count];
		for ( int i = 0; i < count; i++ )
		{
			long offset = BitConverter.ToUInt32( _data, 4 + i * 4 );
			if ( offset + HeaderSize > _data.Length || BitConverter.ToInt32( _data, (int)offset ) != HeaderSize )
				continue;
			long length = BitConverter.ToUInt32( _data, (int)offset + 4 );
			if ( length > 0 && offset + HeaderSize + length <= _data.Length )
				_tracks[i] = ((int)offset + HeaderSize, (int)length);
		}
	}

	public int Count => _tracks.Length;

	public bool Has( int sound ) => sound >= 1 && sound <= _tracks.Length && _tracks[sound - 1].Length > 0;

	public string Name( int sound )
	{
		if ( !Has( sound ) )
			return "";
		var name = _data.AsSpan( _tracks[sound - 1].Start - HeaderSize + 8, 16 );
		int end = name.IndexOf( (byte)0 );
		return System.Text.Encoding.ASCII.GetString( end < 0 ? name : name[..end] );
	}

	/// <summary>The MPEG data of a track, empty when the file is damaged there.</summary>
	public byte[] Data( int sound )
		=> Has( sound ) ? _data.AsSpan( _tracks[sound - 1].Start, _tracks[sound - 1].Length ).ToArray() : [];
}

/// <summary>Picks the next track the way Game.exe's music voice does (008a5c00, 008a3cd0).</summary>
public sealed class MusicSequencer( MusicMapFile map, Func<int> random16, Func<int, bool>? playable = null )
{
	private int _group = -1, _sample = -1;

	/// <summary>Intensity group of the last track, from 0; -1 before the first.</summary>
	public int Group => _group;

	/// <summary>
	/// 005b05a0 and GameLoop_Update: half the visitors on the ground, paths and queues, at most
	/// 89, so the seventh group of a level is never heard in play.
	/// </summary>
	public static int LevelFromVisitors( int visitors ) => Math.Clamp( visitors / 2, 0, 89 );

	/// <summary>
	/// The track that follows for this parameter value, or null when no range of the current
	/// group holds it. The first track is always from the first group.
	/// </summary>
	public MusicSample? Next( int level )
	{
		if ( _group < 0 )
			_group = 0;
		else
		{
			int next = -1;
			foreach ( var transition in map.Groups[_group].Transitions )
			{
				if ( level >= transition.Low && level <= transition.High )
				{
					next = transition.Group - 1;
					break;
				}
			}

			if ( next < 0 || next >= map.Groups.Length )
				return null;
			_group = next;
		}

		var samples = Playable( _group );
		if ( samples.Length == 0 )
			return null;

		int pick = 0;
		if ( samples.Length > 1 )
		{
			// Spread over what is left: the last weight is just under 0xffff when nothing is missing.
			long roll = (random16() & 0xffff) * (long)samples[^1].CumulativeWeight / 0xffff;
			while ( pick < samples.Length - 1 && roll > samples[pick].CumulativeWeight )
				pick++;
			// The same position is not taken twice running, even across two groups.
			if ( samples.Length > 2 && pick == _sample )
				pick = (pick + 1) % samples.Length;
		}

		_sample = pick;
		return samples[pick];
	}

	// OpenTPI's own: a damaged archive loses tracks. A group with none left borrows the
	// nearest calmer one, so the park does not fall silent.
	private MusicSample[] Playable( int group )
	{
		for ( ; group >= 0; group-- )
		{
			var samples = map.Groups[group].Samples;
			if ( playable != null )
				samples = Array.FindAll( samples, s => playable( s.Sound ) );
			if ( samples.Length > 0 )
				return samples;
		}

		return [];
	}
}
