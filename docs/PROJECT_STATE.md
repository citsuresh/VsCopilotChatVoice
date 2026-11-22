# Project state

Updated: 2026-11-23; HEAD526daf1 includes supervisor-merged pill isolation/insertion/recovery work. Phase6 slice B is uncommitted/unstaged; pre-existing graph/instruction/speech artifacts are preserved. Earlier readiness entries below are historical where superseded by slice B.
This file is overwritten at the end of each working session.

## Current readiness (authoritative; earlier sections are historical)

- Phase6 slice B default-off external Reader composition implemented offline: SpeakerPreferences uses
  pinned injected directory root and existing atomic scoped settings without legacy import; delivery
  forwards same-origin completed events into the existing catalog/policy; driver dispatches correlated
  Start/Pause/Resume/Stop and capture signals through an acknowledged reader port with Tick deadlines.
  No native feed exists in the current bridge, and actual speech entry binding/CLI/UI activation remains
  pending. Factories accept exact injected opt-in1 only, never choose a real preference path. Speaker
  toolbar remains disabled; all Phase6 live items stay partial. New probes77/34/107 and earlier models
  533/177/89 plus settings432/history651 pass2,100 assertions. Fresh isolated no-deploy Rebuild passes,
	zero new warnings (known toolbar VSTHRD010:55); final47-route serial sweep passes13,186 assertions.
  VSIX forbidden payload/reference checks pass; manifest unchanged. UIA count1,910 includes environment-
  dependent binary isolation checks; protected UIA source unchanged. Default-bin Reader packaging caveat
  retained; actual native feed/reader binding and live acceptance remain pending.
  Changed Shared adapter/runtime files, extracted unchanged thread guard, settings no-import overload,
  Reader/InputController/test source links, probe dispatch/isolation/constructor reflection, serial runner
  and docs/dashboard. Protected capture/pill/insertion/Recovery*/AudioPolicy files and manifest untouched.
  No live speech/mic/chat/clipboard/UI, Exp/VS launch, installation, staging, commit or push. Graph lookup
  failed symbol-not-found for slice A; direct source fallback used, graph artifacts left unchanged.

- Phase5 slice8 external recovery clipboard backend/native Win32 port and gated action composition
  implemented offline; pure contracts reused unchanged. User chose persistent Copy, restoration only
  smoke tests (failed writes rollback while still owned). Supported non-text bytes retained,20attempt/
  200-ms pre-write retry budget, owner/sequence/read-back fences and explicit refusal/uncertainty. Native
  unsupported handles/HTML/RTF/oversize refuse; no universal snapshot claim or hard OS-call deadline.
	New route53 plus unchanged recovery324/clipboard43/surface33 pass453. Independent lossy-surrogate
  audit finding fixed by strict pre-open UTF16 refusal; actual-source closure verified. Final fresh
  isolated build has zero new warnings (known toolbar only); ungated smoke exit2 verified, no clipboard.
  Composition needs supplied original-instance registry/surface; fake Copy/dismiss tested, actual UI/
  transcript callback not registered because status IPC lacks content/identity and shared capture/pill
  server files are protected. Real gated smoke exists but not run; supervisor Exp-only live acceptance
	pending, recovery checklist remains not-done. Final full serial sweep passes41 routes/10,263 assertions;
  VSIX0.5.16 payload/reference exclusions pass, protected sources and pure contracts remain unchanged.
  Changes: controller RecoveryClipboard/NativeRecoveryClipboard/RecoveryActionController, Program smoke
  entrypoint/source links, new RecoveryClipboardRegressionTests, Main/test links, sweep route and docs.
  No real clipboard/mic/chat/UI actions, installs, send, DPI, stage/commit/push or VSIX0.5.16 bump.
  Phase6 work preserved without changes; graph lookup returned symbol-not-found and source fallback used.

- Phase6 slice A pure queue/playback/Speaker models implemented in Tests only; no VSIX/Reader behavior
  or manifest change (0.5.16). Existing catalog/history bounds and identity/dedup reused; latest selection
  reports skips, immediate switching awaits Stop ack, read-all preserves order. Command/reply-generation
  fences, fake-clock deadlines, pause/resume/stop and existing capture/read-aloud-stop signals are model-only.
  Speaker model uses required injected preference path/port, existing precedence/patches and temporary
  Window state; no concrete persistence or real preferences. Fake queue533/automatic177/Speaker89 pass799.
  Independent completion/ack race fixed and actual source/test closure verified. Fresh isolated no-deploy
  solution Rebuild passes with zero new warnings; known toolbar VSTHRD010:55 unchanged. Final coverage is
  40 serial routes via Invoke-OfflineRegressionSweep.ps1; per-route counts/commands in README. Live reply
  delivery, Speaker/reader/capture integration, reopen and real version correlation remain pending.
  Changed: Shared ReplyPlaybackPolicy/SpeakerStateModel, new ReplyPolicyRegressionTests and Main/csproj
  links, README/CODE_SUMMARY/KEY_FLOWS/DESIGN_DECISIONS/Phase6 checklist rows/state/dashboard, reusable
  serial runner and SCRIPTS index. No live speech/audio/mic, real chat reading, Exp launch/install or
  stage/commit/push. Protected audio/capture/pill/controller sources, graphs/instructions/artifacts untouched.
  Next: separately authorized production feed/adapter integration, not a new manual live test from slice A.

- Slice6/item116 approved fallback design drafted, not implemented. Existing pure external helper,
  commit and per-origin recovery contracts reused unchanged; no new types/routes/runtime/dependencies
  or version bump. Ranked ValuePattern, TextPattern/clipboard and keys; immutable Start origin/baseline,
  revision/focus guards, full read-back, uncertainty/no retry, default-off conditional send and recovery
  documented. Raw UIA cannot provide atomic no-overwrite/exact-origin mutation; legacy UIA remains
  unsupported by the guarded backend. Pill HWND/status session do not establish draft identity.
  Closed-window Copy UI and recovery surviving owner exit remain unproved, not silently promised.
  Changed: README, IMPLEMENTATION_PLAN, DESIGN_DECISIONS, checklist116, PROJECT_STATE and dashboard;
  SCRIPTS index date reviewed for the approved regeneration. CODE_SUMMARY/KEY_FLOWS unchanged because
  no structure or implemented flow changed. Docs-only: no build/tests rerun; prior slice5 assertions
  remain historical. No live UIA/window/chat, clipboard, microphone, insertion/send, launch/install,
  DPI, staging/commit/push. Protected files untouched; graph lookup returned symbol-not-found and source
  fallback was used. Next: separately authorized external adapter/capability work and fake boundary tests;
  no new manual live test. Detailed acceptance plan is in IMPLEMENTATION_PLAN's slice6 section.

