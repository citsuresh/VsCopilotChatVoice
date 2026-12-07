# VsCopilotChatVoice

## 0.5.129 candidate - renew admission for consecutive native turns

- Source tracing confirms that the immediately recognized native header restricts the extracted tail to the latest turn (`later=0`). After completion, 0.5.128 retained a consumed turn proof instead of renewing its logical append fence, so the next question could not arm without an incidental list reset. The 0.5.129 candidate freezes complete logical identities at confirmed completion and requires the unchanged old prefix followed by a fresh ordered question/header. An entirely exposed empty native responding tail can establish the next turn before its references change. Active appended snapshots recheck that old prefix and ordered new-turn identities before streaming/delivery, not only at completion; changed history is refused, not rebased. Reads remain UI-thread-only, bounded logical-item reads with no added peer walks; first-turn pre-churn confirmation, fresh-body/stable-completion gates and external audio/preferences are preserved.
- Visual Studio MSBuild solution and IDE extension builds pass with deployment disabled and only existing analyzer/nullability warnings. Seven focused routes pass **1,409 assertions**: chat-monitor 507, actual-DLL startup 458, monitor-stream 35, playback 247, delivery 40, reply-blocks 16 and reply-stream 106. The corrected native fixture runs first/second/third replies in one unchanged list/session, exposes the real early header with `later=0` for every turn, recreates only each new tail before body arrival, covers identical second replies, and verifies once-only long/tool/multipart third completion. Shared checks refuse missing/stale/reordered/unrealized/oversized history, old headers/bodies, invalid renewal and reset; retained-prefix idle-gap checks remain passing. Frozen 0.5.128 fails the corrected fixture precisely at the second empty native turn. Strict 20-runtime-file package/hash and whitespace checks pass; all four recorded frozen128 artifact hashes are unchanged. The separate pre-existing broad native-suite passive-Speaker failure is not claimed fixed or rerun.
- Run the actual-DLL sequence check from the repository root: `bin\0.5.129\VsCopilotChatVoice.Reader.Tests.exe --reply-monitor-startup-probe C:\MyFiles\Git\VsCopilotChatVoice\bin\0.5.129\VsCopilotChatVoice.VisualStudio.dll`. Playback/delivery checks use absolute paths from the OS temporary directory with isolated fixture preferences.
- **Installed in Exp; three consecutive native turns pass admission/capture without a chat/list reset (2026-12-07).** Official Exp-only uninstall/install/configuration exited zero and installed extension/Reader hashes match the frozen package. In isolated audible Exp PID 64248, the first 43-character reply completed speech at 18:04:53 and the second 42-character reply at 18:05:39. The third reply contains 839 words, two body parts and one tool part; native extraction completed at 5,883 characters. It started one 13-block stream at 18:06:58, retained that prefix across the tool gap and the 20-second no-growth diagnostic, then finished the same stream at 42 blocks at 18:07:57 without whole-reply redelivery. Both subsequent turns used appended native empty-turn proof with `later=0`, and every completion renewed the logical fence. The transcript contains the opening once and the expected ending. The user intentionally stopped long playback at 18:10:04; Stop was acknowledged, so full long-answer speech completion is **not** claimed. Live identical-reply acceptance remains pending; offline coverage passes.
- Activity-log verification reports 729 package-source entries and zero errors; both protected shared preference hashes remain unchanged. Main remains running and unmodified. The supervised test and playback-log wait have ended, cursors are restored, and the isolated Exp remains open. Candidate output is absolute repository-root `bin\0.5.129`, with automatic deployment disabled and same-build symbols preserved; all earlier frozen artifacts remain untouched. No main installation was performed. Unchanged-old-prefix refusal remains intentional if history cannot be proven.
- Pre-commit manual review found no additional blocking issue, and all seven focused routes were rerun successfully against the frozen 0.5.129 binaries: **1,409 assertions**, with preference-using checks under the OS temporary directory. No rebuild was performed. The user approved committing and pushing this verified Reader repair with the remaining live acceptance limits recorded; unrelated deployment-script edits are excluded.
- Follow-scroll investigation: after the user stopped the long reply, the live Reader button reads **Follow speech** and status reads **Stopped. Follow suspended.** The existing wheel/scrollbar browsing handlers deliberately suspend following; the highlighting refresh still invokes word-rectangle auto-scroll when Follow is enabled. Which action suspended this instance is unproven, and no scrolling regression or scrolling fix is claimed. Playback was not restarted or settings changed.

## 0.5.128 candidate - establish the native first turn before row recreation

- Recognizes the exact observed native response-header model independently of its delayed accessibility label. A trusted responding, empty first turn can establish admission before row references are recreated, but only when its complete logical baseline is realized and contains solely the preceding question, native header and proven non-body footer/tool tail. Existing history keeps the original identity-fenced startup rules; no history rebasing or text identity is used. Fresh body identities and stable completion remain required before any delivery.
- The 0.5.127 live reproduction missed the first completed reply in a fresh chat but delivered/spoke the second reply in that same chat. **0.5.128 was installed in Exp and its fresh-chat first reply passed live, but consecutive-turn admission was incomplete; 0.5.129 supersedes it.** In isolated audible Exp PID 113720, the early empty native turn was confirmed at 17:19:13, before all four row references were recreated at 17:19:19; the completed 43-character reply was delivered once at 17:19:28 and speech completed at 17:19:31. After a tab/list rediscovery and idle baseline, the user's second 57-character reply passed appended-identity admission at 17:22:52.986 and speech completed at 17:22:57.114. The user's third question started at 17:23:06 without any context reset; its long/tool reply reached 2,336 characters and idle at 17:23:44 but remained `NewTurnUnconfirmed`, with no stream/delivery/speech. This is recurrent turn admission, not a demonstrated length or speech limit. The former offline second-turn fixture injected `later>0` before exposing the native header and missed this consecutive transition. Retained-prefix/tool-gap live acceptance was pending for this version.
- Official Exp-only uninstall/install/configuration steps exited zero, and installed extension/Reader hashes match the frozen `bin\0.5.128` package. The prior Exp exited cleanly with both protected preference hashes unchanged; main was not installed or restarted. The current activity-log check reports 178 package-source entries and zero errors. The first fixture's supervising UI watcher later reported `NotVisible`; independent transcript, native delivery and speech-completion logs establish the first-reply result, not that UI watcher's terminal state.
- Visual Studio MSBuild solution build and IDE extension build pass with deployment disabled and existing analyzer/nullability warnings. Seven focused routes pass **954 assertions**: chat-monitor 398, actual-DLL startup 112, monitor-stream 35, playback 247, delivery 40, reply-blocks 16 and reply-stream 106. The startup fixture now uses the exact native header model and same-list/session all-row recreation, checks the 76-character responding placeholder then once-only 43-character first completion, and confirms the 42-character second reply while excluding the old body. Missing/stale proof, restored/unrealized history and reset/body-freshness guards remain covered. The new startup fixture fails against frozen 0.5.127 at early native header extraction. Strict 20-runtime-file package/hash verification and whitespace checks pass. The previously reproduced broader native-suite passive-Speaker failure remains outside this repair; no broad-suite fix is claimed.
- Run the focused startup check from the repository root: `bin\0.5.128\VsCopilotChatVoice.Reader.Tests.exe --reply-monitor-startup-probe C:\MyFiles\Git\VsCopilotChatVoice\bin\0.5.128\VsCopilotChatVoice.VisualStudio.dll`. Other actual-DLL routes also require the DLL argument; preference-using playback/delivery checks run from the OS temporary directory with absolute harness/DLL paths and isolated fixture preferences, not production preferences.
- Build output: `bin\0.5.128`; prior `bin\0.5.123` through `bin\0.5.127` artifacts remain frozen. Automatic deployment stays disabled; speech/capture/transcription remain external.

## 0.5.127 diagnostic candidate - trace native watcher transitions

- Adds changed-state startup row traces from the already extracted snapshot, without another WPF peer walk. Each trace samples at most eight rows and eight logical identity anchors, includes bounded native list/context/item type names, and never logs message text, draft text or identity values. Discovery target counts distinguish missing from ambiguous chats; context resets identify list versus data-context replacement. Diagnostics reset with each watched context; admission, speech and replay behavior are unchanged.
- `reply monitor startup rows` reports each realized row's logical index (`-1` means unmatched), child count and flags: `A` assistant label, `H` structural header candidate, `E` empty name, `B` body, `F` footer marker, `T` tool, `P` visible pending and `p` hidden pending. `previousAnchors` maps current logical rows into the preceding observation, distinguishing stable rows from native item replacement. Repeated identical traces are suppressed; confirmed turns leave startup tracing. Output remains in the bounded Reader log.
- Visual Studio MSBuild solution and IDE builds pass with deployment disabled. Five focused routes pass 709 assertions: chat-monitor 369 (including nine new diagnostic privacy/shape/bound checks), startup 18, monitor-stream 35, playback 247 and delivery 40. Strict 20-file VSIX verification and whitespace checks pass. After explicit approval, official Exp uninstall/install/configuration steps exited zero and installed hashes match `bin\0.5.127`. Prior Exp PID 17128 exited cleanly; both protected shared preference hashes remain unchanged. Main was not installed or restarted; frozen 0.5.126 artifacts remain unchanged.
- Live diagnostic reproduction in isolated audible Exp PID 53212 has zero package errors (49 source entries at the final check) and no capture controller. At 16:13:35 the native response-header row was present but had neither assistant-label nor structural-header flags; the analyzer returned `NoAssistantTurn`. Settling then left no idle baseline. At 16:13:42 all four logical row identities were replaced while the watched list/session context stayed unchanged. At 16:14:38 the same native header type became an accepted assistant header; the earliest fence was already obsolete, so proof rejected `HistoryChanged baselineRows=4 logicalRows=5 anchors=-1,-1,-1,-1`. The completed 43-character reply was extracted and chat reached idle, but no stream, delivery or speech started.
- These traces establish two native/synthetic mismatches: early response-header recognition and unstable row references within the same session. The unchanged synthetic startup fixture assumes an immediately recognized empty assistant header and retained identities, so passing it does not establish native acceptance. This version verifies diagnostic instrumentation only, not a Reader fix. Exp remains open with private preferences and its attached lifecycle monitor; no debugger was attached and UI automation indicators are stopped.

## 0.5.126 diagnostic candidate - explain startup refusal

- Adds content-free startup-proof refusal reasons and bounded numeric identity-anchor maps; it does not relax admission or claim to fix the failed 0.5.125 live case. Visual Studio MSBuild and IDE builds pass; five focused routes pass 700 assertions (chat-monitor 360, startup 18, monitor-stream 35, playback 247 and delivery 40). Strict 20-file package verification passes. Exp validation failed as recorded below; preserve frozen 0.5.125 outputs.
- After manual Detach All, debugger status confirms main is back in design mode; the single temporary breakpoint was removed and both IDEs are responsive. No automatic reattachment. Main installation remains unchanged.
- Live retry failed on 2026-12-07: Exp PID 17128 recognized the submitted fixture and extracted the completed 43-character reply, but startup proof reported `HistoryChanged baselineRows=5 logicalRows=6 anchors=-1,-1,-1,-1,-1` at 15:41:29. All five early logical identities were absent when the reply arrived; no empty assistant turn had been recognized earlier. Admission remained `NewTurnUnconfirmed`, with no stream/delivery/speech started. This identifies the rejecting guard, not the native cause of identity replacement. The 18-assertion synthetic startup fixture passes but does not represent that live transition.

## 0.5.125 candidate - first reply after a busy chat switch

- The monitor now freezes the earliest complete logical identity fence during busy/unknown startup. It can confirm the first reply after observing the same question and an empty assistant turn with trusted `responding=true`; every old row after that header must be a realized footer/tool, not a possibly unrealized old answer. Only newly added, ordered body identities qualify. The ordinary idle-startup appended-question rule is unchanged.
- The active-turn proof survives settling without an idle baseline and can leave settling as soon as the fresh body arrives. Changed/missing/duplicate identities, old or mixed bodies, absent responding evidence, reset and extraction/size limits remain blocked. If no provably empty responding turn is observed, startup still fails closed rather than reading existing history.
- Visual Studio MSBuild solution and IDE builds pass with deployment disabled. Seven focused routes pass 819 assertions: startup 18, chat-monitor 357, monitor-stream 35, reply-blocks 16, reply-stream 106, actual-DLL reader-playback 247 and reply-delivery 40. The new startup route fails against frozen 0.5.124 with the observed missing-admission error. Preference-using checks run under the OS temporary directory; the separately recorded broader native-suite baseline failure is not claimed fixed.
- New actual-DLL command: `bin\0.5.125\VsCopilotChatVoice.Reader.Tests.exe --reply-monitor-startup-probe bin\0.5.125\VsCopilotChatVoice.VisualStudio.dll` from the repository root. Build output is `bin\0.5.125`; strict 20-file VSIX verification passes. Frozen 0.5.123/0.5.124 artifacts and the main installation remain unchanged.
- Live acceptance failed again; 0.5.125 is not a validated fix. The official Exp-only replacement/configuration completed, installed hashes match, and audible isolated Exp PID 30400 started with private preferences, capture disabled and zero package errors (27 activity entries at the check). At 14:39:19 it captured the early logical fence but settled with no idle baseline; at 14:39:33 it recognized an empty assistant turn and then the opening body, yet remained `NewTurnUnconfirmed` with no streaming or delivery, including after both paragraphs completed (115 characters, idle at 14:40:22). The synthetic startup fixture does not yet cover the native transition that rejects the active-turn proof; the exact rejecting identity condition still needs live inspection. No-replay acceptance remains blocked. Prior owned Exp PID 55104 exited gracefully with shared preference hashes unchanged. Main was not installed or restarted; no commit/push occurred.
- The user separately approved using main IDE PID 61792's debugger to inspect only Exp PID 30400. Attachment returned running; a temporary breakpoint was added at `src\Shared\ChatTranscriptAnalyzer.cs:113`. The subsequent 15-second wait exceeded its budget inside a debugger call; a fresh status call and a detach call also blocked. Only those CLI clients were cancelled, not either IDE. No locals/evaluation were retrieved. After the user's manual Detach All, automation verified main's design mode, removed exactly one temporary breakpoint, and verified both IDEs responsive. Exp 30400 subsequently exited gracefully with exit code zero and both protected preference hashes unchanged. No automatic reattachment; use the diagnostic build rather than another blocked debugger session.

## 0.5.124 candidate - retain streamed prefixes across idle gaps

- The 0.5.123 reader log shows a streamed opening spoken at 13:22:54, an idle/no-growth stream close at 13:23:36, and the same turn delivered as a full 15-block reply starting from section zero at 13:23:37. The log stores counts, not spoken text.
- Idle or unknown responding state after 20 seconds without streaming growth now logs a single waiting diagnostic instead of closing the stream and discarding its delivered prefix. Confirmed completion appends only the remaining sections; resumed growth clears the diagnostic. Chat/turn/monitor lifecycle boundaries, changed-prefix refusal and extraction-loss handling remain unchanged.
- Actual-DLL regressions cover idle/unknown responding state, three matching completion observations and resumed growth without real chat, speech or production preferences. Run `bin\0.5.124\VsCopilotChatVoice.Reader.Tests.exe --reply-monitor-stream-probe bin\0.5.124\VsCopilotChatVoice.VisualStudio.dll` from the repository root. The new regression fails against the frozen 0.5.123 DLL and passes 35 assertions against 0.5.124.
- Visual Studio MSBuild solution and IDE builds pass with deployment disabled; the candidate VSIX and its same-build DLL/EXE/PDB files are in `bin\0.5.124`. Six focused routes pass 684 assertions: monitor-stream 35, chat-monitor 240, reply-blocks 16, reply-stream 106, reader-playback 247 and reply-delivery 40. Preference-using checks run under the OS temporary directory.
- Broader `--native-reader-probe` validation still fails at "Passive Speaker synchronization cleared a failed playback owner or replayed history." The same failure reproduces using the unchanged frozen 0.5.123 harness and DLL, so it is recorded separately rather than claimed fixed here.
- After explicit approval, a fresh IDE build and strict package guard passed; the official installer replaced only Exp's extension with 0.5.124 and refreshed its configuration (all three steps exited zero). Installed extension/Reader hashes match the package. Initial Exp PID 51132 used private temporary settings and silent speech; it later exited gracefully with zero unsaved documents, exit code zero and protected shared preference hashes unchanged. The monitor-stream regression still passes 35 assertions against the fresh build.
- Live validation failed at reply admission, so no-replay acceptance is blocked. Audible isolated Exp PID 55104 has a ready speech worker, no Exp capture controller and zero package errors (61 activity entries at the check). At 13:57:28 the monitor detected a chat/context change while the new reply was already responding; it finished settling with `startup logical baseline=False`. It extracted the opening (129 characters) and the completed reply (232 characters, idle at 14:02:28), but stayed at `NewTurnUnconfirmed`: zero stream starts, finished-reply offers or speech commands. The Reader panel remained empty. This is not merely muted audio or a reply still in progress.
- Source tracing confirms that startup clears `needBaseline` even when responding is true/unknown and no logical baseline is captured; initial-turn admission then rejects the missing baseline and returns before streaming/delivery. The existing stream-idle regression seeds an already-confirmed turn and does not cover this startup/chat-switch path. This admission issue is diagnosed, not fixed; do not install the candidate in main as a validated fix.
- The audible Exp remains open with its lifecycle monitor attached; UI automation is stopped and no theme was changed. Published 0.5.123 binaries, the running main IDE and protected shared preference hashes remain unchanged; no main installation, main restart, commit or push was performed.

## 0.5.116 preview - explicit insertion certainty

- Append results now carry whether the mutation boundary was reached. Only confirmed pre-write failures are eligible for bounded automatic retry; attempted failed writes are treated as uncertain and are never blindly retried. Focused policy, adapter and coordinator probes pass 203, 635 and 492 assertions.
- Built into `bin\\0.5.116` with strict VSIX verification, deployed only to Visual Studio Experimental instance `18.0_063a2394Exp`, and launched as PID 72588 with `/RootSuffix Exp`. Package initialization was observed in `%TEMP%\\vcv-exp-0.5.116-20261203-165138.log`. Main Visual Studio was not changed.

## 0.5.115 preview - native reader only

- The initial insertion path now performs up to two short, asynchronous retries for failures proven to occur before mutation, instead of showing recovery immediately. A failed append is retryable only when its result explicitly says the mutation boundary was never reached; an attempted failed append is treated as uncertain and is never retried. When Send is off, insertion skips dynamic Send/Stop/Cancel discovery and observes only the composer, reducing UIA timeout exposure. Each completion records a content-free retry decision/result in the controller trace at `%TEMP%\VsCopilotChatVoice\input-controller-<ownerPid>.log`.
- Writes that may have started, uncertain read-back, draft changes, identity changes and other non-transient states do not retry automatically, preserving the transcript without risking duplicate text.
- A successful automatic or manual retry clears the retained recovery session and closes the recovery window. Confirmed pre-write failures are retried internally and discarded after the retry budget, so the recovery dialog is reserved for writes that may already have mutated the draft. Before showing it, the controller rereads the same bound composer and closes recovery when the guarded expected post-insert draft is confirmed. The manual recovery form explicitly closes after confirmed insertion. Recovery is positioned near the lower-right of the originating Visual Studio window, where the Copilot composer is located, and clamped to the monitor work area.
- Removed the legacy Speak/Cancel sample reader fallback. The Reader Tool Window now uses the current native reader only and reports an explicit configuration error when its preview gate is disabled. Debug 0.5.114 passes the strict 20-file VSIX guard and is installed in Exp; fresh Exp PID 79028 is responsive and was launched with `/RootSuffix Exp` and `VSCOPILOTCHATVOICE_READER_PREVIEW=1`. Main Visual Studio remains untouched.

## 0.5.109 preview - recovery retry button wiring

- Fixed the async recovery presenter so **Try inserting again** is enabled when the new asynchronous retry callback is available. Version 0.5.108 accidentally checked only the retired synchronous callback, leaving the button disabled.
- 0.5.109 passes the strict 20-file VSIX guard and is installed in the Experimental hive `18.0_063a2394Exp`; a fresh Exp instance is responsive. Main Visual Studio remains on its existing installation.

Independent voice input and synchronized read-aloud for Visual Studio Copilot Chat,
with a themed reader and companion skill. Not an official Microsoft or GitHub product.

## Recovery retry hardening (local, not yet published)

- Insertion recovery now runs asynchronously from the WinForms recovery form. Each attempt has a 15-second end-to-end deadline, linked cancellation, and an attempt identity gate checked immediately before mutation; timed-out or superseded UIA work cannot insert later.
- Retry insertion binds and reads the composer without searching the dynamic Copilot results pane for Send/Stop/Cancel buttons. Chat changes produce a refusal/retryable outcome rather than blocking the recovery UI indefinitely. The existing synchronous retry path remains for offline compatibility tests.
- Regression coverage includes recreated observations, stale retry callbacks, async retry success/refusal and recovery-action restoration. InputController and Reader.Tests builds pass, and the focused regression executable passes. Runtime UIA behavior during a live Copilot response remains to be verified; this change has not been installed, committed or pushed.

## 0.5.107 preview - fast completed-reply admission

- Automatic Reader delivery no longer depends solely on observing the short `responding=true` interval. A completed reply is admitted when the monitor confirms a fresh turn and fresh assistant body identity; the initial post-idle reply may also establish that turn from appended logical question/body identities plus a new completion footer. This mirrors the watcher’s baseline/new-footer/grace behavior while retaining identity, stable-completion, target validation and no-replay guards.
- An independent audit found and the fix closes an identical-fast-reply edge: when a new turn is confirmed in one completed snapshot, the completion tracker now resets its turn identity so a response identical to the startup baseline is not silently dropped or replayed.
- The 0.5.107 source build passes with the existing warnings and the focused Reader/monitor executable passes 320 playback/state assertions, 7 live-progress mappings and speech-output suppression. Runtime audible acceptance and deployment to the main Visual Studio instance remain pending; no claim is made that UI extraction failures are impossible.
- Build/package output must use the new `bin\\0.5.107` folder and versioned VSIX; frozen 0.5.106 artifacts remain unchanged.

## 0.5.122-0.5.123 - pending prompt memory by text, and a diagnostic

- 0.5.121 live result: the `PendingVisible` marker was seen, but when the chat accepted the prompt it replaced the row with a new item (five of six row identities changed), so remembering the row by reference failed and the prompt was counted again.
- 0.5.123: `PendingPromptMemory` also remembers the prompt's exact text and matches it only against headerless bodies inside an open assistant turn. A reply body whose text equals a remembered prompt exactly is therefore dropped too (accepted trade-off; only prompts seen pending are remembered, and `Reset` clears them).
- 0.5.122: `reply monitor sees` log lines carry `pendingVisible=` and `pendingHidden=` (row counts, no text).
- Live check on 0.5.123 (Steer button, new chat): the marker was seen for about six seconds and no body of the prompt's length was ever counted as reply text afterwards. The Reader window's received sections were not read directly (not visible to automation in that run), so confirm by ear or in the Reader.

## 0.5.121 fix - prompts typed during a reply (Steer/Send) are no longer read

- Reported: a prompt sent with Steer or Send while Copilot was still working was read aloud and shown as a received section.
- Live finding (2026-12-07, Steer button): such a prompt becomes a message row with no author header inside the open assistant turn, so once it is accepted it looks exactly like reply text. "Pending" is **not** a row of its own: every message row holds a hidden "Pending" label and an "Undo latest pending message" button (the label reports `IsOffscreen = true` and an empty rectangle). The label is on screen for only about 1.3 s, from the moment the row appears until the chat accepts the prompt. The Reader log showed the prompt counted as reply text (`chars` equal to the prompt length) from the first look inside that window.
- Fix: `ChatTranscriptReader.CollectIds` adds the `PendingVisible` marker to a row only while its Pending label is on screen. `ChatTranscriptAnalyzer.LastReply` treats such a row as the user's prompt, and `ChatTranscriptBuffer` remembers its identity by reference (cleared on `Reset`, bounded by `MaxRows`) so the row stays excluded after the label disappears.
- Supersedes the 0.5.120 rule below (it looked for a row named "Pending", which does not exist in the live tree).
- Limit: the Reader must look during the roughly 1.3 s window; in the live test its looks were about 0.2 s apart. A prompt it never sees pending is still read as reply text. Verified offline (`--chat-monitor-probe` 239 assertions, `--reply-stream-probe`, `--reply-delivery-probe`); live verification after installing 0.5.121 is pending.

## 0.5.120 fix - queued user prompts read as replies (superseded by 0.5.121)

- Reported: when a follow-up prompt was queued while Copilot was still working, the Reader read the user's prompt aloud as if it were the assistant's reply.
- Cause: queued prompt rows have no author header. The transcript analyzer kept the open assistant role across the UI's "Pending" row, so the following user body was included in reply text. The pending label also needs to act as the user-turn header; otherwise the next assistant reply loses its preceding-question identities and cannot be admitted.
- Fix: "Pending" and "Undo latest pending message" rows now begin a user turn when encountered inside an assistant turn. They are recognized by their accessible name, independent of unrelated automation IDs, while actual body/tool/footer rows are excluded. Regression coverage checks the prompt is not read, the turn boundary is kept, and a later reply retains both prompt identities. A live UIA capture of this row structure remains unverified.
- Verified offline on 2026-12-07 with the Debug build in `bin\\0.5.120` (`VsCopilotChatVoice.0.5.120.vsix`, deploy off): `--chat-monitor-probe` results to be recorded after the build. Pending: confirm using Ctrl+Enter to queue a prompt during a real reply; install to the main instance only with approval.

## 0.5.119 fix - Play does nothing after Stop

- Reported: after pressing Stop during a long reply, Play in the Reader did nothing, and later replies were not read either, until the chat was reopened or Visual Studio restarted.
- Cause: Stop waits for the speech worker to exit (up to 2 s graceful, then kill and up to 2 s more) and for other apps' audio to be restored. The reply policy allowed only the 5 s control deadline for that. A Stop that took longer marked the policy Failed, and nothing a user could do cleared it: Play was ignored without an error and the late Stop acknowledgement was discarded.
- Fix: Stop now has its own 15 s deadline (`ReplyPlaybackPolicy.StopTimeout`; Pause/Resume keep 5 s, Start keeps 20 s). A Stop acknowledged after its deadline still counts as proof the reader is silent. Pressing Play, or turning read-aloud on again, clears a reader failure once the reader is verified silent (the late Stop acknowledgement, or no outstanding command, every Stop finished and the shown Reader stopped), then plays as usual. A Reader that is still speaking or retiring is never reset. Each attempt is written to `reader.log` (`policy failure ... cleared/kept`).
- Verified offline on 2026-12-07 with the Debug build in `bin\0.5.119` (`VsCopilotChatVoice.0.5.119.vsix`, deploy off): `--playback-driver-probe` 130 (new late-Stop then Play regression), `--reply-queue-probe` 533, `--automatic-playback-probe` 221, `--speaker-state-probe` 89, `--reader-reply-binding-probe` 67, `--native-reply-subscription-probe` 29, `--reader-playback-probe` 247, `--error-boundaries-probe` 37, `--speaker-persistence-probe` 77, `--reply-delivery-probe` 40, default 320. Pending: Exp check with a real long reply, then main-instance install with approval.

## 0.5.118 diagnostic - Reader log file

- Reported: after the user pressed Stop, pressing Play in the Reader did nothing (status "Stopped. Follow suspended.", no error). The cause could not be traced because Reader diagnostics went only to the Visual Studio ActivityLog, which is kept only when Visual Studio runs with `/log`.
- Reader diagnostics are now also written to `%LOCALAPPDATA%\VsCopilotChatVoice\Logs\reader.log` (time and Visual Studio process id per line; names, phases and counts only, never reply text). The file is bounded like `controller.log`: at 1 MB it becomes `reader.log.1` (replacing the previous one), so at most about 2 MB is kept. Write failures are ignored.
- New entries: Reader Play/Stop clicks (and a Play ignored because the frame is unavailable), which policy action the toggle chose (Pause, Resume or PlayLatest) and whether it issued a new command, every policy command with its cancellation or failure, Reader play/stop/failure, waiting for and failing to retire the previous speech worker, and playback failure messages. Existing reply-received and speech-worker lines go to the file too.
- Not fixed in 0.5.118: the Play-after-Stop issue itself (fixed in 0.5.119).
- Verified offline on 2026-12-07 with the Debug build in `bin\0.5.118` (`VsCopilotChatVoice.0.5.118.vsix`, deploy off): `--error-boundaries-probe` 37, `--reader-playback-probe` 247, `--playback-driver-probe` 117. Pending: install and confirm the log fills in during real Play/Stop use.

## 0.5.117 fix - Reader voice and other audio ratcheting quieter

- Reported: the Reader played faintly even at 100% volume, and ducking seemed to get stronger with each reply. Measured with the Windows per-application mixer: Reader worker sessions (`VsCopilotChatVoice.Reader.exe`) at 0.100 and 0.010 while other apps were at 1.000.
- Cause: each speech session ducked every other audio session except its own worker. The pooled spare worker, and the previous worker still in its 2 s completion grace, are the same executable, so they were ducked too. Windows remembers volume per application, so each new worker started quieter. Overlapping sessions could also capture an already-ducked volume of another app as its "original", and the older session then skipped restoring it because the volume no longer matched what it had set.
- Fix (`AudioPolicy.cs`): ducking is one process-wide, reference-counted state. A session already ducked by an overlapping scope is not ducked again, and only the last scope to end restores it (still keeping a volume the user changed meanwhile). Reader worker processes are never ducked. A test seam (`AudioPolicyScope.UseSessionsForTest`) replaces the Core Audio session source with fakes.
- Existing installs: a Reader worker volume already lowered by an earlier build stays lowered until it is reset in the Windows volume mixer (per-app volume for `VsCopilotChatVoice.Reader`).
- Verified offline on 2026-12-07 with the Debug build in `bin\0.5.117` (`VsCopilotChatVoice.0.5.117.vsix`, deploy off): `--error-boundaries-probe` 37 assertions (10 new shared-ducking checks: worker exclusion, no double duck, last-scope restore, five overlapping replies without ratcheting, user change kept, suppress/off), `--reader-playback-probe` 247, `--playback-driver-probe` 117. Pending: an audible check in Exp of duck, pause and resume across several replies.
- Known open issue, not fixed here: the Reader can occasionally read the user's own prompt when the previous reply turn had no footer (for example stopped, ended on a question card, or followed quickly by a new message). Reproduced against `ChatTranscriptAnalyzer.LastReply` offline. The live chat UI exposes the same AutomationIds for user and assistant message rows.

## 0.5.116 fix - other-application audio during Reader pause (uncommitted)

- Reported: with Other audio set to duck or suppress, other apps stayed ducked/muted while the Reader was paused. Cause (from source, not reproduced live): the audio-policy scope was released only on completion (after the 2 s grace), fault, cancel or dispose; `ReaderSpeechBackend.Session.PauseAsync/ResumeAsync` only forwarded to the speech worker.
- Now an acknowledged pause restores other apps' audio, and an acknowledged resume ducks/mutes them again using their current volumes (so a volume you changed while paused is kept). An unacknowledged, cancelled or faulted pause/resume changes no audio. A failed restore/re-apply is written to the activity log (type and HRESULT only) and does not turn an acknowledged pause/resume into a failure. Speech, capture and the worker stay external.
- Independently rerun offline on 2026-12-07: `--error-boundaries-probe <VisualStudio.dll>` 27 assertions (new `ApplyAfterAcknowledgementAsync` cases), `--reader-playback-probe` 247, `--playback-driver-probe` 117 (an earlier note said 320; rerunning the same `bin\0.5.116-audio-pause` build gives 117). Seven additional actual-DLL Session fixture checks confirm pause disposes/clears its scope, resume creates a fresh scope, and another pause releases it. That fixture supplies acknowledged host states with Other audio Off; it does not exercise a live state-change acknowledgement or Windows volume restoration. Existing build output `bin\0.5.116-audio-pause` was tested without rebuilding; the published `bin\0.5.116` folder is untouched. Real duck/suppress restoration still needs a manual check in Exp (play, pause, confirm other audio returns, resume, confirm it ducks again).

## Code graph refresh (2026-12-07)

- Rebuilt the registered solution graph and dependency registry through GraphTools: 13,075 nodes, 49,051 edges, 116.8 seconds. Symbol queries still fail with `An item with the same key has already been added. Key: VsCopilotChatVoice.Pill.PillState`; rebuilding did not resolve the duplicate-ID query failure. Use the documented source-search fallback; no toolkit changes were made.

## 0.5.116 diagnostic - capture-generation correlation (uncommitted)

- Insertion logs now join to capture logs without content. `CaptureInsertionHost.PrepareAsync` writes `insertion-request gen=<capture generation> request=<GUID> autoSend=<bool>`, and `CompleteAsync` writes `insertion-payload gen=<generation> chars=<transcript length>`. No transcript text, draft text or draft fingerprint is logged. Existing `insertion-*` line formats are unchanged.
- Build check: the solution builds with Debug into `bin\0.5.116-correlation` (VSIX `VsCopilotChatVoice.0.5.116.vsix`, `DeployExtension=false`); the published `bin\0.5.116` folder was not touched.
- Passing probes: `--input-commit-probe` (204), `--input-helper-probe` (81), `--input-clipboard-probe` (43), `--input-surface-probe` (41), `--input-insertion-adapter-probe` (635). `--input-insertion-coordinator-probe` FAILS while the installed controller and PillHost are running (`PipeFailed`, "Controller published wrong insertion"); it has not been shown to pass in this state. The new lines run only through the live capture path, so they are not exercised offline.

## 0.5.106 candidate - per-section receipt timestamps

- Receipt timestamps move out of the header and appear immediately above each received section in 11-DIP italic text. The installed extension version remains in the header. Each timestamp shows local date/time to seconds and UTC offset; it records local section acceptance, not server generation or speech playback. Sections accepted together share a timestamp. Waiting/prepared content does not invent timestamps.
- Initial sections retain the captured reply's original receipt instant. Streaming sections retain the registry's original per-append instant, even if queued before presentation or reapplied to a recreated view. Metadata paragraphs are outside speech/navigation segments: no spoken timestamps, changed word offsets, keyboard stops or live announcements. They scroll/copy with the reply, follow Reader themes and High Contrast, and wrap with the document.
- Ctrl+A inside Reader selects the entire currently displayed reply, including all received sections and timestamps. Normal WPF copying offers plain text and RTF; HTML is not promised. Offline selection/RTF round-trip checks use memory only, without accessing the real clipboard.
- Native Visual Studio MSBuild solution/test builds and the IDE extension build pass. Targeted checks pass 1,449 assertions: streaming106, actual-DLL native Reader1,008, accessibility88 and playback247. These verify exact section times, delayed queue presentation, preserved timestamps, silent metadata, navigation isolation, Select All/RTF, forced-theme/High Contrast styling and narrow layout. No automatic detection/replay fix is claimed by this metadata change.
- Build/package output is `bin\0.5.106\VsCopilotChatVoice.0.5.106.vsix`, using absolute `/p:OutDir=C:\MyFiles\Git\VsCopilotChatVoice\bin\0.5.106\ /p:DeployExtension=false /p:VsixDeployOnDebug=false`. Keep this version's DLL/EXE/PDBs together and never rebuild a published folder; all26 frozen0.5.105 binary/PDB receipt hashes remain unchanged.
- **Frozen package:** strict verification passes all20 runtime payloads in the2,047,540-byte VSIX; SHA256 `E08E4D6D4E5C86D6005160D02446BA7043FEE6A4AFA0ED0EBA3137E9A0D1C98C`. All26 same-build DLL/EXE/PDB receipt hashes are verified. No further rebuild of published0.5.106.
- **Main installation verified (2026-12-03):** Exp testing remains waived for106; no Exp installation/launch was performed. The original worker closed main36616 cleanly, but its uninstall step returned VSIXInstaller exit2004 before the install step, so that receipt is not a successful end-to-end worker result. A subsequent state check confirms the frozen0.5.106 VSIX is installed at `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_063a2394\Extensions\ipefhqaz.xzq`; the package guard passes all20 runtime payloads, and installed `VsCopilotChatVoice.VisualStudio.dll` and `VsCopilotChatVoice.Reader.exe` hashes match the package. Current main VS PID55452, started09:59:26.491, is responsive. Runtime timestamp/speech/copy behavior still requires user acceptance; no commit/push is authorized.

## 0.5.105 preview - bounded monitor observation and recovery (installed)

- Public responding observation runs before transcript extraction, retries unavailable observations at most every three seconds, and reports observation failures instead of silently abandoning them. Extraction exceptions invalidate the cached list and schedule bounded rediscovery; rediscovering a different list/context still resets admission and never replays its existing reply.
- Tail extraction attempts at most 512 exposed peer rows, 262,144 aggregate characters, 4,000 aggregate marker nodes and depth 60. Exhausted character/node/depth budgets explicitly refuse the entire look rather than trusting partial marker classification. Headerless tails remain subject to the existing reference-identity overlap and freshness checks; windowing never fabricates an assistant turn. Initial peer child enumeration itself is not interruptible, so these are traversal bounds, not hard timing guarantees.
- Body viewers nested inside tool expanders no longer classify tool output as assistant prose; a real body outside a tool remains readable. Bare trailing view-model placeholders are ignored. Fixed, content-free activity/admission/extraction diagnostics distinguish missing assistant turns, unconfirmed freshness and completion waiting. Responding alone still cannot admit a reply.
- Includes the 0.5.104 Settings version header and prior startup/no-replay guards. This is not a confirmed root cause or a claim that every missed reply in long conversations is fixed. Exp deployment/startup/header checks pass; automatic first-reply/no-replay listening acceptance remains pending.
- Reader now has a fixed, wrapping metadata header with the installed extension version and `Received: yyyy-MM-dd HH:mm:ss +/-HH:mm`. The timestamp is the reply's original local receipt date/time with UTC offset, not speech-start/completion time; it remains unchanged during streaming, playback and retained-reply reopening. Waiting/preview content says `Received: not yet`. Copied replies use their local import time. Metadata follows Reader themes/High Contrast, adds no keyboard stop or live announcement, and is not included in spoken reply text. Settings and Reader share the same loaded-assembly version helper, excluding build metadata.
- **Versioned artifacts:** `Directory.Build.props` supplies the shared build version and defaults all projects to the absolute repository `bin\<version>\` output, including IDE builds. Explicit absolute OutDir overrides remain supported. Build with Visual Studio MSBuild and absolute `/p:OutDir=C:\MyFiles\Git\VsCopilotChatVoice\bin\0.5.105\`, keeping `/p:DeployExtension=false /p:VsixDeployOnDebug=false`. The package is `bin\0.5.105\VsCopilotChatVoice.0.5.105.vsix`; retain every same-build product DLL/EXE/PDB beside it. Do not rebuild a published version folder or mix it with older symbols. This version-folder convention supersedes historical flat-bin instructions below; test preferences remain isolated under OS temporary storage.
- Publication uses the existing helper with `-BuildDirectory '<absolute bin\0.5.105>' -VsixFileName 'VsCopilotChatVoice.0.5.105.vsix' -Versioned`; same-folder publication records version/hash/source and a `VsCopilotChatVoice.VisualStudio.symbols.csv` index of the build DLL/EXE/PDB hashes without copying over the package or symbols. Legacy defaults remain available; an existing separate versioned destination is never replaced. Validate this with `& .\tests\Test-VsixPublication.ps1`; monitor diagnostic privacy with `& .\tests\Test-VsPackageActivity.ps1`.
- **Frozen offline-verified package:** native Visual Studio MSBuild and the IDE project build pass (existing warnings remain). Targeted checks pass 3,433 assertions: monitor228, blocks16, streaming98, linked/actual-DLL history657, actual-DLL native Reader991, accessibility87, Settings1,304, publication14 and activity-log privacy38. The strict guard verifies version0.5.105 and all20 payloads in the2,046,516-byte VSIX; SHA256 `C7CD21D608E1E5D828271F9EFC64E6C91063CBB720B16817EB99609F70CD0E86`. Same-folder publication preserves eight product binary/PDB pairs; all26 DLL/EXE/PDB hash-receipt entries are verified. No further rebuild of this published folder.
- **Exp gate passed:** official uninstall/install/UpdateConfiguration each exit zero; all20 installed payloads match. Isolated Exp3756 starts responsive with capture/insertion disabled, no controller/watcher and private default-Speaker-Off preferences. The user confirms version headers in Reader and Settings; live UIA independently reads Settings0.5.105. After zero-unsaved graceful exit, the closed package log has27 entries/zero errors, no owned product child remains and all31 protected main/preference hashes still match. Receipt-label UIA reads were inconclusive with Settings selected; timestamp behavior is covered offline, not a claimed live reply-receipt/listening test.
- **Main upgrade verified after reopening (2026-12-02):** independent worker105780 exits0; official uninstall/install/UpdateConfiguration each exit0. Old VS86548 exits gracefully with zero unsaved documents; this solution reopens responsive as VS36616, start23:28:41.101. Fresh post-reopen verification confirms installed0.5.105 and all20 payload hashes against the unchanged frozen package. Private receipts, including `post-reopen-installed-verification.json`, remain under `%TEMP%\vcv-main-upgrade-0.5.105-20261202`. Matching binaries/PDBs remain in `bin\0.5.105`. Automatic detection, receipt timestamp and first-reply/no-replay audible acceptance still require user confirmation; installation success alone does not establish those. No commit, push or external release. Earlier version sections retain historical status and do not override this result.
- **Initial user retest:** Reader opens automatically. One multipart reply repeats the first part when the second arrives; the latest continuation correctly plays only the second paragraph. That individual continuation passes, but the earlier replay remains intermittent and unexplained, not a confirmed TTS defect. Source inspection identifies a potential restart path after20 seconds without growth while responding is not confirmed true: retiring the stream clears its sent-block cursor while the turn can remain armed. Correlation with the reported case is unverified; no runtime change/rebuild is made from this report alone.

## 0.5.104 local preview - Settings version header (not installed)

- Settings now displays `VS Copilot Chat Voice <version>` above the scrolling form, so the version remains visible while browsing settings. The wrapping header exposes the same text to accessibility tools and adds no keyboard tab stop.
- The version comes from the loaded extension assembly's build-generated informational version, excluding the build hash, not the checkout, a hardcoded label or the unchanged CLR assembly version. Missing version metadata is an explicit error. The package/file versions now target 0.5.104; normal VS remains installed 0.5.103 until a separately approved upgrade.
- Validation: direct-bin Visual Studio MSBuild and the IDE project build pass; the isolated actual-DLL Settings route passes 1,304 assertions, including exact version/accessibility/header placement and the existing keyboard-navigation/settings checks. The strict 20-payload package guard passes for the 2,041,401-byte 0.5.104 VSIX. Native Exp visual acceptance is pending; this package has not been installed.
- After the temporary 0.5.103 symbol reconstruction, the full 0.5.104 tracked state and untracked diagnostic script were restored and verified against the retained safety stash. The reconstructed 0.5.103 DLL/debug identity did not match the installed DLL; those symbols were not loaded. The remote debugger was detached without terminating VS. A fresh no-deploy direct-bin 0.5.104 rebuild, IDE project build and strict 20-payload guard pass; correctly selected monitor (210), block (16), streaming (98) and actual-DLL Settings (1,304) checks pass. Preserve the final VSIX and its same-build DLL/PDB together for later debugging; a version number alone does not establish a symbol match. No automatic installation, reattachment, commit or push.
- This candidate adds no further read-aloud extraction fix. Long-conversation/headerless misses remain under investigation; first-reply/no-replay listening acceptance is still pending. No new installation, restart, microphone, speech or settings change is performed by this UI implementation.

## 0.5.103 preview - first-reply startup admission (installed in main and Exp)

- **Main upgrade verified after restart:** official uninstall/install/UpdateConfiguration each exit zero. The independent result records zero unsaved documents and graceful exit of old VS88896, then responsive reopen as VS86548 (21:22:56). Fresh post-restart verification confirms version 0.5.103 and all 20 installed payload hashes; the metadata bridge returns Ok with one Observed/trusted/writable chat, and the live Speaker toggle is enabled/On. The wrapper's exit receipt has a null process exit code, so it is not exit-code proof; the explicit official-step/result receipts and fresh verification establish installation success. First-reply/no-replay listening acceptance remains pending. Earlier pending/running handoff statements below are historical. The user reports another machine's long-conversation/headerless missed replies even on its latest version; its exact installed version and correlated diagnostics have not been independently verified, and 0.5.103 is not claimed to fix that broader case.
- The monitor previously recognized a newer question only through an already recognized assistant turn. A headerless startup snapshot could therefore leave the first new answer blocked even after responding was observed.
- After the ordinary startup settling period, an idle chat can now supply a bounded logical-item identity baseline, including unrealized rows. The exposed tail retains the preceding question. The first-turn path requires the entire old logical prefix to remain unchanged, followed by newly appended, ordered question/header/body identities; responding alone never grants admission. Every later body snapshot still passes the existing freshness gate, and normal streaming/completion/policy guards remain.
- Unsupported controls, unknown/duplicate/value identities, more than 512 logical rows, missing question context, a changed old prefix, or startup without a confirmed idle state leave this additional path unavailable. Chat switches and monitor restarts discard its baseline. This is a conservative preview repair, not an authoritative native completion feed or proof that every missed-read-aloud case is fixed.
- Offline validation passes 210 monitor assertions (including offscreen WPF extraction and character-limit refusal), 16 block-conversion assertions and 98 streaming assertions; Visual Studio MSBuild and the IDE workspace build pass. The direct-bin 0.5.103 package passes the exact entry/version/manifest/forbidden-reference guard and all 20 runtime payload hash comparisons. New startup diagnostics contain fixed messages/booleans only, not chat words or item identities. Package/file versions target 0.5.103 with the same extension identity and CLR assembly version.
- **2026-12-02 approved Exp upgrade:** Exp47072/controller106604/pill73204 exit gracefully after a zero-unsaved-document check. Official uninstall/install/UpdateConfiguration each exit zero; all 20 installed payload hashes match the frozen 2,040,889-byte VSIX (SHA256 `B27ED273CEED683E020053F51BB950AE3DDB5271AE79BA468B1B0F5A85ED9CA4`). Exp106328 starts responsive at 20:53:15 with the existing isolated preferences, Speaker/Send Off and no watcher; all 31 protected preference/normal-installation hashes match after installation. The user then closes Exp; its exit is verified. Loading/metadata checks race that shutdown and do not establish clean functional acceptance: metadata inspection reports EndOfStreamException and the package logs Metadata bridge failed: System.OperationCanceledException. No first-reply/no-replay listening test is accepted. Private upgrade receipts are prefixed `upgrade-0.5.103-` under `%TEMP%\vcv-recovery-acceptance-20261202`; activity log is `%TEMP%\vcv-session-20261202-205314\exp-activity.xml`.
- **Main-instance upgrade handoff explicitly approved:** the user requests an independent script that closes this VS, upgrades and reopens it despite first-reply live acceptance remaining pending. `Install-MainVsix.ps1` now optionally accepts `-CloseTargetProcessId <pid> -ExpectedStart '<exact start>' -RestartSolution '<absolute solution>' [-HandoffDelaySeconds 90]`. It reuses `Request-ExpExit.ps1 -MainInstance -ExpectedSolution '<solution>'` to require the exact PID/start/executable/ROT solution, saved documents/solution and no debugging, then requests graceful exit without saving or killing. Other main instances block installation. After exit it rechecks the package, uses the official installer/configuration sequence, verifies all 20 installed payloads and reopens the solution with a bounded responsiveness check. Defaults still never close main VS; `-WhatIf` performs preflight only. Parsing, exact-target dry-run and stale/default-main/missing-or-wrong-solution refusals pass without exit/installation. Run outside the closing chat host; preserve its private transcript/result receipt. Main installation is pending until that script reports success; no commit/push is authorized.
- On another machine, diagnose the installed version and effective Speaker/feature gates, then correlate activity-log stages from transcript/baseline/new-turn detection through Reader admission, policy suppression and speech-worker progress. Do not equate an enabled toolbar button with a running monitor or missing filtered events with absent runtime activity. The supplied cross-machine prompt requests read-only diagnosis first; this local repair is not present there automatically.
- **Next requested UI improvement, not yet implemented:** after verifying the main upgrade, show the installed extension version at the top of the Settings tool window. Resume this chat after restart to implement/test it; the current 0.5.103 package does not include that display.
- **Main handoff now running:** after the user reapproves upgrading before further testing, independent worker29796 passes the exact main88896 saved-work/package preflight and enters a 90-second graceful-close countdown. It will install/configure, verify all 20 installed payloads and reopen this solution; completion is not yet claimed. Private launch/result/exit receipts and separate output/error logs are under `%TEMP%\vcv-main-upgrade-0.5.103-20261202`. Verify those after restart before testing or claiming the main version is upgraded. No force-close, commit or push.
- **Local intermittent-reading diagnosis:** the normal instance's manifest still reports 0.5.100 and its product children run from that installation. The independent main-upgrade worker has not been started; restart is paused to preserve evidence. Read-only checks confirm the live Speaker toggle On and one trusted/writable observed chat; saved global/solution Speaker flags are also true. The default normal activity-log file checked contains no product entries, so no particular missed reply can yet be traced through monitor, admission, policy and worker stages. Two workers can be the active/spare pool, not duplicated playback; one sampled worker session is inactive/unmuted at 100%, which does not establish audible success or explain another worker's routing. The known startup defect is a lead, not a diagnosis of every failure. Any additional confirmed fix is approved for the next version; none is claimed yet. Logging/restart/reproduction requires a scoped next step, without capturing reply text or audio.

## Short-recording and amplitude live acceptance (2026-12-02; installed 0.5.100)

- Five user-initiated recordings at 16:41 last 0.5-0.7 seconds and each end Cancelled/TooShort in controller diagnostics correlated to the running VS owner. The user confirms that Recording too short appears and clears. This closes the scoped short-recording checklist item; the existing installation's manifest reports 0.5.100, so this is not a new 0.5.102 runtime acceptance claim.
- One separate 2.6-second attempt ends EmptyTranscript/NoRecognizedText; it is not counted as a short-recording pass.
- At 16:47 the user confirms that both the Mic fill and pill waveform respond to speech/silence, return to idle after Stop and the spoken text inserts without sending. The owner-correlated recording lasts 10.4 seconds, logs insertion-complete and ends Complete/Succeeded. This closes the two scoped amplitude items and accepts this normal delivery case, not every cancellation/disconnect, gesture or recording-safety scenario. The latest 0.5.102 package's broader runtime acceptance remains separate.
- The assistant inspected diagnostics only: no automated recording, setting change, installation or restart.

## Recording mode/key scoped sign-off (2026-12-02)

- The user confirms Left Ctrl Toggle/Hold, Mic-button Hold and both mixed Mic/keyboard Toggle start/stop directions on the existing installation reporting 0.5.100, and approves closing the item for that available setup. Right Ctrl is unavailable on the test keyboard: its live check is skipped, not passed. Historical persistence/inheritance/Window Reset receipts remain evidence; they were not freshly rerun. The separate full-gesture/hardware gate stays blocked.
- With explicit approval, launched the existing 0.5.101 Exp installation at 17:00 using the existing voice-session helper and fresh temporary preferences. The configured engine/model were referenced in place, not copied; Speaker Off, `-NoInsert` and no external read-aloud watcher prevented automatic reading/insertion/Send. No controller/capture was started before the user ended this branch.
- Closed only that temporary Exp gracefully after confirming zero unsaved documents; its closed activity log has eight package entries/zero errors and no owned product child remains. All eight protected preference hashes and normal VS identity/responsiveness are unchanged. Removed the seven inspected owned fixture/log files and their empty temporary directories. No installation, build, normal-instance restart or automated microphone/input action.

## Speech/microphone hand-off acceptance (2026-12-02; installed 0.5.100)

- The user confirms that active Reader speech stops for microphone recording, stays silent throughout recording, the spoken phrase inserts without sending and the interrupted reply stays stopped afterward. Owner-correlated controller generation26 records 4.0 seconds at 17:13, logs insertion-complete and ends Complete/Succeeded.
- Together with the existing policy/retirement regression receipts, this closes the scoped playback/recording hand-off item. It is not a measured retirement-latency claim, a new-reply-during-capture live test or exhaustive hardware/monitor acceptance. No automated recording, setting change, installation or restart was performed for this user-driven check.

## 0.5.102 preview (recovery retry observation-refresh fix; installed in Exp)

- Recovery retry now tolerates a recreated Copilot Chat observation when the same VS window, owner process, conversation session and client remain stable. The retry still re-resolves the live target and relies on the UIA draft, focus, foreground, trust, responding and mutation-boundary guards; a different session or window remains refused.
- The deployed 0.5.102 VSIX manifest and extension package/file versions retained the existing extension ID and CLR assembly version so the installer could recognize an upgrade from 0.5.101. The earlier Agent-only installation and the Exp deployment below are historical; Exp is now upgraded to 0.5.103 as recorded above. The main-instance 0.5.103 upgrade is explicitly approved but not yet verified complete.
- **2026-12-02 approved Exp deployment:** official uninstall/install/UpdateConfiguration each exit zero. The unchanged direct-bin VSIX passes the strict 20-payload guard and all 20 installed Exp payload hashes match. Fresh isolated Exp PID47072 starts at 17:26:57, is responsive and logs eight package entries/zero errors at startup. Private preferences and deployment/session receipts are under `%TEMP%\vcv-recovery-acceptance-20261202`; activity log is under `%TEMP%\vcv-session-20261202-172656`. Speaker and automatic Send are Off, guarded insertion is enabled for the retry test, and no external read-aloud watcher is started. Controller106604 attached after opening a chat; its installed executable hash matches the verified 0.5.102 build. All eight protected preference and 23 normal-installation file hashes remain unchanged, and normal VS88896 retains its start and responsiveness. Keep the active temporary fixture until this Exp exits; startup/package verification does not close recovery or full runtime acceptance.
- **Recovery attempt remains blocked (18:51-18:52):** generation1 records 3.8 seconds, waits 60.1 seconds for the original window and retains recovery. Its initial metadata discovery returned `MetadataNoTarget`, so no original chat identity was frozen and Try inserting again is disabled; this is not a successful retry test. One package error subsequently reports `Capture input connection failed: System.IO.IOException (-2146232800)`; zero-error startup is not a zero-error live-run claim. At 19:11 the user approved closing this test recovery; after the Dismiss instruction, its controller-owned window is verified absent. No assistant Retry, Copy or automatic discard; neither bug is marked resolved.
- **Repeated transcription remains unresolved:** the user reports speaking once but seeing duplicate text in recovery, and occasional triple transcription on other occasions. The display replaces the supplied final text rather than appending it; this does not establish whether the fault is in captured audio, the engine or another upstream stage. An explicitly approved silent comparison through the built runner recognizes the synthetic phrase exactly in all 12 cases: speech repeated once/twice/thrice, zero/two seconds of verified PCM trailing silence, normal/short-clip modes. No extra copies occur, and legitimate repeats survive; clean synthetic success does not disprove the live report. `scripts\agent\Test-TranscriptionRepetition.ps1` preserves this count-only diagnostic, using existing engine/model files in place and deleting its exact synthetic WAVs. No microphone, sound playback, production preference change, deployment or repetition-stripping workaround. Count-only receipts remain in the active private fixture as `synthetic-repetition-results.json`.
- **Controlled recording diagnostic:** with user approval, the same diagnostic now offers `-Record [-RecordingSeconds 10] [-ReportPath '<new private count-only JSON>']`. This mode requires a non-redirected interactive PowerShell console and typing `RECORD` before microphone creation; one bounded clip uses the existing capture/recording-ownership classes, then the same WAV is compared in both modes and its exact owned files are deleted. No playback, draft insertion, clipboard or saved setting change. Default synthetic parameters/output remain unchanged; synthetic-only repetition/silence options cannot be combined with Record. Parsing, `-Record -WhatIf` and noninteractive-capture refusal pass without opening the microphone or creating audio files. If interrupted before cleanup, retain the private temporary directory for explicit cleanup rather than claiming deletion.
- **One user-started comparison completed:** console PID95952 exits zero after recording 9.2 seconds and running normal/short-clip modes on that same WAV. Both results have 29 characters and one expected marker occurrence, but neither matches the complete scripted phrase exactly. The whole-phrase duplicate/triple case is not reproduced; equal lengths/counts do not establish identical wording or general transcription accuracy. The console is verified exited, its owned WAVs/audio directories are absent, and all 31 protected file hashes still match. Private launch/count-only receipts remain under `%TEMP%\vcv-recovery-acceptance-20261202\record-46e64f45dd9c4d65927b3fc0b3d2199a`; no transcript or audio is retained. The live duplication and recovery-binding bugs remain unresolved; no production fix, deployment or acceptance closure.
- **Queue/concurrency source audit (not a reproduction):** controller Start admission requires no active request and an increasing generation; recording operations reject reuse and the final callback invokes the engine once. The runner's parallel stdout/stderr readers drain one process rather than submit additional audio. Recovery retains and displays the supplied final text by assignment, not concatenation. The affected generation1 explicitly logged `livePreview=False`; a separate preview-stop timeout can leave its worker retiring while final work begins, but cannot explain this preview-disabled case. No duplicate final submission was found in the inspected path; intermittent races and audio/engine repetition are not disproved. The standalone comparison deliberately ran both modes sequentially and bypassed controller request admission, so it does not validate the normal queue. Next evidence should correlate content-free capture/final-engine/recovery events in the real path; no production instrumentation, further recording or installation has been performed or approved for that step.
- **2026-12-02 package rebuild:** after the direct-bin solution build, the latest Debug Visual Studio MSBuild extension/dependency Rebuild completed at 14:45 local directly into repository-root `bin`, with automatic deployment disabled (existing analyzer warnings remain). The VSIX is `bin\VsCopilotChatVoice.VisualStudio.vsix`; strict verification passed against that same output directory for version 0.5.102 and all 20 runtime payload files (2,037,305 bytes). Future builds use `bin` directly, without new `.n*`, `wire*` or timestamped output folders; disposable test preferences belong in the OS temporary directory. No installation, Visual Studio restart or additional regression execution was performed by the latest package-only rebuild.
- **Build-output cleanup:** removed 47 inspected obsolete build/test directories, including the dated package subfolder and old `bin\wire17` / `bin\wire18` outputs. Windows refused deletion of two binaries in `.n100-mw201`, so that directory remains. Preserved `.n101-pg1621` because the running Exp controller/pill use it, and `.n56-run120` / `.n99-retry-exp` because they contain isolated settings. No process was stopped or preferences deleted. The direct-bin actual-DLL playback check passes 247 assertions; broader runtime acceptance was not rerun.
- **Log cleanup:** removed all 138 inspected old, Git-ignored repository-root build/test logs after checking tracked-file status, active process references and exclusive access. Active VS activity logs and files outside that selected scope were preserved; no log content was read.

## 0.5.101 preview (paragraph-gap trial installed in Exp only)

- The VSIX manifest and extension package/file versions target 0.5.101, retaining the existing extension ID and CLR assembly version so the installer can recognize an upgrade from 0.5.100. The fresh paragraph-gap build below is installed in Exp only, replacing the earlier frozen 0.5.100 sentence trial. Main-instance installation still requires explicit approval.
- **Pre-commit verification:** fresh no-deploy Visual Studio MSBuild solution Rebuild (`.n101-c1644`), IDE solution build and strict 20-file package verification pass. Thirteen focused routes pass **2,548 assertions**: monitor 162, blocks 16, streaming 98, queue 533, automatic playback 220, actual-DLL playback 247, delivery 40, explicit ingress 485, reply binding 67, native subscription 29, reader model 379, synthetic capture 251 and package-guard fixtures 21. The synthetic reply-wait test passes 12 assertions; fallback block-conversion self-test passes 12 checks; both modified watcher scripts parse. Manual diff review found a new direct VS logging dependency in the reusable playback controller; routing diagnostics through the existing package-owned speech logger fixed the reproduced standalone playback failure. No further introduced blocker was found. Existing compiler/analyzer warnings remain. Exp still runs the live-tested `.n101-pg1621` package, not the later logging-only correction; no new deployment occurred during verification. Known startup/headerless detection, cross-path watcher replay and repeated-text completed identity limitations remain open.

## Automatic read-aloud monitor trial (2026-12-01; installed in Exp only)

The receipts below describe successive trial stages. Their pending checks are superseded by later receipts and the pre-commit verification above.

- **Guarded sentence-start trial (installed in Exp only; multipart cases accepted):** internal streaming can split plain prose at conservative sentence boundaries once a following capitalized word has begun. An unclosed final fragment is still withheld. Proposed chunks must match across two eligible observations; every committed block's ID/kind/text/number remains an exact prefix during growth and finalization. Formatting, links, code, headings and list items retain the existing block-boundary behavior; ambiguous prose can still wait for a later block or completion. Ordinary completed-reply conversion is unchanged. Sentence chunks share the existing 60-block cap (final slot reserved for the truncation warning), so sentence-heavy replies can reach that cap sooner and incur more speech-command gaps. This is an onset-latency experiment, not a controlled benchmark or proof that generated sentences cannot later change. Build and pre-commit regression results are above; exhaustive native acceptance is not claimed.
- **Sentence-trial deployment receipt:** approved saved-document/idle preflight and graceful exit of Exp 33612/controller 110564 succeeded. Fresh `.n100-ss1524` no-deploy solution Rebuild and strict 20-file package verification passed; official Exp uninstall/install/configuration each exited successfully. Exp 68620 restarted at 15:31:32 local with controller 25448, without `-AutoRead`; installed hashes match the frozen 0.5.100 trial package. Startup activity reports ten package entries, zero errors and monitor started. Metadata bridge responds but no chat target is visible yet. No fallback watcher exists for this Exp; both normal VS instances remain responsive and unchanged. Current activity log: `%TEMP%\vcv-session-20261201-153132\exp-activity.xml`. No regression runs, speech triggers, settings changes, commit or push were performed by this deployment; user-driven sentence-onset/replay checks remain pending.
- **First sentence-trial attempt was blocked before delivery (15:34 local):** baseline exposed only headerless body/tool rows (`NoRetainedRows`). Responding was detected at 15:34:06.253, but no confirmed new turn was observed. A fresh assistant header/body appeared at 15:34:18.925/19.036; idle at 20.377 with 242 extracted characters. The new-turn guard correctly refused to infer permission from responding alone, so no delivery or speech event followed and sentence-start latency cannot be evaluated from this attempt. The newly identified reply now supplies a cache anchor for the next prompt. Two earlier metadata/capture connection IO errors were also logged; their relation to extraction is unproved. No automatic replay, restart or guard relaxation was attempted.
- **Next multi-paragraph attempt completed through the internal pipeline (15:36-15:37 local):** new turn at 15:36:04.807; first assistant body at 24.820; streaming Added at 28.585 (117 ms admission); first speech progress at 29.445. That is 3.765 s body-to-admission and 0.860 s admission-to-progress, or 4.625 s total, compared with 7.421 s on the preceding paragraph-mode sample. Different generated content/tool activity means this is not a controlled speedup measurement or exact audible-start timing. Stream finalized at 15:36:57.394 with six blocks / 1,128 extracted characters; playback completed at 15:37:17.256. No mismatch, incomplete-stream closure or second admission was recorded for this turn. User subsequently confirmed complete, repeat-free audible delivery, with pauses noted below. Initial startup/headerless new-turn detection remains a known bug; the second-prompt workaround is not acceptance of that behavior.
- **Audible follow-up confirmed at 15:39:** user heard all paragraphs and no repeats, but reported slight pauses between some paragraphs. In this run the two longest completion-to-next-progress gaps were 5.578 s and 10.031 s; the next speech commands were dispatched after additional body text became visible. These logs do not establish when the withheld text first became safely streamable or an exact audible gap. The case supports complete repeat-free delivery, not seamless playback or resolved startup detection. No additional tuning, regression execution or restart was performed for this observation.
- **Paragraph-gap correction (installed in Exp only; multipart retest accepted):** the 451-character body/tool snapshot stayed unchanged from 15:36:28.350 to 35.972, and the 772-character two-body/tool snapshot from 37.533 to 55.409. The planner withheld the last converted block until another readable block appeared, even across a following tool. Streaming now keeps separate assistant bodies on explicit paragraph boundaries and treats an immediately following identified tool as closing the preceding identified body, not the reply. The converter exposes blank-line-terminated blocks to the opt-in planner; one trailing newline, punctuation, a footer alone, an unidentified tool or an intervening unrealized row cannot close a body. Candidate equality across two eligible observations, fresh-body/new-turn admission, exact committed-prefix validation, stable-idle finalization and the reserved truncation slot remain. Growth and finalization use the same stream-specific text; ordinary completed-reply text/conversion and deduplication are unchanged. Build and pre-commit regressions pass as recorded above; the measured live case and user confirmation are below. This does not eliminate pauses caused by ongoing generation/tools or fix startup detection.
- **0.5.101 deployment receipt (16:34 local):** fresh `.n101-pg1621` no-deploy Visual Studio MSBuild solution Rebuild and strict 20-runtime-file package verification passed (2,037,305-byte VSIX). Exp 68620 had zero unsaved documents, the public metadata endpoint confirmed idle, playback had completed, and no controller recovery window remained; Exp and controller 25448 exited gracefully. Official Exp uninstall/install/configuration each exited zero. Installed extension, Reader, controller and PillHost hashes match the frozen package. Exp 111320 restarted at 16:34:27 with controller 112524 and no external read-aloud watcher. Startup reports nine package entries, zero errors and monitor started; the public bridge returns `Ok` with no chat target yet. The legacy PoC inspection pipe timed out during preflight; the separate supported public metadata endpoint succeeded. Normal VS instances 88896/36520 remain responsive with unchanged starts. Current activity log: `%TEMP%\vcv-session-20261201-163427\exp-activity.xml`. No regression execution, speech/microphone trigger, preference edit, main installation, commit or push occurred. Open Copilot Chat and generate a multipart reply for the user-driven pause/replay retest; the separate startup/headerless bug remains open.
- **First 0.5.101 multipart log check (16:37-16:38 local):** confirmed new turn at 16:37:03.650; first body at 24.739, stream Added at 26.261, first speech progress at 27.480. Body-to-admission was 1.522 s and body-to-progress 2.741 s; the preceding 21.089 s before first body is separate generation/tool/UI exposure time. Seven blocks / 1,259 extracted characters finalized at 16:37:55.300 and all seven speech generations completed by 16:38:10.573. Completion-to-next-dispatch gaps within this turn were 1,671 / 5 / 10 / 18 / 8 / 18 ms; completion-to-next-progress gaps peaked at 1.798 s. The previous trial had 5.578 s / 10.031 s progress gaps and 4.625 s body-to-progress, but different content/tool timing prevents a controlled speedup claim. No package errors or stream mismatch/closure failure was recorded. A subsequent stream followed a separately confirmed new turn at 16:38:24.387, rather than an unexplained replay of this one. Current audible completeness and pause improvement still await user confirmation; speech-progress events are not exact audio-device onset. No new code, regression run, speech trigger or restart was needed for this read-only check.
- **Audible follow-up at 16:39:** user confirmed shorter pauses and no repeats for the 0.5.101 multipart retest. This supports the paragraph-gap correction for this case, not exhaustive acceptance or seamless playback for every reply. Keep the current Exp trial; startup/headerless detection remains unresolved and regressions/manual review remain pre-commit gates. Nothing committed or pushed.
- The monitor now switches from its normal 300 ms poll interval to a 100 ms interval while the chat is responding, a new turn is observed, or a reply stream is active, then returns to 300 ms while idle.
- Reply delivery is now gated on observing a confirmed new user turn after baseline. A delayed older reply exposed by WPF virtualization cannot be read merely because the chat later reports `responding=true`; if turn identity remains unavailable, the monitor fails closed.
- After a new turn, the monitor freezes the known row identities at that boundary. Every streaming/completion snapshot must contain identified assistant bodies outside that baseline; newly realized body markers on already cached post-turn rows remain eligible. Old, mixed or unidentified bodies stay blocked, even after a valid snapshot. Text hashes and inbox duplicate protection remain unchanged.
- Content-free monitor timing events record responding detection, new-turn detection, first assistant text visibility, and fast/normal polling. Reader diagnostics also record speech command dispatch/acknowledgement, first speech progress, and completion.
- The external UIA fallback now keeps the two-matching-complete-snapshot guard but polls at 500 ms while idle and caps active/candidate settling at 250 ms. Its watcher log records first-complete, metadata-validation, and native-delivery timings. The polling changes remain diagnostic/trial behavior; the focused assertion result below covers the internal monitor, not external-watcher acceptance.
- The stale-body guard passed the focused monitor probe (142 assertions) and fresh no-deploy Visual Studio MSBuild solution Rebuild. Strict package and installed-payload verification passed for `.n100-sb1345` (0.5.100 / 20 runtime files). Official Exp replacement/configuration succeeded; Exp 67128 restarted at 13:51:51 local with controller 108480 and watcher 78320. Startup activity reports eight package entries, zero errors and monitor started. The metadata bridge responds but exposes no chat target yet; open Copilot Chat and let baseline settle before a new-reply retest. Both normal instances remain running; no main installation, commit or push occurred. Live stale-body acceptance remains pending.
- **Retest failed for latency:** the new assistant row was cached without a body marker at 14:02:10.175 local; its marker/text appeared at 14:02:10.284. Comparing against the immediately preceding poll therefore blocked internal delivery. The external watcher delivered at 14:02:39.428; first speech progress occurred at 14:02:40.717, just after the user's report. This does not prove audible output. The corrected frozen-boundary comparison passes 155 monitor / 44 streaming assertions, including delayed marker realization, repeated stable polls and fallback to old/mixed/unknown rows. Its deployment is recorded below; live acceptance remains pending.
- **Combined correction installed in Exp at 15:00:41 local:** fresh `.n100-tb1452` no-deploy solution Rebuild includes pulled commit `9590a24` (six-second microphone startup) and the frozen-turn reply guard. Before the user deferred further regression runs until pre-commit, the approved focused capture/monitor/stream probes passed 251/155/44 assertions. Official Exp uninstall/install/configuration each succeeded; installed hashes match the verified 0.5.100 / 20-file package. Exp 33612, controller 110564 and watcher 79764 are responsive. Startup activity reports nine package entries, zero errors and monitor started; bridge responds with no chat target yet. Open Copilot Chat, let baseline settle and generate a new short reply with Speaker enabled. Normal VS instances were not restarted or updated; no commit/push or audible-success claim. Current log: `%TEMP%\vcv-session-20261201-150041\exp-activity.xml`.
- **Short-reply live retest passed at 15:04 local:** user confirmed audible read-aloud and faster response. Internal monitor captured the turn baseline, accepted the newly realized body at 15:03:58.101, observed idle at 58.326, offered at 58.550, and delivered `Added` at 58.661. Speech command dispatched at 58.680; first progress occurred at 15:03:59.958 (1.86 s after body visibility / 1.63 s after idle, versus about 30 s in the preceding failed trial). New-turn detection to first body was 9.54 s, separate from delivery/playback overhead. The external watcher later received `Duplicate` at 15:04:20.115; the fast path was internal, not fallback. Package errors remain zero. This confirms one short-reply case, not repeated-text, long-reply, virtualization or Speaker-transition acceptance; further regressions remain deferred until pre-commit.
- **Replay diagnosed; external fallback stopped with approval at approximately 15:10 local:** a seven-block internal stream finished playback at 15:06:40.231, but the external watcher admitted another seven-block reply as `Added` at 15:06:56.371 with matching per-block character counts. Internal streaming uses a random stream ID whereas external completed delivery uses a content-derived ID, so catalog identity deduplication does not correlate the paths. No subsequent internal new-turn event was recorded. Exact watcher 79764 exited; no fallback watcher remains for Exp 33612, and Exp/controller remain responsive. This is a current-session mitigation, not a cross-path deduplication fix: `-AutoRead` can start the redundant fallback again. Continue live testing with only the internal path; do not lower stability guards for latency. The longer reply took 5.48 s from first body to first speech progress, including 4.00 s before stream admission; the logs do not establish that paragraph-wait time is reducible processing overhead.

## 0.5.100 preview (reviewed and built; not installed)

- Includes the combined reader recovery, recovery retry, pill appearance and package-managed controller work below. Manual pre-commit review found
  five introduced issues; all five are fixed with regression coverage before the approved commit/push.
- Both launch helpers explicitly disable capture when neither `-EnableMic` nor `-PackageController` is selected. Package-managed capture remains a
  separate supported mode. `-NoInsert` now survives that path and prevents draft insertion; normal installed insertion remains unchanged.
- Controller shutdown serializes with Start preparation and rechecks the current stop request/activity after asynchronous idle checks. A withdrawn
  stop request or newly admitted operation cannot be cancelled by a stale idle result. Clearing a saved pill-colour override persists before focus-loss
  display restoration. Default-output VSIX builds now resolve PillHost payloads from its own project output rather than the controller's directory.
- Fresh combined and default-output Visual Studio MSBuild Rebuilds and the IDE solution build pass. Twelve targeted routes/guards pass **7,183
  assertions**, including deterministic shutdown interleavings, actual-DLL colour clearing, launcher gates and package output checks.
  The final combined sweep passes **27 routes / 10,583 assertions**; the separate launcher-gate check passes 48 assertions. Strict verification
  confirms version 0.5.100 and all 20 runtime payload files. Existing compiler/analyzer warnings remain; these are not exhaustive native acceptance.
- Distribute the **Debug preview** VSIX: Release compiles these preview feature gates closed. Normal installed Debug self-enables unless an existing
  explicit opt-out disables a feature; the legacy user-environment opt-in helper is not required. Manifest compatibility remains x64 Visual Studio
  2022/2026 (`[17.0,19.0)`) with .NET Framework 4.8+. Version 0.5.100 upgrades 0.5.99 without changing the extension identity.
- User approved commit, push and a fresh post-commit VSIX rebuild/publication to ignored `bin`; installation remains manual. Close the target Visual
  Studio instances before using the installer and select compatible instances. A normal-hive installation does not also update the experimental hive.
  The running Exp still uses the live-tested 0.5.99 `.n99-wi197` build; no instance was restarted or updated for this review. New 0.5.100 fixes are
  offline-verified, not native-accepted. Live recovery retry/focus/keyboard and pill colour/transparency/inheritance acceptance remain pending.

## Ordered transcript recovery (2026-11-30; installed in Exp, reproduced case passes live retest)

- Diagnostic Exp streamed three blocks at 18:37:42-49 local, then header virtualization exposed `4,5,6,new,new,7`. Recovery required contiguous cached
  rows and rejected new tool/body rows before the retained footer. Chat became idle; extraction stayed unavailable and the stream closed at 18:38:14.
- Recovery now requires every retained suffix identity in order, permitting new identified rows between them. The current first row must still anchor
  in the cache. Missing, reordered, duplicate or unidentifiable overlap remains unavailable. Bounds, turn classification, chat reset, baseline,
  responding, stable completion and already-spoken-prefix guards are unchanged. No cached-only completion or replay is introduced.
- New monitor and streaming reproductions failed before the production change and pass afterward. Coverage includes the exact measured identity map,
  actual offscreen WPF peers, immediate stable-paragraph streaming, held-back final text, idle/stability gates, no replay, changed-spoken-text refusal,
  later user-turn boundaries and row/character limits.
- Fresh combined no-deploy solution Rebuild (`.n99-wi197`, `obj\watchinsert197`) and IDE test-project build pass. Seven focused routes pass **2,498
  assertions**: monitor 139, streaming 44, blocks 16, queue 533, automatic 220, actual-DLL playback 247 and Settings 1,299. Parallel pill-style sync
  also passes 127 assertions. Strict package guard passes for version 0.5.99 / 20 runtime files. Existing unrelated warnings remain.
- After approved saved-document/idle/recovery preflight, old Exp 32344 and controller 67496 exited gracefully. Official uninstall/install/configuration
  each succeeded. Installed extension, Reader, controller and pill-host hashes match `.n99-wi197`; extension SHA-256 is
  `078CFA3FB4BBF0284AC9480F1A6847A0DD03DC103FA949F87194234C512CFF35`. Exp 43396 started at 19:01:28.305 +05:30 and is responsive.
  Its dedicated `%TEMP%\vcv-session-20261130-190128\exp-activity.xml` initially reports ten package entries, zero errors and monitor started.
  Both normal instances, their installation and three protected shared preference hashes remain unchanged. Existing private preferences were reused.
- User waived another colour-button check; the optional UI verification was stopped and its cursor indicator restored. During that runtime validation,
  no settings edits, recording, target chat submission, main installation, commit or push occurred. Replies already displayed at startup are not replayed.
- **Live retest passed for the reproduced case:** the user reports multipart replies now reach Reader. The five-minute content-free watch recorded two
  progressively appended streams, each completing at seven blocks (19:06:45 and 19:08:37 local). Native recovery accepted interleaved identities such
  as `1,2,3,new,4`, then appended the newly stable block. Seventeen changed recovered summaries were logged; there were no stopped-stream or
  changed-earlier-paragraph failures and zero package errors during the watch. This supports the specific fix, not exhaustive acceptance or a measured
  UI-to-audio latency guarantee. The bounded watch completed; it is no longer actively monitoring.

## Live pill colour synchronization (2026-11-30; included in combined Exp deployment, native acceptance pending)

- The user reproduced a saved Solution colour (`#FF8040`) with the live pill still blue. The capture-launched pill host was polling Global settings
  without a solution path; temporary Window overrides were also unavailable to that separate process. Saving/previewing the colour did not forward it.
- The owning VS now sends its effective Global/Solution/Window RGB and transparency on controller connection and settings changes, using the existing
  peer/session-verified pipe and a negotiated, bounded appearance-only frame. Reset, inheritance and solution changes use the same path. No solution
  paths or preference files are copied to the host, and no recording, transcription or insertion is requested by an appearance update.
- The controller retains the last style for idle/prewarmed/replacement hosts and sends it before the next Start. Once a capture host receives that style,
  its standalone disk polling cannot overwrite it. High Contrast still wins. Older controllers retain their previous behavior and receive no new frames.
- Isolated Visual Studio MSBuild solution/package build passes (`.nps-o1`, `obj\pillsync`, deployment disabled); IDE test-project build passes. Eight
  focused routes pass **3,414 assertions**: appearance sync 127, Settings 1,299, standalone style feed 25, pill protocol 434, capture frontend 614,
  pill isolation 223, capture backend 446 and offline input wiring 246. The strict 20-runtime-file package guard passes for version 0.5.99.
  New route: `& .\.nps-o1\VsCopilotChatVoice.Reader.Tests.exe --pill-appearance-sync-probe .\.nps-o1\VsCopilotChatVoice.VisualStudio.dll`.
- Included in the freshly rebuilt `.n99-wi197` combined extension/controller/pill-host deployment above. Native orange colour/transparency while recording
  and scope Reset/inheritance remain unaccepted; no recording was performed by the deployment operator. Parallel Reader work is preserved.
  No production settings, draft, microphone, commit or push was changed by this fix.

## Pill colour preview and picker (2026-11-30; combined build installed in Exp)

- The hex textbox previews the pill colour with the transparency slider's alpha over the Settings page. Text and caret stay opaque and choose black
  or white for contrast against the blended colour. Inherited/default values remain visible in italic rather than low-contrast dimmed text.
- **Choose colour...** opens the standard Windows colour dialog, owned by the Settings window, with the custom RGB panel expanded; it is not limited
  to a fixed palette. It starts with the displayed colour, saves an accepted choice to the selected scope, and leaves transparency unchanged. Cancel
  changes nothing. Hex editing, inheritance and Reset remain available; invalid hex keeps the saved colour in the preview and retains the validation message.
- Theme changes refresh contrast; High Contrast uses system colours instead of the alpha preview. Speech and capture remain external and unchanged.
- Isolated no-deploy Visual Studio MSBuild solution/package build passes (`.npp-o1`, `obj\pillpreview`); actual-DLL `--settings-probe` passes **1,295
  assertions**, including custom RGB accept/cancel/failure, all scopes, RGB/alpha updates, inherited styling, contrast, High Contrast and keyboard order.
	The strict package guard passes (20 runtime files). The default-output packaging issue introduced in this batch is fixed in 0.5.100 above.
- The current combined `.n99-wi197` build includes the picker in Exp. The live Choose pill colour button was enabled in the preceding diagnostic build;
  the user confirmed the picker on 2026-11-30. This does not claim exhaustive native-dialog accept/cancel testing. Normal instances remain unchanged.
  The parallel reply-watcher work is preserved; no Reader source files were edited for this Settings change.

## Earlier reply-watcher diagnosis (2026-11-30; superseded by ordered recovery above)

- **Acceptance failed:** a new reply in Exp 38292 started a one-block stream at 17:48:02 local time, then extraction stayed unavailable until the
  explicit incomplete-stream closure at 17:48:26. A separate content-free observation found four body rows and an idle chat but no assistant header.
  The prefix repair below is insufficient; the precise rejected identity overlap has not yet been measured. A later C# inspection failed on EnvDTE
  COM type conversion before setting a breakpoint; it was detached, Exp remained responsive and the two original Settings breakpoints were preserved.
- **Diagnostic-only follow-up (now installed in Exp):** recovery now reports a fixed reason, pre-observation cache size, first anchor, required/matched overlap,
  and up to eight row-to-cache reference-index matches (`-2` missing identity, `-1` new identity, otherwise the cached row index). No object addresses,
  hashes, type names, reply text or identities are logged. Watcher summaries also include logical versus exposed row counts, raw body/tool/footer-marker
  counts and responding/baseline/stream flags. These are observations before that tick's gates, not inferred completion or permission to read.
  Extraction, stability, baseline, streaming and 20-second loss rules are unchanged. Only changed summaries are emitted.
- **Combined diagnostic build verified:** fresh no-deploy Visual Studio MSBuild solution **Rebuild** and IDE test-project build pass. Seven focused
  routes plus the log-checker test pass **2,482 assertions**: monitor 116, stream 33, blocks 16, queue 533, automatic playback 220, reader playback 247,
  Settings 1,295 (including the actual-DLL colour picker) and log checker 22. Strict package guard passes for version 0.5.99 / 20 runtime files.
	Fresh deployment output is `.n99-wd196`, matching intermediates `obj\watchdiag196`; its installed hash is recorded below. Existing warnings remain.
  This is diagnostic instrumentation, not a second fix. New-turn runtime rejection diagnostics and successful paragraph streaming still need acceptance.
- The next approved Exp installation must **Rebuild the current combined worktree**, preserving both agents' changes, rather than reinstalling the older
  frozen watcher package. Verify **Choose colour...** beside the pill hex textbox after relaunch. Preparing the diagnostic build does not authorize
  installation, restart, recording, chat submission or settings changes.
- Approved deployment preflight (2026-11-30): a fresh combined solution Rebuild in `.n99-wd196` / `obj\watchdiag196`, all 2,482 focused assertions and
  the strict package guard pass. The reusable `Request-ExpExit.ps1` defaults to unsaved-document counting; optional `-Close` checks exact PID/start,
  IDE path, RootSuffix Exp and saved documents before requesting graceful exit (no save/kill). Its stale/main refusals and WhatIf path were verified.
	Old Exp 38292 had zero unsaved documents and an idle chat; it and controller 83144 exited gracefully. Official uninstall/install/configuration each
  exited 0. Installed extension, Reader, controller and pill-host hashes match `.n99-wd196`; extension SHA-256 is
  `2955B187AC9E59922BCFBF429F7143E7D4871C99CB9DC7A7DFB98CBCCDF0DADE`. Exp 32344 started at 18:30:18.132 +05:30 and is responsive.
  Dedicated log: `%TEMP%\vcv-session-20261130-183017\exp-activity.xml`. Initial startup had nine package entries, zero errors and the monitor-started
  event; later two capture-input connection errors reported `System.IO.IOException (-2146232800)`. These are not evidence of a reply-monitor cause
  or a clean capture acceptance pass. User confirmed the colour picker. Both normal instances remain running and outside this deployment.
  Next: restore Exp if minimized, open Copilot Chat, let the baseline settle, then generate a new multi-paragraph reply. Existing displayed replies
  are intentionally not replayed. If capture stalls, report the time without toggling read-aloud, switching chats or restarting before diagnostics.
  No new-turn streaming success or second behavioral fix is claimed.
- A live C# breakpoint captured an active watcher with baseline complete, responding previously observed, and an open stream with one block sent,
  but the exposed transcript classified as `no-assistant-turn`. This proves extraction loss during that missed reply, not why the native header disappeared.
- The local fix retains a known turn's disappearing prefix only when current rows overlap the retained suffix in order by stable WPF item identity.
  It never matches reply text or guesses an assistant role for an unrelated headerless tail. Chat/context changes and monitor stop/start clear the buffer.
- Retention is bounded to 512 rows / 262,144 characters. Empty, reordered, non-overlapping or unidentifiable tails remain unavailable; no cached snapshot
  is treated as fresh completion. Source status is logged without reply text. Existing baseline, responding, stability and no-duplicate streaming gates remain.
- After 20 seconds of continuous extraction loss, an open stream is explicitly closed and logged as incomplete, even if responding is stale or unknown.
  Its identity is retained until normal retirement so the already spoken prefix is not replayed. Missing/unseen text cannot be recovered safely.
- Visual Studio MSBuild no-deploy solution/package build and IDE test-project build pass. Six focused routes pass **1,139 assertions**: chat monitor 90
  (including actual offscreen WPF peer extraction), streaming 33, block conversion 16, queue 533, automatic playback 220, reader playback 247.
  Build output is isolated in `.n99-wf194`; matching intermediate output uses `obj\watchfix194`, leaving the installed build's symbol path untouched.
- After explicit approval, old Exp 98412 (zero unsaved documents) quit gracefully and its controller exited. Official Exp uninstall/install/configuration
  refresh each exited 0. Installed payload hashes match the frozen `.n99-wf194` package (0.5.99; extension DLL SHA-256
  `5634ACCD97DE536418C5678D7B34C60F398E54DB7769112B3857EEF148C6AB1F`). Fresh Exp PID 38292 is responsive; its package log reports zero errors.
- **Live prefix recovery observed:** exposed rows dropped from 21 to 2 while the watcher retained the same four reply bodies / 3,765 characters and
  logged `source=Recovered`. Baseline suppression still skipped the reply already displayed at startup. A new complete reply's end-to-end reading
	subsequently failed as recorded above; do not infer end-to-end acceptance from this startup recovery alone.
- Existing private preferences were reused. Both normal VS instances stayed running, their installed DLL hash and three shared preference hashes
  are unchanged. No recording, target chat submission, settings change, commit or push was performed. Debugger is detached.
- Reuse `Test-VsPackageActivity.ps1 -AllowConcurrentWrite -MonitorStateLimit 8` for bounded content-free watcher states alongside entry/error counts;
	default output remains unchanged. The whitelist accepts both old summaries and the exact new diagnostic grammar, never arbitrary log descriptions.
  Run `& .\tests\Test-VsPackageActivity.ps1` for synthetic privacy/default/source/whitelist/order/limit/error checks; the owned fixture is removed.

## Recovery-button change (2026-11-30; 0.5.99 installed in Exp)

- The recovery window now offers **Try inserting again**, alongside Copy and Dismiss. It brings the originating Visual Studio window forward and retries
  through the usual identity, trust, focus, clipboard and draft guards. It never sends, even if automatic sending was enabled for the recording.
- Retry requires a known original chat and an unchanged draft revision; a different chat/instance or an edited draft is refused, leaving the transcript
  available for Copy or Dismiss. A failed retry uses the same recovery window. Confirmed insertion releases the retained text.
- If insertion might already have happened, retry is disabled to avoid duplication; Copy/Dismiss and the warning remain available.
- Visual Studio MSBuild isolated solution/package build passes; ten focused routes pass **6,099 assertions** (coordinator 490, surface 41, recovery 334,
  commit 203, clipboard 211, adapter 635, provider 2422, paste 468, actual recovery-form accessibility 39, settings 1256). The package guard passes for
  version 0.5.99 and its 20 runtime files. The controller also builds successfully through Visual Studio. Ordinary full IDE Build Solution remains
  blocked by the earlier packaging paths looking for PillHost files in the controller's default output; the isolated shared-OutDir build avoids that
	pre-existing layout issue without changing packaging. Live button/focus/keyboard acceptance is pending.
- With explicit user approval, official Exp uninstall/install/configuration refresh each exited 0. Installed 0.5.99 extension, Reader, controller and
  pill-host hashes match the frozen package. Fresh Exp PID 98412 and external controller PID 20172 are responsive; the dedicated activity log has
  seven package entries and zero package errors. Private ignored `.n99-retry-exp` preferences use the existing engine/model in place, with automatic
  Send and speech off; no recording or insertion was performed. Three shared preference hashes remain unchanged. Both normal VS instances were left
  running and their installation was not changed. No commit or push. Historical Exp-only statements below describe earlier testing, not the current
  main-instance installation.

## Historical candidate: 0.5.94 (then installed in Exp; manual acceptance largely done, 2026-11-29)

This candidate replaces the 0.5.44 state below. Everything runs in the experimental (Exp) instance only; nothing is installed in the
main Visual Studio instance and nothing is pushed. Speech synthesis, microphone/computer-audio capture and transcription stay in
external processes; the extension never searches for, downloads or bundles an engine, model or voice.

### Read aloud (automatic reading of finished replies)

| Behavior | Detail |
| --- | --- |
| In-process reply monitor | While read aloud is on, the extension watches the Copilot Chat transcript from inside Visual Studio (WPF automation peers, a look every 300 ms, only the tail of the chat is read). No helper script or separate watcher is used. A reply is handed to the Reader after three consecutive identical looks, and only if the monitor saw the chat respond since its baseline. |
| What is never read | The reply already on screen when monitoring starts, replies of an older chat that is opened or switched to (the baseline is retaken until the transcript has been stable for about 1.5 s), and replies that appear without the chat responding (reloads). An identical repeated answer after a new question is read. Short replies without a footer are read. Code blocks are skipped ("Code block omitted."), tables become bullets. |
| Reader window | Opens without taking focus when a reply is delivered. With nothing delivered yet it shows "Waiting for the next reply". Concise/Detailed tabs are gone (see Removed). The Voice, speed and volume strip is collapsed by default; changes apply from the current word within about half a second. |
| Show the Reader window while reading | Settings option (on by default). Closing the Reader window unticks it and replies are then read in the background. Ticking it, or the View menu entry, shows the window again with the latest reply without re-reading it. Unticking while the Reader is open hides it and keeps reading. |
| Pause rule | A new reply that arrives while a reading is paused ends the pause: the paused reading is dropped and the new reply is read. Stop clears the queue as before. |
| Start-up speed | One speech worker is kept ready (started and warmed up with a silent utterance) while read aloud is on and no recording is running; the log shows `used the ready spare (waited 0 ms)`. Measured 0.05-0.15 s from the Reader showing to the voice starting (was about 2.2 s); about 0.4-0.5 s from the finished text to speech. |
| Recording | Starting a recording stops reading and retires idle speech workers (by design); replies that arrive during a recording are held until it ends. |

### Dictation

| Behavior | Detail |
| --- | --- |
| Engine and model are user-chosen | Settings > Transcription: path box plus Browse for `whisper-cli.exe` (whisper.cpp) and a `ggml-*.bin` model, saved in the Global scope, with on-page instructions, validation (existing absolute `.exe`; model starts with the ggml signature; relative/UNC/quoted paths refused) and a warning when the engine file is not named `whisper-cli.exe`. Dictation is off ("Dictation is off. Choose ...", pill "Dictation is not set up") until both are valid. The controller reads the choice at every start (`--use-settings`). |
| Recording key | In Toggle mode a Ctrl tap starts a recording on the clean RELEASE of Ctrl, and only if no other key or mouse event happened while it was down. Visual Studio handles shortcuts such as Ctrl+V itself, so only the other key's release may reach the chat; that also cancels the tap. Ctrl+V, Ctrl+C, Ctrl+X and the like no longer start a recording or stop a reading. Hold mode and the Mic button still start on the press. |
| Ctrl and Mic interoperate (Toggle) | A recording started with either can be stopped by the other (a Ctrl tap or a Mic click). Hold mode keeps strict ownership. |
| Live transcript | Passes use plain greedy decoding and a clip-length audio window and refresh after 0.4 s of new audio: about 0.5-0.8 s per pass (was 1.9-3.1 s); the first text appears about 2-3 s after speech starts. |
| Shorter audio window (on by default) | For a final pass over a recording of up to 20 seconds, the engine's audio context is limited to the clip length plus 3 seconds (`-ac`), instead of its full 30 s window. Offline medians on `base.en`: 2.6 s clip 1.98 s -> 1.03 s; 8.1 s clip 3.31 s -> 2.28 s; about 20 s clips no gain. There is no Settings entry; `fastTranscription="false"` in the global settings file switches it off. |
| Insertion | The chat input is found with a full-window read at the start and re-read from its chat panel only afterwards (cached for 4 minutes, full read on any failure); every read still re-checks the bound input's identity. If the clipboard holds a format that cannot be saved, the text is typed in 16-character chunks instead of pasted (clipboard untouched). Controller log lines now carry times and `insertion-typed-fallback ... chars= typeMs= verifyMs= verifyReads=`. |
| Focus and foreground | If Visual Studio is not the front window (or the input lost focus) when the text is ready, insertion refuses and the text goes to the recovery control; the controller waits up to 60 s for Visual Studio to be foreground. The pill hides itself while another window covers it; the recording continues. |
| Settings | New global-only keys: `transcriptionEngine`, `transcriptionModel`; new scoped keys: `livePreview`, `recordLimit` (10-300 s, default 120), `recordingSource` (Microphone or ComputerAudio), `showReader`. Older `concise` and `fastMargin` values are tolerated, ignored and dropped on the next save. |

### Removed

The Concise version is removed: the Prefer-Concise setting, the automatic first-sentence excerpt, the Reader's Concise/Detailed tabs and the saved reading mode (the old `reader-version.txt` is no longer imported). Ask Copilot for short replies in your prompt. Lower-level plumbing (the optional `concise` field of the reply message, version switching inside the playback controller, and the standalone Reader prototype with its tabs) is intentionally left in place and unused by the extension.

### Measured on the user's machine (Exp, 2026-11-29)

| Step | Result |
| --- | --- |
| Reply finished -> Reader shown | about 0.3 s after the third identical look |
| Reader shown -> voice starting | 0.05-0.15 s (spare worker ready) |
| Final transcription | about 0.35 s per second of speech (noisy 0.2-0.35); 3.3-6 s for 5-20 s of speech |
| Insertion (typed fallback) | 2-4 s: about 0.15-0.9 s sending keystrokes plus one 1.2-2.5 s read to verify the draft |
| Send step | about 0.5 s |

### Verification and known gaps

- Offline probes on the final build (isolated Debug output): settings 1227, input foundation 337, chat monitor 51, reply blocks 16, transcription 211,
  transcription setup 22, UIA provider 2361, UIA adapter 635, paste 468, commit 203, recovery 334, native reader 962, native reader accessibility 77, capture wiring 614, plus the queue, playback, delivery and speaker routes.
  Already failing before this work and unchanged: `--input-pill-probe`, `--gesture-probe`, `--speech-capabilities-probe` (a timing test) and `--input-read-aloud-probe` (cannot load a Visual Studio assembly in the test environment).
  `--input-insertion-coordinator-probe`, `--voice-runner-probe` and `--input-pill-isolation-probe` fail only while an Exp with its controller is running and passed with Exp closed.
- Streaming read aloud (0.5.85): while the chat is still writing a reply, its finished paragraphs go to the Reader as one reply that grows; reading waits at the end for more and finishes when the reply does. A paragraph still being written is held back. It saves little with Copilot Chat today, because the chat showed a 1864-character reply in a single step; it pays off only if replies appear in stages. Insertion is about 1.5 s (paste) and 1.9 s (typed) since 0.5.84. 0.5.86: the Reader scrolls to the word being read inside long paragraphs (confirmed live). 0.5.87: when the pill hides because another program covers it, the pill host logs that program's name, window rectangle and the sampled point (no titles); a Brave window over the chat area was confirmed as the cause of a hidden pill. Hold-to-talk and Ctrl combinations (Ctrl+C/V/X/A/Z) were tested live and work.
- Test dictation (0.5.88/0.5.89): a button in Settings > Transcription runs the chosen engine and model once on one second of generated silence (no microphone, nothing kept, stopped after 30 s) and reports in one sentence whether it works, including a hint when the engine cannot load its libraries. It is a diagnostic only and does not gate dictation. Confirmed live; the page no longer scrolls to the top when it runs (the button stays enabled while a test runs).
- Bring Visual Studio forward (0.5.90-0.5.94, on by default, no Settings entry; `bringForward="false"` in the global settings file turns it off): when the text is ready and another window is in front, or Visual Studio is minimized, the chat window is restored and brought forward before insertion. It does not take the front while a key was pressed in the last 1.5 s (typing elsewhere; the mouse is ignored, and only "a key was pressed" is noticed, between the end of the recording and the insertion) and retries about every 0.25 s while waiting, up to 3 failed attempts. A recording that started behind another window is re-bound once before inserting, and the focus step is retried 3 times (250 ms apart) because the input may not have focus yet or a modifier key may still be down. Tested live: three of four recordings inserted after waiting for typing to stop; the fourth was refused with NotFocused, which the focus retry (0.5.94) addresses (not yet confirmed live).
- Not done: an extra full-window read just before inserting, Hold-mode chord safety, a persistent Whisper server for the live transcript (see `docs\ROADMAP.md`).
- Computer audio as the recording source records whatever the PC plays (including other apps); use Microphone to dictate your own voice.
- Only the Exp instance has been used. Nothing is committed or pushed.

## Previous candidate: 0.5.44 (superseded by 0.5.82 above)

The current batch includes the TTS presentation/accessibility repair from43 and the requested
mode-dependent recording key. These changes are implemented and tested offline. Official44 Exp
installation, all four payload hashes, responsive startup and scoped live UI checks pass;
remaining microphone, audible and visual/accessibility acceptance is manual.

| Control or setting | Implemented behavior in44 |
| --- | --- |
| Read-aloud/TTS | A themed **T + speech waves** icon, replacing the generic speaker glyph. The existing toggle now has a visible latched On background/border and a clear Off appearance. Mouse, keyboard and native accessibility toggles use Checked/Unchecked, saving once; passive refresh does not save. |
| TTS On/Off | The existing saved policy is preserved. On permits automatic reading of admitted replies; Off stops speech, hides the reader and suppresses automatic reading/opening. Manual Reader Play remains separate. State failures are reported, with truthful disabled/rollback behavior. |
| Mic recording mode | **Click-to-toggle (default)** or **Hold-to-talk**, applying to both Mic and the recording key. Toggle: click/tap once to start, then click/tap again to stop. Hold: press and hold to record, release to stop. |
| Recording key | Replaces the misleading **Hold key** label. Left Ctrl (default) or Right Ctrl is the keyboard alternative to Mic while focus is in the attached Copilot Chat input. Tooltips and saved/error status use the new wording. Enter/Space on Mic do not record. |

Recording mode saves immediately with Global/Solution/temporary Window inheritance and Reset.
It applies to the next recording without restarting. An active operation retains its starting
mode, input owner and generation through capture/transcription/retirement; switching the setting
does not switch that operation or transfer it between mouse and keyboard. Esc/focus-loss/backend
cancellation, duplicate/repeat and shortcut invalidation remain fenced. Native Ctrl shortcuts are
not intercepted; a solitary Ctrl-down can provisionally start capture before a later chord cancels it.
**Recording never invokes Send.**

Changing which Ctrl key is used still requires a Visual Studio restart and Global/Solution scope;
temporary Window scope cannot change key identity. The existing `holdKey` XML field and inheritance
are retained for compatibility: renaming the UI does not migrate or rewrite profiles. Missing
`micMode` still defaults to Toggle without rewriting settings. Speech synthesis, microphone capture
and transcription remain external; no engine/model search, download or bundling is added.

### Combined44 verification and remaining acceptance

- Visual Studio MSBuild solution build passes with deployment disabled, isolated `.n44-o104` output
  and `.n44-t104` TEMP/TMP. Ten focused serial routes pass **2,939 assertions**: foundation326,
  gesture209, capture220, settings863, native capture-wiring610, offline wiring241, toolbar93,
  speaker persistence77, automatic policy211 and speaker state89. Native-DLL tests include keyboard
  Toggle/early stop, both directions of active mode switching, shortcut-safe stop taps, label/status
  accessibility, scoped persistence and failed-save recovery. These use fakes/isolated preferences,
  not a microphone, real draft edits or live hardware acceptance; this is not a full sweep.
- The **739,186-byte44 VSIX** passes version, strict entry allowlist, four-payload hash agreement and
  forbidden-reference checks. Scoped source/test whitespace review passes. Git reports its existing
  LF/CRLF conversion warnings; files were not normalized.
- **Authoritative automatic Copilot reply capture remains unproved.** Supplied completed flags and
  UIA transcript polling are not native completion proof. The watcher remains off; TTS UI repair is
  independent of this missing contract and does not claim to fix capture reliability.
- The user's42 Mic test worked intermittently, but start/stop reliability and post-transcription
  insertion delay remain unresolved and explicitly deferred. Do not treat that test as full acceptance.
- The user approved the final44 Exp replacement/restart/control check and current test-draft/recovery
  cleanup. Native TextPattern selection/Delete cleared only the approved2-character draft, with empty
  read-back and verified focus/pointer handback; no Ctrl chord or Send was used.
- Owned42 Exp12052 closed with exit0; controller33452 retired with exit1 and no remaining controller
  or pill process. The closed42 log contains12 capture/metadata connection errors, not a clean runtime
  pass. Existing diagnostics are retained; the deferred recording-reliability investigation is not resumed.
- Official44 uninstall60716, install77276 and UpdateConfiguration42000 each exit0. All four payloads
  in `18.0_063a2394Exp\Extensions\bg4rivth.qso` match the frozen44 VSIX. Seven protected shared
  preference hashes remain unchanged; old private42 settings are untouched.
- On recheck, Windows notification state5/guard clear allowed the approved44 startup. Exp93392,
  HWND0x61934 and controller82708 are responsive/ready, with seven package entries and zero errors.
  Diagnostics: `%TEMP%\vcv-session-20261128-102310`. Private `session files\dictation44-ui\settings`
  and paired `reader-version.txt` are used; seven protected hashes are unchanged. Watcher off,
  insertion enabled, never Send; no recording was requested by these checks.
- **Guard observation, not a verified fullscreen/presentation:** Windows notification
  state intermittently changes from5 to `QUNS_BUSY (2)`, which the helper labels FullScreenOrPresenting.
  The observed foreground VS window is normal-sized, with no menu/drag flag; no actual presenting
  application is established. Later clear checks allowed the empty chat and native-control tests,
  including the temporary-scope/recreation checks below. Final foreground/focus handback to main VS
  passed; the pointer was left alone after detected user input. Do not bypass the guard or alter
  Remote Desktop. The earlier fullscreen diagnosis was overstated.
- Live44 control checks pass: one uniquely attached Mic/TTS/Settings group; TTS actual mouse click
  Off-to-On and native accessibility Toggle On-to-Off; private global speaker=false/revision2 confirms
  exactly two saves across those actions and subsequent settings refresh/reopening. Recording key
  label/help and inherited Left Ctrl remain correct. This-solution Hold save/close/reopen and Toggle
  save/close/reopen pass without restarting; final Mic guidance is Click-to-toggle (default).
- Real keyboard Space with verified TTS focus passes Off-to-On-to-Off. Private global.xml ends at
  speaker=false/revision4: exactly two additional saves, no passive-refresh inflation. The focused
  On/Off42x33 crops differ at1,295/1,386 pixels; excluding a2-pixel edge,1,053/1,102 interior pixels
  differ. Original focused Off versus restored Off has zero differences. This verifies state-dependent
  rendering and exact restoration, not semantic glyph recognition or contrast compliance.
- Temporary Window-scope Hold overrides the saved solution Toggle immediately in native Mic guidance,
  remains effective while the editor displays solution Toggle, and is retained when Window scope is
  revisited. Recording key is disabled/inherited Left Ctrl there. Reset of **Window scope only** gives
  the explicit inherited-values acknowledgement and restores Toggle; final editor scope is This solution.
  Both private XML file hashes/count remain exactly unchanged throughout this temporary test.
- Creating another empty chat restores exactly one visible/enabled Mic/TTS/Settings group, TTS Off and
  effective Toggle, with no private XML change or extra save. Composer read-back remains empty.
  All three controls are keyboard-focusable and within the Exp window at the current150% DPI; live UIA
  exposes Rate -10..10, Volume0..100 and Font size10..28. No active Hold key label remains. These are
  accessibility metadata/layout checks, not Narrator output or other-DPI/high-contrast acceptance.
- Added read-only `scripts\agent\Compare-ScreenshotPixels.ps1` for reusable local exact-ARGB comparison.
  Syntax, positive/negative isolated fixtures, exact crop counts and unchanged input hashes pass.
  All owned screenshots/fixtures are cleaned up. The image provider still cannot display bytes;
  recognizable T-plus-waves glyph, Narrator and contrast remain unproved. No product source/payload was
  changed by these additional UI checks.
- Extended existing `Test-VsPackageActivity.ps1` with optional `-AllowConcurrentWrite` for active logs,
  preserving default behavior/output. Syntax, concurrent-writer/default-sharing fixtures, source/error
  and XML refusal guards, handle disposal and unchanged-input checks pass; the live55-entry/zero-error
  check also passes. Concurrent XML snapshots are non-atomic; partial XML fails explicitly, without retry.
- A final Visual Studio native-project build passes with deployment disabled. The four installed
  payload hashes still match the frozen44 package afterward; no reinstall or full offline sweep was run.
- Last automated runtime check:55 package entries/zero errors; controller ready with no new capture
  diagnostics and empty stderr. Its startup conhost/prewarmed PillHost remain, with no engine child.
	Seven protected hashes unchanged. Automated final state: TTS Off/global revision4, solution Toggle/revision2,
	no Window override, empty composer and settings open. At that point main VS was foreground, with no cursor session.
- Manual Test1 feedback: the user sees the TTS icon and finds the current gray On highlight acceptable,
  but reports the shared three-icon border barely visible in Dark theme. A familiar face/profile with
  waves was discussed as an alternative, not approved as a replacement. Contrast acceptance stays open.
  Current active fill/border use Windows ControlDark/Highlight resources; the group frame uses the VS
  ToolWindowBorder resource. Planned, not implemented: stronger neutral theme-derived group contrast,
  theme-consistent normal/hover/pressed/selected/focus/disabled styling for Mic/TTS/Settings, selected
  hover/pressed combinations and a non-colour On cue. Preserve the24-DIP group alignment and gesture
	behavior; recording/busy/error indications stay distinct. No visual-polish implementation or new installation yet.
  The automated Off/revision4 snapshot above predates the user's manual clicks; current state is uninspected.
- Manual Test2: the user confirms visible keyboard focus and Space TTS toggling work, but reports
  Mic/TTS/Settings are reached only after other controls. The local correction gives the owned group
  Local tab navigation and Mic0/TTS1/Settings2, binding its outer slot one-way to the adjacent native
  entry through wrappers. Native indices/gesture behavior are not changed; disabled buttons are skipped.
  Native Local groups remain atomic and None subtrees are excluded. Stable refresh updates the anchor
  without recreating the toolbar; native index changes propagate without waiting for refresh.
- The tab-order regression first fails against the uncorrected source. The corrected source passes
  the Visual Studio native-project build and isolated `.tab-o105`/`.tab-t105` no-deploy solution build;
  the final `--toolbar` route passes **147 assertions**, including real WPF forward/reverse candidates,
  disabled skips, native-index preservation, live binding, native groups and recreation. The public
  focus-preview probe cancels transfer and verifies the offscreen fixture remains inactive; no keys,
  speech or user preferences are used. **This source correction is not installed in Exp or live-accepted.**
  Frozen installed44 and its earlier verification receipts remain separate; no version bump, install,
  restart, commit or push was performed. The user explicitly requested no new Exp installation yet.
- Manual Test3: the user reports the Settings gear's keyboard Enter activation test passes.
	**Manual Test4 fails:** the user reports an insertion summary popup but no text inserted, and recovery
  appears behind VS. Read-only caption/controller/pill-window lookups find no currently exposed recovery
  window, so it could not be raised; no Copy/Dismiss, recording retry, input, restart or deployment was
  performed. The controller and Exp are still responsive. This does not prove the recovery was merely
  behind VS or that its transcript remains retained. Diagnose guarded insertion/recovery presentation
  locally, then repeat the same Mic test after a verified fix and separately approved Exp deployment.
  Do not retry recording yet; independent non-recording tests may continue. The broader deferred
  reliability/latency investigations remain parked; this newly reported insertion failure is not accepted.
- Manual Test5 passes: This-solution Hold-to-talk remains selected after Settings close/reopen,
	then Click-to-toggle is restored. Manual Test6 also passes: temporary Window Hold override,
  unchanged solution Toggle, retained Window Hold and Window-only Reset inheritance. No recording/Ctrl
	gesture was requested. Manual Test7 passes: Recording key is disabled/inherited in Window scope,
  enabled with the same key in This-solution scope, and labelled Recording key rather than Hold key.
	No key change/press was requested. Manual Test8 passes Font size keyboard adjustment, Settings
  close/reopen persistence and original-value restoration; no recording or Ctrl.
- Manual Test9 passes Settings Preview audible speech and Stop interruption. This is Settings audio
	acceptance, not automatic reply capture/reading or the failed Mic insertion case. Manual Test10
	passes the Rate+3/-3 Preview comparison and original-Rate restoration. Manual Test11 passes reduced
	Preview Volume and original-volume restoration. Manual Test12 passes alternate enabled-voice Preview,
  selection close/reopen and original selection/inheritance restoration. **Manual Test13 fails at step3:**
  after toolbar TTS Off, reopened This-solution Settings still shows the checkbox On. Original checkbox
  restoration is not yet confirmed; this is not a synchronization acceptance pass.
- Manual Test14 passes This-solution New replies selection, close/reopen persistence and original
	selection/inheritance restoration. Test15 passes Prefer Concise when supplied checkbox persistence
  and original-state/inheritance restoration. These check settings, not live queue playback or paused
	Reader version switching. Test16 of16 passes keyboard-only Settings Preview/Stop; this completes
  the pre-redeployment controls round, not all acceptance. No settings edits, recording or Ctrl. Finish
  the local repairs and scoped review before requesting combined Exp deployment. Failed Test4/Test13,
  tab/theme retests and broader Reader/hardware acceptance remain separate, not completed by this round.
- Additional Settings tab-order verification confirms two defects: Reset is the first tab stop despite
  its bottom footer position, and the Speech row traverses Preview -> Stop -> Voice instead of the
  displayed Voice -> Preview -> Stop order. Remaining field adjacency follows the visual section order.
  Live read-only Settings labels/positions agree; the installed native DLL freshly matches frozen44.
  `scripts\agent\Test-SettingsTabOrder.ps1` reuses the actual-DLL harness's isolated preference fixture
  and cancelled public WPF focus-preview probe. Frozen44 and current source show **seven visual-order
  mismatches** with all20 controls enabled; the default-disabled fixture shows **one** (Reset first),
  correctly skipping unavailable Preview/Stop/duck sliders. Both directions are checked, with zero
  save/error callbacks and inactive fixtures; no live keys, audio, clipboard or user preference changes.
  The helper accepts DLL/harness paths, expected control order and fixture dimensions. These are
  diagnostic failures, not tab-order acceptance passes. **Verification only: not fixed or deployed.**
  Track the Settings tab repair separately from the local in-chat toolbar fix; preserve native disabled
  skips, external process ownership and scope/inheritance when correcting it.
- **0.5.45 is installed in Exp (2026-11-28)** with the Settings tab-order repair, toolbar border, topmost recovery
  window, Test4 reason codes/diagnostics and the earlier Settings reopen/toolbar-group fixes. The isolated
  `Test-SettingsTabOrder.ps1` run on that DLL reports **0** visual-order mismatches (all controls enabled and
  default skips; previously 7 and 1). Live Test4/Test13/Test1 and manual Tab checks are still pending.
- Live 0.5.45 retest (2026-11-28): **Test13 PASS** (reported by the user). The Settings Tab pass could not be
  confirmed by eye: only Buttons showed keyboard focus, because the themed styles disable `FocusVisualStyle` and
  only the Button template drew its own cue. Local, uninstalled fix: accent keyboard-focus cues for ComboBox,
  CheckBox, Slider and a new TextBox style (`--settings-probe` **996**, reader accessibility 83, toolbar 147).
  Rendering/contrast unverified; needs the next Exp replacement. **Test1 (Dark): the user judges the new group
  border "visible enough"** (measured 1.75:1 from a screenshot; Light/state/High Contrast unchecked). The Voice
  ComboBox is squeezed to a stub in a narrow Settings pane (observed, untouched). Test4 Mic remains pending.
- **Test4 on 0.5.45 (2026-11-28): no insertion, recovery popup shown (and reachable).** New logs name the reason:
  `insertion-origin-unavailable:MetadataNoTarget`, with the bridge reporting `visible session lists=0`. The Exp chat
  was the blank "Agent" welcome view, and blank/history-only views have no supported live binding (ROADMAP). Earlier
  `targets=1` runs used populated chats. Hypothesis, not proven: a chat with a live reply is required. Retest in
  such a chat after the user resolves the pending recovery. The recovery text does not yet say a blank chat is unsupported.
- **Test4 retest 2 (2026-11-28, populated chat):** the bridge now finds the chat (targets=1), confirming the
  blank-chat cause of the earlier failures. Insertion still failed with `FocusLost` (the composer was not keyboard-
  focused when recording started) and no recovery window remained: a late Exp-side focus-loss cancel made the controller
  dispose the retained recovery, silently discarding the transcript (proven from code and the log trace). Local,
  uninstalled fixes: the controller no longer cancels a request whose recovery is pending, and a capture may start
  without composer keyboard focus (the origin window must still be foreground; the guarded focuser re-focuses the
  composer at completion). Adapter probe 597 assertions and a new `cancel-with-recovery` capture case (red, then green).
  Activating VS to paste from another foreground app is **not** implemented (it conflicts with the focus-loss cancel
  contract). Two pre-existing probe failures on the unmodified 0.5.45 build are unexplained: coordinator `success`
  (fake pill `PipeFailed`) and `--input-capture-probe` ("Foreign recorder did not release"). Retest needs a new Exp build.
- **0.5.46 live Test4 (2026-11-28):** capture started without the earlier `FocusLost` refusal (option 1), and the
  recovery popup stayed visible and topmost through Exp's late cancel (recovery retention works live). Insertion was
  refused as `ChatBusy` because Copilot was still in its "Working" state after replying (bridge `responding:true`), so
  the guard behaved correctly; Mic must wait until the response finishes or is stopped. Correction: the activity-log
  line "Capture input connection failed: IOException" about 1.5 s after Transcribing is Exp logging the controller's
  `Failed` terminal (`ChatInputWiring.cs:380-381`), not a broken pipe. A successful insertion is still unproven.
- **Insert while Copilot is working (2026-11-28, local, uninstalled):** dictated text can now be appended to the draft while
  the chat is responding or its state is unknown. It never sends or steers. The busy refusal was in four layers
  (coordinator, UIA helper/provider, commit policy, external-draft contract); each is gated by one opt-in flag that
  defaults off, so existing refusals and tests are unchanged, and only the insertion host enables it. Trust, identity,
  revision, empty-draft, foreground and read-back guards are unchanged and asserted. Probes: adapter 634, commit 200,
  helper 81, plus the full-stack coordinator busy cases. Next phases (approved design): opt-in scoped auto-send setting
  (default Off), carrying it to the controller, a real UIA SendButton step, then tests and a new Exp build.
- **"Send after inserting" (2026-11-28, approved design; implemented, installed only once 0.5.47 is):** an opt-in scoped
  setting (Global/Solution/temporary Window, **default Off**, Reset/inheritance, tooltip with the limits). When on, the
  dictated text is inserted and then sent **only if** the composer was empty, the chat is idle at that moment and the draft
  equals the inserted text; the Send button is pressed once through UI Automation and never retried. If Copilot is working,
  or you had typed something, the text is only inserted (a working chat is inserted into, never sent to, stopped or
  steered). Exp sends the effective value in the Start frame (exact optional seventh field); the controller builds the
  sender only when asked. The one new UIA press lives in `InsertionRuntime\UiaRealSender.cs`, pinned by source-scan tests;
  `UiaChatProvider.InvokeSend` re-verifies everything in the same STA operation. A found-and-fixed bug: the helper's send
  re-check had inherited the busy allowance. Probes: provider 2316, adapter 635, commit 203, settings 1059. Four
  child-process probes fail identically on older binaries (coordinator `success`, pill, capture, gesture); not caused by
  this work and unexplained. A speech slip in Agent mode can be sent unreviewed, hence opt-in; live check pending.
- Local Settings tab-order repair (2026-11-28): `SettingsView` now adds the scrolling form before the
  footer (root is a two-row Grid, Reset last) and adds Voice before Preview/Stop (two-column Grid),
  so Tab/Shift+Tab follow scope, Voice -> Preview -> Stop, the sections in order, then Reset. Layout is
  unchanged by design. New actual-DLL `VerifyTabOrderEditor` reproduced the failure before the fix
  (Tab from scope missed the visual order), then passes in both directions with disabled Stop skipped:
  `--settings-probe` **986 assertions**, isolated `.ts-o107`/`.ts-t107` no-deploy solution build,
  no audio/preferences/live UI. **Not installed or live-accepted:** installed44 is unchanged; the
  Test-SettingsTabOrder.ps1 rerun and live rendering check wait for the combined Exp replacement approval.
- Local toolbar border and recovery-window visibility (2026-11-28, both uninstalled): the shared Mic/TTS/Settings
  group border now binds to the theme neutral `CommandBarTextInactive` instead of the subtle `ToolWindowBorder`
  (no hard-coded colour; contrast in Dark/Light/High Contrast is **not** verified offline). The controller
  `RecoveryForm` is now `TopMost` (it was shown without activation and no owner, so it opened behind the
  foreground VS); it keeps its taskbar entry and `ShowWithoutActivation`. This is presentation only: it does
  **not** explain why Test4 inserted nothing, and no insertion/origin/draft/clipboard guard changed. Recovery
  form a11y probe 26 assertions, toolbar 147 and settings 986 pass in the isolated `.ts-o107` no-deploy build.
  Hover/pressed/focus remain VS `ToolBar` styles; the glyph alternative and a separate non-colour On cue are
  not implemented. Retest Test1 visually and Test4 after the combined Exp approval.
- Test4 diagnosis (2026-11-28, from retained content-free logs): both attempts stopped at origin resolution
  before any UIA write, clipboard change or Send. The44 metadata bridge reported `targets=0` in all13 snapshots
  (no rejected requests), while every earlier run on the same VS install (devenv.exe 18.13.12412.241, unchanged since 2026-11-18; the activity log labels it 18.0.12411.108) found one target; the controller
  mislabelled zero targets as `MetadataAmbiguous`. Why no visible `ChatSessionList` bound to
  `HarnessSessionViewModel` is **unproved**. Local, uninstalled: distinct `MetadataRefused:<code>`,
  `MetadataNoTarget` and `MetadataAmbiguous` reasons, plus a content-free bridge line naming visible session-list
  view-model types when none binds (contracts 138, bridge 209, input-recovery 324). Read that line on the retest.
- Local Settings reopening repair: the retained pane previously skipped reloading when the solution
  path was unchanged. It now flushes pending slider saves and reloads the selected scope on reopening,
  including temporary Window values and inheritance, without passive saves or replay. A failed pending
  save retains the edit and its error instead of being discarded or automatically retried. The new
  actual-DLL regression reproduces the stale checkbox before the fix; afterward the isolated
  `.ss-o106`/`.ss-t106` no-deploy solution build and `--settings-probe` pass **878 assertions** across
  all three scopes. Visual Studio native-project build also passes. No audio, user preferences or live
  UI in these tests. **Not installed/live-accepted:** include this in the later separately approved
  combined Exp repair and repeat Test13; do not retry it on unchanged44. No recording, Ctrl or restart.
- **Proposed, not implemented:** optional output-volume boost above the current100% speech-engine
  setting. The external worker applies System.Speech Volume directly and advertises0..100; raising
  the existing slider/protocol limit alone is invalid. Additional external audio gain/limiting would
  require an output/playback-path change and preservation of word timing, pause/resume/Stop, audio
  policy and cleanup. Keep current Volume0..100; any future separate boost must default Off, protect
  against clipping/distortion and reject unsupported gain explicitly. This is a future proposal,
  not an approved current fix, implementation or deployment. Check normal Windows/app mixer levels
  before attributing quiet output to the speech-engine cap; no system audio settings were changed.
- **Proposed, not implemented:** Ctrl + mouse wheel in the focused native Reader changes the existing
  Font size, updates the reply immediately and synchronizes the corresponding Settings value/scope.
  Reuse the existing10..28 range, one size step per notch and settled/coalesced saving; do not introduce
  a separate zoom percentage or checkbox. After implementation, add a short hint below Font size:
  "Focus Reader, then Ctrl + mouse wheel." Ordinary wheel scrolling remains unchanged; preserve
  playback/position, Follow intent, paused versions and external speech/capture. Focus is required
  before Ctrl so the gesture does not act as the chat recording key. Do not try this gesture yet;
  it is planned only, with no source implementation, deployment or acceptance claim.
- Next: deliberate Mic/recording-key Toggle/Hold gestures, audible TTS confirmation, glyph recognition,
  Narrator/TextPattern freshness and other DPI/high-contrast checks, then record actual results here.
  Intermittent Mic reliability/insertion latency remain deferred, not resumed by these UI checks. Installation/
  startup approvals are consumed; no relaunch is needed. The same scoped control check remains approved;
  no main installation, Send, commit or push. Deferred reliability/latency investigations remain parked.

### Installed42 evidence (does not prove44 live behavior)

42 implements request-scoped `inserted <guid>` pill dismissal only after verified insertion and
final cancellation sealing. Transcription-only completion retains its3-second notice, other terminal
durations and clipboard verification/restoration remain unchanged. No measured latency improvement
is claimed. Its ten focused routes passed3,484 assertions and737,650-byte package guard passed.
Official42 uninstall/install/configuration exited0 and all four installed payload hashes matched.
Its one-run replacement/restart approvals are consumed.

The desktop guard later cleared with Exp foreground; merely having Remote Desktop running was not
a blocker. Installed42 private UI checks passed inherited Toggle default, Hold save/close/reopen,
Toggle save/close/reopen and unchanged Left Ctrl selection; final composer read-back was empty.
Observed settings-check capture diagnostics were Idle/FocusLost, not recording requests. Later
user Mic tests and the final42 shutdown errors are recorded above.42 is now closed and replaced by44;
the new44 runtime startup evidence is above. The existing launcher supports optional paired
SettingsRoot/PreferencePath forwarded to Exp and its external controller; defaults remain unchanged.

## Historical candidate:0.5.41 (one user-confirmed real Mic insertion; pill dwell issue)

Live40 testing reached transcription but refused insertion with ClipboardUnsupportedFormats;
a later plain-text attempt refused ClipboardFailed. Recovery Copy also refused image/rich-text
clipboard data. Copying a word from Chat still included Rich Text Format and Xaml; only copying
from Notepad let the user recover the retained transcript. This is not an acceptable user workflow.

Candidate41 separates explicit recovery Copy from transient paste. Clicking Copy transcript
deliberately replaces the clipboard with Unicode text only, without reading or reconstructing
the previous image/rich/private formats. Owner/sequence, bounded lock retries, strict encoding
and exact text acknowledgement remain. Failed/uncertain Copy retains the transcript and never
automatically retries or rolls back another application's clipboard. The gated restoring smoke
and automatic paste keep their original-data preservation contracts.

Automatic paste now snapshots public HTML/RTF/Xaml byte formats unchanged, and accepts
round-tripping 24/32-bit canonical RGB BITFIELDS bitmaps as well as BI_RGB. Private/OLE handles,
unsupported compression/masks and the64-format/16-MiB bound still refuse. Native save/write/
restore and recovery Copy now log content-free stage/reason diagnostics.

Real testing reproduced a sequence advance from15094 to15097 when Windows closed a Unicode-only
publication and synthesized text aliases, with the same native owner still alive. Native publication
now closes to settle those formats, captures the owned post-close stamp, then reacquires with bounded
strict sequence/owner checks before acknowledgement. A competing writer still causes refusal.
The real paste adapter keeps its native owner alive through paste/restore and retires it on the UIA
worker; provider disposal is idempotent.

Isolated no-deploy solution and standalone insertion-helper builds pass. Four focused routes
pass3,176 assertions: recovery/paste211, insertion/recovery302, UIA paste439 and provider2224.
These are fake/generated-GDI tests, not live insertion proof. The logging changes initially
tripped source-string isolation checks; ordinary delegate calls and the updated smoke wiring
assertion preserve the existing no-Send checks. Real transient Save/write/restore now passes,
including exact original snapshot comparison after owner disposal, and restoring recovery smoke
passes on the current supported clipboard. No clipboard contents, keys, focus or audio were emitted
by those checks. The first failed probe's retained original was explicitly restored only after
verifying its exact owned marker, then the probe retired. No full41 sweep is claimed.

The approved official Exp replacement completed: uninstall96320, install94908 and configuration85752
each exited0; all four installed hashes match in Extensions\0q2snptu.izj. Exp80444 (HWND0x1511874)
and controller43436 are responsive, using41 with insertion enabled, never Send and no auto-read watcher.
Seven shared preference hashes stayed unchanged. Old Exp/controller and actual pill hosts retired;
the previously saved pill PID37492 was an unrelated console host and was left alone.

After the desktop safety state cleared, the real empty-composer smoke passed: TextPattern clipboard
insertion, exact read-back, exact-marker removal and original clipboard restoration. An independent
read confirmed the composer empty; foreground, focused control and pointer handback all passed.
Receipt: .n41-live-insert.json (45,859 ms, best-effort/non-atomic, never Send).

A synthetic transcript also passed the actual CaptureInsertionHost Prepare/Complete path against
real Exp metadata, frozen origin/revision, production focus, paste and verification guards, followed
by exact-marker cleanup and an independent empty read-back. Receipt: .n41-live-production.log.
An initial extra test input-stamp admission guard cancelled before writing; the corrected fixture
models an uncancelled request while leaving production guards unchanged. A later activation refusal
was handled by verified foreground activation, never by bypassing the desktop guard. Its final
handback restored foreground/pointer but could not verify the previously focused control.

Real generated bitmap/PNG/RTF/Xaml transient save/write/exact restore also passed, with the user's
original clipboard restored exactly. No clipboard preparation workaround was used. These are
synthetic insertion/clipboard proofs, not microphone/transcription or edit/switch/cancel acceptance.
The user subsequently confirmed one real Mic insertion; broader acceptance remains open. No Send
occurred in those synthetic checks. Four real capture requests
were cancelled during the synthetic-test windows. No Mic recording was deliberately requested,
but audio capture cannot be excluded: injected Ctrl+V/Ctrl+A can reach the enabled Hold-key observer.
The logs do not identify injected versus physical keys, so attribution is not individually proved.
The reproducible production fixture is saved in scripts\agent\Invoke-SyntheticInsertionProbe.ps1;
each run needs fresh approval, disabled capture/hotkey handling confirmed with -CaptureHotkeyDisabled,
and a caller-owned UI lock/quiet/focused-empty-composer safety block. Its missing-confirmation refusal,
PowerShell syntax and embedded C# compile pass; the new prerequisite and retention branch are not live-tested.

The activity helper hit an active-file sharing conflict. Startup had seven package entries/zero errors;
the latest shared-stream read has82 entries/two errors (TimeoutException then IOException).
An explicit controller reconnect followed at16:57:19.884 UTC; subsequent cancellations were acknowledged,
the last request returned Idle at17:05:12.788 UTC, and later observations remain Idle with both processes
responsive. Those diagnostic reads did not observe successful capture; the later user report accepts
one real Mic insertion. Main installation, commit and push remain untouched;
replacement/restart approvals are consumed. No full sweep or authoritative native reply capture is claimed.

## Previous candidate:0.5.40 (installed in Exp; live insertion failed)

Live testing of installed Exp0.5.39 identified two different insertion refusals after successful
transcription: a Mic mouse press transferred composer keyboard focus to the Mic button
(`FocusLost`); Ctrl-key recording preserved focus but the existing image clipboard was refused
(`ClipboardUnsupportedFormats`). The pill incorrectly described both as failed clipboard copies.

Candidate40 handles owned Mic preview mouse events before WPF ButtonBase can take focus,
without removing keyboard accessibility or weakening insertion guards. Failed insertion now
shows the existing retained-transcript Copy/Dismiss recovery guidance, not a clipboard-copy
failure; actual clipboard-copy failures remain distinct. The shared native paste backend now
preserves reconstructable 24/32-bit bitmap, PNG and metadata formats, bounded to64 formats/16 MiB
of snapshot data. Unsupported/private/rich-text formats refuse before mutation; clipboard
sequence/owner and original-data guards remain in place. Uncertain restoration retains the
original in memory and refuses another transient write rather than silently losing the snapshot.

No-deploy IDE/isolated solution and standalone insertion-helper builds pass. Five focused routes
pass **3,567 assertions**: Mic wiring430, insertion/recovery302, native recovery/paste178,
UIA paste439 and provider2218. These use fakes/generated in-memory GDI, not the desktop clipboard,
microphone or live chat. The initial test SDK resolution, misplaced test method and lease-count
assertion issues were corrected; the latter distinguished disposed ports from opened locks,
not a production resource leak. The730,482-byte40 package passes build-payload/version/hash
verification. No40 full sweep or live clipboard/insertion acceptance is claimed.

After the user confirmed recovery handled and approved one Exp-only update/restart, official
uninstall/install/configuration each exited0. All four installed40 payload hashes match. Old
Exp96424/controller90952/pill114532 retired; their attached exit codes were unavailable, not
claimed zero. Seven shared preference entries remained unchanged after close and restart.
New Exp70128 is responsive and external controller68464 uses the40 build, insertion enabled,
never Send. No watcher was running before shutdown and none was started for this Mic retest.
The Mic was not yet found in the new main-window UIA scope; open Copilot Chat before testing.
Use an empty composer for Mic, then clear the test draft before testing the configured Ctrl key
with an image clipboard. No new recording was initiated by the agent. Main installation,
commit and push remain untouched; the replacement/restart approvals are consumed.

## Previous implementation batch:0.5.31

Source candidate0.5.31 addresses the previously observed stale native Reader UIA TextPattern
after Concise/Detailed switching. A stable text-provider facade delegates every request to the
current document's native WPF provider, including requests through an already-cached TextPattern.
It preserves the same Reader control/peer, document ranges, saved choices and playback ownership;
document changes invalidate accessibility children and notify existing text listeners.

**Candidate 0.5.32 (2026-11-25, uncommitted):** after review, every document change now starts a new
generation of text providers, so a revisited Concise/Detailed document never reuses an adaptor bound to a retired
TextSelection (selection-change notifications). Installed in Exp only; source-level fix, not live-reproduced.
Offline evidence: isolated no-deploy build passes; native Reader 1,170, accessibility 83, playback 232 and settings 690
assertions pass; the full 60-route sweep passes 16,315 assertions (one earlier settings-probe run hit a transient
temp-file lock and passed on three reruns). Six process-spawning routes failed in the Claude tool shell only because
its console code page (65001) makes .NET Framework parents write a UTF-8 byte-order mark to child stdin; they pass
with a BOM-free input encoding (`[Console]::InputEncoding = [Text.Encoding]::GetEncoding(437)`). Live acceptance
(real-VS TextPattern, Narrator, DPI) has not been run.

**Meeting-aware Reader audio (0.5.36, new, unaccepted):** while another application (Teams, Zoom, a browser call)
holds the microphone, the Reader keeps reading and highlighting but mutes its own voice (default) or ducks it, chosen in
Settings > Online meetings (During a meeting: Mute / Duck to percentage / Ignore meetings; Meeting duck percentage, default
25%). Detection is a HEURISTIC: Windows' privacy ConsentStore marks an app as using the microphone; Visual Studio, VoiceType
and this extension are excluded; only application names are read, never window titles or call content; any failure means
no meeting. The policy is applied per paragraph when it starts, so a meeting that begins mid-paragraph takes effect at the next
paragraph. Browser calls count, and so does any other non-excluded app holding the microphone; a meeting with no app using
the microphone is not detected. Offline: settings probe 730 assertions (including mode/percentage inheritance, validation,
persistence and the pure mute/duck/off and detector decisions). Not yet checked live or audibly. The matching read-aloud skill
change (enable tts / enable auto tts) lives in the Visual-Studio-Copilot-Skills repo, uncommitted.

**Automatic reading and mic launch (new, unaccepted):** `scripts\agent\Watch-ChatRepliesAuto.ps1` observes the Exp chat
through UI Automation and delivers each NEW reply (Detailed-only, code blocks omitted) to the native Reader inbox. Its
completion detection is a HEURISTIC (footer present, chat idle, hash settled), not authoritative native proof, and can
deliver early or miss a reply. `scripts\agent\Start-ExpVoiceSession.ps1` starts Exp with the Reader/explicit-reply/metadata
gates, optionally the watcher (`-AutoRead`) and, only with `-EnableMic`, the external capture controller (whisper engine
and model used in place, guarded draft insertion, never Send). Nothing records until the in-chat Mic button/hold key is
used. Offline: the watcher's block conversion self-test passes (12 checks). Live behaviour is unverified.

Most remaining checklist items are final acceptance, not missing code. Automatic native reply
capture still lacks a verified source, policy Send still lacks the required guarded mutation
boundary, and the automatic pill watcher remains explicitly deferred. Do not silently weaken
those contracts or mark them complete to finish the checklist.

## Accepted historical milestone: manual copied-reply preview in Exp30

The following receipt describes30, not the currently installed39. Exp30 subsequently closed
with exit0 and seven unchanged shared preference hashes; its process/window IDs are retired.

Installed candidate0.5.30 implements the approved explicit **Read copied reply (Preview)** workflow
in the native Reader, with speech still external. The no-deploy solution build passes; focused
actual-DLL native Reader checks pass1,164 assertions and the standalone Reader route passes320
assertions/seven progress mappings with speech suppressed. The approved official Exp-only30
replacement/configuration completed with exit0 at each step; the719,730-byte/eight-entry package
passes its strict guard and all four installed payload hashes match. Owned Exp39876 is open and
with this solution and isolated preferences at that milestone. Windows reported FullScreenOrPresenting,
so automated input stopped before the copied-reply command. The user subsequently confirmed
audible copied-reply playback, closing while speaking and silent reopening with the highlight
exactly at its retained position. This accepts the scoped manual workflow, not automatic native
capture or broader release gates; no new Send was requested. The final live read found seven
complete package entries/zero errors, no direct speech worker and unchanged seven shared/three
private preference hashes. Later lifecycle monitoring confirmed graceful Exp30 exit as noted above.
It retains28's Alt-free shortcuts. Main installation remains untouched.
Previous Exp29 closed after its bounded public-service diagnostic returned no active session:
exit0,120 package entries/zero errors, no surviving direct children and seven shared/three private
Candidate27 was the
last full-sweep candidate at that milestone; no full-suite rerun was performed for29/30.
The later32 full-sweep receipt is recorded above.
The approved dashboard refresh includes the manual30 acceptance in the existing Phase 6 row:
92/113 complete (81%),16 in progress, two blocked and three open. No checklist item was added,
removed or promoted; automatic native capture remains incomplete. The previous reviewed local
checkpoint is4df52f8. This reviewed29/30 milestone includes source/tests/docs and the launcher;
instruction/graph/dependency changes and retained artifacts stay excluded.
Private Exp46084 is closed after scoped live27 Reader/established-speech shutdown acceptance;
its exact final worker35944 also exited0. Reader and Settings shortcuts were live-verified on25 below.
Prior24 established active-reader shutdown and26 observed-Starting shutdown passed with exact worker exit,
zero package errors and unchanged shared/private preferences. Automatic native reply
capture and broader release acceptance remain open. No main installation
or push.

### Accepted delivery milestone: manual copied reply in Reader

The explicit copied-reply path now reaches Reader and external speech without fixture delivery,
with user-accepted playback and retained silent reopening. The current implementation batch uses
compilation checks only; regression, Exp and hardware/manual acceptance are deferred to the final
testing phase. Do not repeat already accepted checks between implementation changes.

### Manual copied-reply preview (0.5.30, scoped live acceptance passed)

1. Copy a finished reply or a smaller selection as text.
2. Choose **View > Other Windows > Read copied reply (Preview)**. This explicit command reads
   Unicode clipboard text once, opens the native Reader and starts external speech.
3. Use the existing Reader transport to pause, navigate or stop. Reopening **Copilot Voice
   Reader (Preview)** uses the in-memory reply and retained position without reading the
   clipboard again or automatically restarting stopped playback.

The Debug/Exp native-reader opt-in is still required; this is not yet a normal-instance feature.
The heading explicitly says that copied text's source and completion are unverified. There is
no clipboard monitoring, clipboard writing, automatic native capture or fabricated chat identity.
Copied content is held in memory only, not logged or persisted. Speech uses scoped audio settings
and stays outside devenv.exe; explicit reading works with automatic Speaker Off and refuses active
microphone capture or unavailable settings.

Text is literal, including Markdown markers, code and XML-looking text. The limit is100,000 UTF-16
code units and128 nonblank lines, each presented as a paragraph section; CR/LF is normalized,
blank lines are omitted, and invalid Unicode/unsupported controls are rejected visibly.
Only Detailed is available. A saved Concise choice remains saved and displays the existing
missing-version warning/fallback rather than invented concise content. Supplied-reply arrivals
do not replace manually selected text; explicit Speaker enable with an available supplied reply
returns to the existing native policy. Focused offline checks use isolated preferences and fake
clipboard/speech seams; they do not prove the actual clipboard/menu or audible runtime behavior.

### Bounded public-contract investigation (0.5.29)

A bounded public-contract pass confirms that installed18.13 exposes
`ICopilotService.GetActiveChatSessionAsync`, session identity through
`ICopilotSession.GetSessionInfoAsync` and `CopilotSessionInfo.Id.Guid`, and
`ICopilotSession.SubscribeInteractionsAsync`. The documented `CopilotResponse` is final and no
longer updating; response-state Idle and the pre-final response-end hook are not substitutes.
Whether this public service reaches the actual VS-owned SDK-backed chat remains the specific
unproved link. Candidate29's `VSCOPILOTCHATVOICE_PUBLIC_REPLY_PROBE=1` additionally requires the
Debug/Exp native-reader opt-in. It waits at most three minutes for a trusted sole native target,
obtains only the public broker proxy/active session, compares session/client identities and,
only on a match, observes interaction event counts for fifteen seconds. It never reads reply
content or delivers anything, and disposes its subscription/session/proxy. Replay counts do not
prove a new reply. No native session creation, resume, Send or private-backend invocation occurs.
The approved live29 run reached the public proxy and active-session getter, which returned null;
identity comparison and subscription were therefore not reached. One Send succeeded and its input
cleared; an earlier user-input guard stopped before typing, independently verified empty before
resuming. No prompt or uncertain delivery was duplicated. Both installation/Send approvals are
consumed. No reply content was read, fixture delivered, Reader opened or speech started;
automatic capture remains disabled. Further API investigation is stopped at this bounded result.
The user approved the explicit manual-read fallback above after this bounded result.
`Start-IsolatedExp.ps1` now accepts optional `-SolutionPath` to open the solution at launch and
`-PublicReplyProbe` to enable this diagnostic; existing defaults and private preference guards remain.
Automatic native capture remains unproved; do not extend the investigation or substitute
authoritative UIA transcript polling for that missing connection.

### Explicit-reply refusal and pipe shutdown (0.5.27, offline and scoped live acceptance)

Scoped review confirmed that malformed supplied JSON, including the missing block `kind` from
the first26 fixture attempt, escaped the sender's existing error filter. The client now reports
the bounded InvalidDataException diagnostic, exits1 and sends no content to the consumer.
Real-client regressions cover malformed envelopes, missing kind, unsupported version and EOF,
then verify that a valid admission still succeeds without printing reply content or retrying.

A final rerun also reproduced a .NET Framework pipe-cancellation callback reaching an already
closed handle during server disposal. Server shutdown/deadlines now cancel owned I/O by closing
its stream, without competing native token callbacks. Cancellation is checked before invoking
the reply consumer and before acknowledgement; pending consumers retain their cancellation token.
There is no broad exception suppression or successful acknowledgement of unfinished work.

Isolated .n27-o89/.n27-t89 Visual Studio MSBuild no-deploy and final IDE project builds pass.
Four targeted routes pass2,055 assertions: explicit480/external speech-worker110/native1,145/
standalone Reader320, with speech output suppressed. The explicit route includes64 real-pipe
shutdown cases across listening, frame-read, held-consumer and acknowledged phases, plus an
incomplete-frame deadline. Two extra explicit-route runs each pass480 assertions. Strict package
verification passes697,714 bytes/eight entries/four matching isolated payloads. These targeted
checks alone were not a full sweep; the separately approved final sweep is recorded below.
Installed26 stayed closed through offline verification; its later approved replacement is below.

Installed18.13 public metadata exposes session interaction subscriptions, but their connection
to the observed VS-owned SDK chat backend is unproved. Its exact backend type is non-public in
the installed VSIX assembly; the public-contract helper correctly refuses that type. The response-end hook is documented as
running before a response may be allowed to finish, not as final completion proof. No provider
was enabled, existing messages read, live session resumed or transcript polling substituted.
The remaining scoped runtime/test/helper review is complete with no additional confirmed defect.
This includes capture-stop ownership, pane replacement, package/source links, settings/queue
persistence and the native/controller/toolbar/input regression deltas. The27 fixes above retain
their existing verified build/test/package receipts; this review increment changes documentation
only. Protected dirty instructions, graphs/dependencies and historical dashboards are outside
that review scope and untouched. The user then approved one final offline sweep: all60 serial
routes pass16,284 assertions with exit0. The saved JSON independently verifies60 unique positive
route records and the exact sum; a full output log is retained beside it in session-local
native27-review25-o90. A post-sweep strict package check confirms the same four payload hashes.
Expected injected-failure diagnostics appeared; this is not a zero-warning or live-runtime claim.
That one-run sweep approval is consumed; no deployment/dashboard/fixture approval is implied.
The user separately approved one27 Exp-only replacement. Official uninstall52120/install13404/
configuration43836 each exited0; all four installed hashes match in Extensions\vp2fsk53.ugp.
Private normal-audio Exp46084 reopened responsive under the standing lifecycle permission, with
zero owned Reader workers, seven unchanged shared preference hashes and unchanged private scoped
settings/version hashes. The startup monitor remains attached. No supplied reply, draft/Send,
microphone or live accessibility action occurred. Installation approval is consumed; this is startup/
payload proof, not live27 reply/shutdown acceptance. No main installation, commit or push.
The user approved one live27 supplied-reply/Reader run, then separately approved one harmless
Ready-only setup prompt after the empty chat exposed no native target. That prompt was typed
without clipboard use, exactly read back before one Send, and independently confirmed cleared.
Fresh pinned metadata then exposed one trusted idle target with replyFeed=false. The one fixture
was Added once, with no automatic playback. Its actual Reader opened Stopped/Detailed with zero
workers. Stopped navigation reached section two; manual Play reached observed Speaking with
external worker45072, followed by Paused. Concise and Detailed switches each remained Paused on
section two and saved the selected choice. An input-stamp guard interrupted the combined switch
block after Concise; Detailed was restored only after a fresh quiet-input check. Closing/reopening
preserved section two and Detailed, Stopped with zero workers/no autoplay. A second manual Play
reached observed Speaking/Detailed on section two with exact worker35944 immediately before
gracefully closing only Exp46084. Both exact processes exited0. The closed log has1,484 package
entries/zero package errors, no children, seven unchanged shared and three restored private hashes.
All four installed payload hashes still match; the original monitor confirms exit0/shared hashes.
UI indicators are cleared and all27 runtime/native/fixture IDs are retired. Both one-run live
approvals are consumed. This does not prove audible quality, every shutdown timing permutation,
automatic native completion or live TextPattern/Narrator accessibility. Those release gates remain
open; no dashboard/count promotion, commit, push or main installation occurred.

### Startup-in-flight retirement (0.5.26, offline and scoped live acceptance)

A dedicated STA actual-DLL regression reproduced late-launch cleanup depending on a dead
dispatcher against unchanged25. The controller now retains outstanding startup promises through
Stop, disposal and replacement. Strong native retirement awaits them alongside raw worker cleanup;
a superseded launch still cannot block an ordinary replacement from starting. A cancelled launch
returning after UI shutdown retires its own external session without posting to that dispatcher.
Ordinary commands remain dispatcher-affine; retirement exceptions/refusals remain explicit failures.

Isolated .n26-o88/.n26-t88 Visual Studio MSBuild no-deploy and IDE project builds pass. Seven
targeted routes pass2,381 assertions: native1,145/playback232/driver117/capture-stop75/
automatic211/queue533/binding68. The native route includes24 startup cases: manual/automatic,
pending launch/pending Speak acknowledgement, live/pre-disposed view, and retirement
success/exception/refusal. A separate controller race retains obsolete pending launches through
replacement retirement. Strict package verification passes697,714 bytes/eight entries/four payloads.
The user approved one26 Exp replacement: official uninstall15556/install30084/configuration45712
each exited0; all four installed payload hashes match in Extensions\yqgi0dbq.5hi. Prior25 Exp46852
closed with monitor exit0, six package entries/zero errors, no children and unchanged shared/private
preferences. Private normal-audio26 Exp16312 started with Speaker Off/no input or microphone
gates and unchanged preferences. A new Exp chat's harmless
Ready sample was typed without clipboard, independently read back twice, sent once and cleared.
Native metadata was trusted/idle with replyFeed=false. The first approved single fixture attempt failed
locally before delivery: its block JSON omitted required `kind` (use `paragraph` for these blocks).
No uncertain automatic retry occurred. After fresh user approval, the corrected fixture was Added
once. Ctrl+Alt+Shift+R opened its actual delivered Reader, Stopped/Detailed with zero workers.
One manual Play reached observed Starting with exact owned worker48912; Starting was rechecked
immediately before gracefully closing only Exp16312. Both exact processes exited0. The closed log
contains533 package entries/zero errors, no children remain, and seven shared plus three private
global/solution/version preference hashes are unchanged. The original monitor independently confirms
Exp exit0/shared hashes. UI indicators are cleared; all runtime IDs and the fixture ID are retired.

This accepts one live manual Starting-state shutdown, complementing24's established-speech case
and the24-case offline matrix. It does not distinguish pending process launch from pending Speak
acknowledgement in that live observation, prove every timing/failure permutation, authoritative
native completion, or broader release acceptance. Exp is closed; deployment/fixture approvals are
consumed. No full sweep, dashboard regeneration, commit, push or main installation occurred.

### Reader and Settings shortcuts (0.5.28 defaults; prior0.5.25 live receipts)

- **Ctrl+K, then Ctrl+Shift+R:** open Copilot Voice Reader (Preview).
- **Ctrl+K, then Ctrl+Shift+S:** open Copilot Voice Settings.

These are two-step, VS-global default bindings, not Windows-wide hotkeys or Ctrl+V chords.
Neither step uses Alt, avoiding Ctrl+Alt+Shift desktop click-through modifier gestures. A read-only
enumeration of the current running VS profile found no exact binding for either proposed chord.
Source28 replaces the old triple-modifier defaults; installed27 remains unchanged and new-chord
live routing is not yet verified. No personal keyboard settings were modified.
They invoke the same commands as View > Other Windows and preserve existing preview gates,
reply selection and no-autoplay behavior. Ctrl+V remains Paste. Existing custom keyboard mappings
or other extensions may conflict; review/reassign bindings in Tools > Options > Environment >
Keyboard. The following historical receipts apply to25's previous Ctrl+Alt+Shift+R/S defaults,
not28's new chords. Official25 Exp uninstall/install/configuration each exited0 and all four installed payload
hashes match in Extensions\dnwsqdeh.4bz. In private normal-audio Exp46852, the Settings shortcut
opens the actual SettingsView. The Reader shortcut invokes the existing Reader command and its
exact no-explicitly-delivered-reply notice; no supplied reply was admitted for this shortcut test.
This verifies routing, not populated Reader rendering or automatic capture. A bounded immediate
read-back verified the notice after earlier transient-dialog lookups went stale. Settings was
reopened by its shortcut and left visible, Speaker Off/no input or microphone gates.
Seven shared and three private preference hashes were unchanged; no Reader speech worker existed.
This25 run is now closed: its monitor reports exit0, six package entries/zero errors, no children
and unchanged shared/private preferences. Its runtime identities are retired; current installed26
startup and acceptance boundaries are recorded above.

Isolated .n25-o87/.n25-t87 Visual Studio MSBuild no-deploy and IDE project builds pass.
The VSCT compiler accepts both bindings; an exact XML contract check confirms the command IDs,
global scope, all three modifiers and single-step R/S keys. Existing actual-DLL native Reader
regressions pass941 assertions. Strict package verification passes697,202 bytes/eight entries/four
runtime payloads. Build checks alone do not prove live routing; the separate Exp checks above do.
Neither proves absence of conflicts in other installations or custom keyboard profiles.

Bounded PoC 1 uses Exp-verified external guarded-insertion and completed-reply observation
helpers; native atomic editing and a production reply feed remain unsupported. PoC 2
(native reader/external speech) is accepted with documented caveats. PoC 3 (0.3.2) is accepted
with a release-side adaptation: fake Ctrl capture, real two-process ownership and two live
Exp-instance handoff are proved. Physical Right Ctrl and early native shortcut/Esc down
remain unproved. These proofs do not activate the toolbar or implement a microphone.

Production decomposition approved 2026-11-21. Phase 1 metadata foundation (0.4.0) is implemented
and automated checks pass. The approved binding-ambiguity recovery fix and stronger negative
tests passed independent audit closure. Exp installation, native instance checks and the first
conversation's identity/status/epoch checks passed. Two distinct live chats, bidirectional instance
isolation and graceful task-instance shutdown now pass; Phase 1 metadata-only verification is complete.
No production reader migration, microphone, delivery or main-instance installation is enabled.
Phase 1 is committed and pushed as `9fca48c`. Phase 2 preparation has started: section 6 of
IMPLEMENTATION_PLAN.md now contains the approved source-grounded reader-migration breakdown.
It covers shared document/navigation/preference reuse, external pause/resume/seek, native presentation
and Exp acceptance. Part 1 extracts the existing speech-free document/navigation/preference types into
shared source compiled into Reader and VSIX. The standalone window and native sample preview are
unchanged outside the separate native-reader gate. The audited ownership increment is described below;
0.4.4 adds its gated prepared-fixture presentation; 0.4.5 corrects synchronous-notification reentrancy.
0.4.6 corrects accessible status/warning names; 0.4.7 closes Follow selection suppression; 0.4.8 fences
superseded native Click/same-version saves and restores focused reader-control Esc. Full native acceptance remains open.
The user approved/pushed part 1 as `da8fd78`, then requested continuation. Transport 0.4.2 adds
asynchronous bounded speech commands and actual external pause/resume acknowledgements; it is
verified and committed locally as `bdb1328`, not pushed. The independently audited owner increment
(0.4.3, checkpoint `556fdd9`) adds a single-reply playback controller and actual-DLL regression route.
The parent verified frozen 0.4.3 and 0.4.5 packages in Exp. Native 0.4.8 selection/persistence verification
is parked after two final-run failures; its package is preserved outside the repository, not installed.
Installed Exp is now0.5.26 with all four verified payload hashes; prior25 shortcut routing checks are above.
Current source retains the independently reviewed external speech-option boundary and captured-history
foundation, and now activates the Settings button through scoped speech/audio/appearance runtime settings.
The external worker remains the speech boundary; Mic/Speaker activation requires the separately documented preview gates. Settings is a dockable tool window
(`SettingsToolWindow` hosting `SettingsView`, floating by default, View > Other Windows > Copilot Voice Settings, also
opened by the chat-toolbar gear and a gear in the reader header). Like Tools > Options it has no Apply button: checkboxes,
combos and theme save on change and sliders save after a short debounce; Reset is the only footer button. Preview sits
beside voice selection and resolves inherited or engine-default voices. Its layout is titled sections
with a label column and a footer bar (status left, Reset right) styled by `VsThemedStyles`. Preview now keeps the worker
alive until it reports speech completion (the worker acknowledges options before it speaks, so tearing down on that
acknowledgement silenced Preview); the logic lives in `SpeechPreview`. The native reader preview
now follows the approved POC placement (header with Follow at right, version strip top-left, paragraph up/down rail beside
the text, centered Previous/Play/Next with Stop right-aligned beneath, then status) and MDL2 glyphs; a Close (X)
button sits at the far right of the header, and Concise/Detailed is a bordered segmented strip. Settings and the
reader no longer depend on Visual Studio's internal themed-dialog styles: the self-contained `VsThemedStyles`
(Button, IconButton, VersionChoice, RadioButton, CheckBox, ComboBox, ComboBoxItem, Slider) are driven only by
`EnvironmentColors` brushes, and disabled controls dim with opacity instead of painting the stock light plate.
Selected, hover and pressed states keep the normal fill and use an accent (`SystemHighlight`) border, because the
`ToolWindowButtonHoverActive`/`ToolWindowButtonDown` fills render as light plates in the real dark theme; the Follow
tint and the selected Concise/Detailed segment follow the same rule. The enabled chat-pane Settings gear uses normal
tool-window text, while ungated Mic/Speaker previews stay grey. Reader controls follow VS theme resources
dynamically and the reader re-applies its theme on `VSColorTheme.ThemeChanged` (a dark-to-light switch previously left
frozen dark brushes on the icon buttons); the Settings checkbox and slider use the theme accent (`MainWindowActiveDefaultBorder`, the colour behind the Tools > Options checkbox), also used for the selected Concise/Detailed segment (white text), button hover/press borders and text highlight; inherited (unset) solution-scope checkboxes show the inherited value dimmed.
Actual-DLL settings271, toolbar62, native626 and speech-options422 pass, including a real-worker Preview check
that the selected voice runs to completion. An audible, temporary real-voice run was heard by the user. Both windows
were reviewed visually outside VS in dark and light with stand-in theme brushes (temporary harness, removed). The
historical 0.5.7 build was installed in Exp (installed DLL hash matched the build) and the user confirmed the dark-theme
control look there; light/pink-theme and Settings accent checks are in progress. The Settings view is built in the pane
constructor and its store is created lazily, because VS restores a persisted floating tool window before package
initialization finishes.
Phase 3 implementation is committed locally as `8915abb`. Package-load verification, audible/audio and
theme/DPI/High Contrast/accessibility acceptance remain unconfirmed in the recorded evidence; the commit
does not prove those gates. Phase 4a now has an external-use capture core and isolated probes;
its independent audit remains pending. Phase 3 final work continues separately in parallel.


Phase 6 slice B source-links the slice A policies and new default-off persistence/delivery/driver
adapters into the external Reader. Opt-in factories require an injected preference root, exact-origin
reply source and acknowledged reader command port. Slice D binds that port to the external Reader
through an exact-opt-in factory and adds an injectable native-event subscription; no startup or
live native source is selected. Speaker remains disabled in the toolbar. See slices B/D below;
this is not live acceptance.
The in-memory captured-reply history foundation from plan section 3 is implemented and reviewed but unused,
while active Settings/native/source-reuse/production delivery gates remain parked. It enables no reply feed,
Speaker, queue policy or UI, and is not full Phase 6 acceptance.

In Visual Studio, use **File > Open > Project/Solution** and select
`VsCopilotChatVoice.slnx` (rather than **Open Folder**). No restart is required.
The solution contains:

| Project | Responsibility |
|---|---|
| `src\VsCopilotChatVoice.VisualStudio` | Thin VSIX (0.5.7 source; recorded Exp installation, remaining manual acceptance unconfirmed) with Settings wired through scoped speech/audio/appearance runtime settings, Mic/Speaker disabled, preserved reader PoC, gated native paired-fixture view/frame, independent gesture/metadata gates and bundled external speech worker. |
| `src\VsCopilotChatVoice.Reader` | Independent x64 WPF reader with Windows speech, word highlighting, sentence/paragraph navigation, pause/resume, Stop, Follow and Concise/Detailed selection; also runs headless as `--speech-worker <pipe>` or read-only `--speech-capabilities`. |
| `src\VsCopilotChatVoice.Capture` | x64 net48 capture library used only by the external regression executable; NAudio 2.1.0 default-device capture, bounded single-use lifecycle, WAV and PCM levels. Not referenced or bundled by the VSIX. |
| `src\Shared` | Speech-free reader model/pure block validation, speech framing/options, capability contracts/query and unused scoped-storage/captured-history foundations compiled into their consumers. Not a separate assembly. |
| `tests\VsCopilotChatVoice.Reader.Tests` | Executable reader, toolbar, bridge, speech-worker/capability/options, gesture, metadata-contract, shared-reader-model, actual-DLL playback/native-presentation, scoped-settings and captured-history regression routes; not a Test Explorer adapter project. |

The reader and tests were migrated from the audited session prototype, not from
VoiceType's dictation engine. The `ReadAlongTrial` namespace and sample labels are
intentionally retained during this foundation migration to preserve behavior.
Preliminary read-only VoiceType capture/runner/gesture/pill/clipboard comparison is recorded in
IMPLEMENTATION_PLAN.md section 6. Selective source reuse permission is recorded in
DESIGN_DECISIONS.md; provenance must accompany copying. This is not runtime parity proof,
and Phase 4a selectively adapts its capture, WAV and level logic only. No VoiceType app,
transcription runner, personal configuration, Whisper binaries or models are included.
The standalone reader still uses the prototype's pale-yellow palette. The gated native view uses
 dynamic owning VS/system resources; native reader controls and radio labels inherit the resolved
 Light/Dark/VS/High Contrast text and background brushes.
The 0.2.3 VSIX adds a conservative internal-WPF toolbar shell:
**Mic | Speaker toggle | Settings | Customize AI**, inside Chat below its message box,
not in the main IDE toolbar. All three new controls are disabled with explanatory tooltips
and accessible names; the unchecked Speaker is a preview, not a saved-state indicator.
The compact, flat icon buttons use toolbar styles and share a subtle rounded border whose
color follows VS theme resources; disabled glyphs use the system's gray-text resource.
The group is 24 DIPs high with no vertical group padding, 28-by-22-DIP buttons and unchanged
14-DIP glyphs, tightening the border to match the neighboring chat controls more closely.
Standalone Reader theming is unchanged. No dictation, automatic
speech, settings UI or delivery bridge is connected. Build and deterministic checks pass;
The user approved the 0.2.3 appearance in Exp; the full chat-recreation/theme/DPI/accessibility
matrix remains pending. Foundation 0.1.0 loading and initial
0.2.0 toolbar attachment were verified; the latter exposed dialog-style minimum-width expansion,
now covered by compact-dimension regression checks.
No main-instance deployment was performed.

### Native reader tool window PoC 2 (0.3.0 preview, Exp-verified)

**View > Other Windows > Copilot Voice Reader (Preview)** opens a floating tool window with Speak, Cancel,
a status line and a sample reply. Speak starts the bundled `VsCopilotChatVoice.Reader.exe --speech-worker <pipe>`
(on the first click) and the window highlights each word as the worker reports progress; Cancel stops speech
and ignores late worker messages. The IDE does not synthesize speech. It shows a prepared sample, not a
Copilot reply, and is not connected to the toolbar, the bridge or any microphone.
`VSCOPILOTCHATVOICE_SPEECH_SILENT=1` (set before launching VS) makes the worker synthesize to a null output for tests.
Verified in Exp on 2026-11-21: the command appears and opens the window floating; Speaking / "word N of 56" /
Finished / Cancelled status transitions; a second Speak after Cancel; audible speech with the highlight
following it (confirmed by the user); no error from this package in the activity log; the worker exits when
the Exp IDE closes; the floating window is restored on the next launch. Not yet tested: docking and
pinning, keyboard focus, live theme change, two instances, high DPI. See IMPLEMENTATION_PLAN.md section 6.
Installed only into Exp; no main-instance install.

### Phase 5 wiring slice 1 (0.5.8, small log fix in 0.5.9; offline only)

Debug + `/RootSuffix Exp` + exact launch value `VSCOPILOTCHATVOICE_INPUT_OFFLINE=1` connects the saved
Hold key and mic press/release to a separately started `VsCopilotChatVoice.InputController` process.
The mic is disabled unless that endpoint binds and one supported chat panel is attached. Its accessible
name/tooltip explicitly say **offline, no microphone**. Speaker and all delivery controls stay unconnected.
This gate takes precedence over the legacy gesture observer; the old gate alone cannot enable this wiring.

The slice 1 path uses `--offline --owner-pid <Exp PID>`; that mode does not record or transcribe.
It acknowledges Start/Stop/Cancel over current-user-only, kernel-peer-checked pipes with fresh connection
sessions, generations, 128-byte status-only frames, bounded pending commands and five-second acknowledgement
deadlines. No transcript, draft, audio or engine/model path is representable. It exits on owner exit or disconnect.
It is built separately by the solution, never referenced or bundled by the VSIX. VoiceRunner, Capture and pill
projects were unchanged in slice 1. Real capture/transcription, acknowledged read-aloud stop, guarded insertion/send and
clipboard/Copy UI remain later slices; the four live-production gates are still blocked.

Offline route after the documented isolated no-deploy solution build:
`VsCopilotChatVoice.Reader.Tests.exe --input-wiring-probe <fresh VSIX DLL> <fresh InputController EXE>`.
Keep OutDir under this repository for the existing source-isolation probes, and both OutDir and TEMP/TMP short
(well under 200 characters). This route uses real status-only child processes and the actual extension adapter;
it does not use Exp, audio, a real draft or clipboard. Initial timeout testing exposed a non-preemptible Framework
pipe read; cancellation now closes the owned pipe, and a stalled completion is explicitly refused after five seconds.
Independent audit found no high-confidence scoped defects. Its isolated no-deploy build and one serial 14-route
sweep pass 2,897 assertions: wiring213, foundation203, capture-adapter213, commit198, target55, recovery324,
helper66, clipboard43, surface33, settings432, gesture209, toolbar62, native626 and playback220. VSIX0.5.8
excludes all external controller/capture/runner/pill/launcher/model payloads. This completes the offline slice only,
not native Exp event acceptance. Repository OutDirs and auditor outputs were removed; the parent TEMP retains
a compiler-held analyzer cache (no shared compiler or VS process was terminated).

Live check (2026-11-22, approved Exp-only, no microphone): 0.5.8 was installed into the Exp hive only (identity check
0.5.8, zero package errors, main instance untouched) and Exp launched with the gate set for that process only. With
saved Left Ctrl and the external EXE started with `--offline --owner-pid <Exp PID>`, the mic became enabled with the
label "Offline hold-to-talk lifecycle (no microphone)", and the observer attached to the chat panel. Holding Left
Ctrl for about 1.5 s with the empty chat input focused and a mic press/release each logged the content-free
lifecycle SolitaryDown/RequestCapture (Starting), CaptureReady (Listening), SolitaryRelease (Stopping),
CaptureStopped (Transcribing) and ResultAccepted (Idle); the chat draft stayed empty, the controller stayed alive,
no audio file or helper process remained and the log had no package errors. Observations: while the controller
is not running, the extension retries about once a second and logs two entries per attempt (a connection
timeout error once, then LateFailureIgnored/LateStopIgnored pairs), which stops once the controller connects; and
a first Left Ctrl hold made straight after bringing the window forward and clicking the input was not observed
(FocusLost/CaptureLost entries while the observer re-attached about two seconds later), a repeat with a 4 s settle
was observed. The user-run Left Ctrl and mic checks by hand, Esc/focus-loss on this build, real capture,
transcription and delivery remain unverified. **Do not speak or press Ctrl+Esc.**

0.5.9 fixes the reconnect log noise: a failed connect attempt while the lifecycle is idle no longer logs
LateFailureIgnored/LateStopIgnored decisions (the disconnect still cancels an active operation, and the one
connection-timeout error per distinct failure is kept). `--input-wiring-probe` now also runs the real wiring with no
controller for 6.5 s and requires exactly one timeout error and no idle lifecycle entries (215 assertions). Known
limitation, not changed: the toolbar, observer and wiring each poll every 2 s and the toolbar walks every window's visual
tree, so after the chat UI is rebuilt the Hold-key observer can take about 2 to 4 s to re-attach, which is what made the
first Ctrl hold right after window activation miss. Polling faster was rejected because the walk is heavy; wait a few
seconds after the chat appears before the first hold.

### Ctrl gesture PoC 3 (0.3.2 preview; accepted with adaptation)

The gesture proof is preserved in 0.4.0; its optional gate remains independent of metadata IPC.

Only Debug + `/RootSuffix Exp` + launch-process `VSCOPILOTCHATVOICE_GESTURE_POC=1`
enables this log-only observer. Hold mode remains the default. Settings > Input gestures > Hold key
saves Left Ctrl or Right Ctrl with the usual global/solution/window precedence and explicit inheritance;
unconfigured profiles default to Left Ctrl. Edit the key in Global or Solution scope. The selector is read-only
in temporary Window scope because a window override would not survive the required restart.
The key is applied when the observer starts (restart Visual Studio after changing it), so it is never
swapped mid-gesture. Launch-only `VSCOPILOTCHATVOICE_GESTURE_LEFT=1` still forces Left Ctrl over the saved
choice; other/unset values use the saved choice. `VSCOPILOTCHATVOICE_GESTURE_TOGGLE=1` still selects toggle
for the proof, using the same Ctrl side. This does not enable production dictation or microphone capture.
Offline verification: independent restored no-deploy solution build and six serial routes pass 1,557 assertions:
settings432 (including 35 actual-editor checks), gesture209, input-foundation203, toolbar62, external
settings-consumer25 and native-reader626. The approved selector fix saves only HoldKey, merges
that field into the loaded overrides, and does not reload controls or stop/flush pending slider saves.
Independent source review found no scoped defects. OutDir/TEMP/TMP paths were each 49 characters and owned
outputs were removed. The earlier native-event gesture failure did not reproduce; its cause remains unestablished.
The saved-key checklist item is complete offline; the four separate Phase 5 live-production gates remain blocked.
No live gesture/microphone, installation, stage, commit or push.
Latest bounded Exp check (2026-11-22): the user manually confirmed Hold key persistence in installed 0.5.7.
Only Exp was gracefully restarted with the gesture gate enabled, Hold mode, no Ctrl-side environment override,
and the hardware capture gate unset. Content-free logs verify attachment, fake readiness, Left-Ctrl hold/release,
repeat suppression, focus-loss cancellation and no subsequent finalization/result for that cancelled generation;
zero package errors. The user confirmed the draft stayed empty and unchanged. Ctrl+Esc opened Windows Start,
so direct Esc cancellation is unverified and remains offline-test-only. This is not production capture acceptance.
No microphone, draft edit/send, DPI change or main installation.
The nearest supported chat panel contains the picker, native input and transcript. Preview
handlers use `handledEventsToo: true`, accept only active-window/inside-Chat keyboard focus,
and never change `Handled`. Logs contain counters and decisions/state/generation, no individual
keys, chat contents or audio. Toolbar controls remain disabled and reader playback independent.

The pure detector requests fake capture immediately on down, suppresses repeats/held inputs,
finalizes hold on release (deferred until ready if release wins startup), and confirms toggle
on solitary up. Other keys/buttons invalidate a tentative gesture without swallowing shortcuts;
Ctrl+A/C keeps an established toggle running. Esc/focus cancels all phases and rejects later
readiness/releases/results. Native Chat sometimes suppresses shortcut/Esc key-down: 0.3.2
also invalidates on other releases, rechecks still-held inputs on Ctrl up and cancels on Escape
release. This is a release-side fallback, not a promise of immediate native chord/Esc cancellation.

The fake adapter queues ready/stopped/result acknowledgements; it never records, transcribes,
inserts or sends. A current-user ACL-restricted `Local\` mutex acquires without waiting,
refuses a live owner, reports abandonment and has no persisted PID. Acquire/release/dispose
stay on one thread, with local recursive-acquire suppression. Release follows fake stop
acknowledgement; finalization is independently serialized. `Local\` covers the current Windows
session, not separate logon sessions.

Verified 2026-11-21: all six suites pass, including 209 full gesture assertions (196 without
VSIX fixtures), real two-process contention/race/abandonment, startup-release and late-result
races, and actual-DLL observer focus/Handled/teardown checks. Exp-only installer/configuration
refresh exited 0; installed 0.3.2 version/DLL matched the package. Live configurable Left Ctrl
Hold/repeat/release and focus/mouse cancellation passed; normal Ctrl+V/A/C read back exactly
with clipboard restoration and nothing sent. Patched Toggle kept running through Ctrl+A/C,
then stopped on a solitary tap; Escape release cancelled a fresh toggle. Two task Exp instances
cancelled/released before the other acquired and allowed later reacquisition, with no focus-loss
result/finalization. Both logs have zero package errors. Reader Speak/Cancel remained usable.

Decision: **adapt / accept this bounded proof; keep optional Ctrl gated**. Physical Right Ctrl
(the test keyboard lacks it), early native key-down cancellation, actual capture startup/hardware,
missing key-up, lock/sleep, cross-session and live-VS crash recovery remain unproved. Live two-VS
proof is focus-cancelled handoff; simultaneous Busy and abandonment are real child-process tests,
not live-VS crash claims. No recording, models/downloads, VoiceType copying, global hooks,
production settings or production delivery. See IMPLEMENTATION_PLAN section 6 for detailed evidence.

### Phase 1 metadata foundation (0.4.0 preview; verified in Exp)

Debug + exact `/RootSuffix Exp` + `VSCOPILOTCHATVOICE_METADATA_POC=1` enables a separate
metadata-only endpoint, `VsCopilotChatVoice.Metadata.<VS-PID>`. A fresh instance GUID is returned
by `hello`; a PID/solution path alone is not a lifetime identity. `list` and `status` use correlated
request IDs, strictly increasing per-connection sequences and the pinned instance GUID. A status
target includes native session GUID + client ID + observation epoch; stale/missing/ambiguous targets
are explicitly refused. Unknown trust/responding remains unknown, not ready. Chat/input/context
replacement and hide/unload/ended observations invalidate epochs; shutdown closes owned pending IPC.

Audit reproduced a binding `AmbiguousMatchException` permanently faulting the listener. The approved
fix contains it at the capture boundary, logs the failure and returns `TargetUnavailable`; the next
client can recover. Independent targeted closure also passed the request 64/65 capacity boundary
and independently wrong acknowledgement ID/sequence tests, with no outstanding targeted finding.

Current-user ACL and kernel client/server PID checks bind the selected endpoint; instance/request
GUIDs are correlation fences, not credentials. Limits: 65,536-byte strict UTF-8 frames, 32 targets,
64 requests per connection and a 15-second connection deadline. Duplicate request IDs are rejected
within a connection; reconnects start a fresh metadata-only handshake. This is not a mutating-command
deduplication guarantee. Bad schema/version/fields, capacity, timeouts and provider failures surface
explicitly; late provider callbacks cannot deliver into a new connection. No draft/reply text is in
the protocol or logs, and no edit, Send, reply-feed or speech command exists. Toolbar stays disabled.

`--contracts-probe [VSIX-DLL]` passes 131 assertions without the DLL, 136 with actual-DLL gate/schema
checks; real child processes prove independent lifetime/peer isolation. All six prior routes also
pass; an unchanged preference-save `File.Replace` I/O failure passed on immediate integration rerun.
The official 0.4.0 Exp installer/configuration refresh exited 0 and the installed DLL matched the build.
Two task Exp instances of the same solution returned distinct lifetime GUIDs and accepted pinned
handshake/list reconnections. Querying background Exp A preserved Exp B's foreground window;
before negative probes both package logs had zero errors; logs contain no chat contents.
No speech was started; restored sample reader windows were hidden.

Exp A's user-selected populated SDK conversation exposes session GUID/client ID/epoch, known trusted
and idle state, and explicit read-only/transcript flags. Repeated reads keep the epoch; exact status
returns `Ok`. Wrong epochs are refused. Returning to history retires the target; reopening the same
verified session creates a new epoch, refuses the old one and accepts the current one. A populated
background status query also preserves Exp B's foreground. Seven deliberately refused status probes
produced expected `InvalidDataException` log entries (five A, two B); no other package errors appeared.

Both user-prepared live SDK chats now expose distinct session GUIDs/epochs under their respective
instance lifetimes. Both exact statuses succeed; changing A's conversation refuses its old tuple,
and each instance refuses the other's current tuple. Both task Exp instances accepted graceful
`CloseMainWindow`, completed waited exit and disappeared; neither endpoint accepted a later client.
The hosting main VS stayed running and untouched. Exit codes were not retrieved for these closes.

Decision: accept this metadata-only foundation. Blank new-session and some history-only surfaces
were observed with no targets; their cause is not established and they remain unsupported until a
live binding is available. Do not infer readiness or fabricate identity for them. Live failure injection
for ambiguity/capacity/timeouts/pending-IPC shutdown remains untested; isolated automated fixtures
cover those cases. Phase 2 and production delivery remain separate gates. `--metadata-inspect <Exp-PID> [instance-guid]`
performs a read-only handshake/list, checks the kernel server PID and optional expected lifetime,
and prints bounded metadata JSON. No capture, speech or UI input is performed by this helper.
`--metadata-status <Exp-PID> <instance-guid> <session-guid> <client-id> <epoch-guid>` performs the
same bounded, peer/lifetime-checked handshake followed by an exact-target status request. It prints
the correlated response and exits 0 for `Ok`, 1 for refusal/failure. It never edits or sends.

### Phase 2 part 1 shared reader extraction (0.4.1; verified)

The approved first increment moves the original document/section/word/navigation/preference types
to `src\Shared\ReaderDocument.cs`, compiled into Reader and VSIX. Public names/signatures and
standalone assembly identity are preserved. `ReaderWindow`, System.Speech, CLI/window lifetime and
the original palette remain external; VSIX has no System.Speech or Reader assembly reference.
The native tool window still shows its original sample, with unchanged Speak/Cancel behavior.

`--reader-model-probe <VSIX-DLL>` passes 379 assertions against both built and installed DLLs:
type ownership/dependencies, document/sample parity, reordered/malformed versions, spoken step
prefixes, word/sentence/paragraph/text-pointer positions and isolated cross-consumer preferences.
All seven earlier routes pass with their unchanged counts. VS MSBuild and IDE builds pass with
only the existing toolbar warning. The independent targeted regression audit has no outstanding finding.

The official 0.4.1 Exp install/configuration refresh exited 0. Packaged/installed manifests, VSIX
DLL and bundled Reader matched the build; installed Reader self-tests pass 1,868 assertions.
A fresh task Exp loaded the package and metadata gate, served a bounded hello/list and logged zero
package errors. It closed gracefully; its endpoint disappeared while protected main VS remained.
No reader speech, chat insertion/Send or microphone was initiated. This validates extraction/loading,
not full Phase 2: external pause/resume/seek, migrated controls, frame/layout/focus/theme/DPI and
two-instance playback acceptance remain ahead. The new reader-preview gate is still only proposed.

### Phase 2 external transport increment (0.4.2; automated checks and audit closure pass)

The worker now supports real prompt-preserving pause/resume with generation/command-correlated
acknowledgements. New host entry points serialize asynchronous writes with a five-second deadline,
cancel pending state requests and support cancelled startup; legacy preview wrappers remain.
`--speech-worker-probe` passes 104 assertions, including raw worker silence while paused, same-prompt
resume, missing acknowledgements, cancelled/late startup and actual non-reading-pipe backpressure.
VS MSBuild/IDE builds and all eight routes pass. Both independently reproduced audit findings were
fixed with approval: a cancellation epoch rejects earlier queued starts (including idle first starts),
and legacy Cancel preserves its existing exception contract. Exact silent regressions and independent
closure pass. The unchanged isolated model preference File.Replace failed twice before a passing
rerun; no preference fix was made. The verified transport is local checkpoint `bdb1328`, not pushed.
The parent independently installed a fixed 0.4.2 package snapshot in Exp: installer/configuration
refresh exited 0; manifests/DLL/Reader matched; peer-checked metadata hello/list, installed Reader
self 1,868 and actual installed-worker pause silence/resume/clean shutdown passed. The unchanged
native preview reached Speaking/Finished twice. Its Cancel UI attempt raced silent completion and
did not prove native Cancel; no package defect is inferred. Task Exp/worker shutdown and endpoint
refusal passed, package activity errors were zero, and main VS stayed untouched. This is transport/
old-preview evidence, not migrated controller/view/frame acceptance. Installed Exp is 0.4.2; the
0.4.3 increment was still uninstalled at that transport checkpoint; the later frozen-owner proof is below.
Finish Phase 2 before Settings; a combined cross-phase
review follows all implementation phases.

### Phase 2 playback owner increment (0.4.3; unwired)

`ReaderPlaybackController` owns one supplied reply on an explicit WPF dispatcher. It separates
reply/version/operation lifetimes, segment/selected-word position, prompt-base offset and external
speech generation. Play reads the selected suffix; sequential completion advances exactly once
and finished Play restarts. Seek/sentence/paragraph navigation speaks only while already speaking.
Pause/Resume publishes final state only after backend acknowledgement and retains the same prompt.
Version switching cancels, maps reordered variants by section ID, selects the first word and stays
paused. Stop/hide retains position; disposal/startup/queued callbacks cannot revive playback.
Expected operational failures are explicit and require deliberate Play to retry. Unexpected
programmer exceptions fault the returned task rather than becoming success-completed Error results.
Coalesced worker events are bounded,
including progress/completion before asynchronous Speak returns; obsolete launches dispose only
their own returned resources. Later starts await retirement of the owner's previous session
asynchronously; ignored-cancellation obsolete launches do not block or own newer sessions.
A typed internal adapter owns the real external worker, with no
System.Speech or Reader assembly reference in VSIX.

`--reader-playback-probe <VSIX-DLL>` loads the actual controller and adapter from that DLL. Internal
typed fake sessions (BCL RealProxy) exercise ordering, races, dispatcher affinity without a test
SynchronizationContext, independent owners and exact cleanup; silent real workers exercise the
actual adapter, same-prompt pause/resume, suffix offsets and independent-process teardown. No new
project/package, settings schema or preference location is added. The owner accepts the already
loaded choice; the following view increment will use the existing shared preference model.
No visible reader, tool-window frame, native preview control, toolbar, focus/activation/scroll
behavior or deployment is changed. Native layout/theme/keyboard/Follow and 0.4.3 Exp gates remain
open; synthetic/controller/child-worker checks do not establish native acceptance. Independent
targeted review is obtained by the parent before further migration. Final VS MSBuild passes with
only the existing toolbar warning. After the approved completion-race correction the new route passed 220 assertions
first, then all eight preserved routes passed serially: speech 110, toolbar 62, bridge 209, gesture
209, contracts 136, model 379, Reader self 1,868 and integration 292/seven live mappings. All exit
codes were zero on that final run; no preference flake occurred. The known preference File.Replace
flake remains unchanged/unresolved, not fixed by this increment.
The exception-boundary fixtures distinguish expected operational failures from unexpected programmer
exceptions in launch/speak/pause/resume/cancel, including stale-launch fencing and exact cleanup.
Independent review passed the original 190-assertion route but reproduced a pending Pause/Resume
cancellation arriving before normal completion and incorrectly producing Error instead of advancing.
The approved correction carries an explicit internal state result: confirmed state versus the exact
prompt's natural completion. Completion advances independently of callback ordering; genuine cancelled
acknowledgements remain errors. Tests cover both orders, final/intermediate sections, duplicates and
requests racing completion. Independent closure passes playback220/speech110 and additional actual-DLL
host/adapter/controller protocol-injection checks. No significant coupled finding remains. Native
view/frame integration and its Exp acceptance are still required; this historical owner checkpoint is unwired.

The parent subsequently verified frozen 0.4.3 in Exp: official installer and UpdateConfiguration
exited 0; packaged/installed manifests and VSIX DLL/bundled Reader hashes matched. Installed actual-DLL
owner checks passed 220 and Reader self-tests 1,868; the actual installed worker passed 300 ms raw
pause silence, same-prompt resume and child shutdown. Fresh task Exp served pinned metadata hello/list
(no supported targets), restored the old preview and logged four package entries with zero errors.
No old-view speech, draft input or Send occurred. Graceful task close/wait removed its process/endpoint;
protected main VS remained responding. This accepts frozen-owner loading/external transport, not migrated
view/frame/keyboard behavior. The restored layout was not reset. Current source 0.4.8 is uninstalled.

### Phase 2 part 3 native presentation/frame increment (0.4.8; gated, synthetic checks)

Only **Debug + exact `/RootSuffix Exp` + `VSCOPILOTCHATVOICE_READER_PREVIEW=1` at launch** selects
the new single-reply view in the existing **Copilot Voice Reader (Preview)** tool window. Gate-off
retains the original Speak/Cancel view unchanged. The new five-section Detailed/Concise fixture is
explicitly labelled prepared content, not a Copilot reply/feed or text-bearing metadata endpoint.
No constructor, version selection, manual open or reopen starts speech. Synthesis remains external.

Native controls provide Play/Pause/Resume, Stop, labelled sentence/paragraph navigation, selected-word
seek, Follow and versions. The view loads the existing `%LOCALAPPDATA%\ChatVoice\reader-version.txt`
before playback. Explicit choice saves immediately, including clicking already-selected Detailed after
a missing-Concise fallback. Missing Concise retains saved intent with a notice; expected invalid-data,
I/O and access failures are visible without silently resetting the file. Tests inject isolated paths.
For later Exp proof, launch-only `VSCOPILOTCHATVOICE_READER_PREFERENCE_PATH=<isolated absolute path>`
is honored only under the same Debug/Exp/reader gate; no new preference schema or Settings UI exists.

Manual wheel/scrollbar browsing suspends Follow; explicit Follow/seek restores it. Scrolling only targets
the reader, never focuses/activates Chat or an editor. The wrapping document/toolbar and native Tab-able
controls use dynamic content, marker, highlight, selection, error, disabled and focus resources; system
High Contrast overrides the owning VS colors. Focused reader text/surface only: Space transport,
Left/Right sentence, Up/Down paragraph and Home/End bounds. Unmodified, unhandled, nonrepeat Esc also
stops/hides from owned reader buttons/radios. Dropdown/edit/scrollbar/slider focus keeps native Esc;
buttons/radios keep every other key and Tab, and outside-reader keys are untouched. No global handlers.

The same `ToolWindowPane` remains registered float-first; VS persists layout, with no forced geometry
or refloating. An owned `IVsWindowFrame2.Advise` sink implements Notify/Notify2/Notify3 close notification,
without replacing `VSFPROPID_ViewHelper`. The referenced compile-time SDK requires `OnClose(ref uint)`;
incoming save options are preserved. Explicit X requests asynchronous Stop while allowing VS's close
contract; Esc requests Stop/Hide without waiting for cancellation. Reply/position survive. Show/move/size/
dock notifications, WPF unload/reparent/visibility, tabbing and auto-hide are not disposal or automatic
Stop. Missing/failed close registration visibly disables Play. Actual pane shutdown disposes its owner.
Dispatcher-bound owner changes update controls without polling; queued drains, autonomous advancement,
cleanup and UI event tasks are observed through FileAndForget or the injected test reporter. Unexpected
failures remain faulted and visible/reported; intentionally aborted stale drains do not create false errors.

`--native-reader-probe <actual VSIX DLL>` has **611 synthetic assertions** using the actual view/controller;
an isolated run passed, but the final serial native gate is blocked as recorded below. It uses
and the existing internal typed playback fakes, not a Compile-linked owner. It covers gate/preference
refusal/failures, silent construction, state/progress/completion, reordered paused versions, exact word/
prefix/navigation offsets, Follow, focus/handled/repeat scope, dynamic resources/High Contrast/narrow
wrapping, startup/hide/close/shutdown races and synthetic frame subscriptions. The route resolves existing
SDK prerequisites and removes its isolated repo-local preference directory. All fourteen current routes are listed below.
Independent review reproduced a Medium synchronous-notification defect in 0.4.4: queued progress and
completion highlighted a Run whose RequestBringIntoView handler called FrameClosed. Close reached Stopped,
but the old completion then restored Speaking and launched a second worker. The permanent actual-DLL
test first failed against the unchanged original DLL with exactly those states/two launches.
The approved 0.4.5 correction revalidates prompt/version/operation after presentation and background-task
observers, including completion, automatic Seek restart, pending Pause/Resume submission and accepted
start Ready. Tightly coupled view continuations also retain newer explicit version preferences and avoid
navigation or frame hiding after synchronous close/disposal. No delay, notification suppression or duplicate
owner is added. New synthetic cases cover synchronous close/Stop/Dispose/version/seek at these boundaries,
valid same-prompt early completion and later deliberate Play; playback220/speech110 remain unchanged.
Independent 0.4.5 reentrancy closure passed (Stopped, one launch/exact cleanup; native301/playback220),
with no significant coupled issue. Parent official frozen-0.4.5 Exp installation matched manifests/hashes;
installed native301/playback220/Reader self1,868 passed. Its restored gated floating view had enabled Play
(frame advice available) and started the actual installed non-silent worker. Native X removed its floating
HWND and worker; the actual View > Other Windows command reopened a new floating HWND without a worker
or autoplay. Graceful task Exp close/wait left all workers absent and protected main VS intact. This proves
that bounded floating close/cleanup/silent-reopen case, not retained-position, docking or the full native matrix.

Parent native UIA exposed a new defect: status and warnings had constant generic Names with no usable
text/value pattern for their actual content. Permanent actual-WPF-peer tests first failed on unchanged
0.4.5: status Name was `Playback status`, not its displayed Stopped/section text; SelectionItemProvider.Select
checked Concise but left the model Detailed and saved no choice. Source 0.4.6 binds status/preference/frame
Names directly to displayed text, preserves IDs and polite live settings, and avoids word-progress Name
changes. Genuine non-click Checked selection applies/saves the version; a small native RadioButton subtype
keeps Click handling once-only, including already-selected Detailed fallback/save. Its inherited native
automation peer/role, keyboard/focus and styling remain; no mouse-focus workaround or custom provider exists.
Synthetic peer tests cover state changes, visible load/save/frame/operational/unexpected errors, cleared
warnings, selection during speech, disabled variants, native Click/selection deduplication and no auto speech.

Independent 0.4.6 closure found a Medium directly coupled defect: Refresh kept its suppression flag through
Follow, so a synchronous highlighted Run.RequestBringIntoView callback selecting Concise through its actual
WPF peer checked the radio without changing the model, pausing or saving. The permanent test first failed
against unchanged 0.4.6 with checked=True/modelConcise=False/Speaking/cancels=0. Source 0.4.7 removes
refresh-wide suppression: Checked matching the controller is model synchronization, not an explicit choice;
genuine peer changes and Click apply synchronously. Native Checked/Click deduplication covers only OnToggle,
not the Click handler's reentrant callbacks, retaining exactly-once Click and already-selected fallback save.
The view retires intent before controller shutdown notifications; final/late disabled peer selection cannot
submit work to a disposed owner. New tests cover peer/Click Follow reentry, nested newer choice/preference,
same-radio selection while an older Click is on the stack, Stop/close/disposal, expected save failure, silent
model synchronization and stale progress/completion. The audited owner/transport/standalone are unchanged.

The 0.4.7 Follow case passed independent closure, but a newer matching-model peer choice from native
Checked still lost to the older unconditional Click. Permanent original-DLL tests failed in both directions:
version1 -> version2/opposite mode/Paused/cancel1; owned Play/radio Esc also returned false with no hide.
Source 0.4.8 uses explicit originating-event model/native Checked markers, consumed before RadioButton
group callbacks, rather than mode equality or a toggle-wide guard. A request revision captured before
native OnClick rejects superseded Click and same-version save continuations. Genuine same-mode Checked
persists immediately; only native's own paired Checked waits for its once-only Click. Tests cover exact
two-peer and longer round trips on the original control, third nested native Click, later Click peers,
model Checked/Unchecked callbacks, same-version expected save-failure retention, fallback and disposal.
Scoped Esc tests cover every owned control/surface/text, exact hide/cleanup/position retention and stale
events, while preserving outside-view, dropdown/edit/scrollbar/slider, handled/repeat/modifiers and Tab.
Radio fixtures invoke actual WPF OnClick, not a bare synthetic Click that bypasses native intent tagging.

**Parked/unverified:** live radio/version proof, retained position across X/reopen, docking/pinning/tabbing/
auto-hide/restored layouts, keyboard-only focus, live theme/High Contrast/DPI/readability, no activation
theft, startup/close races and two-instance playback/cleanup. The toolkit's native select-item attempt was
refused **before** action because no selection container was available (`actionAttempted=false`); it did
not mutate a native version. A separate physical radio click was blocked by foreground interference,
not an established package defect. Source 0.4.8 independent narrow closure and live read-only accessibility
proof remain pending. No deployment, main-instance installation, Settings, Speaker, microphone, capture or
automatic reply delivery is enabled by this source correction.

**0.4.8 source verification blocked; stopped before installation:** prescribed no-deploy MSBuild/package
passes (only the existing toolbar warning on source rebuild). Native560 passed an isolated run, but both
final ten-route serial attempts failed native; the other nine routes passed at their documented counts.
One exact failure preserved the latest Detailed model/radio while save visibly reported `Unable to remove
the file to be replaced.` and the file remained Concise. Inspection confirms the unchanged shared Save
uses File.Replace; no underlying cause is established or preference fix/retry added. After an unchanged
native560 rerun passed, the final serial attempt failed `Nested peer round trip lost its newest checked
state/preference` (NativeReaderRegressionTests, saved-choice/radio assertion); that last failure's cause is
unconfirmed. Do not treat isolated success as reliable selection/persistence closure or all-ten acceptance.
Stop rather than weakening assertions or adding speculative synchronization/retries. Source 0.4.8 remains
uninstalled; independent closure is blocked on repeatable final native verification.

### Phase 3 part 1 scoped voice storage (0.5.0 source; unwired)

Independent settings foundation continues while the native 0.4.8 selection/persistence gate is
parked. Source 0.5.0 is not installed; installed Exp remains 0.4.5. No Settings/toolbar control,
automatic Speaker, worker option, microphone or Windows-wide preference is enabled or changed.

The immutable model resolves built-in < global < solution < temporary window values and reports
each value's origin. This increment covers remembered reading mode, desired Speaker preference,
voice name, rate (-10..10) and volume (0..100). False and zero are explicit overrides; null means
inherit, and an empty voice name explicitly selects the engine default. Voice-name validation is
structural only; actual installed-voice enumeration/availability and playback application are pending.
Appearance, mic/model resources, Settings UI and the rest of Phase 3 remain planned. Automatic reader
reopen after a hidden or unpinned window receives a new live reply, and Concise/Detailed acceptance against
real replies, are deferred to the later reply-delivery phase rather than blocking Phase 3.

The unused default store lives under `%LOCALAPPDATA%\VsCopilotChatVoice\Settings`, not a repository.
Strict versioned XML uses one global file and canonical solution-path SHA256 filenames. Selected-field
patches read the latest scope under an exclusive empty `.lock` file handle, flush an adjacent temporary
file and atomically replace/move it. Competing updates wait at most five seconds; crashes release handles,
not persisted PID ownership. Corrupt/unknown-version data, access/save/cleanup and watcher errors surface
explicitly. Window values are never persisted. These synchronous storage operations belong on a background
thread when a future UI calls them; watcher callbacks contain scope invalidation only and need asynchronous
UI dispatch. They never load settings, manipulate controls or start audio by themselves.

First explicit global access imports legacy Concise/Detailed once through the existing preference helper;
the legacy file remains untouched, and later standalone changes are not mirrored. Missing legacy defaults
to Detailed; invalid legacy aborts import. Existing global storage is authoritative thereafter. No current
native/standalone reader calls this new store. Tests inject only isolated temporary roots and legacy paths.

`--settings-probe [VSIX-DLL]` passes **126 assertions** on linked source, **253** with the actual DLL too,
including inheritance,
schema/I/O negatives, watcher invalidation, real two-process merged updates, lock deadlines and owner
release/crash recovery. VS MSBuild/package and IDE builds pass; all eleven routes passed serially on
this source. Native560 passed once without another native-source change; this does not close the parked
0.4.8 reliability issue or live native acceptance. A fresh independent settings run then failed during
the real two-child merged-update check: `ScopedSettingsStore.Save`/`File.Replace` reported
`Unable to remove the file to be replaced.` The output did not identify the linked/actual-DLL leg or
rate/volume child. The cause is unconfirmed; no retry, storage fix or common-cause claim is made.
The 0.5.0 persistence gate and frozen package are parked, not accepted or installable.
Its private `--settings-child` helper refuses non-test roots. No new framework/package is added.

### Phase 3 part 2 external voice capabilities (0.5.2 source; unwired, targeted review closed)

`VsCopilotChatVoice.Reader.exe --speech-capabilities` runs headlessly before creating a reader window
and returns one bounded versioned JSON report of actual System.Speech-accessible voices, their culture
and enabled state, the nullable default voice, rate (-10..10), volume (0..100) and unsupported pitch. This is
engine availability, not a promise that every voice displayed in Windows Settings is accessible.
The external process owns/disposes the synthesizer; it invokes no Speak, voice-selection or preference
write. Existing standalone and speech-worker modes remain unchanged.
The schema is `VsCopilotChatVoice.SpeechCapabilities`, version 1, engine `System.Speech`, with at most
64 voices, 256-code-unit names and canonical culture names up to 85 code units. Success exits 0;
extra arguments exit 2; discovery/serialization/output failure exits 1 with bounded stderr, not a window.

Shared speech-free contracts/parser and an unwired owned-child query expose remembered-voice availability
without silently substituting a missing/disabled/ambiguous selection. The query drains bounded strict-UTF8
stdout/stderr concurrently, handles cancellation/deadlines and cleans up only its exact child. Output limits
are 65,536/8,192 bytes; callers supply a timeout up to 30 seconds and cleanup has a separate two-second
wait budget. Direct CLI discovery has no independent watchdog. Synchronous native start/kill/dispose calls
are not preempted by the timer; do not claim an unconditional hard wall-clock bound. No Settings/toolbar/worker consumer,
Preview audio, speech-option application or Windows-wide setting is enabled.

No-deploy MSBuild/package and parent IDE build pass; `--speech-capabilities-probe <VSIX-DLL>` passes 152 assertions, including
the real external no-speech report (five enabled voices/default available), contract negatives, isolated
process backpressure, cancellation/timeout and cleanup. No voice identifiers are printed in proof summaries.
An earlier real-child query timed out after ten seconds; subsequent direct execution and unchanged/final
probes passed. Its cause is unconfirmed, not reliable cold-start proof. Independent 0.5.1 review confirmed
a queued-deadline defect: a 100 ms query on a starved worker pool remained incomplete
at 250 ms and failed after 3,554 ms with Win32Exception instead of TimeoutException. Its timeout starts
after queuing. Corrected 0.5.2 captures the API-entry deadline, uses dedicated orchestration/bounded drains
and fences launch against expiry. Independent baseline152 passes once; isolated actual-DLL checks with
the sole worker blocked 3.5 seconds complete deadline/cancellation in 127 ms, terminate the exact child
and reject expired entry with zero starts. The original finding is closed with no new significant finding.
Supplemental checks blocked by fixture/reflection setup did not execute and are not claimed as proof.
The final serial settings route failed File.Replace at `VerifyStore`; the other ten preserved routes passed
The native/storage reliability gates remain parked; 0.5.2 is not an install candidate.

### Independent captured-history data foundation (0.5.3 source; unused, bounded review passed)

The speech-free in-memory catalog binds immutable instance/session/client conversation identity and copies
caller-supplied completed Detailed/optional Concise blocks. It supplies no producer trust/completion proof,
transport, UI or automatic playback. Missing Concise remains missing. Identical stable-ID deliveries preserve
all state; conflicting reuse and capacity return explicit refusal outcomes. Distinct IDs with identical text
remain distinct. Future callers must handle every refusal; no current UI consumes this catalog.

Capacity is 64 replies and 1,000,000 retained UTF16 Text units across both variants, at most 128 blocks per
variant/100,000 units per block, reply/anchor IDs up to 128 units, client IDs 256 and optional metadata 1,024.
Limits refuse atomically without eviction. Snapshots/nested values are defensive and immutable; owned locking
serializes updates. Previous/Next/Latest are explicit selection only; arrivals never move existing selection,
and manual/new-arrival flags remain until Latest. Clear/disposal releases owned references; late operations
refuse. No reply text is persisted or logged; no WPF document is retained.

Shared pure block validation is reused by catalog and ReaderDocument. The production model requires readable
body text/zero non-step numbers; legacy IDs/numbers, prefix-only steps, error order, formatting, offsets and
standalone parsing remain unchanged. `--reply-history-probe [VSIX-DLL]` passes 651 assertions with actual DLL
(318 linked, 319 actual-DLL, 14 legacy). Build/package and parent IDE build pass; twelve other routes ran once:
settings failed its existing child File.Replace check, all eleven others passed unchanged. Independent probe651
passed once with no significant finding; HEAD comparison confirmed unchanged legacy validation/format/offsets.
The source is uninstalled and neither a full Phase 6 implementation nor an accepted aggregate.

### External speech-option boundary (0.5.4 source; no UI consumer, bounded review passed)

An immutable speech-free snapshot contains voice name (empty means the worker-initial engine default),
rate (-10..10) and volume (0..100), with no pitch. Empty voice changes only the identity; rate/volume remain
explicit. The uniquely named host `SpeakWithOptionsAsync` uses
distinct bounded `speak-options` framing; older workers refuse the unknown command rather than ignoring
settings. A strict System.Speech/version1 profile requires all three fields; invalid/unknown/duplicate/missing
fields, encoding, ranges and frame limits are refused without silent defaults.

Only the external worker selects an exact uniquely named enabled voice, retires the previous prompt before
mutation and verifies actual getters. Correlated applied-option evidence means configuration was applied,
not successful speech completion. Cancellation epochs, generation fences, five-second command deadlines,
serialized writes, actual pause/resume and prompt offsets remain preserved. Retirement waits up to five seconds
outside the callback lock; timeout closes the connection. Native calls themselves are not preemptible. Legacy Speak resets worker-initial
voice/rate/volume; read-only option queries prove defaults without unsolicited legacy frames. No global speech
setting, active Settings/toolbar/reader-backend consumer, UI Preview, microphone or automatic activation changes.

No-deploy MSBuild/package and parent IDE build pass. `--speech-options-probe [VSIX-DLL]` passes 422 assertions with actual DLL
and real null-output worker evidence, including defaults/options/errors/lifetimes. Thirteen preserved routes
ran once: settings failed its existing child File.Replace check; the other twelve passed unchanged. Independent
once-probe422/source review found no significant issue and left zero owned Readers/fixtures.
Source0.5.4 is uninstalled; native/storage/Exp/audible/fullPhase3 gates remain open.

### Phase 3 increment 1 persistence closure (0.5.6; tests and review passed)

The shared atomic publisher retains File.Replace/File.Move and retries only Win32 1175/32/33.
Retry sleeps are capped to the remaining one-second budget, and expiry is checked before another
attempt. Native filesystem calls and scheduling are not preemptible; this is a retry budget,
not an unconditional wall-clock deadline. A preference save plus cleanup failure remains a visible
IOException containing both messages and both original causes, preserving existing reader handlers.
Private implementation boundaries support deterministic deadline tests and real locked-file cleanup
tests without changing public APIs, preference tokens, paused switching or storage locations.

The independent baseline build/settings253/native560/integration298 checks passed once. After the
approved R1/R2 corrections, no-deploy VS MSBuild and IDE build passed; integration320 (seven live
progress mappings), settings253, native560, model379 and Reader self1868 passed once serially.
Integration adds 22 deterministic deadline/cleanup assertions. Independent closure rebuilt and ran
integration320/settings253/native560 once serially: all exited0, R1/R2 closed, no new in-scope findings.
Cleanup tests exercise the real private cleanup path with a locked file and injected original failure;
the full Save double-failure sequence is source-reviewed, not independently fault-injected.
### Phase 3 increment 2 Settings UI/runtime (0.5.7; automated checks pass, Exp/manual acceptance pending)

The Settings toolbar button is now functional while Mic and Speaker remain disabled. It opens one scoped WPF
editor for Global defaults, the current solution and the temporary VS window, with window > solution > global
precedence, explicit effective-origin status and Reset semantics. Speech voice, rate, volume, Speaker intent and
Concise/Detailed preference use the existing validated atomic store; audio policy (Off, configurable duck or
suppress), theme choice, reader font size and the listening pill look (colour `#RRGGBB`, blank = default, and transparency 0-80%, default 30%) are stored in the same schema and inherit by scope. The "Listening pill" section of the Settings window only stores the look; the VSIX never references the pill or its host, and a launcher that sends it to the host is not built yet. Corrupt,
missing or unavailable voice data is reported; Preview refuses a missing/disabled selected voice and always uses
the external worker.

Native reader playback now uses the effective speech snapshot and applies other-application audio policy outside
devenv.exe. The policy excludes both VS and the external reader worker, records each session before mutation,
restores only unchanged sessions after completion/cancellation/failure, and surfaces restoration failures. Reader
appearance follows VS resources by default, supports Light/Dark/font-size overrides, and High Contrast retains
system-color precedence. This remains a preview: no Mic/Speaker activation or real-chat reply delivery is added.

The latest recorded actual-DLL routes pass settings271, toolbar62, native626 and speech-options422. These
are synthetic/isolated checks. Exp installation is recorded and implementation is committed as `8915abb`,
but package-load, audible Preview, audio restoration, live theme/DPI and accessibility acceptance remain
unconfirmed. The Phase 4a plan remains bounded and unwired; its hardware probe requires explicit go-ahead.

### Phase 4a external capture core (unwired; audit findings R1/R2 and re-audit F1-F9 fixed)

The fourth solution project, `VsCopilotChatVoice.Capture`, is an x64 net48 library consumed only
by the external test executable. It has no VSIX/Reader reference or deployment wiring. NAudio 2.1.0
is its only direct package. Source permission is recorded in DESIGN_DECISIONS.md; `AudioSource.cs`
and `PcmWaveWriter.cs` adapt VoiceType's committed `7c0b6f8` capture, WAV writer and level-meter logic.
The local VoiceType working tree is not copied or changed.

`CaptureSession` owns one source on a dedicated driver thread and exposes explicit
Idle/Starting/Recording/Stopping/Completed/Cancelled/Failed states. Ready means the first audio buffer
was delivered by the recorder's loop (`WaveInAudioSource.Start` blocks for it, bounded by a six-second
startup limit; a redirected Remote Desktop microphone took 2.1-2.5 s, which the former two-second limit
reported as "The microphone was lost"), not merely that native start returned: NAudio's `StartRecording` only queues the loop,
which later overwrites an earlier stop. Stop before readiness, duplicate Stop,
late callbacks and cancellation are fenced. Cancel yields no result and deletes the owned WAV;
success leaves the caller-owned result until the caller deletes it. Existing files are never overwritten.
Cleanup failures fault completion and preserve earlier causes rather than reporting cancellation/success.

Capture uses 16 kHz, 16-bit mono PCM, exclusive WAV creation, exact tick-derived sample and byte
ceilings, RIFF/data-size finalization and aggregate RMS/peak normalized by 32768. Constructor bounds
are positive duration up to five minutes and even byte limits up to 9,600,000; incoming buffers are
at most 65,536 bytes. The recording watchdog includes startup; a stop acknowledgement has a two-second
wait and Dispose a ten-second driver wait (longer than a stalled startup plus the stop). A failed microphone startup reports its own timeout after the
six-second startup limit; the source acknowledges that stop itself so no second wait is added. Native Start/Stop/Dispose/file calls cannot be forcibly
interrupted, so these are not unconditional whole-call deadlines.

`CaptureSession.Level` is a smoothed 0..1 live microphone level for the Mic button fill and the pill
waveform (`LevelMeter`: RMS mapped through dBFS with a -60 dB floor, 30 ms attack, 150 ms release,
advanced only by the PCM duration received). It is zero unless the session is Recording and has received
data within the last 500 ms, so a stalled device does not leave a frozen level. It is only exposed; the
Mic button does not consume it yet.

```powershell
& .\tests\VsCopilotChatVoice.Reader.Tests\bin\Debug\net48\VsCopilotChatVoice.Reader.Tests.exe --capture-probe
# Only after explicit hardware approval; the probe caps captured PCM at three seconds and deletes its WAV.
$env:VSCOPILOTCHATVOICE_CAPTURE_HW = '1'
try { & .\tests\VsCopilotChatVoice.Reader.Tests\bin\Debug\net48\VsCopilotChatVoice.Reader.Tests.exe --capture-hardware-probe }
finally { Remove-Item Env:VSCOPILOTCHATVOICE_CAPTURE_HW -ErrorAction SilentlyContinue }
```

Synthetic capture passes 251 assertions, including a model of NAudio's deferred recording loop (early
Stop/Cancel and a loop that never starts), the exact 100 ms/3,200-byte and three-second/96,000-byte
ceilings, WAV contents, RMS/peak, all cancellation phases, source faults and cleanup. The disabled
hardware gate refuses without opening the microphone. The approved default-device probe returned
1.65 seconds/52,800 bytes with valid levels; a re-probe after audit fixes R1/F1 (first-buffer Ready) returned 1.60 seconds/51,200 bytes, RMS 0.0246, peak 0.268 and deleted its WAV. Only duration/bytes/levels
are printed, never audio/transcripts. All fourteen existing routes passed serially against a frozen
Phase 3 DLL and isolated binaries (routes last run before the capture-only F1 fix); Phase 3 acceptance is not inferred from those results.

For parallel work, give the existing MSBuild command `/p:OutDir='<absolute isolated directory>\'`
when building the test project, then run its executable from that directory. This avoids replacing
binaries held by another test process. Do not stop somebody else's test process or reuse their results.

VoiceType comparison: keep its WaveInEvent/PCM/WAV approach, but wait for stop acknowledgement instead
of unsubscribing before Stop, surface source/write/cleanup errors instead of swallowing them, and use
the default input mapper rather than assuming device0 is the Windows default. Per-buffer UI amplitude,
device/model discovery, transcription, pill, gestures, recording-ownership integration, VSIX bundling
and insert/send remain later work. No engine/model download or microphone activation in devenv occurs.

### Phase 4b external transcription runner (first increment; unwired, synthetic-verified only)

`Capture\Transcription` adds `EngineValidator`, `ProcessJob` and `TranscriptionRunner`, still referenced only by
the external test executable. There is no engine/model search, no fallback and no download: the caller supplies
a normalized absolute local engine `.exe` and a ggml model file (checked for the `ggml` magic bytes), plus
a language (`auto` or a 2-3 letter code). Quoted, NUL, UNC/network, drive-relative and `..` paths are refused.
The runner starts `[leading ]-m "<model>" -f "<wav>" -l <language> -nt -np` (`LeadingArguments` is a restricted
test/wrapper hook, never a user setting), drains stdout (bounded, default 64 KiB) and stderr concurrently, polls
timeout/cancellation every 25 ms, and puts the engine in one kill-on-close Job Object so its children end with
the request. Success needs exit code 0 and non-empty trimmed output; failed, cancelled, timed-out or oversized
runs never return text. `Detail` never contains transcript or engine stderr text. Known limitation: a child
spawned before the job assignment is not contained. `ProcessJob` is adapted from VoiceType `7c0b6f8`
`ChildProcessJob`; VoiceType's silent engine fallbacks are deliberately not copied.

```powershell
# Synthetic only: the test executable is its own fake engine; no real engine, model or microphone is used.
& "<isolated OutDir>\VsCopilotChatVoice.Reader.Tests.exe" --transcription-probe
```

The probe passes 96 assertions (validation, outcomes, refusals, timeout/cancel/child containment, concurrency)
and was repeated 12 times without failure.

`--transcription-live-probe` runs the real runner against a user-supplied engine and model (opt-in, no microphone: it
synthesizes a short WAV with System.Speech and deletes it). It needs `VSCOPILOTCHATVOICE_LIVE_ENGINE=1`,
`VSCOPILOTCHATVOICE_ENGINE` and `VSCOPILOTCHATVOICE_MODEL` (absolute paths), checks success, cancel, timeout, missing and
invalid model refusals and that no engine process is left, and never prints transcript text. It passed 9 assertions on
2026-11-22 with the user's VoiceType `whisper-cli.exe` and `ggml-base.en.bin`, used in place (nothing copied or bundled).

VoiceType provenance is recorded in `NOTICE.md`. Not done yet: amplitude feedback in the toolbar, wiring into the
gesture lifecycle, and the manual real-UI/live-microphone acceptance (needs approval).

### Phase 4b pill model (pure logic; no UI, unwired, synthetic-verified only)

`src\Shared\PillPresentation.cs` (`VsCopilotChatVoice.Pill`, linked only into the external test executable) holds the
presentation logic the future external pill window will use; there is no window yet. `PillModel` is a serialized,
request-id keyed state machine (Hidden, Starting, Listening, Transcribing, Committing, Cancelled, Error,
ClipboardFallback): `Start` is refused while a request is active, stale request ids are rejected, and time is
caller-supplied milliseconds. Error and clipboard notices last 10 s and cancellation acknowledgements 3 s. Only a
user-initiated `Start`/`Reject` supersedes an unexpired notice; `Abandon` never drops one, and a commit in flight is
not cancellable. `PillPlacement.Compute` places the pill lower-centre over the originating chat input, above its
controls row and below the draft, as far inside the textbox as possible (user decision 2026-11-22). When the textbox is
too short it overhangs instead: an empty draft centres the pill vertically (with a controls row it keeps its gap above
that row), and a draft in the way puts the pill just above the textbox. It hides the pill (never clips or falls back to
the primary screen) on invalid DPI/size/anchor, minimized owner, covered window, a textbox narrower than the pill, an
overhang outside the visible area or an unmeasured draft (`DraftKnown` false, the default). `PillAppearance` parses strict
`#RRGGBB`/`#AARRGGBB` colours and opacity 0.2-1 (default opacity 0.7, user-chosen; the pill is 32 DIP tall with a 4 DIP gap so it fits above the controls row at 150% scale); invalid values (including a colour alpha that pushes the effective
opacity below 0.2) are reported with an explicit default instead of being silently replaced (unlike VoiceType
`7c0b6f8`), and High Contrast returns an opaque pill flagged to use system colours.

```powershell
& "<isolated OutDir>\VsCopilotChatVoice.Reader.Tests.exe" --pill-probe
```

The probe passes 132 assertions after an independent audit's fixes. No microphone, engine or model is used.

### Phase 4b pill window (external WPF adapter; not wired, not shown by default)

`src\VsCopilotChatVoice.Pill` (net48 WPF library, in the solution, never referenced by or bundled into the VSIX) holds
`PillWindow`, a thin adapter over the pure model: it draws a `PillPresentation` at the pixel bounds from
`PillPlacement.Compute`, or hides when told there is nothing to show or no safe place. The window is click-through and
never activated (`WS_EX_TRANSPARENT | NOACTIVATE | TOOLWINDOW | LAYERED`, no taskbar entry, `ShowActivated` off,
`SetWindowPos` with `SWP_NOACTIVATE`), so Visual Studio keeps focus and recovery is never placed on the pill. It shows
VoiceType's look: while Listening a compact 180x32 fully rounded pill showing only 28 white waveform bars from the live level (the "Listening" text stays in the accessible name); other states keep the 32 DIP height at 300 wide with their message from `PillMessages` (enumerations only, so
no transcript, path or exception text can appear), text colour chosen by contrast, and opaque system colours with a
border in High Contrast. `PillContent.cs` (messages, `PillWaveform`, `PillContrast`) is pure and shared. `PillLevelPoller.cs` is the pure, clock-free sampler the pill host will use: it takes a level source, samples at most every 50 ms while the request is Listening, reports "sampled" separately from "changed" (a steady level still advances the waveform once per sample), ends itself when the request leaves Listening, and ends with `Faulted` (no exception text) if the source throws. It is covered by `--pill-probe` (151).

#### Pill host process (Phase 4b, external; built and smoke-tested, not wired to the chat)

`src\VsCopilotChatVoice.PillHost` (net48 WinExe, x64, per-monitor-V2 DPI aware, in the solution, never referenced by or bundled into the VSIX) is the process that owns the `PillWindow` on an STA thread. Its logic is pure and shared: `PillHostController` (`IPillSurface` plus a clock-free `Tick`: drives `PillModel`, `PillPlacement` and `PillLevelPoller`, re-renders once per level sample, hides on any fault), `PillHostProtocol` (strict stdin line protocol: `start <guid> [hint]`, `ready <guid>`, `transcribing <guid>`, `committing <guid>`, `complete <guid>`, `cancel <guid>`, `clipboard <guid>`, `fail <guid> <PillFailure>`, `reject <PillFailure>`, `abandon`, `refresh`, `level <0..1>`, `style <#RRGGBB|#AARRGGBB|default> <0.2..1|default>` (changes the look live; High Contrast still wins), `quit`; ASCII only, at most 128 characters, enum names only, no text payloads) and `PillAnchorMapper` (maps prompt-textbox bounds, DPI and monitor data to `PillPlacementInput`; the pill is anchored to the prompt textbox only, and a missing or partly clipped textbox hides it). Exit codes: 0 normal or stdin closed, 2 controller faulted, 3 unhandled error, 4 refused argument, 6 not measurable (`--measure-once`). Startup modes: `--measure-once <hwnd>` is read-only (no window, no painting) and prints the measured prompt-textbox rectangle, draft state, owner, work area, DPI, minimized/covered flags and the placement of the compact pill as numbers only; `--chat-hwnd <hwnd>` follows that Visual Studio window's prompt textbox; `--test-anchor l,t,r,b` pins a fixed anchor; either may be followed by `--solution <path to a .sln/.slnx>`. The last two paint and are refused unless `VSCOPILOTCHATVOICE_PILL_UI=1`; `<hwnd>` is hexadecimal and must be a devenv.exe window. Without an anchor the pill stays hidden. The measurer (`PillChatReader`, read-only UI Automation: finds the single visible "Ask Copilot" edit and uses its `WpfTextViewHost` parent as the prompt textbox; reads one character to learn whether the draft is empty and the line rectangles to find the draft bottom, and keeps no text) runs on a background thread through the pure `PillChatPoller`/`PillMeasurementCache` (250 ms polls; a reading older than 1.5 s hides the pill; a change redraws it; the host exits when the window is gone). The pill is hidden when the textbox is missing, ambiguous (two chat panes), clipped, minimized, covered by another window or the draft is unreadable. Before each draw the controller also hit-tests the pill's own final rectangle (`boundsCovered` to `PillChatReader.IsRectCovered`, the same `WindowFromPoint` rule: centre, four inset corners and lower centre of the rectangle), so a window covering only the strip above the textbox, where the topmost pill overhangs, hides it too; a cover that misses all sample points (for example only the middle of the top edge) is not detected. Live-checked on Exp (2026-11-22, 150% scale, no microphone): with a small topmost non-activating window of another process over the strip above the textbox, the previous host kept the pill on screen and the new host hid it; it showed normally without the cover. Covered by `--pill-host-probe` (88), `--pill-host-protocol-probe` (264), `--pill-anchor-probe` (35) and `--pill-measure-probe` (63, the pure measurer logic). Checked read-only on the real Exp chat on 2026-11-22: at 150% scale the prompt textbox is 798x39 px, shorter than the 54 px a 32 DIP pill plus gap needs, so the pill overhangs it by a few pixels (centred on an empty single-line box, or just above it when a draft is in the way); the read-only run first reported the pill hidden only because the other VS window overlapped (Occluded). An approved painted check on the Exp window the same day (no microphone) then showed the pill at y 775-823 over that textbox as predicted and the host exited 0 on `quit` (that first run used state commands without their request id, which the host rejects, so it showed the Starting state only). Further approved live runs (no microphone; the host window rectangle compared with the read-only measurement) showed the pill following the window through a 200 px move, a 250 px resize, minimize/restore and a covering window of another process (hidden as Occluded, back when removed), and timed the notices: error 10 s, clipboard fallback 10 s, cancel 3 s. In the anchored modes the host also follows the saved pill colour/transparency (`PillStyleWatcher`: global scope, plus the solution scope given by `--solution`, polled every second on a background thread and applied as a `style` command; the store is only peeked, never locked or written, an unreadable or invalid file keeps the current look, and the window-scope override, which lives only inside one VS window, is not seen). `--pill-style-probe` (25) covers it and `--settings-probe` (155) the store; a bad `--solution` is refused with exit code 4. Launcher: `scripts\agent\Start-PillHost.ps1 -TitleContains '<window title>'` (or `-Hwnd`; `-DryRun` prints the command) starts the host for one chosen devenv window, taking the solution from that devenv's command line, sets the paint guard for the child only and stays running to hold the host's stdin open (the host exits when stdin closes or the window goes); it refuses non-devenv windows and ambiguous titles. Not done: automatic launch per Visual Studio window, mic-button amplitude, the capture- and gesture-driven runner (a file-based voice controller exists, see below) and the live scroll and DPI-change checks (a DPI change needs the Windows display scale changed); the multi-monitor live check is skipped because the user has a single monitor. High Contrast: a live check with Windows High Contrast switched on temporarily (restored afterwards) first showed a defect, the host kept the blue 70% look because it evaluated High Contrast only when a `style` command arrived; the host now reads the system state itself every 500 ms (`SystemParametersInfo`, not the cached WPF value) and `PillHostController.SetHighContrast` re-resolves the look, keeping the last saved colour and opacity. Re-checked on the Exp chat on 2026-11-22: High Contrast on gave the Window system colour fill (202020) with a white text-colour border, and off restored the saved look (6972B4). While Windows repaints the desktop for the switch, the pill is hidden for a few seconds (the chat cannot be measured) and then returns by itself; a control run without the switch stayed steady for 12 s.

`src\VsCopilotChatVoice.PillHost` (net48 WinExe, x64, per-monitor-V2 DPI aware, in the solution, never referenced by or bundled into the VSIX) is the process that owns the `PillWindow` on an STA thread. Its logic is pure and shared: `PillHostController` (`IPillSurface` plus a clock-free `Tick`: drives `PillModel`, `PillPlacement` and `PillLevelPoller`, re-renders once per level sample, hides on any fault), `PillHostProtocol` (strict stdin line protocol: `start <guid> [hint]`, `ready <guid>`, `transcribing <guid>`, `committing <guid>`, `complete <guid>`, `cancel <guid>`, `clipboard <guid>`, `fail <guid> <PillFailure>`, `reject <PillFailure>`, `abandon`, `refresh`, `level <0..1>`, `style <#RRGGBB|#AARRGGBB|default> <0.2..1|default>` (changes the look live; High Contrast still wins), `quit`; ASCII only, at most 128 characters, enum names only, no text payloads) and `PillAnchorMapper` (maps prompt-textbox bounds, DPI and monitor data to `PillPlacementInput`; the pill is anchored to the prompt textbox only, and a missing or partly clipped textbox hides it). Exit codes: 0 normal or stdin closed, 2 controller faulted, 3 unhandled error, 4 refused argument, 6 not measurable (`--measure-once`). Startup modes: `--measure-once <hwnd>` is read-only (no window, no painting) and prints the measured prompt-textbox rectangle, draft state, owner, work area, DPI, minimized/covered flags and the placement of the compact pill as numbers only; `--chat-hwnd <hwnd>` follows that Visual Studio window's prompt textbox; `--test-anchor l,t,r,b` pins a fixed anchor; either may be followed by `--solution <path to a .sln/.slnx>`. The last two paint and are refused unless `VSCOPILOTCHATVOICE_PILL_UI=1`; `<hwnd>` is hexadecimal and must be a devenv.exe window. Without an anchor the pill stays hidden. The measurer (`PillChatReader`, read-only UI Automation: finds the single visible "Ask Copilot" edit and uses its `WpfTextViewHost` parent as the prompt textbox; reads one character to learn whether the draft is empty and the line rectangles to find the draft bottom, and keeps no text) runs on a background thread through the pure `PillChatPoller`/`PillMeasurementCache` (250 ms polls; a reading older than 1.5 s hides the pill; a change redraws it; the host exits when the window is gone). The pill is hidden when the textbox is missing, ambiguous (two chat panes), clipped, minimized, covered by another window or the draft is unreadable. Before each draw the controller also hit-tests the pill's own final rectangle (`boundsCovered` to `PillChatReader.IsRectCovered`, the same `WindowFromPoint` rule: centre, four inset corners and lower centre of the rectangle), so a window covering only the strip above the textbox, where the topmost pill overhangs, hides it too; a cover that misses all sample points (for example only the middle of the top edge) is not detected. Live-checked on Exp (2026-11-22, 150% scale, no microphone): with a small topmost non-activating window of another process over the strip above the textbox, the previous host kept the pill on screen and the new host hid it; it showed normally without the cover. Covered by `--pill-host-probe` (88), `--pill-host-protocol-probe` (264), `--pill-anchor-probe` (35) and `--pill-measure-probe` (63, the pure measurer logic). Checked read-only on the real Exp chat on 2026-11-22: at 150% scale the prompt textbox is 798x39 px, shorter than the 54 px a 32 DIP pill plus gap needs, so the pill overhangs it by a few pixels (centred on an empty single-line box, or just above it when a draft is in the way); the read-only run first reported the pill hidden only because the other VS window overlapped (Occluded). An approved painted check on the Exp window the same day (no microphone) then showed the pill at y 775-823 over that textbox as predicted and the host exited 0 on `quit` (that first run used state commands without their request id, which the host rejects, so it showed the Starting state only). Further approved live runs (no microphone; the host window rectangle compared with the read-only measurement) showed the pill following the window through a 200 px move, a 250 px resize, minimize/restore and a covering window of another process (hidden as Occluded, back when removed), and timed the notices: error 10 s, clipboard fallback 10 s, cancel 3 s. In the anchored modes the host also follows the saved pill colour/transparency (`PillStyleWatcher`: global scope, plus the solution scope given by `--solution`, polled every second on a background thread and applied as a `style` command; the store is only peeked, never locked or written, an unreadable or invalid file keeps the current look, and the window-scope override, which lives only inside one VS window, is not seen). `--pill-style-probe` (25) covers it and `--settings-probe` (155) the store; a bad `--solution` is refused with exit code 4. Launcher: `scripts\agent\Start-PillHost.ps1 -TitleContains '<window title>'` (or `-Hwnd`; `-DryRun` prints the command) starts the host for one chosen devenv window, taking the solution from that devenv's command line, sets the paint guard for the child only and stays running to hold the host's stdin open (the host exits when stdin closes or the window goes); it refuses non-devenv windows and ambiguous titles. Not done: automatic launch per Visual Studio window, mic-button amplitude, the capture- and gesture-driven runner (a file-based voice controller exists, see below) and the live scroll and DPI-change checks (a DPI change needs the Windows display scale changed); the multi-monitor live check is skipped because the user has a single monitor. High Contrast: a live check with Windows High Contrast switched on temporarily (restored afterwards) first showed a defect, the host kept the blue 70% look because it evaluated High Contrast only when a `style` command arrived; the host now reads the system state itself every 500 ms (`SystemParametersInfo`, not the cached WPF value) and `PillHostController.SetHighContrast` re-resolves the look, keeping the last saved colour and opacity. Re-checked on the Exp chat on 2026-11-22: High Contrast on gave the Window system colour fill (202020) with a white text-colour border, and off restored the saved look (6972B4). While Windows repaints the desktop for the switch, the pill is hidden for a few seconds (the chat cannot be measured) and then returns by itself; a control run without the switch stayed steady for 12 s.

Voice controller: `src\VsCopilotChatVoice.VoiceRunner` (net48 console exe, x64, in the solution, started by hand, never referenced by or bundled into the VSIX, microphone only in the gated record mode) starts the pill host for one chosen devenv window, holds its stdin and drives the pill from the user-provided engine and model. `VsCopilotChatVoice.VoiceRunner.exe (--check | --transcribe <wav> | --record-seconds 1..30) --engine <whisper .exe> --model <ggml .bin> [--language auto|xx] [--leading-args "..."] [--timeout-seconds 1..600] (--chat-hwnd <hex> [--solution <.sln/.slnx>] [--host <PillHost .exe>] | --no-pill)`; every path must be absolute, normalized and unquoted, an unknown argument refuses the whole command line, and the engine and model are never searched for or downloaded. `--check` only validates and shows the notice when it fails; `--transcribe` also runs one audio file through `TranscriptionRunner`. The pure `PillRunnerBridge` writes only protocol lines (request ids and enumeration names, never text): a missing or invalid configuration is a `reject` notice before any request starts (no model or missing file: ModelMissing; a file that is not a ggml model: ModelInvalid; engine, language or arguments problems: WorkerFailure), and a request goes start, ready, transcribing, then committing (kept open for the caller) or the mapped failure (timeout: Timeout; empty text: NoRecognizedText; too much output: OutputTooLarge; cancelled: cancel; anything else: WorkerFailure). It prints only the status and the character count, never the transcript. Exit codes: 0 success, 1 cancelled (Ctrl+C), 2 usage, 3 engine or transcription failure (shown on the pill for about 10 s first), 5 the host could not be started. Covered by `--voice-runner-probe` (193 assertions: parsing, the status mapping, every line parsed by the host's own `PillHostProtocol` and replayed into `PillModel`, and the real runner against the fake engine). Checked on the Exp chat on 2026-11-22 (approved painted check, no microphone, no input sent): a missing model showed the notice over the prompt box and exited 3, a slow fake engine with a 5 s limit showed the pill through the transcription and the timeout notice and exited 3, a file transcription with the fake engine exited 0 (19 characters), a missing host exited 5, and the host never outlived the controller. One earlier run of the timeout case sampled the pill as hidden at 2 s and 7 s (cause not found; a per-second re-run showed it continuously); the live count of samples is small. Record mode: `--record-seconds 1..30 --engine ... --model ...` records the default microphone (refused with exit 2 unless the environment variable `VSCOPILOTCHATVOICE_CAPTURE_HW=1` is set and the user has approved microphone use), shows the pill from Starting to Listening with the live `CaptureSession.Level` (sent every 50 ms), then transcribes the temporary WAV and always deletes it; it prints only the recording length, byte count, RMS/peak, the status and the character count, never the transcript (parser covered by `--voice-runner-probe`, now 193 assertions). Recording hygiene (`RecordingHygiene`, offline-tested): each record run first deletes leftover `vcv-record-<32 hex>.wav` files in the temp folder whose last write is over one hour old (a hard-killed controller never reaches its `finally`; younger files, which may belong to another running controller, and any other name are never touched; a file that cannot be deleted is skipped), and a `TimeoutException` from the capture cleanup or stop acknowledgement is now reported as a failed recording (exit 3 path, wave deleted) instead of an unhandled crash. Run once live on 2026-11-22 with the user's approval and an Exp instance open: 6.80 s recorded (RMS 0.053, peak 0.31), the real whisper engine and `ggml-base.en.bin` returned 63 characters, exit 0, the WAV was deleted and no host or engine process remained; the pill appearance during that run was not sampled. Engine speed depends on the build: on a 4.8 s speech WAV the newer VoiceType `whisper-cli` took 1.3 s alone (1.96 s through the controller, which now prints the transcription time in ms), while the older copy under `Tools\whisper\Release`, which that live run used, took about 28 s (encode 23 s); point `--engine` at the faster build. Not done: the gesture driven path (stop, insertion) belongs to Phase 5, the Visual Studio extension itself never touches the microphone, the mic-button amplitude fill, automatic launch per Visual Studio window, and an installer-free way for a user to find the host (it is looked for next to the controller unless `--host` is given).

```powershell
& "<isolated OutDir>\VsCopilotChatVoice.Reader.Tests.exe" --pill-window-probe
# Only after explicit approval: briefly paints the pill on the primary monitor and checks that focus did not move.
$env:VSCOPILOTCHATVOICE_PILL_UI = '1'
try { & "<isolated OutDir>\VsCopilotChatVoice.Reader.Tests.exe" --pill-window-visible-probe }
finally { Remove-Item Env:VSCOPILOTCHATVOICE_PILL_UI -ErrorAction SilentlyContinue }
```

`--pill-window-probe` passes 108 assertions and never shows a window: it creates the native handle only to read its
styles. The visible probe was run once with approval on 2026-11-22: `PASS: visible pill, 6 assertions; focus unchanged`. Not done: nothing feeds the window from a live capture or
anchors it to a real chat, and scrolling, DPI change, move/resize, minimize and multi-monitor behaviour are unverified
in a real Visual Studio. The host process must be per-monitor DPI aware for exact scaling. The window is a global topmost
window, so a host must hide it when the owner is covered or minimized (owner-based z-order is not done).

### Feature progress dashboard

Historical candidate44 tracking added separate entries for the mode-dependent Recording key, TTS control repair,
deferred recording start/stop reliability, deferred insertion latency, and final combined Exp/README
acceptance. Implemented/fake-tested controls remain in progress until their live gate passes.
At the user's request, deferred recording reliability and insertion latency are tracked as blocked,
with the reason stated explicitly; this does not resume those investigations. Authoritative automatic
reply capture is not promoted. Dashboard regeneration is pre-approved: automatically refresh both
derived views and the checklist progress header whenever checklist status/evidence changes, without
asking for per-run permission. This approval is dashboard-only; installation, other mutating scripts,
hardware testing, commit and push retain their separate approval rules.

**2026-12-02 evidence reconciliation and scoped live acceptance:** the checklist and both generated dashboards show **110/137 complete (80%),
21 in progress, 3 blocked and 3 open**. Short-recording handling, both Mic/pill amplitude items and playback/recording hand-off are complete based on the user-run/confirmed trials above;
saved recording mode/key has user-approved Left Ctrl/Mic sign-off with Right Ctrl explicitly untested.
The scoped Speaker remembered-state item is complete based on the recorded
installed 0.5.45 Test13 PASS; automatic controller launch is implemented but remains partial pending its full lifecycle matrix.
Updated evidence covers picker/style synchronization, recovery retry, guarded streaming and the verified 0.5.102 external
payload package. Headerless startup, repeated-text/cross-path replay, controlled microphone/dictation safety, meeting audio,
accessibility/theme/DPI and final release acceptance remain open. Package builds and limited live successes do not close
those gates. This refresh is documentation-only, with no build, deployment, runtime interaction, commit or push.

`docs\FEATURE_CHECKLIST.md` stays the single source of truth. `scripts\agent\New-FeatureDashboard.ps1` reads it and writes
two derived views: `docs\feature-dashboard.html` (summary tiles, progress ring, overall and per-phase bars, per-phase status
badges, light/dark aware, local auto-refresh and no network) and `docs\FEATURE_DASHBOARD.md` (the same content for Visual Studio's Markdown
preview: coloured emoji bars, a status icon per phase and every item listed, open first; plain Markdown cannot carry real
colour). Items marked `- [~]` in the checklist are "in progress": the overall header lists them and they show in blue (blue
bar segment and blue emoji) without counting as done. In the HTML, in-progress items, dots, bar segments and the "In progress"
badge of phases that have a `[~]` item flash blue (phases that are only partly done keep a steady blue badge; flashing stops
under the OS reduced-motion setting). Items marked `- [!]` are "blocked" (waiting on the user or an external input; add a short
"Blocked: <reason>" to the item): they show in red (red bar segment, tile, phase badge and "Blocked - needs attention" card in
the HTML; red emoji and a "Blocked" section in the Markdown), take priority over "in progress" for the phase status and do not
count as done. A CSS-only "Hide completed" checkbox, ticked by default, hides finished items and phases;
untick it to show everything. Regenerate after every checklist change; both files are generated and must not be edited by hand.

```powershell
& .\scripts\agent\New-FeatureDashboard.ps1
```

### Phase 5 slice 8 (external recovery clipboard adapter; live acceptance pending)

The external InputController now compiles the existing pure clipboard/recovery/presentation
contracts unchanged and supplies `RecoveryClipboardBackend` plus a Win32 `NativeRecoveryClipboard`
port. No recovery/Capture/NAudio/controller/pill/runner/model code is added to the VSIX or Reader;
VSIX0.5.16 and default capture/offline behavior remain unchanged.

**Historical slice8 semantics (superseded for explicit Copy by candidate41 above):** recovery Copy is persistent. Original-content restoration is for
smoke tests and failed writes, not a timed recovery lease. Successful Copy deliberately replaces
the previous text, allowing the unchanged policy to release retained recovery text. Its10-second
notice is not a clipboard expiry. This supersedes the initial slice8 request's restoration/lifetime
ambiguity; the user selected "Persistent Copy; restore only smoke tests" before implementation.

The native transaction opens the clipboard on its owning STA/message-only window; compares the
inspected sequence and owner before opening, after opening and after snapshot; copies supported
format bytes in private memory; allocates publication handles before clearing; publishes the new
Unicode text with the old non-text formats; then verifies full supported-format read-back. Lock
contention retries at most20 attempts/19 ten-ms waits, with a200-ms elapsed retry budget. No retry
of an uncertain mutation. Failed write/read-back restores the old snapshot only while the same
native owner/sequence still belongs to this transaction; a competitor's clipboard is never rolled
back. Refusals expose content-free Busy/SequenceChanged/OwnerChanged/UnsupportedFormat/read/write/
restore/close/uncertain reasons. Unsupported snapshots refuse before mutation, retaining recovery.

Limits:64 formats/16MiB total, supported movable global-memory formats only. Bitmap/palette/metafile/
owner-display/private-handle formats and HTML/RTF are refused rather than destroyed or left as stale
formatted text. File-list/DIB/custom byte formats can be preserved only when the entire enumerated
snapshot is supported. Unicode read-back excludes allocator padding; Windows-generated ANSI/OEM/
locale representations are ignored only when both snapshots contain Unicode. This is not universal
clipboard-format support. Native delayed rendering and OS calls are not hard-preemptible by the
retry deadline; rollback/close/process-crash failure can still leave changed data and is explicitly
uncertain. Clipboard history/sync and other applications consuming data are not controlled here.

`RecoveryActionController` composes the unchanged per-origin session and presenter with the new
adapter and a supplied reachable `IOriginRecoverySurface`. Debug + exact capture/input opt-ins +
an externally verified experimental-owner flag are required; default-off composition has no effects.
Immutable registered origin/request/window identity is rechecked before Copy callbacks; it must not
be rebound to the currently active chat. The external registry must retain that original binding
while its instance recovery surface lives, even if the conversation is unavailable. Fake tests
exercise reachable Copy/dismiss, refused stale prompt/window identity, visible backend reasons and
retention after failed Copy/detach. This is an external composition seam, not a newly installed
native VS action or an already-visible recovery window. Actual originating-instance UI, authoritative
origin registration and completed-transcript callback integration remain unconnected: existing
status IPC carries neither transcript nor full chat identity, and this task leaves the shared
CaptureControllerServer/CapturePill/PillHost files untouched. No production-ready live UI claim.

Offline route: `VsCopilotChatVoice.Reader.Tests.exe --recovery-clipboard-probe` passes53 assertions
(fake clipboard/surface only; no preferences or real UI). The unchanged pure routes remain recovery324,
clipboard43 and surface33; all four pass453 assertions. Independent audit found lossy conversion of
unpaired UTF16 surrogates could falsely acknowledge Copy. Strict encoding now refuses InvalidText
before clipboard Open; malformed high/low and valid-pair fakes pass. Source-inspected audit closure
confirmed the fix. Final fresh isolated no-deploy Rebuild has zero new warnings; only existing toolbar
VSTHRD010:55 remains. Ungated smoke returns2/SmokeGateRequired before native access. The final full
serial sweep passes41 routes/10,263 assertions from the fresh isolated no-deploy OutDir via
`scripts\agent\Invoke-OfflineRegressionSweep.ps1`; the new route is included, real smoke is not.
VSIX0.5.16 payload/reference exclusions pass; protected audio/capture/pill sources and pure contracts
remain unchanged. Real clipboard and originating-instance UI validation remain pending.

**Opt-in real smoke, for supervisor-approved Exp-machine-session validation only:**

```powershell
$env:VSCOPILOTCHATVOICE_CLIPBOARD_SMOKE = '1'
try { & '<isolated OutDir>\VsCopilotChatVoice.InputController.exe' --clipboard-recovery-smoke }
finally { Remove-Item Env:VSCOPILOTCHATVOICE_CLIPBOARD_SMOKE -ErrorAction SilentlyContinue }
```

The gate is checked before any native object/access. Smoke uses a fixed synthetic marker, no chat,
draft, microphone or engine; verifies the marker and restores the original supported formats before
releasing the same clipboard lock. It refuses unsupported snapshots instead of clearing them.
Clipboard is global to the interactive session, not isolated to Exp; this does not interact with
main VS or establish live Copy UI acceptance. Smoke has not been run by this task. The checklist
item stays not-done until the supervisor verifies both clipboard behavior and reachable origin UI.
No install, send, DPI, live microphone, stage/commit/push. Pending Phase6 work is preserved unchanged.

### Phase 6 slice A (pure policy models implemented offline; production unwired)

`src\Shared\ReplyPlaybackPolicy.cs` owns an existing bounded captured-reply catalog and returns
immutable Start/Pause/Resume/Stop decisions, never executing them. Its default is Speaker Off and
finish-current-then-latest. Read-all consumes every accepted reply in arrival order; latest policies
choose at a start boundary and report intentionally skipped IDs without evicting history. Pending
arrivals survive policy changes until selected/skipped, including changes while Stop is outstanding.
Stable-ID duplicates/conflicts and count/text overflow reuse the catalog's explicit outcomes.

Reader commands have separate command IDs and reply generations, a five-second injected-clock
deadline, acknowledgement fences and `IsCurrentCommand` dispatch validation. Immediate switching
waits for Stop acknowledgement before another Start. Pause retains intent across arrivals and
acknowledgement races; completion during start/pause/resume retires the finished reply rather than
resurrecting it. Stop/Speaker Off clear pending speech, not history. Speaker On permits future
arrivals and never automatically replays replies captured while Off. Failure requires confirmed
reader silence before reset; the model itself cannot establish actual worker silence.

Capture/read-aloud signals are modeled only: RequestReadAloudStop plus its acknowledged boolean,
and existing InputGestureDecision/GestureState snapshots from the owning coordinator lifetime.
The barrier stops current playback and cancels pre-stop pending speech intent. Starting/Listening/
Stopping/Cancelling block new speech commands; Transcribing/Idle retire capture without resuming
the interrupted reply. New arrivals during capture are retained but require explicit Resume or a
subsequent post-capture reply. Late signals/commands cannot revive retired generations. No mic,
read-aloud barrier, controller or real reader is wired by these models.

`src\Shared\SpeakerStateModel.cs` reuses Speaker-only patches and Window > Solution > Global >
built-in Off resolution. Preference identity/path and storage port are mandatory injections; there
is no default path, filesystem adapter or real-preference access. Window overrides are temporary;
Global/Solution can be remembered by an injected backend. Read/write/receipt failures propagate,
failed refresh does not apply a torn snapshot, and reentrant/cross-thread edits are refused.
Only Reader.Tests source-links the two new files; Reader/VSIX and manifest0.5.16 are unchanged.

Targeted isolated probes pass **799 assertions**: queue533, automatic177, Speaker89. They use only
synthetic replies, fake readers/clocks and uniquely isolated in-memory preference paths, and check
new-type exclusion from the actual rebuilt VSIX/Reader. Independent review found a completion racing
pause/resume acknowledgement; it is fixed with four terminal-race cases and source-verified closure.
Fresh isolated no-deploy solution Rebuild passes with zero new/changed-file warnings; only the known
HEAD toolbar VSTHRD010:55 remains. Full final coverage is **40 serial routes**, with per-route counts
in the table below (37 preserved routes plus these three models; expected total10,210).

Run from a fresh isolated OutDir, keeping deployment disabled and TEMP/TMP isolated:

```powershell
& .\scripts\agent\Invoke-OfflineRegressionSweep.ps1 -BinaryDirectory '<absolute isolated OutDir>'
# A targeted fake-only subset:
& .\scripts\agent\Invoke-OfflineRegressionSweep.ps1 -BinaryDirectory '<absolute isolated OutDir>' -Routes '--reply-queue-probe','--automatic-playback-probe','--speaker-state-probe'
```

The reusable runner rejects unknown/live routes, executes serially, suppresses existing speech-test
output and reports assertion counts (optional new JSON report). No speech/audio implementation,
UI, process ownership, preference-file adapter, live delivery, reopen or version-correlation feature
is added. Speaker remains the unchanged disabled toolbar preview. No live speech/mic, real chat
reading, Exp install/launch, staging, commit or push is authorized or performed by this slice.

### Phase 6 slice B (2026-11-23; gated external production composition, offline verified)

The three adapter layers compile into the external Reader and Tests, not into the VSIX. The
existing settings store also gains a no-legacy-import overload; its original constructor and
default behavior are preserved. The VSIX manifest/version and UI activation remain unchanged.

- `SpeakerPreferences` implements the slice A storage port. Its required preference path is an
  injected **directory root**, pinned for the adapter lifetime; global.xml and hashed solution XML
  use the existing exclusive lock, durable temporary write and atomic replacement. Reads do not
  create missing storage or import legacy preferences. Corruption throws visibly, failed writes
  retain the previous confirmed state, and only Speaker patches are accepted. Window overrides
  remain temporary. Tests touch uniquely owned temporary directories only, never real preferences.
- `ReplyDeliveryAdapter` subscribes only after opt-in, rejects changed source/input origins and
  incomplete/invalid replies, and forwards existing ReplyBlock data to the catalog/policy admission
  path. Ordered immutable copies, deduplication, conflicts and capacity refusals retain the catalog's
  existing semantics; outcomes are explicit content-free statuses. Disposal fences late callbacks.
- `ReplyPolicyDriver` maps Start/Pause/Resume/Stop decisions to `IReplyPlaybackReader`, accepts only
  matching generation/command/action acknowledgements, and connects completion/failure plus the
  existing capture/read-aloud signals. Immediate switching awaits confirmed Stop. Capture never
  resumes old speech automatically; closing waits for Stop acknowledgement, and missing acknowledgements
  fail visibly at the existing five-second model deadline. The owning host must call Tick; no timer,
  speech worker or process is started by these adapters.
- `ReplyPolicyRuntime` composes persisted scoped Speaker state, delivery and the driver. It permits
  only future replies after Speaker On/reopen; successful preference writes precede policy changes.
  All factories default off and accept only the exact injected opt-in string `1` (the future caller
  may supply `VSCOPILOTCHATVOICE_REPLY_POLICY`). Setting that environment variable alone currently
  activates nothing: there is deliberately no CLI/VS startup consumer in this slice.

**Authority/binding assumption:** the existing bridge reports ReplyFeed=false and provides no
authoritative completed-reply event. The injected event-source contract is a production seam, not
a fabricated native feed. The reader port still needs binding to existing PlayAsync/PauseAsync/
StopAsync and their verified state/retirement callbacks; task submission or CancelAsync write success
is not a silence acknowledgement. Reader UI/reopen, Concise/Detailed selection, native delivery and
real speech/capture integration remain pending. All corresponding checklist items stay partial.

New routes (pass a fresh VSIX DLL as the second argument):

| Route | Assertions |
| --- | ---: |
| `--speaker-persistence-probe` | 77 |
| `--reply-delivery-probe` | 34 |
| `--playback-driver-probe` | 107 |

They cover real isolated atomic persistence/corruption refusal, fake event sources/readers, queue
policies, delayed/wrong/late acknowledgements, pause/resume completion races, dictation interruption,
failure and close fencing, plus actual Reader default-gate/type-isolation checks. Earlier policy
routes remain533/177/89; settings432 and history651 pass. The targeted eight routes pass2,100 assertions.
Fresh isolated no-deploy Rebuild has zero new warnings (known toolbar VSTHRD010:55 only).
The final full serial sweep passes **47 routes / 13,186 assertions**; all earlier routes remain green.
The current UIA provider count is1,910: its isolation loop checks each available existing binary for
ten excluded types, so counts vary with the binary layout; protected UIA source is unchanged.
VSIX forbidden payload/reference checks pass and the manifest is unchanged. Existing default-bin
Reader packaging remained a caveat at this historical checkpoint; slice D now selects the explicit
isolated OutDir for packaged Reader payloads instead of stale default-bin output.
No speech, microphone, real chat/clipboard/UI interaction, Exp/VS launch, installation, staging,
commit or push is performed. The extracted unchanged SingleThreadGuard avoids importing recovery
logic into Reader; all protected capture/pill/insertion/recovery/audio files remain untouched.

### Phase 6 slice D (2026-11-23; offline Reader entry and native-source seams)

- The external `ReaderWindow.BindReplyDelivery` factory composes `ReaderReplyBinding` with the
  existing `ReplyPolicyRuntime`, `ReplyDeliveryAdapter` and `ReplyPolicyDriver`. Only exact injected
  opt-in `1` enables it; it must be bound while stopped, before legacy autoplay. Unbound constructors,
  command-line startup, toolbar behavior and manifest version remain unchanged. No environment
  variable alone activates this composition, and no real native provider is selected.
- `BindNativeReplyDelivery` accepts an injected `INativeReplyEvents` provider. The gated
  `NativeReplySubscription` snapshots completed variants through the existing catalog validation,
  queues at most 128 accepted events and marshals delivery onto the Reader dispatcher. It preserves
  ordering and reports origin/completion/validation/capacity refusals without reply content.
  Synchronous startup replay is retained until a consumer attaches; disposal and faults unsubscribe.
- Reader entry commands reuse existing Start/Pause/Resume/Stop. Acknowledgements require the
  actual speech state, not command submission; completions and failures retain reply generations.
  The existing heartbeat drives bounded policy deadlines and visible failures. Shutdown detaches
  after acknowledged Stop or after the external speech instance has actually been disposed, without
  erasing a timeout/failure reason. Immediate policy preserves its existing pause latch.
- Delivered variants are prepared in memory with the existing validated document builder before
  replacing presentation. Remembered Concise/Detailed uses the existing preference file; absent
  Concise never changes saved intent. Switching the current reply's version stays paused at the
  matching section, and its pause is forwarded to policy. Play/Pause/Stop route through policy only
  for the opted-in composition. No automatic reopen, toolbar Speaker activation or live dictation
  signal source is added; modelled capture/read-aloud-stop signals remain injectable.
- An explicit isolated build OutDir now supplies both packaged Reader files; normal builds retain
  their existing default path. Runtime payload remains only the VSIX DLL/pkgdef and Reader exe/config,
  plus required packaging metadata. Verify packaged hashes against the isolated output; no Capture,
  NAudio, runner, pill, launcher, controller or models may enter the VSIX.

New speech-free fake routes (no second argument):

| Route | Assertions |
| --- | ---: |
| `--reader-reply-binding-probe` | 56 |
| `--native-reply-subscription-probe` | 25 |

These cover default-Off/no past replay, generation/state acknowledgements, pause/version intent,
ordering/deduplication, policy switching, shutdown timeouts, corrupt/IO/access-denied preference
fallback without modifying saved bytes, delayed/disposed callbacks, native
snapshot mutation, bounded backlog and scheduler/consumer faults. Preference tests use owned
temporary directories only. Existing driver integration remains107; existing reader integration
continues to cover remembered selection and paused current-reply switching. The serial runner now
registers **51 offline routes**. One final complete serial sweep after the last code edit passes
**14,037 assertions**; fresh isolated no-deploy Rebuild passes with zero new warnings. Independent
review identified the preference fallback regression, the approved fix was applied, and the focused
recheck found no significant issues. Strict VSIX entry allowlist, all four runtime-file build hashes,
forbidden assembly references and manifest prefix **60,80,97** pass; version remains **0.5.16**.
UIA-provider isolation count is now2,021 because the binary type inventory includes the new seams.
The known toolbar VSTHRD010:55 is unrelated. No live VS/Exp, audible speech, microphone,
chat, clipboard, Send, installation, staging, commit or push is authorized by this slice.

Final slice D serial counts (all routes passed):

| Route | Assertions |
| --- | ---: |
| `--reader-reply-binding-probe` | 56 |
| `--native-reply-subscription-probe` | 25 |
| `--input-insertion-coordinator-probe` | 301 |
| `--speaker-persistence-probe` | 77 |
| `--reply-delivery-probe` | 34 |
| `--playback-driver-probe` | 107 |
| `--recovery-clipboard-probe` | 53 |
| `--reply-queue-probe` | 533 |
| `--automatic-playback-probe` | 177 |
| `--speaker-state-probe` | 89 |
| `--input-pill-probe` | 275 |
| `--input-pill-isolation-probe` | 223 |
| `--input-read-aloud-probe` | 61 |
| `--input-capture-wiring-probe` | 219 |
| `--input-backend-probe` | 426 |
| `--input-wiring-probe` | 221 |
| `--input-foundation-probe` | 203 |
| `--input-capture-probe` | 214 |
| `--input-commit-probe` | 198 |
| `--input-target-probe` | 55 |
| `--input-recovery-probe` | 324 |
| `--input-helper-probe` | 66 |
| `--input-clipboard-probe` | 43 |
| `--input-surface-probe` | 33 |
| `--input-insertion-adapter-probe` | 563 |
| `--input-uia-provider-probe` | 2,021 |
| `--input-uia-paste-probe` | 363 |
| `--voice-runner-probe` | 193 |
| `--capture-probe` | 250 |
| `--transcription-probe` | 96 |
| `--settings-probe` | 432 |
| `--gesture-probe` | 209 |
| `--toolbar` | 62 |
| `--native-reader-probe` | 626 |
| `--reader-playback-probe` | 220 |
| `--speech-worker-probe` | 110 |
| `--pill-probe` | 155 |
| `--pill-window-probe` | 111 |
| `--pill-host-probe` | 88 |
| `--pill-host-protocol-probe` | 265 |
| `--pill-anchor-probe` | 35 |
| `--pill-measure-probe` | 63 |
| `--pill-style-probe` | 25 |
| `--speech-options-probe` | 422 |
| `--reply-history-probe` | 651 |
| `--speech-capabilities-probe` | 152 |
| `--bridge-probe` | 209 |
| `--contracts-probe` | 136 |
| `--reader-model-probe` | 379 |
| `reader-self-test` | 1,868 |
| `reader-integration` | 320 |

### Phase 6/7 slice E (2026-11-23; offline reopen lifecycle and acceptance guards)

`ReaderReopenCoordinator` is an external Reader-only, exact injected opt-in `1` seam. It reuses
`ReplyDeliveryAdapter` and the bounded immutable catalog rather than inventing reply authority.
No CLI/startup consumer, concrete window/process factory, live reply source or VSIX behavior is
enabled. A new accepted same-origin completed reply can request a host through an injected factory.
Speaker Off, user pause and dictation suppress opening; enabling/resuming does not replay old replies.
After dismissal, only a fresh accepted reply can reopen. Duplicate/conflicting/incomplete/wrong-origin
or capacity-refused replies cannot create a host. A terminal failure fully disposes the coordinator's
source, timer, host and catalog while retaining its failure notice; no retry or late callback is active.
Ordinary dismissal still retires only the host, allowing a fresh future reply to reopen.

The host must acknowledge the current generation's non-activating Show with unchanged focus within
the existing five-second model bound before receiving any reply. Pending replies retain admission
order and defensive snapshots, including rapid arrivals. Already-visible hosts receive the caller's
current Speaker/pause/dictation intent without another Show. Pinned, absolute injected Speaker-root
and version-preference paths travel only through the local host context; the coordinator never reads
or writes preferences. A future concrete host must apply that intent to the existing playback policy
and preserve version selection. This slice does not implement or claim real window/focus acceptance.

The focused Phase 7 cleanup evidence covers the new owned-host lifecycle only: injected timer,
subscription and host disposal, timeout/fault/owner exit, obsolete factory results, callbacks after
shutdown, and closure during delivery. Expected host cleanup failures report explicitly; timer setup/
disposal errors propagate while remaining ownership is retired. No real processes, handles, clipboard
or capture resources are created by these new probes. Broader worker/clipboard and live exit acceptance
remain pending; the existing routes remain part of the complete sweep.

The existing read-only package checker now has a backward-compatible isolated-build mode:

```powershell
& .\scripts\agent\Test-VsixInstallation.ps1 -VsixPath '<isolated VSIX>' -BuildDirectory '<isolated OutDir>' -ExpectedVersion '0.5.16'
```

It checks the exact eight ZIP entries (four runtime files plus required metadata), all four payload
hashes against the build, forbidden assembly references, identity/version and manifest prefix60/80/97;
it reports package bytes without inventing a release-size threshold. Existing installed-verification
mode remains available. Negative archive fixtures cover missing/extra/forbidden/duplicate paths,
BOM, changed payload bytes, wrong version, forbidden references and missing build files. Fixtures
and the installed-mode compatibility check use uniquely owned temporary directories only.

| New offline route | Assertions |
| --- | ---: |
| `--reader-reopen-probe` | 31 |
| `--reader-reopen-cleanup-probe` | 58 |
| `--vsix-payload-probe` | 15 |
| `--input-uia-provider-probe` (updated isolation inventory) | 2,039 |

Targeted probes pass104 assertions; the serial runner now registers54 routes without a nested
duplicate sweep. Fresh isolated no-deploy Rebuild passes with zero new warnings (baseline toolbar55
only). Strict actual package checks pass: four runtime hashes/references, manifest60/80/97 and
version0.5.16; package size is568,558 bytes. Independent review's terminal-failure cleanup finding
was fixed with user approval; focused recheck closes it with no significant new issues. One final
complete serial sweep after the last code edit passes **54 routes / 14,159 assertions**. All unchanged
route counts remain as listed in the final slice D table above; the three new routes and changed
provider isolation count are listed here. Existing preferences/version/driver/recovery/clipboard
routes all remain green. Documentation/backtick-corruption and whitespace checks pass after the
dashboard regeneration. The checklist remains partial for live reopen, broad
cleanup and final all-production-wired acceptance. No live VS/Exp, speech/microphone/chat/clipboard,
Send, staging, commit or push. Protected graph/instruction files are untouched.

### Phase 6 slice F (2026-11-23; offline error and cleanup review)

The source catch/fallback review distinguishes explicit refusal/recovery, expected cancellation and
optional capability degradation from hidden failures. Detailed preference fallback remains visible,
does not overwrite the remembered choice, and retains paused current-reply version switching.
Reader CLI/capability failure diagnostics now emit exception type and HRESULT only, never exception
messages, stack traces, reply text, audio or paths. Functional result delivery is not diagnostic logging.

Surgical fixes cover native subscription scheduling/refusal faults, reopen setup after timer ownership,
read-aloud stop fan-out after a failed callback, truthful native cancellation, reported deferred audio
restoration and all-resource settings/package/metadata teardown. Settings close cancels pending voice
discovery/preview launches, flushes pending isolated preferences and fences stale save/timer callbacks.
Invalid-colour fallback and failed scope refresh stay visible instead of being replaced by Saved,
Loaded or reset-success labels. External Reader close attempts source, timer, speech and final driver
retirement even after an earlier failure; a failed source unsubscribe cannot skip the playback Stop.
Capture/transcription/pill/worker failure and cleanup regressions use fake resources or owned fake
child processes only. The VSIX still hosts presentation and status transport, never capture or synthesis.
No gate is enabled, no live source is selected, and the manifest remains0.5.16.

New offline routes: `--error-boundaries-probe`, `--external-failure-cleanup-probe` and
`--offline-sweep-probe`, registered in
the existing serial sweep. One final57-route serial sweep after the last code/script edit passes
14,430 assertions. Fresh isolated no-deploy Rebuild passes with zero changed-file warnings (the
untouched toolbar line55 VSTHRD010 is pre-existing). Strict VSIX entries, four runtime hashes,
forbidden references and manifest60/80/97 pass: version0.5.16,574,702 bytes. Independent source
recheck closes F1-F7 with no remaining scoped finding; final documentation/dashboard parity also passes.
Real microphone unplug, VS exit, foreground/
clipboard interaction and final release acceptance remain separate supervisor checks. No live actions,
installation, Send, staging, commit or push are performed by this slice.

The external review fixes failed stdout/stderr drains becoming successful partial transcripts,
unverified engine termination becoming a stopped result, raw worker/runner diagnostic content,
requested transcription cancellation becoming Failed, pill stdin failure exiting successfully and
throwing worker subscribers skipping notification/teardown. Offline scenarios cover an owned killed
worker/pill, an engine crash with an owned descendant, simulated unplug after PCM readiness and
owner exit during Listening. Optional unavailable geometry/style/model-list capabilities and
fail-closed parsing remain intentional; they never authorize insertion or successful capture.

The independent static review identified seven in-scope gaps: completed capture timeouts mistaken
for pending cleanup retained recording ownership (medium lifecycle risk); failed capture-source
event removals skipped remaining cleanup/completion (medium lifecycle risk); cancelled stop fan-out
missed late aggregate diagnostics (small/low-risk correction); and synchronous subscription replay
failure retained the partially constructed subscriber (medium callback risk). Its follow-up found
the outer Reader runtime could poison ownership on wrong-thread disposal (low-risk correction)
and skip entry-binding retirement after policy cleanup failed (low-to-medium risk). Expected native
stderr also aborted the serial runner before exit/PASS checks (small/low-risk correction).
Collection now preserves stderr while still refusing nonzero exits and missing/duplicate summaries;
the fake-executable collector fixture has6 assertions. All seven are corrected and independently
rechecked; the final full sweep passes every earlier route. Malformed speech-worker input intentionally uses Error/EOF
as its failure channel; its established exit-zero contract is not treated as successful speech.

Owned-WAV deletion failure is explicit and retryable, never an unnoticed Cancelled/success result.
Completed capture timeouts release ownership; genuinely pending native cleanup retains its session
and thread-affine mutex for retry. Each capture/operation event removal is attempted independently,
then source/file cleanup and completion settlement continue. Optional stale sweeping and pill
diagnostics cannot fail capture solely because reporting fails: fixed stderr/Trace attempts and
atomic failure counters preserve evidence when every sink is unavailable. A permanently blocked
native source and the existing pre-job-assignment child-spawn race remain release risks, not offline
claims of complete native cleanup.

#### Slice F final serial route counts

| Route | Assertions | Route | Assertions |
| --- | ---: | --- | ---: |
| `--error-boundaries-probe` | 26 | `--external-failure-cleanup-probe` | 155 |
| `--offline-sweep-probe` | 6 | `--vsix-payload-probe` | 15 |
| `--reader-reopen-probe` | 31 | `--reader-reopen-cleanup-probe` | 61 |
| `--reader-reply-binding-probe` | 68 | `--native-reply-subscription-probe` | 29 |
| `--input-insertion-coordinator-probe` | 301 | `--speaker-persistence-probe` | 77 |
| `--reply-delivery-probe` | 40 | `--playback-driver-probe` | 111 |
| `--recovery-clipboard-probe` | 53 | `--reply-queue-probe` | 533 |
| `--automatic-playback-probe` | 177 | `--speaker-state-probe` | 89 |
| `--input-pill-probe` | 275 | `--input-pill-isolation-probe` | 223 |
| `--input-read-aloud-probe` | 73 | `--input-capture-wiring-probe` | 219 |
| `--input-backend-probe` | 426 | `--input-wiring-probe` | 221 |
| `--input-foundation-probe` | 203 | `--input-capture-probe` | 214 |
| `--input-commit-probe` | 198 | `--input-target-probe` | 55 |
| `--input-recovery-probe` | 324 | `--input-helper-probe` | 66 |
| `--input-clipboard-probe` | 43 | `--input-surface-probe` | 33 |
| `--input-insertion-adapter-probe` | 563 | `--input-uia-provider-probe` | 2075 |
| `--input-uia-paste-probe` | 363 | `--voice-runner-probe` | 193 |
| `--capture-probe` | 250 | `--transcription-probe` | 96 |
| `--settings-probe` | 439 | `--gesture-probe` | 209 |
| `--toolbar` | 62 | `--native-reader-probe` | 626 |
| `--reader-playback-probe` | 220 | `--speech-worker-probe` | 110 |
| `--pill-probe` | 155 | `--pill-window-probe` | 111 |
| `--pill-host-probe` | 88 | `--pill-host-protocol-probe` | 265 |
| `--pill-anchor-probe` | 35 | `--pill-measure-probe` | 63 |
| `--pill-style-probe` | 25 | `--speech-options-probe` | 422 |
| `--reply-history-probe` | 651 | `--speech-capabilities-probe` | 152 |
| `--bridge-probe` | 209 | `--contracts-probe` | 136 |
| `--reader-model-probe` | 379 | `reader-self-test` | 1868 |
| `reader-integration` | 320 | | |

#### Slice F changed files

- `src\Shared`: ExternalCaptureDriver.cs, NativeReplySubscription.cs, ReaderReopenCoordinator.cs,
  ReaderReplyBinding.cs, ReplyDeliveryAdapter.cs, ReplyPolicyRuntime.cs, SpeechWorkerHost.cs and new OwnedResourceCleanup.cs.
- `src\VsCopilotChatVoice.Capture`: CaptureSession.cs, RecordingHygiene.cs, RecordingOperation.cs and Transcription\TranscriptionRunner.cs.
- External InputController CapturePill.cs; PillHost Program.cs; VoiceRunner PillRunnerBridge.cs, Program.cs and RunnerOptions.cs.
- External Reader ReaderPrototype.cs, SpeechCapabilityDiscovery.cs and its project file.
- VisualStudio ChatBridgePoc.cs, ChatMetadataBridge.cs, ReadAloudCaptureStop.cs, ReaderSpeechBackend.cs,
  ReaderToolWindowControl.cs, SettingsView.cs, VoicePackage.cs and its project file.
- Reader.Tests InputReadAloudRegressionTests.cs, ReaderRegressionTests.cs, ReaderReopenRegressionTests.cs,
  ReaderReplyBindingRegressionTests.cs, ReplyIntegrationRegressionTests.cs, SettingsRegressionTests.cs,
  new ErrorBoundaryRegressionTests.cs, new ExternalFailureCleanupRegressionTests.cs and its project file.
- scripts\agent\Invoke-OfflineRegressionSweep.ps1 and new tests\Test-OfflineRegressionSweep.ps1.
- README plus docs\CODE_SUMMARY.md, DESIGN_DECISIONS.md, FEATURE_CHECKLIST.md, FEATURE_DASHBOARD.md,
  feature-dashboard.html, KEY_FLOWS.md, PROJECT_STATE.md and SCRIPTS.md.

NativeReaderView.cs/AudioPolicy.cs, graph/dependency JSON and copilot-instructions are not edited by
this slice. User-managed slice E Exp validation and wt-reader-a11y changes remain separate. Existing
silent-output speech regression routes stay audio-suppressed; all preference/clipboard fixtures are
isolated or fake. No source is staged, committed or pushed.

### Phase 7 slice G2 (2026-11-23; control accessibility, offline only; version stays 0.5.16)

Three accessibility findings were confirmed against source before any change. Live accessibility acceptance stays open.

- Mic guidance (VSIX `ChatInputWiring.cs`): the mic button keeps its mouse-only hold-to-record behaviour; no Click or key
  path was added, so Enter or Space on the button never records and all availability, identity and ownership gates are
  untouched. The ToolTip and HelpText (never the accessible Name) now end with truthful guidance in every state: hold the
  configured Left Ctrl or Right Ctrl key (read from the configured gesture key) while keyboard focus is in the attached
	Copilot Chat input, and Enter or Space on this button does not record. Offline mode explicitly describes a
  microphone-free lifecycle exercise rather than recording. Disabled and failure guidance is retained.
- Recovery form (external InputController `CaptureInsertionHost.cs`): the existing private `RecoveryForm` was edited in
  place, not extracted or made visible. It now has stable automation names, an accessible name, description and Dialog
  role, Copy and Dismiss accessible names/descriptions, tab order status, Copy, Dismiss (status is not a tab stop) and
  `CancelButton` bound to Dismiss. Insertion, clipboard and Copy/Dismiss callback semantics are unchanged; accessible
	form/button metadata is static and carries no transcript or path. The status label retains its displayed
  content-free notice as its accessible name.
- Pill: source already sets `AutomationProperties.Name` to `Primary[. Secondary]` for every state, so this slice adds
  test coverage only. No live-region behaviour was added.

Offline routes: `--input-capture-wiring-probe` 267 (was 219; actual VSIX DLL guidance for both hold keys and backend modes, every state,
no activation on Click), `--pill-window-probe` 150 (was 111; accessible name per state and failure) and the new
`--recovery-form-a11y-probe <InputController.exe>` (controller mode, 25 assertions; reflects into the actual private
form, never shows it, touches no clipboard). The earlier route tables in this file show pre-G2 counts for the first
two routes. The initial agent nine-route run passed 1,353 assertions. After independent review, the supervisor's
ten-route run passed 1,576 assertions, including unchanged `--input-wiring-probe` 221, `--input-recovery-probe` 324,
`--input-insertion-coordinator-probe` 301, `--input-capture-probe` 214, `--recovery-clipboard-probe` 53,
`--offline-sweep-probe` 6 and `--vsix-payload-probe` 15; no full sweep was run for this slice. The recovery probe's
STA thread is background so its timeout cannot retain the executable. Verify the first
two with a fresh isolated no-deploy Rebuild whose OutDir is under the repository (source-scanning routes search upward
for `VsCopilotChatVoice.slnx`). The built VSIX is version 0.5.16 with only the DLL, pkgdef, Reader.exe and its config.

Not proven offline: `CancelButton.PerformClick` is not an Escape test and a hidden form may refuse it, so the probe raises
the buttons' click handlers instead; physical Escape, whether the non-activating recovery window can be reached by
keyboard (Alt+Tab access is not claimed), Narrator announcements for the recovery form and the mic help text, and
label-change announcements remain live-unverified. Changed files: ChatInputWiring.cs, CaptureInsertionHost.cs,
InputCaptureWiringRegressionTests.cs, PillWindowRegressionTests.cs, new RecoveryFormAccessibilityRegressionTests.cs,
ReaderRegressionTests.cs, the Reader.Tests project file, Invoke-OfflineRegressionSweep.ps1, README and docs.

### Phase 5 slice 7 (2026-11-22; capture pill isolation and short-recording fix, fixed offline only)

Live testing of the slice5 pill showed a late first-press pill, a pill that could stall capture,
and a `CaptureControllerFailed` IOException on short presses. This slice fixes them offline.
**Live retest is pending**; the VSIX version is not bumped and nothing is installed.

- **Short-recording IOException, root cause.** A Stop is only honoured after Ready, so a quick tap
  yields a tiny WAV. `RecordingOperation` handed every recording to the engine, and whisper.cpp
  refuses input under 1 s, so the engine returned a non-success status. The controller mapped it to
  `Failed` ("External transcription failed: ..." IOException) and the extension cancelled with
  `CaptureControllerFailed`. This matches the live timing (0.3-0.8 s after CaptureStopped, the engine
  and model load). Now the controller skips the engine below `MinimumTranscribableDuration` (1 s,
  enabled only by the controller `Program`) and ends the capture as `Cancelled`, which the extension
  already handles. The pill shows the new `PillFailure.TooShort` notice ("Recording too short", 3 s).
  The WAV is still deleted. Silent or empty-transcript recordings of 1 s or more still end as `Failed`.
- **Pill isolation.** `CapturePill` is rewritten: every call returns at once and cannot throw. Each
  pill host has its own worker thread that launches the process and writes frames; commands wait in a
  bounded queue, so the first Start is queued while a cold host launches. A lost host (exit, write
  failure or stall, queue overflow, missing file) is killed before anything waits on its pipe, reported
  once through a content-free diagnostic (exceptions from it are swallowed), and respawned at the next
  start (immediately only if it had lived 2 s or more, so a crashing host cannot loop). Shutdown is
  bounded. An invalid or stale window handle leaves the warm host alone.
- **First-write defect.** The redirected stdin pipe has no buffer, so the first write blocks until the
  host reads. A cold WPF host starts reading late, and the old 500 ms write limit could lose the pill
  and orphan the host. The first write now gets a 10 s startup allowance; later writes keep 500 ms.
- **Pre-warm.** The capture backend starts the pill host as soon as it binds, for the owner's main
  window handle. A mismatched or floating chat window falls back to a queued lazy launch.
- **Idle cost.** The PillHost measurer samples once a second while the pill is hidden and every
  250 ms while it is shown or just commanded.
- No pill protocol change and no secondary Transcribing text: model load happens inside the engine
  process during Transcribing, so there is no earlier model-initialisation stage to show.

New offline route `VsCopilotChatVoice.Reader.Tests.exe --input-pill-isolation-probe` passes
**223 assertions** (fake host/PCM/engine only, isolated temporary directories): the short-recording
reproduction (IOException with the check off, Cancelled plus notice with it on, long-enough control),
cold, slow and lost hosts, pre-warm and window change, quick taps, Esc and cleanup. Changed counts:
`--pill-window-probe` 111 and `--pill-host-protocol-probe` 265 (one more `PillFailure`).
All other documented routes keep their counts. Remaining risk: pre-warm window match, real PillHost
idle cost and Start-to-Ready time (1.0-1.4 s live) are unverified until the live retest.

### Phase 5 slice 6 (approved fallback design drafted; offline only)

Item116 now has a design, not a production adapter. See the slice6 sections in
`docs\DESIGN_DECISIONS.md` and `docs\IMPLEMENTATION_PLAN.md`. The existing test-only pure
helper, commit policy and originating-chat recovery contracts already express the required
binding, revision, append/read-back acknowledgement, uncertainty and single-send decisions;
no types, runtime wiring, dependencies, test routes or manifest changes were needed.

The proposed external adapter ranks direct ValuePattern read/set ahead of TextPattern reading
with clipboard paste, then synthetic keys, subject to the same safety requirements. TextPattern
is not an insertion API. SetValue replaces the full value; paste/keys can replace a selection or
reach a different focused control. None provides atomic compare-revision-and-append by itself.
Preflight checks and matching read-back do not prove that concurrent user edits were preserved.
The legacy UIA script remains unsupported by the guarded contract; the design does not relabel it
as a revision-guarded backend or authorize best-effort automatic insertion.

Future delivery must bind the originating instance/chat/epoch/HWND/prompt at Start, reject changed
drafts (including edit-and-revert), never activate another window or retarget a switched chat,
verify the complete expected draft, and retain uncertain/unreachable results through the existing
recovery model. Automatic send remains off by default and needs independent conditional-send
proof, exact read-back and fresh approval. The pill HWND and status-pipe session are not a draft
identity or delivery capability. Transcript/baseline content stays external and out of status IPC,
logs and docs. Closed-window recovery has no claim of durability after the external owner exits.

Documentation-only verification: shared contracts/fake fixtures reviewed, checklist/dashboard
regenerated, source/runtime unchanged. No build or probes rerun; the slice5 counts below remain
historical measurements, not slice6 acceptance. No live UIA/window/chat, clipboard, microphone,
insertion/send, Exp launch/install, DPI, staging, commit or push. Next is separately authorized
offline adapter/capability work; there is no new manual live test in this slice.

### Phase 5 wiring slice 5 (0.5.16 candidate; offline verification complete)

The external capture controller optionally drives the existing PillHost with an explicit
`--pill-host <absolute exe>` option. It source-links the existing pure PillRunnerBridge/protocol;
the VSIX has no pill, Capture, NAudio, runner/controller/launcher or model dependency added.
Without that option the default capture and offline behavior stay unchanged. No host is discovered.
Capture still requires the existing Debug/Exp frontend opt-in and separately approved external
hardware gate; these code/tests do not authorize microphone use.

Only the optional controller advertises CaptureWindowMetadata. A capture client sends the originating
window's positive decimal HWND as a sixth Start-only field after negotiation. Other commands and all
responses remain five-field status-only frames; no text, audio or paths travel over either pipe.
Malformed numeric metadata is rejected; an absent, stale or wrong-owner HWND simply skips the pill.
The host is launched with `--chat-hwnd <hex> --capture-lifecycle`: this mode skips draft/text-pattern
reads and maps geometry through PillAnchorMapper to a position wholly above the prompt textbox,
or hides if that position cannot fit safely. Existing standalone pill placement remains unchanged.

Shared recording Ready/live levels drive Listening, recording retirement drives Transcribing and
post-WAV-cleanup completion shows a three-second "Transcription complete / Nothing was inserted"
notice, never a false Inserting state. Existing cancellation/error notices clear after three/ten
seconds; terminal states end Listening/level sampling immediately. Disconnect/owner exit closes
the owned host and clears all presentation. A bounded 64-frame writer flushes stdin within a
500 ms deadline; missing/crashed/blocked optional hosts produce content-free diagnostics but do
not fail capture/transcription. No delivery, clipboard or send adapter is connected.

Offline route:
`VsCopilotChatVoice.Reader.Tests.exe --input-pill-probe <isolated VSIX DLL>`.
The route passes **275 assertions**, using fake host/PCM/engine processes and synthetic
offscreen chat fixtures only. It covers actual-DLL HWND negotiation, strict frame/options validation,
lifecycle order/live levels, generations/cancel/failure, owner/engine/WAV cleanup, optional-host
loss/backpressure, geometry containment, timed non-inserting notices and worker-thread HWND refusal.
The raw stdin buffering
defect found by the first probe was fixed by explicitly flushing each bounded frame.

The dispatcher fix removes the redundant conditional coordinator VerifyAccess and its new pragma.
The HWND getter explicitly checks its owning dispatcher before reading WindowInteropHelper; wrong-thread
access throws, and the actual-DLL regression verifies that refusal. This preserves the instance dispatcher
contract without spreading a global-main-thread requirement through the asynchronous coordinator.

Final fresh isolated VS MSBuild Rebuild (`DeployExtension=false`, short repository-child OutDir/TEMP/TMP)
passes with **zero warnings in changed files**. Only the known HEAD ChatToolbarIntegration.cs:55 VSTHRD010
remains. Independent read-only regression review found no scoped issues. One final full serial sweep after
the source edits passes **37 routes / 9,411 assertions**. All applicable documented offline reader/input/pill
routes are included; hardware, visible-pill, real-engine and live-chat routes are excluded. Existing speech
tests use suppressed/null output; the new pill route uses fake processes only. Earlier counts elsewhere
describe historical snapshots. The table below also includes the later Phase6 slice A targeted
model counts and later merged/adapter routes; the original slice5 closure above remains37 routes/9,411 assertions.

| Route | Assertions |
| --- | ---: |
| `--speaker-persistence-probe` | 77 |
| `--reply-delivery-probe` | 34 |
| `--playback-driver-probe` | 107 |
| `--recovery-clipboard-probe` | 53 |
| `--reply-queue-probe` | 533 |
| `--automatic-playback-probe` | 177 |
| `--speaker-state-probe` | 89 |
| `--input-pill-probe` | 275 |
| `--input-pill-isolation-probe` | 223 |
| `--input-read-aloud-probe` | 61 |
| `--input-capture-wiring-probe` | 219 |
| `--input-backend-probe` | 426 |
| `--input-wiring-probe` | 221 |
| `--input-foundation-probe` | 203 |
| `--input-capture-probe` | 214 |
| `--input-commit-probe` | 198 |
| `--input-target-probe` | 55 |
| `--input-recovery-probe` | 324 |
| `--input-helper-probe` | 66 |
| `--input-clipboard-probe` | 43 |
| `--input-surface-probe` | 33 |
| `--input-insertion-adapter-probe` | 569 |
| `--input-uia-provider-probe` | 1,989 |
| `--input-uia-paste-probe` | 361 |
| `--voice-runner-probe` | 193 |
| `--capture-probe` | 250 |
| `--transcription-probe` | 96 |
| `--settings-probe` | 432 |
| `--gesture-probe` | 209 |
| `--toolbar` | 62 |
| `--native-reader-probe` | 626 |
| `--reader-playback-probe` | 220 |
| `--speech-worker-probe` | 110 |
| `--pill-probe` | 155 |
| `--pill-window-probe` | 111 |
| `--pill-host-probe` | 88 |
| `--pill-host-protocol-probe` | 265 |
| `--pill-anchor-probe` | 35 |
| `--pill-measure-probe` | 63 |
| `--pill-style-probe` | 25 |
| `--speech-options-probe` | 422 |
| `--reply-history-probe` | 651 |
| `--speech-capabilities-probe` | 152 |
| `--bridge-probe` | 209 |
| `--contracts-probe` | 136 |
| `--reader-model-probe` | 379 |
| Reader `--self-test` | 1,868 |
| Reader.Tests (no arguments; suppressed-output integration) | 320 |

Historical slice5 packaging snapshot: VSIX0.5.16 was 484,078 bytes; forbidden Capture/NAudio/runner/pill/launcher/controller/model payloads
and assembly references are zero; known external source-linked types are absent from both packaged DLL
and Reader. The packaged extension DLL equals the fresh rebuilt DLL; source/package manifests are BOM-free.
The existing package rule still bundles default-bin Reader bytes, which differ from isolated Reader;
bundled Reader equivalence is not claimed. Protected audio hashes match; graphs/instructions/speech
artifacts and existing backlog notes were not changed by this work. Temporary validation roots are removed
after verification. Delivery/recovery and live lifecycle/visual acceptance remain separate pending work.
Candidate0.5.16 is not installed. No live microphone, real pill painting, Exp launch/install, draft/clipboard/
send, DPI, stage, commit or push occurred. No manual live check is authorized now; installation/Exp and
microphone acceptance need fresh approval after offline closure.

### Phase 5 wiring slice 4 (0.5.15 candidate; acknowledged read-aloud stop, offline only)

Behind the unchanged Debug/Exp + exact `VSCOPILOTCHATVOICE_INPUT_CAPTURE=1` gate, a capture request
now stays Starting while read-aloud is stopped. No external controller Start is sent until that stop is
acknowledged. Native reader Stop invalidates the active prompt/queued paragraph or launch and cancels
its owned session. Legacy reader and settings Preview stops are also registered. A process-local speech
pause prevents new extension-owned worker launches/queued Speak commands while waiting and recording.
Ordinary offline wiring and ungated reader/preview behavior remain unchanged.

Existing CancelAsync proves a cancellation write, not worker silence. This slice reuses existing shutdown/
owned-process teardown and acknowledges only verified speech-worker process exit; no new speech or
capture wire fields are needed. Graceful shutdown waits up to two seconds, then only that owned worker
may be killed and its exit verified (two-second bound). Failed exit verification remains an explicit blocker,
never an assumption of silence. The whole capture-start stop barrier is limited to five seconds. Failure or
timeout displays a read-aloud-stop failure, retires the coordinator to Idle and sends no capture Start.
Cancellation, focus loss, disconnect and disposal retire a pending request locally; late acknowledgements
only release their obsolete pause, never start a cancelled/newer generation. Early gesture release retains
the existing Stop-after-Ready behavior. The speech pause is released on matching capture Stopped or
terminal/cancel retirement, so transcription does not unnecessarily inhibit playback.

Scope: all speech workers owned by this extension process (native reader, legacy reader and settings
Preview), not unrelated applications, script-based TTS or another Visual Studio instance. Capture remains
external; the VSIX still has no Capture/NAudio/runner/controller/pill/launcher/model reference or payload.
AudioPolicy.cs and ReaderSpeechBackend.cs are unchanged. No transcript, audio or paths are added to
status IPC or decision logs. No automatic resume, live recording, insertion/send or clipboard action is added.

Offline route: `VsCopilotChatVoice.Reader.Tests.exe --input-read-aloud-probe <fresh VSIX DLL>`.
It passes 61 assertions using fake readers/controllers and synthetic offscreen chat fixtures: actual owned
process exit (no synthesizer), native Stop/retirement and pending-launch cancellation, late paragraph rejection,
acknowledged/never-acknowledged stop, cancellation/timeout/disposal late acknowledgements and idle stop.
Fresh independent isolated no-deploy build and all **21 serial routes pass 4,259 assertions**, with no
high-confidence scoped findings: reader-stop61, capture-wiring219, backend426, offline-wiring219,
foundation203, input-capture214, commit198, target55, recovery324, helper66, clipboard43, surface33,
runner193, capture250, transcription96, settings432, gesture209, toolbar62, native626, playback220 and
speech-worker110. The new reader-stop route has no synthesis; the existing speech-worker route uses
null-output synthesis only. The audit build emitted zero warnings; the earlier toolbar warning is not a
claimed source fix. VSIX0.5.15 forbidden payloads/references are zero; source/package manifests are BOM-free.
The existing package still uses default-bin Reader bytes, not the isolated Reader (different hashes;
bundled equivalence is not claimed). Protected audio-source hashes match. Owned validation roots were removed.
Use short isolated repository-child OutDir and TEMP/TMP with the documented no-deploy VS MSBuild flags;
run routes serially and keep preferences isolated. Include the existing silent `--speech-worker-probe`
alongside the prior 19 routes and the new stop route to cover unchanged host cancellation behavior.

Candidate0.5.15 is not installed; user-reported Exp remains0.5.13. Slice2/3 were committed as468b33a;
the concurrent docs-only backlog commitfcc8f13 is preserved and did not change the audited runtime.
No microphone, real chat/draft, send, clipboard, Exp launch/install, stage, commit or push is authorized here.
Checklist113 stays partial for live lifecycle acceptance; guarded delivery/recovery and the four live checks
remain pending. A next manual check still requires fresh Exp-only launch/install approval, and microphone
acceptance separately requires explicit approval plus the external hardware gate. Earlier slice sections are historical.

### Phase 5 wiring slice 3 (0.5.14 historical candidate; capture frontend, offline validation only)

The extension now accepts a separately selected CaptureBackend controller only with Debug,
`/RootSuffix Exp` and exact launch value `VSCOPILOTCHATVOICE_INPUT_CAPTURE=1`. This gate is independent
of `VSCOPILOTCHATVOICE_INPUT_OFFLINE`; capture takes precedence if both are set. When it is unset,
the existing offline gate, Offline-only capability requirement and five-second lifecycle behavior are unchanged.
With neither gate, the mic stays disabled. The external controller must still be started separately;
the VSIX neither starts nor references/packages Capture, NAudio, runner, controller, pill, launcher or models.

After binding and supported-chat attachment, the mic is enabled with the distinct accessible label
"Capture backend hold-to-talk (status only; no delivery)". Saved Hold key and mic gestures drive correlated
Start/Stop/Cancel. Ready, Stopped, Complete, Failed and Cancelled advance or retire the same generation; automatic
capture retirement advances to transcription, and cancellation racing Complete never accepts a result.
Failed returns the coordinator to Idle with a persistent visible failure tooltip/accessibility notice,
cleared only by a deliberate retry. Disconnect cancels active work and disables an unavailable mic.
Start/Stop/Cancel acknowledgement deadlines remain five seconds; capture completion has a bounded
640-second budget (30-second capture plus up to 600-second engine and cleanup), reset to 610 seconds
after Stopped. No transcript, audio, paths, insertion, clipboard, Copy UI or send travels over this status-only pipe.

Acknowledged read-aloud stop remains open: the current observer's readiness input is not a stop acknowledgement.
This slice does not change reader audio policy or speech behavior. Production delivery/recovery adapters remain
unwired and checklist 113 stays partial; the four live acceptance rows remain blocked. The independent capture
opt-in does not authorize recording: actual hardware still requires fresh explicit user approval and exact
`VSCOPILOTCHATVOICE_CAPTURE_HW=1` in the external controller's environment. Do not enable it for these tests.

Offline fake-controller route: `VsCopilotChatVoice.Reader.Tests.exe --input-capture-wiring-probe <fresh VSIX DLL>`.
It exercises the actual extension DLL with synthetic offscreen chat fixtures and fake status-only controllers,
including saved Left Ctrl, early release, delayed completion, command deadlines, failure/retirement, cancellation
races, capability/session/generation fencing, visible failure and deliberate retry. No microphone, real engine,
real chat, clipboard, Exp launch or install is used. Fresh independent isolated no-deploy build and all 19
serial routes pass **4,087 assertions**, with no high-confidence scoped runtime findings: capture-wiring219,
backend426, offline-wiring219, foundation203, input-capture213, commit198, target55, recovery324, helper66,
clipboard43, surface33, runner193, capture250, transcription96, settings432, gesture209, toolbar62,
native626 and playback220. All existing 18 route counts are unchanged. VSIX0.5.14 forbidden payloads and
assembly references are zero; source/package manifests are BOM-free. Only the pre-existing toolbar VSTHRD010
warning remains. Packaging caveat: the existing project rule bundles the default-bin external Reader executable,
not the fresh isolated build; their hashes differ. This sweep does not establish bundled Reader equivalence.
Use the documented VS MSBuild command with `/p:DeployExtension=false /p:UseSharedCompilation=false`
and a short absolute repository-child `/p:OutDir`; keep TEMP/TMP short and preferences isolated. Run routes serially.

User-reported installed Exp version remains 0.5.13; candidate 0.5.14 is not installed. No manual live action is
authorized now. Next manual step requires separate approval for an Exp-only install/launch and a fake-controller,
no-microphone status-lifecycle check before any hardware acceptance. Do not expect dictation or delivery in this slice.
Owned validation roots were removed. Earlier slice checkpoints below describe their historical state,
not current frontend readiness.

### Phase 5 wiring slice 2 (0.5.11 historical candidate; external backend, offline validation only)

The external InputController now has a separate real capture/transcription backend behind Start/Stop/Cancel.
VoiceRunner and InputController share `RecordingOperation` and `RecordingHygiene` in the external Capture
library; recording, WAV writing, current-user ownership, stale-file hygiene and engine execution are not copied.
The controller references Capture externally and source-links the existing pure `RunnerOptions`; it does not
reference the VoiceRunner assembly or use the pill. No external component, NAudio, model or recording is
referenced or packaged by the VSIX. Its mic remains disabled by default, and its existing gated client still
requires **Offline** capability: it cannot activate this real backend accidentally. The user reports Exp now has
0.5.10 from committed HEAD6364e04; this task does not launch, install into or otherwise touch Exp.

The existing `--offline --owner-pid <pid>` mode is unchanged. The new, separately selected mode is
`--capture --owner-pid <pid> --engine <absolute exe> --model <absolute model> [--language xx]
[--leading-args value] [--timeout-seconds 1..600]`. It refuses hardware use unless
`VSCOPILOTCHATVOICE_CAPTURE_HW` is exactly `1`; setting a gate is **not** user approval. No live microphone
or real engine is authorized or used for this slice. Engine/model paths must be supplied by the user; there is
no discovery, download or bundled model. Maximum capture is 30 seconds, with early Stop deferred until Ready.

An owned worker acquires/releases recording ownership on the same thread; native capture must retire before
ownership is released or transcription starts. The pipe sends only correlated status frames: CaptureBackend,
Ready, Stopped, Complete, Cancelled, Failed and Ignored; no transcript, audio, draft or path fields. Stopped
acknowledges retired capture independently of the configured transcription timeout, not the offline client's
five-second completion budget. Complete is sent only after successful transcription and owned-WAV cleanup.
Cancel, disconnect and owner exit cancel the owned engine and delete the owned WAV; cleanup failures are
explicit failures, never successful cleanup claims. Failed CreateNew never deletes someone else's file.
Unavoidable native-driver hangs cannot be forcibly interrupted; ownership is not released early.

After the documented short isolated no-deploy solution build, run
`VsCopilotChatVoice.Reader.Tests.exe --input-backend-probe <fresh InputController EXE>`.
The parent run passes 426 fake-only assertions: timed/early stop, startup/listening/transcription cancellation, failure and
cleanup refusal, contention/hygiene/file ownership, capability fencing, generation/origin checks, status-only
IPC, a successful 6.5-second fake transcription, and real synthetic owner-exit/engine retirement. Existing
wiring roundtrips now pass 219 assertions (all earlier 215 retained), and VoiceRunner remains 193.
Both audit fixes were approved and implemented. Test-only PID reads use compatible sharing and bounded retries
for locked/incomplete markers; concurrent-writer, exclusive-lock retirement and invalid-marker regressions are
included. VoiceRunner now publishes recording terminal statuses only after shared WAV cleanup; deletion failure
sends WorkerFailure instead of retaining success/cancellation/an earlier engine-only failure. Success, cancel,
failure, timeout, empty/oversize results and post-cleanup cancellation are tested with fake PCM and held WAV locks.
File-transcription mode keeps its existing behavior. One initial backend failure-status timeout did not reproduce
on an unchanged rerun; its cause is unestablished and it did not recur in the independent sweep.
Independent fresh isolated no-deploy build and all 18 serial routes pass **3,868 assertions**, with no remaining
high-confidence scoped findings: backend426, wiring219, foundation203, input-capture213, input-commit198,
input-target55, input-recovery324, input-helper66, input-clipboard43, input-surface33, voice-runner193,
capture250, transcription96, settings432, gesture209, toolbar62, native-reader626 and reader-playback220.
Fresh VSIX0.5.11 has zero forbidden payloads/assembly references; source and packaged manifests have no UTF-8 BOM.
No new build warnings; the known toolbar VSTHRD010 is unchanged. Candidate0.5.11 is not installed here;
This task did not edit AudioPolicy.cs; separate working-tree edits there are left untouched. No install, Exp launch, live capture, insertion/send or clipboard
validation was performed. Acknowledged read-aloud stop, real-backend frontend activation and all delivery/
recovery adapters remain unwired; checklist 113 stays partial and the four live gates remain blocked.

Manual next step: none requires an Exp action now. Only offline probes are authorized; the user-reported installed 0.5.10
Hold-key setting and offline mic lifecycle remain unchanged. Do not enable hardware or expect dictation from
that build. Live microphone/engine acceptance needs a separately approved frontend slice and fresh approval.

### Phase 5 input foundation (approved parts 1-4; production backend remains gated)

Part 1 adds a speech-free `InputGestureCoordinator`, source-linked into VSIX and the external
regression executable but not consumed by production UI. It reuses the existing Ctrl detector
for Hold/Toggle readiness, cancellation and result generations; mouse intent adds actual release
inside/outside and a sticky review-only flag. Backend availability and acknowledged read-aloud stop
are prerequisites, not actions performed by this model. Refused/held/busy presses cannot start
mid-press. Esc, focus/capture loss and backend failure await retirement; late results are ignored.
The decision's auto-send intent is not permission to mutate or submit a draft.

`--input-foundation-probe` tests synthetic mouse/keyboard/gate/lifecycle cases without accessing
the microphone, clipboard, VS input or personal preferences. Run from an isolated absolute OutDir.

Part 2 adds `ExternalCaptureDriver` (`src\Shared`), an external-process-only adapter linked solely into the
regression executable; the VSIX never references Capture/NAudio or the driver (checked statically). It
connects coordinator decisions to the current-user recording-ownership primitive and `CaptureSession`:
acquire before start, Busy refusal without creating a source, release only after capture retirement,
abandoned-owner recovery reporting, Esc/focus-loss/capture-loss cancellation (WAV deleted), start/device-loss
and ownership faults, thread-affine calls and a disposal that stays usable and keeps ownership while a blocked
native stop is unresolved. A duration/byte ceiling is the five-minute rule: the coordinator's `CaptureLimitReached`
stops, finalizes and yields review-only intent (never auto-send), including when the user released first; late
releases and cancels are ignored or discard completed audio. `--input-capture-probe` runs 210 assertions with
synthetic sources only (no microphone; `VSCOPILOTCHATVOICE_CAPTURE_HW` is not used).

Part 3 adds `GuardedCommitPolicy` (`src\Shared`), a pure serialized commit/recovery policy over `ICommitTarget` and
`ICommitClipboard` adapter interfaces; it is linked only into the regression executable and has no production
implementation or consumer. It inserts only completed, non-blank text into the exact origin (session, client, epoch)
whose draft revision still equals the snapshot, and never overwrites a changed draft. Responding, changed-draft,
insert-uncertain, insert-failed or unverified results are retained for an explicit `RecoverToClipboard`/`ClearRecovery`
(Shutdown clears it); an unreachable, untrusted or recreated origin goes to the clipboard with confirmation, retaining the
text if the copy fails. Verification precedes any send; an existing draft, review-only intent or auto-send off is never
sent, state is re-inspected immediately before the single send, and an uncertain or rejected send is never retried.
Requests are deduplicated (a 64-entry window keeps decisions for duplicate replay; every decided or cancelled id is also remembered for the session so eviction cannot rerun it; request-id conflicts and a second commit while one is in flight are refused; cancel-before-commit tombstones; `Cancel` cannot undo an in-flight or decided commit); decisions
carry no transcript text; error notices last at least 10 s and cancel acknowledgements 3 s. While recovery is pending new
commits are refused (`RecoveryPending`), so a caller must keep the refused text or gate new captures; recovery is not scoped
by origin, so use one policy instance per chat session. An uncertain or unverified insert sets `TextMayBeInDraft` because
the retained text may already be in the draft; a shutdown that interrupts such an insert still reports it through `TextMayBeInDraft` (no text is retained). Native atomic draft
insertion is unsupported; the policy never redirects to another chat. `--input-commit-probe` runs 198 assertions with
fake adapters only (no clipboard, VS input, send or microphone). Part 4 verifies integration: dedicated routes, isolated no-deploy build and the full serial sweep (see Build and verify). No transcription/model/pill backend, live fallback insertion,
Send or production microphone activation is included; Mic/Speaker remain disabled.
The existing external insertion helper is non-atomic and is not invoked by this foundation.
FEATURE_CHECKLIST remains user-curated and unchanged. Independent part/final audits precede closure.
Part1 isolated no-deploy solution build passes (existing toolbar VSTHRD010 warning only);
foundation203, preserved actual-DLL gesture209 and toolbar62 pass serially. Part2 adds capture-adapter208
(stable over repeated runs) with capture218 unchanged. Part3 adds commit-policy198; all six routes pass serially.
Independent Part3 audit fixes F1-F6 and F8 (in-flight/re-entrancy guard, session-wide decided ids, per-request duplicate
recovery flag, control-character client ids, `TextMayBeInDraft`, shutdown clearing digests, new tests) are applied and re-verified.
The final Phase5 audit fixes (shutdown mid-insert keeps `TextMayBeInDraft`; VSIX and Reader isolation also forbid `GuardedCommitPolicy`/`ICommitTarget`; doc corrections) are applied and re-verified.
Independent Part1 audit fixes F1
(unpaired mouse release ignored) and F2 (`CaptureLost` clears the mouse hold) are applied and re-verified.

#### Phase 5 continuation: insertion/recovery contract foundation (pure; fakes only)

Phase 5 stays open: native atomic insertion is unsupported, and the production external helper, clipboard adapter,
recovery UI and capture/transcription gesture lifecycle are not wired. The offline contracts below are implemented
and audited; they are not production or live acceptance.
On 2026-11-22 the user authorized offline external capture/transcription lifecycle wiring (no live microphone)
and chose UI Automation text insertion with a revision guard as the fallback. Both implementation items are open,
not blocked on that decision and not complete. Capture and transcription remain external to devenv.exe; the VSIX
must not reference Capture or NAudio. The legacy non-atomic helper is not validated by this choice; real clipboard,
insertion/send and microphone validation still require separate explicit approval.

- **Target mapping.** `BridgeCommitMapper` (`src\Shared`, linked only into Reader.Tests) maps the passive bridge's `BridgeTarget` to
  `CommitOrigin`/`CommitTargetState` and finds exactly one snapshot entry for an origin. It fails closed: invalid, invalidated,
  read-only, transcript, replaced-epoch, missing or ambiguous chats are unreachable; unknown trust is untrusted; unknown
  responding state is responding (`TargetBusy`); unknown draft emptiness is treated as an existing draft, which only disables
  auto-send (the bridge has no draft-text source, so `DraftHasText` must come from a future verified reader). It reads no
  content. `--input-target-probe` runs 55 assertions with synthetic metadata only; the capture route's isolation scan also
  forbids the mapper in the VSIX and Reader (212 assertions with the Part 2 type below).
- **Recovery model.** `ChatCommitSession` (`src\Shared\ChatCommitSession.cs`, linked only into Reader.Tests) owns exactly one
  `GuardedCommitPolicy` for one originating chat (the policy's recovery is not origin-scoped, so there is one session per chat).
  It refuses requests for another origin without calling any adapter or recording the id, and turns each decision into a
  content-free `CommitNotice` plus a `RecoveryView` (Copy and dismiss are offered exactly while text is retained, with a
  duplicate-risk message when the text may already be in the draft). Copy keeps the retention unless the copy is confirmed;
  Dismiss and cancelling the owning request release it without copying; a new capture during recovery is refused
  (`RecoveryPending`) and the caller must keep it; a replay after Copy or Dismiss reports the request as already handled;
  shutdown messages distinguish uncertain-insert and inserted-before-shutdown. Every policy reason has a user message (a source
  scan fails the route if a new reason is added without one) and no message contains transcript text. The Copy action must live on
	the originating instance's UI. `--input-recovery-probe` runs 324 assertions with fake adapters only.
- **Part 6 hardening.** Policy/session state binds lazily to the first calling thread: construction may occur on another
  thread before dispatcher handoff; subsequent cross-thread operations throw before changing state or calling adapters.
  At 4,096 distinct decided/cancelled ids, new commits and cancellations report `SessionLimit` (at least 10 s), while known
  ids still replay/refuse and retained text remains available for Copy or dismissal. Shutdown cancellation reports `Shutdown`,
  not an already-handled acknowledgement. Recovery has no expiry: text is released only by confirmed Copy, explicit dismissal
  or shutdown. `ICommitTarget.AppendText` failure/busy/revision/unreachable statuses guarantee no insertion; uncertain effects
  must throw or return null and are never retried. This guard does not extend to `InputGestureCoordinator`, whose calls still
  require serialization. Approved audit fixes F1/F2/F4 and the documented lazy-binding choice pass the five Part 6 routes;
  the initial serial sweep stopped at actual-DLL `--gesture-probe` (handled native event not observed or changed), after options422,
  history651, capabilities152, settings271, native626, playback220, toolbar62 and bridge209 passed. The approved fresh no-deploy
  rebuild and single actual-DLL gesture rerun pass209; the remaining serial routes pass contracts136/model379/speech110,
  foundation203/capture-adapter212/commit198/target55/recovery290/capture250, Reader self1868 and integration320.
	No gesture behavior was changed and the earlier failure's cause is unestablished. The earlier independent final audit passed
  all18 probes/self1868/integration320 and checked test-only/VSIX isolation and dashboard parity. Its F1/F2 callback findings are
  now approved and fixed: shutdown after initial Inspect or unsuccessful unreachable copying refuses further work/retention;
  completing Copy clears recovery only if its request still owns it. Fake callbacks cover ready/unreachable inspection shutdown,
  false/throwing copy shutdown, and B's exact text plus busy/uncertain view surviving A's successful Copy.
  The affected probes pass commit198/target55/recovery324/foundation203 once, then the full serial sweep passes all18 probes,
	self1868/integration320 (gesture209/capture250 unchanged). Independent callback-fix review found no scoped defects:
  both fixes/consumer behavior and 34 new assertions checked; independent no-deploy build and all20 routes pass (6,877 assertions).
  Binary/VSIX isolation and dashboard parity checked; CallbackFixes/CallbackAudit outputs are removed. No production acceptance.
  Packaged/isolated Reader byte mismatch remains out-of-scope and uninvestigated; no production wiring or gesture change.
	Phase5-P1/P2/P6/FinalRetry/FinalAudit output removal is verified; no cleanup remains for these task outputs.
  No production adapter, recovery UI or lifecycle wiring is added.
- **Continuation Part 3 (offline, newly authorized).** This authorization supersedes the earlier Parts 3-5 deferral
  for pure/fake work only. `ExternalDraftContract` and `--input-helper-probe` are linked solely into Reader.Tests.
  Immutable instance/session/client/epoch, HWND and prompt binding fences a single revision-guarded append;
  acknowledgements must correlate, prove append-only exact readback and advance the revision. Uncertain effects throw
  into the existing recovery policy and are never retried. Native atomic insertion and the existing non-atomic UIA
  helper remain unsupported; no script, clipboard or real chat is invoked. Isolated no-deploy build passes helper66,
  commit198/target55/recovery324/foundation203/capture-adapter212 serially. The first helper run exposed a test exception-type
  expectation (InvalidDataException versus IOException), corrected without changing production behavior. Part 3 audit pending;
  offline Parts 4-5 are authorized next, not implemented. Production/lifecycle/live gates and commit approval remain separate.
- **Part 3 audit closure / active Part 4:** Independent isolated solution build and six serial probes pass 1,058 assertions;
  no scoped defects found. All six helper types are in Tests and absent from Reader/VSIX. Part 4 now adds the offline
  `GuardedClipboardAdapter` / `--input-clipboard-probe`: injected fake backend, owning STA, clipboard revision comparison,
  one write and exact verification before confirmed release. No real clipboard backend, production wiring or automatic retry.
  Clipboard43/helper66/commit198/target55/recovery324/foundation203/capture-adapter212 pass serially after an isolated
  no-deploy build. Part 4 independent audit pending. Failed/unverified Copy retains text; only explicit user retry follows.
- **Part 4 audit closure / Part 5 active:** Independent isolated build/seven serial probes pass 1,101 assertions, no scoped
  findings; all four clipboard types confined to Tests. Part 5 adds pure `OriginRecoveryPresenter` and a fake UI surface
  contract: named Copy/dismiss callbacks bound to originating instance/HWND/chat and displayed recovery id. Native insertion
  is explicitly unsupported. No actual UI host, interactive pill, production wiring or real clipboard is added.
  `--input-surface-probe` passes 33 assertions, including stale A actions preserving B, Copy A callbacks preserving B's
  exact text/actions, surface changes/failures, thread/reentrant/detach fences and content-free notices. The future UI host
  must honor accessible keyboard actions and notice minima; this is fake contract proof, not live UI acceptance.
  Isolated no-deploy build/eight serial input routes pass 1,134 assertions; Part 5 independent audit pending.
  **Part 5 audit outcome:** Independent build/eight serial probes pass 1,134 assertions; no presenter runtime defect.
  All three surface types are absent from Reader/VSIX, including packaged binaries. F1 is a test-only omission:
  the permanent binary exclusion assertion does not check RecoveryPresentation. Approval is required before adding
  that condition; Part 5 is marked blocked and the final serial sweep/audit waits. No staging, commit or push performed.
**Final offline Phase 5 closure (2026-11-22):** The approved F1 exclusion condition is applied and independently verified.
One isolated no-deploy solution build and 23-route serial sweep pass 7,019 assertions; no scoped findings.
Helper66/clipboard43/surface33; all 13 continuation types excluded from Reader/VSIX and packaged binaries.
Production helper/clipboard/UI/lifecycle and native/live acceptance remain gated; this is offline contract proof only.
- **Phase 5 slice C (2026-11-23; offline production wiring, default off):** The external InputController now freezes owner/HWND and the sole peer-verified metadata chat/epoch/native revision before recording, then passes the successful transcript locally to the existing guarded insertion adapter after WAV cleanup. Both `VSCOPILOTCHATVOICE_INPUT_INSERT=1` and `VSCOPILOTCHATVOICE_INPUT_CAPTURE=1` are required; unchanged `--offline` mode never creates this runtime. Actual capture still independently needs hardware approval/gating. The existing Debug/Exp metadata bridge (`VSCOPILOTCHATVOICE_METADATA_POC=1`) must already be available. Missing/ambiguous metadata recovers rather than inventing an insertion target. The bridge has no explicit HWND-to-chat mapping: sole supported target plus unique verified input is a conservative assumption, not live exact-origin proof.
  The controller explicitly compiles the existing adapter/provider/STA/real clipboard/key bindings; InsertSmoke source-links them unchanged, never Reader/VSIX. An injected guarded focuser may click only the frozen input after owner/lifetime/foreground/visibility/runtime-key and point-hit checks, then verifies focus; it never activates VS. Metadata and provider revision/origin/focus/read-back checks refuse changed/busy/gone/switched chats, unsupported clipboard formats and uncertain writes without retrying insertion. `AcceptBestEffortGuard` admits only the existing non-atomic empty-draft writer, never Send. Cancel remains effective through metadata/focus/provider preflight; atomic admission immediately precedes ValuePattern write or clipboard publication (first mutation). Accepted cancellation state wins even before token publication; after admission, late Cancel is honestly Ignored rather than claiming rollback.
  Refusals reuse ChatCommitSession/OriginRecoveryPresenter and guarded clipboard recovery through a standalone, non-activating external Copy/Dismiss window. Only explicit Copy publishes the transcript persistently; failed Copy retains it. Surface failure reports explicitly and preserves text for presentation-only retry; pending recovery rejects another recording. Cancel/owner exit clean capture, and controller exit releases in-memory recovery (no crash persistence). No transcript/audio/paths cross the status pipe. An uncertain paste can leave text in the draft or clipboard; no atomic no-overwrite or unconditional restoration guarantee is claimed. Live controller insertion, repeated smoke and recovery-window keyboard/origin acceptance remain pending; checklist117/119 stay partial.
  Verification: fresh isolated no-deploy solution Rebuild and standalone InsertSmoke restore/Rebuild pass, zero new warnings (known toolbar VSTHRD010:55 only). One final49-route serial sweep passes13,937 assertions; new `--input-insertion-coordinator-probe`301, `--input-insertion-adapter-probe`563, `--input-uia-provider-probe`2,002, `--input-uia-paste-probe`363, `--input-backend-probe`426; every prior route passes. Independent audit found two cancellation races, both fixed and rechecked. VSIX payload/reference/type exclusions and packaged DLL equality pass; version0.5.16 and protected Reader/pill/audio/VSIX packaging sources unchanged. No live UIA/mic/clipboard/chat, smoke, VS/Exp launch, install, Send, stage, commit or push. The following slice6 paragraphs are historical checkpoints; slice C supersedes their controller-excluded/unwired claims.
- **Offline UIA insertion adapter (slice 6 historical checkpoint, before slice C):** `UiaDraftHelper` (an `IExternalDraftHelper`) and `UiaCommitTarget` (an `ICommitTarget`)
  live in `src\VsCopilotChatVoice.InputController\Insertion\UiaDraftAdapter.cs`, which the controller project excludes with `Compile Remove`;
  only Reader.Tests links it, so no shipped binary or code path references it and it is disabled by default (`UiaInsertionOptions.Default`).
  All UI Automation, clipboard and key effects sit behind `IUiaComposerObserver`, `IUiaDraftWriter` (one per mechanism) and `IUiaSendInvoker`;
  only fakes exist, so no real UIA provider, clipboard, key, send or window is touched. It ranks ValuePattern, then TextPattern/clipboard,
  then synthetic keys, picking the best writer that declares the mutation-boundary guard and whose pattern the observation supports; after
  any possible write it never retries or downgrades. It checks exact origin (window/instance/process), prompt, revision, focus/foreground,
  trust, responding state and completeness before and after, and verifies a full ordinal read-back (baseline plus payload, advancing revision);
  it refuses non-empty drafts by default (`DraftNotEmpty`; `AllowNonEmptyDraft` opts into append and never auto-sends), unreadable, truncated,
  ambiguous or oversized drafts and cancelled requests, with explicit content-free refusal reasons (`UiaRefusal`). Send is off by default and needs
  `Enabled`, `SendAuthorized` and a guard-declaring sender, then one fresh exact check. It never claims an atomic no-overwrite: UIA preflight and
  read-back cannot prove one, and a writer that falsely declares the guard can hide an overwrite behind an exact read-back. `--input-insertion-adapter-probe`
  passes 568 assertions (success per rank, every refusal, mid-flight draft change, focus loss, origin mismatch, read-back mismatch, send gating,
  cancellation, and source/binary isolation); the VSIX-dependent isolation checks need the VSIX DLL beside Reader.Tests. Offline contract proof only.
- **Clipboard-paste mechanism (slice 6c; offline probes plus one passing live smoke on Exp, not wired):** the first live smoke on an Exp chat input refused with PromptReadOnly (the real input exposes TextPattern only, no ValuePattern), so UiaChatProvider gained a best-effort, non-atomic ClipboardPaste writer, present only when UiaPasteServices is supplied and admitted only through AcceptBestEffortGuard. It needs an empty draft read through TextPattern, an enabled, focused, foreground input, no busy chat and no selection; it saves a plain-text clipboard (HTML/RTF refuses with ClipboardUnsupportedFormats), sends Ctrl+V through a key sender limited to Ctrl+V, Ctrl+A and Delete, verifies by TextPattern read-back, restores the clipboard only after a verified paste (unless persistent recovery is requested) and never presses Send. The smoke clears only the marker it inserted. The real clipboard and SendInput code is in UiaRealInput.cs, compiled only into InsertSmoke. --input-uia-paste-probe passes 361 assertions (fakes only); the live smoke on an Exp chat input (2026-11-23, supervisor-run, with the chat input clicked first and a plain-text clipboard) returned status ok: verdict BestEffortClipboardPaste, exact read-back, marker cleared, clipboard restored, Send never invoked. Put plain text on the clipboard and focus the input before running the smoke; the provider never focuses.
- **Offline real UIA provider + opt-in smoke (slice 6b, not wired; live smoke pending):** UiaChatProvider (with UiaStaWorker, UiaPlatform, UiaSmokeRunner,
  all in src\VsCopilotChatVoice.InputController\Insertion\) is the real provider behind the adapter's interfaces. It attaches to a chat window by explicit hwnd and
  verifies the owner pid (and process start time), finds the input (Edit named Ask Copilot when empty, class WpfTextView, exactly one visible, host automation id checked) and
  describes the Send/Stop/Cancel buttons without ever invoking them, reads the draft through ValuePattern then TextPattern with bounded timeouts on one STA
  worker (a timeout poisons the worker; later calls refuse), and writes only through ValuePattern.SetValue. Its writer is **best-effort, not an atomic guard**:
  it declares EnforcesMutationBoundaryGuard=false, so the adapter refuses it (MutationGuardUnavailable) unless UiaInsertionOptions.AcceptBestEffortGuard is set; the
  poll-based revision and same-job preflight cannot see an edit made and reverted, and the report states BestEffortGuard=true, ClaimsAtomicNoOverwrite=false.
  Clipboard and synthetic-key writers return an explicit NotSupported refusal; the real binding (UiaRealPlatform.cs, System.Windows.Automation) has no
  Invoke, focus, click, clipboard or key code. src\VsCopilotChatVoice.InsertSmoke (net48 console, NOT in VsCopilotChatVoice.slnx, no project references, never
  referenced by the VSIX) is inert unless VSCOPILOTCHATVOICE_INSERT_SMOKE=1 and explicit --hwnd (hex ok) and --owner-pid are given (optional --wait-seconds,
  --timeout-ms); it checks the draft is empty, inserts oice insertion smoke test, reads it back, restores the empty draft (read-back verified, never over a
  user edit), never presses Send, and prints one content-free JSON line with the capability verdict (exit 0 ok, 1 refused/failed, 2 inert/usage). Build with
  MSBuild src\VsCopilotChatVoice.InsertSmoke\VsCopilotChatVoice.InsertSmoke.csproj /restore /p:Configuration=Debug. --input-uia-provider-probe passes 1,890
  assertions against fake desktop/tree/elements only (provider logic, refusals, timeouts, wrong pid, non-empty/disabled/stale input, smoke parsing and runner,
  isolation scans). The real binding has never run against a live window: the supervisor's Exp-instance smoke is pending, and the Send/Stop button names and
  whether the input keeps its Ask Copilot name once non-empty are unverified.
 offline Phase 5 work is committed locally in `cded787`; no push or live actions.
  The two review/commit checklist rows are complete. The later offline lifecycle/fallback authorization above does not
  complete production wiring or grant another commit or any live validation.
- **Phase 5 dashboard.** `docs\FEATURE_CHECKLIST.md` separates passing synthetic foundations from unchecked production,
	live acceptance and any future review/commit gates. `[~]` means active work; `[!]` marks user/external-input blockers
  with a `Blocked:` reason. Authorized but not started items stay `[ ]`; completed evidence uses `[x]`.
  Regenerate its derived `docs\feature-dashboard.html` and
  `docs\FEATURE_DASHBOARD.md` with `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\agent\New-FeatureDashboard.ps1`;
  the generator updates the Progress line. Passing fake-adapter checks do not complete production Phase 5.

### PoC 1 bridge research and fallback proof (historical native increments)

The 0.2.12 PoC build adds an opt-in binding/state probe and separately gated insertion-capability refusal, not production
dictation/reply delivery. It is enabled only in Debug, with `/RootSuffix Exp` and the
launch-process environment variable `VSCOPILOTCHATVOICE_BRIDGE_POC=1`. All toolbar controls
remain disabled. By default the current-user-only pipe accepts only `inspect`; the read helper verifies
the server PID and bounds response size/time. See `docs/SCRIPTS.md`. Do not enable this in
normal VS or treat accessibility runtime IDs/chat titles as stable conversation identities.
Atomic native editing is unproved: the unsafe insertion prototype was withdrawn after review.
Native insertion, send and automatic reply capture remain unimplemented.
The solution and targeted 56-probe/IPC and 62-toolbar checks pass. The corrected 0.2.5 Exp-only
installer and configuration refresh both exited 0. The installed manifest and DLL hash match
the independently reviewed package. Foreground access recovered after the desktop obstruction
was removed, and a new disposable Exp chat was created without submitting anything.
Independent review found two diagnostic defects: rejected requests could terminate the listener,
and idle pipe reads ignored token cancellation on .NET Framework. The user approved both fixes:
reject per connection and dispose the active pipe when its deadline expires. Check cancellation
after reads/capture so timeout-induced EOF is not misreported as malformed input. The 0.2.5
fixes pass 56 probe/IPC assertions, including next-client recovery. Independent re-review
confirmed both resolved with no new high-confidence findings. Live Exp also recovered after a
malformed request and terminated an idle client after 15,006 ms; the next inspection succeeded
while that client remained open.

The disposable chat exposes `HarnessSessionViewModel` with `Session`, `Composer`, `ChatLog`
and `IsResponding` property metadata. The user explicitly approved workspace trust; native
**Trust once** removed the rendered warning without selecting permanent folder trust. No
prompt was entered/sent and no replies were captured.

The 0.2.6 probe follows only those three observed bindings by one level. It inventories
public properties, including inherited interface properties, and reads only the existing
primitive identity whitelist through public getters. It does not read draft/reply content
or recurse further. The expanded 78 probe/IPC assertions and unchanged 62 toolbar assertions
pass. The 0.2.6 Exp installer/refresh both exited 0, and the installed version/hash match.
Independent review found one medium-severity defect: name-only lookup of a hidden inherited
binding property can throw `AmbiguousMatchException` and terminate the listener. The reviewer
reproduced it against the current DLL; no other high-confidence findings were reported.
The user approved appropriate fixes autonomously. A new regression reproduced that exception
against 0.2.6. Version 0.2.7 resolves the nearest public declaration without falling back past a
private getter, and reports remaining ambiguity per connection. Independent re-review confirms
the finding resolved, reruns all 78/62 checks successfully, and reports no new in-scope findings.
The 0.2.7 Exp installer/refresh both exited 0; its installed DLL matches the reviewed package.
Live inspection reaches the disposable chat's real session/composer/log bindings. The session
uses `CopilotSessionId`, not a primitive ID: inspected SDK metadata exposes a public Guid plus
`ClientId.Id`. The 0.2.8 probe reads only these verified identity fields and inventories the
observed Composer.PromptInput/ActionButton paths, without stringifying arbitrary objects or
reading a draft/reply. Expanded 84 probe/IPC and unchanged 62 toolbar checks pass; exact package
version/hash are verified. Independent review reran both routes and reported no high-confidence
findings. The 0.2.8 Exp installer/refresh exited 0, and live SDK identity extraction succeeded.
A harmless generated prompt was entered through UIA, read back exactly, submitted once, and
returned exactly `POC_BRIDGE_OK`; the draft cleared. Native Guid/client identity survived trust,
title changes, submission, switching and history reopen, while another chat had a distinct Guid.
SDK metadata also confirms Prompt has a public setter and PropertyChanged notifications.
These are controlled capability proofs, not a voice-delivery bridge: the pipe remains read-only.
Atomic draft-revision/busy/target guards and native completed-reply delivery are still pending;
PoC 1 is incomplete. Stable checkpoint `50938af`
saves the reviewed 0.2.7 diagnostic and plan locally; nothing was pushed.

Checkpoint `1755792` saves the reviewed 0.2.8 typed-identity and live smoke evidence.
The next 0.2.9 increment passively observes exactly one verified native chat root: a fresh
observation epoch, monotonic Prompt-change notifications (without reading draft text), and
trust/responding streams. Unknown states stay null; replacement, hiding, unloading and ended
feeds invalidate the epoch. Read-only/transcript flags are reported separately. Disposal
removes subscriptions and ignores late callbacks. These are observations, not authorization
to insert/send; atomic command guards and reply delivery remain pending. Build and 138 bridge
probe/IPC plus 62 toolbar assertions pass. Review reproduced a 0.2.9 lifetime defect: closed
targets retained subscriptions until another inspection/disposal. The 0.2.10 fix automatically
tears down terminal observations, defers constructor-time cleanup until handles are assigned,
preserves the terminal reason and releases native/model references. A new close-without-inspection
regression failed on the unfixed DLL and now passes alongside synchronous/background terminal
callback checks. Independent 0.2.10 re-review passed 138/62 checks with no new in-scope findings;
an isolated background bridge-disposal test also verified subscription/reference release and
pipe-worker completion. Exp-only installation and configuration refresh exited 0, and the
installed manifest/package/DLL match version 0.2.10 (SHA256
`7246031262823FC2F9FE93BFDB5BAA07DED5CBA578EFDE26EFC1A32CD6AB0BDA`).
Live native observation verified Trust once false-to-true, content-free draft revisions across
A-B-A edits and clearing (11, 23, 35, 36), and responding true-to-false after one generated
submission. The exact reply `POC_BRIDGE_STATE_OK` appeared and the draft cleared with unchanged
native identity/epoch. History navigation returned NoNativeTarget; reopening only the generated
chat preserved its native identity/reply and created a fresh epoch with revision zero.
UIA entry required settled TextPattern read-back; no uncertain submission was retried. These
are controlled native-state/UIA proofs, not native guarded send or automatic reply delivery.
Installed SDK metadata confirms the root and prompt notify changes, but the composer does not.
`HasInputReplacementNotifications` reports that missing capability explicitly; complete native
input-replacement coverage is not established, so this is not a command guard.

Read-only installed SDK research now resolves the actual metadata dependencies. The public
composer input getter has no setter and directly reads a constructor-only field in SDK
18.13.0.0; this is version-specific lifetime evidence, not a shipped runtime guard. Backend
`SendAsync(ChatSendRequest, CancellationToken)` returns `Task<CopilotMessageResponse>` with
Content/Status/Error, while native log entries expose InteractionId, IsComplete and IsFromUser.
No such method/getter was invoked on a live session. Command acceptance, reply correlation,
native content extraction and the guarded protocol still need implementation/live validation.
The reusable `scripts\agent\Read-PublicAssemblyContract.ps1` reads exact public type metadata
in Windows PowerShell with explicit dependency folders and bounded member counts; its optional
constructor-only-property check reads metadata, never private field values. See `docs/SCRIPTS.md`.

### Guarded UIA insertion helper (experimental, not in the extension)

Because native atomic editing is unproven, `scripts\agent\Insert-ChatDraftUia.ps1` is the approved
fallback experiment (see `docs/SCRIPTS.md`). It wraps the AgentDebugToolkit paste-with-read-back
primitive and refuses unless the target is an Exp `devenv.exe`, the chat input is showing, no
trust/folder banner is shown and the Send button is disabled (empty, idle draft). It never clears
or sends, and re-checks the Send button right before typing. It is not atomic: on a verify mismatch
it reports `DraftChanged`, does not clear, and our text may remain inside the person's draft. If the
input exposes a writable ValuePattern the primitive replaces the whole draft (the method is reported),
so text typed after the final check would be lost. Verified so far: parse, stale-handle, control-character and main-instance refusals.
Live Exp results (signed-in chat, 2026-11-21): an Exp instance that reported "an operation is blocking
user input" dropped Ctrl chords and End and moved focus to Git Changes, so paste read-back failed; the
Send button was also an unreliable emptiness signal there. After restarting Exp the helper proved, with
TextPattern read-back and nothing sent: paste into an empty draft; `-Append -PlaceCaret` onto a one-line,
a two-line and a 14-line draft whose end was scrolled out of view (previous text preserved, marker at the
end). TextPattern text is the read-back signal. `-Append` without `-PlaceCaret` is passive (it does not switch window/tab or move focus itself; typed mode
sends only the text, `-Paste` sends Ctrl+V, and both let the toolkit re-activate Exp, so text could land in
Exp's current control if the person moves focus during the call); you must have Exp foreground, the input focused and the
caret at the end, else it refuses. `-PlaceCaret` sends one Ctrl+End after bringing Exp forward and refuses
if the input leaves the UI tree, the text changes or the caret is not at the end. `-Append -Paste` delivers
up to 20000 characters (one line, no control characters or double quote, not starting with a hyphen or ending with a backslash) with the
toolkit's `paste-text` verb (clipboard snapshot restored) at the caret, with the same guards and exact
read-back; an 11,091-character paste onto a 14-line draft was proved live and nothing was sent. When the
draft is not empty, `-Append -Paste` starts the pasted text with a line break so the new prompt begins on its
own line (`-NoLeadingNewline` opts out; typed `-Append` never adds one, since a typed Enter would send).
Additional live scenarios on Exp (unattended, nothing sent), all exact read-back or the intended refusal:
accents, CJK, emoji, shell/SendKeys special characters and padded spaces via paste; a 20,000-character
paste (20,001 refused); clipboard text, image and file-list contents restored after a paste (a text
clipboard regains synthesized `System.String`/`Text` formats); a clipboard locked by another process gives
`Failed` with the draft verified unchanged; a caret placed mid-draft or a selection gives `CaretNotAtEnd` (typed and paste); `-PlaceCaret` collapses a
selection with Ctrl+End and appends without replacing text; one Ctrl+Z removes a whole 2,200-character paste;
Exp behind another window gives `ExpNotForeground`; focus in the Exp code editor gives `ChatInputNotFocused`
(editor untouched), and `-PlaceCaret` from that state refocuses the chat input and appends; with the Chat tab
hidden behind another tab of its group (composer out of the UI tree) every mode refuses with
`ChatInputNotVisible` and no tab is switched; with the Chat tab closed, View > GitHub Copilot Chat (UIA
Invoke) brought the composer back with the old draft intact (default mode `DraftNotEmpty`, append works);
while a long reply was streaming (Send button replaced by Stop) the default, typed `-Append` and
`-Append -Paste` modes all gave `Refused` / `SendButtonNotFound` with nothing typed, and insertion worked
again once the reply finished. Not yet tested (need the person to set up the state): two chat inputs,
`#file`/`/command`/attachment chips, an open autocomplete popup, typing during the call and the
blocked-input Exp state. Still not atomic: text typed by the person during the few seconds of the call can
interleave (reported, never cleared).
The orchestrator's own Send script clears the input, so it is unsuitable here.

### Read-only completed-reply observation helper (experimental, not in the extension)

`scripts\agent\Read-ChatRepliesUia.ps1 -Hwnd <Exp hwnd> [-IncludeText]` makes one toolkit `inspect` call
and reads the chat transcript. It sends no key, click or paste and changes no focus, window, tab or draft.
It refuses a non-Exp `devenv.exe` (unless `-AllowMainInstance`), a missing transcript, more than one
transcript (`AmbiguousChat`) and a truncated tree. Observed on Exp (2026-11-21): the transcript is a
`ChatSessionList` (AutomationId `session`) of `ChatMessageItem` ListItems in chronological layout order.
The tree keeps only a window of recent items (a very long reply can sit far above the viewport, with
negative Y), so `MessageCount` and the earliest turns can change between calls. Items are classified by
structural markers, never by length or position alone: a footer contains `PART_LikeButton` (name "The
response cost N credits.", sometimes prefixed "The response used the <model> model."; a cost-only footer
seen on Exp can lack the Like button, so an item with no body or tool marker whose name matches that wording
is also a footer), a message body
contains `PART_FlowScrollViewer` (its full text is the item's UIA Name), a tool call or task group contains
`toolCallExpander` or `HeaderSite` (for example "Run command: ...", "Worked on 7 tasks", "Read 2 items"),
and a short item (at most 2 children, name up to 60 characters) is a header: `GitHub Copilot` starts an
assistant turn and any other header (author name, `Restore Checkpoint`) starts a user turn. Inside an open
assistant turn only `GitHub Copilot` or `Restore Checkpoint` counts as a header, so file chips such as
`README.md` stay `Unknown`. An assistant turn can hold several bodies and tool items before its footer;
`LastReply` is the last assistant turn (bodies joined with a line feed) with `FirstIndex`, `BodyCount`,
`ToolItems`, `Length`, `Sha256` and `LaterTurns` (turns after it, so a newer user prompt makes it non-zero). It
is `Complete` only when the footer is present, no later turn exists and the chat is idle. A turn with no body
yet (tool items only, or just started) is still selected, with `BodyCount: 0`.
Busy signals: idle means a visible SendButton and an offscreen CancelButton; while a reply streams (and
while an approval such as Run command / Allow / Deny is pending) Send is offscreen and Cancel is visible and
enabled; the helper reports `ChatBusy`, `SendButton` and `CancelButton`. The UI exposes no per-message
AutomationId, so reply identity is the first body's position plus length and SHA-256. Default output is
lengths and hashes only; `-IncludeText` adds the last reply text. Live checks on Exp: a finished 45,096-character
reply; a 22,252-character reply that followed a run-command approval (Allow clicked); and a later
three-body, two-tool-item turn reporting `Complete: true`. The main host is refused. Not yet observed: a
second chat, a cancelled reply, a Deny outcome, and very long transcripts (parked by user decision).

`scripts\agent\Wait-ChatReplyUia.ps1 -Hwnd <Exp hwnd> [-AfterSha256 <hash>] [-TimeoutSeconds 120] [-SettlePolls 2] [-IncludeText]`
polls the observer (read-only, one inspect per poll) until the last reply is `Complete`, differs from
`-AfterSha256` (the duplicate-delivery guard: pass the hash seen before sending) and the same hash was seen
on `-SettlePolls` consecutive polls (default 2, range 2-10). Statuses: `Completed`, `TimedOut`, and an immediate `Refused`/`Failed` from the
observer. A new reply with text identical to `-AfterSha256` is accepted only after the wait saw the chat busy
or a newer turn. `-PollSeconds` must be at most half of `-TimeoutSeconds`; a wait can overrun its timeout by
one observer call, and a hung inspect call is not interrupted. Verified on Exp against an idle finished chat
only: delivery after two polls, the duplicate guard timing out, a different hash delivering, bad input and a
stale handle refused, no text unless requested. It was also run across a live reply sent to Exp with the
current last-reply hash as `-AfterSha256`: it returned `Completed` after 24 seconds and 2 polls with a new
hash. A second live run with a 4321-character text-only reply also returned `Completed` after 3 polls with a
new hash; the send call outlasted most of the streaming, so mid-stream polling was not seen, and the visible
transcript window shrank from 6 to 3 messages with turn ordinals restarting (virtualization). Two further
live runs started the wait before sending (4321-char and 9573-char replies) and both delivered the correct
final reply (`Completed`, 3 polls). A side sampler during a third long reply (8869 chars) caught one transient
observation, about 16 seconds after the send, of a 76-character body with an 87-character footer, an idle
chat and `Complete` true, followed by the real reply on the next sample; the settle rule kept it from being
delivered, but a stream stalled across two polls could still slip through, so `-SettlePolls` can be raised
(checked with a mock observer only). An approval pause mid-wait is not yet observed. How these findings could
feed Phase 6 reply identity is a design note in
[the implementation plan](docs/IMPLEMENTATION_PLAN.md); it is not implemented in the extension.

### Atomic-insertion capability probe (0.2.12)

Set the additional **launch-process-only** gate `VSCOPILOTCHATVOICE_DRAFT_POC=1` in Debug Exp
to enable the framed `insert` request; without it the pipe remains inspect-only. No send request
exists. The helper in `docs/SCRIPTS.md` supplies explicit SessionId/ClientId, observation
generation/revision and a retained unique request ID, but every valid insertion request is
rejected with `NativeAtomicInsertionUnsupported` and `MutationAttempted=false`.
Review reproduced draft/trust/busy changes after the last copied snapshot; immutable input-slot
metadata and observer locks cannot fence native producers. The draft getter/setter transaction
was removed, rather than adding another racy check. No draft is read or changed by this request.
The response never echoes a draft/transcript. No request is retried automatically.
Retain the complete original request for reconciliation: replaying its exact ID and parameters
returns the saved refusal; changed parameters with that ID are rejected.
The non-evicting in-process ledger holds at most 128 requests; capacity exhaustion is explicit.
Payloads are bounded to 32 KiB and transcripts to 4,096 characters. Client writes and reads share
a 15-second deadline that disposes the pipe on expiry; retain the complete request if outcome is unknown.
Build and 209 actual-DLL bridge/IPC plus 62 toolbar assertions pass. The real non-reading-pipe
regression verifies backpressure and disposal within 369 ms for a 350 ms test deadline.
Independent re-review closed both findings with no new in-scope issues. Safe Exp tests verified
default-gate refusal/recovery, optional-gate refusal, explicit reconciliation and request-ID conflict
with no mutation or transcript echo. The target remained unavailable; these are capability-refusal
tests, not positive native insertion tests. A live PowerShell task-result leak was fixed and its
real-pipe output-shape regression independently passed. Task Exp is closed and host focus restored.
Current testing is complete; stop here as requested. PoC 1 is incomplete and atomic native editing
remains blocked. No microphone, send, reply delivery or later production phase is enabled.

Incremental packaging retained manifest version 0.2.4 after the source was bumped to 0.2.5.
An explicit no-deploy VSIX Rebuild corrected it. The actual ZIP now reports 0.2.5 and contains
the identical independently reviewed DLL (SHA256 `0810376689126D67D228C496ADFE80F1D76BB47701EF8E1E68DAF66599EB4516`).
The rebuild emitted two existing UI-thread analyzer warnings on toolbar refresh/package disposal;
no unrelated warning suppression or fixes were applied. Always verify the packaged manifest,
not just its source, before deploying an update.

Discovery checks visible WPF windows every two seconds with a 12,000-node budget. Placement
requires one visible Copilot tool picker and a horizontal StackPanel reached only through
single-child wrappers. Unsupported, ambiguous or over-budget layouts are explicitly logged
and left without an inserted toolbar. Recreated/hidden chats, reordered controls and disposal
are handled without deleting unrelated controls. Existing attachments revalidate the host,
single-child wrapper branch and competing toolbar IDs on every refresh; supported placement
recovers when an unsupported layout or competing toolbar is removed. Copilot's internal layout is not a public API;
future VS changes may make placement unavailable rather than justify unsafe layout edits.

Phase 4a selectively adapts VoiceType capture/WAV/level source for external-only probes; the
VoiceType app, Whisper binaries/models, personal settings and session replies are not included.
Production microphone/transcription integration remains planned. Read-aloud uses the bundled
reader and does not require a transcription model.

## Phase 7 bounded native-reader accessibility fixes (2026-11-23; offline)

`NativeReaderView` now gives status, preference/frame notices and focus outlines the same
foreground as the forced Light/Dark reader palette, instead of the conflicting VS foreground.
VS/system theme resources still update dynamically and Windows High Contrast still overrides
forced themes. The unchanged right-docked header renders Settings, Follow, Close left-to-right;
explicit tab indices now match that measured visual order and keep version choices afterward.
Section counts remain visible and expose a separate text-bound `NativeReaderSectionProgress`
automation peer with live setting Off. Status and notices retain their text-bound polite peers;
existing Starting/Speaking handoff announcements are preserved, while word-only progress and
counter-only paused navigation do not change live status. Remembered Concise/Detailed selection,
silent paused version switching and reader keyboard navigation remain covered.

Settings status now has a stable automation ID and text-bound polite live peer, so save and
failure messages are exposed as accessible status text. Actual Narrator announcements still
require manual verification; the existing settings route tests successful and failed saves.
The Settings/native accessibility/native reader subset passes **3 routes / 1,146 assertions**
in the isolated worktree, including **437** scoped-settings checks.

The unique `NativeReaderAccessibilityRegressionTests.cs` route passes **83 assertions** against
the actual DLL; the existing native-reader route passes **626** (**709 total**). Tests use owned
worktree preference paths, measured hidden WPF layout, resolved foreground/focus properties and
automation peers; they do not show a window, drive VS/clipboard/microphone or prove live Tab or
screen-reader announcement behavior. The existing route's speech worker uses null output.
VS MSBuild no-deploy solution build passes; its existing `ChatToolbarIntegration.cs:55`
VSTHRD010 warning is unchanged. Live VS/Exp, screen-reader, DPI/theme acceptance and the full
regression sweep remain separate; no installation, activation, staging, commit or push occurred.

### Manual Exp deployment helper

`scripts\agent\Install-ExpVsix.ps1` saves the official uninstall/install/refresh workflow.
It requires explicit IDE directory, installation ID, VSIX, isolated build output, version and
extension identity. It first runs the existing strict package guard, refuses running Exp,
and waits/checks each official process. `-Replace` uninstalls only that verified identity;
`-WhatIf` validates/previews without starting a process. Every mutation fixes RootSuffix to
**Exp**. It never closes VS, resets a hive, changes other extensions, installs into main,
builds or pushes. See `docs\SCRIPTS.md` for the parameterized invocation.

The helper parses and its real-package `-WhatIf` returns `PackageVerified=True` and
`InstallationAttempted=False`. `tests\Test-ExpVsixDeployment.ps1` passes **23 assertions**
using the real package guard and fake processes: fixed Exp/identity/quoted-path arguments,
ordered wait/disposal, nonzero-exit short-circuiting, no-install preview and live/unreadable-instance
refusals. Run it with explicit `-BinaryDirectory`, `-ExpectedVersion` and `-ExpectedIdentity`.
Actual deployment/runtime acceptance through this helper is
not yet verified. Keep automatic deployment disabled; build and obtain explicit Exp deployment
approval before using it. Main-instance installation remains a separate user action.

## Build and verify

Requires Windows x64, Visual Studio 2022/2026 with .NET desktop development and
Visual Studio extension development tooling, and the .NET Framework 4.8 targeting pack.
Use Visual Studio's MSBuild (Developer PowerShell), not `dotnet build`, for VSIX packaging:

For approved Exp deployments in this repository, first complete a fresh combined-worktree build and strict package-integrity guard. Then run
official Exp deployment/relaunch alongside isolated regression tests rather than waiting for the full selected test set. Serialize tests that
conflict with running Exp, protect unsaved documents/recovery state, and report failures promptly. Parallel deployment is not acceptance: do not
claim the candidate verified until the tests pass. Main-instance installation still requires separate explicit approval.

```powershell
Remove-Item Env:DOTNET_ROOT -ErrorAction SilentlyContinue
$build = Join-Path (Get-Location).Path 'bin'
& 'C:\Program Files\Microsoft Visual Studio\18\Insiders\MSBuild\Current\Bin\MSBuild.exe' .\VsCopilotChatVoice.slnx /m /v:m /nologo /p:Configuration=Debug /p:DeployExtension=false /p:VsixDeployOnDebug=false "/p:OutDir=$build\"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --speech-options-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --reply-history-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --speech-capabilities-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --settings-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --native-reader-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --native-reader-accessibility-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --reader-playback-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --speech-worker-probe
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --toolbar "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --bridge-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --gesture-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --contracts-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.Tests.exe" --reader-model-probe "$build\VsCopilotChatVoice.VisualStudio.dll"
& "$build\VsCopilotChatVoice.Reader.exe" --self-test
& "$build\VsCopilotChatVoice.Reader.Tests.exe"
```

Run these fourteen routes serially after the final edit: options 422, history 651, capabilities 152, settings 271,
native 560, playback 220, speech 110,
toolbar 62, bridge 209, gesture 209, contracts 136, model 379, Reader self 1,868 and
integration 320/seven progress mappings. These counts describe automated checks, not native acceptance.
The 0.5.7 settings271 route and the toolbar/native routes pass with the actual rebuilt DLL. Official Exp
installation, audible/audio restoration, live theme/DPI/High Contrast/accessibility and final local commit
remain Phase 3 gates; real-chat reopen and Concise/Detailed acceptance remain Phase 6 work.

Phase 5 foundation routes (run serially from the same isolated OutDir; none opens a microphone, clipboard, VS input or Send):
Slice 7 adds `--input-pill-isolation-probe` (223, no arguments; fake processes only) and raises `--pill-window-probe` to 111 and `--pill-host-protocol-probe` to 265.
`--input-foundation-probe` 203, `--input-capture-probe` 212, `--input-commit-probe` 198, `--input-target-probe` 55, `--input-recovery-probe` 324 and `--capture-probe` 250 (parallel Phase 4b level checks), alongside the
actual-DLL `--gesture-probe` 209 and `--toolbar` 62. Build directly into the absolute repository-root `bin` and keep deployment off, e.g.
`/p:DeployExtension=false '/p:OutDir=C:\path\to\repository\bin\'`; run tests from that directory's `VsCopilotChatVoice.Reader.Tests.exe` and
pass `<OutDir>\VsCopilotChatVoice.VisualStudio.dll` to the DLL routes. The Part 4 isolated no-deploy build plus the sixteen
probe routes, Reader self-test and integration route all passed serially (the native route reported 626 assertions, which is
newer than the 560 quoted above).

Final 0.4.6 no-deploy solution build/package and complete ten-route serial run passed; packaged version
and tested-DLL SHA256 match. The first sequence had one five-second actual-worker startup timeout in
playback RealAdapter. Inspection found no leftover worker; isolated playback and the entire serial rerun
passed unchanged. No timeout, owner or unrelated preference/layout fix was made.

Final 0.4.7 prescribed no-deploy solution build/package and all ten then-current routes passed serially,
including native412 and the nine preserved routes. The source rebuild emitted only the existing toolbar VSTHRD010 warning.
An initial existing fallback-save assertion failed; its diagnostic message was expanded and the unchanged
production rerun passed. No preference/layout fix or unconfirmed failure-cause claim is made. The exact
original 0.4.6 Follow-selection and intermediate shutdown-order regressions failed before their fixes;
the final native412 includes both permanent cases. These are synthetic checks, not a 0.4.7 installation.

`--gesture-probe [built-VSIX-DLL]` checks the pure detector with a fake capture owner,
startup/release races, cancellation and real two-process local mutex contention/abandonment.
Supplying the DLL also checks the actual observer's gates, chat-root selection, handled-events-too
input, unchanged Handled flags, focus refusal and teardown. No audio or models are used.
It passes 196 assertions without the DLL and 209 with it; the observer fixture uses an isolated
mutex name. Run the DLL route for the full proof. The internal `--gesture-owner-child` route
is only the harness's child-process handshake, not a recording tool.
Missing-key-down regressions cover both release orders, startup and established toggle,
Ctrl-up held-input revalidation, and Escape-up cancellation across all lifecycle stages.

The harness suppresses speech output, uses temporary preferences, and briefly opens
offscreen test windows. The separate `--toolbar <built-VSIX-DLL>` mode checks placement,
control states/accessibility, theme callbacks, compact sizing, flat icons/shared border,
duplicate suppression, reordering, chat recreation,
ambiguity, hidden windows and disposal. It does not launch speech or access user preferences.
Current documented counts: 62 toolbar assertions, 1,868 reader self-test assertions and 320 reader
integration assertions with seven live progress mappings. A successful build produces
`bin\VsCopilotChatVoice.VisualStudio.vsix`.
Automatic deployment is disabled. Runtime extension testing must use an experimental
VS instance (`/RootSuffix Exp`) first, not the main development instance.
`scripts\agent\Test-VsixInstallation.ps1` independently verifies package/install identity,
version and binary matches without installation or UI access; see `docs\SCRIPTS.md`.

Clear inherited `DOTNET_ROOT` before invoking the installed VS MSBuild, as in the task's
Developer PowerShell environment. The existing preference-save flake remains unresolved;
one additional unchanged layout-sensitive integration failure was seen during PoC 3, followed
by passing reruns. Neither is fixed by this proof.

The isolated `--bridge-probe` route passes 209 assertions for opt-in gating, binding metadata,
no unrelated content getter reads, hidden windows and the actual listener with a test capture
callback. IPC checks cover malformed/early-disconnected/unterminated requests, idle/partial
request deadlines, oversized responses, next-client recovery and clean shutdown. They do not
read a draft; passive-observation checks cover ABA/wildcard/background notifications, unknown
and changed readiness, transient input replacement, ended feeds, partial construction,
background-owner cleanup, revision exhaustion and late callbacks. VS uses joinable-thread
switching for UI cleanup; the standalone observer harness supplies its WPF dispatcher.
They do not
prove live Copilot identity, insertion/send or automatic capture. The production deadline remains
15 seconds; tests inject a one-second deadline, not a production setting change.
Insertion-capability checks prove removal of the unfenced mutation surface, explicit unsupported
refusal, cancellation, request deduplication/conflicts/capacity and actual framed-pipe recovery/deadlines.
Run `& .\tests\Test-GuardedChatDraftTransport.ps1` for client parsing, completed transmission,
pre-write expiry and a real non-reading peer deadline. These are refusal proofs, not positive insertion proofs.

Independent review resolved the cached-placement finding after the approved fix. Its latest
low-severity test-only finding remains unapplied: the glyph-height assertion does not prove
unclipped rendering or detect a collapsed glyph. No production clipping defect was established;
passing synthetic checks do not replace the remaining native appearance/accessibility matrix.

### Experimental smoke-test status

On 2026-11-20, installation and package initialization were verified in an isolated
`/RootSuffix Exp` instance. A fresh launch with the solution open produced an activity-log
entry from `VsCopilotChatVoice`: **"Foundation preview loaded. Reader bundled; chat buttons
and delivery bridge are not connected yet."** The experimental IDE was responsive.
This verifies the 0.1.0 package shell only, not the new controls, speech delivery or theme integration.
An official 0.2.0 Exp update and waited refresh both exited 0; a fresh launch logged toolbar
attachment and exposed all three disabled controls beside Customize AI, including Speaker off.
The screenshot/layout check exposed oversized Mic/Settings buttons caused by dialog-style
minimums. The 0.2.2 preview adds compact flat styling and the requested shared group border;
the user confirmed the buttons look fine but the surrounding border is too tall. The 0.2.3
preview reduces its outer height to 24 DIPs without shrinking the glyphs. Official Exp-only
update and configuration refresh exited 0, the new package loaded, and the user approved
the resulting appearance. Deterministic toolbar checks do not substitute
for actual Copilot layout/appearance verification.

The initial SDK deployment copied files but failed enablement with **VSSDK1031: extension
could not be found**. Refreshing configuration after that failed deployment was insufficient.
The successful sequence was the official Exp-only installer (exit 0), a waited post-install
configuration refresh (exit 0), then a fresh Exp launch. File presence or installer success
alone is not proof of package loading. Normal builds still default to no deployment.
No experimental hive was reset and no main-instance extension was installed.

The reference project's deployment notes report the same SDK deployment/registration issue:
[CopilotUsageMeter](https://github.com/citsuresh/CopilotUsageMeter). Its documented reliable
route is `VSIXInstaller /rootSuffix:Exp`, followed by an experimental configuration refresh.
It is a conceptual reference only; no source is copied or modified there.

Close only the task's experimental instance before installation, and use the exact installed
VS instance ID (not the process ID). For first installation from PowerShell, wait for the
installer and refresh:

```powershell
$ide = 'C:\Program Files\Microsoft Visual Studio\18\Insiders\Common7\IDE'
$instanceId = '<installed-VS-instance-ID>'
$vsix = (Resolve-Path '.\src\VsCopilotChatVoice.VisualStudio\bin\Debug\net48\VsCopilotChatVoice.VisualStudio.vsix').Path
$install = Start-Process "$ide\VSIXInstaller.exe" -ArgumentList @('/quiet', '/rootSuffix:Exp', "/instanceIds:$instanceId", "`"$vsix`"") -PassThru -Wait
if ($install.ExitCode -ne 0) { throw "Exp install failed: $($install.ExitCode)" }
$refresh = Start-Process "$ide\devenv.exe" -ArgumentList @('/RootSuffix', 'Exp', '/UpdateConfiguration') -PassThru -Wait
if ($refresh.ExitCode -ne 0) { throw "Exp configuration refresh failed: $($refresh.ExitCode)" }
$solution = (Resolve-Path '.\VsCopilotChatVoice.slnx').Path
$log = Join-Path $env:TEMP ("VsCopilotChatVoice-Exp-{0}.xml" -f [Guid]::NewGuid().ToString('N'))
Start-Process "$ide\devenv.exe" -ArgumentList @('/RootSuffix', 'Exp', '/Log', "`"$log`"", "`"$solution`"")
```

Never omit `/rootSuffix:Exp` or add `/shutdownprocesses`. Do not reset the hive, alter unrelated
extensions or install into the main instance. Capture package initialization in the activity log
after launch before declaring runtime success. `/Log` takes the following argument as its output
file: always supply a dedicated log path, never the solution path. Installer logs are generated
under `%TEMP%`. Subsequent updates must replace only this extension in the Exp hive, not change
the deployment target. Normal-instance installation remains deferred until Exp testing passes
and the user explicitly approves it.

On 2026-11-22 the user approved an Exp-only update: the 0.5.7 VSIX built from the working tree (8 entries; no
Capture, NAudio, runner, pill host or model files) was installed with `VSIXInstaller /rootSuffix:Exp` (exit 0), the
configuration refresh exited 0, and a fresh Exp launch logged "Toolbar preview loaded". `Test-VsixInstallation.ps1`
matched the installed identity and version, and no copy exists in the main instance. This proves package loading only;
the microphone, gestures and insertion are still not wired in the extension.

Manual check in that Exp build (2026-11-22, user-reported): the Settings Hold key choice (Use inherited value / Left Ctrl /
Right Ctrl) persists after closing and reopening Settings. The temporary Window-scope disabled state was not
separately confirmed by the user. This verifies settings persistence only; holding the key does nothing yet.

the microphone, gestures and insertion are still not wired in the extension.

Manual check in that Exp build (2026-11-22, user-reported): the Settings Hold key choice (Use inherited value / Left Ctrl /
Right Ctrl) persists after closing and reopening Settings. The temporary Window-scope disabled state was not
separately confirmed by the user. This verifies settings persistence only; holding the key does nothing yet.

After graceful Exp shutdown, `scripts\agent\Test-VsPackageActivity.ps1 -LogPath '<dedicated log>'`
verifies at least one exact package-source entry and zero errors without printing log contents.
Explicit `-MinimumEntries`, `-Source` and `-ExpectedErrors` support bounded proof expectations;
entry counts alone do not replace native behavior checks. See `docs/SCRIPTS.md`.

## Reader prototype usage

```powershell
# Replace 0xHANDLE with the verified live HWND of the intended VS window.
& .\src\VsCopilotChatVoice.Reader\bin\Debug\net48\VsCopilotChatVoice.Reader.exe `
  --status "$env:TEMP\vs-chat-voice-status.txt" --owner 0xHANDLE `
  --reply .\detailed.json --concise .\concise.json
```

Only the shown argument order is supported. Without `--reply`, the reader uses its
built-in sample; `--concise` requires `--reply`. This is one prepared reply per launch,
not an automatic Copilot response subscription. Opening starts speech in the saved
reading mode. Switching the current reply maps by section ID and waits for Play.

Each JSON file is a nonempty array of blocks, for example:

```json
[
  { "id": "intro", "kind": "paragraph", "text": "A prepared reply with **emphasis**." }
]
```

Supported kinds: `heading`, `paragraph`, `bullet`, `step` (positive `number` required).
Both versions require the same unique IDs; order may differ. No summarizer is built in.
Concise is disabled when absent. If saved Concise is unavailable, the reader explicitly
shows Detailed without overwriting the preference. The status file contains reply words;
choose a private local path and remove it when finished.

Reading mode remains at `%LOCALAPPDATA%\ChatVoice\reader-version.txt` for compatibility
with the existing prototype. It is the only migrated preference; no personal preference
file is distributed. Storage errors remain visible in the reader.

## Approved direction (not yet implemented)

The discussion is consolidated in [the draft implementation plan](docs/IMPLEMENTATION_PLAN.md).
All three bounded PoCs are complete and pushed through `64451c8`, with the caveats above.
The production decomposition was approved 2026-11-21. Section 6 decomposes Phase 1 into contracts,
target lifetime, metadata-only IPC and Exp acceptance. Its 0.4.0 metadata-only foundation is verified as
described above; full production functionality is not implemented. Working defaults not explicitly
settled remain labelled in the plan, and later phases require their own acceptance gates.
Phase 2's detailed breakdown is confirmed; shared reader extraction is the first increment;
it does not authorize microphone capture, Settings, Speaker activation or reply delivery/history.
The plan evolves with implementation/testing and approved enhancements. Start with bounded
production increments under their acceptance gates; do not reopen accepted PoCs
or treat their completion as automatic approval of the full migration.

- Activate the existing toolbar only as its backends become available; Settings remains
  independent of model/skill availability. Report missing capabilities with accessible badges.
- Native VS reader Tool Window, initially floating, with VS-managed docking/pinning/layout.
  Only presentation moves inside the IDE; speech synthesis, capture and transcription stay
  external. This supersedes the earlier entirely external production-reader UI direction.
- Hold-to-talk/toggle microphone modes, optional Chat-only Ctrl gesture, Esc cancellation,
  real audio-level Mic fill and VoiceType-style chat-local status pill. Preserve draft/target
  safety and copy completed text to the clipboard if its originating chat is unreachable.
- Proposed backlog, not approved or implemented: an optional computer-audio (system loopback) input source
  beside the microphone, off by default, after Phase 5 live acceptance. See [the roadmap](docs/ROADMAP.md).
- External Whisper engine/models, manually provisioned or selected through Browse. Neither
  extension nor companion skill downloads models. Missing resources lead to setup, not recording.
- Per-conversation captured-reply history, separate reply/within-reply navigation, queue policy,
  scoped keyboard support, and preserved Concise/Detailed behavior. Speaker Off stops/hides
  without discarding history; tool-window hide is distinct from changing automatic preference.
- Global settings, solution overrides and temporary VS-window overrides, including different
  voices for two agents in the same solution. User-local storage; no Windows-wide setting changes.
- Live VS theme plus readable appearance overrides and supported voice/rate/volume controls;
  pitch is conditional on actual backend support. Native tool-window chrome stays native.
- A local instance/conversation-specific reply/progress bridge. A skill is not an automatic
  response subscription; automatic capture requires a verified mechanism. Chat-scroll matching
  is an optional experiment and will be dropped if unreliable.

### Isolated native-preview settings

Package initialization reads scoped settings even when the Settings window is not opened.
For an explicitly opted-in Debug `/RootSuffix Exp` native-reader preview, set
`VSCOPILOTCHATVOICE_SETTINGS_ROOT` to a fully qualified isolated directory before launch,
alongside `VSCOPILOTCHATVOICE_READER_PREVIEW=1`. Global and solution settings then stay inside
that directory; legacy preference import is disabled, and missing reads do not create a settings
XML file. Lock files may be created. Invalid configured roots fail explicitly rather than falling
back to shared user preferences. Keep `VSCOPILOTCHATVOICE_READER_PREFERENCE_PATH` separately
pinned to an isolated reader preference file. Main instances, Release builds, disabled previews
and unset/empty roots retain the existing settings paths and legacy migration behavior.
The fresh no-deploy solution build and three targeted routes pass 1,169 assertions: Settings460,
native accessibility83 and native reader626. Actual-DLL tests cover inactive/default gating,
invalid-root refusal, process-environment selection, missing-read/no-import and isolated global/
solution persistence. Shared defaults are inspected without reading or writing their files.
This isolation does not enable microphone, insertion, reply delivery or automatic playback.

### Active native-owner retirement (candidate 0.5.24; live active-worker shutdown passed)

A dedicated STA actual-DLL regression fails against unchanged0.5.23 when held speech retirement
finishes after dispatcher shutdown. Candidate0.5.24 detaches native policy/view callbacks on the
owning dispatcher before awaiting external cleanup. Policy detachment does not set ReaderStopped
or acknowledge worker exit. The single-flight retirement task still awaits exact worker cleanup,
including a detached pending-Stop view and a view already disposed before owner retirement.
Raw cancellation failure or a false acknowledgement faults retirement; it cannot become success
through the controller's ordinary visible Error handling. Retiring command errors are logged without
requiring a dead dispatcher. Normal command/model changes retain explicit dispatcher marshaling.

Isolated .n24-o86/.n24-t86 Visual Studio MSBuild no-deploy and final IDE builds pass. Seven targeted
routes pass2,174 assertions: native941, playback229, driver117, capture-stop75, automatic211,
queue533 and external Reader binding68. Twelve held-retirement shutdown cases cover manual speech,
automatic speech, Speaker Off detachment and pre-disposed views, each with late success, exception
or refusal under a DispatcherSynchronizationContext. Stop remains incomplete before release; exact
once-only disposal, no replay/off-thread commands and failure propagation are verified. Scoped source
review is complete for this increment, not a final review of all inherited dirty changes.

The strict package guard passes697,202 bytes, eight entries/four runtime payloads. DLL SHA256
19CD686336B0EBC099208B956414FFF364C7A43C432B3862778B93F0B711B27D; Reader SHA256
4650F38E38786092EF14160B1CFA52D70E32F3094C4C8011EF7EDADC8662C2F5. The user approved
Exp replacement and live shutdown testing. Audible23 Exp42856 closed exit0/seven unchanged shared
hashes; its log has seven package entries/zero errors and its remaining child finished ordinary
teardown without a kill. Official24 uninstall/install/configuration each exited0. All four installed
payload hashes match in Extensions\hztss5db.mpo.

Private silent24 Exp19136 opened the repository and one harmless Ready sample was submitted once.
Exact Chat focus was verified immediately before Ctrl+N. Literal keyboard input avoided the clipboard;
an immediate draft read-back mismatch prevented Send, then two independent settled reads matched the
exact25-character sample before one guarded Send. This establishes identity, not native completion.
One controlled acceptance24-active25-shutdown reply was Added to the fresh trusted/idle native target,
still replyFeed=false. The actual Reader command opened it Stopped/Detailed with no worker. Manual
Play with saved Speaker Off reached Speaking and exact owned worker18436. Speaking and that live
worker were rechecked immediately before graceful VS close. Exp19136 exits0; worker18436 exits0,
the closed package log has721 entries/zero errors, no direct children remain, seven shared plus all
three private global/solution/version hashes are unchanged. Both owned menu screenshots were deleted.

This accepts established active manual-reader shutdown, not startup-in-flight shutdown, automatic
native completed-reply capture or every release scenario. Clipboard insertion reliability and wider
release/accessibility gates remain open. The silent Exp is closed and all of its runtime IDs/fixture
are retired. Approved Reader/Settings shortcuts are implemented, build-tested and installed/live-routed in0.5.25 above.
or main-instance installation occurred.

### Stopped native-owner shutdown cleanup (candidate 0.5.23; live stopped-reader check passed)

A dedicated STA actual-DLL regression reproduces stopped-owner retirement failure against the
unchanged0.5.22 DLL: cleanup is unnecessarily queued to a dispatcher that is immediately shut down.
Candidate0.5.23 starts the final Stop on its owning dispatcher and completes already-finished
retirement inline. Asynchronous worker retirement is still awaited before dispatcher-affine cleanup;
real failures are still reported and propagated. No cancellation suppression or premature worker-exit
success was added. Both idle/no-view and attached stopped-view shutdown cases are covered, alongside
the existing held-worker/single-flight retirement checks. This fixes a reproduced path, not yet a
proven attribution of the earlier stackless production log entry or active-worker dispatcher shutdown.

Isolated .n23-o85/.n23-t85 Visual Studio MSBuild no-deploy and IDE builds pass. Four targeted routes
pass1,265 assertions: native848, playback229, driver113 and capture-stop75. Strict package guard
passes:695,666 bytes, eight entries/four matching runtime payloads. DLL SHA256
EF47EFBACC91D5F6EA2C6C4535EF5F039FF35CE863C4C01E281D097F162D7106; other three payloads
remain unchanged. Official Exp uninstall/install/configuration each exits0; all four installed23
hashes match in Extensions\gajqetnb.ckq. Retired audible22 Exp48520 exits0/no children/seven
unchanged shared hashes; its closed log has four package entries/zero errors, without a playback owner.

Private audible Exp50772 opened the exact repository with saved Speaker Off and no input/microphone
gates. Guarded sample insertion reported DraftChanged/verify-mismatch; independent TextPattern read-
back found7,953 characters and zero sample occurrences, corroborated by input-only offline OCR.
The agent did not Send, clear or retry that draft. The user manually removed it and sent a short
Ready sample. Native identity then became trusted/idle/writable/non-transcript, still replyFeed=false.
No draft contents were copied into repository documents; the paste helper remains an open reliability
issue and was not reused. All owned screenshots were deleted.

Exactly one controlled acceptance23-shutdown25-stopped fixture was Added with Speaker Off. The real
Reader command opened that supplied reply attached to the native owner, Stopped/Detailed, and stayed
Stopped five seconds later with zero voice workers. Transient menu UIA exposure required one Escape
reset and fresh exact-caption offline OCR coordinates, not another admission or Send. Graceful close
of only Exp50772 passed: its original monitor reports exit0/seven shared preference hashes unchanged;
the closed log has1,025 package entries/zero errors, and no direct children remain. Both private
Speaker settings are Off; Volume100 and inherited queue remain unchanged. That Exp is closed and its
runtime identity/window IDs and the fixture ID are retired. Main40292 remains responsive; previously
observed40268 is no longer present, its exit cause uninvestigated and it was never targeted.

A subsequent user-requested private audible Exp42856 is open/responsive and foreground, monitor
native23-reopen25-monitor, current advisory HWND0x2C18C8. It preserves Speaker Off, normal audio,
private preferences and seven protected hashes, with no input/microphone gates. Its native metadata
has not been queried; never reuse the closed run's target or fixture IDs.
The user confirms the Settings Preview sample is audible in this normal-audio Exp. This verifies
Preview audibility, not automatic native reply capture, microphone interaction or active-worker shutdown.

Stopped-owner shutdown now has actual live proof, not just startup or offline task completion.
Active-worker dispatcher shutdown and automatic native completed-reply capture remain unproved;
the broader release gate stays partial and checklist92/114 is unchanged. No further manual action
is needed for this stopped-owner check. No full sweep, dashboard generation, commit, push or main
installation occurred. The existing offline OCR helper now offers opt-in `-WordBounds` records with
line text and image-pixel rectangles; default text output/parameter order remain compatible. A
synthetic image check verifies exact words, record shape and in-image rectangles; its image is deleted.

### Historical scoped playback review corrections (candidate 0.5.22; silent live edges verified)

On2026-11-25 the prior Exp50984 was gone; its closed log has eight package entries/zero errors,
but its exact exit code is unavailable because its monitor was lost. Fresh isolated silent Exp47840
matches all four installed hashes and seven protected preferences. The agent opened the exact recent
repository solution, created a blank chat and independently verified a harmless61-character sample
before one Send. Native identity became trusted/idle/writable; no native completion capture is inferred.

Live22 checks pass: stale Settings Speaker Off plus actual toolbar On, followed by Volume-only save,
preserves persisted/effective On. Volume100 and inherited queue are restored afterward. Native Stop
retires exact worker41844. Solution On -> Close Solution/global Off -> reopen/solution On changes
runtime state without replay or worker launch. Fresh supplied immediate A/B are Added once; A is
Speaking, exact worker49064 exits, successor41464 speaks. Real rapid toolbar Off/On persists both
states, retires41464 and starts speaking successor26420; final active Off retires26420. Manual same-
reply reopen remains Stopped five seconds later with zero Reader children. Seven shared hashes match.
UIA TogglePattern alone changes only the toolbar's visual toggle, not its Click handler; those attempts
are excluded. Actual native Space plus persisted-state verification supplies the accepted command proof.
One bounded Escape menu reset corrected a reopen lookup; no uncertain admission or Send was retried.

Silent Exp47840 closes exit0/no children/seven unchanged hashes. Closed log1,879 package entries/one
TaskCanceledException playback diagnostic at shutdown; do not claim zero errors or resolved shutdown
logging. The diagnostic remains a release-cleanup follow-up. Preview reported completed but was
intentionally inaudible in this silent run. Subsequent private Exp48520 ran with SilentSpeech=false,
saved Speaker Off, no input/microphone gates and seven unchanged protected hashes; normal audio was
restored, not newly user-confirmed. That run is now closed; its final receipt is recorded above. No new full sweep,
commit, push, main installation or dashboard generation. Speaker/immediate consumer gates return to
complete:92/114 complete,17 partial,two blocked,three open; broader release/capture gates remain open.

The completed bounded manual source review found three integration defects. An unrelated Settings
save could overwrite externally changed Speaker/queue controls; native Stop could finish before its
owned worker exited; switching solutions could retain the previous solution's runtime preferences.
The first two defects were reproduced against the unchanged0.5.21 DLL before correction.

Ordinary Settings saves now patch only actually edited fields, including pending sliders, and merge
window patches into live overrides. Runtime appearance/audio resolve persisted effective values.
Explicit checked Off-to-On intent remains separate; passive scope changes must not replay history.
Native cancellation now awaits the exact host's single-flight retirement/verified process exit.
Cancelled or failed startup and abandoned sessions also await their own cleanup. Failed retirement
is visible and blocks replacement/manual replay; a completed pipe write or Stopped label is not
silence proof. Ordinary shared-host Cancel compatibility and five-second control deadlines remain.
Native solution-open/after-close callbacks passively refresh the complete effective snapshot, with
refresh before admission/presentation. Failed reads suspend playback availability and report errors
instead of silently using the previous solution. Window > solution > global precedence is preserved.

The final isolated Visual Studio MSBuild no-deploy and IDE builds pass. Ten valid targeted routes
pass2,898 assertions: settings690, playback229, native838, automatic211, queue533, driver113,
read-aloud75, silent-worker110, binding68 and reopen31. The exact capture-stop selector is
`--input-read-aloud-probe <VSIX DLL>`; an earlier unsupported selector's default320 result is
excluded. The read-aloud test requires one initial retirement, including cancelled startup, and
no idle re-cancellation. Production-backend tests hold a real isolated child through Cancel/Shutdown,
require Stop to remain pending until exact exit, then permit replacement; injected retirement
failure blocks replay. These offline/process proofs are separate from the live receipts above.

Strict0.5.22 package guard passes:696,178 bytes, eight entries/four matching runtime payloads;
DLL SHA256 DA6DF30CCE03B2BE7B19687AE605F53E8DA6B24C23DBBBE7AB06778CEA4A4375.
Reader/config/pkgdef payload hashes remain unchanged from0.5.21. Only the existing toolbar
warning remains; no new full60-route sweep, main installation, commit or push occurred. Official
Exp uninstall/install/configuration each exits0; all four installed22 payload hashes match in
Extensions\4i21w5aw.u0r. Old owned21 closes exit0, no children and seven unchanged shared hashes;
closed log11,134 package entries/one retained error, not zero. Initial private Exp50984's foreground
attempts failed before navigation, then a later retry opened the recent solution/Chat. That process
subsequently disappeared; its old IDs and incomplete run are superseded by today's receipts above.
Candidate22 offline test children are gone. Prior21 normal listening evidence is retained alongside
current22 silent live edge acceptance. Generated dashboards retain the historical87/114 snapshot
until a freshly approved run; current checklist92/114 is complete.
Automatic native completed-reply capture, live dictation interaction and UIA TextPattern freshness/
Narrator remain unproved. The user now permits Exp lifecycle work without repeated approval;
main installation remains the user's final action. No microphone/input gates are enabled.

### Native startup and explicit failure recovery (historical accepted candidate 0.5.21)

Debugger inspection confirmed the retained native owner was Failed with ReaderTimeout. Explicit
Settings enable reached latest replay but created no command because the failure remained latched.
Candidate0.5.21 resets that state only for explicit replay and only after the driver's acknowledged
Stop/completion proof; passive synchronization and an unacknowledged/timed-out Stop cannot recover.
Cold Start now has20 seconds for the existing15-second external worker bootstrap and five-second
Speak/options acknowledgement. Stop, Pause and Resume retain their five-second deadlines.
New actual-DLL presentation/frame/worker recovery regressions fail against unchanged0.5.20 and pass
with the correction. Final no-deploy and IDE builds pass; six affected routes pass1,794 assertions:
native838, automatic211, queue533, driver113, reply-binding68 and reopen31. These include exact
startup/control thresholds and actual-DLL launch held beyond five seconds. The strict package
guard passes at684,914 bytes with four matching payloads. Only the existing toolbar warning
remains. No new full sweep or main-instance installation has occurred.
The freshly approved official Exp replacement completed uninstall/install/configuration with exit
zero, and all four installed payload hashes match. Old owned Exp16912 closed exit zero, with no
children and seven unchanged shared hashes; closed log9,849 package entries/one retained error.
New private audible Exp41552 is responsive. One freshly approved harmless sample was independently
read back before one Send, establishing a trusted idle writable native identity. One approved
acceptance21-settings-enable fixture returned Added with Speaker Off. Explicit Settings enable
reached native Speaking at0.9 seconds; after eight seconds the agent restored explicit solution
Off. The user confirmed audible start and stop. Saved solution/toolbar Off and both private XML
Speaker values false verify; no direct owned Reader child remains. Reader then reopened Stopped
and remained Stopped five seconds later, without autoplay. Seven protected shared hashes remain
unchanged after the listening check. This closes supplied-reply Speaker/stop/reopen acceptance,
not live fault-recovery injection, microphone interaction or authoritative native completion capture.
Exp41552 subsequently closed gracefully for22 replacement; its identity/epoch are retired and
the fixture ID is consumed and must not be resent.

### Settings Speaker-enable correction (historical candidate 0.5.20; superseded by 0.5.21 above)

Live acceptance found a remaining integration defect: checking Enable automatic read-aloud
in Settings made effective Speaker On, but Reader stayed Stopped despite a sole current
eligible origin and a retained latest reply. Settings used passive runtime synchronization;
only the toolbar's explicit enable path requested latest replay. This check did not pass.

Candidate0.5.20 preserves the constructor and existing save entry point. A successful explicit
checked save emits SpeakerEnableRequested only when effective state changes Off to On, then
VoicePackage invokes the existing guarded latest-replay path. Passive scope/load, queue,
Concise/rate edits, inherited/already-effective On, higher-priority Off, failed persistence and
disposed views must not replay history. Added actual-DLL editor regressions cover those cases
in isolated global/solution/window preference paths; corrected build/targeted validation is
complete: settings641 plus native824, total1,465 assertions, and both no-deploy builds pass.
The strict package guard passes at684,402 bytes. The freshly approved official Exp replacement
completed uninstall/install/configuration with exit zero; installed0.5.20 identity and all four
payload hashes match. No new full sweep was run; the60-route/15,515 receipt below belongs to0.5.19.

Old owned Exp44216 closed exit zero, with no children and seven unchanged shared preference
hashes. Its closed activity log contains10,623 package entries and one content-free native
playback TaskCanceledException diagnostic; zero-error cleanup is not claimed. The user's
script request prompted a reusable `scripts\agent\Start-IsolatedExp.ps1`: one approved launch
clears inherited feature gates, reuses private preference paths, verifies responsive startup
and checks protected hashes before/start/exit. Parsing and relative-path refusal pass; actual
new Exp41368 is responsive with seven unchanged hashes, audible external speech and no input/
microphone gates. Its startup HWND is advisory and must be rediscovered before UI interaction.
Fresh metadata returns Ok but zero targets at the VS start window. Open a supported chat
before the corrected explicit-enable retest; old instance/session/epoch tuples must not be
reused. No main installation or push.
The user subsequently opened a supported chat: fresh metadata now exposes one trusted idle
writable non-transcript target, and remembered effective Speaker On is verified after the
private restart. The in-memory supplied inbox does not survive process exit; a fresh fixture
must be admitted while Off before the corrected Settings On latest-replay check.

Manual testing paused on2026-11-24 at the user's request. A settled read-back shows the Settings
checkbox explicitly Off and "Saved to Global defaults.", while effective toolbar Speaker remains
On. The cause is not yet established; no0.5.20 test fixture was admitted. Attempts to select the
temporary-window scope were blocked by foreground activation, so no scope change was verified.
Resolve the scope/persistence/publication precondition before requesting the remaining listening
check; the earlier queue-policy, focus and Speaker-Off manual transport passes remain valid.

On resuming later2026-11-24, isolated XML confirmed the cause: Solution Speaker On masked Global
Off. After refreshing restored Settings through its actual menu command, selecting This solution
and saving explicit Off, both private XML and the exposed toolbar verify Off. A freshly approved
private Exp launch is responsive with seven protected hashes unchanged. The agent opened the
solution and Chat without typing or Send; the selected history session and then empty new chat
still expose zero eligible metadata targets. No fixture was admitted; a supported live conversation
is still required before the final explicit-enable/active-stop listening check.

The user then approved an agent-sent harmless sample prompt in Exp. Verified single submission
established an eligible native conversation; no native automatic reply capture is inferred.
With effective Speaker Off, fresh supplied acceptance20-settings-enable returned Added. Explicit
Settings enable then failed: no Speaking status observed within20 seconds, and the running log
records Native reply playback failed: System.InvalidOperationException (-2146233079). Speaker was
explicitly restored Off and verified. Replay and active-stop acceptance remain blocked by this
runtime failure; do not resend the admitted fixture or request more listening before diagnosis.

The debugger subsequently verified matching loaded symbols and tried one retained-fixture enable.
Effective Speaker became On, but the failure breakpoint did not hit within25.041 seconds and no
new failure entry appeared. The original exception message/stack/source remain unknown; this is
not a fix or listening pass. Settings Off, removed diagnostic breakpoint, detached debugger and
both live VS processes were verified afterward. No fixture was resent or deployment performed.

### Native playback wiring and partial Exp acceptance (corrected candidate 0.5.19)

The current source adds a scoped three-policy selector (finish current then latest,
switch immediately, read every reply), opt-in toolbar Speaker control, and an explicit-reply
arrival connection to the existing bounded playback driver. Native presentation uses the
VS frame's non-activating show operation and checks immediate foreground/WPF focus. Queued
starts validate exact retained origin/epoch references; active-origin checks permit a busy
conversation without treating that as permission to admit or start a reply. Speech remains
external, and capture leases suppress automatic starts. Only an explicit local Speaker enable
requests latest-reply playback; passive settings synchronization must not replay history.

The consolidated source review found four integration defects and one follow-up manual-Play
regression; all are corrected and source-review closure is complete. The corrected isolated
Visual Studio MSBuild build and strict package guard pass (683,378 bytes, eight entries/four
matching runtime payloads). Seven affected routes pass 1,781 assertions: explicit ingress 176,
settings 609, toolbar 86, automatic policy 193, queue 533, driver 111 and capture-stop 73.
The actual-DLL native route now passes 824 assertions after fixing its isolated SDK dependency
resolver and nonpublic event reflection. The eight affected routes total 2,605 assertions.
These are offline synthetic/actual-binary checks, not native acceptance. The single final full
suite passed all 60 serial routes with 15,515 assertions and exit zero. The saved JSON report
independently confirms the route count and assertion sum; no separate full-output log was
captured. Fault/recovery diagnostics remain in the execution output; this is not a zero-warning
claim.

An earlier 0.5.19 package was officially installed into Exp while the consolidated review was
finishing; all three installer/configuration steps exit zero and seven shared preference hashes
remain unchanged. That build predated the corrections and was not opened for testing before
being replaced with the corrected verified package.
The user freshly approved that second replacement: official uninstall/install/configuration
each exit zero, all four corrected installed payload hashes match, and seven shared preference
hashes remain unchanged. A fresh owned Exp (PID 44216) is responsive with private voice
settings/preferences, explicit-reply/native-preview gates and audible external speech; no
microphone/input/insertion gates are enabled. After the user selected a live conversation, its
content-free metadata handshake exposed one observed, trusted, idle, writable non-transcript
target. Every supplied admission revalidates that actual instance/session/client/epoch tuple;
the agent does not enter prompts or Send.

Speaker is On. Supplied Alpha was Added and the native Reader reported Speaking/Detailed;
the user completed the audible, paused Concise/Detailed section-two switching and close checks
without reporting a failure. Supplied Beta was Added for automatic reopening, but its initial
typing-focus check was inconclusive because the textbox did not already have focus. After the
user closed Reader and focused the Exp textbox, fresh Gamma was Added without agent activation
or input. Native status progressed from Speaking to Finished/Detailed, and the user explicitly
confirmed continued typing with focus retained in the textbox. These are controlled supplied
replies, not proof of automatic native completed-reply capture. Live three-policy queue and
remaining Speaker/stop/reopen checks are still pending.
The user selected Finish current, then latest in Settings. Three fresh controlled fixtures
A/B/C were each Added with the origin pinned and metadata revalidated before every admission;
native status later reported Finished/Detailed. The user did not follow that run, so its
audible order is unconfirmed, not failed. An approved clearer numbered retest admitted all
three fresh fixtures through the reusable helper; status reported Finished/Detailed. User
confirmation passes Finish current, then latest: ONE finished, then THREE, and TWO did not
play. Chat TTS did not overlap the test. Read-every-reply acceptance remains pending.
The approved immediate-switch test subsequently admitted all three fresh
numbered fixtures and reached Finished/Detailed. The user confirms ONE and TWO were cut short
just after starting and THREE played: immediate switching passes this supplied-reply check.
The user-proposed longer-running interruption check also passes: fresh ONE/TWO/THREE were
each Added with eight-second inter-admission waits, native status reached Finished/Detailed,
and the user confirmed it worked. This checks interruption during established speech, not
only startup. The read-every-reply test also passes: three fresh numbered fixtures were each
Added, native status reached Finished/Detailed, and the user confirmed they read completely,
one after another. All three supplied-reply queue policies and automatic reopen/focus now pass;
remaining Speaker/stop/reopen and native capture gates stay open.
For the next combined check, effective Speaker Off was verified before and after admitting
one fresh manual-Play fixture. Admission returned Added; the user confirms all three checks
passed: manual opening stayed stopped, explicit Play worked while automatic Off, and
Stop/close/reopen stayed stopped. Explicit Speaker On latest-replay and Off during active
speech remain to be checked. The Settings checkbox supports On, Off and an
inherited value (shown dimmed); inheritance is not a separate playback mode.
The reusable `scripts\agent\Send-NativeReplyFixtures.ps1` captures that bounded
admission loop for subsequent approved checks; it changes no draft/focus and never retries an
uncertain admission. Fixture text is supplied by the caller, not stored in the helper.

The user-requested 23:09 dashboard refresh now records concrete native wiring, targeted checks,
review closure and corrected installation. Its generated snapshot remains 87/114 complete,
The checklist at that acceptance point closed supplied-reply
reopen/focus and all three queue rows: 91/114 complete, 18 in progress, two blocked and three
open (80%); candidate22's current reopened edge gates are listed above. A fresh approved generator run is needed to update the dashboards. Native automatic completed-reply capture,
full history navigation and complete live Speaker/queue/reopen acceptance remain unproved.
The scoped orchestration corrections are covered by the passing native regression route.
During this increment,
run new/affected routes as needed and one complete suite at the consolidated boundary rather
than repeating the entire suite after each edit.

### Production wiring continuation (0.5.17 ingress, 0.5.18 host correction)

The0.5.17 wiring adds a **separate explicit completed-reply inbox**, manual native
Reader presentation and measured Mic-button amplitude feedback. It is not automatic Copilot capture, the Speaker/queue integration,
automatic reopen, a companion-skill installation update or Send. Candidate0.5.17 is now
superseded in Exp by corrected candidate0.5.18; the accepted0.5.16 prepared-fixture evidence
remains a separate baseline.

For isolated Debug Exp validation, retain `VSCOPILOTCHATVOICE_READER_PREVIEW=1`, private
`VSCOPILOTCHATVOICE_SETTINGS_ROOT` and `VSCOPILOTCHATVOICE_READER_PREFERENCE_PATH`, and add
`VSCOPILOTCHATVOICE_EXPLICIT_REPLIES=1` before launching VS. This starts the existing read-only
metadata endpoint as well as `VsCopilotChatVoice.Replies.<VS-pid>`. The original metadata
protocol remains content-free with `replyFeed=false`; no UIA transcript polling is promoted
to an authoritative source. Main/Release/unset gates retain the prior behavior.

An explicit producer supplies one UTF-8 JSON frame on standard input to:

```powershell
& '<bundled Reader executable>' --deliver-native-reply <VS-pid>
```

The version1 frame requires `requestId`, `clientPid` (the sender replaces it with its actual
PID), `instanceId`, `sessionId`, `clientId`, `epoch`, stable `replyId`, `completed=true`,
`detailed` (existing block schema) and `concise` (matching supplied blocks or null). Get the
actual instance/session/client/epoch tuple from the selected VS metadata endpoint; do not
guess IDs or use the foreground window as identity. `completed` is the producer's explicit
assertion, not a native completion event. No concise text is fabricated.

The user-only pipe verifies kernel peer PIDs and pins the native instance lifetime. A content-free
Ready greeting confirms the expected instance before the sender transfers reply content. Admission
recaptures native target metadata on the VS dispatcher and requires one exact, current,
trusted, non-read-only/non-transcript, idle target. Wrong instance, retired epoch, unknown
trust/responding state, ambiguity, incomplete/invalid blocks, conflicting IDs and capacity
limits refuse explicitly. Frames stay within 65,536 bytes; each conversation retains the
existing 64-reply/1,000,000-text-unit bounded catalog, with at most32 target catalogs. Content
stays in memory; no reply file/history is persisted. Identical stable-ID delivery is Duplicate,
not a second arrival. A connection has a15-second deadline; an uncertain result is not retried
automatically. Sender output and activity diagnostics contain outcomes/types, never reply text.

`Added` means retained, **not displayed, spoken or sent**. Explicitly opening View > Other
Windows > Copilot Voice Reader selects the latest supplied reply only for a sole current
conversation. Missing/ambiguous availability hides an old view and explains the refusal.
Replacement awaits the existing controller's Stop task and rechecks origin/current selection
after asynchronous work; superseding reader actions cancel replacement. Reopening the same
retained reply preserves its view/position and never autoplays. The delivered header is distinct
from the prepared fixture; saved Concise/Detailed and paused current-reply switching are reused.

The external capture controller now forwards the same measured level used by the pill to the
native Mic button; no second microphone source or in-IDE audio capture is added. Explicit
capability/bind negotiation enables bounded integer0-1000 telemetry. A latest-value sender
and dispatcher coalescing avoid an unbounded update backlog. Peer/session/generation/Listening
checks reject stale feedback; levels do not acknowledge commands or extend their deadlines.
Stop, cancel, failure, disconnect and detach reset the fill and recording highlight. The
14-DIP mic outline stays fixed, its interior fills smoothly over80ms, and a separate system-
highlight border indicates recording even at measured silence. Older capture endpoints remain
accepted without level feedback; older frontends refuse the new advertised capability. Offline
input stays status-only. Live mic/pill appearance and hardware acceptance remain unverified.

Final targeted verification of one integrated no-deploy Debug Rebuild: **nine routes,2,427
assertions** (explicit116, native632, metadata136, backend446, capture-wiring426, toolbar67,
offline-wiring241, pill290, read-aloud73). The only build warning is the unchanged toolbar
VSTHRD010 at line60. Explicit-source independent review, including the pre-content greeting,
reports no significant findings; the amplitude changes and their tests were reviewed during
integration. These are synthetic/actual-binary checks, not native live-delivery proof.
The strict package guard passes: version0.5.17,621,908 bytes, eight allowed entries/four runtime
payloads, matching build hashes, forbidden-reference checks and manifest prefix60,80,97.
The first full60-route attempt stopped because the older owner-exit cleanup fixture rejected
the new optional capture capability before binding. Its legacy no-level binding now accepts
either capture greeting while still refusing unrelated endpoints; the rebuilt cleanup route
passes155 assertions and no fake child remains. The next attempt reached the pill-isolation
fixture, whose lifecycle-only queue also needed to exclude validated optional Level samples;
its rebuilt route passes223 assertions without relaxing lifecycle ordering. Both coupled
fixture corrections are test-only. The next approved complete serial sweep passes **60 routes,
15,033 assertions**, matching its saved per-route report.

Official Exp-only uninstall/install/configuration each exit0; all four installed payload hashes
match the tested package. A fresh silent Exp run with private settings opens this solution and
the blank Chat pane without microphone/input/insertion gates. Actual metadata discovery verifies
the native peer, returns Ok and replyFeed=false, but exposes **zero supported conversation
targets**. The real explicit endpoint verifies its kernel PID and emits Ready with that exact
metadata instance; an empty test envelope is refused as Malformed without supplying reply text
(two deliberate refusal diagnostics are expected). Manual Reader opening displays the truthful
no-supplied-current-reply notice; no Reader speech worker or preference file is created. Seven
shared settings/preference hashes remain unchanged through configuration and these checks.

These initial checks stopped at the empty-conversation gate; later user setup, presentation
failure and shutdown evidence are recorded below. The agent has not entered or sent a prompt,
and no identity is invented to bypass admission. The last dashboard refresh reports87/114
complete (76%),22 in progress,two blocked and three open; the next approved refresh follows
the corrected candidate's verification.
This checklist percentage is not a testing-completion rate.

The user subsequently initialized a conversation: actual metadata exposes one Observed,
trusted, idle, writable non-transcript target. The real sender's supplied three-section test
reply receives Added, then Duplicate; it does not automatically open the Reader. Live0.5.17
manual opening reproduced a host bug: VS retained the original pane Content, so replacing that
property left the disposed prepared fixture visible. Candidate0.5.18 keeps a stable, non-focusable
WPF content host and replaces its child instead; unavailable-reply hiding and disposal use the
current child. New actual-DLL visual-ancestry checks exercise replacement without changing the
captured root or adding a tab stop. Its no-deploy Rebuild and IDE build pass; native635,
explicit116 and metadata136 pass887 assertions. The strict0.5.18 package guard passes622,420
bytes with four matching runtime hashes, eight entries, forbidden-reference checks and the
unchanged manifest prefix. The next approved full sweep passes **60 routes,15,036 assertions**,
verified against its saved report. Official0.5.18 Exp uninstall/install/configuration each exit0;
installed identity/version and all four payload hashes match. Seven shared preference hashes
remain unchanged. Fresh silent isolated Exp exposes an actual sole trusted idle writable
non-transcript target after existing-conversation selection. The real sender returns Added and
Duplicate; the already visible prepared Reader stays unchanged until manual opening. Manual
opening now shows the supplied three-section reply with the truthful delivered header and
Stopped/Detailed state, not the disposed fixture. Concise saves to the isolated preference and
pauses; next paragraph reaches section2. Explicit dismissal stops as the existing controller
contract requires; manual same-reply reopen retains Concise/section2 and does not autoplay.
Both current-reply version switches while already Paused retain section2 and remain Paused,
with each choice saved; final saved choice is Detailed. No speech worker starts.

The session image provider cannot expose image bytes, and live UIA TextPattern keeps reporting
the previous Detailed FlowDocument after switching to Concise. This is not used as proof of
rendered text: installed offline Windows OCR verifies the supplied Concise paragraphs and
freshly bounded Detailed section2 rendering. The read-only, parameterized
`scripts\agent\Read-ScreenshotText.ps1` preserves that local fallback; it refuses an uninstalled
language without downloading anything. All three owned cropped screenshots are deleted.
TextPattern freshness/Narrator and broader visual acceptance remain open; OCR is not proof of
those requirements.

Owned0.5.18 Exp closes gracefully with exact exit0; its closed-writer log contains14 package
entries/zero errors, no owned process/children remains, and all seven shared preference hashes
stay unchanged. No agent prompt, microphone, insertion, clipboard mutation or Send is used.
The earlier0.5.17 Exp closed gracefully with exit0, no owned process/children, unchanged seven
shared preference hashes and17 package entries/two expected malformed-envelope refusal
diagnostics. Its historical checks do not prove successful supplied native presentation.

The final approved dashboard refresh after0.5.18 verification reports87/114 complete (76%),
22 in progress,two blocked and three open. The two blockers are live-input acceptance gates,
not failed Reader/build checks. Main installation, push and a candidate commit are not performed.

### Final integrated offline candidate verification (0.5.16 baseline)

The integrated committed code baseline `110a629` passes a fresh Visual Studio MSBuild
Debug Rebuild with deployment disabled and all 59 serial offline routes: **14,668 assertions**.
The separate real-helper/fake-process deployment suite passes **23 assertions**; it performs
no installation. The only build warning is the unchanged toolbar VSTHRD010 warning.
The registered snapshot comparator confirms byte-exact main/build inputs across 118 source,
57 test and 15 script files; the root solution hash also matches. Initial main/worktree byte
differences, despite an empty Git content diff, were corrected by copying the existing main files without normalization, followed
by another Rebuild and the complete sweep. Both sweeps pass the same measured assertion total.

The final isolated package is **576,750 bytes**, version **0.5.16**. Its strict eight-entry
allowlist, four runtime payloads, forbidden-reference check and manifest prefix `60,80,97`
pass. These are the final byte-exact candidate's SHA-256 values, not earlier E/F/G packages:

| Payload | SHA-256 |
| --- | --- |
| VSIX DLL | `89D7F4C1DB39C1690A2D00AD2515A1599AA51A9E349CD58D1F8B574EB7DB2061` |
| VSIX pkgdef | `A9D0B4BA8F93EF6A70693E87D3145BDB47E8DA3E64C7F110B2E7CCF6C9067651` |
| Bundled Reader | `00106D3F765BAC49002BA99210ABA9E8F6678174D5351706C5F7D7D82AECA246` |
| Reader configuration | `051099983B896673909E01A1F631B6652ABB88DA95C9F06F3EFEF4BE033091FA` |

#### Final-candidate Exp preview checks (2026-11-23)

- Official Exp-only uninstall, install and configuration refresh each exit zero. Installed
  identity/version and all four payload hashes match this exact candidate.
- A fresh owned Exp displays the real native prepared-fixture reader. Actual Concise and
  Detailed selections remain Paused and persist to the isolated reader preference file.
  Explicit close/menu reopen displays Stopped/Detailed without creating a speech worker.
- Physical Tab/Enter from Settings reaches Follow, then Close; the resulting Follow status
  change and reader disappearance are verified. Physical Escape from an explicitly focused
  Detailed control also hides the reader. This does not prove recovery-form Escape or chat-input
  focus return. Playback status and section progress expose separate, current accessible names.
- The real Settings UI saves Light (`theme=1`) and Dark (`theme=2`) to the private Global XML;
  its accessible status reports `Saved to Global defaults.` Shared settings (six files) and
  the shared reader-preference existence/hash match the baseline taken before final-G deployment.
  This baseline does not retrospectively cover earlier F/G configuration operations.
- Graceful Exp exit is zero; independent process enumeration finds no owned Exp/controller
  or their children. The temporary launch harness could not collect the controller exit code
  after retirement and reported a verification error; controller stderr is empty. No exit-zero
  claim is made for that controller. The closed-writer activity log has six exact package entries,
  zero package errors.
- Speech was configured silent, and no microphone, transcription, insertion or Send was
  exercised. Optional live Mic metadata checking did not establish toolbar attachment and
  remains unaccepted; no cause is inferred from that bounded lookup/timeout.

The screenshot command reports the current 150% scale, but this session's filesystem provider
cannot display image bytes. The owned crop was deleted. Visual colour/contrast, Narrator,
multiple DPI scales, system High Contrast and non-activating recovery-window reachability
remain manual/unverified; saving a theme or reading accessibility names does not prove them.

Offline success is not final Phase 7 acceptance: authoritative production reply delivery,
a concrete reopen host, real-chat version correlation and the manual hardware/accessibility
gates remain unproved. Main-instance installation is reserved for the user's final action;
no push is requested.

### Delivery-batch skill retrospective (2026-11-23)

This closes the verified integration/Exp-preview batch, not the outstanding Phase 7 release
gates. Skills v31 maintenance was already reviewed and committed locally as `783b2f6` in the
skills repository; the recorded sender266/watcher19 checks passed. No further core-skill or
toolkit changes are applied by this retrospective, and no repository is pushed.

| Skill | Verified activities / feedback | Next planned activity, not yet performed |
| --- | --- | --- |
| agent-orchestrator v31 | Scoped the other VS instance/worktree, tracked watchers, granted only needed one-time edits, verified Steer, and checked actual diffs/builds instead of trusting a completion footer. V2 visibility failure recovered through tracked V1; cause not established. | Reuse bounded tracked watchers and fresh progress/result correlation for any next approved implementation slice; keep estimates separate from completion evidence. |
| ui-navigation-orchestrator v8 | Directed native Reader/Settings navigation without an expensive whole-application bootstrap or invented navigation tree. Confirmed the actual menu route and resulting panes. | Record only genuinely confirmed target-app routes when a reusable cache is needed; do not infer unvisited branches or bootstrap without approval. |
| ui-interaction v23 | Retained exact-executable/capability verification; used green session/red input indicators, owned HWND rediscovery, state reads and explicit result checks. Physical header Tab/Enter and reader Escape were verified by their effects. Indicators stopped and the unreadable owned crop deleted. | Manual visual/Narrator/DPI/recovery acceptance remains necessary. Use explicit foreground recovery, fresh state and supported Name/AutomationId/type filters; never infer success from dispatched input. |
| project-memory-management-graph | Queried registered graphs before symbol investigation, then checked source where locations were stale. New preview-factory details and shifted settings definitions were not reliably represented; a missing graph answer is not absent source. Protected graph/instruction dirt was preserved. | Refresh structural graphs only through the approved wrapper and a separately safe update; keep current verification in project state and confirmed flows in KEY_FLOWS. |
| read-aloud | Current-chat opt-in and ready-handoff ordering were maintained; summaries belong after preparation/validation, immediately before the ready question/reply. Product silent-speech testing is separate from chat TTS. | Use the active handoff protocol for the required dashboard confirmation and any genuinely blocked final reply; do not speak during unfinished preparation or reset mode implicitly. |
| push-notifications v5 | Approved generic repository prefix, blocker-only consent, fixed-text sender and one requested test. Server acceptance is recorded; phone/MacroDroid delivery remains unverified. No automatic resend or subtask-completion alert. | Send one generic alert only when actual user intervention blocks the overall task; optionally verify that specific phone receipt if requested. |

Mechanical verification reused the existing snapshot, sweep, package, deployment and activity
helpers plus the native file-copy utility; no new repository script was authored. Important
lessons and boundaries for the next run:

1. Snapshot comparison uses CSV and the actual `Mode`/`Path`/`SnapshotFile` API; the attempted
   `-Include` parameter was invalid and produced no snapshot. An empty Git diff did not prove
   byte equivalence. Copying the existing main inputs without normalization and repeating the
   full Rebuild/sweep established exact tested inputs.
2. Native menu Invoke results were transient and did not prove navigation. Keyboard-focused
   menus with appeared-state waits reached the Reader reliably; the optional Chat/Mic attempt
   did not establish toolbar attachment. Do not invent an explanation or accept that check.
3. A duplicated Global item made a selection-state query ambiguous. Supported keyboard
   selection plus the actual private Global XML and save status verified the setting instead.
   ClassName was not a supported selector strategy; empty native arguments need `--value=`.
4. Foreground denial was recovered explicitly where possible. The diagnostic reported a local,
   active session; that is not an RDP failure diagnosis. Successful send-keys requires a separate
   application-outcome check, especially across native floating windows and popups.
5. Screenshot bytes could not be displayed by the current filesystem provider. Saving Light/Dark
   and reading accessible names are not visual-contrast or screen-reader proof. The crop was
   deleted; no colour or coordinate conclusion was fabricated.
6. An IDE build could not target the external worktree project. Visual Studio MSBuild was used;
   restore followed the actual missing-assets failure, not a speculative reinstall. Keep flat
   outputs inside the snapshot root for source-scanning probes and preserve payload dependencies.
7. The temporary controller launcher returned no exit code after retirement. Its verification
   error was retained, not converted to zero; actual process absence and empty stderr were checked
   independently. A future harness should retain the live child handle/wait and explicitly verify
   exit status; the original missing-code cause remains unestablished.
8. File/editor provider inconsistencies and the earlier README truncation require checking real
   Git/file output after edits, not blind reconstruction or repeated relative-path fallback.
   Stale graph/provider behavior is recorded as friction, not diagnosed or silently repaired.
9. The initial final-dashboard approval request timed out. The user subsequently gave direct
   approval to regenerate on 2026-11-23; the generator completed with 87 of 114 items done (76%),
   20 in progress, four blocked and three open. Dashboard content is the pre-commit checklist
   snapshot; its documentation item remains partial because full release review is still open.
   The refreshed documentation batch is reviewed for the approved local commit, without a push.

No automatic main-instance installation, commits or pushes.

## Contributing and documentation

- [History of Astronomy](docs\history-of-astronomy.md) is a standalone historical essay.
- Persistent project memory is in `docs\CODE_SUMMARY.md`, `KEY_FLOWS.md`,
  `DESIGN_DECISIONS.md`, `PROJECT_STATE.md` and `ROADMAP.md`. The contributor instructions
  register the per-solution graph/dependencies files. Open `docs\graph-viewer.html` and
  select or drag in the slug-named graph pair; its automatic loader uses legacy filenames.
- Initial graph Bootstrap analyzed all three projects: 119 nodes and 1,115 edges.
	The historical incremental border-height update analyzed two changed files: 154 nodes and
  1,417 edges in 4.74 seconds. Graph metadata identifies the commit at generation, not clean
  or committed worktree status.
  See `docs\PROJECT_STATE.md` for current validation results, including the intermittent
  preference-persistence harness failure observed before the first foundation commit.
  The historical diagnostic incremental update analyzed five changed C# files across two projects:
  410 nodes and 2,551 edges in 11.57 seconds. Metadata describes the analyzed working tree,
  not a new commit.
- Full Bootstrap on 2026-11-22 analyzed the three-project root solution: 2,697 nodes and
  13,297 edges in 11.04 seconds, stamped at `8915abb`. The slug-named dependencies file
  was refreshed; no capture project was added. Graph regeneration does not prove runtime acceptance.
- Independent pre-commit review passed the solution build and both executable checks on
  their first audit runs. Its one viewer-wording finding was corrected in the upstream
  skill template and refreshed here; no application behavior changed for that correction.
- Update this README whenever repository changes are made, and review/update it again
  before each commit. Keep project layout, setup, commands, implemented behavior and
  remaining work aligned with the actual code. Do not describe planned features as shipped.
- Contributor instructions are in `.github\copilot-instructions.md`.
- Build and run the relevant existing tests for code changes. Documentation-only changes
  do not need a rebuild unless they change tested examples.
- Obtain explicit approval before committing or pushing; updating this README does not
  authorize a commit. Never include local settings, speech content, build outputs or secrets.
- Root-level `.diag-readaloud-*` diagnostic build directories are ignored by Git; keep their
  binaries and local diagnostic artifacts out of commits.
