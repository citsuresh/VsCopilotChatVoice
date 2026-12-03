# Roadmap

Edited deliberately when priorities change; not automatically overwritten each session.
All capabilities below are planned unless checked. Implement and verify in Exp before any
explicitly approved normal-instance installation.

## Current priority (2026-12-02)

- User parked intermittent transcription duplication and will report another occurrence; no further recording or queue tracing now.
- Prioritize missed first-reply automatic read-aloud. Local 0.5.103 adds guarded initial-turn admission from an idle logical-item
	baseline; 324 focused offline assertions, direct-bin builds and the 20-payload package guard pass. Exp installation and
  all 20 installed hashes are verified; the user closes Exp before functional acceptance. An independent graceful main-instance
  upgrade/reopen is now explicitly approved. Verify its private result after restart; logical-row eligibility, first-reply
  delivery and no-old-reply-replay listening acceptance remain pending, not prerequisites silently marked passed.
  Other missed-read-aloud causes, repeated-text/cross-path replay and the broader acceptance gates remain open.
- Main0.5.103 upgrade is verified. The requested Settings version display is now implemented locally in0.5.104 with a fixed
  accessible header using loaded assembly metadata. Builds, 1,304 isolated Settings assertions and the20-payload guard pass;
  next is native Exp visual validation before any separately approved main upgrade. It is not in installed0.5.103.
- Another-machine diagnosis is read-only first; inspect its own installed version and stage evidence rather than assuming this cause.

## Current user-approved follow-ups (2026-11-28; implementation versus acceptance)

1. Implement the verified-insertion pill dismissal fix and saved Mic recording-mode setting in parallel:
   Click-to-toggle by default, with Hold-to-talk selectable and manual Send preserved.
	  Source42 implemented both; it is now closed/replaced by44. Private mode default/save/reopen checks passed;
   real Mic operation was intermittent. Start/stop reliability and insertion latency remain deferred.
2. Investigate/prove a reliable automatic completed-reply source in parallel; do not promote UIA polling or supplied
   completed flags into native completion proof. Test streaming, approval/cancel, duplicate and
   repeated-identical replies, chat/instance isolation, reconnection and Speaker On/Off behavior.
3. TTS UI no longer waits for capture proof: source43 implements a vector TTS icon, visible latched
	  On/Off and native accessibility persistence; source44 retains it. Live44 mouse/native/keyboard
   persistence and measurable state rendering pass; full manual acceptance remains pending.
   Off stops speech and suppresses automatic reading/opening; this does not establish a reply feed.
4. Source44 implements the requested **Recording key** label and shared mouse/keyboard recording
   mode: Toggle click/tap start/stop, Hold press/release; active mode/ownership remain fixed.
   No-deploy build, ten focused routes/2,939 assertions and clean739,186-byte package guard pass.
	 Approved44 Exp replacement/configuration, four installed hashes and responsive startup pass.
	  Live44 mouse/native/keyboard TTS persistence, solution Hold/Toggle reopening, Recording key
   label/help/Left Ctrl, temporary Window override/Reset and empty-chat recreation pass and are
   recorded in README. On/Off rendering differs with exact Off restoration. Glyph recognition,
   audible output, Narrator/TextPattern freshness, other DPI/contrast and recording-key/Mic gestures
   remain manual; no relaunch is needed. Reliability/latency investigations stay deferred.
   Intermittent notification-guard refusals are not a verified presentation.
5. Manual Test1 exposes pending toolbar visual polish: shared three-icon border is barely visible in
   Dark theme; user accepts the current gray On highlight but requests theme-derived interaction states.
   Plan stronger neutral theme-bound group contrast and normal/hover/pressed/selected combinations,
   keyboard focus/disabled states and a non-colour On cue for Mic/TTS/Settings. Keep24-DIP alignment
   and recording/busy/error distinctions; no gesture or external-audio changes. Face/profile+waves is
   discussed, not selected. These changes are not implemented or installed; contrast acceptance stays open.