- Slice5 optional capture pill wiring offline-verified. Explicit --pill-host controller
  option + negotiated Start-only positive HWND; shared external bridge/protocol, bounded/flushed writer,
  same-owner handle checks and optional-host failure isolation. Capture-mode host skips all draft/text
  patterns and stays wholly above the textbox; Listening/live levels -> Transcribing -> timed non-inserting
  completion/failure/cancel notices, with owner exit/engine/WAV cleanup. Default/offline modes unchanged.
	--input-pill-probe passes275, including actual-DLL HWND metadata/worker-thread refusal and fake host/
  PCM/engine processes. Stdin buffering fixed by flushing each bounded frame. Dispatcher fix removes the
  conditional coordinator VerifyAccess/new pragma; getter explicitly validates its owning dispatcher.
  Independent read-only regression review found no scoped issues. Fresh isolated no-deploy Rebuild has
  zero changed-file warnings; only known HEAD toolbar VSTHRD010:55 remains. One final serial sweep passes
  all37 applicable offline routes /9,411 assertions; per-route counts in README. New pill route275,
  offline-wiring221, pill-model155; all other prior21 measured counts unchanged. VSIX0.5.16 is484,078 bytes:
  forbidden payloads/references zero, known external source types absent from packaged DLL/Reader, extension
  DLL equals fresh rebuild and manifests BOM-free. Existing default-bin Reader differs from isolated Reader;
  bundled equivalence not claimed. Build blocker closed; live lifecycle/visual acceptance remains pending.
  Candidate0.5.16 uninstalled. No microphone, real pill painting, Exp launch/install, real draft/clipboard/
  send, DPI, stage/commit/push. Protected audio hashes match. Changed: Shared input protocol/client and
  pure pill model/protocol/geometry, controller options/server/entrypoint/new CapturePill/source links,
  PillHost geometry-only mode, VSIX HWND snapshot/manifest, fake host/backend/frontend tests and docs.
	New offline wiring checklist row completed; dashboard regenerated. Registered graph symbol queries
  failed and source fallback was used; protected graph files were not edited by this task.

- Slice4 acknowledged reader stop implemented offline behind existing capture gate: native Stop reused,
  legacy/Preview stops registered, owned-worker exit required before capture Start, five-second visible
  failure to Idle, exact-generation/cancellation/disposal fencing, speech pause held through recording.
	Independent fresh isolated no-deploy build/all21 serial routes pass4,259 assertions: reader-stop61,
  capture-wiring219/backend426/offline-wiring219/foundation203/input-capture214/commit198/target55/
  recovery324/helper66/clipboard43/surface33/runner193/capture250/transcription96/settings432/gesture209/
  toolbar62/native626/playback220/silent-speech110. No scoped findings; audit build emitted0warnings.
  VSIX0.5.15 forbidden payloads/references zero; manifests BOM-free. Existing default-bin Reader packaging
  differs from isolated Reader (no equivalence claim). Candidate0.5.15 uninstalled; user reports Exp0.5.13.
  Only extension-owned speech in this VS process is stopped; unrelated/script TTS and other VS are untouched.
  Checklist113 partial for live acceptance; delivery/recovery/four live gates remain pending. No hardware,
  real chat/draft/clipboard/send, Exp/install, stage/commit/push. AudioPolicy.cs and ReaderSpeechBackend.cs
  unchanged; protected graphs/instructions/speech artifacts and backlog notes preserved.
  Changed: Shared SpeechWorkerHost, new ReadAloudCaptureStop, ChatInputWiring, native controller/legacy/
  settings stop registration, VoicePackage log, manifest, new fake-reader tests/Main routes and docs/dashboard.
	Protected audio-source hashes match; owned validation roots removed and no owned children remain.
  Graph symbol lookups failed; normal source fallback used, no graph edits. Earlier readiness snapshots
  below are historical.

- Slice3 capture frontend implemented offline: separate exact INPUT_CAPTURE=1 plus Debug/Exp opt-in,
  strict CaptureBackend selection, saved-key/mic status-only Start/Stop/Cancel, distinct accessible mic,
  bounded terminal completion and visible Failed retirement/retry. Default offline mode unchanged.
	Independent fresh isolated no-deploy build/all19 serial routes pass4,087 assertions: capture-wiring219,
  backend426/offline-wiring219/foundation203/input-capture213/commit198/target55/recovery324/helper66/
  clipboard43/surface33/runner193/capture250/transcription96/settings432/gesture209/toolbar62/native626/
  playback220. No scoped runtime findings; VSIX0.5.14 forbidden payloads/references zero; manifests BOM-free.
  Only existing toolbar VSTHRD010 warning. Existing packaging bundles default-bin Reader, not fresh isolated
  Reader (different hashes; no bundled equivalence claim). Candidate0.5.14 uninstalled;
  user reports Exp0.5.13. Acknowledged read-aloud stop and delivery/recovery remain unwired; checklist113
  partial and four live acceptance rows blocked. No hardware, real engine/chat/clipboard/send, Exp/install,
  stage/commit/push. AudioPolicy.cs, ReaderSpeechBackend.cs, graphs/instructions/speech artifacts untouched.
  Changed this slice: Shared InputControllerClient, ChatInputWiring, VoicePackage, manifest, new capture-wiring
  fake tests/Main routes and additive README/checklist/dashboard/CODE_SUMMARY/KEY_FLOWS/design/state notes.
	All owned validation roots removed; no owned fixture children remain. Earlier readiness snapshots below
  are historical. Graph symbol lookup failed; source fallback used, protected graphs left untouched.

- Approved slice2 audit fixes implemented: compatible bounded test PID reads and PillRunnerBridge.Record terminal
	publication after shared WAV cleanup, with cleanup failure overriding earlier results. Independent fresh
  isolated no-deploy build/all18 serial routes pass3,868 assertions (backend426/wiring219/runner193), no remaining
  scoped findings. VSIX0.5.11 forbidden payloads/references zero; source/package manifests BOM-free. Initial parent
  status timeout did not recur; cause unestablished. Candidate0.5.11 not installed here. User reports Exp0.5.10 from
  HEAD6364e04. AudioPolicy.cs untouched. Checklist113 partial; four live gates remain blocked, no manual action now.
  No Exp/live mic/engine/chat/clipboard/install/stage/commit/push. New changes: PillRunnerBridge.Record/outcome helper,
  Program.Record/report boundary, marker/terminal regressions, manifest and additive docs/dashboard.
  All owned validation roots removed. Final status shows separate AudioPolicy.cs edits; this task did not edit
  or revert them. Protected graphs/instructions/speech artifacts and other-agent SCRIPTS.md edits left untouched.

