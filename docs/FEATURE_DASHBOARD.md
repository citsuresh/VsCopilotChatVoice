# VsCopilotChatVoice feature progress

Generated 2026-11-22 15:49 from `docs\FEATURE_CHECKLIST.md` by `scripts\agent\New-FeatureDashboard.ps1`. Do not edit by hand. Same content as `feature-dashboard.html`.

**Overall: 61% (63 of 103 complete, 3 in progress (Phase 4b, Phase 5), 8 blocked (Phase 4b, Phase 5))**  🟩🟩🟩🟩🟩🟩🟦🟥⬜⬜

Legend: 🟩 done, 🟦 in progress, 🟥 blocked, ⬜ open. Phase icons: ✅ complete, 🔵 in progress, 🔴 blocked, ⚪ not started.

## 🔴 Blocked - needs attention

- 🟥 **Phase 4b**: Pill follows the chat in a real Visual Studio (blocked: needs approval and a live chat): scroll, move, resize, minimize/restore, covered by another window, DPI change and multiple monitors; hidden whenever misplaced.
- 🟥 **Phase 4b**: Pill High Contrast and invalid-setting behaviour confirmed on screen (blocked: needs user approval to paint): opaque system colours; an invalid colour/opacity setting is reported and the default shown.
- 🟥 **Phase 4b**: Pill error and clipboard-fallback notices stay visible (blocked: real-UI check needs user approval) at least 10 seconds in the real UI; cancellation acknowledgement about 3 seconds; none dropped by a later request.
- 🟥 **Phase 4b**: Manual live-microphone capture acceptance in an experimental VS instance (blocked: explicit user approval required; level and WAV deleted).
- 🟥 **Phase 5**: Hold-to-talk, toggle and Right-Ctrl gestures verified live in a chat input, including Esc/cancel and contention with another instance. Blocked: requires wired external lifecycle and fresh approval for live microphone/chat validation.
- 🟥 **Phase 5**: Production no-overwrite/exact-origin insertion and policy-gated send verified against the originating real chat draft. Blocked: requires an authorized guarded adapter and explicit live insertion/send validation approval; fake-policy proof is not sufficient.
- 🟥 **Phase 5**: Production unreachable-chat recovery: guarded clipboard adapter and reachable Copy action on the originating instance UI. Blocked: offline Parts 4-5 are authorized, but production wiring and real clipboard/UI validation require separate approval.
- 🟥 **Phase 5**: Manual live acceptance: dictate into a real chat, edit-while-transcribing, switch chats mid-request, cancel, and failure recovery. Blocked: requires wired production adapters/lifecycle and explicit live microphone/insertion/send approval.

## 🔵 In progress

- 🟦 **Phase 4b**: Amplitude/waveform feedback shown by the toolbar Mic button and the pill, from that level. In progress: level, poller and controller (`Controller.Level`) done and probed; host process and mic-button wiring pending.
- 🟦 **Phase 5**: External capture driver and gesture coordinator final review and approved local commit (foundation Parts 1-2; currently uncommitted). Review done 2026-11-23: the user delegated the review and local-commit approval (no push) to the orchestrator; all foundation probes pass in an isolated build and no defects were found. Local commit pending: the Phase 5 agent commits when it reaches a clean point.
- 🟦 **Phase 5**: Guarded policy/mapper/session final audit closure and approved local commit (approved F1/F2 fixes; independent closure finds no scoped defects; all20 routes pass, including recovery324/self1868/integration320; no production backend). Orchestrator review done 2026-11-23 under the user's delegation (local commit only, no push); local commit pending.

| | Phase | Done | Progress |
| --- | --- | --- | --- |
| ✅ | Phase 1 - Metadata foundation | 4/4 | 🟩🟩🟩🟩🟩🟩🟩🟩🟩🟩 100% |
| 🔵 | Phase 2 - Native reader and external speech | 6/7 | 🟩🟩🟩🟩🟩🟩🟩🟩⬜⬜ 85% |
| 🔵 | Phase 3 - Settings | 16/21 | 🟩🟩🟩🟩🟩🟩🟩🟩⬜⬜ 76% |
| ✅ | Phase 4a - External capture probe | 9/9 | 🟩🟩🟩🟩🟩🟩🟩🟩🟩🟩 100% |
| 🔴 | Phase 4b - Transcription, pill and model discovery (in progress) | 17/27 (+1 in progress) (4 blocked) | 🟩🟩🟩🟩🟩🟩🟦🟥🟥⬜ 62% |
| 🔴 | Phase 5 - Input gestures and safe insertion | 10/18 (+2 in progress) (4 blocked) | 🟩🟩🟩🟩🟩🟩🟦🟦🟥🟥 55% |
| 🔵 | Phase 6 - Reply delivery and playback policy | 1/9 | 🟩⬜⬜⬜⬜⬜⬜⬜⬜⬜ 11% |
| ⚪ | Phase 7 - Hardening and release acceptance | 0/8 | ⬜⬜⬜⬜⬜⬜⬜⬜⬜⬜ 0% |