6. Manual Test2 confirms focus/Space toggling but finds the voice buttons late in tab order. The local
   correction uses Mic/TTS/Settings local indices in a Local group, one-way bound to the adjacent
   native entry's outer slot; native indices and gestures remain untouched. No-deploy builds and147
   real-WPF toolbar assertions pass, including disabled skips, binding/group boundaries and recreation.
   Not installed or live-accepted: the user says no new Exp installation yet. Test3 Settings keyboard
	  Enter passes; Test4 manual Mic Toggle produces an insertion summary but no insertion. Keep the theme polish separate.
7. Newly reported Test4 failure: diagnose guarded insertion and make recovery reliably discoverable
   without discarding its transcript or silently weakening origin/draft/clipboard guards. Local step done,
   uninstalled: RecoveryForm is TopMost (shown without activation, it could open behind VS); the
   no-insertion cause is narrowed: the44 metadata bridge reported zero chat targets all session (Ok,
   targets=0), so insertion stopped at origin resolution before any write. Why no supported
   HarnessSessionViewModel chat bound is unproved; new content-free diagnostics name the visible
   view-model types on the retest. The user
   reports a background recovery popup; read-only lookups expose no current window, so z-order is not
   established as the cause. No recording retry/restart/deployment yet. Verify the local repair, obtain
   fresh approval for one combined Exp deployment, and repeat Test4; independent non-recording tests
   may continue. Do not resume the separate deferred latency/reliability investigations by assumption.
8. Manual Test13 fails Settings/toolbar synchronization: after toolbar Off, the reopened solution
   checkbox remains On. Local same-solution Settings reload repair passes878 actual-DLL settings
   assertions and no-deploy builds, preserving selected scope/inheritance, pending sliders, failed
   edits/error and passive no-replay behavior. Not installed or live-accepted; include in the combined
   repair and repeat Test13 after fresh deployment approval. Original checkbox restoration is unconfirmed.
9. Test16 of16 keyboard Preview/Stop passes, finishing the independent controls round. Additional
   requested verification confirms Settings Reset first and the Voice row's Preview/Stop preceding
   Voice in Tab order. Actual-DLL probes reproduce7 mismatches with all20 controls enabled,1 with
   default-disabled skips, without saves/audio/focus transfer. Settings tab repair is now implemented
   locally (Grid child order; new actual-DLL test, settings probe 986 assertions, no-deploy build) but
   not installed or live-accepted: align top-down sections and Voice/Preview/Stop left-to-right, Reset last,
   Shift+Tab reversed and disabled controls skipped. Include its later acceptance separately from the
   already-local in-chat toolbar tab fix; no new deployment approval is implied.

### Approved: insertion while busy and opt-in auto-send (2026-11-28)

- STATUS: phases 1-4 implemented locally (see PROJECT_STATE); remaining: install 0.5.47 in Exp and a harmless live check
  (dictate into an empty idle chat with the setting On: expect one send; with Copilot working: inserted only; with a typed
  draft: inserted only; setting Off: never sent). Live name/Invoke behaviour of the Send button is unverified.

- Phase 1 done locally (uninstalled): draft insertion while the chat is responding, never Send/Steer; one opt-in flag across the
  coordinator, UIA helper/provider, commit policy and external-draft contract. Phases 2-5 pending: scoped setting "Send after
  inserting when the chat is idle" (Global/Solution/Window, default Off, Reset/inheritance, warning tooltip); Exp sends the
  effective value in the capture start frame; real UIA SendButton InvokePattern step with boundary guard; send only into a
  composer that was empty, only when idle, only if the draft equals the inserted text, never Steer; pill shows Sent/Inserted.
  Needs its own tests, a new Exp build and a harmless live check. A speech-recognition slip could be sent unreviewed
  (Agent mode can run commands), hence opt-in and default Off.

### Proposed runtime Reader zoom (2026-11-28; not implemented)

- User suggests Ctrl+mouse wheel to adjust reply text size at runtime and reflect it in Settings.
  Reuse the existing Font size field/scopes and10..28 bounds, one step per notch; update reply/value
  immediately and coalesce narrow persistence like the current slider. Synchronize the corresponding
  scope without overwriting another selected scope or pending edits; surface failed-save rollback.
- Require native Reader keyboard focus before Ctrl, preserving recording-key ownership elsewhere.
  Keep ordinary scrolling, playback/position/Follow and paused version choices unchanged. Add
  "Focus Reader, then Ctrl + mouse wheel" below Font size only when implemented; no extra zoom option.
