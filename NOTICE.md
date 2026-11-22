# Notice

## VoiceType source reuse

Parts of `src\VsCopilotChatVoice.Capture` are adapted from **VoiceType**, a separate project by the same owner as this repository,
at revision `7c0b6f8`. VoiceType has no tracked LICENSE or NOTICE file; the owner confirmed on 2026-11-22 that it is their own
project and that selective reuse in this repository is permitted. Only the files and ideas below were reused, with the changes
described in each file's header comment. No VoiceType tray, settings, history, hotkey hook, clipboard helper, model or binary is
copied.

| This repository | Adapted from VoiceType (rev `7c0b6f8`) |
| --- | --- |
| `src\VsCopilotChatVoice.Capture\AudioSource.cs` | `AudioCaptureService.cs` |
| `src\VsCopilotChatVoice.Capture\PcmWaveWriter.cs` | `WavFileSessionWriter.cs`, `AudioLevelMeter.cs` |
| `src\VsCopilotChatVoice.Capture\LevelMeter.cs` | idea from `AudioLevelMeter.cs` (own dBFS mapping) |
| `src\VsCopilotChatVoice.Capture\Transcription\ProcessJob.cs` | `ChildProcessJob.cs` |
| `src\VsCopilotChatVoice.Capture\Transcription\TranscriptionRunner.cs` | process lifecycle of `WhisperProcessRunner.cs` (no silent fallbacks) |
| `src\VsCopilotChatVoice.Pill\PillWindow.cs`, `src\Shared\PillPresentation.cs` | overlay idea only; default values reused, behaviour differs |

If a different licence is later chosen for either project, update this notice.

## Third-party components

- **NAudio** is the only package the external capture library uses. It is not bundled in the Visual Studio extension.
- **whisper.cpp** engines and ggml models are supplied by the user. This repository neither bundles nor downloads them.
