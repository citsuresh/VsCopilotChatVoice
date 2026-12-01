# Project state

## Current focus: automatic reply detection latency (2026-12-01)

- User approved commit and push. Pre-commit manual review is complete; the initial actual-DLL playback failure exposed direct VS Shell logging
  in the reusable controller. Diagnostics now use the existing package-owned speech logger; no speech behavior/ownership change or copied dependency.
  Fresh no-deploy solution Rebuild (`.n101-c1644`), IDE build and strict 20-runtime-file 0.5.101 package verification pass. Thirteen targeted routes
  pass 2,548 assertions: monitor 162, blocks 16, stream 98, queue 533, automatic 220, playback 247, delivery 40, explicit ingress 485, binding 67,
  subscription 29, model 379, synthetic capture 251 and payload-guard fixtures 21. Reply-wait synthetic checks pass 12 assertions; fallback block
  self-test passes 12 checks; script parsing passes. Existing compiler/analyzer warnings remain. No further introduced review blocker was found.
  Exp remains on `.n101-pg1621`, not the logging-only pre-commit correction; no restart, main installation, speech trigger or preference edit.
  Stage only reviewed source/tests/scripts/docs, excluding `.diag-readaloud-20261201` and ignored build outputs. Next: approved commit/push and
  verify the remote commit identity. Startup/headerless detection and cross-path/repeated-text identity limitations remain explicitly open.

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