- This is a recorded proposal, not production implementation or deployment approval. Verify focus,
  both directions/bounds, settings/reopen/scope synchronization, save failures and playback preservation
  with isolated preferences, then include in later separately approved Exp acceptance if implemented.

### Proposed optional volume boost (2026-11-28; future scope, not implemented)

- User asks for output above100%. The worker applies System.Speech Volume directly; its capability
  contract remains0..100. Windows/app mixer levels are separate. Do not raise the existing cap or
  promise boost through ordinary settings; no system audio settings are changed by this proposal.
- True additional gain needs an external audio processing/output path with peak limiting and
  comfortable-level safeguards, preserving speech word timing, pause/resume/Stop, audio-policy
  restoration and exact worker/resource cleanup. Any separate boost defaults Off and reports
  unsupported/failure states explicitly. Design/range review and isolated/live audio acceptance are
  required before implementation; this is not automatically added to the current repair batch.

### Proposed faster live transcript with a persistent Whisper server (2026-11-29; deferred by the user, not implemented)

- Today each live-transcript pass starts a new whisper-cli process and reloads the model. After greedy decoding and a clip-length audio
  context, measured passes are about 1.0-1.4 s (was 1.9-3.1 s), so the first text appears about 2.5-3 s after speech starts: roughly 1.1 s
  of minimum audio plus about 1 s of process start and model load per pass. Two passes in one 2-minute run took about 8 s each (cause not
  established) and passes grew to 2.0-2.4 s late in the run.
- Option B (chosen over `whisper-stream.exe`, which is microphone-only, captures its own audio and prints redrawn console lines): keep a
  `whisper-server.exe` (found next to the chosen whisper-cli.exe) loaded on localhost during a recording and send our own recorded window to
  it for each preview pass. Same audio and recording sources as the final pass; the final pass keeps using whisper-cli with the configured
  arguments. Estimated 0.4-0.7 s per pass (first text about 1.6-1.8 s); not measured.
- Costs to weigh before building: a background process to start, wait for and stop (contained so a controller crash cannot orphan it);
  the model resident in memory (about 150-300 MB for base); a loopback-only port with no authentication; server options fixed at launch;
  dependence on the server's request/response format per whisper.cpp version; weaker cancellation (a stopped request does not stop work
  already begun); a fallback to the current per-pass process when the server is missing or fails; more code and tests.
- Cheaper steps that need no server: lower the minimum first-pass audio from 1.1 s to 1.0 s and cap the live window at about 6 s (also
  addresses the late-recording slowdown). Re-measure with the timestamped controller log before choosing B.

Validate the combined implementation once, with one approved final Exp session. Avoid intermediate
Exp installations/tests unless essential to establish a native contract or unblock a real failure.
Missing authoritative capture remains a visible blocker, not a reason to weaken completion proof.

## Completed foundation

- [x] Independent three-project solution, reader bundling, executable regression harness and ignore rules.
- [x] Preserve reader navigation/highlighting and remembered Concise/Detailed selection.
- [x] Build/package verification and actual VS Experimental package initialization.
- [x] Bounded PoC 1 guarded external insertion/read-back and completed-reply observation, with parked cases.
- [x] Bounded PoC 2 native floating reader/external speech, accepted with documented UI caveats.
- [x] Bounded PoC 3 fake-capture Ctrl lifecycle and user-local ownership, accepted with release-side adaptation.

## Near term (priority order)

