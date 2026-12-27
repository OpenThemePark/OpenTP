using Godot;
using System;
using System.IO;

/// <summary>
/// The games' sounds are MPEG audio (mostly layer I), which Godot cannot read. Decoded in
/// managed code (NLayer), so every platform plays them without an external program.
/// Safe to call from worker threads.
/// </summary>
internal static class Mp2Audio
{
	/// <summary>Signed 16-bit PCM at the clip's own rate and channel count, null when unreadable.</summary>
	public static (byte[] Pcm, int Rate, int Channels)? Decode( byte[] mpeg )
	{
		try
		{
			using var file = new NLayer.MpegFile( new MemoryStream( mpeg ) );
			using var pcm = new MemoryStream();
			var samples = new float[4096];
			var bytes = new byte[samples.Length * 2];
			for ( int read; (read = file.ReadSamples( samples, 0, samples.Length )) > 0; )
			{
				for ( int i = 0; i < read; i++ )
				{
					short value = (short)Math.Clamp( MathF.Round( samples[i] * 32768f ), short.MinValue, short.MaxValue );
					bytes[i * 2] = (byte)value;
					bytes[i * 2 + 1] = (byte)(value >> 8);
				}
				pcm.Write( bytes, 0, read * 2 );
			}
			return pcm.Length == 0 ? null : (pcm.ToArray(), file.SampleRate, file.Channels);
		}
		catch ( Exception e )
		{
			GD.PushWarning( $"[Mp2Audio] {e.Message}" );
			return null;
		}
	}

	/// <summary>A playable clip, cut at <paramref name="maxSeconds"/> when given.</summary>
	public static AudioStreamWav? Stream( byte[]? mpeg, double maxSeconds = 0 )
		=> FromDecoded( mpeg == null ? null : Decode( mpeg ), maxSeconds );

	// Godot owns the stream. Construct it on the main thread only while the
	// requesting player is still present, even if a decode outlives the lobby.
	public static AudioStreamWav? FromDecoded( (byte[] Pcm, int Rate, int Channels)? data, double maxSeconds = 0 )
	{
		if ( data is not var (pcm, rate, channels) )
			return null;
		int limit = (int)(maxSeconds * rate) * channels * 2;
		if ( limit > 0 && limit < pcm.Length )
			Array.Resize( ref pcm, limit );
		return new AudioStreamWav
		{
			Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Stereo = channels == 2, Data = pcm,
		};
	}

	/// <summary>The form the park's sound code expects: mono, 22050 Hz.</summary>
	public static byte[]? Mono22050( byte[] mpeg )
	{
		if ( Decode( mpeg ) is not var (pcm, rate, channels) )
			return null;
		if ( rate == 22050 && channels == 1 )
			return pcm;

		int frames = pcm.Length / 2 / channels;
		var output = new byte[(int)((long)frames * 22050 / rate) * 2];
		for ( int i = 0; i < output.Length / 2; i++ )
		{
			int source = (int)((long)i * rate / 22050), sum = 0;
			for ( int c = 0; c < channels; c++ )
				sum += BitConverter.ToInt16( pcm, (source * channels + c) * 2 );
			short value = (short)(sum / channels);
			output[i * 2] = (byte)value;
			output[i * 2 + 1] = (byte)(value >> 8);
		}
		return output;
	}
}