- Phase5 slice2 (2026-11-22; approved offline-only decomposition): shared external RecordingOperation/hygiene
  and separate gated InputController capture/transcription backend implemented; fake-only backend330 passes,
	wiring219 retains prior215 and runner193 remains. Independent audit blocked: fresh backend PID-marker read
  sharing violation; remaining17 routes unrun. Source-confirmed VoiceRunner terminal-before-WAV-cleanup gap;
  both fixes await approval. Fresh VSIX forbidden payloads/references zero. Candidate0.5.10 not
  installed; Exp remains0.5.9. Actual extension capture activation/read-aloud-stop and delivery/recovery remain
	unwired; checklist113 audit-blocked, four live gates still blocked. No live mic/engine/chat/clipboard, install, stage/commit/push.
  Changed: Capture core/hygiene/ownership flag/project, VoiceRunner Record delegation, controller options/connection/
  real backend/entrypoint/project, Shared protocol status kinds, manifest, additive test routes/links/fake engine/
  backend tests and Phase5 docs/dashboard. Protected graphs/instructions/speech artifacts and pill code untouched.

- Latest (2026-11-22): slice 1 committed as `743f950`; live Exp check passed (no microphone). Small fixes after it: 0.5.9
  (idle reconnect log noise removed in `ChatInputWiring.Availability`; installed into Exp only) plus VoiceRunner
  `RecordingHygiene` (stale `vcv-record-*.wav` sweep, `TimeoutException` treated as a failed recording; voice-runner probe 193,
  wiring probe 215). The missed first Ctrl hold is a documented 2 to 4 s observer re-attach limitation. Next code slice: real
  capture and transcription behind the controller (checklist 113). No push; commit of the small fixes awaits approval.

- Completed offline Phase5 slice1: candidate0.5.8, separately gated mic/saved Hold-key lifecycle to a standalone
  status-only InputController. Real capture/transcription/read-aloud-stop and guarded delivery/recovery remain
  unwired; four live-production gates stay blocked. New protocol/client/server and actual-DLL/process probe213
	pass after correcting a non-preemptible native pipe read; independent isolated no-deploy build/14 serial routes
  pass2,897 assertions with no scoped findings, external payloads excluded. Native Exp event acceptance is unverified. Exp still has
  0.5.7; its user-run observer verified empty unchanged draft, hold/release/repeats and focus-loss cancellation.
  Direct Esc remains offline-only because Ctrl+Esc opened Start. No live audio/delivery, install, stage/commit/push.
  Changed: new Shared InputControllerProtocol/Client, standalone InputController project, ChatInputWiring,
  additive package/toolbar/observer/coordinator seams, test route/links/InputWiringRegressionTests, manifest0.5.8,
  solution project registration and Phase5 README/design/plan/flow/checklist/dashboard notes. VoiceRunner, Capture,
  pill and pill-cover code untouched. Existing isolation probes require OutDir beneath the repository; TEMP/TMP
  and OutDir stay short. A Temp-external run could not locate its source root; no isolation assertion was changed.
  Parent repository OutDir and both auditor roots removed; parent TEMP contains compiler-held analyzer-cache DLLs,
  left rather than terminating a shared compiler/VS process. No input-controller fixture processes remain.

- Latest saved hold-key closure: the approved field-only selector save preserves inheritance and pending sliders;
  settings432 includes 35 actual-editor checks. Independent source review found no scoped defects, and a restored
  no-deploy solution build (including the parallel VoiceRunner project) plus one serial sweep pass 1,557 assertions:
  settings432/gesture209/foundation203/toolbar62/external-settings-consumer25/native626. The earlier native-event
  gesture failure did not reproduce; its cause remains unestablished. OutDir/TEMP/TMP were each 49 characters;
  both owned validation roots were removed. Saved-key checklist is complete offline; four live-production gates
  remain blocked. Current increment is uncommitted; no live actions, microphone, deployment, staging, commit or push.
  Changed: ScopedVoiceSettings.cs, SettingsView.cs, VoicePackage.cs, SettingsRegressionTests.cs, the reused native
  test SDK resolver visibility, and additive Phase 5 docs/checklist/dashboard updates. Other agents' work is untouched.