## ✅ Phase 1 - Metadata foundation - 4/4

- ✅ Conservative native chat discovery and typed identity capture.
- ✅ Current-user/session/peer/lifetime fencing and graceful shutdown.
- ✅ Read-only metadata contract with explicit unsupported capability reporting.
- ✅ Actual-DLL regression coverage and official isolated Exp verification.

## 🔵 Phase 2 - Native reader and external speech - 6/7

- ⬜ Full native/live-reply acceptance; real reply reopen and live Concise/Detailed acceptance are deferred to Phase 6.
- ✅ Shared speech-free reader model/navigation/preference extraction.
- ✅ External speech worker with pause/resume/seek/cancel lifecycle.
- ✅ Native VS Tool Window presentation with float-first VS-managed layout.
- ✅ Prepared paired Detailed/Concise fixture and paused version switching.
- ✅ Reader keyboard, focus, Follow, frame-lifecycle and cleanup regression coverage.
- ✅ Exp checks for floating/docking, keyboard navigation, theme/DPI and two-instance behavior.

## 🔵 Phase 3 - Settings - 16/21

- ⬜ Official isolated Exp installation and package-load verification for 0.5.7.
- ⬜ Manual audible Preview and selected voice/rate/volume acceptance.
- ⬜ Manual duck/suppress and prior-volume restoration acceptance.
- ⬜ Manual theme, DPI, High Contrast, focus and accessibility acceptance.
- ⬜ Final local commit review and Phase 3 commit.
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

## 🔴 Phase 4b - Transcription, pill and model discovery (in progress) - 17/27

