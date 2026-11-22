# VsCopilotChatVoice feature progress

Generated 2026-11-22 23:07 from `docs\FEATURE_CHECKLIST.md` by `scripts\agent\New-FeatureDashboard.ps1`. Do not edit by hand. Same content as `feature-dashboard.html`.

**Overall: 76% (85 of 111 complete, 4 in progress (Phase 5, Phase 7), 6 blocked (Phase 4b, Phase 5))**  🟩🟩🟩🟩🟩🟩🟩🟩🟦🟥

Legend: 🟩 done, 🟦 in progress, 🟥 blocked, ⬜ open. Phase icons: ✅ complete, 🔵 in progress, 🔴 blocked, ⚪ not started.

## 🔴 Blocked - needs attention

- 🟥 **Phase 4b**: Amplitude/waveform feedback shown by the toolbar Mic button and the pill, from that level. Pill side done (level, poller, controller `Controller.Level`, host waveform); the mic-button side is blocked on the Phase 5 capture lifecycle (see the mic button fill item below).
- 🟥 **Phase 4b**: Mic button amplitude fill driven from `CaptureSession.Level` (polled timer, stops and resets when not recording). Blocked on Phase 5; parked by the user 2026-11-22 until the Phase 5 capture lifecycle is wired: the VSIX cannot reference Capture, so the level needs a channel from the external process.
- 🟥 **Phase 5**: Hold-to-talk, toggle and Right-Ctrl gestures verified live in a chat input, including Esc/cancel and contention with another instance. Blocked: requires wired external lifecycle and fresh approval for live microphone/chat validation.
- 🟥 **Phase 5**: Production no-overwrite/exact-origin insertion and policy-gated send verified against the originating real chat draft. Blocked: requires an authorized guarded adapter and explicit live insertion/send validation approval; fake-policy proof is not sufficient.
- 🟥 **Phase 5**: Production unreachable-chat recovery: guarded clipboard adapter and reachable Copy action on the originating instance UI. Blocked: offline Parts 4-5 are authorized, but production wiring and real clipboard/UI validation require separate approval.
- 🟥 **Phase 5**: Manual live acceptance: dictate into a real chat, edit-while-transcribing, switch chats mid-request, cancel, and failure recovery. Blocked: requires wired production adapters/lifecycle and explicit live microphone/insertion/send approval.

## 🔵 In progress

- 🟦 **Phase 5**: Live Left-Ctrl observer-only check in Exp 0.5.7 (fake capture, no microphone or delivery): gated relaunch verified with zero package errors; chat attachment, fake readiness, hold/release finalization, repeated key-down suppression, focus-loss cancellation and no late finalization verified (2026-11-22, user-run, zero package errors); the user confirmed the chat draft stayed empty and unchanged. Direct Esc cancellation is unverified: Ctrl+Esc opens the Windows Start menu, so the gesture reached focus-loss cancellation instead (Esc handling stays covered by offline tests only).
- 🟦 **Phase 5**: Production microphone capture and transcription wired into the gesture lifecycle (depends on Phase 4b). Slice2/3 committed468b33a. Slice4 adds acknowledged read-aloud stop behind the same capture gate: registered native/legacy/Preview stops plus verified extension-owned speech-worker exit before controller Start; five-second visible failure to Idle, generation/cancel fencing and playback suppression through recording. Independent fresh no-deploy build/all21 serial routes pass4,259 assertions (reader-stop61, capture-wiring219, offline-wiring219, input-capture214, playback220, silent-speech110); no scoped findings, forbidden VSIX payloads/references zero, manifests BOM-free. Live acceptance still needs fresh approval/exact hardware gate; delivery/recovery remains separate. Candidate0.5.15 uninstalled; user reports Exp0.5.13. Existing default-bin Reader packaging caveat retained. AudioPolicy.cs and ReaderSpeechBackend.cs hashes unchanged; Phase4b/backlog notes preserved.
- 🟦 **Phase 5**: Authoritative native contract (or approved fallback) to read, insert into and send the originating chat draft. Slice6 approved UIA fallback design drafted (2026-11-22), not implemented: existing pure helper/commit/recovery contracts reused unchanged; ranked ValuePattern, TextPattern/clipboard and synthetic-key options, exact-origin/revision/focus/read-back checks and default-off send documented. UIA preflight/read-back alone is non-atomic and cannot prove no-overwrite; legacy UIA remains unsupported by the guarded backend. Production adapter/capability proof and fresh live insertion/send approval remain pending.
- 🟦 **Phase 7**: Failure and cleanup review: killed worker, killed pill, engine crash, microphone unplugged and Visual Studio exit leave no stray process, recording or temp file. Code review plus a live no-microphone check (fake engine, real runner and pill host on Exp) PASSED for: runner killed with and without the pill (engine and host both exit), pill host killed mid-request (runner finishes, no engine left), engine killed externally, engine failure; no stray runner, host, engine or temp file afterwards. Open: microphone unplug needs hardware (code path deletes the partial WAV); Visual Studio exit is covered by the host exiting when the chat window is gone, not yet tested live. Fixed offline (voice-runner probe 193 assertions): F1, each record run sweeps `vcv-record-<32 hex>.wav` temp files older than one hour (younger or differently named files are never touched), and F2, a `TimeoutException` from capture cleanup or the stop acknowledgement is now a failed recording with the wave deleted.

