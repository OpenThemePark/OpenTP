using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace OpenTP.FileTools.Audio;

/// <summary>In-process audio preview. Native ABI bindings currently target Linux.</summary>
public sealed class BrowserAudioPlayer : IDisposable
{
	private const string Sdl = "libSDL2-2.0.so.0";
	private readonly object _sync = new();
	private readonly SemaphoreSlim _playGate = new( 1, 1 );
	private CancellationTokenSource? _current;
	private uint _device;
	private bool _disposed;
	public sealed record PlaybackProgress( TimeSpan Position, TimeSpan Duration, uint QueuedBytes, bool Completed );

	/// <summary>Replaces the current track. Completes when drained or canceled; errors propagate to the caller.</summary>
	public Task PlayAsync( byte[] data, bool isPcm, IProgress<PlaybackProgress>? progress = null,
		CancellationToken cancellationToken = default, int sampleRate = 22050, int bitsPerSample = 16, int channels = 1 )
	{
		CancellationTokenSource session;
		lock ( _sync )
		{
			ObjectDisposedException.ThrowIf( _disposed, this );
			StopLocked();
			session = CancellationTokenSource.CreateLinkedTokenSource( cancellationToken );
			_current = session;
		}
		return Task.Run( async () =>
		{
			bool entered = false, initialized = false;
			try
			{
				await _playGate.WaitAsync( session.Token ).ConfigureAwait( false );
				entered = true;
				var pcm = Decode( data, isPcm, session.Token, sampleRate, bitsPerSample, channels );
				session.Token.ThrowIfCancellationRequested();
				if ( !OperatingSystem.IsLinux() ) throw new PlatformNotSupportedException( "Native audio preview currently requires Linux SDL2." );
				if ( SDL_InitSubSystem( 0x10 ) != 0 ) throw SdlError();
				initialized = true;
				var spec = new AudioSpec { Frequency = pcm.SampleRate, Format = pcm.BitsPerSample == 8 ? (ushort)0x0008 : (ushort)0x8010,
					Channels = (byte)pcm.Channels, Samples = 1024 };
				lock ( _sync )
				{
					session.Token.ThrowIfCancellationRequested();
					_device = SDL_OpenAudioDevice( IntPtr.Zero, 0, ref spec, out _, 0 );
					if ( _device == 0 ) throw SdlError();
				}
				int sent = 0;
				var pin = GCHandle.Alloc( pcm.Data, GCHandleType.Pinned );
				try
				{
					while ( true )
					{
						session.Token.ThrowIfCancellationRequested();
						uint queued;
						lock ( _sync )
						{
							session.Token.ThrowIfCancellationRequested();
							queued = SDL_GetQueuedAudioSize( _device );
							// Keep at most 256 KiB in SDL's copying queue, in whole PCM frames.
							int count = Math.Min( pcm.Data.Length - sent, Math.Max( 0, 262144 - (int)queued ) );
							int frame = pcm.Channels * pcm.BitsPerSample / 8;
							count -= count % frame;
							if ( count > 0 )
							{
								if ( SDL_QueueAudio( _device, IntPtr.Add( pin.AddrOfPinnedObject(), sent ), (uint)count ) != 0 ) throw SdlError();
								sent += count;
								queued = SDL_GetQueuedAudioSize( _device );
							}
							SDL_PauseAudioDevice( _device, 0 );
						}
						bool complete = sent == pcm.Data.Length && queued == 0;
						progress?.Report( new PlaybackProgress( TimeSpan.FromSeconds( (sent - queued) / (double)pcm.BytesPerSecond ), pcm.Duration, queued, complete ) );
						if ( complete ) break;
						await Task.Delay( 40, session.Token ).ConfigureAwait( false );
					}
				}
				finally { pin.Free(); }
			}
			finally
			{
				if ( entered )
				{
					lock ( _sync )
					{
						if ( _device != 0 ) { SDL_ClearQueuedAudio( _device ); SDL_CloseAudioDevice( _device ); _device = 0; }
					}
					if ( initialized ) SDL_QuitSubSystem( 0x10 );
					_playGate.Release();
				}
				lock ( _sync )
				{
					if ( ReferenceEquals( _current, session ) ) _current = null;
					session.Dispose();
				}
			}
		} );
	}

