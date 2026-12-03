# Project state

## Current handoff: 0.5.116 Exp deployment (2026-12-03)

- Append results carry an explicit `MutationAttempted` fact. Only failed results proven to be pre-write remain eligible for bounded automatic retry; any attempted failed result is classified as `InsertUncertain`, reconciled once and never blindly retried.
- Focused policy, adapter and coordinator probes pass 203, 635 and 492 assertions. InputController and VisualStudio builds pass.
- Versioned build `bin\\0.5.116` passed strict VSIX verification and was deployed only to `18.0_063a2394Exp`. Fresh Exp PID 72588 is responsive, runs with `/RootSuffix Exp`, and the activity log records `VsCopilotChatVoice` initialization. Main Visual Studio remains untouched. No commit or push.

## Current handoff: 0.5.111 Debug Exp native-reader deployment (2026-12-03)

- The 0.5.110 Exp deployment used a Release VSIX and launched without `VSCOPILOTCHATVOICE_READER_PREVIEW=1`, so the old fallback appeared. The legacy Speak/Cancel reader control is now removed; the Tool Window uses the current native reader only and fails explicitly when the gate is disabled.
- Debug 0.5.111 passes the strict 20-file VSIX guard; Exp uninstall/install/UpdateConfiguration each returned exit code 0. Fresh Exp PID 8360 is responsive and was launched with `/RootSuffix Exp` plus `VSCOPILOTCHATVOICE_READER_PREVIEW=1`. Main Visual Studio remains untouched. No commit or push.

## Current handoff: 0.5.110 bounded automatic recovery retries (2026-12-04)

- Initial insertion now suppresses immediate recovery and allows two asynchronous retries for safe pre-mutation transient UIA failures. Uncertain writes, possible draft mutation, changed identity/revision and other non-transient outcomes still go directly to recovery.
- Automatic success clears the same ChatCommitSession recovery state used by manual **Try inserting again**, so the recovery form closes after a successful retry.
- Recovery is now positioned near the lower-right of the originating Visual Studio window, clamped to the monitor work area, with centered fallback when the target rectangle is unavailable.
- InputController and Reader.Tests builds pass; the focused regression executable passes 320 playback/state assertions, 7 live progress mappings and speech-output suppression. Strict 20-file VSIX verification passes for 0.5.110; Exp uninstall/install/UpdateConfiguration each returned exit code 0. Fresh Exp PID 77716 is responsive and loads the package from `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_063a2394Exp\Extensions\wufroc3s.r20`. Main Visual Studio was not changed. No commit or push.

## Current handoff: 0.5.109 Exp recovery-button correction (2026-12-03)

- 0.5.108 exposed the asynchronous retry path but left **Try inserting again** disabled because the presenter tested only the old synchronous callback. The condition now enables the action when either callback is available.
- Version bumped to 0.5.109; strict 20-file VSIX verification passes. Exp uninstall/install/UpdateConfiguration each returned exit code 0, and a fresh `RootSuffix Exp` instance is responsive with the 0.5.109 extension installed under `18.0_063a2394Exp`.
- Main Visual Studio remains unchanged. No commit or push. Live recovery retry behavior is now ready for testing in the fresh Exp instance.

## Current handoff: bounded asynchronous insertion recovery retry (2026-12-03)

- Recovery retry no longer blocks the WinForms form. It runs through an async callback with a 15-second deadline, linked cancellation, attempt identity invalidation and a mutation-admission gate that rejects late UIA completion.
- UiaRealTree now searches for the composer input first and scopes optional button discovery to the composer ancestor; insertion-only retry no longer requires traversal of the dynamic Copilot results ListView.
- Added async retry regressions for superseded/stale mutation prevention, successful single insertion and recovery-action restoration; existing recreated-observation tests remain green. InputController and Reader.Tests builds pass; the focused regression executable passes.
- Changed: OriginRecoveryPresenter.cs; CaptureInsertionHost.cs; InsertionCoordinator.cs; UiaChatProvider.cs; UiaRealPlatform.cs; InputInsertionCoordinatorRegressionTests.cs; README.md; DESIGN_DECISIONS.md. No commit, push, VSIX build, installation or unrelated cleanup was performed. Live UIA validation while Copilot is actively responding remains a limitation.

## Current handoff: 0.5.107 fast-reply admission audit and verification (2026-12-03)

- Completed-reply admission now accepts a fresh turn/body when the transient responding state was missed. The initial post-idle path also accepts a new completion footer after identity-validated logical question/body append. This preserves startup baseline, stable completion, target validation and no-replay protections.
- Independent audit found one edge: an identical fast reply could remain suppressed by the startup text identity when no intermediate LaterTurns snapshot was observed. Added explicit ReplyCompletionTracker.BeginNewTurn() on confirmed turn transition; regression coverage verifies the identical reply is offered once.
- 0.5.107 native MSBuild succeeds with14 existing warnings and the focused regression executable passes320 playback/state assertions,7 live-progress mappings and speech-output suppression. Runtime deployment and audible acceptance remain pending; frozen0.5.106 output is untouched.
- Changed for107: Directory.Build.props; extension manifest; ReplyMonitor.cs; ReplyCompletionTracker.cs; CompletedReplyAdmissionPolicy.cs; visual-studio/test project wiring; ChatMonitorRegressionTests.cs; README. No commit/push or deployment has been performed for107. Graph lookup was unavailable due the known duplicate SpeechOptionsSnapshot key; direct-source review was used.

## Prior handoff: 0.5.106 section timestamps; main redeployment approved (2026-12-02)