All three bounded proofs are complete and pushed through `64451c8` (0.3.2). Verified Phase 1
metadata foundation (0.4.0) is committed/pushed as `9fca48c`; current continuation is Phase 2
reader-migration preparation, not microphone or reply delivery. PoC 1's
external guarded UIA fallback/observer is accepted with parked edge cases; native
atomic insertion and a production reply feed remain unsupported. PoC 2 is accepted with caveats.
PoC 3's detector, user-local mutex and log-only native observer pass 209 checks and are installed
in Exp; normal Ctrl+V/A/C and Left Ctrl hold/repeat/focus/mouse cancellation passed live. Native
shortcut key-down suppression exposed a Toggle guard gap; 0.3.2 adds release-side and held-input
guards, proven against the old/new actual DLLs. Patched Toggle/shortcut/Escape-release passed
live; two Exp instances passed focus-cancelled ownership handoff and later reacquisition.
Physical Right Ctrl is unavailable on the test keyboard; early native shortcut/Escape down
is not established.
The authorized bounded proof is complete. Keep Ctrl gated pending actual capture integration
and broader native checks; defer/drop it if decisive edges are suppressed, without blocking
mouse delivery or reader playback. No next production phase is authorized by this result.
The approved Phase 1 breakdown in IMPLEMENTATION_PLAN section 6 covers typed identities,
originating-target lifetime, metadata-only IPC and native acceptance. Foundation code and all seven
regression routes pass, including 136 full / 131 pure contract assertions. The approved ambiguity
listener-recovery fix and capacity/acknowledgement negative tests passed independent audit closure.
Exp installation, distinct native instance lifetimes, pinned reconnection and background metadata
without foreground change passed. The first populated SDK chat passes identity, exact status,
retirement/reopen epoch changes, old-epoch refusal and next-client recovery. Blank/history views
without a supported live binding remain unavailable. Two distinct live SDK chats now pass own-target
status, old-conversation refusal and bidirectional cross-instance isolation; graceful task-instance
shutdown and endpoint disappearance are verified. Phase 1 metadata-only verification is complete.
The user approved its push and starting the next phase. Phase 2's source-grounded breakdown in
IMPLEMENTATION_PLAN section 6 is confirmed before runtime changes: shared reader
types, external playback/lifetime, native view/frame behavior and regression/Exp acceptance.
Do not skip directly to microphone capture, Settings or reply delivery.

User decision 2026-11-21: use guarded UIA typing with read-back (`Insert-ChatDraftUia.ps1`) as the
insertion fallback; positive live Exp proof is done (paste and `-Append -PlaceCaret` on fresh Exp).
Read-only completed-reply observation (`Read-ChatRepliesUia.ps1`) is live-proved on finished replies,
streaming (Send offscreen, Cancel visible), an approval item and multi-body tool turns.
Reply identity for Phase 6 is drafted as a design note in IMPLEMENTATION_PLAN.md section 6 (content-hash identity,
completion rule, duplicate handling, limits); it is design input only, not implemented in the extension.
Added `Wait-ChatReplyUia.ps1` (new-reply wait with duplicate guard); live-run on a short Exp reply
(`Completed`, 24 s) and three long Exp replies (`Completed`; waits started before the send delivered the right
final reply). One transient `Complete` observation of a short partial body was seen mid-stream; `-SettlePolls`
(default 2) was added to harden it. An approval pause mid-wait is not yet observed.
Parked (2026-11-21, user decision; revisit only on request): reply observer cases not yet observed - cancelled
reply, Deny outcome, second chat, very long transcript.

