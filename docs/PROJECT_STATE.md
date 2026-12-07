# Project state

## Current handoff: 0.5.129 Exp acceptance (2026-12-07)

- Reader startup and consecutive-turn admission repairs are built and installed only in Exp. Native response-header recognition arms a fully exposed empty first turn before row recreation; confirmed completion renews a complete logical append fence for subsequent turns. Changed old history remains refused, never rebased. Speech/capture/transcription remain external.
- Visual Studio MSBuild solution and IDE extension builds pass with deployment disabled and existing warnings. Seven focused routes pass 1,409 assertions: chat-monitor 507, actual-DLL startup 458, monitor-stream 35, playback 247, delivery 40, reply-blocks 16, reply-stream 106; all seven were rerun successfully after manual pre-commit review, without rebuilding frozen binaries. Frozen 0.5.128 fails the corrected second-turn fixture. Strict 20-runtime-file package checks pass. A previously reproduced broad native-suite passive-Speaker failure remains separate and was not rerun or repaired.
- Official Exp uninstall/install/configuration exited zero. Exp PID 64248 runs 0.5.129 with private temporary preferences and capture disabled; installed extension/Reader hashes match the frozen package. The installed Reader executable is under the extension's Reader subfolder, not its root. Preserve repository-root bin\0.5.129 and all earlier same-build binaries/PDBs; any further runtime change requires a new version.
- Live three-turn acceptance used one uninterrupted chat/list/session. First 43-character reply finished speech at 18:04:53; second 42-character reply at 18:05:39. The third contains 839 words, two body parts and one tool part, with native completed length 5,883 characters. One 13-block stream started at 18:06:58, retained its prefix across the tool/no-growth gap and finished the same stream at 42 blocks at 18:07:57 without whole-reply redelivery. The transcript has the opening once and the expected ending.
- The user intentionally stopped long playback at 18:10:04; Stop was acknowledged. Full long-answer speech completion and live identical-reply acceptance remain unverified. The user subsequently reported missing auto-scroll. Read-only UI inspection shows Follow speech / Stopped. Follow suspended. Existing wheel/scrollbar browsing suspends Follow; refresh still scrolls to the highlighted word when following. Which action suspended it is unproven; no scroll fix, restart or setting change was made.
- Package activity check: 729 source entries, zero errors. Both protected shared preference hashes remain unchanged. Main PID 61792 remains responsive and running 0.5.123, with no main installation/restart or debugger attachment. Exp remains open with its attached lifecycle monitor; reply watchers and the playback-log wait have ended, and cursors are restored.

## Changed files and boundaries

- Runtime/version: Directory.Build.props; native VSIX manifest; Shared\ChatTranscriptAnalyzer.cs; ChatTranscriptReader.cs; ReplyMonitor.cs.
- Regression coverage: ChatMonitorRegressionTests.cs; ChatTranscriptReaderRegressionTests.cs; NativeReaderRegressionTests.cs; earlier ReaderRegressionTests.cs edits remain.
- Documentation: README.md; CODE_SUMMARY.md; DESIGN_DECISIONS.md; KEY_FLOWS.md; SCRIPTS.md; this state snapshot. No runtime rebuild is needed for the latest documentation-only updates.
- Preserve pre-existing modified scripts\agent\Install-MainVsix.ps1 and untracked scripts\Update-MainVsix.ps1; both are excluded from the commit. The user approved committing and pushing the reviewed Reader repair with remaining live acceptance limits documented. No rollback, settings deletion or toolkit/skill edit was performed.
- The supervising watcher detected the earlier agent completion correctly; the supervisor missed retrieving/reporting it. No watcher repair/logging change was implemented. Graph lookup for ReplyMonitor was stale; native Reader view symbols resolve, but graph line offsets lag current source. No graph/tooling repair.

## Next checks

- Re-enable Follow explicitly if the user wants it, without restarting speech. If auto-scroll still fails with Follow enabled, reproduce and investigate that separate behavior before changing code.
- Short controlled live identical-reply and optional full long-playback acceptance remain pending; do not resume the intentionally stopped long guide automatically.
- Any further Exp replacement/restart or main installation needs explicit approval. Review README and the intended worktree scope before any separately approved commit.