| | Phase | Done | Progress |
| --- | --- | --- | --- |
| ✅ | Phase 1 - Metadata foundation | 4/4 | 🟩🟩🟩🟩🟩🟩🟩🟩🟩🟩 100% |
| ✅ | Phase 2 - Native reader and external speech | 6/6 | 🟩🟩🟩🟩🟩🟩🟩🟩🟩🟩 100% |
| ✅ | Phase 3 - Settings | 22/22 | 🟩🟩🟩🟩🟩🟩🟩🟩🟩🟩 100% |
| ✅ | Phase 4a - External capture probe | 9/9 | 🟩🟩🟩🟩🟩🟩🟩🟩🟩🟩 100% |
| 🔴 | Phase 4b - Transcription, pill and model discovery (done except blocked/deferred items) | 28/31 (2 blocked) | 🟩🟩🟩🟩🟩🟩🟩🟩🟩🟥 90% |
| 🔴 | Phase 5 - Input gestures and safe insertion | 15/22 (+3 in progress) (4 blocked) | 🟩🟩🟩🟩🟩🟩🟩🟦🟦🟥 68% |
| 🔵 | Phase 6 - Reply delivery and playback policy | 1/9 | 🟩⬜⬜⬜⬜⬜⬜⬜⬜⬜ 11% |
| 🔵 | Phase 7 - Hardening and release acceptance | 0/8 (+1 in progress) | 🟦🟦⬜⬜⬜⬜⬜⬜⬜⬜ 0% |

## ✅ Phase 1 - Metadata foundation - 4/4

- ✅ Conservative native chat discovery and typed identity capture.
- ✅ Current-user/session/peer/lifetime fencing and graceful shutdown.
- ✅ Read-only metadata contract with explicit unsupported capability reporting.
- ✅ Actual-DLL regression coverage and official isolated Exp verification.

## ✅ Phase 2 - Native reader and external speech - 6/6

- ✅ Shared speech-free reader model/navigation/preference extraction.
- ✅ External speech worker with pause/resume/seek/cancel lifecycle.
- ✅ Native VS Tool Window presentation with float-first VS-managed layout.
- ✅ Prepared paired Detailed/Concise fixture and paused version switching.
- ✅ Reader keyboard, focus, Follow, frame-lifecycle and cleanup regression coverage.
- ✅ Exp checks for floating/docking, keyboard navigation, theme/DPI and two-instance behavior.

## ✅ Phase 3 - Settings - 22/22