- Phase5 foundation parts1-4 approved2026-11-22. Part1 implements the unconsumed speech-free
	mouse/keyboard coordinator and synthetic route; isolated no-deploy build and serial
  foundation203/actual-DLL gesture209/toolbar62 pass. Part1 audit fixes F1/F2 applied and re-verified.
  Part2 (external synthetic capture adapter, `ExternalCaptureDriver` + `--input-capture-probe` 208) is implemented;
  audit fixes F1-F6 applied and re-verified serially with foundation203/gesture209/capture218/toolbar62.
  Part2 files: src\Shared\ExternalCaptureDriver.cs (new), CtrlGestureDetector.cs and InputGestureCoordinator.cs (CaptureLimitReached),
  tests InputCaptureRegressionTests.cs (new), GestureRegressionTests.cs (helpers internal), test csproj link, ReaderRegressionTests.Main dispatch.
  Part3 (guarded commit/recovery policy, `GuardedCommitPolicy` + `--input-commit-probe` 198, fake adapters only) is implemented; all six
  routes pass serially; Part3 audit fixes F1-F6/F8 applied and re-verified. Part3 files: src\Shared\GuardedCommitPolicy.cs (new), tests
  InputCommitRegressionTests.cs (new), test csproj link, ReaderRegressionTests.Main dispatch. Part4 covers integration and final audit.
  Phase4b first increment (mine, uncommitted): external transcription runner/validation in src\VsCopilotChatVoice.Capture\Transcription
  with `--transcription-probe` 96 synthetic assertions passing 12x; no real engine/model/mic used; pure pill model (`src\Shared\PillPresentation.cs`,
    `--pill-probe` 132 after audit fixes, unwired, no UI) added; pill window, amplitude, source-permission notice and live acceptance remain.
  Part4: isolated no-deploy build (Phase5-Part4 OutDir) and full serial sweep passed (16 probe routes + Reader self-test 1868 + integration 320); final audit F1-F5 applied (shutdown mid-insert keeps TextMayBeInDraft; Isolation also covers Reader and GuardedCommitPolicy/ICommitTarget; doc fixes); commit route now 198, capture route 208, foundation 203, capture 218 re-run clean.
  Phase5 continuation (user approved parts 1, 2, 6; helper contract, production clipboard adapter and recovery UI host deferred; pure, fakes only):
  Part1 done: src\Shared\BridgeCommitMapper.cs (new), `--input-target-probe` 55; capture route now 210 (isolation forbids the mapper in VSIX/Reader);
  independent audit no findings. Files: tests InputTargetMappingRegressionTests.cs (new), test csproj link, ReaderRegressionTests.Main dispatch.
  Part2 done: src\Shared\ChatCommitSession.cs (new), tests InputRecoveryRegressionTests.cs (new), `--input-recovery-probe` 259; capture route now 212;
	audit F1-F4 applied. Part6 hardening and approved F1/F2/F4 fixes implemented; F3 keeps documented lazy dispatcher binding.
  Recovery now290, target55, commit198, capture-adapter212, foundation203 pass serially from isolated Phase5-P6 with deployment off.
  First corrected run exposed the old shutdown-cancel expectation; updated for the approved F4 message, then all five routes passed.
  Policy/session bind on first use, cap distinct ids at4096 without dropping recovery, and report cancellation limit/shutdown explicitly.
  Changed: GuardedCommitPolicy.cs, ChatCommitSession.cs, InputRecoveryRegressionTests.cs and small continuation notes in README/plan/
  CODE_SUMMARY/DESIGN_DECISIONS/KEY_FLOWS/this file. Initial final sweep stopped at actual-DLL gesture probe:
  "Handled native event was not observed or was changed" (GestureRegressionTests.Observer line426). No cause established or fix applied.
  Eight prior routes pass: options422/history651/capabilities152/settings271/native626/playback220/toolbar62/bridge209.
	Approved fresh isolated no-deploy build and single actual-DLL gesture rerun pass209; no gesture change or failure cause established.
  Remaining serial routes pass contracts136/model379/speech110/foundation203/capture-adapter212/commit198/target55/recovery290/
	capture250/Reader self1868/integration320. Earlier independent final audit passed all18 probes/self1868/integration320 and isolation/docs/dashboard parity.
  F1/F2 now approved and applied: shutdown fences after initial Inspect/unsuccessful unreachable copying; Copy clears only its
  own retained request. Fake callbacks cover shutdown (ready/unreachable inspection, false/throwing copy) and B's exact text plus
  busy/uncertain recovery view surviving Copy A. Affected commit198/target55/recovery324/foundation203 pass once, then one full
	serial sweep passes all18 probes/self1868/integration320. Independent callback closure finds no scoped defects; F1/F2 and
  34 new assertions checked, all20 routes pass (6,877 assertions), binary/VSIX isolation and dashboard parity checked.
  CallbackFixes/CallbackAudit plus older P1/P2/P6/FinalRetry/FinalAudit outputs removed. Packaged/isolated Reader mismatch stays report-only.
  No production gesture changes/wiring, live actions, staging/commit/push. Final commit approval remains separate.
  New dashboard authorization: Phase5-only checklist details split verified synthetic checks from pending production/live/audit/commit
  gates; run New-FeatureDashboard.ps1 after checklist edits and at task end, never hand-edit Progress or the generated dashboards.
  Parts3/4/5 remain deferred; no production adapter/UI or capture/transcription lifecycle wiring.
  Latest supervisor authorization supersedes that deferral for offline Parts3/4/5 only. Active Part3 adds test-only
  ExternalDraftContract.cs and InputHelperRegressionTests.cs, plus additive test csproj/Main links. Identity/HWND/prompt,
  revision and correlated append-only/readback acknowledgements are fake-tested; native/legacy helper remains unsupported.
  Isolated no-deploy helper66/commit198/target55/recovery324/foundation203/capture-adapter212 pass serially; Part3 audit pending.
  Offline clipboard Part4 and originating-instance Copy surface Part5 are next. No production wiring/live validation or
  stage/commit/push authorization; the supervisor is separately reviewing the two existing local-commit gates.
  Part3 independent closure: no scoped findings, isolated build/six serial routes pass 1,058 assertions, all six helper types
  excluded from Reader/VSIX. Active Part4: GuardedClipboardAdapter.cs + InputClipboardRegressionTests.cs and additive route/link;
  owning STA, fake revision-guarded clipboard backend and exact confirmation, no real clipboard/production consumer.
  Part4 isolated no-deploy build/seven serial routes pass clipboard43/helper66/commit198/target55/recovery324/foundation203/
  capture-adapter212; failed/throwing fake Copy retains text and explicit confirmed retry releases. Part4 audit pending.
  Part4 audit closure: no scoped findings, isolated build/seven probes 1,101 assertions, all four clipboard types test-only.
  Active Part5: pure OriginRecoveryPresenter.cs + InputSurfaceRegressionTests.cs with fake originating UI actions/native
  unsupported declaration; no real UI host or production wiring. Actions bind to displayed recovery id, not arbitrary latest text.
  Part5 isolated no-deploy build/eight serial input routes pass 1,134 assertions (surface33). Fake actions/failures/changed
  surface, stale request ids, callback B text/view, thread/reentrant/detach fences checked. Part5 independent audit pending.
  Actual UI accessibility/notice timing, native authority and live clipboard/insertion remain unimplemented/gated.
  Current Phase5 stop: Part5 audit F1 awaits approval (test-only RecoveryPresentation binary exclusion condition, under15
  minutes/Low Risk). Independent build/eight serial probes pass 1,134 assertions; no presenter runtime defect, all three
  surface types absent from Reader/VSIX/package. Parts3/4 audited complete offline; final sweep/audit pending F1 decision.
  Task-owned HelperContract/HelperAudit/ClipboardContract/ClipboardAudit/SurfaceContract/SurfaceAudit outputs cleaned at pause;
  earlier P1/P2 are absent. No staging/commit/push or production/live actions. Supervisor-owned commit-gate rows left unchanged.
  F1 now explicitly approved and applied, test-only additional RecoveryPresentation exclusion condition. Current Phase5
  focus is affected-route rerun followed by the final serial sweep/independent final audit. No production code changes.
  F1 recheck now passes isolated no-deploy build/eight serial input probes, 1,134 assertions (surface33 unchanged).
  Standard MSBuild /restore resolved missing assets for the new parallel PillHost project, without source edits or
  stale probe execution. Current Phase5 focus: final serial sweep and independent final audit of offline Parts3/4/5.
  Latest Phase5 closure supersedes the provisional statuses above: offline Parts3/4/5 and approved F1 are verified;
  independent no-deploy solution build/one 23-route serial sweep pass 7,019 assertions, no scoped findings.
  Helper66/clipboard43/surface33; all baseline counts unchanged. All 13 new types excluded from Reader/VSIX/package,
  Capture/NAudio isolation and newest docs/checklist/dashboard parity checked. Eight task-owned OutDirs removed.
  Current Phase5 remaining work is production helper/clipboard/originating UI/lifecycle wiring and explicit live acceptance;
  native atomic insertion unsupported. Supervisor commit-gate rows untouched; no staging/commit/push. Packaged/fresh Reader
  byte mismatch remains report-only. New files: ExternalDraftContract.cs, GuardedClipboardAdapter.cs, OriginRecoveryPresenter.cs,
  InputHelperRegressionTests.cs, InputClipboardRegressionTests.cs, InputSurfaceRegressionTests.cs; additive test links/routes/docs.
	No hardware/live insertion/send or staging/commit/push authorized. Other checklist sections remain untouched.
  Phase6 may edit docs and ReaderRegressionTests.Main concurrently; reread before editing those surfaces.
