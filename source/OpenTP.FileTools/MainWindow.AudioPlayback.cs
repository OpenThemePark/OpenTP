using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using OpenTP.FileTools.Audio;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	private BrowserAudioPlayer? _browserAudio;
	private DockPanel? _audioPreviewRoot;
	private TextBlock? _audioStatus;
	private Button? _audioStop;
	private MP2File? _audioTrack;
	private bool _audioLifetimeSubscribed;
	private bool _audioWindowClosed;
	private int _audioRequest;

	private void EnsureAudioToolbar()
	{
		if ( !_audioLifetimeSubscribed )
		{
			_audioLifetimeSubscribed = true;
			PreviewArea.PropertyChanged += (_, change) =>
			{
				if ( change.Property == ContentControl.ContentProperty )
				{
					StopBrowserAudio();
					_audioPreviewRoot = null;
					_audioStatus = null;
					_audioStop = null;
					_audioTrack = null;
				}
			};
			Closed += (_, _) =>
			{
				_audioWindowClosed = true;
				StopBrowserAudio();
				_browserAudio?.Dispose();
			};
		}
		if ( ReferenceEquals( _audioPreviewRoot, PreviewArea.Content ) ) return;
		if ( PreviewArea.Content is not DockPanel root )
			throw new InvalidOperationException( "Open an SDT archive preview before playing a track." );
		_audioPreviewRoot = root;
		var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness( 0, 0, 0, 10 ) };
		var replay = new Button { Content = "Play again" };
		replay.Click += async (_, _) => { if ( _audioTrack != null ) await PlayBrowserTrack( _audioTrack ); };
		_audioStop = new Button { Content = "Stop", IsEnabled = false };
		_audioStop.Click += (_, _) => StopBrowserAudio();
		_audioStatus = new TextBlock { Text = "Ready — native SDL2 / mpg123", Foreground = Brushes.Gainsboro,
			VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
		toolbar.Children.Add( replay );
		toolbar.Children.Add( _audioStop );
		toolbar.Children.Add( _audioStatus );
		DockPanel.SetDock( toolbar, Dock.Top );
		root.Children.Insert( 0, toolbar );
	}

	private void StopBrowserAudio()
	{
		_audioRequest++;
		_browserAudio?.Stop();
		if ( _audioStop != null ) _audioStop.IsEnabled = false;
		if ( _audioStatus != null ) _audioStatus.Text = "Stopped";
	}

	private async Task PlayBrowserTrack( MP2File track )
	{
		int request = -1;
		try
		{
			if ( _audioWindowClosed ) return;
			EnsureAudioToolbar();
			StopBrowserAudio();
			request = _audioRequest;
			_audioTrack = track;
			_audioStop!.IsEnabled = true;
			_audioStatus!.Text = $"Decoding {track.Name}…";
			_browserAudio ??= new BrowserAudioPlayer();

			// Shipped SDTs have a compact 40-byte header: u16 rate, u8 bits, u8 type.
			// The legacy shared reader exposes those bytes as wider fields and skips eight payload
			// bytes. Read the preserved entry buffer here, leaving archive/export behavior unchanged.
			bool pcm = track.SoundType is MP2File.SoundTypes.WAV or MP2File.SoundTypes.WAV_OLD;
			int rate = track.SampleRate, bits = track.BitsPerSample;
			byte[] payload = track.SoundData;
			if ( track.Header == 40 && track.Data.Length >= 40 )
			{
				int length = BinaryPrimitives.ReadInt32LittleEndian( track.Data.AsSpan( 4 ) );
				if ( length <= 0 || length > BrowserAudioPlayer.MaxInputBytes || length > track.Data.Length - 40 )
					throw new InvalidDataException( "Invalid SDT audio length or track exceeds the 32 MiB preview limit." );
				rate = BinaryPrimitives.ReadUInt16LittleEndian( track.Data.AsSpan( 24 ) );
				bits = track.Data[26];
				int type = track.Data[27];
				if ( type is not (2 or 3 or 36 or 37) ) throw new InvalidDataException( $"Unsupported SDT sound type {type}." );
				pcm = type is 2 or 3;
				payload = track.Data.AsSpan( 40, length ).ToArray();
			}
			var progress = new Progress<BrowserAudioPlayer.PlaybackProgress>( p => Dispatcher.UIThread.Post( () =>
			{
				if ( request != _audioRequest || _audioWindowClosed || _audioStatus == null ) return;
				_audioStatus.Text = $"{(p.Completed ? "Finished" : "Playing")} {track.Name} — {p.Position:mm\\:ss\\.f} / {p.Duration:mm\\:ss\\.f} · queued {p.QueuedBytes:N0} B";
			} ) );
			await _browserAudio.PlayAsync( payload, pcm, progress, sampleRate: rate, bitsPerSample: bits );
		}
		catch ( OperationCanceledException ) { /* Stop/new selection/close owns the visible state. */ }
		catch ( Exception ex )
		{
			if ( request != _audioRequest && request != -1 || _audioWindowClosed ) return;
			string message = ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException
				? "Native audio unavailable. Install Linux SDL2 (libSDL2-2.0.so.0) and mpg123 (libmpg123.so.0), then retry."
				: $"Audio preview unavailable: {ex.Message}";
			if ( _audioStatus != null ) _audioStatus.Text = message;
			SetStatus( message );
		}
		finally
		{
			if ( request == _audioRequest && _audioStop != null ) _audioStop.IsEnabled = false;
		}
	}
}