	public void Stop() { lock ( _sync ) StopLocked(); }
	private void StopLocked()
	{
		_current?.Cancel();
		if ( _device != 0 ) { SDL_PauseAudioDevice( _device, 1 ); SDL_ClearQueuedAudio( _device ); }
	}
	public void Dispose()
	{
		lock ( _sync ) { if ( _disposed ) return; _disposed = true; StopLocked(); }
		// The worker's finally closes the device/decoder; never block the UI thread waiting for decoding.
	}
	private static Exception SdlError() => new InvalidOperationException( "Audio device unavailable: " + Marshal.PtrToStringUTF8( SDL_GetError() ) );
	[StructLayout( LayoutKind.Sequential )]
	private struct AudioSpec
	{
		public int Frequency;
		public ushort Format;
		public byte Channels, Silence;
		public ushort Samples, Padding;
		public uint Size;
		public IntPtr Callback, UserData;
	}
	[DllImport( Sdl, CallingConvention = CallingConvention.Cdecl )] private static extern int SDL_InitSubSystem( uint flags );
	[DllImport( Sdl, CallingConvention = CallingConvention.Cdecl )] private static extern void SDL_QuitSubSystem( uint flags );
	[DllImport( Sdl, CallingConvention = CallingConvention.Cdecl )] private static extern IntPtr SDL_GetError();
	[DllImport( Sdl, CallingConvention = CallingConvention.Cdecl )] private static extern uint SDL_OpenAudioDevice( IntPtr device, int capture, ref AudioSpec desired, out AudioSpec obtained, int changes );
	[DllImport( Sdl, CallingConvention = CallingConvention.Cdecl )] private static extern void SDL_CloseAudioDevice( uint device );
	[DllImport( Sdl, CallingConvention = CallingConvention.Cdecl )] private static extern void SDL_PauseAudioDevice( uint device, int pause );
	[DllImport( Sdl, CallingConvention = CallingConvention.Cdecl )] private static extern int SDL_QueueAudio( uint device, IntPtr data, uint length );
	[DllImport( Sdl, CallingConvention = CallingConvention.Cdecl )] private static extern uint SDL_GetQueuedAudioSize( uint device );
	[DllImport( Sdl, CallingConvention = CallingConvention.Cdecl )] private static extern void SDL_ClearQueuedAudio( uint device );

	public const int MaxInputBytes = 32 * 1024 * 1024;
	public const int MaxDecodedBytes = 128 * 1024 * 1024;
	private const string Mpg = "libmpg123.so.0";
	private static readonly Lazy<int> MpgInitialization = new( () => mpg123_init() );

	public sealed record PcmAudio( byte[] Data, int SampleRate, int Channels, int BitsPerSample )
	{
		public int BytesPerSecond => checked( SampleRate * Channels * (BitsPerSample / 8) );
		public TimeSpan Duration => TimeSpan.FromSeconds( (double)Data.Length / BytesPerSecond );
	}

	/// <summary>Decode RIFF PCM, SDT raw PCM, or MPEG Layer II without files or child processes.</summary>
	public static PcmAudio Decode( byte[] data, bool isPcm, CancellationToken cancellationToken,
		int sampleRate = 22050, int bitsPerSample = 16, int channels = 1 )
	{
		ArgumentNullException.ThrowIfNull( data );
		cancellationToken.ThrowIfCancellationRequested();
		if ( data.Length == 0 || data.Length > MaxInputBytes )
			throw new InvalidDataException( "Audio preview requires a nonempty track of at most 32 MiB." );
		if ( data.Length >= 12 && data.AsSpan( 0, 4 ).SequenceEqual( "RIFF"u8 ) )
			return DecodeWave( data, cancellationToken );
		if ( isPcm )
			return ValidatePcm( (byte[])data.Clone(), sampleRate, channels, bitsPerSample );
		if ( !OperatingSystem.IsLinux() )
			throw new PlatformNotSupportedException( "Native MP2 preview currently requires Linux and libmpg123.so.0." );
		if ( MpgInitialization.Value != 0 )
			throw new InvalidOperationException( "The native MPEG decoder could not initialize." );
		var handle = mpg123_new( IntPtr.Zero, out int error );
		if ( handle == IntPtr.Zero )
			throw new InvalidOperationException( $"Cannot create MPEG decoder ({error})." );
		try
		{
			CheckMpg( mpg123_format_none( handle ) );
			mpg123_rates( out var rates, out var count );
			for ( int i = 0; i < checked((int)count); i++ )
				CheckMpg( mpg123_format( handle, Marshal.ReadIntPtr( rates, i * IntPtr.Size ), 3, 0xd0 ) );
			CheckMpg( mpg123_open_feed( handle ) );
			CheckMpg( mpg123_feed( handle, data, (nuint)data.Length ) );
			using var output = new MemoryStream();
			var buffer = new byte[65536];
			int rate = 0, channelCount = 0;
			while ( true )
			{
				cancellationToken.ThrowIfCancellationRequested();
				int result = mpg123_read( handle, buffer, (nuint)buffer.Length, out var done );
				if ( result == -11 ) // MPG123_NEW_FORMAT
				{
					CheckMpg( mpg123_getformat( handle, out var nativeRate, out int nativeChannels, out int encoding ) );
					if ( encoding != 0xd0 || (rate != 0 && (rate != (int)nativeRate || channelCount != nativeChannels)) )
						throw new InvalidDataException( "Changing MPEG audio formats are not supported in preview." );
					rate = checked((int)nativeRate);
					channelCount = nativeChannels;
				}
				if ( done > (nuint)buffer.Length || output.Length + (long)done > MaxDecodedBytes )
					throw new InvalidDataException( "Decoded audio exceeds the 128 MiB preview limit." );
				output.Write( buffer, 0, checked((int)done) );
				if ( result is -10 or -12 ) break; // NEED_MORE / DONE: all supplied input drained
				if ( result != 0 && result != -11 ) CheckMpg( result );
			}
			return ValidatePcm( output.ToArray(), rate, channelCount, 16 );
		}
		finally { mpg123_delete( handle ); }
	}