- ✅ Scoped storage model: global, solution and temporary VS-window scopes.
- ✅ Precedence and inheritance: window > solution > global > built-in.
- ✅ Clear inherited/overridden state and global restore defaults.
- ✅ Validation, explicit persistence errors and isolated preference-path tests.
- ✅ Cross-instance store invalidation/update behavior.
- ✅ Concise/Detailed remembered preference preservation and scoped override consumption.
- ✅ Available voice discovery and exact selected-voice validation.
- ✅ Rate and volume controls.
- ✅ External Preview and Stop; no speech synthesis in devenv.exe.
- ✅ No silent fallback when a selected voice is unavailable.
- ✅ Audio policy: Off, configurable ducking and suppression.
- ✅ Worker/VS audio-session exclusion and session restoration after completion, cancellation or failure.
- ✅ Core Audio HRESULT validation and partial-mutation rollback.
- ✅ Theme-aware reader presentation, theme/font overrides and High Contrast precedence.
- ✅ Settings button wiring; Mic and Speaker remain disabled.
- ✅ Actual-DLL regression routes and no-deploy MSBuild verification.
- ✅ Official isolated Exp installation and package-load verification for 0.5.7. Evidence: installed in Exp 063a2394 with the installed DLL hash matching the build (2026-11-22); the gated Exp relaunch and the later 0.5.8/0.5.9 relaunches logged zero package errors, and the user confirmed Settings persistence (Hold key) in the installed 0.5.7.
- ✅ Manual audible Preview and selected voice/rate/volume acceptance (verified manually by the user, 2026-11-22).
- ✅ Manual duck/suppress and prior-volume restoration acceptance (Settings Preview verified manually by the user in Exp 0.5.10, 2026-11-22; failed-restore reporting fix in `6364e04`).
- ✅ Reader playback applies the audio policy. The native reader ducks other audio but ducked its own voice from paragraph 2: `IAudioSessionControl2` in `AudioPolicy` omitted two base-interface slots, so `GetProcessId` returned garbage and the worker exclusion never matched; fixed (Exp 0.5.12). Other audio also briefly un-ducked in the paragraph gap; a 2 s release grace now bridges it (Exp 0.5.13). Both verified manually by the user (2026-11-22).
- ✅ Manual theme, DPI, High Contrast, focus and accessibility acceptance (verified manually by the user, 2026-11-22).
- ✅ Final local commit review and Phase 3 commit (`8915abb`).

## ✅ Phase 4a - External capture probe - 9/9

- ✅ External net48 capture project; no microphone capture in devenv.exe.
- ✅ Synthetic capture lifecycle and bounded cleanup probe (218 assertions).
- ✅ WAV writing plus PCM RMS/peak statistics.
- ✅ Hardware probe gated by `VSCOPILOTCHATVOICE_CAPTURE_HW=1`.
- ✅ Maximum three-second hardware capture; print only duration, bytes and levels.
- ✅ Delete temporary recording after the probe.
- ✅ No model downloads, bundled Whisper binaries or bundled models.
- ✅ Defer transcription until a user-provided engine and model path are explicitly available.
- ✅ Re-run the hardware probe after audit fixes R1/F1 (first-buffer Ready): 1.60 s, 51,200 bytes, RMS 0.0246, peak 0.268, WAV deleted.

## 🔴 Phase 4b - Transcription, pill and model discovery (done except blocked/deferred items) - 28/31