- 🟥 Pill follows the chat in a real Visual Studio (blocked: needs approval and a live chat): scroll, move, resize, minimize/restore, covered by another window, DPI change and multiple monitors; hidden whenever misplaced.
- 🟥 Pill High Contrast and invalid-setting behaviour confirmed on screen (blocked: needs user approval to paint): opaque system colours; an invalid colour/opacity setting is reported and the default shown.
- 🟥 Pill error and clipboard-fallback notices stay visible (blocked: real-UI check needs user approval) at least 10 seconds in the real UI; cancellation acknowledgement about 3 seconds; none dropped by a later request.
- 🟥 Manual live-microphone capture acceptance in an experimental VS instance (blocked: explicit user approval required; level and WAV deleted).
- 🟦 Amplitude/waveform feedback shown by the toolbar Mic button and the pill, from that level. In progress: level, poller and controller (`Controller.Level`) done and probed; host process and mic-button wiring pending.
- ⬜ Pill window known limitation resolved or accepted: it is a global topmost window, so the host must hide it when the owner is covered or minimized (owner-based z-order not done).
- ⬜ Launcher that reads the saved pill settings and sends `style` to the pill host at start and when they change (the VSIX must not reference the pill or host). Not built.
- ⬜ Real read-only UI Automation measurer of the prompt textbox text row and controls row that fills `PillChatMeasurement` in the host. Not built.
- ⬜ Mic button amplitude fill driven from `CaptureSession.Level` (polled timer, stops and resets when not recording).
- ⬜ Transcription runner driven from the host with a user-provided engine and model path; missing/invalid path shows a pill failure notice, never a silent fallback.
- ✅ Source permission and required notices recorded for VoiceType code copied (`NOTICE.md`; owner confirmed VoiceType is their own repo, 2026-11-22).
- ✅ External transcription runner: bounded cancellable process, concurrent output drains, explicit success contract, no silent fallback (synthetic `--transcription-probe` 96; audited; unwired).
- ✅ Engine and model validation from a user-provided path; refuse missing or invalid models; no bundled binaries, models or downloads (no discovery/search by design).
- ✅ Capture exposes a smoothed live microphone level (`CaptureSession.Level`, `LevelMeter`; `--capture-probe` 250; no UI consumer yet).
- ✅ Pure `PillLevelPoller`: samples a level source every 50 ms only while the request is Listening, reports sampled vs changed so a steady level still advances the waveform, ends on state change or source fault (`--pill-probe` 151; unwired).
- ✅ Pure pill model: state machine, 10 s error/clipboard and 3 s cancel notice timing, anchored placement that hides when misplaced, explicit invalid-colour/opacity reporting, High Contrast flag (`--pill-probe` 132; audited; unwired, no UI).
- ✅ Pill window adapter (external WPF library `VsCopilotChatVoice.Pill`): click-through, no-activate, hides when there is nothing to show or no safe placement, waveform from the live level, High Contrast system colours (`--pill-window-probe` 108; window never shown; unwired).
- ✅ Pill window audit fixes: styles verified before the handle is cached, default/invalid placement hides, failures hide before rethrow, layout-only updates do not advance the waveform, text trimming bounded.
- ✅ Pill host process shell (`VsCopilotChatVoice.PillHost`, external WinExe, never in the VSIX): STA dispatcher, per-monitor-V2 DPI aware, 50 ms tick through `PillHostController`, strict stdin protocol (`PillHostProtocol`, `--pill-host-protocol-probe` 264), exit codes 0/2/3/4, hides on any failure or stdin EOF. Built and smoke-tested without painting (no anchor: quit/EOF exit 0, bad argument and ungated `--test-anchor` exit 4). Not wired to the chat.
- ✅ Pure `PillAnchorMapper`: textbox-only anchor, controls row, draft measurement, owner/work-area visible area and DPI to `PillPlacementInput`; a missing or clipped textbox hides the pill (`--pill-anchor-probe` 34). anchor rectangle = the chat prompt textbox bounds only (the pill is centred on the textbox, never on the whole chat panel; user request 2026-11-22), controls row, draft measurement, visible area and that monitor's DPI.
- ✅ Gated `--pill-window-visible-probe` run with user approval: `PASS: visible pill, 6 assertions; focus unchanged` (2026-11-22).
- ✅ Pill shown in the prompt-textbox text row, not the whole chat tool window: approved by the user in an Exp VS window with a fixed test anchor on 2026-11-22 (anchor = text row only, bottom-aligned above the controls row; user decision 2026-11-22). The real textbox anchor still comes from the measurer item below.
- ✅ Pill resized to 32 DIP tall with a 4 DIP gap so it fits above the controls row at real 150% scale (user-approved 2026-11-22; `PillWindow.PillHeightDip`, `PillPlacement.GapDip`; message fonts trimmed to 12/9.5 pt; `--pill-probe` 151, `--pill-anchor-probe` 34, `--pill-window-probe` 108).
- ✅ Translucent pill look and host `style <colour|default> <opacity|default>` command: default opacity 70% (user-chosen on screen 2026-11-22), colour/opacity changed live without restarting, High Contrast still overrides (`--pill-host-protocol-probe` 264).
- ✅ Pill colour and transparency settings in the scoped settings (global/solution/window, new "Listening pill" section: `#RRGGBB` text box and 0-80% transparency slider, default 30%; invalid values refused, stored values validated; `--settings-probe` 155; `PillHostProtocol.TryBuildStyleLine` turns them into the `style` line).
- ✅ Pill waveform bars driven from the same level in the host, advancing once per level sample (controller `--pill-host-probe` 66; host shell accepts `level <0..1>`; the real level feed from `CaptureSession.Level` is not wired).
- ✅ Transcription acceptance with the user's engine and model (VoiceType `whisper-cli.exe` + `ggml-base.en.bin`, used in place): `--transcription-live-probe` 9 assertions - success, cancel mid-transcription, timeout, missing and invalid model, no leftover process (synthesized audio, 2026-11-22). Live-microphone acceptance stays under the Phase 4b manual gate.

## 🔴 Phase 5 - Input gestures and safe insertion - 10/18