- [x] Confirm the decomposition in [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md) (2026-11-21).
- [x] Phase 1: metadata-only instance/conversation contracts, local bridge/lifetime and capability probes; live SDK bindings verified, blank/history-only surfaces remain unavailable.
- [ ] Phase 2: native floating/dockable reader presentation with external speech, preserving
  prototype regression behavior. VS manages layout; audio work stays outside the IDE.
	Detailed implementation breakdown approved 2026-11-21; part 1 shared-reader extraction verified:
  model 379 plus seven preserved routes, independent audit closure and Exp 0.4.1 package/load proof.
	Extraction checkpoint `da8fd78` is pushed. External transport 0.4.2 builds and passes all eight
	routes (speech 104); both approved queued-cancel/legacy-timeout fixes pass independent closure.
	Local transport checkpoint `bdb1328`/continuation approved, not push. Parent independently
  verified fixed-snapshot 0.4.2 transport/loading, actual installed-worker pause/resume and old
	preview completion/cleanup in Exp (native Cancel UI remains unproved). That checkpoint installed 0.4.2.
  The bounded 0.4.3 single-reply owner and typed real-worker adapter were implemented unwired;
	actual-DLL playback 220 and all eight preserved routes pass (speech110), with VS MSBuild/DeployExtension=false
  and only the existing toolbar warning. Independent review reproduced a completion/state race;
	the approved explicit terminal-outcome correction and independent actual-host/controller closure pass.
	Parent frozen 0.4.3 loading/transport proof now passes: official install/refresh, matching binaries,
  installed owner220/Reader1,868, raw worker pause/resume/shutdown, pinned metadata, zero package errors
	and graceful task-only cleanup. Subsequent frozen 0.4.5 install/hash and installed native301/playback220/
  Reader1,868 checks passed, as did bounded floating X/worker cleanup/reopen without autoplay. Task Exp
  and workers exited gracefully; protected main stayed intact. Installed Exp is 0.4.5, not full Phase 2 acceptance.
	Source 0.4.8 implements the gated paired-fixture native view/preferences/frame increment with 560
  synthetic actual-DLL presentation/gate/resource/keyboard/lifetime checks. Old ungated/standalone
	behavior is preserved; source 0.4.8 is uninstalled (0.4.6/0.4.7 were never installed). The approved notification-reentrancy correction
  first reproduced synchronous highlighted-Run close reviving playback against the original 0.4.4 DLL;
  prompt/version/operation and tightly coupled view continuation fences now pass synthetic close/Stop/
	Dispose/version/seek cases while preserving playback220/speech110; independent 0.4.5 closure passed.
  Native status/warning Names were verified generic, and actual WPF peer Select checked a version without
  applying/saving it. 0.4.6 binds displayed accessible text and supports non-click Checked plus once-only
	native Click/fallback saving. Independent 0.4.6 closure reproduced genuine peer selection dropped by
  refresh-wide suppression during highlighted-Run Follow (checked=True/modelConcise=False/Speaking/cancels=0).
  0.4.7 uses model-match synchronization filtering, native-toggle-only Click deduplication and early retirement
  of shutdown intent. Actual peer/Click nested choices, newest preferences, lifetime and late/model-sync
	negatives pass synthetically; the 0.4.7 Follow case closed independently. A newer peer during native Checked
  still lost to older Click, in both directions. 0.4.8 replaces equality/toggle-wide inference with explicit
  per-event origins and captured request revisions, preserving matching-mode/round-trip saves and rejecting
  superseded Click/same-version continuations. Owned Play/radio Esc refusal was reproduced and corrected;
  native560 covers nested peers/native Clicks, setter callbacks, same-version save failures, disposal and all
  scoped-control Esc/negative paths. Owner/transport/standalone are unchanged. Next: independent narrow closure,
	blocked first on repeatable final native verification: isolated560 passed, but both final serial runs failed
  saved-choice/radio assertions (one visible File.Replace save error; last failure cause unconfirmed). Stop
  source0.4.8 before installation; do not claim all-ten/source/native acceptance or add speculative retries.
  live read-only Name proof and
  full native Exp acceptance, including actual frame subscription/close retention and layout/focus/
  theme/DPI/Follow/two-instance cleanup. No full Phase 2 native acceptance is claimed.
	Native version selection is parked: toolkit refusal occurred before action (missing selection container),
  and a separate physical radio click was blocked by foreground interference; neither proves a native mutation.
  PoC 2 (0.3.0 preview) proved floating window, external worker speech, progress/cancel and highlight in Exp.
  The 2026-11-21 manual Exp check confirmed docking/pinning, keyboard navigation, live theme change, DPI and
  two-instance independence; arrow keys intentionally navigate sentences/paragraphs. Automatic reopen after a
  hidden or unpinned reader receives a new live reply, and Concise/Detailed acceptance against real replies,
  are deferred to Phase 6 because they require the reply-delivery path.
- [ ] Phase 3: global/solution/window settings, inheritance, supported speech controls and
  accessible theme/font/color overrides, including distinct voices for same-solution instances.
  The 0.5.7 Settings increment now wires the Settings button, scoped speech/audio/appearance persistence,
  external Preview, worker-aware audio restoration and native reader runtime settings. Automated actual-DLL
	settings271/toolbar62/native626 pass in the latest recorded checks. Implementation is committed as
  8915abb; recorded Exp installation does not establish remaining manual acceptance.
  The 0.5.7 increment completes the automated Settings surface: scoped speech, Concise/Detailed, audio
  policy and appearance values; external Preview/Stop; worker-aware session exclusion/restoration; and native
  reader runtime application. Actual-DLL settings271, toolbar62, native560, playback220, integration320 and
  the remaining documented routes pass after the final compatibility and audit fixes. Mic and Speaker remain
	disabled. Remaining recorded Phase3 gates are package-load verification, audible Preview, live duck/suppress
  restoration and theme/DPI/High Contrast/accessibility acceptance. The local commit is complete, not proof
	those gates passed. The user authorized independent Phase4a while Phase3 final gates continue in parallel.
  Real-chat reopen and live-reply Concise/Detailed acceptance remain Phase6.
