---
title: FileTools integrated audio playback
summary: In-process SDL2 and mpg123 SDT playback, native ownership boundaries and silent GUI verification.
kind: project
status: active
audience: both
last_verified: 2026-11-14
source_paths:
  - source/OpenTP.FileTools/MainWindow.PreviewCommon.cs
  - source/OpenTP.FileTools/MainWindow.AudioPlayback.cs
  - source/OpenTP.FileTools/Audio/BrowserAudioPlayer.cs
related:
  - filetools.md
  - ../reference/supported-formats.md
---

# FileTools integrated audio playback

## Scope and backend

The SDT grid's existing **Play** button now plays inside the browser process. On first use a toolbar is inserted above the SDT grid: **Play again**, **Stop**, and a status showing the track, elapsed/total duration, and queued bytes. No external application, shell association, temporary audio file, FFmpeg process, or NuGet package is used. Exports are unchanged.

Backend: Linux `libSDL2-2.0.so.0` queued audio plus `libmpg123.so.0` feed-mode MPEG decoding. Both libraries were already installed on the implementation host; no installation or project/package changes were necessary. Native ABI bindings are intentionally Linux-only; the verified target is little-endian Linux AMD64. Other Linux architectures are not qualified by these tests. Unsupported platforms, missing libraries, decoder failures and unavailable devices become visible preview/status messages, not exceptions escaping an async click handler.

Supported preview inputs:

- SDT type 2/3 raw unsigned 8-bit or signed little-endian 16-bit PCM, mono, using compact-header sample rate/resolution.
- Standard RIFF/WAVE uncompressed PCM, 8/16-bit mono/stereo.
- Actual SDT MPEG Layer II mono/stereo, decoded by mpg123 to interleaved signed 16-bit PCM at its native rate. This is not a hand-written or guessed MP2 codec.

First limitations: Linux native-library names are required; compressed WAVE/ADPCM and changing-format MPEG streams are not supported. Playback position is derived from SDL queue consumption, not a hardware DAC timestamp; final device buffering can add a small output latency. Seeking, pause, mixing and volume controls are not included.

## Shipped SDT header detail

The shipped archives examined have a 40-byte entry header. Offset 24 is a little-endian `u16` sample rate, byte 26 the sample resolution, and byte 27 the type. The existing shared `SoundFile` reader reads wider integers and starts `SoundData` eight bytes late; its public type field is consequently not reliable for these compact entries. For example, `Sqwrt000` has raw PCM type 2 in byte 27 while the public enum reads `NONE`.

Playback alone recovers the original compact metadata and exact payload from `MP2File.Data`, which preserves the complete entry. No shared format reader or export code was changed. This avoids dropping the first eight audio bytes or appending bytes from the next header. Archive files remain read-only. Track names are display text only and never become filesystem paths in playback.

## Ownership, limits and cancellation

- One engine per window and one active playback session. Starting another track cancels the previous decode/play task; a semaphore ensures its native cleanup completes before the replacement opens a device.
- Stop pauses the native device and clears its queue immediately; worker `finally` blocks free pins, close devices and delete MPEG handles.
- Replacing `PreviewArea.Content` cancels playback and releases toolbar/track references. Window `Closed` cancels and disposes the engine. Generation checks discard stale asynchronous progress and errors.
- Decode runs off the UI thread. Every decode-read iteration and queue refill observes cancellation. UI controls are updated through Avalonia's dispatcher.
- Encoded/raw input: at most 32 MiB; decoded PCM: at most 128 MiB; SDL copying queue: at most 256 KiB. Frame-alignment, sample format, chunk extent and sample-rate checks reject unsupported/malformed PCM. No unbounded external process or output file is involved.
- mpg123 initialization is process-wide and lazy; handles are per decode. SDL audio subsystem initialization/quit are balanced per playback session. The engine does not call global `SDL_Quit` or `mpg123_exit` and thus does not tear down unrelated native users.

## Verification artifact

External, reproducible harness and logs (not part of the repository):

`/home/bazzite/Documents/repos/OpenTPI-filetools-audio/`