	private static PcmAudio ValidatePcm( byte[] data, int rate, int channels, int bits )
	{
		if ( rate is < 8000 or > 192000 || channels is < 1 or > 2 || bits is not (8 or 16)
			|| data.Length == 0 || data.Length > MaxDecodedBytes || data.Length % (channels * bits / 8) != 0 )
			throw new InvalidDataException( "Unsupported or empty PCM audio (preview supports 8/16-bit mono/stereo)." );
		return new PcmAudio( data, rate, channels, bits );
	}

	private static PcmAudio DecodeWave( byte[] data, CancellationToken token )
	{
		if ( !data.AsSpan( 8, 4 ).SequenceEqual( "WAVE"u8 ) ) throw new InvalidDataException( "Not a WAVE file." );
		int rate = 0, channels = 0, bits = 0, start = -1, length = 0;
		for ( int offset = 12; offset <= data.Length - 8; )
		{
			token.ThrowIfCancellationRequested();
			uint size = BinaryPrimitives.ReadUInt32LittleEndian( data.AsSpan( offset + 4 ) );
			if ( size > data.Length - offset - 8 ) throw new InvalidDataException( "Truncated WAVE chunk." );
			var id = data.AsSpan( offset, 4 );
			int body = offset + 8;
			if ( id.SequenceEqual( "fmt "u8 ) )
			{
				if ( size < 16 || BinaryPrimitives.ReadUInt16LittleEndian( data.AsSpan( body ) ) != 1 )
					throw new InvalidDataException( "WAVE preview supports uncompressed PCM only." );
				channels = BinaryPrimitives.ReadUInt16LittleEndian( data.AsSpan( body + 2 ) );
				rate = BinaryPrimitives.ReadInt32LittleEndian( data.AsSpan( body + 4 ) );
				bits = BinaryPrimitives.ReadUInt16LittleEndian( data.AsSpan( body + 14 ) );
			}
			if ( id.SequenceEqual( "data"u8 ) ) { start = body; length = (int)size; }
			offset = checked(body + (int)size + (int)(size & 1));
		}
		if ( start < 0 ) throw new InvalidDataException( "WAVE data chunk is missing." );
		return ValidatePcm( data.AsSpan( start, length ).ToArray(), rate, channels, bits );
	}

	private static void CheckMpg( int result )
	{
		if ( result != 0 ) throw new InvalidDataException( $"Native MPEG decoding failed ({result})." );
	}

	[DllImport( Mpg, CallingConvention = CallingConvention.Cdecl )] private static extern int mpg123_init();
	[DllImport( Mpg, CallingConvention = CallingConvention.Cdecl )] private static extern IntPtr mpg123_new( IntPtr decoder, out int error );
	[DllImport( Mpg, CallingConvention = CallingConvention.Cdecl )] private static extern void mpg123_delete( IntPtr handle );
	[DllImport( Mpg, CallingConvention = CallingConvention.Cdecl )] private static extern int mpg123_format_none( IntPtr handle );
	[DllImport( Mpg, CallingConvention = CallingConvention.Cdecl )] private static extern void mpg123_rates( out IntPtr rates, out nuint count );
	[DllImport( Mpg, CallingConvention = CallingConvention.Cdecl )] private static extern int mpg123_format( IntPtr handle, nint rate, int channels, int encodings );
	[DllImport( Mpg, CallingConvention = CallingConvention.Cdecl )] private static extern int mpg123_open_feed( IntPtr handle );
	[DllImport( Mpg, CallingConvention = CallingConvention.Cdecl )] private static extern int mpg123_feed( IntPtr handle, byte[] input, nuint size );
	[DllImport( Mpg, CallingConvention = CallingConvention.Cdecl )] private static extern int mpg123_read( IntPtr handle, byte[] output, nuint size, out nuint done );
	[DllImport( Mpg, CallingConvention = CallingConvention.Cdecl )] private static extern int mpg123_getformat( IntPtr handle, out nint rate, out int channels, out int encoding );
}