- 🟥 Hold-to-talk, toggle and Right-Ctrl gestures verified live in a chat input, including Esc/cancel and contention with another instance. Blocked: requires wired external lifecycle and fresh approval for live microphone/chat validation.
- 🟥 Production no-overwrite/exact-origin insertion and policy-gated send verified against the originating real chat draft. Blocked: requires an authorized guarded adapter and explicit live insertion/send validation approval; fake-policy proof is not sufficient.
- 🟥 Production unreachable-chat recovery: guarded clipboard adapter and reachable Copy action on the originating instance UI. Blocked: offline Parts 4-5 are authorized, but production wiring and real clipboard/UI validation require separate approval.
- 🟥 Manual live acceptance: dictate into a real chat, edit-while-transcribing, switch chats mid-request, cancel, and failure recovery. Blocked: requires wired production adapters/lifecycle and explicit live microphone/insertion/send approval.
- 🟦 External capture driver and gesture coordinator final review and approved local commit (foundation Parts 1-2; currently uncommitted). Review done 2026-11-23: the user delegated the review and local-commit approval (no push) to the orchestrator; all foundation probes pass in an isolated build and no defects were found. Local commit pending: the Phase 5 agent commits when it reaches a clean point.
- 🟦 Guarded policy/mapper/session final audit closure and approved local commit (approved F1/F2 fixes; independent closure finds no scoped defects; all20 routes pass, including recovery324/self1868/integration320; no production backend). Orchestrator review done 2026-11-23 under the user's delegation (local commit only, no push); local commit pending.
- ⬜ Production microphone capture and transcription wired into the gesture lifecycle (depends on Phase 4b). Offline wiring authorised by the user 2026-11-22 (external host/lifecycle, no live microphone); live use still needs approval. Phase 4b is committed and shared files are released.
- ⬜ Authoritative native contract (or approved fallback) to read, insert into and send the originating chat draft. Native atomic insertion is unsupported; the user chose UI Automation text insertion with a revision guard as the fallback (2026-11-22). Offline design/build is authorised; live insertion still needs approval.
- ✅ Pure hold/toggle/Right-Ctrl gesture state model and cancellation rules.
- ✅ Current-user recording ownership primitive and contention/abandonment checks.
- ✅ Synthetic external capture-driver and gesture-coordinator foundation checks (`--input-capture-probe` 212, `--input-foundation-probe` 203; no microphone, production backend gated).
- ✅ Pure guarded policy, bridge mapper and per-chat recovery-session probes (`--input-commit-probe` 198, `--input-target-probe` 55, `--input-recovery-probe` 324; test-exe only).
- ✅ Recovery-session hardening verified with fakes: lazy dispatcher binding, bounded worker joins, exact 4,096-id cap/replay boundary, Copy/dismissal at capacity, explicit refusal notices, post-adapter shutdown fencing and B's exact text/view surviving Copy A (`--input-recovery-probe` 324).
- ✅ Offline external-helper contract Part 3: immutable instance/chat/epoch-to-HWND/prompt binding, revision guards, correlated append-only acknowledgements and no retry (`--input-helper-probe` 66; independent build/six routes 1,058 assertions, no scoped findings; all six types absent from Reader/VSIX; no live helper invocation).
- ✅ Offline guarded clipboard adapter Part 4 (`--input-clipboard-probe` 43; independent isolated build/seven routes 1,101 assertions, no scoped findings; four types test-only; fake revision-guarded backend/STA adapter, no real clipboard use).
- ✅ Offline originating-instance Copy surface and native unsupported contract Part 5 (`--input-surface-probe` 33; approved F1 exclusion condition verified; final independent build/23-route serial sweep 7,019 assertions, no scoped findings; all 13 continuation types test-only and excluded from Reader/VSIX/package; no real UI host or live validation).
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

## ⚪ Phase 7 - Hardening and release acceptance - 0/8

- ⬜ Full cross-phase regression sweep after all production behavior is wired (every probe route, with isolated preference paths).
- ⬜ Packaging check: the VSIX contains no Capture, NAudio, runner, pill window, model or engine binary, and the package size is reviewed.
- ⬜ Failure and cleanup review: killed worker, killed pill, engine crash, microphone unplugged and Visual Studio exit leave no stray process, recording or temp file.
- ⬜ Official Exp installation/runtime validation for the final candidate.
- ⬜ Accessibility, theme, DPI, focus, cancellation and multi-instance acceptance.
- ⬜ Error/logging review with no silent fallback or success-shaped failure.
- ⬜ Final documentation, manual review, local commit and release artifact review.
- ⬜ Main-instance installation and push only after explicit user approval.
