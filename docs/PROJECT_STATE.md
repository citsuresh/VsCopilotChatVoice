# Project state

## Current focus: reviewed 0.5.100 preview (2026-11-30)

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