- 🟥 Amplitude/waveform feedback shown by the toolbar Mic button and the pill, from that level. Pill side done (level, poller, controller `Controller.Level`, host waveform); the mic-button side is blocked on the Phase 5 capture lifecycle (see the mic button fill item below).
- 🟥 Mic button amplitude fill driven from `CaptureSession.Level` (polled timer, stops and resets when not recording). Blocked on Phase 5; parked by the user 2026-11-22 until the Phase 5 capture lifecycle is wired: the VSIX cannot reference Capture, so the level needs a channel from the external process.
- ⬜ Automatic launch: one host per open Visual Studio window, started and stopped without running the script by hand (watcher form deferred by the user; the VSIX still must not reference the host).
- ✅ Source permission and required notices recorded for VoiceType code copied (`NOTICE.md`; owner confirmed VoiceType is their own repo, 2026-11-22).
- ✅ External transcription runner: bounded cancellable process, concurrent output drains, explicit success contract, no silent fallback (synthetic `--transcription-probe` 96; audited; unwired).
- ✅ Engine and model validation from a user-provided path; refuse missing or invalid models; no bundled binaries, models or downloads (no discovery/search by design).
- ✅ Capture exposes a smoothed live microphone level (`CaptureSession.Level`, `LevelMeter`; `--capture-probe` 250; no UI consumer yet).
- ✅ Pure `PillLevelPoller`: samples a level source every 50 ms only while the request is Listening, reports sampled vs changed so a steady level still advances the waveform, ends on state change or source fault (`--pill-probe` 151; unwired).
- ✅ Pure pill model: state machine, 10 s error/clipboard and 3 s cancel notice timing, anchored placement that hides when misplaced, explicit invalid-colour/opacity reporting, High Contrast flag (`--pill-probe` 132; audited; unwired, no UI).
- ✅ Pill window adapter (external WPF library `VsCopilotChatVoice.Pill`): click-through, no-activate, hides when there is nothing to show or no safe placement, waveform from the live level, High Contrast system colours (`--pill-window-probe` 108; window never shown; unwired).
- ✅ Pill window audit fixes: styles verified before the handle is cached, default/invalid placement hides, failures hide before rethrow, layout-only updates do not advance the waveform, text trimming bounded.
- ✅ Pill window known limitation resolved: it is a global topmost window, so the host hides it when the owner or the pill's own rectangle is covered or the owner is minimized (owner-based z-order not done; hit test samples the rectangle's centre, inset corners and lower centre). `--pill-host-probe` 88; live Exp check 2026-11-22 (150% scale, no microphone): a topmost non-activating window over only the strip above the textbox left the old host's pill visible and hid the new host's pill.
- ✅ Pill host process shell (`VsCopilotChatVoice.PillHost`, external WinExe, never in the VSIX): STA dispatcher, per-monitor-V2 DPI aware, 50 ms tick through `PillHostController`, strict stdin protocol (`PillHostProtocol`, `--pill-host-protocol-probe` 264), exit codes 0/2/3/4, hides on any failure or stdin EOF. Built and smoke-tested without painting (no anchor: quit/EOF exit 0, bad argument and ungated `--test-anchor` exit 4). Not wired to the chat.
- ✅ Pure `PillAnchorMapper`: textbox-only anchor, controls row, draft measurement, owner/work-area visible area and DPI to `PillPlacementInput`; a missing or clipped textbox hides the pill (`--pill-anchor-probe` 34). anchor rectangle = the chat prompt textbox bounds only (the pill is centred on the textbox, never on the whole chat panel; user request 2026-11-22), controls row, draft measurement, visible area and that monitor's DPI.
- ✅ Gated `--pill-window-visible-probe` run with user approval: `PASS: visible pill, 6 assertions; focus unchanged` (2026-11-22).
- ✅ Pill shown in the prompt-textbox text row, not the whole chat tool window: approved by the user in an Exp VS window with a fixed test anchor on 2026-11-22 (anchor = text row only, bottom-aligned above the controls row; user decision 2026-11-22). The real textbox anchor still comes from the measurer item below.
- ✅ Pill resized to 32 DIP tall with a 4 DIP gap so it fits above the controls row at real 150% scale (user-approved 2026-11-22; `PillWindow.PillHeightDip`, `PillPlacement.GapDip`; message fonts trimmed to 12/9.5 pt; `--pill-probe` 151, `--pill-anchor-probe` 34, `--pill-window-probe` 108).
- ✅ Translucent pill look and host `style <colour|default> <opacity|default>` command: default opacity 70% (user-chosen on screen 2026-11-22), colour/opacity changed live without restarting, High Contrast still overrides (`--pill-host-protocol-probe` 264).
- ✅ Pill colour and transparency settings in the scoped settings (global/solution/window, new "Listening pill" section: `#RRGGBB` text box and 0-80% transparency slider, default 30%; invalid values refused, stored values validated; `--settings-probe` 155; `PillHostProtocol.TryBuildStyleLine` turns them into the `style` line).
- ✅ Pill host follows the saved pill look: `PillStyleWatcher` reads global (and `--solution`) pill colour/transparency through the new read-only `ScopedSettingsStore.PeekGlobal/PeekSolution` (no lock, no write, no legacy import), polled every second, and applies a `style` command at start and on change; unreadable or invalid files keep the current look; window-scope overrides are not visible to the host (`--pill-style-probe` 25; bad `--solution` exits 4; not painted).
- ✅ External launcher script `scripts\agent\Start-PillHost.ps1` (manual, one chosen VS window): resolves a devenv window by `-Hwnd` or a unique `-TitleContains`, finds the solution from that devenv's command line, starts the host with `--chat-hwnd` and `--solution` and the paint guard set for that child only, holds the stdin pipe open, and the host exits when the window closes or the launcher is stopped. Checked 2026-11-22: dry runs and every refusal path, and a live run on the Exp window (host started under the launcher; stopping only the launcher made the host exit). The VSIX does not reference it.
- ✅ Real read-only UI Automation measurer of the prompt textbox (`PillChatReader`: the `WpfTextViewHost` element holding the single visible "Ask Copilot" edit; geometry, owner, monitor work area, DPI, minimized, covered-by-another-window and draft-line rectangles only, never text) run on a background thread (`PillChatPoller`, 250 ms, results older than 1.5 s count as none) and wired to the host by `--chat-hwnd <hwnd>` (painting, refused unless `VSCOPILOTCHATVOICE_PILL_UI=1`); read-only `--measure-once <hwnd>` prints the measurement and placement (checked on the real Exp chat 2026-11-22: textbox 798x39 px at 150%; `--pill-measure-probe` 61).
- ✅ Pill fits a single-line prompt textbox by overhanging: the real textbox is 39 px (26 DIP) tall at 150% but the pill plus gap needs 54 px, so the pill stays inside as far as possible (user decision 2026-11-22): centred vertically on an empty box, just above it when a draft is in the way, never past the visible area (`--pill-probe` 155, `--pill-anchor-probe` 35, `--pill-measure-probe` 63; read-only `--measure-once` on the Exp chat no longer reports NoRoom).
- ✅ Pill painted on the real Exp chat, approved live check (2026-11-22, 150% scale, microphone not used): the host with `--chat-hwnd` showed the pill over the 39 px single-line prompt textbox at y 775-823 as predicted (overhanging, vertically centred), and exited 0 on `quit` with no leftover process. Verified by pixel comparison of screenshots and by the host window rectangle. Correction: that first run sent state commands without their request id, which the host rejects, so it showed the Starting state only; the state transitions are covered by the next items.
- ✅ Pill follows the chat in the real Exp VS (live, approved, 2026-11-22, host window rectangle compared with the read-only measurement after each step): the pill moved 200 px left with the window and narrowed with a 250 px resize, returned on restoring the geometry, hid while minimized and came back on restore, hid as Occluded under a borderless window of another process and returned when it was removed; the host exited 0 and the window was put back where it was. Not exercised: scroll (the bottom-pinned prompt box does not move with the chat list) and a DPI change (needs the Windows display scale changed). Multiple monitors: skipped by the user, who has a single monitor (covered by the offline probes only).
- ✅ Pill High Contrast confirmed on screen (2026-11-22, Windows High Contrast switched on temporarily and restored): the first run found a defect (the host kept the blue 70% look), fixed by polling the system state in the host (`--pill-host-probe` 78); then opaque system colours (fill 202020, white border) with High Contrast on and the saved look restored with it off. The pill is hidden for a few seconds while Windows repaints for the switch, then returns. An invalid colour/opacity setting never reaches the host (the protocol refuses it and the watcher keeps the current look); its reporting is covered by the pure `--pill-probe` check, so there is no live host check for it.
- ✅ Pill error and clipboard-fallback notices stay visible at least 10 seconds in the real UI; cancellation acknowledgement about 3 seconds; none dropped by a later request (live on the Exp chat, 2026-11-22, host window visibility sampled every 0.5 s: error from Listening 10 s, clipboard fallback from Transcribing 10 s, cancel 3 s; a user Start after an error replaced it, as designed, and the later request showed and expired normally).
- ✅ Pill waveform bars driven from the same level in the host, advancing once per level sample (controller `--pill-host-probe` 66; host shell accepts `level <0..1>`; the real level feed from `CaptureSession.Level` is not wired).
- ✅ Transcription runner driven by the external voice controller (`VsCopilotChatVoice.VoiceRunner`, started by hand) with a user-provided engine and model path; missing/invalid path shows a pill failure notice, never a silent fallback. Offline `--voice-runner-probe` (181) plus approved painted Exp-chat runs (no microphone); the capture/gesture-driven path stays Phase 5.
- ✅ Manual live-microphone capture acceptance with an experimental VS instance open. Approved by the user 2026-11-22 and run once through the gated `VoiceRunner --record-seconds 8` (needs `VSCOPILOTCHATVOICE_CAPTURE_HW=1`): the default microphone recorded 6.80 s (217,600 bytes, RMS 0.053, peak 0.31, stopped by the duration limit), the user's real whisper engine and `ggml-base.en.bin` returned a 63-character result with exit 0, the temporary WAV was deleted and no host or engine process was left. The slow wait came from the older engine build used (about 28 s for a 4.8 s clip); the newer build took 1.3 s alone and 1.96 s through the controller. The transcript was never printed or kept. Not covered: the pill appearance during the recording was not sampled in that run (it was checked earlier with the fake engine), and the extension itself does not use the microphone, so the gesture-driven path stays Phase 5.
- ✅ Transcription acceptance with the user's engine and model (VoiceType `whisper-cli.exe` + `ggml-base.en.bin`, used in place): `--transcription-live-probe` 9 assertions - success, cancel mid-transcription, timeout, missing and invalid model, no leftover process (synthesized audio, 2026-11-22). Live-microphone acceptance stays under the Phase 4b manual gate.