- Phase 4a external capture and its recorded audit corrections are committed locally as 9b4fd73;
  the preceding Reader/Settings accent update is c17487a. Commit messages are not runtime acceptance.
- Capture remains an external-use net48/NAudio library referenced only by the regression executable;
  no VSIX/Reader capture bundling, production microphone, transcription, models, pill or delivery is enabled.
- Recorded capture synthetic218 and earlier fourteen-route results remain evidence from prior work,
  not tests rerun by this Bootstrap. The hardware probe was re-run after R1/F1 with approval: 1.60 seconds/51,200 bytes, RMS 0.0246, peak 0.268, WAV deleted.
- Settings is the enabled toolbar action; Mic/Speaker remain disabled. Remaining Phase3 manual Exp
  gates and Phase6 real-reply reopen/Concise/Detailed acceptance remain unconfirmed.
- Full root-solution graph refreshed: four projects, 2,860 nodes, 13,902 edges, 10.18 seconds,
  commit stamp9b4fd73. Dependencies were renamed to the registered slug name; Capture symbols are included.
- Core memory, Key Flows, feature checklist, graph pair and ten-script index are present.
  Optional domain patterns/open findings are absent. Memory skillv28/GraphTools are current;
  viewer matches the installed template. No priorities or architectural decisions changed.
- Visual Studio solution build passed; generated-pointer checks and diff whitespace validation passed.
  Regression execution was skipped for this documentation/graph-only refresh.
- Bootstrap changes graph/dependencies, instructions, this readiness section and README only.
  No runtime/installation/hardware probe, commit or push was performed or authorized by Bootstrap.
- Next: confirm remaining manual gates and the next bounded Phase4 increment before implementation.
  Historical authorizations, branch/worktree statements and TTS state below do not apply to this new chat.

## Historical session evidence

## Phase 4a continuation (current; Phase 3 work remains separate)