The harness references the actual built FileTools assembly and uses real shipped archive bytes, not generated stand-in audio. Standard RIFF framing is additionally tested around unchanged shipped PCM. `SDL_AUDIODRIVER=dummy` exercises actual native device opening, queueing, consumption, completion and cleanup without unexpected audible output or opening another application.

Observed decoded fixtures:

| Archive under `OGData/Data` | Browser entry | Native decoded output |
|---|---|---|
| `levels/science/Sound/RideHD.sdt` | `Sqwrt000.mp2` (source name `Sqwrt000.wav`; shared reader renames it) | raw PCM, 5,634 bytes, 22,050 Hz mono, 0.1277551 s |
| `levels/science/Sound/AmbientHD.sdt` | `bike bell3.mp2` | MP2, 69,888 PCM bytes, 22,050 Hz mono, 1.5847619 s |
| `levels/science/Music/MusicHD.sdt` | `Level1-1.mp2` | MP2, 1,525,248 PCM bytes, 22,050 Hz stereo, 17.2930612 s |

All three were played through SDL's dummy driver to a fully drained queue, with monotonic elapsed progress and a queue never exceeding 262,144 bytes. The stereo music test reached the queue cap and refilled across its full duration. Checks also passed for explicit Stop, replacement/repeated play (five cycles), caller cancellation, disposal/idempotence/use-after-dispose, RIFF framing, bounds, partial PCM frames, pre-canceled decode, missing SDL2/mpg123 and invalid audio driver. PCM SHA-256 hashes and exact progress counts are in `green-native.log`.

TDD evidence: `red-api.log` records the missing playback API assertion, `red-decode.log` the missing decode assertion, `red-playback.log` the missing native playback assertion, and `red-ui.log` rejects the old external-player path. These failures were executed before their corresponding implementation slices. `test_ui_wiring.py` is a source-level wiring/lifetime guard, **not** a live GUI interaction test.

Commands:

```sh
cd /home/bazzite/Documents/repos/OpenTPI
dotnet build source/OpenTP.FileTools/OpenTP.FileTools.csproj --no-restore -v:q

cd /home/bazzite/Documents/repos/OpenTPI-filetools-audio
SDL_AUDIODRIVER=dummy dotnet run --project AudioHarness.csproj -t:Rebuild -p:GenerateRuntimeConfigurationFiles=true
SDL_AUDIODRIVER=dummy dotnet bin/Debug/net8.0/AudioHarness.dll --missing-library
SDL_AUDIODRIVER=dummy dotnet bin/Debug/net8.0/AudioHarness.dll --missing-decoder
SDL_AUDIODRIVER=invalid-test-driver dotnet bin/Debug/net8.0/AudioHarness.dll --bad-device
python3 test_ui_wiring.py
```

The ordinary relative-project FileTools build now completes with zero warnings/errors without a `ProduceReferenceAssembly` override. The earlier missing-reference failure was reproduced when alternating absolute `/home` and `/var/home` project identities; VS Code tasks now use relative project paths. The external harness is rebuilt explicitly because incremental runs sometimes lost its generated runtimeconfig.

Independent review additionally exercised actual grid Play, completion, Play again, Stop, rapid replacement and switching previews in a separate Xvfb instance with SDL dummy audio. Screenshots are retained in the external evidence directory under `gui-review/`. Existing user windows were not touched. Audible hardware output and window-close cleanup remain unexercised; window-close handling was reviewed statically. PCM8, stereo RIFF, malformed chunks, format-changing MPEG and concurrent first decoder initialization need additional dedicated regression cases; the shipped fixtures establish PCM16 mono and MPEG mono/stereo, not those extra cases.

## Primary API references

Official API documentation consulted:

- SDL2 device specification, zero allowed-change flags and paused initial state: <https://wiki.libsdl.org/SDL2/SDL_OpenAudioDevice>
- SDL2 queue API, copying ownership, queue byte units and null-callback requirement: <https://wiki.libsdl.org/SDL2/SDL_QueueAudio>
- mpg123 memory-feed decoding, read status codes: <https://www.mpg123.de/api/group__mpg123__input.shtml>
- mpg123 allowed format matrix, native `long` rate ABI, format-change notification: <https://www.mpg123.de/api/group__mpg123__output.shtml>