- Implemented the requested per-section receipt timestamps instead of the header timestamp, in11-DIP italic theme-aware text. Initial blocks use CapturedReply's instant; registry appends retain one locally captured UTC instant per accepted batch via ReceivedReplyBlock. Native playback forwards those unchanged to visual-only metadata paragraphs outside speech/navigation Segments. Queue delay/recreation must not change arrival times. Ctrl+A selects all displayed sections/timestamps; in-memory plain-text/RTF tests confirm copying without touching the actual clipboard. Extension version stays in the header.
- Native solution/test MSBuild and IDE extension builds pass. Final targeted checks pass1,449 assertions: streaming106, native Reader1,008, accessibility88, playback247. Published105's26 symbol receipt hashes still match; candidate output is bin\0.5.106. No production rebuild of105. Current main is36616/start23:28:41.101, installed105. An intermediate process probe reported Responding=false; recheck saved-work/ROT responsiveness before any close.
- User explicitly requests changes/redeployment to THIS VS and says Exp testing is not required this time. Scoped106 waiver: no Exp installation/launch. Strict20-payload verification/publication passes: frozen VSIX2,047,540bytes, SHA256 `E08E4D6D4E5C86D6005160D02446BA7043FEE6A4AFA0ED0EBA3137E9A0D1C98C`, all26 binary/PDB receipt entries verified. Do not rebuild106. Full main dry-run confirms responsive exact main36616/start23:28:41.101, saved expected solution and zero unsaved documents; intermediate false responsiveness was not persistent.
- **Main installation verified (2026-12-03):** Exp testing remains waived for106; no Exp installation/launch was performed. Worker62008 closed main36616 cleanly, but its uninstall step returned VSIXInstaller exit2004 before install, so that worker receipt is not a successful end-to-end deployment. A later state check confirms the frozen0.5.106 VSIX is installed at `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_063a2394\Extensions\ipefhqaz.xzq`; the package guard passes all20 runtime payloads, and installed `VsCopilotChatVoice.VisualStudio.dll` and `VsCopilotChatVoice.Reader.exe` hashes match the package. Current main VS PID55452, started09:59:26.491, is responsive. Runtime timestamp/speech/copy behavior remains for user acceptance; no commit/push, replay fix or live106 acceptance is claimed.
- Changed for106: Directory.Build.props; manifest; Shared\ReplyStream.cs; NativeReaderView.cs; NativeReplyPlayback.cs; streaming/native Reader/accessibility regressions; README and related architecture/decision/flow/state docs. Existing dirty105/earlier work and safety stashes remain. Graph lookup failed with duplicate SpeechOptionsSnapshot key; direct-source fallback used, no graph/tooling changes. No reusable script authored in this implementation.

## Current handoff: 0.5.105 installed and verified; live acceptance pending (2026-12-02)

- Post-reopen verification succeeds: worker exit.json reports0; official uninstall113916/install71700/UpdateConfiguration75216 each exit0. Main86548 closes gracefully with zero unsaved documents; solution reopens as responsive36616/start23:28:41.101. Fresh strict build/package and installed comparisons confirm0.5.105/all20 payloads; package hash unchanged. Installed folder: `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_063a2394\Extensions\yfco1f0z.c1a`. Private post-reopen-installed-verification.json is beside the worker result/exit receipts. No error log. This supersedes pending handoff status below; no reinstall/rebuild is needed.
- User additionally clarifies that the latest continuation played only the second paragraph, without replaying the first. Accept that individual continuation and automatic opening, not exhaustive no-replay behavior. Receipt timestamp confirmation and attribution of the earlier intermittent replay remain pending. Exact same-build binaries/PDBs remain preserved under bin\0.5.105; remote debugger stays detached, no commit/push. Current verification changes are documentation only; do not rebuild frozen outputs.
- User retest23:34: automatic opening works; second part once repeats first+second, then a later reply does not repeat. Keep intermittent no-replay acceptance open. Source-only lead: ReplyMonitor.Streamed calls EndStream after20s no growth with responding!=true; EndStream clears streamId/streamSent without retiring sawNewTurn/sawResponding, allowing a later same-turn stream or whole-reply fallback to replay the prefix. This is a confirmed reachable source path, not established attribution to the user's occurrence. Ask whether the repeating case had a long inter-part/tool pause; no live logs or synthetic reproduction yet. Registry graph has no ReplyMonitor symbol, so direct-source fallback was used. No production changes, build, deployment or new speech action.

- Final native/IDE builds pass. All targeted routes pass3,433 assertions (monitor228, blocks16, streaming98, history657, native Reader991, accessibility87, Settings1,304, publication14, activity privacy38). The earlier Settings constructor fixture failure is fixed and its route passes. Strict20-payload verification passes; published VSIX is `bin\0.5.105\VsCopilotChatVoice.0.5.105.vsix`,2,046,516bytes, SHA256 `C7CD21D608E1E5D828271F9EFC64E6C91063CBB720B16817EB99609F70CD0E86`. All26 binary/PDB hash receipts and eight product symbol pairs are verified. Do not rebuild this folder.
- Exp gate passes: official uninstall114812/install57660/UpdateConfiguration112864 each exit0; all20 installed payloads match. Isolated Exp3756 starts responsive at23:11:41.088, capture/insertion disabled, no controller/watcher and fresh default-Speaker-Off private preferences. User confirms both version headers; UIA independently confirms Settings0.5.105. Zero-unsaved graceful exit is verified; closed log has27 package entries/zero errors, zero owned product children remain and all31 protected main/preference hashes match. Private installed/session/startup/exit receipts are under `%TEMP%\vcv-upgrade-0.5.105-20261202`; closed activity log is `%TEMP%\vcv-session-20261202-231141\exp-activity.xml`.
- Reader receipt-label probes were inconclusive with Settings active; no fixture/clipboard/Send/recording/speech was used. UI focus-handback rejected an unsupported ad-hoc parameter; the owned indicator was explicitly cleared and cursors restored. Do not rerun that block. These checks do not close timestamp/first-reply/no-replay listening acceptance.
- Approved independent handoff is LAUNCHED and readiness verified: worker105780/start23:19:40.473, detached shell `main-upgrade-05105-worker`, exact main86548/start21:22:56.044,90-second countdown after saved-work/package preflight. It uses existing Install-MainVsix through private `worker.ps1`; launch/result/exit/event receipts and transcript are under `%TEMP%\vcv-main-upgrade-0.5.105-20261202`. Initial detached inline attempt exited before creating receipts or closing main; cause unconfirmed, replaced by this instrumented standalone invocation. No duplicate installer is running. After reopen, read result.json/exit.json/events.jsonl/main-upgrade.log (and error log if present), require three official exit0 steps,20 installed matching payloads and responsive reopen; independently reverify before claiming success. Main remains0.5.103 until completion; debugger remains detached. User should resume with continue. First-reply/no-replay listening acceptance stays open.