- The user confirmed the bounded capture increment and up-to-three-second hardware probe after synthetic checks; Phase3 final/manual work is continuing in parallel. Do not alter its changes or claim its acceptance.
- Added external-use Capture net48/NAudio2.1.0 library, its solution entry, test-only reference and two CLI routes. Nothing references/bundles capture in VSIX/Reader. Selectively adapted committed VoiceType7c0b6f8 capture/WAV/RMS; its local edits were not copied or changed.
- Capture synthetic 187 (218 after the R1/F1 fixes below) and all fourteen existing routes passed serially against frozen Phase 3 DLL SHA256 E5CAFC0369886886D345BFF731AC3C676CAAC719E9A3AF99FE059F14CAE9BE08 in isolated output. IDE capture build passed. Shared-output compilation hit a running Phase3 test's Reader file lock; that process was not stopped.
- Hardware gate refusal passed; the approved run returned1.65seconds/52,800bytes with valid levels and deleted its WAV. A failed synthetic run's inspected leftover was removed. Exact integer-tick duration ceilings now preserve100ms/3,200bytes; synthetic cancellation/fault cleanup is covered. No recordings/transcripts/models are retained.
- Changed: capture project/source, CaptureRegressionTests, two test dispatch lines/reference, solution entry and Phase4-only README/memory/plan additions. Bootstrap changes above were already present. Parallel VSIX settings/theme edits are not this increment's changes.
- Independent audit findings R1 (Ready/early-stop with NAudio's queued loop) and R2 (stale CODE_SUMMARY sentence) were approved and fixed, and the independent re-audit's F1 (failed startup took ~4 s and lost its cause), F2-F4 (stale doc wording) and F5 (slnx folder placement) were then fixed under the user's autopilot authorization. Ready is the first delivered buffer; capture synthetic is now 218 assertions (NAudio-loop model); the 14 routes were run after R1, not after F1 (capture-only change). Hardware re-probed after R1/F1 (passed). Out-of-scope V1: the audit's `--settings-probe` hit a DirectoryNotFoundException on a 281-character path in its own fixture; Phase 3 Settings was not investigated and ten routes in that audit run were unexecuted. Graph structural refresh (Capture symbols) remains pending. FullPhase4, transcription/model/pill/ownership integration, main installation and push are not completed or authorized. No new reusable script was written; the user-curated checklist is left unchanged.

## Bootstrap readiness (historical snapshot before capture work)

- Phase 3 implementation is committed locally as 8915abb; push status was not checked. Remaining recorded manual gates are package-load, voice/audio restoration, theme/DPI/High Contrast/focus/accessibility acceptance. Do not infer those gates passed from a commit or graph rebuild.
- The user requested Phase 4, then Begin Session and Bootstrap. The bounded Phase 4a plan is in IMPLEMENTATION_PLAN.md; its hardware probe still requires explicit go-ahead. The empty capture directory is not a solution project. No recording, source copying, models or transcription ran during Bootstrap.
- Full graph rebuild for the root solution: 2,697 nodes, 13,297 edges, 11.04 seconds, commit stamp 8915abb. All three existing projects were analyzed; the generated dependencies file was renamed to the registered slug name. The generated .vs solution copy is not a tracked solution.
- Core memory files, feature checklist, graph pair and 11-script index are present. Optional domain patterns/open findings are absent. Installed memory skill v28 and GraphTools are up to date; viewer matches the installed template.
- Bootstrap changes only graph/dependencies and directly related memory/README/instructions documentation. No installation, commit, push or hardware probe is authorized by Bootstrap.

## Latest session summary (read first)

- Historical pre-8915abb summary: HEAD was 05e409b and the Settings increment was then uncommitted. The entries below preserve prior validation evidence, not current branch or acceptance status.
- Independent baseline review ran build/settings253/native560/integration298 once; all exited0. It found R1 (a retry could start after expiry) and R2 (legacy cleanup could mask a save failure). The user explicitly approved both corrections and their tests.
- Implemented0.5.6: cap retry sleeps to remaining time and refuse another attempt after expiry; preserve both operational save/cleanup causes in a caller-compatible IOException. Private retry/cleanup boundaries support deterministic tests; no public API, preference path, token or paused-switch behavior changes.
- Once-serial validation passed: integration320/seven live mappings, settings253, native560, model379 and Reader self1868; VS MSBuild/DeployExtension=false and IDE build pass. Only existing toolbar VSTHRD010 warning. Independent closure separately rebuilt and ran integration320/settings253/native560 once; all exit0, R1/R2 closed, no new in-scope findings. These are isolated/synthetic checks, not new native Exp or full Phase3 acceptance. Full Save double-failure wiring is source-reviewed; tests exercise its real cleanup path with a locked file and injected original failure.
- Latest (2026-11-22, later): Settings is now a floating tool window (SettingsToolWindow/SettingsView) with apply-on-change (no Apply), a Settings gear in the reader header, theme-switch fix (reader re-applies on VSColorTheme.ThemeChanged, no frozen brushes) and accent-coloured Settings checkbox/slider (MainWindowActiveDefaultBorder, also used for the selected Concise/Detailed segment, button borders and text highlight; inherited checkboxes show the inherited value dimmed). Routes pass: native626, settings271, toolbar62, speech-options422; build deployed to Exp (hash matched). User is testing in Exp (dark/light/pink); local commit approved by the user, no push.
- Latest (2026-11-22): added `VsThemedStyles.cs` (self-contained EnvironmentColors-only styles; removed VsResourceKeys/ThemedDialog dependency), redesigned Settings (sections, label column, footer Apply/Reset), aligned the reader to the POC (Close button, segmented Concise/Detailed strip, icon buttons, Follow tint). Visual review outside VS (dark+light) approved by the user; temporary review harness removed. Build passes; native611, settings271, toolbar62 and speech-options422 pass. 0.5.7 VSIX (DLL hash C37CF7FA...16C8BC) installed in Exp 063a2394 and Exp launched with READER_PREVIEW=1. Later fixes: selected/hover/pressed states use an accent SystemHighlight border instead of light ToolWindowButtonHoverActive/Down fills (Follow, Concise/Detailed segment, combo items), and the enabled Settings toolbar gear uses ToolWindowText instead of GrayText. User confirmed the dark-theme control look is now correct in Exp. Still to verify: light theme in Exp, audible Preview, High Contrast/DPI. Open question: convert Settings from DialogWindow to a docked tool window (user noted Tools > Options is dockable); not started. No commit or push.
- Changed earlier this increment: Preview fix (SettingsWindow now uses new SpeechPreview, which waits for the worker's Completed/Faulted before teardown; previously the host was disposed at the options acknowledgement, cutting speech), NativeReaderView POC placement (header/Follow, version strip, paragraph rail, bottom transport + Stop) and themed button template (disabled Stop was light), NativeReaderRegressionTests (placement and disabled-Stop assertions, SettingsPreviewWaitsForSpeech, real worker), README and this state record. Build passed; native582, settings271, speech-options422 and toolbar62 passed; a temporary audible real-voice run was confirmed by the user and removed. Exp still has the pre-fix VSIX; no commit or push was made. No new reusable script was written.
- Approved continuation: one combined review after execution/UI increments2/3, with targeted tests after coherent edits. Wire Settings only; Mic/Speaker disabled. Audio policy applies to Preview and native reader. Global Reset restores defaults; Solution/Window clear overrides, with per-field inheritance. Complete automated/Exp testing before requesting remaining perceptual checks. Commit Phase3 only after acceptance/manual review, then Phase4a.

### Earlier checkpoint evidence (historical)

- 0.5.5: shared AtomicFileReplace.Publish (ReaderDocument.cs) retries Win32 1175/32/33 for 1s; used by ReplyVersionPreference.Save and ScopedSettingsStore.Save. New VerifyAtomicPublish in ReaderRegressionTests (integration 298). Evidence and limits are in DESIGN_DECISIONS 2026-11-21. After the fix: settings route 5/5 pass (253), native route 3/3 pass (560), integration 298 pass. Other routes were NOT rerun after 0.5.5 (user asked for targeted runs only). Not yet independently reviewed; a fresh reviewer should run settings and native once.
- Standalone stress showed %TEMP% fails 1.5-12% vs 0% in the repo bin folder. Real settings folder (%LOCALAPPDATA%\VsCopilotChatVoice) was NOT yet measured; process of the locker unidentified (needs admin tooling, e.g. Procmon, or a Defender exclusion experiment by the user).
- VoiceType source reuse permission granted by the user (DESIGN_DECISIONS). VoiceType repo is at C:\MyFiles\Git\VoiceType (rev 7c0b6f8, net8.0-windows, NAudio 2.1.0). A microphone (Realtek array) is present.
- Phase 4a plan subsection added to IMPLEMENTATION_PLAN (net48 external capture core, synthetic probe, gated hardware probe). Delegated agent f4a99ac2-6376-42b5-9443-b214d424173c stopped idle with NO files added or changed (an empty src\VsCopilotChatVoice.Capture directory was removed). (Historical: Phase 4a later started and was implemented separately.) Do not reuse that agent.
- Docs not yet updated for 0.5.5: README (assertion counts, AtomicFileReplace), CODE_SUMMARY, KEY_FLOWS, ROADMAP, and the parked-blocker entries in IMPLEMENTATION_PLAN. Do that when the user confirms blocker closure.

## Remaining blockers (for the user)

1. Phase 3 manual gates (0.5.7 Exp installation and package load, audible Preview and theme/DPI/High Contrast/accessibility verified by the user; Phase 3 committed as 8915abb): remaining is
   live duck/suppress restoration (the `AudioPolicy` restore-failure fix is committed, 6364e04, but not yet installed or manually checked).
2. Real-chat integration: automatic reader reopen for a new live reply and live Concise/Detailed acceptance;
   these are deferred to Phase 6 and do not block Phase 3.
3. (Historical; Phase 4a was implemented, see above.) Phase 4: local Phase 3 commit is complete, but recorded manual gates remain unconfirmed. The current request is Phase 4; confirm the remaining acceptance boundary before implementing its capture probe. No capture/model work ran during Bootstrap.
4. Main-instance installation and push remain separately unauthorized.

## Current focus and authorization

- Bounded PoCs1/2/3 and metadata-only Phase1 are complete/pushed. Shared extraction da8fd78 is pushed. Current verified HEAD is 8915abb; earlier ahead/behind and checkpoint statements are historical. Push status was not checked during Bootstrap.
- User authorizes autonomous remaining-phase work, relevant audit fixes and local commits when required. Park blockers and continue truly independent work; user will revisit blockers on return. Push/main-instance installation still require separate approval.
- Native0.4.8 and scoped-storage0.5.0 are implemented but reliable closure is PARKED. Do not commit/install an unaccepted aggregate, weaken assertions, retry-to-green or speculate about a common IO cause.
- External read-only capability0.5.2 scheduling correction is independently CLOSED. Phase 2 manual Exp checks for docking, keyboard navigation, themes, DPI and two-instance independence passed; live-reply reopen and Concise/Detailed checks remain deferred to Phase 6. Phase 3 automated work is complete pending manual gates; Phase 4/5/6/7 and the requested combined cross-phase review remain incomplete.
- Captured-history0.5.3 data foundation passes651 and fresh independent bounded review; unused, no feed/UI/Speaker/queue integration. Parent IDE build passes.

## Runtime boundaries

- Installed Exp0.4.5 has gated prepared-pair native reader/external speech; bounded floating X/worker cleanup/silent reopen passed. Manual Exp checks for docking, keyboard navigation, themes, DPI and two-instance independence passed. Automatic reopen after a new live reply and real-chat Concise/Detailed acceptance remain deferred to Phase 6.
- Settings is the only enabled toolbar action. Mic and Speaker remain disabled. No feed/history/insert/send,
  microphone, recording, transcription, models/downloads, VoiceType copying or global hooks is enabled.
- Metadata remains Debug + exact Exp + VSCOPILOTCHATVOICE_METADATA_POC=1, peer-checked hello/list/status with instance/session/client/epoch fences. No mutating/content/speech command.
- Standalone reader and ungated PoC behavior are preserved. All System.Speech stays outside devenv; VSIX bundles Reader as content, not an assembly reference.
- Scoped store, Settings UI and runtime snapshot now consume speech/audio/appearance values; speech remains external
  to devenv.exe. Capability CLI/query remains read-only. Captured-history is data-only with no feed or automatic playback.

## Latest verified increment: external capabilities0.5.2

- Shared SpeechCapabilities.cs and SpeechCapabilityQuery.cs link into Reader/VSIX/Tests; Reader-only SpeechCapabilityDiscovery.cs branches before window construction via --speech-capabilities. New --speech-capabilities-probe takes actual VSIX DLL.
- Schema1 explicit strictUTF8 JSON: actual engine/voice name/culture/enabled/nullable default metadata, rate -10..10, volume0..100, no pitch. Zero Speak/voice-selection/preference writes. Five enabled voices/default available were observed without publishing names.
- Bounds: stdout65536/stderr8192 bytes,64 voices, names256/cultures85 UTF16 units, caller timeout0<value<=30seconds, cleanup waits share2seconds. Direct CLI has no watchdog; native Start/Kill/dispose are nonpreemptible, not an unconditional wall-clock guarantee.
- Independent0.5.1 review reproduced queued deadline100ms completing3554ms with Win32Exception.0.5.2 captures API-entry deadline, dedicated orchestration/drains and pool-independent waits/prelaunch expiry fence.
- Implementer/retained reviewer baseline152 pass once. Exact-DLL sole-worker starvation3503ms: missing executable15ms Win32Exception, hanging-child timeout127ms, cancellation127ms, child gone, expired entry0ms/zero starts after late callbacks. Original finding CLOSED/high confidence; no significant coupled finding.
- Supplemental reflection/fixture checks never executed and were not retried. Earlier real-child ten-second timeout lacks elapsed/PID/substage evidence; later375ms direct execution/passing probes do not establish its cause or cold-start reliability.
- Prescribed no-deploy MSBuild/package and parent IDE build pass, only existing toolbar VSTHRD010. Final once-serial capability152 passes; settings fails before253 at child File.Replace/VerifyProcesses270. Ten other routes pass: native560/playback220/speech110/toolbar62/bridge209/gesture209/contracts136/model379/Reader1868/integration292(7). Native pass does not close its parked gate.
- Reviewer41ea5e3f-dac6-45fd-8dd6-1c4ca37dc4bb and implementere25a32f0-4958-4d48-a39d-bdad2205b9cb are idle; no capability result pending. Zero review children/fixtures remained.

## Parked reliability evidence

1. Native0.4.8 final runs: NativeReaderRegressionTests226 captured Detailed model/radio correct, saved Concise, visible Unable to remove the file to be replaced. Shared legacy Save uses File.Replace; cause unconfirmed. Line255 subsequently failed Nested peer round trip lost its newest checked state/preference without precise state/cause. Isolated560 passes are not closure. Stopped implementer7601685d-8414-4071-922a-ee7b7db011a7; no speculative restart.
2. Scoped0.5.0 parent253/all eleven passed once, then independent shell736 exited1 at VerifyProcesses270 real rate/volume child: File.InternalReplace -> ScopedSettingsStore.Save271 -> Update183 -> UpdateGlobal172 -> Child338. Error Unable to remove the file to be replaced. Linked/actual-DLL leg/child unprinted; DLL matched; no retry/code change, isolated roots removed. Reviewer a6cd0b45-d06d-4b79-aa8e-ecbabdee7f91 idle.
3. Subsequent0.5.1 settings failed at VerifyStore151;0.5.2 failed again in child/VerifyProcesses270. Same message is not proof of a common root cause. No atomic-primitive substitution, preference fix or blanket retry.

## Preserved uninstalled artifacts

All under session-state\files, outside repository. Do not delete or install these investigation/review artifacts. Helper's comparison directory was build output, NOT an installed extension.

| Artifact | Version | Package SHA256 | Packaged/tested DLL SHA256 |
| --- | --- | --- | --- |
| p2-048-blocked.vsix | 0.4.8 | 4CD33242AC8F093E27DE34AB107A122C5B26E2E433A1C1116FB5CD29D4E48B3A | 17893AA98925BD6BAAC6CA8CFDD5752352E6D4701DE50D16A65FB8BFA2FDE010 |
| p3-050-blocked.vsix | 0.5.0 | 922F0CF4F06D93C4E9CAC0CA75086AA625BA02D11A111C5293FD04CF9A3D1F72 | 02C72B03744796077D7323687A569870583780421780496D617224EC02CFE1AA |
| p3-051-review.vsix | 0.5.1 | 97BC18C9FFC631315F385F1A08F318351FE09C4108C4D0DFE9ABF06074FF214A | 662BEA99EEB8564BFBB3F2755AA669E8E6F05DD09DFEF7ED5197C02D664E96CD |
| p3-052-review.vsix | 0.5.2 | 306881A0B05CC65B1F4C28BBF8818C68DFBA3ADD378A34AE907DA8A2CA180E46 | 056BC328D55715405725A4927842C4EDE50EBD8C4FBC03701D8C43498BE2FAFB |
| p6-053-review.vsix | 0.5.3 | F97A41F10C1A047E4CE1011E52F8386D3841FEC2A32D80524801014C7D35D1BA | A5EBC1979A6E34C0411D559025976B65C6FD84AD8E71814F9576BE8326055289 |
| p3-054-review.vsix | 0.5.4 | A257332D6836403565CD4DAF27EBB81AAEE5F27C9FB9CB23AB4C16BBF05920DD | 55874C4D5435C223BD1D5BFD32527672C9EFE9AF368B4BC685DEEA11A4F9EB1E |

0.5.2 packaged/tested Reader SHA58ABE76C952FADE414ABCE76EB8B830550E3620D1FEB3B945E2D548AC3809772. No new staging/commit/push/install this continuation.

## Latest history data evidence

- CapturedReplyCatalog.cs/internal History types bind immutable instance/session/ordinal-client identity; caller DTO completion is only an assertion. Detailed required/Concise optional, immutable deep copies, exact ID+ordered variants+nullable metadata equality, explicit Added/Duplicate/ConflictingReplyId/CapacityExceeded. Capacity failures preserve all state; future UI must handle results.
- 64replies/1M raw Text units/128blocksvariant/100Kblock/128-unit reply-anchor IDs/256-unit client/1024 metadata. First arrival selects0; later arrivals retain selection and set new-arrival flag. Previous/Next enter manual even at bounds; Latest clears flags. Locking, snapshots, clear/dispose and no payload persistence/WPF retention.
- ReaderBlockValidation.cs extracts header/number/tokens/readability/section checks into pure helper, linked into Reader/VSIX/Tests; catalog onlyVSIX/Tests. Legacy parsing/permissive IDs-numbers/prefix-only steps/order/messages/format/offsets remain unchanged; production-only restrictions stronger.
- Implementer f0470cdc-dd0d-4e02-884c-a375ccbf582a and reviewer37ac4008-3930-4592-a680-670acb8b249d idle; history651 (318linked+319actual-DLL+14legacy) passes once independently, no significant finding/legacy difference, no review fixture/process. Parent IDE build passes. Twelve preserved routes ran once: settings fails existing child File.Replace270, eleven others pass. No native/feed/trust/Phase6 acceptance.
- Packaged/tested0.5.3 ReaderSHA9024836D10F883972B56BFDA5C6F849E93AC3622BD4B045C957E9838E2CDDE03. Frozen package comparison used bin, not installation; all source remains uncommitted.

## Latest independent item: speech options 0.5.4 (review CLOSED)

Implementer74a831e7-1e74-4e8e-9863-0a2bd2742067 and fresh reviewer97693598-59c7-4e80-88da-573b525f7f03 are idle. Reviewer ran the options probe once (422 = 186 linked + 187 actual-DLL + 49 shared real-worker checks), found no significant issue; binary/harness hashes matched, no owned Reader/fixture remained. Not wired to any consumer; no audible/Exp/native evidence is claimed.

## Next steps for the new chat

- Complete the remaining Phase 3 manual/official Exp gates and perform the local commit review; do not install into main VS or push.
- (Historical; Phase 4a was implemented, see above.) After Phase 3 commit, begin Phase 4a capture only: external net48 lifecycle probe, bounded WAV/PCM statistics and hardware probe gated by VSCOPILOTCHATVOICE_CAPTURE_HW=1; no transcription/model work.
- Phase 2 real-reply reopen and live Concise/Detailed acceptance remain deferred to Phase 6. Phase 5 input modes, Phase 6 delivery and Phase 7 hardening remain future work.
- Phase status: 1 done/pushed; 2 shared extraction done with native/live-reply caveats; 3 automated Settings work complete pending manual gates; 4 paused; 5/6/7 not started for production behavior.

- Plan: immutable voice/default/rate/volume snapshot, distinct configured-speech protocol + unique Host API, actual external voice availability/selection at new prompt boundaries, explicit correlated failures/applied evidence, no missing/ambiguous fallback or midprompt/Windows mutation/default bleed into legacy.
- Existing signatures/legacywire/generation/pause-resume/epoch/offset/lifetime behavior preserved; real silent worker checks, no audible output/voice identifiers in summaries. Current store/toolbar/reader backend not wired; native/persistence gates unchanged.
- Owns only needed new shared/protocol/host/Reader-worker/test/Compile/route/manifest. No catalog/helper/parked/native/owner/doc/script/skill edits. Parent reconciles docs/artifacts after report and requests fresh bounded independent review. No installation/commit/push.
- Implemented snapshot/unique SpeakWithOptionsAsync, strict speak-options/applied/query framing; worker retires old prompt and checks actual enabled unique voice/getters before current progress, legacy restores initial defaults. No current consumers. Final no-deploy build/options422 pass; settings child File.Replace270 fails unchanged, twelve other preserved routes pass once. Initial fixture fixed first-frame vs current-generation assumption; no production retries. Packaged/tested ReaderSHA361F7F452F805C00E4B1DFA42794D9E4A2250267A05E858CDE9871EE6F33E773; helper compared bin, not installed.

## Working tree

Uncommitted native/storage/capability/history source plus parent documentation/helper remain intentional. Last observed changes include README; docs CODE_SUMMARY/DESIGN_DECISIONS/IMPLEMENTATION_PLAN/KEY_FLOWS/PROJECT_STATE/ROADMAP/SCRIPTS; Reader entrypoint/csproj; VSIX owner/toolwindow/csproj/manifest; harness/playback/native/settings/capability/history tests/csproj; shared identity/storage/capability/query/catalog/ReaderBlockValidation and ReaderDocument; Reader discovery; NativeReaderPreview/NativeReaderView/ReaderFrameLifecycle; scripts\agent\Test-VsPackageActivity.ps1. Speech-option 0.5.4 is verified and reviewed. Never stage docs\history-of-astronomy.md, personal settings, reply/audio, models, proof logs/artifacts or secrets.

## Resume safely

- Read README, this state, IMPLEMENTATION_PLAN section6, DESIGN_DECISIONS, CODE_SUMMARY, ROADMAP and instructions. Historical detail lives in plan/decision docs; state above is authoritative.
- Graph-first wrapper remains registered. Graph lacks newer worker/native/settings/history symbols and has stale extracted-model ReaderPrototype locations. State gap then use current source; do not read graph wholesale/regenerate speculatively. VSIX history lookup found only unrelated cleanup queue, no history prior art. Feature/domain checklists absent at last check.
- No live VS/UI action this continuation. All task Exp were closed; main35204/skills33164 remain protected. Reidentify processes/HWNDs/installed directory before any future action. Never reuse retired Exp9776/worker40820/HWNDs/instance tuple. Close only owned Exp gracefully with CloseMainWindow/wait.
- Install only reviewed reliable candidate using VSIXInstaller /quiet /rootSuffix:Exp /instanceIds:063a2394, never /shutdownprocesses; then devenv /RootSuffix Exp /UpdateConfiguration and fresh Exp/dedicatedLog. No current aggregate candidate is accepted; no main/automatic deployment.
- Clear DOTNET_ROOT; build with `& 'C:\Program Files\Microsoft Visual Studio\18\Insiders\MSBuild\Current\Bin\MSBuild.exe' .\VsCopilotChatVoice.slnx /restore /m /v:m /nologo /p:Configuration=Debug /p:DeployExtension=false`. Run all fourteen current README routes serial/isolated; record parked failures and continue others without retry-to-green. Do not build concurrently with preference/process probes.
- Before approved commit: README/manual staged review; UTF8Encoding($false) message file with required Co-authored-by trailer, git commit -F, no push. Avoid sweeping unaccepted gates into a checkpoint.
- VoiceType local7c0b6f8 comparison remains read-only, no tracked LICENSE/NOTICE/COPYING found; permission is parked before copying, no runtime parity claim. Hardware/model provisioning/manual native layout/theme/focus cases remain for user return.
- Normal TTS on, autoTTS/push off; ready-handoff script/Windows default voice. No cursor/screenshot/pending speech. Skills repo/installed skills untouched. No new reusable mechanical script worth saving; existing helper/SCRIPTS date2026-11-21.