- [ ] Phase 4: external VoiceType-derived capture/transcription/pill, model discovery and
  atomic recording ownership. Engine/models are external; no model downloads.
  Phase4a capture library and external synthetic/hardware probes are implemented, unbundled and unwired.
  Synthetic 218 (after approved audit fixes R1/F1)/all fourteen preserved routes pass; the approved hardware probe returned1.65seconds/
  52,800bytes and deleted its WAV; the post-R1/F1 re-probe returned 1.60 seconds/51,200 bytes (RMS 0.0246, peak 0.268). Audit findings R1/R2 and re-audit findings F1-F5 fixed. Full Phase4 remains unchecked:
  transcription/model discovery/pill and production ownership integration are not implemented.
- [ ] Phase 5: mouse/optional Ctrl modes, cancellation and safe originating-chat insert/send.
  Newly authorized offline continuation Parts3/4/5 resume one at a time: helper contract66 and clipboard contract43
  are independently audited; fake originating-instance surface33 and its approved F1 exclusion test pass eight input
  routes (1,134 assertions). Final sweep/audit active. No production UI/helper/clipboard/lifecycle or live approval;
  native atomic insertion unsupported, local commit approval handled separately by the supervisor.
  Offline closure: independent no-deploy build/23-route serial sweep pass7,019 assertions; approved F1 closed, no scoped
  findings, all13 continuation types excluded from Reader/VSIX/package. Production/native/UI/lifecycle/live work stays open.
- [ ] Phase 6: verified reply delivery, remembered Speaker, queue policies and captured history.
  Independent0.5.3 speech-free immutable in-memory captured-history catalog passes651 and bounded
  independent review, with legacy parity preserved. It enables no feed/Speaker/UI/audio, fabricates no Concise and
  does not bypass parked native/storage/source-permission/transport gates.
  Companion policy is already authored/installed/committed in the separate skills repository;
  production protocol coordination remains separate and must not invent an automatic hook.
- [ ] Phase 7: optional precise chat-scroll experiment and final hardening. Drop scrolling if
  unreliable; it must not block playback. Complete the toolbar lifecycle/theme/DPI/accessibility
  matrix left pending after the user-approved 0.2.3 appearance.

## Release gates / later

- [ ] Combined cross-phase review after all implementation phases (requested 2026-11-21), covering
  integration, lifecycle/ownership, compatibility, errors and regression/runtime evidence; retain per-phase checks.
- [ ] Verify a mechanism before offering automatic Copilot-response capture; explicit prepared
  delivery remains distinct from automatic capture.
- [ ] Exercise multiple VS instances, chat recreation, bridge failures, reader lifetime and backend absence.
- [ ] Complete Exp behavior/regression checks, installation/update/uninstall documentation and packaging.
- [ ] Install/test in normal VS only after Exp passes and the user explicitly approves.

## Backlog (proposed, not approved or implemented)

- [ ] Optional computer-audio (system loopback) input as a second capture source beside the microphone, for
  dictating from a call, video or tutorial. Proposed 2026-11-22. Constraints to settle first: off by default and
  a separate explicit opt-in; never capture the reader's own voice (self-feedback with read-aloud, and the
  ducking policy); visible recording indicator; no storage beyond the existing WAV cleanup; user is responsible
  for consent and copyright of captured audio; selectable output device; offline fake-source tests before any live
  use. The capture layer already sits behind IAudioSource, so this is a new source plus a settings choice. Start
  only after Phase 5 live acceptance; needs its own approval and live-audio approval.
  VoiceType check (2026-11-22): its capture is microphone-only (`WaveInEvent` with a device index, no loopback),
  so there is nothing to reuse. A loopback source would use NAudio `WasapiLoopbackCapture` on the render device's
  mix format (typically 48 kHz float stereo) and must convert to the 16 kHz mono 16-bit PCM the engine expects.