- Implemented watcher-inspired repairs without copying the permissive orchestration admission rules: independent responding observation with bounded retries, stale/empty-peer rediscovery, bounded aggregate tail extraction and tool-aware body classification. Activity/admission/extraction diagnostics remain content-free; startup, per-snapshot freshness, completion and no-replay guards are retained. The local failing pipeline stage is still unproven; all user-observed misses leave Reader showing older text, not an established TTS failure.
- The user requests versioned VSIX names and one build folder per version to preserve exact same-build symbols. `Directory.Build.props` defaults all projects to absolute `bin\0.5.105\`; the VSIX is `VsCopilotChatVoice.0.5.105.vsix`. Preserve all product DLL/EXE/PDBs there, never reconstruct matching symbols from the version number or rebuild a published folder. The existing publisher now supports versioned/same-folder publication while preserving legacy defaults; isolated publication regressions were added.
- Publication regressions initially exposed a missing framework assembly load in the new test; the corrected fixture passes14 assertions. No new dependency installation. Main installation/restart is now verified above; no automated recording/speech, commit or push was performed during verification.
- Added the subsequently requested Reader receipt timestamp and installed-version header to this same105 package. Immutable `CapturedReply.ReceivedAtUtc` records local capture/import, not playback; native views format the original local date/time/offset and preserve it across append/playback/recreation. `ExtensionVersion` shares the installed-version display with Settings. Header/model/accessibility and the corrected six-argument Settings reflection fixtures all pass in the final totals above. No runtime/personal settings were changed.
- An earlier read-only main dry-run refused an ISO start string because the existing helper requires `yyyy-MM-dd HH:mm:ss.fff`; this was an invocation-format mistake, not an actual process change or exit. Correct-format preflight subsequently passes; recheck it immediately before the independent handoff.
- Changed for105: Directory.Build.props; ReplyMonitor/ChatTranscriptReader; extension project/manifest; peer regressions; publication helper and its new PowerShell tests; activity-log helper/tests; README, contributor instructions and directly related memory/script-index docs. Earlier dirty103/104 changes and both safety stashes remain intact.

## Current handoff: 0.5.104 restored; debugging deferred (2026-12-02)

- Preserved the complete 0.5.104 tracked/untracked snapshot in a retained safety stash and verified private copies of its VSIX/DLL/PDB. Temporarily reconstructed 0.5.103 by removing only the Settings header/assertions and version bump; native MSBuild passed, but the rebuilt DLL and PE debug identity did not match the installed 0.5.103 DLL. No mismatched symbols were loaded. Do not retry those symbols or infer a read-aloud cause from the mismatch.
- On request, detached only remote Main VS PID27860 through local debugger VS86548; both detach and subsequent status report Design mode. No Stop Debugging/termination, pause, function evaluation, deployment, microphone or speech was performed. The user will install the final candidate before another separately controlled debugging session; no automatic reattachment.
- Restored all five reconstruction-edited files from the exact safety snapshot and verified the complete tracked worktree and untracked diagnostic script against it. Both existing stashes remain. Active source/package is again 0.5.104, including the 0.5.103 startup fixes and Settings version header. Fresh absolute-root-bin native MSBuild Rebuild and IDE project build pass; strict guard verifies all 20 payloads in the 2,041,401-byte VSIX. Targeted checks pass: monitor210, blocks16, streaming98, actual-DLL Settings1,304 (1,628 total). An earlier reconstruction command accidentally selected the playback fallback for the first three routes; its output is not counted as monitor/block/stream coverage. The correctly selected routes above supersede it.
- Keep the final same-build DLL/PDB/VSIX together on the debugger client; the PDB need not be deployed remotely. Native Exp visual acceptance and first-reply/no-replay listening acceptance remain pending. No confirmed long-conversation miss fix, commit or push. Changed sources/tests remain those listed below; this handoff additionally updates README and PROJECT_STATE. Review the intended commit scope with the user before committing.

## Current implementation: Settings version display (2026-12-02)

- User says proceed after main0.5.103 upgrade verification. Added the requested installed-version display to the top of
  SettingsView: fixed wrapping accessible header outside the scroll area, no tab stop. Uses the loaded extension assembly's
  generated informational version without build metadata, not CLR AssemblyVersion, checkout files or a hardcoded label.
  Missing metadata throws explicitly. Package/file version bumped to0.5.104; identity and CLR version unchanged.
- Existing actual-DLL Settings tab-order regression now checks exact version against file version, accessibility identity/text,
  fixed header/form/footer rows, wrapping and nonfocusability, alongside the existing isolated preference/navigation checks.
	Direct-bin Visual Studio MSBuild and IDE project build pass; existing unrelated warnings remain. Actual-DLL Settings
  probe passes 1,304 assertions with isolated preferences and no audio. Strict 20-payload package guard passes for0.5.104,
  2,041,401 bytes; SHA256 5F3163567B123DD3900FA01673B1418DB68165642E68F086ED9891804730D0B6.
  Native Exp visual acceptance remains pending. No new deployment/restart, settings change, speech, microphone, commit or push.
- Source changes: SettingsView.cs, extension project/manifest; SettingsRegressionTests.cs. Related README/CODE_SUMMARY/state
  updated. Normal installed0.5.103 remains unchanged. First-reply listening test and remote long-chat diagnosis remain pending.

## Post-restart verification (2026-12-02)

- Main 0.5.103 upgrade is verified, superseding pending/running statements below. Independent result: zero unsaved documents,
  old VS88896 gracefully exits; official uninstall/install/UpdateConfiguration each exit zero; solution reopens responsive as
  VS86548, start 2026-12-02 21:22:56.044. Fresh verification matches all 20 installed payload hashes and version0.5.103.
  Installed folder: %LOCALAPPDATA%\Microsoft\VisualStudio\18.0_063a2394\Extensions\mlhejl3c.xuq.
  Metadata returns Ok with one Observed/trusted/writable chat, responding during the check. Live Speaker enabled/On.
  The independent wrapper exit.json has ExitCode=null; do not cite it as process exit0. Explicit official-step receipts,
  result.json and fresh installed verification establish upgrade success. First-reply/no-replay audible acceptance is pending.
- User reports an agent on another machine with its latest version also misses replies during long conversations, with missing
  assistant headers suspected. Exact remote installed version/logs remain unverified. Distinguish long-chat extraction/freshness
  failures from the initial-turn startup defect; request content-free per-reply diagnostics before claiming a root cause/fix.
- Next: user confirms whether this fresh reply is read once without replay. Settings extension-version display remains requested
  for the subsequent version, not implemented in 0.5.103. No microphone, settings change, new deployment, commit or push here.

## Current focus: first-reply startup admission; transcription duplication parked (2026-12-02)

- Latest user request at 21:11:45: resume the approved main extension upgrade, then continue testing. The initial local
  read-only diagnosis is recorded below; its pause is now lifted. Launch the independent verified 0.5.103 handoff and inspect
  its private result after restart; do not claim installed/runtime acceptance before that result. Before handoff, VS88896 runs
  0.5.100, not 0.5.103. Read-only metadata finds one Observed/trusted/writable chat, responding during this investigation.
  Two speech-worker processes exist (possibly active plus spare); their presence alone is not duplicate playback proof.
  The registered ReplyMonitor graph lookup again returns symbol not found; direct source/log fallback is in use.
	The independent handoff is now LAUNCHED and readiness verified: worker29796, detached shell main-upgrade-05103,
  exact main target88896/start2026-11-30 20:34:16.325, 90-second graceful-close countdown after successful preflight.
  It survives this chat/VS exit. Installation is not yet complete at this checkpoint. Check launch.json, result.json,
  exit.json, main-upgrade.log and main-upgrade.error.log in the private directory below; verify all three official exit codes,
  20 installed payload hashes and reopened PID/responsiveness before claiming upgrade success. Then test first-reply/no-replay
  behavior with the user; the separate Settings version-display request remains queued for the subsequent version.
  The live toolbar is enabled/On, and both saved global/solution Speaker flags are true. The default on-disk normal ActivityLog
  checked has zero VsCopilotChatVoice entries, so it cannot attribute a missed reply; do not infer a healthy monitor from that.
  Last owner-correlated capture is generation26 Complete/Succeeded at 17:13:40, not a proven current capture suppression.
  Read-only default-device audio sampling finds worker29904 inactive, 100% session volume and unmuted; worker106244 is not
  observed on that device. This is not proof of speech, device routing, pool failure or the intermittent cause.
	Both read-only UIA Reader status/counter probes return window-not-responding; their playback values remain unknown.
  A transient UI-thread stall is another lead (the monitor uses a UI DispatcherTimer), not a proven missed-reply cause.
  User authorizes including an additional fix in the next version IF its cause is established; no new cause/fix is confirmed.
  User also requests a copyable diagnostic prompt for Copilot on another machine; keep diagnosis read-only first and separate
  installed runtime/version evidence from checkout/offline-test claims. Ask before enabling logging, restart or reproduction.
- Next user-requested task, AFTER the main installation: show the installed extension version at the top of the Settings
  tool window. Do not hardcode the version or use the unchanged CLR AssemblyVersion (1.0.0.0); trace the existing package/file
  version source and Settings header through the registered graph first. Update README and relevant isolated regression checks,
  build and validate in Exp before any further main installation. This UI change is not in the 0.5.103 upgrade being handed off.
  After reopening VS, resume this chat with "continue"; the closing agent cannot automatically resume itself.
- User explicitly approves closing this normal VS88896 through an independent saved-work upgrade script, installing 0.5.103
  and reopening this solution. This supersedes the earlier do-not-close-main instruction. No commit/push approval.
  Main upgrade remains pending until its independent result confirms official steps, installed hashes and responsive reopen.
	Independent handoff receipt directory: %TEMP%\vcv-main-upgrade-0.5.103-20261202. Check launch.json,
  main-upgrade.log and result.json after restart before claiming success. No result file means completion is unverified;
  inspect the transcript for the actual failure rather than retrying blindly. The worker must survive this chat/VS exit.
  Existing Install-MainVsix now has optional CloseTargetProcessId/ExpectedStart/RestartSolution/HandoffDelaySeconds;
  Request-ExpExit gains an explicit MainInstance/ExpectedSolution mode while preserving default Exp-only behavior.
  Exact PID/start/executable/ROT solution, saved documents/solution and design mode are rechecked before graceful Quit;
  another main VS blocks installation. No save, kill, settings write or automatic fallback. WhatIf stops before countdown/exit.
  Parsing and real read-only preflight pass, including stale/default-main/missing/wrong-solution refusal tests.
- Exp0.5.103 replacement completed: official uninstall/install/configuration each exit zero; all 20 installed payload hashes
  match SHA256 B27ED273CEED683E020053F51BB950AE3DDB5271AE79BA468B1B0F5A85ED9CA4 (2,040,889 bytes).
  Old Exp47072/controller106604/pill73204 retire gracefully. New Exp106328 starts responsive at 20:53:15.347 with isolated
  Speaker/Send Off and no watcher. The user closes it and process exit is verified. A metadata EndOfStreamException and a
  package Metadata bridge failed: System.OperationCanceledException occur around shutdown; clean functional startup,
  actual logical-row eligibility, first-reply reading and no-replay acceptance are not established. Do not claim them passed.
  All 31 protected preference/normal-installation hashes match after Exp installation. Private receipts:
  %TEMP%\vcv-recovery-acceptance-20261202\upgrade-0.5.103-{deployment,installed,session}.json;
  log %TEMP%\vcv-session-20261202-205314\exp-activity.xml. No upgraded runtime receipt was written after the refused check.
- User will report transcription duplication if it recurs; no further recording or queue instrumentation is being pursued.
  User approved prioritizing missed first-reply automatic read-aloud. Traced the circular dependency between recognizing a
  newer user turn and already having a recognized assistant snapshot at headerless startup.
- Local 0.5.103 adds an idle-settled logical-item baseline and exposed preceding-question context. The first-turn path requires
  an unchanged complete old prefix and newly appended ordered question/header/body identities, retaining per-snapshot freshness,
  streaming, stable completion and policy guards. Unsupported/missing/duplicate/value identities, changed prefixes, non-idle
  startup and more than 512 logical rows keep the added path unavailable. Runtime eligibility on the real chat is not yet proved.
  Source changes: Shared/ChatTranscriptAnalyzer, VisualStudio/ChatTranscriptReader and ReplyMonitor; two monitor/extraction test
	files; extension project/manifest versions target 0.5.103 with unchanged identity/CLR version. Deployment receipts are above.
- Offline checks pass: monitor 210, blocks 16, streaming 98 assertions (324 total), plus Visual Studio MSBuild direct-bin and
  IDE workspace builds. Added an explicit OnTick UI-thread guard for the new logical-item reads. Existing unrelated warnings
	remain. Direct-bin 0.5.103 package verification passes exact entry/version/manifest/forbidden-reference checks and all
	20 runtime payload hashes. The 324 focused assertions pass again during deployment; runtime acceptance remains pending.
- Supplied a read-only cross-machine diagnosis prompt covering installed version, effective settings/gates, monitor/baseline/
  turn/body admission, Reader delivery, queue/capture/meeting suppression and worker progress. No remote evidence was collected;
	do not assume the startup defect explains every reported missed read-aloud. Exp is now installed 0.5.103 and closed.

- Reconciled the checklist against recorded implementation, test and user-confirmed live evidence through 0.5.102.
	Both derived dashboards report 110/137 complete (80%), 21 in progress, 3 blocked and 3 open.
  Speaker remembered-state is complete based on installed 0.5.45 Test13 PASS; controller launch moves from open to partial.
  Total item count stays 137; all three controlled hardware/dictation gates remain blocked.
  Generator completed; independent checks verify exact totals and all 137 source item texts in both outputs. `git diff --check` passes.
- Closed short-recording handling: owner-correlated diagnostics show five user-run 0.5-0.7-second captures at 16:41,
  all Cancelled/TooShort; the user confirms the notice appears and clears. Installed manifest is 0.5.100, not 0.5.102.
	One separate 2.6-second EmptyTranscript/NoRecognizedText is not a short-recording pass.
- Closed both Mic/pill amplitude items: the user confirms speech/silence response, idle reset after Stop and normal text insertion
  without Send. Owner-correlated generation14 at 16:47 records 10.4 seconds, logs insertion-complete and ends Complete/Succeeded.
  The existing installation reports 0.5.100. Other cancellation/disconnect/gesture and recording-safety acceptance remains separate.
- Closed saved mode/key with user-approved scope: Left Ctrl Toggle/Hold, Mic Hold and both mixed Toggle directions pass.
  Right Ctrl is unavailable on the test keyboard and explicitly untested, not passed; historical persistence/inheritance/Reset receipts
  are retained, not freshly rerun. Full gesture/hardware acceptance stays blocked.
  Existing 0.5.101 Exp PID5040 (17:00:11) was prepared with private preferences, Speaker Off, NoInsert and no watcher; no capture ran.
  It is now gracefully closed: zero unsaved documents, eight closed-log package entries/zero errors, no owned product children.
  Eight protected preference hashes and normal VS88896 identity/responsiveness remain unchanged. Seven exact owned temporary files and
  their empty fixture/diagnostic directories were removed. No temporary Exp/fixture is left active for this test.
- Closed scoped playback/recording hand-off on installed 0.5.100: the user confirms reading stops for Mic, stays silent while
  recording, inserts without Send and the interrupted reply remains stopped. Generation26 at 17:13 records 4.0 seconds,
  logs insertion-complete and ends Complete/Succeeded. Incoming-reply-during-capture, all timing/hardware and monitor reliability
	are not accepted by this case.
- User approved 0.5.102 Exp-only deployment for recovery retry. Official uninstall/install/UpdateConfiguration each exit zero;
  strict direct-bin package verification and all 20 installed payload hashes pass. VSIX SHA256 remains
  `5BDE5419F711BAA0DB55BF17A884163B7E4AEE48AB5022AE209986D5712F79BC` (2,037,305 bytes).
	Historical Exp PID47072 started `2026-12-02 17:26:57.069`, responsive with eight package startup entries/zero errors.
  Private fixture `%TEMP%\vcv-recovery-acceptance-20261202` holds settings, reader preference, protected-files CSV, deployment/
  installed-payload/session/runtime receipts; activity log `%TEMP%\vcv-session-20261202-172656\exp-activity.xml`.
	Speaker/Send Off, guarded insertion enabled, no watcher. Controller106604 attached after opening Chat; its installed executable
  hash matches the 0.5.102 build. The original eight-entry/zero-error receipt describes startup only.
  At 18:51 generation1 records 3.8 seconds, waits 60.1 seconds for the original foreground window and retains recovery.
  Prepare returned MetadataNoTarget/OriginUnavailable, so no original chat identity was frozen and Retry is disabled.
  A subsequent package error reports Capture input connection failed: System.IO.IOException (-2146232800).
	No assistant Retry, Copy or automatic transcript discard. At 19:11 the user approved closing this test recovery;
  after the Dismiss instruction, the controller-owned recovery window is verified absent. Retry acceptance remains incomplete.
  Eight protected preference and 23 normal-installation hashes remain unchanged; both VS instances remain responsive.
	That Exp and its controller/pill have now exited gracefully for the 0.5.103 upgrade. Retain private diagnostic receipts.
- User confirms speaking once but seeing duplicated recovery text; occasional triple transcription was also reported.
  One capture generation is logged. The UI assigns rather than appends final text; the underlying live cause is not established.
  A scoped UIA read returned the static Kept transcript label, not its value; do not treat its zero repetition count as evidence.
  User-approved silent synthetic comparison calls the existing built runner with the configured engine/model in place.
  All 12 cases recognize exact words: intentional once/twice/thrice speech, zero/two seconds of verified PCM trailing silence,
  normal/short-clip modes. Extra-copy cases: zero; no live reproduction or fix is claimed. Genuine repeats are preserved.
  The first fixture used a final SSML break that System.Speech omitted; the saved helper instead appends and verifies PCM silence.
  Synthetic WAVs/owned temporary directories are cleaned. Count-only receipt: active fixture's synthetic-repetition-results.json.
	Saved reusable scripts\agent\Test-TranscriptionRepetition.ps1; no production code/settings, microphone, audible playback,
	deployment or guard relaxation. User now approves preparation of one user-started, temporarily retained local test recording.
  Extended the same helper with Record/RecordingSeconds/ReportPath; default synthetic parameters/output remain unchanged.
  Record requires an interactive, non-redirected console and exact typed RECORD confirmation before microphone creation.
  Existing capture/ownership classes bound one clip; the same WAV feeds both runner modes, with exact owned-file cleanup.
	Parsing/parameter sets, Record WhatIf and noninteractive refusal pass without opening the microphone or creating audio directories.
  The approved user-started test then records 9.2 seconds. Console PID95952 exits zero; the recording-comparison monitor is
  completed/read, not still running. Both modes return 29 characters with one expected marker occurrence; neither matches
  the scripted phrase exactly. No whole-phrase duplicate/triple reproduction, identical-wording proof or transcription fix is claimed.
  Owned run: active fixture's record-46e64f45dd9c4d65927b3fc0b3d2199a. launch.json pins PID/start/script hash;
  results.json holds two count-only rows. No error.json was created. Exact console identity is exited, WAV/audio directories
  are absent and all 31 protected file hashes still match. No transcript/audio is retained, no application code/deployment changed.
  Next useful diagnostic: content-free stage comparisons in the normal dictation/recovery path to locate a future intermittent
  repeat; no new instrumentation or further recording has been authorized by this completed single-clip comparison.
  Separately establish metadata binding before another recovery retry attempt. If interrupted, inspect/clean only owned audio paths.
- Followed the user's duplicate-thread/queued-audio hypothesis through Start admission, recording, final runner and recovery.
  Start requires no active request and a newer generation; recording operations reject reuse, and their final callback calls
  the engine once. Parallel stdout/stderr drain tasks read one engine process, not additional transcription submissions.
  Recovery retention and presentation assign the supplied final text rather than concatenate copies.
  The affected generation1 explicitly logged livePreview=False: preview/final overlap cannot explain that capture.
  A separate preview Stop timeout can permit overlap while its worker retires; it is not established as this bug's cause.
  No duplicate final submission was found in the inspected source path; this does not exclude intermittent races or audio/engine
  repetition. Standalone comparisons run the two modes sequentially and bypass controller request admission, so do not clear
  the normal queue. Proposed next step is content-free per-request capture/final-engine/recovery correlation, not repeat stripping.
  No production instrumentation, further recording, deployment or acceptance closure in this source-audit step.
- Updated recovery/Send, Settings/pill styling, ordered/streaming read-aloud and release-gate descriptions.
  Corrected the superseded packaging rule: external Controller/capture/NAudio/pill payloads are intentionally bundled;
  capture/transcription/speech remain external to devenv, with no bundled engine/model binaries.
- Headerless startup, repeated-text/cross-path replay, full hardware/safety, accessibility/theme/DPI, meeting audio and
	final release acceptance remain open. The assistant inspected user-run trials and performed the separately approved Exp-only
  installation/launch; no automated capture, new build, normal-instance restart/install or normal saved-preference change.
  Five scoped quick-win items are closed; recovery/startup deployment does not promote another item.
- Documentation changed: README, CODE_SUMMARY, DESIGN_DECISIONS, ROADMAP, FEATURE_CHECKLIST, both generated dashboards,
  this state file, KEY_FLOWS and SCRIPTS.
  Earlier uncommitted contributor-instruction and gitignore/build-cleanup documentation changes are preserved.
	The reusable silent repetition diagnostic is new; use the existing dashboard generator for checklist refreshes.
  No commit/push is authorized for this batch.

## Prior work: direct-bin builds and generated-output cleanup (2026-12-02)

- User requested cleanup of unnecessary generated folders and future builds directly to repository-root `bin`.
  Contributor instructions and README build/test examples now use an absolute `OutDir` targeting `bin`, without per-run output folders.
  Disposable test preferences belong in the OS temporary directory; real preferences and active runtimes remain protected.
- Fresh Visual Studio MSBuild Debug solution Rebuild directly into `bin` passes with deployment disabled; existing compiler/analyzer warnings remain.
  `bin\VsCopilotChatVoice.VisualStudio.vsix` is version 0.5.102, 2,037,305 bytes. Strict verification passes for all 20 runtime payload files.
  The documented direct-bin actual-DLL playback route passes 247 assertions. No installation, restart, microphone or user-input operation.
- Latest package-only extension/dependency Rebuild completed at 14:45 local directly into `bin`; strict verification again passes for 0.5.102 / 20 files.
  The ignored version note matches the new VSIX hash/time. No new regression execution for this package-only rebuild.
  Removed all 138 inspected old ignored repository-root build/test logs, preserving active VS logs and all files outside that scope.
- Removed 47 of 48 explicitly inspected obsolete directories, including the dated package output and both old `bin\wire*` folders.
  Windows denied deleting `VsCopilotChatVoice.Reader.exe` and `VsCopilotChatVoice.VisualStudio.dll` in `.n100-mw201`; that is the remaining cleanup blocker.
  Kept `.n101-pg1621` for the running Exp controller/pill, and `.n56-run120` / `.n99-retry-exp` for their isolated settings. No process was stopped.
- Pre-dashboard uncommitted changes: `.github\copilot-instructions.md`, `.gitignore`, README, this state file and the script-index verification date.
	No new cleanup/build script was added: the historical folders/logs are a one-off cleanup, and normal builds use the existing MSBuild command.
  No commit/push is authorized for this batch. Next cleanup requires Windows to release the two refused binaries; leave active runtime/settings alone.

## Historical verification: automatic reply detection latency (2026-12-01)

- User approved commit and push. Pre-commit manual review is complete; the initial actual-DLL playback failure exposed direct VS Shell logging
  in the reusable controller. Diagnostics now use the existing package-owned speech logger; no speech behavior/ownership change or copied dependency.
  Fresh no-deploy solution Rebuild (`.n101-c1644`), IDE build and strict 20-runtime-file 0.5.101 package verification pass. Thirteen targeted routes
  pass 2,548 assertions: monitor 162, blocks 16, stream 98, queue 533, automatic 220, playback 247, delivery 40, explicit ingress 485, binding 67,
  subscription 29, model 379, synthetic capture 251 and payload-guard fixtures 21. Reply-wait synthetic checks pass 12 assertions; fallback block
  self-test passes 12 checks; script parsing passes. Existing compiler/analyzer warnings remain. No further introduced review blocker was found.
  Exp remains on `.n101-pg1621`, not the logging-only pre-commit correction; no restart, main installation, speech trigger or preference edit.
	The approved commit/push completed as `0f941b6`; remote main/HEAD equality was independently verified before the later `b2c562f` recovery fix.
  Diagnostic/build outputs were excluded. Startup/headerless detection and cross-path/repeated-text identity limitations remain explicitly open.

### Earlier trial receipts (pending statements are historical; verification above supersedes them)

- Paragraph-gap correction is installed in Exp only as 0.5.101 (`.n101-pg1621`): streaming-only text retains body boundaries and closes an identified body
  immediately followed by an identified tool. The converter reports genuinely blank-line-completed blocks, and the opt-in planner can propose
  these before another readable block appears. Two-observation stability, frozen-body/new-turn admission, exact committed-prefix checking,
  canonical finalization and truncation reservation remain; ordinary completed-reply text/conversion is unchanged. Added regressions cover formatted
  tool-delimited bodies, header recovery, partial versus complete delimiters, candidate stability, changed tails, no replay and capacity.
  Fresh isolated no-deploy Visual Studio MSBuild solution Rebuild and strict package verification pass (20 runtime files / 2,037,305-byte VSIX).
	Added regressions now pass in the approved pre-commit sweep; the user confirmed shorter pauses and no repeats in the recorded live case below.
  Evidence: speech-end-to-next-dispatch gaps 5.119 s / 9.505 s, with unchanged body text held across following tool rows until the next body appeared.
  Startup/headerless first-reply detection is a separate unresolved issue.
- First 0.5.101 multipart log check: new turn 16:37:03.650, first body 24.739, stream Added 26.261, first speech progress 27.480 local.
  Body-to-admission 1.522 s; body-to-progress 2.741 s; new-turn-to-body 21.089 s is separate generation/tool/UI exposure time. Seven blocks /
  1,259 extracted characters finalized at 16:37:55.300; all seven speech generations completed by 16:38:10.573. Within-turn completion-to-dispatch
  gaps: 1,671 / 5 / 10 / 18 / 8 / 18 ms; completion-to-next-progress max 1.798 s (prior sample 5.578 / 10.031 s, different content).
  No package errors or stream mismatch/closure failure was recorded. Another stream was preceded by a distinct new turn at 16:38:24.387, not an
	unexplained replay. Logs support earlier release in this case, not a controlled benchmark or exact audible-start measurement. At 16:39 the user
  confirmed shorter pauses with no repeats. This case is live-accepted for the paragraph-gap improvement, not exhaustive acceptance or guaranteed
  seamless playback. Keep the current Exp trial; startup/headerless detection remains open. Regressions/manual review stay deferred until pre-commit.
  No runtime/code changes or regression execution during this check; nothing committed or pushed.
- Current runtime: Exp 111320 started at 16:34:27 local with external controller 112524 from `.n101-pg1621`, without `-AutoRead`.
  Official Exp uninstall/install/configuration each exited zero; installed extension/Reader/controller/PillHost hashes match 0.5.101.
  Startup: nine package entries, zero errors, monitor started; public metadata returns `Ok` and zero chat targets until Copilot Chat opens.
  Preflight: zero unsaved documents, public chat metadata idle, playback completed and no controller recovery window; old Exp 68620/controller 25448
  exited gracefully. The legacy PoC inspect pipe timed out; the separate public `--metadata-inspect` route succeeded. Both normal VS instances
  88896/36520 remain responsive with unchanged starts. No regression execution, speech/microphone trigger, preference edit, main install, commit or push.
- Previous runtime: Exp 68620 ran the approved sentence-streaming `.n100-ss1524` trial (frozen package 0.5.100) since 15:31:32 local, with external controller
  25448 and no UIA fallback watcher. Exp 33612/controller 110564 exited gracefully after saved-document/idle preflight. Fresh no-deploy solution
  Rebuild, strict 20-file package verification, official uninstall/install/configuration and installed-payload hash checks pass. Startup activity has
  ten package entries, zero errors and monitor started. Bridge responds with no chat target yet; normal VS instances were not replaced.
	The source manifest/package/file version was bumped to 0.5.101 as requested, retaining extension identity and CLR version; it is now installed above.
  No further regression execution, speech trigger, settings edit, commit or push occurred during that deployment.
- First sentence-trial attempt at 15:34 was blocked before delivery: startup baseline was headerless (`NoRetainedRows`), so no newer turn was
  confirmed despite responding at 15:34:06.253. A known assistant header/body appeared at 18.925/19.036, idle at 20.377 (242 extracted characters),
  but fail-closed new-turn gating prevented playback. No sentence speedup or audible success is established. The new reply is now cached; next:
  user submits another plain multi-sentence prompt without restarting/toggling, then inspect timings. Two metadata/capture connection IO errors
  preceded the attempt; cause/relation to extraction remains unproved. No relaxation or retry delivery was applied.
- The following multi-paragraph turn completed in logs: new turn 15:36:04.807, first body 24.820, streaming Added 28.585 (117 ms admission),
  first speech progress 29.445. Body-to-progress was 4.625 s (3.765 s before admission / 0.860 s afterward), versus 7.421 s for the earlier
  paragraph-mode sample. Different generated content/tool activity prevents a controlled speedup claim. Six blocks / 1,128 extracted characters
  finalized at 15:36:57.394; playback completed 15:37:17.256, with no recorded mismatch, incomplete closure or second admission for the turn.
	At 15:39 the user confirmed hearing all paragraphs with no repeats, but noticed pauses between some paragraphs. The two longest completion-to-next-
  progress gaps were 5.578 s / 10.031 s, with dispatch following additional body visibility; exact audible gap and safe-chunk availability are unmeasured.
  This supports complete repeat-free delivery in this case, not seamless playback. Startup/headerless turn detection still needs fixing; do not treat prompting
  twice as an acceptable workaround or bypass the fail-closed stale-reply guard.
- The user reported another failure. Logs show the new body at 14:02:10.284 local, fallback delivery at 14:02:39.428 and first speech progress at
  14:02:40.717, just after the report. Audible speech remains unconfirmed. The internal guard rejected a row cached before its body marker appeared.
- Local correction freezes fully identified row identities at the confirmed turn boundary instead of comparing adjacent polls. Every snapshot must
  contain only identified assistant bodies outside that baseline; old/mixed/unknown rows remain blocked even after a valid snapshot. Catalog
  duplicate protection is unchanged. Repeated-text delivery identity and cross-path deduplication are not solved by this change.
- Visual Studio test-project and extension-project builds pass. Fresh combined no-deploy solution Rebuild and strict 20-file package guard pass.
  Approved focused probes passed **251 capture / 155 monitor / 44 streaming assertions**, including staged markers,
  repeated stable polls, exactly-once completion, stale fallback, mixed/unknown rows and reset. No live speech, settings or preferences used by these probes.
- The correction is **installed in Exp only; one short-reply live retest passed**. User confirmed audible speech and faster response at 15:04 local.
  Internal monitor accepted the body at 15:03:58.101, observed idle at 58.326, delivered Added at 58.661 and first speech progress at 59.958:
  1.86 s after body visibility / 1.63 s after idle, compared with about 30 s before. The external watcher later returned Duplicate at 15:04:20.115;
  zero package errors. New-turn-to-body took 9.54 s, distinct from delivery/playback overhead. No precise audible-start timestamp is established.
  Next: additional user-driven live cases (long/multipart replies, stale virtualization, Speaker off/on); repeated-text delivery remains unresolved.
  User deferred further regression runs until pre-commit. Do not generalize this one short-reply success to exhaustive native acceptance.
- Replay follow-up: internal seven-block playback completed at 15:06:40.231; external watcher logged another seven-block Added at 15:06:56.371,
  with identical per-block character counts and no later internal new-turn event recorded. Internal random stream ID and external content-derived
  delivery ID bypass cross-path deduplication. Stopping the watcher mitigates this session only; `-AutoRead` can reintroduce it. No code change,
  restart, settings change or regression run was performed for this mitigation. Continue with the internal path only; user must re-enable Speaker if
  they turned it off. Longer-reply first-body-to-progress was 5.48 s, including 4.00 s before stream admission; do not reduce guards speculatively.
- Internal-only follow-up: user confirmed speech but reported delay. At 15:11:57.230 the new turn was observed; first body appeared at
  15:12:11.417, stream Added at 17.708 (23 ms admission), and first speech progress at 18.838. Body-to-admission was 6.291 s;
  admission-to-progress 1.130 s. Existing planner withholds the last readable block; punctuation alone cannot start streaming.
	User approved a guarded sentence-streaming implementation trial. It is now implemented locally: opt-in plain-prose sentence chunks in the converter,
  identical incremental/final planning, two-observation candidate-prefix stability in the monitor, and exact committed-block comparison. Structured or
  ambiguous text stays on block boundaries; final fragments remain held. Ordinary non-streamed conversion is unchanged. Sentence-heavy replies can
  hit the 60-block cap earlier and have more inter-command gaps; no onset improvement is claimed without a later measured trial.
	Visual Studio solution build passes. New sentence/prefix/formatting/capacity cases compile but were not executed as requested.
  The user subsequently approved Exp-only deployment/restart without `-AutoRead`; receipt is above.
  Next: open Copilot Chat, let baseline settle and request plain multi-sentence prose for live onset/replay checks. Sentence-trial speedup remains
  unmeasured; full verification/manual review remain pre-commit gates.
- Current changed surfaces: shared transcript analyzer/buffer, ReplyBlockConverter, ReplyStreamPlanner, ReplyMonitor, monitor/stream regressions,
  README, CODE_SUMMARY and DESIGN_DECISIONS.
  Earlier uncommitted adaptive-polling/speech diagnostics and deployment-script index updates are preserved. No commit/push or main deployment.
- Dedicated current log: `%TEMP%\vcv-session-20261201-163427\exp-activity.xml`; sentence-trial log: `%TEMP%\vcv-session-20261201-153132\exp-activity.xml`;
  prior baseline: `%TEMP%\vcv-session-20261201-150041\exp-activity.xml`.
  Historical fallback log: `%TEMP%\vcv-auto-read.log` (watcher remains stopped).
  Graph inventory did not contain the current monitor/buffer symbols; direct source fallback was used, without graph/toolkit changes.

## Prior reviewed preview baseline (2026-11-30; historical)

- 2026-12-01: mic startup limit raised 2 s -> 6 s (RDP mic first buffer 2.1-2.5 s); Dispose/retirement waits 10 s. Synthetic capture probe passes
  (251 assertions); installed into the Exp hive only and user-confirmed working over RDP (main instance not updated). Reader latency
  diagnosis pending a `devenv /Log` reproduction.

- Combined scope: ordered transcript recovery, recovery retry, pill picker/preview and live appearance transport, installed Debug self-enabling,
  package-managed controller lifecycle, main-instance helpers and complete controller/PillHost packaging. Preserve external speech/capture/transcription.
- Manual review found five introduced blockers, now fixed: implicit capture in no-mic launcher mode; package mode ignoring NoInsert; default-output
  PillHost resolution; stale asynchronous idle shutdown racing Start preparation; and focus loss restoring a cleared saved colour override.
  Adopted-controller ownership was reviewed and remains external; no new termination/restart policy was added.
- Version 0.5.100 retains extension identity and CLR assembly version. Ship Debug: Release compiles preview gates closed. Installed Debug self-enables
  unless explicitly opted out. Manifest targets amd64 VS [17.0,19.0), .NET Framework 4.8+. Legacy persistent environment opt-ins are optional.

## Verification

- Fresh combined no-deploy solution Rebuild: `.n99-c199`, `obj\commit199`; default-output VSIX Rebuild: `obj\commit199default`; IDE solution build passes.
- Final serial sweep: **27 routes / 10,583 assertions PASS**. Separate targeted validation includes 48 launcher-gate assertions and 248 capture assertions;
  the implementation pass reported 12 focused routes/guards / 7,183 assertions. Counts overlap; do not sum them as distinct coverage.
- New deterministic cases exercise suspended shutdown checks, real-server/fake Start preparation, explicit launcher modes, package insertion suppression,
  existing colour-override clearing and default/shared output packaging. No real microphone, draft mutation or Send was used.
- Strict package verification passes for **0.5.100 / 20 runtime files**; default-package PillHost executable/config/Pill.dll match their own project output.
  Existing compiler/analyzer warnings remain. These are offline checks, not native acceptance of every feature.

## Delivery and runtime boundaries

- User approved committing all reviewed source/tests/scripts/docs, pushing to main, then freshly rebuilding and publishing the VSIX to ignored bin for
  manual installation. No automatic installation, deployment, VS restart/close or main-instance settings change is authorized by that delivery request.
- The running Exp remains on live-tested **0.5.99 `.n99-wi197`**, not 0.5.100. Exp 43396 and normal VS 13576 / 114092 stayed responsive with original starts;
  protected shared preference hashes matched. No debugger, UI automation or activity watcher remains active from this task.
- Ordered recovery passed the reproduced native case: interleaved old/new row identities recovered; two progressively appended seven-block streams
  completed at 19:06:45 and 19:08:37 local; user confirmed multipart Reader capture. No stopped-stream/prefix-change failures or package errors occurred
  during that bounded watch. This is not exhaustive acceptance or a measured UI-to-audio latency guarantee.
- Live recovery retry/focus/keyboard, pill colour/transparency/reset/inheritance and the five new 0.5.100 fixes still need native acceptance.
  Close target VS instances before manual installation. Normal and experimental hives require separate installation selection.

## Changed surfaces and continuity

- Transcript analyzer/buffer, production WPF extractor, ReplyMonitor and monitor/stream/WPF regressions.
- Recovery commit/presenter/insertion/controller actions and associated tests; SettingsView/runtime/scoped settings and pill protocol/client/server/host.
- ControllerLifecycle, ControllerSupervisor, DebugInstanceGate/FeatureGates, capture-server admission and shutdown, projects/manifest and package guards.
- Main/Exp launch helpers, main install/environment/publish helpers, graceful Exp-exit helper, safe activity-log checker and launcher/log regressions.
- README, CODE_SUMMARY, KEY_FLOWS, append-only DESIGN_DECISIONS, SCRIPTS and USER_FINDINGS distinguish implemented, installed and pending capabilities.
- README records the repository-only deployment workflow: successful fresh combined build and package guard first, then approved Exp deployment/launch
  alongside isolated regressions; serialize conflicting tests. Passing tests remain required for acceptance. No deployment is part of this commit task.
- Registered graph lookups returned symbol-not-found for current symbols; source fallback was used. No graph/toolkit changes were made.