## 🔴 Phase 5 - Input gestures and safe insertion - 15/22

- 🟥 Hold-to-talk, toggle and Right-Ctrl gestures verified live in a chat input, including Esc/cancel and contention with another instance. Blocked: requires wired external lifecycle and fresh approval for live microphone/chat validation.
- 🟥 Production no-overwrite/exact-origin insertion and policy-gated send verified against the originating real chat draft. Blocked: requires an authorized guarded adapter and explicit live insertion/send validation approval; fake-policy proof is not sufficient.
- 🟥 Production unreachable-chat recovery: guarded clipboard adapter and reachable Copy action on the originating instance UI. Blocked: offline Parts 4-5 are authorized, but production wiring and real clipboard/UI validation require separate approval.
- 🟥 Manual live acceptance: dictate into a real chat, edit-while-transcribing, switch chats mid-request, cancel, and failure recovery. Blocked: requires wired production adapters/lifecycle and explicit live microphone/insertion/send approval.
- 🟦 Live Left-Ctrl observer-only check in Exp 0.5.7 (fake capture, no microphone or delivery): gated relaunch verified with zero package errors; chat attachment, fake readiness, hold/release finalization, repeated key-down suppression, focus-loss cancellation and no late finalization verified (2026-11-22, user-run, zero package errors); the user confirmed the chat draft stayed empty and unchanged. Direct Esc cancellation is unverified: Ctrl+Esc opens the Windows Start menu, so the gesture reached focus-loss cancellation instead (Esc handling stays covered by offline tests only).
- 🟦 Production microphone capture and transcription wired into the gesture lifecycle (depends on Phase 4b). Slice2/3 committed468b33a. Slice4 adds acknowledged read-aloud stop behind the same capture gate: registered native/legacy/Preview stops plus verified extension-owned speech-worker exit before controller Start; five-second visible failure to Idle, generation/cancel fencing and playback suppression through recording. Independent fresh no-deploy build/all21 serial routes pass4,259 assertions (reader-stop61, capture-wiring219, offline-wiring219, input-capture214, playback220, silent-speech110); no scoped findings, forbidden VSIX payloads/references zero, manifests BOM-free. Live acceptance still needs fresh approval/exact hardware gate; delivery/recovery remains separate. Candidate0.5.15 uninstalled; user reports Exp0.5.13. Existing default-bin Reader packaging caveat retained. AudioPolicy.cs and ReaderSpeechBackend.cs hashes unchanged; Phase4b/backlog notes preserved.
- 🟦 Authoritative native contract (or approved fallback) to read, insert into and send the originating chat draft. Slice6 approved UIA fallback design drafted (2026-11-22), not implemented: existing pure helper/commit/recovery contracts reused unchanged; ranked ValuePattern, TextPattern/clipboard and synthetic-key options, exact-origin/revision/focus/read-back checks and default-off send documented. UIA preflight/read-back alone is non-atomic and cannot prove no-overwrite; legacy UIA remains unsupported by the guarded backend. Production adapter/capability proof and fresh live insertion/send approval remain pending.
- ✅ Pure hold/toggle/Right-Ctrl gesture state model and cancellation rules.
- ✅ Saved Hold key choice (Left Ctrl by default, or Right Ctrl), scoped inheritance/reset and launch-only environment override. Approved HoldKey-only save preserves inherited fields and pending sliders; settings432 includes 35 actual-editor checks. Independent short-path no-deploy build/six serial routes pass 1,557 assertions; user manually confirmed persistence in installed Exp 0.5.7 (2026-11-22). No scoped source-review findings or live microphone.
- ✅ Current-user recording ownership primitive and contention/abandonment checks.
- ✅ Synthetic external capture-driver and gesture-coordinator foundation checks (`--input-capture-probe` 212, `--input-foundation-probe` 203; no microphone, production backend gated).
- ✅ External capture driver and gesture coordinator final review and approved local commit (foundation Parts 1-2): orchestrator review accepted under the user's delegation; foundation probes pass with no scoped findings; committed locally in `cded787` (no push).
- ✅ Pure guarded policy, bridge mapper and per-chat recovery-session probes (`--input-commit-probe` 198, `--input-target-probe` 55, `--input-recovery-probe` 324; test-exe only).
- ✅ Recovery-session hardening verified with fakes: lazy dispatcher binding, bounded worker joins, exact 4,096-id cap/replay boundary, Copy/dismissal at capacity, explicit refusal notices, post-adapter shutdown fencing and B's exact text/view surviving Copy A (`--input-recovery-probe` 324).
- ✅ Guarded policy/mapper/session final audit closure and approved local commit: approved F1/F2 fixes and final offline Parts 3-5 closure verified; independent 23-route sweep passes 7,019 assertions with no scoped findings; orchestrator review accepted and committed locally in `cded787` (no production wiring or push).
- ✅ Offline external-helper contract Part 3: immutable instance/chat/epoch-to-HWND/prompt binding, revision guards, correlated append-only acknowledgements and no retry (`--input-helper-probe` 66; independent build/six routes 1,058 assertions, no scoped findings; all six types absent from Reader/VSIX; no live helper invocation).
- ✅ Offline guarded clipboard adapter Part 4 (`--input-clipboard-probe` 43; independent isolated build/seven routes 1,101 assertions, no scoped findings; four types test-only; fake revision-guarded backend/STA adapter, no real clipboard use).
- ✅ Offline originating-instance Copy surface and native unsupported contract Part 5 (`--input-surface-probe` 33; approved F1 exclusion condition verified; final independent build/23-route serial sweep 7,019 assertions, no scoped findings; all 13 continuation types test-only and excluded from Reader/VSIX/package; no real UI host or live validation).
- ✅ Offline Phase 5 wiring slice 1: gated mic/saved Hold-key coordinator to a separately started status-only external controller, with bounded peer/session/generation IPC and acknowledgement deadlines; no audio or delivery. Independent isolated no-deploy build and 14 serial routes pass 2,897 assertions (wiring213), no scoped findings; all external payloads excluded. Live check in Exp-only 0.5.8 (2026-11-22, no microphone): mic enabled with the offline label, Left Ctrl hold and mic press each logged Starting/Listening/Stopping/Transcribing/Idle, draft unchanged, no package errors, graceful Exp close ended the controller and removed its pipe; open: direct Esc and hand-run confirmation unverified. 0.5.9 (Exp-only) fixes the idle reconnect log noise (a failed connect while idle no longer logs lifecycle decisions; wiring probe 215 assertions includes a 6.5 s no-controller run needing one timeout error and no idle entries); the missed first Ctrl hold is a documented limitation (toolbar/observer/wiring poll every 2 s, so re-attach after a chat UI rebuild can take 2 to 4 s).
- ✅ Offline Phase 5 slice5 optional external capture pill wiring: explicit pill-host option, negotiated Start-only positive HWND, geometry-only above-textbox anchoring, Listening/live levels -> Transcribing -> non-inserting completion/failure notices; cancellation/owner cleanup and missing/crashed/blocked-host isolation. `--input-pill-probe` passes275, including actual-DLL wrong-thread HWND refusal. Focused dispatcher fix removes the new pragma; fresh isolated no-deploy rebuild has zero changed-file warnings (only the known HEAD toolbar warning). Independent read-only review has no scoped findings; final37 serial routes pass9,411 assertions. VSIX0.5.16 payloads/references are clean, rebuilt DLL hash matches package and manifests are BOM-free; existing default-bin Reader caveat retained. Candidate uninstalled; no live acceptance or delivery/recovery claimed.
- ✅ Fake-adapter contract refuses changed drafts/wrong origins and gates a single never-retried send (`--input-commit-probe` 198; not live insertion proof).
- ✅ Fake-adapter unreachable-chat recovery retains text on failed Copy, gives content-free notices and clears on explicit cancel/dismiss (`--input-recovery-probe` 324).

## 🔵 Phase 6 - Reply delivery and playback policy - 1/9

- ⬜ Verified live reply delivery from a real chat into the catalog (identity, ordering, deduplication).
- ⬜ Automatic reader reopen behavior for a new reply, without stealing focus.
- ⬜ Speaker remembered-state integration (on/off remembered per scope).
- ⬜ Automatic playback policy: start, pause and stop rules, and interaction with microphone recording (no speaking while dictating).
- ⬜ Queue policy: finish current then latest.
- ⬜ Queue policy: switch immediately to the newest reply.
- ⬜ Queue policy: read all in order.
- ⬜ Real-chat Concise/Detailed acceptance and reply-version correlation.
- ✅ Speech-free captured reply catalog with stable identity, ordering, deduplication and capacity outcomes.

## 🔵 Phase 7 - Hardening and release acceptance - 0/8

- 🟦 Failure and cleanup review: killed worker, killed pill, engine crash, microphone unplugged and Visual Studio exit leave no stray process, recording or temp file. Code review plus a live no-microphone check (fake engine, real runner and pill host on Exp) PASSED for: runner killed with and without the pill (engine and host both exit), pill host killed mid-request (runner finishes, no engine left), engine killed externally, engine failure; no stray runner, host, engine or temp file afterwards. Open: microphone unplug needs hardware (code path deletes the partial WAV); Visual Studio exit is covered by the host exiting when the chat window is gone, not yet tested live. Fixed offline (voice-runner probe 193 assertions): F1, each record run sweeps `vcv-record-<32 hex>.wav` temp files older than one hour (younger or differently named files are never touched), and F2, a `TimeoutException` from capture cleanup or the stop acknowledgement is now a failed recording with the wave deleted.
- ⬜ Full cross-phase regression sweep after all production behavior is wired (every probe route, with isolated preference paths).
- ⬜ Packaging check: the VSIX contains no Capture, NAudio, runner, pill window, model or engine binary, and the package size is reviewed.
- ⬜ Official Exp installation/runtime validation for the final candidate.
- ⬜ Accessibility, theme, DPI, focus, cancellation and multi-instance acceptance.
- ⬜ Error/logging review with no silent fallback or success-shaped failure.
- ⬜ Final documentation, manual review, local commit and release artifact review.
- ⬜ Main-instance installation and push only after explicit user approval.
