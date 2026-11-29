# Project state

Updated: 2026-11-29. The work of 2026-11-28/29 (candidates 0.5.45 through 0.5.94) is committed on `main` (not pushed).
Candidate 0.5.94 is installed in the Exp instance of Visual Studio (instance 063a2394, `/RootSuffix Exp`); nothing is installed in the main instance and
nothing is pushed. See the top of `README.md` ("Current candidate: 0.5.94") for the behavior, settings keys, measured timings and known gaps.

## Session 2026-11-29 (0.5.45 -> 0.5.94), summary

- Reading replies aloud now runs inside Visual Studio (`ReplyMonitor`, `ChatTranscriptReader`, shared `ChatTranscriptAnalyzer`, `ReplyCompletionTracker`,
  `ReplyBlockConverter`): no watcher script. Replies are read only if the monitor saw the chat respond after its baseline; chat switches retake the baseline.
- Reader: Concise removed; voice/speed/volume strip collapsed and applied immediately; "Show the Reader window while reading" setting with close-to-untick and a
  waiting state; a new reply ends a user pause; a ready (warmed) speech worker gives 0.05-0.15 s from the Reader showing to the voice starting.
- Dictation: engine and model chosen in Settings (global, validated, dictation off until set; `TranscriptionSetup` shared, `--use-settings` controller; the
  Capture project no longer needs to be referenced by the VSIX: the validator moved to `src/Shared/TranscriptionEngine.cs`, namespace `VsCopilotChatVoice.Transcription`);
  Toggle recording from the keyboard starts on the clean release of Ctrl; Ctrl and Mic stop each other's recordings; faster live preview; a shorter audio
  window (clip length + 3 s, clips up to 20 s) is on by default with a quiet `fastTranscription="false"` off switch; scoped UIA reads, timestamped controller log and
  typed-fallback timing.
- Tests: new routes `--chat-monitor-probe`, `--reply-blocks-probe`, `--transcription-setup-probe` (also in the offline sweep); many existing probes updated for the
  removed Concise UI, the new pause rule and tap-on-release.
- 0.5.85/0.5.86: streaming read aloud (`ReplyStream.cs`, reader append/wait, inbox admits only registered streamed replies while the chat responds) and follow-scrolling inside long paragraphs. New route `--reply-stream-probe`.
- 0.5.87: the pill host logs which program covers the pill when it hides (name, rectangle, point; no titles). Live: a Brave window over the chat hid the pill by design. Open gap: no cue while the pill is hidden.
- 0.5.88/0.5.89: "Test dictation" button (`TranscriptionEngineCheck.cs`, route `--engine-check-probe`); the real engine passed in about 2 s.
- 0.5.90-0.5.94: Visual Studio is brought forward (restored if minimized) before inserting, on by default (`ForegroundAccess.cs`, route `--foreground-access-probe`); keyboard-only typing guard, re-bind of a start behind another window, and a focus retry (`InsertionCoordinator`).
- Open: Hold-mode chord safety, a persistent Whisper server (roadmap), a cue while the pill is hidden, the computer-audio recording source.
- 0.5.83/0.5.84: the typed fallback and paste verification poll the bound input with a light read, and the read-back after a write no longer searches the
  window again (the chat state of the last full read is kept; Send still does a full read). Measured live in Exp: paste about 1.5 s, typed about 1.9 s per insertion.
- Local housekeeping: build output and private test settings live in untracked `.n*` folders at the repository root (now ignored by `.gitignore`).

## Earlier state (superseded by the session summary above)

Updated: 2026-11-28. HEADdac0351 contains the approved0.5.30 manual copied-reply milestone,
bounded29 public diagnostic, launcher changes and refreshed dashboard. Prior commit4df52f8.
Current uncommitted candidate:0.5.44 (TTS controls and mode-dependent recording key; installed in Exp).
Owned42 Exp12052/controller33452 are closed; their HWND/metadata are stale.
Current44 runtime: Exp93392/HWND0x61934, external controller82708; private preferences, watcher off.
Unrelated instructions, graph/dependency changes and retained build/runtime artifacts remain
outside its scope. No push or main installation.

## Current focus:0.5.45 installed in Exp (2026-11-28); live retest of Tests1/4/13 and tab order pending

- User approved the 0.5.45 bump and one combined Exp replacement/restart. Built isolated .n45-o108/.n45-t108
  (741,746-byte VSIX, four payloads verified; VisualStudio.dll SHA256 6347381D...DC5C88). Official
  uninstall/install/UpdateConfiguration all exit0 (.n45-install.log); installed DLL in
  18.0_063a2394Exp\Extensions\kwbdmi1c.haj matches. Then Exp62736/controller55300 started with
  -EnableMic, watcher off, insertion on, never Send, fresh private preferences in .n45-run108. Diagnostics:
  %TEMP%\vcv-session-20261128-153637; package log 7 entries/zero errors. Frozen .n44-o104 and the local
  .tab-/.ss-/.ts- receipts are preserved. No main installation, commit, push, recording, Copy/Dismiss or Send.
- Test-SettingsTabOrder.ps1 against the 0.5.45 DLL (user approved the run; fixture only, no live input):
  0 visual-order mismatches with all20 controls enabled (was7) and 0 with default skips (was1); zero save/error
  callbacks, fixture inactive. Offline proof of the repair, not live acceptance. Pending live: Test4 Mic insertion
  (read the new MetadataNoTarget/session-list line if it fails), Test13, Test1 border contrast, Settings Tab by hand.
- Live 0.5.45 retest: UIA confirms the toolbar attached (Mic "Click-to-toggle (default)"), toolbar TTS Off->On->Off wrote
  private global speaker=true rev1 then false rev2 (no extra saves; TTS restored Off). The user reports Test13 PASS
  (Global scope checkbox followed toolbar On/Off after reopening). Test2 (Settings Tab by hand): order was walked
  but the focused non-button control shows NO visible focus cue, so order could not be confirmed by eye. Cause:
  Common() disables FocusVisualStyle and only the Button template drew a keyboard-focus border.
- Local, uninstalled (after 0.5.45): themed keyboard-focus cues (accent border like Button) added to ComboBox,
  CheckBox, Slider and a new TextBox style; test failed on ComboBox first, now settings probe 996, reader
  accessibility 83, toolbar 147 pass (.ts-o107). Rendering and contrast are unverified; needs a later Exp replacement
  (suggest 0.5.46 combined with any Test1/Test4 findings). Test1 (border) and Test4 (Mic) still pending.
- Test1 (live 0.5.45, Dark): user judges the new toolbar group border "visible enough". Measured from an Exp
  screenshot: border 92,92,92 on 56,56,56 = 1.75:1 (below the 3:1 non-text guideline; accepted by the user, not a
  compliance pass). Light theme, hover/pressed/focus states and High Contrast are not covered. Observed, unproved
  as pre-existing and untouched: in the narrow Settings pane the Voice ComboBox is squeezed to a ~7 DIP stub because
  Preview/Stop take ~156 of ~163 DIP. Test4 (Mic) remains pending.
- Test4 retest on 0.5.45 FAILED as before, with the new diagnostics: the user saw no insertion and an insertion-recovery
  popup (not touched; transcript retained). Log (session 20261128-153637): bridge line "no supported chat target;
  visible session lists=0", controller insertion-origin-unavailable:MetadataNoTarget -> OriginUnavailable@
  InsertionCoordinator:101 -> recovery surface -> terminal Failed/InsertionRecovery. Capture itself worked
  (Listening->Stopping->Transcribing). A capture-connection IOException 1.8 s after Transcribing cancelled the Exp-side
  capture state (recurs in earlier sessions; unexplained). A screenshot shows the chat is the BLANK "Agent" welcome
  view (no reply), and ROADMAP already records that blank/history-only views have no supported live binding. The
  44 failure also used an "empty44 test chat". Working hypothesis, NOT proven: Test4 fails because the chat had no
  live conversation, not because insertion code is broken; earlier targets=1 runs used populated chats. The recovery
  popup is now reachable, which is the topmost fix working. Pending recovery refuses new recording, so the user must
  Copy/Dismiss it before a retest. Product gap: the recovery text does not tell the user a blank chat is unsupported.
- Test4 retest 2 on 0.5.45 (populated "reply only ready" chat): the bridge found the chat (targets=1; read-only
  --metadata-inspect confirmed one Observed/trusted/not-responding target), proving the blank-chat hypothesis for the
  earlier MetadataNoTarget failures. Insertion then failed with insertion-refused:FocusLost@InsertionCoordinator:110
  (Begin at recording start: composer not keyboard-focused) and again at :149, and NO recovery window remained.
  Proven from code+log: CaptureControllerServer called CancelAsync after a late cancellation (Exp FocusLost->
  CancelCapture; trace "terminal=Cancelled reason=CancelledBeforeInsertion pillFailure=RecoveryPending"), and
  CaptureInsertionHost.CancelAsync disposed the retained recovery session and every recovery form, silently
  discarding the user's transcript. Why the Exp side saw FocusLost ~1.5 s after Transcribing is NOT established.
- Local, uninstalled fixes after 0.5.45: (1) recovery retention: new ICaptureInsertion.RecoveryPendingAsync; the server no
  longer cancels/disposes a request whose recovery is pending (reports Failed/InsertionRecovery); (2) option 1:
  UiaDraftHelper.Begin(requireFocus) - the insertion adapter starts a capture without composer keyboard focus but still
  requires the origin window to be foreground; the guarded Focus step re-focuses the composer at completion; all other
  guards unchanged; Begin default stays strict. New tests: adapter probe 597 (focus-optional Begin, other guards still
  refuse), coordinator probe case cancel-with-recovery (red before, green after). Option 2 (activate VS and paste when
  another app is foreground) NOT done: it conflicts with the Exp-side focus-loss cancel contract. Settings/toolbar/
  contracts/UIA provider/paste/foundation/commit/recovery probes pass; two probes fail IDENTICALLY on the pre-edit 0.5.45
  build and are not caused by these edits: --input-insertion-coordinator-probe case "success" (fake pill pipe
  PipeFailed, log empty) and --input-capture-probe ("Foreign recorder did not release"; a live Exp controller was
  running, cause unverified). Needs the next Exp replacement (suggest 0.5.46) and a live Mic retest.
- 0.5.46 installed in Exp (user approved the bump and replacement). Built isolated .n46-o109/.n46-t109 (745,330-byte VSIX,
  four payloads verified; VisualStudio.dll SHA256 8069FC48...BD78F8). Exp was already closed (its controller/pill gone).
  Official uninstall/install/UpdateConfiguration all exit0 (.n46-install.log); installed DLL in
  18.0_063a2394Exp\Extensions\q3qrq5k3.iuv matches. Then Exp66784/controller4312 started with -EnableMic, watcher off,
  insertion on, never Send, fresh private preferences in .n46-run109; diagnostics %TEMP%\vcv-session-20261128-162456;
  package log 7 entries/zero errors. Includes the focus-cue fix, option 1 (capture start without composer focus) and
  recovery retention. Frozen .n44-o104 and the .n45-o108/.ts- receipts are preserved. Live retest of Test4, Tab focus
  cues and Settings pending. No main installation, commit, push, recording, Copy/Dismiss or Send by the agent.
- Live 0.5.46 Test4 (user ran Mic once): bridge targets=1; NO FocusLost refusal at start (option 1 works);
  recovery popup visible and topmost and it SURVIVED Exp's late cancel (controller terminal=Failed/InsertionRecovery,
  not Cancelled) - recovery retention works live. Insertion was refused insertion-refused:ChatBusy@
  InsertionCoordinator:104: a screenshot and --metadata-inspect (responding:true) show Copilot still in the "Working"
  state with a Stop button after replying "ready", so the guard was correct; the user must wait for/stop the response
  before Mic. CORRECTION of earlier notes: the Exp activity-log line "Capture input connection failed: System.IO.
  IOException (-2146232800)" ~1.5 s after Transcribing is NOT a broken pipe; ChatInputWiring.cs:380-381 maps the
  controller's Failed terminal to new IOException("Capture backend operation failed.") and VoicePackage logs it with that
  text, so it simply means "the controller reported a failed operation" (here, insertion refused). Misleading wording only.
- User approved the auto-send design (opt-in setting "Send after inserting when the chat is idle", default Off, UIA SendButton
  click, empty composer only, never Steer) plus insertion while Copilot is working. Phase 1 (insert while busy; local,
  uninstalled) is done: a draft append may proceed while the chat is responding or unknown-state; it never sends or steers.
  The busy refusal lived in FOUR layers, each now gated by one opt-in flag (default off, so every existing refusal and test is
  unchanged; CaptureInsertionHost turns it on): InsertionCoordinator (Prepare and Complete), UiaDraftHelper/UiaChatProvider
  (identity-and-state check, Preflight, focus step), GuardedCommitPolicy (CommitRequest.AllowBusyInsert; the pre-send
  check still refuses a busy chat) and ExternalDraftContract.Append(allowBusy). Trust, identity, revision, draft-empty,
  foreground and read-back guards are NOT relaxed (tests assert each). Probes: adapter 634, commit 200, helper 81, recovery
  324, target 55, UIA provider 2237, paste 439, recovery form 26, settings 996, toolbar 147, contracts 138; the full-stack
  coordinator busy cases pass; coordinator route still stops at the pre-existing fake-pill "success" case (PipeFailed).
  Remaining phases: 2 scoped setting (store/UI/effective value), 3 carry it to the controller (start-frame field),
  4 real UIA Send step (SendButton InvokePattern, boundary guard, idle + exact-draft re-check), 5 tests/docs/build/live check.
- Phases 2-4 of the approved "Send after inserting" design are implemented (local until 0.5.47 is installed):
  (2) scoped setting `autoSend` (VoiceOverrides.AutoSend/EffectiveVoiceSettings.AutoSend/VoiceSetting.AutoSend, XML attribute,
  Global<Solution<temporary Window, built-in Off, narrow patch, Reset, invalid values refused) with a three-state Settings
  checkbox under Input gestures (tooltip states Off by default, empty composer, idle chat, no Steer, Agent-mode risk);
  settings probe 1059 incl. store and editor checks; Tab-order test and script list include the new control.
  (3) Exp sends the effective value in the Start frame only as an exact optional seventh field "1" (Start + window handle
  only; protocol tests incl. malformed tokens/kinds); VoiceRuntimeSettings.AutoSend read once at recording start;
  ICaptureInsertion.PrepareAsync(generation, window, autoSend, ct); controller connection refuses it without window metadata.
  (4) Real send: IUiaSendButton (new, not on IUiaElement) implemented only in InsertionRuntime\UiaRealSender.cs (the single
  InvokePattern press, never linked into tests/VSIX; source-scan tests pin it) behind UiaChatProvider.InvokeSend, which
  re-verifies in one STA operation: identity, trusted unique composer, IDLE chat (busy allowance never applies), foreground
  and focus, verified revision, non-empty complete draft, exactly one enabled invokable Send button, no Stop/Cancel, mutation
  admission; Rejected before the press, Uncertain after it began. UiaDraftHelper.Send keeps its guards (empty baseline,
  once, exact text) and now uses strict IdentityAndState (a bug I found: it had inherited the busy allowance). Policy:
  new reason BusyNotSent (Inserted, no error notice) when the chat is working at send time with the allowance; coordinator
  treats Inserted/InsertedAndSent/SendUncertain as success and never routes sent/inserted text to recovery or retries.
  Probes: provider 2316, adapter 635, commit 203, helper 81, recovery 326, target 55, paste 439, settings 1059, native
  1170, accessibility 83, playback 232, bridge 209, model 379, contracts 138, Reader self-test 1868; coordinator route passes
  the new full-stack auto-send/busy cases and the autosend-start transport case, then stops at the existing fake-pill
  "success" case. UNEXPLAINED, identical on frozen 0.5.44/0.5.45 binaries (so not caused by these edits), all involving
  spawned child processes: coordinator "success" (PipeFailed), --input-pill-probe, --input-pill-isolation-probe,
  --input-capture-probe (Foreign recorder did not release), --gesture-probe (Child did not release normally); no leftover
  processes/pipes. My live-Exp-interference hypothesis was disproved (they fail with no Exp running).
  Not live-verified: the real Send button name/Invoke behaviour in Copilot Chat, pill wording for a sent transcript (it shows the
  inserted notice), and whether VS keeps composer focus until the press.
- 0.5.47 installed in Exp (Exp was already closed; main VS untouched): built isolated .n47-o110/.n47-t110 (748,914-byte
  VSIX, four payloads verified; VisualStudio.dll SHA256 95DF8DCC...85E919), official uninstall/install/UpdateConfiguration
  all exit0 (.n47-install.log), installed DLL in 18.0_063a2394Exp\Extensions\nb1kme1c.zlm matches. Exp86896/controller7552
  started with -EnableMic, watcher off, insertion on, fresh private preferences in .n47-run110 (Send after inserting is
  therefore Off), diagnostics %TEMP%\vcv-session-20261128-171309. Includes: focus cues, option 1, recovery retention,
  insert-while-busy, the scoped Send-after-inserting setting, protocol field and guarded UIA send. Stale wording to fix in
  the next build: the launcher and controller still print "never Send" (it now sends only when the user's setting is On).
  Live checks pending: Test4 Mic insertion (incl. while Copilot is working), Send-after-inserting, Settings focus cues.
- Live 0.5.47 final test (user): focus cues WORK (test 6 pass). Send after inserting did NOT send: logs showed autoSend="true"
  reached the controller (insertion-complete:InsertedNoSend:SendRejected, no helper refusal line), i.e. UiaChatProvider.InvokeSend
  rejected. Root cause found by code reading: it asked MutationAdmission, which the controller makes SINGLE-USE
  (CaptureControllerServer.Request.AdmitInsertion claims it once; the paste claims it), so every send was refused; my tests
  used a reusable permit. Fixed: InvokeSend no longer consults MutationAdmission (the send belongs to the already-admitted
  transaction; UiaDraftHelper.Send now refuses when its request token is cancelled), each refusal names a content-free reason via
  new UiaProviderRefusal.SendButtonUnavailable/existing values (coordinator logs insertion-refused:<reason>), and a full-stack test
  uses a single-use permit. Not live-reverified that the real Send button is then found/enabled/invokable.
  Test 5 (typed draft then dictate) showed insertion recovery: DraftNotEmpty@InsertionCoordinator:116, the documented default
  (paste was admitted only for an empty draft). My earlier "inserted only" statement was wrong. Fixed: opt-in AllowNonEmptyDraft
  (helper and provider options, on only in CaptureInsertionHost): the paste appends to existing text only with the caret at the very
  end and nothing selected (new UiaProviderRefusal.CaretNotAtEnd, checked in the preflight and again before the keys), verified as
  old text + payload exactly (a single space is added unless the draft ends in whitespace); never sent (policy ExistingDraft, helper
  baseline-empty rule). Tests: coordinator ExistingDraftCases (append, trailing space, caret/selection/unknown caret refused, edit
  after check refused, default still refuses), provider 2329, paste 439 (default refusal unchanged), adapter 635.
- 0.5.48 (this build): fixes above + corrected "never Send" wording in the controller/launcher. Built .n48-o112/.n48-t112
  (748,914-byte VSIX, four payloads verified). Earlier .n48-o111 (permit fix only) was never installed.
- 0.5.48 INSTALLED in Exp (Exp was already closed; main VS untouched): official uninstall/install/UpdateConfiguration all exit0
  (.n48b-install.log); installed DLL in 18.0_063a2394Exp\Extensions\1wniocy2.fh0 matches .n48-o112 (SHA256 95DF8DCC...85E919, the VS
  payload is unchanged from 0.5.47; the fixes are in the external controller run from .n48-o112). Exp4672/controller51532 started
  with -EnableMic, fresh private preferences in .n48-run112 (Send after inserting is Off again; turn it on in Settings), diagnostics
  %TEMP%\vcv-session-20261128-174045. User declined an input-idle (GetLastInputInfo) guard; existing revision/text/caret re-checks stay.
- Live 0.5.48 findings (logs, session 20261128-174045): Send after inserting WORKS live (gen3 insertion-complete:InsertedAndSent);
  appending to a typed draft WORKS (gens 6,7,11 InsertedNoSend:ExistingDraft); refusals seen: SelectionActive@116 (composer had a
  selection), ClipboardUnsupportedFormats (clipboard held an unsupported format -> recovery; known limitation of the clipboard-paste
  route), CaretNotAtEnd (by design). User reports: whisper's "[BLANK_AUDIO]" was inserted when no speech (bug), the Mic click showed the
  pill late and it closed at once. Cause of the flash, from the log: gens 14/15 - Exp logged TimeoutException 5 s after Start and cancelled;
  the controller's Prepare (UIA read of the composer, controller limit 20 s) had not answered Ready in time, and the pill was only created
  AFTER Prepare. Likely aggravated by my parallel builds slowing UIA at that moment (not proven).
- 0.5.50 (built .n50-o114/.n50-t114, 748,914-byte VSIX, four payloads verified; 0.5.49 was built but never installed): (1) NonSpeechText.Strip in
  TranscriptionRunner.Complete removes [..] and *..* labels, music notes and parenthesised sound/silence phrases ("(music)", "(laughs)";
  ordinary parentheses stay); a label-only result becomes EmptyTranscript (pill "No text was recognized"); text without labels passes byte for
  byte (167 transcription assertions). (2) The recovery window shows the kept transcript in a read-only, scrollable box with a "Transcript"
  label BEFORE Copy/Dismiss (RecoveryView.Transcript <- GuardedCommitPolicy.RecoveryText; shown shortened after 20,000 chars; cleared when nothing
  is retained); it appears nowhere else (title, status, accessible names, notices, logs) - tests updated deliberately (recovery model 334,
  recovery form 33). (3) The pill is begun immediately on Start, new PillFailure.StartFailed ("Recording could not start / The chat was not
  ready in time. Try again.") is shown when Prepare fails, controller trace line capture-prepare generation=N ms=M prepared=B,
  and InputControllerClient.StartAnswerSeconds=25 (Start only; other commands keep 5 s) - two wiring tests that pinned the old 5 s Start
  bound were updated (capture-wiring 610, wiring 242). Not covered: an Exp-side failure after the connection is lost still shows no
  pill error; a real slow-UIA start was not reproduced offline. pill-window probe fails identically on 0.5.45 (RecoveryPending text fit).
- Live 0.5.50 results (user): silence placeholder "(indistinct)" slipped through (the parenthesis rule used a fixed sound-word list);
  pill appears immediately (PASS); recovery transcript display PASS; typed-draft dictation still showed the recovery window. Logs (session
  20261128-181110): start prepare took 0.7-2.3 s (the 25 s Start deadline fixed the flash); refusals SelectionActive@116 and CaretNotAtEnd@116
  at the START of recording (the caret/selection state was checked once, then refused the recording), gen13 recovery CaretNotAtEnd, plus
  clipboard ClipboardUnsupportedFormats (known). Controller "operation failed: IOException" + EmptyTranscript lines are the label-only
  silence results (expected). My earlier "typed text only needs the caret at the end" was too strict for real use.
- 0.5.51 (built .n51-o115/.n51-t115, 748,914-byte VSIX): (1) NonSpeechText now removes EVERY [..]/*..* label and every parenthesised phrase
  without a digit, plus speaker labels, not a fixed word list (digits keep "(555) 123-4567" and "(about 5 dollars)"; a plain "(the table)" is
  now removed - an accepted trade-off). transcription probe 201. (2) Dictation appends: the caret/selection state is no longer a start-time
  refusal for the paste mechanism (UiaDraftHelper.Select relaxed for TextPatternClipboard under AllowNonEmptyDraft); at paste time
  UiaChatProvider.PasteCore, when the caret is not at the end or text is selected, sends new chord UiaKeyChord.CaretToEnd (Ctrl+End, extended key,
  moves the caret and clears a selection, changes no text), re-verifies caret-at-end with no selection, and otherwise refuses before touching the
  clipboard; a CaretNotAtEnd refusal now logs insertion-caret-state:atEnd=..,selection=.. (booleans only). Real key sender: VkEnd 0x23, 5 virtual
  keys, 4 chords; scan tests updated deliberately (no Enter, foreground re-check, one SendInput function kept). Tests: coordinator cases for
  caret elsewhere, selection, both, already-correct caret (no extra key), unknown caret / ineffective key / refused key (nothing pasted, clipboard
  untouched); paste probe 440, provider 2329, adapter 635, recovery 334, wiring 242.
- The user said further approvals are not needed for isolated tests/read-only checks in this effort; commit, push,
  main installation, recording, Copy/Dismiss, Send and clipboard changes still need explicit direction.

## Previous focus:local tab/reopen fixes verified, not installed; manual Mic insertion failed

- Manual Test2 passes visible keyboard focus/Space TTS toggling, but exposes late Mic/TTS/Settings
  placement. Local source now uses a nonfocusable Local tab group, local indices0/1/2 and one-way
  binding to the adjacent native tab slot through wrappers; native indices and gestures are untouched.
  Continue containers retain descendant ordering, native groups remain atomic and None subtrees are skipped.
- Red reproduction against old source is followed by successful Visual Studio native-project and
  isolated .tab-o105/.tab-t105 no-deploy solution builds. Final actual-DLL --toolbar passes147 assertions,
  including real cancelled-focus WPF traversal, disabled skips, dynamic binding, group boundaries and
  recreation. No actual focus transfer, speech, synthetic keys or user preferences in these probes.
- Manual Test3: user reports Settings gear keyboard Enter activation passes. Test4 fails: insertion
  summary appears but no text is inserted; user reports recovery behind VS. Read-only window lookups
  find no currently exposed recovery surface; it could not be raised. Exp93392/controller82708 remain
  responsive, with only the controller's startup conhost/PillHost children observed. No input, retry,
  Copy/Dismiss, restart or deployment. Do not assume the transcript is retained or the cause is z-order.
- Stop recording retries. Diagnose/fix guarded insertion and recovery presentation locally, verify,
  then obtain fresh approval for one combined Exp deployment and repeat Test4. Non-recording manual
  tests may continue. Preserve the current runtime/recovery until explicit user disposition; the graph
  has no matching controller recovery symbols, so source fallback located the RecoveryForm.
- Manual Test5 passes: solution Hold-to-talk persists across Settings close/reopen; Click-to-toggle
	restored. Test6 also passes temporary Window override, unchanged solution mode, retained Window
	Hold and Window-only Reset inheritance. Test7 passes Recording key scope availability/inheritance
	and current label without changing/pressing it. Test8 passes Font size keyboard adjustment,
  close/reopen persistence and original-value restoration. No recording/Ctrl; insertion gate stays open.
- Test9 passes audible Settings Preview and Stop interruption. Test10 passes Preview Rate+3/-3
	comparison and original-value restoration. Test11 passes lower Preview Volume and original-value
	restoration. Test12 passes alternate-voice Preview, close/reopen and original selection/inheritance
  restoration. Test13 FAILS at step3: toolbar Off -> reopened This-solution checkbox remains On.
  Original checkbox/inheritance restoration is not confirmed; no recording/Ctrl/feed proof.
- Test14 PASS: solution New replies selection, close/reopen persistence and original selection/inheritance
	restoration. Test15 PASS: Prefer Concise checkbox persistence and original-state/inheritance restoration.
	Test16 of16 PASS: keyboard-only Settings Preview/Stop without settings edits/recording/Ctrl.
  This controls round is complete, not all acceptance. Finish local repairs/scoped review before
  requesting deployment. Failed4/13, tab/theme retests and broader Reader/hardware acceptance remain
  separate. Report x of16 for this round, not a total for all outstanding project acceptance.
- New user-requested Settings tab-order verification confirms Reset first and Preview -> Stop -> Voice
  rather than the displayed Voice -> Preview -> Stop row. All other field adjacency matches section
  order. Live read-only labels/positions and fresh installed/frozen native hash match complement the
  actual WPF probe:7 mismatches with all20 controls enabled on frozen44/current DLL,1 with default
  disabled controls skipped; zero save/error callbacks and inactive fixtures. No live input/audio or
  user preferences. Saved reusable scripts/agent/Test-SettingsTabOrder.ps1 and indexed it; isolated
  preferences are cleaned by the existing harness fixture. Source verification only, no production
  tab repair/deployment yet. Reopened Settings focus/accessibility acceptance; current census90/122
  complete,23 in progress,4 blocked,5 open. Graph query fails with duplicate-key error for
  VsCopilotChatVoice.Speech.SpeechOptionsSnapshot; used source fallback, did not change the graph.
- Settings tab order repaired locally (2026-11-28): SettingsView root is a Grid with the form added before
  the footer and Voice added before Preview/Stop, so Tab/Shift+Tab follow the visual order with Reset last.
  New VerifyTabOrderEditor failed before the fix; `--settings-probe` now passes 986 assertions and the
  isolated .ts-o107/.ts-t107 no-deploy solution build passes. Not installed (installed44 unchanged), no
  Test-SettingsTabOrder.ps1 rerun, no live check; add to the combined repair and retest after approval.
- Local only, uninstalled: group border uses CommandBarTextInactive (contrast unverified); RecoveryForm is TopMost
  because it was shown without activation/owner and could open behind VS. Presentation fix only: the Test4
  no-insertion cause is still undiagnosed, no guard changed, and the Exp that held the recovery state is closed.
  Probes pass (recovery form 26, toolbar 147, settings 986; .ts-o107). Retest Test1/Test4 after approval.
- Test4 root cause narrowed from retained diagnostics (%TEMP%\vcv-session-20261128-102310, read-only): both
  attempts stopped at origin resolution (insertion-origin-unavailable:MetadataAmbiguous ->
  OriginUnavailable@InsertionCoordinator:101 -> recovery), before any UIA write, clipboard or Send. The activity log
  has zero "Metadata request rejected" entries and all 13 bridge snapshots in that44 session report targets=0, so
  the bridge answered Ok with no chat target and the controller mislabelled it Ambiguous. Every earlier retained run
  on the same VS install (devenv.exe 18.13.12412.241, unchanged since 2026-11-18; log label 18.0.12411.108; including41/42) found targets=1, so a VS type rename is not supported by this
  evidence. A target needs a visible ChatSessionList whose DataContext is exactly HarnessSessionViewModel; why
  none matched in44 (different chat backend/view model, panel state, or empty chat) is UNPROVED. Local,
  uninstalled: distinct reasons MetadataRefused:<code>/MetadataNoTarget/MetadataAmbiguous, and a content-free
  bridge line naming visible session-list view-model types when no target binds. Contracts 138, bridge 209,
  input-recovery 324 pass (.ts-o107). On retest, read that line before changing the supported view model.
- Source-traced same-solution reopen skips LoadScope in the retained Settings pane. Local fix reloads
  the selected scope after flushing pending sliders, including Window values/inheritance; failed pending
  saves retain edits/error without retry. Actual-DLL red reproduction passes after the fix:878 settings
  assertions, isolated .ss-o106/.ss-t106 solution build and Visual Studio native-project build, no deployment.
  No user preferences/audio/live UI used. SettingsView.cs and SettingsRegressionTests.cs changed;
  installed44 remains untouched. Add to the combined repair and repeat Test13 after fresh deployment
  approval. No assumption about the current checkbox/TTS state or successful manual restoration.
- New optional future proposal: output gain above100%, separate from the current System.Speech0..100
  Volume contract. Needs external gain/limiting and an output-path design preserving word timing,
  pause/resume/Stop, audio policy and cleanup; default Off, clipping protection and explicit unsupported
  handling. Not implemented or approved for the current fix batch; do not raise the existing slider cap.
	Current census after reopening Speaker and Settings tab acceptance:90/122 complete,23 in progress,4 blocked,5 open.
- New user-suggested proposal, not implemented: focused native Reader Ctrl+wheel adjusts the existing
  Font size with corresponding scoped Settings synchronization and a shortcut hint, not a separate
  zoom setting. Keep10..28/one step per notch, ordinary scrolling, playback/position/Follow, paused
  versions and external ownership; focus Reader before Ctrl to avoid recording-key conflict.
  Reuse settled narrow saving and report/rollback failures; do not overwrite unrelated scope/edits.
  Graph identified existing wheel/runtime-font paths but line ranges are stale; checked actual source.
  Added one planned checklist item:92/121 complete,21 in progress,4 blocked,4 open. No source/deploy change.
- User explicitly says not to install to Exp yet. Installed frozen44 is unchanged; the local tab fix
  has no live acceptance. No restart, version bump, commit, push or main installation. Changed for this
  correction: ChatToolbarIntegration.cs, ToolbarRegressionTests.cs and directly related docs/dashboard.

- User sees the TTS icon and accepts the current gray On highlight, but reports the shared three-icon
  border barely visible in Dark theme. Test1 is only partially observed, not fully accepted. Face/profile
	plus waves is a discussed alternative; no replacement choice or visual-polish implementation yet.
- Pending requested visual polish: VS theme-derived normal/hover/pressed/selected and selected-hover/
  pressed states, keyboard focus and disabled styling across Mic/TTS/Settings; stronger neutral shared
  group border, non-colour On cue and distinct recording/busy/error indicators. Preserve24-DIP group
  alignment, gesture ownership and external capture/speech. Current active fill is Windows ControlDark,
  active border Windows Highlight, group frame VS ToolWindowBorder; no hard-coded RGB is involved.
- No new visual-polish build/install. Historical automated55-entry/zero-error, Off/revision4 and
  protected-hash receipts below predate manual clicks; do not assume current TTS state/revision unchanged.
  Continue one manual test at a time; keep visual contrast open until the planned polish is validated.

- Source44 includes43's vector TTS icon, visible On/Off appearance and Checked/Unchecked persistence
  with refresh fencing, failed-save rollback and lifecycle cleanup. The Recording key label replaces
  Hold key in settings/accessibility/status without changing the persisted holdKey field.
- Recording mode now applies to both mouse and configured Ctrl. Toggle uses two clicks/taps; Hold
  uses press/release. One shared selected mode is snapshotted at Start through retirement. Settings
  changes apply to the next operation; ownership, Ctrl shortcuts, cancellation/repeats and manual Send
  remain preserved. Key identity still requires restart; mode changes do not.
- Isolated .n44-o104/.n44-t104 Visual Studio MSBuild solution build passes without deployment.
  Ten focused routes pass2,939 assertions: foundation326, gesture209, capture220, settings863,
  native capture-wiring610, offline wiring241, toolbar93, persistence77, automatic211 and state89.
  Includes fake native-DLL keyboard Toggle/early-stop/mode-switch/shortcut checks and accessible
  label/error status. Scoped source/test review passes;739,186-byte44 clean-VSIX/four-payload guard passes.
- The user explicitly approved the final44 replacement/restart/control check and current test
  draft/recovery cleanup. Guarded native selection/Delete cleared the approved2-character draft;
  empty read-back and foreground/focus/pointer handback passed, without Ctrl chords or Send.
- Owned42 Exp12052 exited0; controller33452 retired with exit1, no remaining controller/pill process.
  The closed42 log has12 capture/metadata connection errors. Retain its diagnostics; this is not
  a clean runtime pass or a fix for the user's intermittent Mic start/stop/insertion latency.
- Official44 uninstall60716/install77276/UpdateConfiguration42000 exit0. All four installed payload
  hashes in Extensions\bg4rivth.qso match .n44-o104's739,186-byte VSIX. Seven protected shared
  hashes remain unchanged; old private42 settings are preserved.
- The user's recheck request found notification state5/guard clear and the main VS foreground.
  Approved44 startup then passed: Exp93392/HWND0x61934/controller82708, seven package entries/zero
  errors, unchanged seven protected hashes. Diagnostics: %TEMP%\vcv-session-20261128-102310.
  Private session files\dictation44-ui\settings and reader-version.txt are forwarded to both children.
  Existing VoiceType engine/base.en model used in place; watcher off, insertion on, never Send.
- Some quiet input checks refused before action. Raw state is QUNS_BUSY2,
  mapped by the helper to FullScreenOrPresenting; foreground is normal-sized main VS, GUI flags0.
  No actual fullscreen/presenting application is verified. The prior diagnosis was overstated;
  this is an intermittent automation-guard discrepancy, not an established presentation. No bypass
  or RDP/settings change. Both before/after green-session startup samples were state5, not evidence
	that the session indicator caused the later refusal. Later clear checks permitted the UI tests below.
- Empty44 test chat opened, with exactly one enabled Mic/TTS/Settings group. Real mouse TTS Off-to-On
  and native accessibility Toggle On-to-Off pass; private global.xml speaker=false/revision2 verifies
  two saves and no extra passive-refresh save through settings changes/reopening. TTS ends Off.
- Recording key label/help and inherited Left Ctrl pass. Private This-solution Hold save/close/reopen
  and Toggle save/close/reopen pass; final Mic guidance says Click-to-toggle (default). The first probe
  hit an AgentCursor Mode-variable validation collision after the Toggle actions; a distinct-variable
  read-back independently verified the reopened Toggle selection, key and exact TTS persistence.
- Verified TTS keyboard focus plus real Space Off-to-On-to-Off pass. Private global speaker=false/
  revision4 confirms exactly two additional saves. On/Off42x33 crops differ at1,295/1,386 pixels and
  1,053/1,102 interior pixels with a2-pixel margin; focused original/restored Off differ at zero pixels.
  This proves rendered state difference/restoration, not glyph recognition or contrast compliance.
- Private temporary Window Hold overrides solution Toggle immediately, remains effective while viewing
  solution settings, and is retained on return to Window scope. Recording key is disabled/inherited
  Left Ctrl. Window-only Reset acknowledges inherited values and restores Toggle; final editor is
  This solution. Both XML file hashes/count stay unchanged. The first attempt stopped before selection
  on duplicate peers; the successful retry required the unique visible SelectionItemPattern peer.
- Fresh empty-chat recreation passes unique visible/enabled native controls, saved Off/effective Toggle,
  unchanged XML and empty composer. No automated Mic/recording-key gesture or Send was performed.
  Read-only checks confirm all controls focusable/within the Exp window at150% DPI, Rate -10..10,
  Volume0..100, Font size10..28 and no active Hold key label; Narrator remains untested.
- Added scripts\agent\Compare-ScreenshotPixels.ps1 and SCRIPTS index row: read-only exact local ARGB
  counts/fractions, with syntax, positive/negative fixtures, real crop counts and unchanged input hashes
  verified. Owned screenshots/fixtures cleaned exactly; no product source/payload change in these checks.
- Existing Test-VsPackageActivity.ps1 now accepts optional AllowConcurrentWrite, retaining default sharing
  and output. Syntax, writer-sharing/default refusal, source/error/root/DTD/partial XML guards, disposal
  and unchanged-input fixtures pass; live55 entries/zero errors pass. Concurrent snapshots remain
  non-atomic and malformed reads fail without retry. SCRIPTS documents the flag; fixtures cleaned.
- Final Visual Studio native-project build passes with deployment disabled; all four installed payloads
  still match frozen44 afterward. Earlier ten-route2,939-assertion receipts are reused, not a new full sweep.
- Last automated44 runtime:55 package entries/zero errors; controller ready/empty stderr, no new capture
  diagnostics, seven protected hashes unchanged. Only startup conhost/prewarmed PillHost children,
	no engine child. Automated final private state: global Off/revision4, solution Toggle/revision2, no Window override.
- Final main-VS40292/HWND0x27146E foreground/focus handback passed after detected user input; pointer
  intentionally left alone. Exp remains running, settings open, composer empty; no cursor session remains.
- User-requested dashboard tracking adds five items: shared recording-key mode and TTS repair
	in progress; deferred start/stop reliability and insertion latency now blocked at the user's request;
	final Exp/README record remains in progress with mouse/native/keyboard persistence, rendered state,
	temporary scope and recreation passed; manual acceptance pending. Census:92/120 complete,
  21 in progress,4 blocked,3 open.
	The user now pre-approves automatic New-FeatureDashboard.ps1 regeneration after checklist/status
  changes, without per-run prompts. This exception is dashboard-only; other script/installation gates
	remain unchanged. Canonical HTML/Markdown/header refresh tracks the current blockers automatically.
- Next: local insertion/recovery failure repair, requested toolbar theme/state/shared-border polish,
  then approved combined installation and repeat Mic/tab-order acceptance. Continue independent user
  glyph recognition, audible TTS, Narrator/TextPattern freshness, other DPI/high-contrast
  and deliberate recording-key/Mic Toggle/Hold acceptance. Keyboard TTS, temporary scope/Reset and
  empty-chat recreation are now verified, alongside mouse/native Toggle and solution reopening. Do not launch
  again or repeat accepted cases without a reason. Preserve private paths, parked Mic reliability/
  latency investigations and no unattended recording. Record new outcomes in README/this snapshot;
	refresh the dashboard automatically. Main-VS foreground/focus are restored; leave the running Exp ready.
	Installation/startup approvals are consumed; no fresh approval is needed for that same UI check.
  No main installation, stage/commit/push or new hardware run is authorized.
- Automatic native completion/capture remains unproved; producer flags/UIA polling do not close
  that contract. Watcher off; no additional broad research/agents or Mic latency diagnosis.
- Changed in44: Shared InputGestureCoordinator/CtrlGestureDetector comment; native ChatInputWiring,
  SettingsView and manifest; foundation/settings/capture-wiring/offline-wiring tests; related docs.
  Earlier43 toolbar/tests and private-path launcher changes are retained. Source43 alone passed470
  focused TTS assertions and738,674-byte package guard; it was never installed and is superseded by44.

## Historical42 replacement/startup evidence (later UI outcomes above supersede blockers)

- Approved draft clear passed using native TextPattern selection and Delete, no Ctrl chord or Send.
  Empty read-back and foreground/focus/pointer handback passed. Exp41/controller retired gracefully;
  their exit codes were unavailable. No unrelated process, main VS or shared setting was changed.
- Expected solution-settings change was preserved in a fresh seven-entry baseline:
  session files\dictation42-shared-preferences.csv. Seven hashes remain unchanged after shutdown,
  official deployment and startup. Do not restore the old41 baseline.
- Official42 uninstall61132, install34500 and UpdateConfiguration17576 exited0. Four installed
  payload hashes match the frozen737,650-byte VSIX in Extensions\4iclrere.wzc. Replacement/restart
  approvals are consumed; no automatic main installation, Send, commit or push.
- New runtime: Exp12052/HWND0x3C17A2, controller33452, watcher off, insertion enabled. Startup is
  responsive with seven package entries/zero errors. Diagnostics: %TEMP%\vcv-session-20261128-001540.
  Private settings/version paths: session files\dictation42-ui; shared preference values untouched.
- Start-ExpVoiceSession.ps1 now accepts optional paired SettingsRoot/PreferencePath, preserves
  existing default/positional behavior and forwards private paths to both Exp/controller. Syntax,
  four early invalid-path refusals and both forwarding paths pass. IDE no-deploy build passes.
- Initial new-chat UI action stopped before input on FullScreenOrPresenting. The guard later cleared
  with Exp foreground; successful private settings checks are recorded above. No guard was bypassed.
- Authoritative automatic reply capture remains unproved; the user's later batching direction
  allowed TTS UI work independently. Source43/44 does not close the capture contract.

## Retained source42/installed41 evidence (historical runtime IDs and approvals below)

- The user confirmed "yes it works" for real Mic transcription inserting into Exp on installed41,
  then reported slow pill dismissal after visible insertion. Accept only that one insertion; live
  changed-draft/chat-switch/cancel/recovery and full acceptance remain open.
- Source42 adds request-scoped inserted success through the existing pill bridge/controller/model.
  Only a true insertion result surviving final cancellation sealing publishes it; the matching
  Transcribing/Committing request reuses hidden completion. Stale, duplicate, out-of-state and
  post-shutdown requests cannot hide another operation or replace a terminal notice.
- Transcription-only completion remains3 seconds; cancellation/too-short remain3 seconds and
  error/recovery/clipboard notices10 seconds. No verification or clipboard restoration is removed.
  Source evidence identifies configured dwell and repeated UIA verification, not measured latency.
- IDE and final isolated .n42-o102/.n42-t102 no-deploy builds pass. Ten focused routes pass3,484
  assertions: settings861, foundation300, capture-wiring525, gesture209, offline wiring241, toolbar86,
  protocol432, insertion316, capture-pill291, isolation223. No full sweep or live42 proof.
  Existing SDK resolver is now registered/removed around the native capture-pill fixture. Its initial
  missing-dependency failure left exact fake metadata child106536, which was verified and retired;
	no unrelated process was stopped. These source checks preceded the42 deployment recorded above.
- Source42 implements saved Mic recording mode: Toggle default, selectable Hold; Global/Solution/Window
  inheritance, immediate narrow save and Reset. Missing XML attribute defaults without rewriting files.
  Mode is snapshotted per mouse gesture; in-flight changes affect only the next gesture. Ctrl remains
  Hold, generations remain shared, and Starting/Listening have latched feedback/accessibility.
  Initial new test method placement/scope errors and offline SDK resolver/layout failures were fixed.
  Future reliable capture/TTS toggle/icon requirements are recorded in ROADMAP; no automatic source
  or clickable current native read-aloud control is claimed from prior supplied-reply acceptance.
- Disjoint work proceeds in parallel: pill compatibility, Mic mode/settings and bounded read-only
  authoritative reply-source investigation. Parent owns final shared docs/build/test coordination.
  One combined final build/regression pass and approved Exp session; intermediate Exp only for
  essential blockers. A missing completion contract stays explicit; final deployment/script approvals
  still require fresh confirmation. Main installation/Send/commit/push remain disabled.
- Credit-aware follow-up: no new agents or broad research. Reply-source investigation is parked
  without establishing a new contract; authoritative automatic capture remains blocked. Finish the
  active Mic batch and reuse existing results before one final combined validation. Pill isolation
	exact-trace expectation was corrected to include pillFailure=None and its223 assertions pass.
- Source batch/focused validation completed before the approved42 deployment above. Frozen42 VSIX:
  .n42-o102. The user supplies one real phrase; do not capture ambient audio unattended.
- Final package guard passes:737,650 bytes, version42, four verified payloads, entry allowlist and
  forbidden-reference checks. Whitespace passes. One protected solution-settings hash differs from
  the41 baseline (write time23:14:02 local); origin unconfirmed, six other entries unchanged. Do not
	restore/overwrite that file. User later confirmed it was expected; the refreshed42 baseline is above.
- User approved one42 Exp-only replacement/restart/final test and confirmed the preference change
	is expected; preserve current values. User subsequently authorized clearing the unsent Exp draft.
  The guarded clear attempt stopped before input: FullScreenOrPresenting, foreground mstsc. Await
  manual desktop handback; do not bypass the safety guard or alter Remote Desktop. No draft clear,
	shutdown, baseline refresh or installation occurred at that initial attempt. Subsequent approved
  clear/deployment/restart completed as recorded above; Exp41 is closed and those approvals are consumed.

- Live40 reached transcription but refused ClipboardUnsupportedFormats, then ClipboardFailed
  on a later plain-text attempt. Recovery Copy also failed with image and RTF/Xaml clipboard
  formats. The user copied from Notepad, recovered the transcript, and rejected that workaround.
- Source41 explicit Copy replaces all formats with Unicode transcript text, without reading the
  old clipboard. Uncertain/failed Copy retains recovery and does not retry/rollback automatically.
  Gated smoke and automatic paste retain snapshot/restore safeguards. Public rich-text byte formats
  and round-trippable canonical RGB BITFIELDS bitmaps are supported; private/other unsupported
  handles and64-format/16-MiB bounds still refuse. Clipboard stages now log content-free reasons.
- Real transient failure was reproduced with the owner still alive: CloseClipboard synthesized
  text formats and advanced15094 ->15097. Native publication now closes to settle formats and
  reopens with bounded strict owned-stamp checks before acknowledgement. The paste owner persists
  on its UIA worker through restoration; provider disposal is idempotent.
- Isolated .n41-o100/.n41-t100 solution and InsertSmoke builds pass. Focused routes pass3,176
  assertions: recovery211, insertion302, UIA paste439, provider2224. IDE controller build passes.
  Receipts: .n41-build.log and .n41-smoke-build.log. Logging source-string isolation failures
  were corrected without weakening no-Send guards.
- Real transient Save/write/restore passes with exact original comparison after owner disposal;
  gated restoring recovery smoke also passes. No clipboard contents, focus, keys or microphone
  output. A failed earlier probe retained the original; local debugging restored it only after
  verifying the exact test marker/owned window, verified the original, then retired the probe.
  Clipboard proof is not real composer or full production-coordinator acceptance. No full41 sweep.
- User explicitly approved VSIX build, Exp-only replacement and testing, then requested autopilot.
  Final730,482-byte41 package/four payloads pass strict verification. Official uninstall96320,
  install94908 and configuration85752 exited0; installed hashes match Extensions\0q2snptu.izj.
  Approved restart completed; both processes are responsive, insertion on, never Send, no watcher.
  Replacement/restart approvals are consumed. Main installation/commit/push remain off.
- Old Exp/controller and actual matching pill hosts retired, with seven shared preference hashes
  unchanged. Saved PID37492 was actually a conhost with unrelated parent94504, not the pill host;
  it was left untouched. Baseline: session files\dictation41-shared-preferences.csv.
- Exp70128's unique Ask Copilot Edit/WpfTextView was found empty. The controlled live smoke was
  blocked before input by DoNotDisturb. No marker, microphone or Send was produced. Announce any
  recurring runtime/UI blocker; never bypass the desktop guard.
- Seven shared preference entries remain unchanged after restart. Receipts: .n41-install.log,
  .n41-installed-hashes.log and .n41-start.log. Runtime diagnostics:
  %TEMP%\vcv-session-20261127-220821. Live activity helper could not share the open log; a shared-stream
	XML read initially verified seven package entries/zero errors. Later capture events/errors are recorded below.
- The user opened the chat and returned focus; safety state cleared. Real TextPattern clipboard
  smoke passed insertion, exact read-back, marker-only cleanup, clipboard restoration and independent
  empty composer verification. .n41-live-insert.json reports45,859 ms, best-effort/non-atomic and no Send.
  Foreground/focused-control/pointer handback all passed for that smoke.
- Actual CaptureInsertionHost Prepare/Complete then passed with a synthetic transcript and real
  Exp metadata/origin/revision/focus/paste guards; insertion-complete:InsertedNoSend, exact-marker
  cleanup and independent empty composer read-back passed. .n41-live-production.log and
  .n41-live-production.err.log are content-free receipts. Initial extra test-stamp admission caused
  a pre-write Cancelled refusal; corrected uncancelled fixture did not weaken production guards.
  A foreground activation refusal was handled by verified native activation, not a safety bypass.
  Final fixture handback restored foreground/pointer; saved focused-control restoration was unverified.
- Generated real bitmap/PNG/RTF/Xaml save/write/exact restore passed and the original user clipboard
	was restored exactly. That fixture used no keys/microphone or Send; no preparation workaround. The later
  user report accepts one real Mic insertion, not broader microphone or live edit/switch/cancel acceptance.
- Latest shared-stream activity read:82 package entries/two errors, TimeoutException at16:57:16.237 UTC
  and IOException at16:57:17.944 UTC. Explicit reconnect at16:57:19.884 UTC; later Cancel acknowledgements
  prove subsequent communication. Generations1-4 ended Cancelled, the last Idle at17:05:12.788 UTC;
  later observations remain Idle and Exp80444/controller43436 are responsive. No new errors observed.
	Generations1/3 also refused DraftNotEmpty; those reads did not observe successful real capture completion.
  The subsequent user-confirmed Mic insertion is separate evidence recorded above.
- Synthetic Ctrl+V/Ctrl+A reach the existing WPF Hold-key observer, which has no injected-key filter.
  Four capture requests occurred during the test windows; individual injected/physical attribution
  is not logged. No deliberate Mic request was issued, but actual audio capture cannot be excluded.
  Do not repeat synthetic keys with the capture frontend enabled or claim these prove microphone acceptance.
- Saved scripts\agent\Invoke-SyntheticInsertionProbe.ps1 reproduces the synthetic production path.
  Its core live path passed; PowerShell syntax/embedded C# compile pass, and its conservative unresolved
	clipboard retention branch is unexecuted. The new -CaptureHotkeyDisabled prerequisite refuses before
  process/UI access when omitted (verified); caller must actually disable capture/hotkey handling first,
  hold the input lock, wait for quiet and verify an empty focused Exp composer. No guarded live rerun.
  Each listed mutating run needs fresh approval. No reinstall needed for the documentation/probe guard.
- Preserve previous build receipts, dirty instructions/graphs/dependencies and unrelated work.

## Previous40 repair and verification

- User resumed live microphone testing and explicitly requested both fixes. In39, transcription
  finished but insertion refused; it was not a hung transcription. Passive UIA observed composer
  Edit -> Mic Button keyboard focus, followed by FocusLost. PillHost did not take focus in that
  attempt. Later Ctrl attempts instead refused ClipboardUnsupportedFormats; format names only
  confirmed Bitmap, PNG and cloud/history flags. No clipboard contents were inspected.
- Source40 handles owned Mic preview mouse events before ButtonBase focus handling, retains
  keyboard accessibility and existing capture/cancellation, and maps failed insertion to
  RecoveryPending rather than the misleading ClipboardFailed. Shared native image save/restore
  preserves round-tripping24/32-bit bitmap, PNG and metadata under64-format/16-MiB bounds,
  owner/sequence/original-data guards and single-use restore. Uncertain ownership retains the
  original and blocks further transient writes; only verified restore or a verified newer
  non-null external owner permits clearing it. Unsupported formats remain refused.
- No-deploy IDE/isolated solution and standalone helper builds pass. Five focused routes pass
  3,567 assertions: Mic430, insertion/recovery302, recovery/paste178, paste439 and provider2218.
  Fakes/generated GDI only; no desktop clipboard, microphone or live chat. The SDK resolver,
  misplaced test method and resource-count assertion issues were corrected; every created port
  disposal and opened-lock closure is checked independently. No production lease leak was found.
  The730,482-byte40 package passes payload/version/hash verification. No full40 sweep/live acceptance.
- Frozen build: .n40-o99; owned build/test temp: .n40-t99. Receipts: .n40-build.log,
  .n40-smoke-build.log, .n40-tests-build.log, .n40-mic-r.log, .n40-insertion-r.log,
  .n40-clipboard-r.log, .n40-paste-r.log, .n40-provider-r.log and .n40-package.log.
- User confirmed recovery handled and approved one Exp-only replacement/controller restart.
  Official uninstall98660/install29116/configuration116600 each exited0; all four installed40
  payload hashes match in Extensions\mwxpkwgr.xpz. The install took several minutes; its owned
  PID had no visible dialog. Old Exp96424/controller90952/pill114532 are retired; attached exit
  codes were unavailable and are not claimed zero. Seven shared preference entries are unchanged.
- New Exp70128 is responsive (HWND0x451562); controller68464 runs from .n40-o99 with owner70128,
  the same in-place engine/base model, insertion on and no Send. No watcher was running before
  shutdown; none was started for this scoped Mic retest. Diagnostic folder:
  %TEMP%\vcv-session-20261127-203228. Added receipts: .n40-install.log,
  .n40-installed-hashes.log and .n40-start.log. Shared hash receipt is the session artifact
  files\dictation40-shared-preferences.csv. Replacement/restart approvals are consumed.
- Next: user opens Copilot Chat; the Mic is not yet found in the new main-window UIA scope.
  Test Mic in an empty composer, then clear the test draft and test the configured Ctrl key
  with an image clipboard. No agent recording/clipboard mutation/Send occurred. Actual focus
  preservation, desktop clipboard restoration and insertion remain live acceptance gates.
  Do not read transcripts, clear the user's clipboard or reuse retired runtime IDs.
- Latest39 receipt checked here is the 15-assertion payload guard, not a full sweep. Last recorded
  full sweep is32:60 routes/16,315 assertions, with BOM-free child stdin. Native1170,
  accessibility83, playback232 and settings690 pass on32. No Reader TextPattern/Narrator live
  acceptance or broader auto-read/meeting-audio acceptance is inferred.
- Source32 regenerates text providers on each document change, fixing the reviewed TextSelection
  subscription lifetime. The user approved an external UIA auto-read watcher and mic launcher;
  completion remains heuristic, Detailed-only, never authoritative native proof.
- Meeting-aware Reader audio (36) and34-35 mic theme/terminal-pill/UIA deadline fixes are existing
  dirty work, not changes made in this repair. Preserve them. Do not repeat the accepted30
  copied-reply/playback/close/retained-silent-reopen workflow.
- Native completed-reply capture, admitted policy Send, automatic pill watcher and remaining
  accessibility/hardware/release gates remain open. No acceptance rows or dashboard refresh are
  claimed. Last dashboard:92/113 complete,16 in progress,two blocked,three open.
- This repair changes Mic wiring, capture terminal mapping, their tests, source manifest and
  directly related docs, plus the clipboard implementation/tests. Protected instructions,
  graph/dependency JSON, earlier dirty work and retained artifacts remain untouched.
- Graph lookup found no insertion symbols; source fallback was used without regenerating graphs.

## Historical accepted30 baseline

Committed/installed candidate:0.5.30, explicit copied-reply reading plus29's diagnostic/28's shortcut defaults.
No-deploy solution build passes after correcting the initial command-method placement. Focused
actual-DLL native Reader route passes1,164 assertions; standalone Reader passes320 assertions/seven
progress mappings with speech suppressed. No full-suite rerun. The approved official30 Exp-only
replacement completed: uninstall51052/install32500/configuration37136 each exit0; strict719,730-byte
package/eight entries/four payloads pass and all installed hashes match. Installation approval is
consumed. User live acceptance now passes copied speech, close while speaking and silent reopening
with the exact retained highlight. No repeat check is needed; automatic capture/release gates remain.
Latest full-sweep candidate:0.5.27 in .n27-o89/.n27-t89, with historical official Exp acceptance. No-deploy/IDE project builds,
the approved final60-route/16,284-assertion offline sweep and strict697,714-byte package check pass.
Earlier four targeted routes pass2,055 assertions.
Two additional explicit-route repetitions each pass480 assertions. Prior26 retains its
seven targeted routes/2,381 assertions and scoped live Starting-state shutdown receipts below.
Installed25 shortcut contract/routing checks pass; prior24's seven routes passed2,174.
Scoped manual runtime/test/helper review and the bounded live Exp27 Reader/shutdown run pass;
automatic native capture and broader release gates remain.
Installed Exp candidate:0.5.30, all four installed hashes match in Extensions\lyppz2j5.d5a.
Owned Exp30 PID39876 is OPEN/responsive, launched directly with VsCopilotChatVoice.slnx and the
existing isolated19 settings/version paths. Original native30-exp92-monitor remains attached;
startup verified seven unchanged shared hashes. Fresh UI discovery observed HWND0x5918F8, not
the launcher's advisory startup HWND; rediscover before further interaction.
At handoff, Windows input guard reported FullScreenOrPresenting; the agent had not invoked the
copied-reply command, clipboard read, playback or new Send. At21:08 the user confirmed that
reopening Reader placed the highlight exactly where it had stopped. At21:10 the user confirmed
it was speaking when closed and stayed silent on reopening. Scoped manual copied-reply playback/
close/retained silent reopen acceptance passes; do not infer a separate explicit Stop-button test.
Frozen package: session files/native30-build-o92; runtime log: session files/native30-exp-o92.
Last live read: seven complete package-source entries/zero errors, no direct owned speech worker;
seven shared and all three private preference hashes remain unchanged. The stock closed-log verifier refused the still-owned
runtime file; a shared live read counted only completed entries without emitting descriptions.
Closed-log verification awaits later Exp shutdown. UI session indicator is cleared; monitor stays
attached while Exp remains open after the accepted manual check.
Previous installed29 was in Extensions\tbx1l5ce.etu; its closed evidence follows.
Owned Exp29 PID33696 is CLOSED; lifecycle monitor native29-exp91-monitor confirms exit0 and seven
unchanged shared hashes. Closed log120 package entries/zero errors, no surviving direct children,
three private hashes unchanged. No Reader/speech worker was requested. Window/native IDs are retired.
Owned private normal-audio27 Exp46084 is CLOSED: observed Speaking/Detailed on section two with
exact worker35944 immediately before graceful close; both exit0. Closed log1,484 package entries/
zero errors, no children, seven shared/three private hashes unchanged and four installed hashes match.
Original monitor native27-exp90-monitor completed exit0/shared hashes unchanged. All27 runtime,
native and fixture IDs below are RETIRED; no owned Exp/Reader process remains.
Owned audible26 Exp16312 is CLOSED: observed Starting + exact worker48912 immediately before
graceful close; both exit0. Original monitor native26-startup25-monitor completed successfully.
Closed log533 package entries/zero errors, no children, seven shared/three private hashes unchanged.
No26 Exp or Reader worker remains. All26 HWND/native/fixture identities below are RETIRED.
Owned25 Exp46852 is CLOSED: original monitor exit0/seven shared hashes unchanged; closed log six
package entries/zero errors, no children, three private settings/version hashes unchanged. Its IDs
are retired. The25 shortcut routing receipts below remain historical acceptance only.
Owned silent24 Exp19136 is CLOSED: monitor exit0/seven unchanged shared hashes; actual Speaking
worker18436 exited0; closed package log721 entries/zero errors/no children. Three private settings/
version hashes unchanged. Audible23 Exp42856 closed exit0/log7 entries/zero errors/no children.
Both older runs' window/native identities are retired; never reuse them in25.
Prior Exp50772 is CLOSED: monitor exit0/seven unchanged hashes,
attached stopped-reader shutdown log1,025 package entries/zero errors/no children. All prior IDs are retired.
Old audible Exp41552 closed exit0/no children/seven unchanged hashes; its IDs are retired.
Main installation remains the user's final action; no push.
Protected instruction/graph/dependency/speech artifacts and frozen0.5.16 evidence are untouched.

## Accepted manual copied-reply milestone (30)

- Candidate30 adds View > Other Windows > Read copied reply (Preview), command0x0102 with no
  shortcut. It deliberately reads Unicode clipboard text once; validates100,000 UTF-16 units,
  valid Unicode/controls and128 nonblank lines; and creates an immutable in-memory Detailed-only
  reply with an explicit unverified-source/completion label. No clipboard monitor/writer, native
  identity fabrication, inbox admission, reply logging or persistence.
- The separate literal shared-document path preserves Markdown/XML-looking text and code while
  leaving existing paired/prepared parsing unchanged. Saved Concise stays saved with the existing
  missing-version fallback. The actual command uses the existing pane/controller/external backend,
  starts only on explicit Read, rejects capture/unavailable settings and caches ordinary reopening
  without clipboard reread or restart. Supplied arrivals cannot interrupt selected copied mode;
  explicit Speaker enable with a supplied latest reply returns to native policy.
- Passive Speaker-Off refresh does not hide manual playback; actual On-to-Off/settings failure
  stops/hides it. Package shutdown strongly retires the copied view, including pending launches.
  Scoped manual source review is complete. Focused offline coverage includes boundaries, literal
  text, retained section two, saved choice, no-autoplay reopen and exactly-once fake-session disposal.
- User approved one30 Exp-only replacement and bounded copied-reply check. Official deployment
  and installed-hash verification pass; Exp39876 opens the solution with private preferences.
  The restored window initially had no exposed Chat/Copy action. A View-menu read observed
  GitHub Copilot Chat, but the main-root command lookup did not reach it; no copy/read was invoked.
  An earlier input-stamp guard also stopped before acting. A fresh quiet guard now refuses input
  with FullScreenOrPresenting; do not bypass it or keep retrying UI navigation.
- Manual milestone PASSED: user confirms actual copied speech, closing while speaking and silent
  reopening at the exact retained highlight. Final read-only receipts: seven complete package
  entries/zero errors, no direct speech worker and unchanged seven shared/three private hashes.
	Do not repeat passed component/live checks. User approved one dashboard refresh and scoped local
  commit at21:28. The refresh completed once:92/113 complete,16 in progress, two blocked and three
  open; updated Phase 6 wording now includes manual30 acceptance without promoting native capture.
  Reviewed29/30 source/tests/docs/launcher changes form this checkpoint; protected dirty files/
	artifacts stay excluded. This milestone was committed locally asdac0351. Current implementation
  and deferred final testing are recorded above. No new Send, full sweep, push or main installation.
  Exp was left open; final
  closed-log/shutdown evidence and automatic native completion remain separate release gates.
- README, plan, code summary, key flows and design decision updated; checklist counts remain
  unchanged. ReaderToolWindow graph metadata predates the current source; current source was used
  and protected graph/dependency files were not regenerated. No reusable script was written.

## Bounded public-contract diagnostic (29, completed)

- User approved a delivery-first execution policy: time-box the supported native-completion
  connection check, one focused build/check per change and one approved Exp acceptance run per
  milestone. No repeated component sweeps; full regression belongs at integration/release gates.
- The bounded installed18.13 public metadata/XML pass confirms GetActiveChatSessionAsync returns
  an ICopilotSession, GetSessionInfoAsync exposes Id.Guid for exact native session comparison,
  and SubscribeInteractionsAsync delivers interaction collections. CopilotResponse is documented
  as final/no longer updating. Initial interaction replay must not become new captured replies.
  These contracts do not prove that the current SDK-backed chat is served by that public service.
- User approved one Exp-only diagnostic installation and one harmless chat reply. Added the
  separately gated PublicReplyConnectionProbe: three-minute native-target budget, public-only
  proxy/session calls, exact session/client comparison, fifteen-second event-shape observation
  on a match and owned proxy/subscription disposal. It never reads reply content or feeds Reader;
	keep replyFeed=false. Package29 builds without deployment; strict guard passes711,026 bytes/eight
  entries/four payloads. Official uninstall31396/install24380/configuration10216 each exit0; all four
  installed hashes match. Installation approval is consumed; no main installation or full sweep.
- Extended Start-IsolatedExp with optional SolutionPath and PublicReplyProbe parameters, preserving
  old defaults and parameter order. The solution can open directly at launch as requested; the
  helper parses successfully. Seven shared and three private preference guards remain in force.
- If the exact SDK session cannot be obtained through the public contract, report that concrete
  failure promptly and ask before changing product scope. Do not treat
  Idle, a pre-final hook, supplied completed flags or UIA transcript polling as native completion.
- Graph lookup failed with: An item with the same key has already been added. Key:
  VsCopilotChatVoice.Speech.SpeechOptionsSnapshot. Used current source; protected graph files are
  unchanged. The public metadata helper initially could not load Microsoft.VisualStudio.Text.Data,
  Version=18.0.0.0 (HRESULT0x80131501); adding the existing installed Editor dependency directory
  to its arguments resolved the read. No dependency installation or helper change was needed.
- Live29 result: trusted sole native target observed -> public ICopilotService proxy obtained ->
  GetActiveChatSessionAsync returns null (ActiveSessionUnavailable). Public/native identity matching
  and interaction subscription were not reached. This proves this entry point did not expose a
  session in this run; it does not rule out GetSessionAsync/other contracts or prove a permanent
  platform limitation. Do not extend the investigation without a new reason/decision.
- One approved Ready-only prompt was sent once with exact sender read-back, independently cleared
  input and restored focus. An earlier UserInput guard stopped before typing; independent TextPattern
  showed an empty input before resuming under a fresh quiet-input guard. Send approval is consumed.
  No response content, transcript polling, supplied reply, Reader or speech was used. Exp33696
  closed gracefully; its lifecycle monitor independently records exit0/seven shared hashes unchanged.
  Closed runtime.xml has120 package entries/zero errors; three private hashes unchanged and no
  surviving direct children. Runtime evidence: session files/native29-exp-o91; package receipts:
  session files/native29-build-o91. All29 runtime/native IDs are retired.
- User subsequently approved the explicit manual-read fallback; candidate30 implementation and
  remaining live acceptance are recorded above. It is not authoritative native completion proof.
- Start-IsolatedExp's script-index entry is current. Dashboard counts remain92/113 complete,
  16 in progress, two blocked and three open; no refresh script or new commit/push/main installation.
  Protected dirty files/artifacts are untouched.

## Source28 Alt-free Reader/Settings shortcut defaults (committed)

- User approved Ctrl+K then Ctrl+Shift+R for Reader and Ctrl+K then Ctrl+Shift+S for Settings.
  A read-only live VS command-binding enumeration found no exact existing match. Replaced only
  VSCT defaults and bumped the source manifest to28; command handlers/scopes remain unchanged.
	No personal keymap changes or deployment. One no-deploy build/targeted contract check pass;
  do not rerun the full suite for this shortcut-only change. New-chord live routing remains unproved.
- User explicitly approved refresh and commit. Ran New-FeatureDashboard once:92/113 complete
  (81%),16 in progress, two blocked, three open. Independent marker counting matches;113 is
  the current checklist size, correcting its old114 header without adding/removing/promoting items.
	The one-run refresh approval is consumed. Committed reviewed source/tests/docs and three acceptance
  helpers locally as4df52f8, excluding instructions, graph/dependency JSON and all retained artifacts.
  No additional build/full-suite rerun is needed for this documentation-only follow-up. No push.
  Prior27 review/full-sweep/live receipts remain below; source28 is not installed/live-routed.

## Candidate27 reviewed, full sweep and scoped live Reader/shutdown acceptance pass

- Confirmed malformed explicit JSON escaped the sender's existing error filter because
  InvalidDataException is not covered by IOException. Added that narrow case, preserving exit1,
  bounded stderr, empty stdout, no delivery and no retry. Real-client tests cover malformed
  envelope, missing kind, unsupported version and EOF, followed by successful valid admission.
  An initial malformed test needed a newline to exercise parsing rather than EOF; framing was
  corrected in the test, not weakened in production.
- Final rerun reproduced AggregateException/ObjectDisposedException from net48 CancelIoEx in
  ExplicitReplyServer.Dispose. Owned server I/O now uses stream closure for cancellation without
  native token callbacks outliving its handle. Preserve actual lifetime/deadline tokens for the
  consumer; check cancellation before delivery and acknowledgement. No broad catch or hidden exit.
- Added64 real-pipe shutdown cases:16 each listening, reading an unfinished frame, holding a
  consumer and after acknowledgement. Verify bounded/idempotent shutdown, no unexpected consumer
  delivery and no operational error. A partial-frame test separately proves deadline disconnection
  without reaching the consumer. Existing held-consumer deadline still passes.
- Final isolated solution no-deploy and IDE VSIX project builds pass; only the pre-existing
  toolbar VSTHRD010 warning. Four routes explicit480/speech-worker110/native1,145/Reader320 total
  2,055 assertions; two extra explicit runs each pass480. No Test Explorer tests exist for this
  custom executable harness. Speech output is suppressed; no live27 runtime claim.
- Strict27 package verification passes697,714 bytes/eight entries/four payloads. Native DLL
  C8B45FB8AA5D1CB2946C9C520F52BE3C5FD5AB21C9DBB533D90A2758BD305100; Reader
  3EC91951533BB732FA13DEF550F9D0F5660AE680F536A9DDB387E4BD8B9E71B6.
	Frozen26 outputs are unchanged; installed26 was subsequently replaced only after separate approval.
  No dependency installation.
- Read-only18.13 public-contract research confirms ICopilotSession interaction subscriptions,
  initial replay semantics and GetSessionAsync proxy-only disposal. Hook OnAfterResponseEndsAsync
  is explicitly pre-final and may make the agent continue, so it is not completion authority.
  SDK streaming documentation concerns SDK-owned sessions, not verified attachment to VS chat.
  No live session getter/subscription/resume was invoked and no message content was read.
  Matching these contracts to the observed CopilotSdkSession remains unproved. Exact metadata
	lookups did not find that type in Core, UI.Core or UI. The VSIX assembly contains it, but the
  helper correctly refuses: Requested type is not public: Microsoft.VisualStudio.Conversations.
  Backends.CopilotSdk.CopilotSdkSession. Do not bypass that guard or infer an absent backend.
- The registered graph also lacks ExplicitReplyServer (symbol-not-found); used current source
  and left graph/dependency files untouched. Reviewed the three retained native fixture/Exp/OCR
	scripts read-only, with no new confirmed finding. The follow-up query also reports symbol not
  found for VsCopilotChatVoice.VisualStudio.ReadAloudCaptureStop; reviewed its current source.
- Completed the remaining scoped runtime/test/helper manual review. Checked capture-stop leases,
  microphone level/session fences, stable pane content/replacement and source/package wiring;
  read the remaining native pane/startup/shutdown, settings inheritance/enable/queue, controller,
  toolbar, input/capture/pill, reply policy/binding and harness registration test deltas. No further
  confirmed defect beyond the two27 corrections. Protected instruction/graph/dependency edits,
  historical dashboards and retained artifacts are excluded from this runtime review and untouched.
  This is manual source review, not a new independent audit, full suite or live capability proof.
- Public installed XML identifies CopilotDescriptors.CopilotService as the ICopilotService client
  proxy descriptor. That is a possible public broker entry point, not proof it supplies the active
  SDK-backed conversation. No private-type guard bypass, new provider, session ownership mutation,
  native message read or automatic capture was added. Keep replyFeed=false.
- User explicitly approved one60-route sweep including its isolated fixture helpers and a fresh
  report. The single native27-full-review90 run exits0:60 serial routes/16,284 assertions. No
  sweep retry. JSON independently reparses to60 unique positive records and the exact sum;
  session-local files\native27-review25-o90\offline.json hash
  724E7199D12107099350FA44F908A2CF7D359C4BBB7171571086A1D46A9C862C;
  full sweep.log is21,938 bytes. The parent receipt check needed direct ConvertFrom-Json array
  assignment under Windows PowerShell; that checker correction did not rerun or alter the suite.
- Final route receipts include explicit480/native1,145/playback232/settings690/toolbar86/
  capture-wiring426/backend446/input-wiring241/read-aloud75. Expected injected-failure diagnostics
  are preserved in the full log; do not describe the successful sweep as a zero-warning run.
  Offline accessibility83 and recovery-form25 do not prove live Narrator/TextPattern freshness.
- Post-sweep strict package check passes with the same four hashes recorded above. No runtime
  source or frozen build output was changed in this follow-up. Updated
  README/state/checklist and dates for the actual sweep and its two fixture helpers in SCRIPTS.
	No new reusable script, dashboard/count promotion, fixture delivery, commit, push or main install.
- After a read-only WhatIf preflight, the user separately approved one official27 Exp-only replacement.
  Uninstall52120/install13404/configuration43836 all exit0. All four installed hashes match in
  Extensions\vp2fsk53.ugp; seven shared preference hashes are unchanged after installation.
- Reopened private normal-audio27 under the standing lifecycle permission. Exact dedicated-log-owned
  Exp46084 is responsive with a window, runtime.xml exists and zero owned Reader workers remain.
	Seven shared and all three private settings/version hashes are unchanged after startup.
	Run directory files\native27-exp-o90; monitor stayed attached until owned exit.
  Startup-output reads were interrupted, not a launch failure; independent exact
	process/log/preference verification succeeded. Subsequently opened the repository solution from
  its exact recent-project button, selected the Chat tab and created one empty session after
  verifying that its input was absent and createNewThread was present. No reply, draft/Send or mic.
  Do not claim package zero-error/closed-log or live27 reply/shutdown acceptance from startup alone.
- The user approved one supplied-reply/Reader run, initially excluding chat Send/microphone. The
  empty chat exposed no native target. After a separate spoken Ready-only setup-permission question,
  the user said ok. Typed Reply only Ready. Do not use tools. without clipboard, independently
  verified exact TextPattern input, sent once and independently confirmed clearing. Fresh metadata
  then showed one trusted idle Observed target; replyFeed=false. No native response content feed.
- Ran Send-NativeReplyFixtures once: fixture acceptance27-reader-o90-once was Added once without
  autoplay. Actual NativeVoiceReader opened Stopped/Detailed, section1 of2, zero workers. Stopped
  Next paragraph reached section2 of2. One manual Play reached Speaking with worker45072; Pause
  showed Paused/Detailed. Selecting Concise showed Paused/Concise, section2 and saved Concise.
  The input-stamp guard stopped the combined block there; after a fresh quiet-input check, Detailed
  selection showed Paused/Detailed, section2 and saved Detailed. Do not infer the cause of the
  changed input stamp; the guard stopped input rather than ignoring it.
- Closed/reopened the Reader: Stopped/Detailed, section2 of2, zero workers/no autoplay. The second
  manual Play launched exact worker35944. Immediately before graceful owned Exp close, actual UI
  was Speaking/Detailed, section2. Exact Exp46084 and worker35944 both exit0. Closed runtime.xml
  has1,484 package entries/zero package errors, no surviving children. Seven shared and all three
  private global/solution/version hashes match their baselines; all four installed hashes match.
  The original attached monitor independently confirms exit0/seven shared hashes. UI indicator
  cleared. This accepts the bounded supplied-reply/paused-version/reopen/established-speech-shutdown
  run, not audible quality, all timing cases, TextPattern freshness/Narrator or native completion.
- Retired27 metadata: instance3261695b-1fe5-4361-b134-99cfe9d72f26;
  sessiond4a1ec71-4596-42ca-95d8-0996d40990d4; epoch8dea1991-b3f2-480a-bb15-ba6193e668b7;
  client Microsoft.VisualStudio.Copilot.Harness.Sdk. Fixture above is consumed; never resend it.
  All sweep/install/live-fixture/setup-Send one-run approvals are consumed. No manual user test is
  currently waiting. Next: remaining live accessibility checks and exact public native-backend
  subscription investigation without session takeover. Future launches should include the solution
  path; the lifecycle helper does not yet expose it. Automatic native completion stays unproved.
  No dashboard/count promotion, main-instance installation, commit or push.

## Historical26 startup-state shutdown accepted

- Against unchanged25, the dedicated STA late-start shutdown regression fails because cleanup
  still posts to a dead dispatcher. Candidate26 tracks outstanding startup tasks through repeated
  Stop, disposal and replacement; strong retirement awaits them and the raw worker retirement.
  Ordinary replacement startup remains independent of an obsolete ignored-cancellation launch.
- After a cancelled external launch returns, retire only its local session. When the dispatcher
  has shut down, invoke shutdown-safe cancellation directly; if shutdown aborts the cleanup post,
  the narrow cancellation fallback performs the same acknowledged retirement. No broad catch,
  false exit acknowledgement, in-process speech or ordinary off-dispatcher commands were added.
- Actual native adapter startup matrix covers24 cases: manual/automatic, pending launch/pending
  Speak acknowledgement, pre-disposed/live view, success/exception/refusal. Held cancellation
  keeps retirement pending; exact single disposal, no replay, callback removal and original
  failure/refusal propagation pass after dispatcher shutdown. Superseded-start controller race
  also passes without serializing normal replacement startup behind the obsolete launch.
- Seven targeted routes: native1,145/playback232/driver117/capture-stop75/automatic211/queue533/
  binding68 =2,381. Final IDE project build passes; isolated no-deploy build/test outputs are
  .n26-o88, temporary build directory .n26-t88. Strict package passes697,714 bytes/eight entries/
  four payloads. Native DLL14BCB0E5AEBA247BEAFF43B39782948DE0E9E7531BFE3AF646BEE6BC9D66BF97;
  the other three payload hashes are unchanged from25. No dependency installation.
- User approved one26 replacement. Official uninstall15556/install30084/configuration45712 each
  exited0; four installed hashes match in yqgi0dbq.5hi. The official installer took several minutes;
  it was monitored without interruption/retry. Old25 closed with monitor exit0, six log entries/
  zero errors and unchanged preferences. Private normal-audio26 Exp16312 reopened responsive,
  zero Reader workers, seven shared/three private hashes unchanged; main40292 remains responsive.
- User approved one controlled reply/live startup-shutdown attempt. Exact repository recent entry
  opened after a verified foreground fallback. New Chat used its actual createNewThread control.
  Empty Ask Copilot input was verified; literal Ready sample was independently read back twice
  before one Send, then draft empty and fresh native trusted/idle status were verified. No clipboard
	or UIA transcript polling. RETIRED instance8bcca666-a3aa-49da-9f00-3ef36c58329b,
  sessionf9ab417a-2cae-410f-8031-699348b56e3d/epoch55e24b7c-282e-43f5-ade9-a577ed94d565,
	clientMicrosoft.VisualStudio.Copilot.Harness.Sdk. Never reuse these identities.
- Single fixture attempt acceptance26-startup25-shutdown FAILED locally before delivery: omitted
  required ReplyBlock.kind causes InvalidDataException during ExplicitReplyProtocol.ParseRequest,
	before ExplicitReplyClient.DeliverAsync. No admission receipt or automatic retry at that point.
  After fresh explicit approval, corrected id/kind=paragraph/text blocks were Added once under
  that same fixture ID. It is now consumed/retired; never resend it.
- Ctrl+Alt+Shift+R opens the actual delivered Reader, Stopped/Detailed with zero workers. One
  manual Play yielded Starting with exact owned worker48912; Starting was rechecked immediately
  before graceful close request at2026-11-25T12:06:55.0001437Z. Exp16312 and worker48912 both
  exit0. Closed log533 package entries/zero errors; zero remaining children; seven shared plus
  three private global/solution/version hashes unchanged. Original startup monitor independently
  confirms Exp exit0/seven shared hashes. Main40292 responsive/untouched, UI indicators cleared.
- Accept this one live manual Starting-state shutdown, alongside24's established-speech shutdown
  and the offline24-case matrix. Live pending-launch versus pending-Speak subtype was not
  distinguished; do not infer every shutdown timing/failure permutation or automatic completion.
- Exp is CLOSED. Deployment and both fixture-run approvals are consumed. Fresh approval is
  required for every listed fixture/sweep/dashboard/deployment run; lifecycle permission remains
  standing. No manual listening blocker now. Next: inherited final scoped review and remaining
  planned live/capture/accessibility gates. Automatic authoritative native completion and
  TextPattern freshness/Narrator acceptance remain open; no UIA transcript polling workaround.
- README, controller/backend contract, native/playback regressions, manifest, state/design/summary/
  key-flows updated. No new reusable script, full sweep, dashboard/count promotion, commit, push or
  main installation. Preserve unrelated dirty instructions, graphs/dependencies and artifacts.

## Historical25 shortcuts installed and live-routed in private Exp

- User approved Ctrl+Alt+Shift+R for Reader and Ctrl+Alt+Shift+S for Settings. Added two single-step
  global VSCT bindings to the existing menu command IDs. No command handler, preview gate, speech,
  reply selection, saved preference or autoplay behavior changed. Ctrl+V remains untouched.
- Source version0.5.25. Isolated VS MSBuild no-deploy project build and IDE project build pass.
  Exact XML contract check verifies two unique existing command IDs, guidVSStd97 global scope,
  CONTROL ALT SHIFT modifiers, R/S keys and no chord. Actual-DLL native route passes941 assertions.
  Strict package guard passes697,202 bytes/eight entries/four payloads. Only pre-existing toolbar warning.
- User approved one25 Exp replacement/live verification. Official uninstall49996/install42768/
  configuration17664 each exited0; all four installed hashes match in dnwsqdeh.4bz. Native DLL
  02E633DA93A54D64948F04A71D6971CA3EEDE1843828B403E266F3F626670FA0; other payloads match24.
- Started private audible25 Exp46852 with native25-shortcuts25-monitor, repository opened from exact
  Recent entry. Ctrl+Alt+Shift+S opens the real SettingsView. Ctrl+Alt+Shift+R opens the exact existing
  Reader no-explicitly-delivered-reply informational notice. First transient-dialog read went stale;
  a bounded immediate discovery/read-back later verified full notice, not inferred click success.
  This is live routing proof, not populated Reader rendering. No fixture, draft, Send or speech.
- Settings reopened by its shortcut and left visible in the responsive normal-audio Exp. Main40292
  responds/untouched. Seven shared plus all three private scoped/version preference hashes unchanged;
  no owned Reader worker. UI indicators cleared; no screenshots created. Native metadata unqueried.
  Test-VsPackageActivity failed because the open runtime.xml is locked; no25 log-count/zero-error or
  shutdown acceptance claimed. Keep monitor attached; read closed log only after eventual owned exit.
- Next: remaining planned capture/accessibility/startup-in-flight shutdown gates and final inherited
  manual review. Shortcut routing is complete in this Exp; other profiles may have custom conflicts.
  No new replacement/fixture/sweep/dashboard approval is outstanding or implied by this run.
- README documents shortcuts, VS-only scope and custom-binding conflicts. No reusable script authored;
  the one-off inline assertions validate this exact command-table change. No commit/push/full sweep or
  dashboard generation. Preserve unrelated dirty instructions, graph/dependency files and outputs.

## Historical24 active shutdown acceptance

- New dedicated STA regression fails against unchanged23: held speech cleanup finishes after the
  dispatcher dies, leaving final native cleanup cancelled. Candidate24 disconnects policy/view state
  on its owning dispatcher first, then awaits exact external retirement without a final dispatcher post.
  Driver detachment preserves ReaderStopped=false and cannot enable replay or count as worker exit.
- Preserve the pending-Stop view after Speaker Off; include its exact retirement and already-disposed
  controller retirement. Separate raw worker cleanup from normal operational Error presentation so
  exceptions/negative acknowledgements fault owner retirement, including after dispatcher shutdown.
  Unexpected retiring-command errors are logged before any optional dispatcher status update.
- Final12-case matrix: manual/automatic/Speaker-Off-detached/pre-disposed view, each with late success,
  exception or negative acknowledgement, under DispatcherSynchronizationContext. Retirement stays
  incomplete until cancellation release; single-flight, one disposal, no replay/off-thread commands,
  callback removal and explicit original failure/refusal propagation pass. Existing stopped cases pass.
- Final isolated VS MSBuild no-deploy build and IDE workspace build pass. Seven targeted routes:
  native941/playback229/driver117/capture-stop75/automatic211/queue533/Reader-binding68 =2,174.
  Initial build's new VSTHRD109/003 diagnostics were corrected with the established documented
  dispatcher-only synchronous-entry suppression; only the pre-existing toolbar warning remains.
- Strict24 package guard passes697,202 bytes/eight entries/four payloads. Native DLL
  19CD686336B0EBC099208B956414FFF364C7A43C432B3862778B93F0B711B27D; Reader
  4650F38E38786092EF14160B1CFA52D70E32F3094C4C8011EF7EDADC8662C2F5. Other two payloads unchanged.
- User approved replacement/live testing. Closed only23 Exp42856: original monitor exit0/seven shared
  hashes unchanged; log7 package entries/zero errors. An initial direct-child query raced ordinary
  teardown; subsequent check shows zero, without killing a process. Main VS was never targeted.
- Official24 uninstall39512/install39448/configuration49480 each exited0. All four installed hashes
  match in hztss5db.mpo. Silent private Exp19136 started under native24-active25-monitor, no input/mic
  gates, Speaker Off. Its startup and final shared-seven checks pass.
- Ctrl+N was sent only after exact Exp input focus verification immediately before the key. Literal
  typing used no clipboard; initial read-back mismatch withheld Send. Two later independent reads
  matched the same25-character Ready sample; one immediate recheck then one Send, empty draft and
  trusted idle native identity were verified. No typing retry/clear or transcript-feed polling.
- Retired identity: instance29b6d50b-c080-498a-84cf-22a928e48249,
  session98f5af4d-fe03-44af-bb21-55fd9e991e9a/epoch70e5da51-5fa9-440f-9a07-077af920a114,
  clientMicrosoft.VisualStudio.Copilot.Harness.Sdk. Exactly one acceptance24-active25-shutdown fixture
  was Added; never resend it. Actual Reader command opened supplied Stopped/Detailed with zero workers;
  manual Play under Speaker Off reached Speaking. Exact owned worker18436 and Speaking were rechecked
  immediately before graceful close. Exp19136 exits0; worker18436 exits0; log721 entries/zero errors,
  no direct children, three unchanged private settings/version hashes. Both menu screenshots deleted.
  Monitor native24-active25-monitor and shutdown command completed; all handles/IDs are retired.
- User requested Reader/Settings shortcuts; the final approved single-step bindings and validation
  are recorded above. Leave the final normal-audio Exp open after approved live shortcut validation;
  do not make a redundant24 launch meanwhile. Startup-in-flight shutdown and authoritative
  automatic completion capture remain separate open gates; manual active shutdown is accepted.
- Changed this increment: NativeReplyPlayback, ReaderPlaybackController, NativeReaderView, shared
  ReplyPolicyDriver, manifest, native/playback/driver integration tests, README/state/design/summary/
  key-flows/checklist. No scripts authored, full sweep/dashboard generation, commit, push or main install.
  Checklist92/114 and historical dashboards87/114 stay unchanged. Preserve unrelated dirty artifacts.

## Historical23 stopped-reader shutdown acceptance and reopened audible Exp

- Dedicated STA actual-DLL regression fails against unchanged22 when retiring an idle owner immediately
  before dispatcher shutdown. Corrected23 completes final Stop/cleanup inline when already on its owning
  dispatcher with completed retirement; asynchronous retirement still awaits actual owned cleanup and
  propagates failures. No broad cancellation suppression or weakened worker-exit proof.
- Final regression covers no-view and attached stopped-view shutdown plus existing held-worker/single-
  flight retirement. The test fixture's dedicated STA cleanup skips only the main-dispatcher settling
  timer; ordinary disposal is unchanged. Earlier fixture cleanup mistakes were corrected; the stalled
  test command1838 was stopped. Final native route passes848. Playback229/driver113/capture-stop75
  also pass: four targeted routes/1,265 assertions. Isolated .n23-o85/.n23-t85 no-deploy and IDE builds pass.
- Strict23 package:695,666 bytes/eight entries/four matching payloads. Native DLL
  EF47EFBACC91D5F6EA2C6C4535EF5F039FF35CE863C4C01E281D097F162D7106; other payloads unchanged.
  Official Exp uninstall/install/configuration each exits0, installed four hashes match. Old audible22
  Exp48520 monitor confirms exit0/seven shared hashes unchanged; no children, closed log4 entries/zero
  errors. That run had no native playback owner and does not prove the shutdown correction.
- Private audible23 Exp50772 ran with SilentSpeech=false, no input/microphone gates, saved Speaker Off
  and seven protected hashes unchanged. Exact repository opened. Guarded sample insertion returned
  DraftChanged/verify-mismatch, MutationAttempted=true: independent TextPattern found7,953 characters,
  zero sample occurrences; input-only offline OCR corroborated unrelated visible text. The agent did
  not Send/clear/retry. User manually removed it and sent the short Ready sample, resolving setup.
  Do not attribute the paste failure to clipboard timing without evidence; helper reliability stays open.
- Fresh eligible native instanceb6c3cb35-9fe6-4903-9fb4-6ba70d7fcd62/session12d3b055-086a-4d65-914f-85c0e9cb0083/
  epoch3f59759a-052e-495e-ac68-3ccd67b123da/clientMicrosoft.VisualStudio.Copilot.Harness.Sdk was trusted,
  idle/writable/non-transcript, replyFeed=false. These IDs are now RETIRED. Exactly one controlled
  acceptance23-shutdown25-stopped fixture was Added; never resend it. Actual Reader command opened
  the supplied reply attached to its native owner, Stopped/Detailed. Five-second recheck remained
  Stopped with zero voice workers, both private Speaker=false and seven unchanged protected hashes.
- Only owned Exp50772 was closed gracefully. Original monitor confirms exit0/seven shared hashes
  unchanged; closed log1,025 package entries/zero errors, no direct children. No speech/listening was
  requested. Reader HWND0x39A10CE/main0x2904EC are retired. Cursor indicators are cleared. Main40292
  remains responsive; old40268 is absent, exit cause uninvestigated and it was never targeted.
- Menu UIA exposed incomplete labels/transient submenu handles. One known Escape reset, then fresh
  exact-caption screenshot/OCR coordinates reached Reader without re-admission. All owned screenshots
  were deleted; image-provider viewing was unavailable and no direct viewing is claimed. Reusable
  word geometry was retained by extending existing Read-ScreenshotText.ps1 with opt-in -WordBounds;
  default text/parameter order unchanged. Synthetic image verification passes exact text, words,
  six-property records and positive in-image rectangles; the fixture image is deleted. IDE build passes.
- Next: remaining planned capture/accessibility gates and scoped final review before any approved
  commit. Stopped-owner shutdown is accepted; active-worker dispatcher shutdown and automatic native
  completion capture are not. The old stackless22 log entry is not conclusively attributed. Keep
  broader release cleanup partial/checklist92/114; dashboards retain historical87/114. No manual action
  is currently needed for this check. No full sweep/dashboard generation/commit/push/main installation.
- Changed this increment: NativeReplyPlayback, manifest, native regressions, README/state/design/script
  index and the existing screenshot OCR helper. Protected unrelated graphs/instructions/artifacts remain.
- At the user's request, reopened private audible23 Exp42856. Startup monitor confirms responsive,
  private settings, SilentSpeech=false, CaptureInput=false and seven protected preference hashes.
  Fresh window lookup confirms repository/README open and foreground; current HWND0x2C18C8 is advisory.
  Monitor native23-reopen25-monitor remains attached. No new sample/admission/Send/input or speech was
  performed. Query fresh metadata before any future fixture; never reuse retired50772 identities.
- User confirms Settings Preview is audible in the reopened normal-audio Exp. This closes the separate
  Preview audibility check only; it is not automatic native reply capture or active-worker shutdown
  proof. Leave Speaker Off. No further manual action is currently needed for these completed checks.

## Historical22 silent live acceptance (all runtime IDs below retired)

- Previous Exp50984 disappeared overnight; its monitor is unavailable, exact exit code unknown.
  Closed log8 package entries/zero errors. Two main processes40292/40268 were not Exp and untouched.
- Fresh silent Exp47840's four installed hashes/startup/seven protected hashes pass. Opened exact
  recent repository, new session; guarded harmless61-character sample independently read back before
  one Send. Native instancea2c8586f-f2e7-4259-a847-dac6cda75104/sessionca451fc4-71fa-46c0-9bf5-b8cb357c58e3/
  epoch1e660382-12f2-488a-a071-1a08827cce30 is now RETIRED. Never reuse it or the three consumed
  acceptance22-resume25-retirement/immediate-a/immediate-b fixture IDs; each Added once.
- Live22 passes stale Settings Off vs actual persisted toolbar On, Volume-only save preserving On;
  native Stop/exact41844 exit; solution On -> no-solution/global Off -> solution On, passive no replay;
  Speaking immediate49064 -> exact exit -> Speaking41464; real rapid Off/On ->41464 exit -> Speaking26420;
  final Off ->26420 exit. Same-reply manual reopen remains Stopped five seconds/zero workers.
  Original Volume100/inherited queue and both private Speaker=false restored; seven shared hashes match.
  Initial UIA TogglePattern/click-pattern attempts changed only visuals, not actual Click intent;
  excluded from proof. Actual focused native Space plus persisted-state checks passed. Do not silently
  change production code for this automation artifact. Menu retry used one known Escape reset.
- Silent47840 graceful monitor exit0/seven unchanged hashes/no children. Closed log1,879 entries/one
  native playback TaskCanceledException (-2146233029), final package entry at shutdown06:05:05 UTC.
  Adjacent entries are ordinary metadata snapshots; no stack or proven cause. NativeReplyPlayback
  FinishDisposalAsync queues dispatcher cleanup and reports exceptions, but causal diagnosis remains
  unproved. Keep failure/cleanup release gate open; no zero-error claim or speculative suppression.
- User noted Preview inaudible: status actually Preview completed; run was intentionally silent.
  Restarted private audible48520 (SilentSpeech=false) with same isolated preferences, no mic/input gates,
  seven protected hashes and responsive startup. Opened exact repository from recent list; no new
	sample/fixture or speech. Its monitor later confirmed exit0/seven unchanged hashes; closed log4
  entries/zero errors and no children. User listening is not
  needed for the completed silent batch; normal audio restored, not freshly audibly confirmed.
- Current checklist92/114 complete,17 partial,two blocked,three open. Dashboards remain historical87.
  Next: narrow shutdown cancellation diagnosis/regression if warranted, remaining planned capture/
  accessibility gates and scoped final review before any approved commit. No full sweep/dashboard
  regeneration, commit, push or main installation. Exp lifecycle permission remains standing.

## Historical22 source validation and first startup (superseded runtime IDs below)

- Completed scoped manual review found stale Settings saves, Stop completing before exact owned
  worker retirement and cached runtime values across solution transitions. The first two failures
  reproduce against unchanged21. Candidate22 patches only edited fields, awaits exact retirement
  including abandoned startup, fences failed retirement/replay, and passively refreshes complete
  solution settings with explicit fail-closed availability. Speech/capture stay external.
- Final isolated .n22-o84/.n22-t84 VS MSBuild no-deploy build and final IDE build pass. Ten valid
  routes pass2,898: settings690/playback229/native838/automatic211/queue533/driver113/read-aloud75/
  worker110/binding68/reopen31. Exact read-aloud route is --input-read-aloud-probe <DLL>; an
  unsupported selector's default320 output is excluded. Initial session retirement now happens
  once even for cancelled startup; idle stop must not re-cancel. Production held-child tests require
  actual exit before Stop/replacement; retirement failure visibly blocks replay. No owned22 child
  remains. Only the existing toolbar warning; no repeated60-route sweep. Fresh seven-path protected
  hash comparison passes; main40292/new50984 respond. Retired21's final log/exit receipt
	is now verified:11,134 package entries/one retained error, not zero; exit0/no children.
- Strict22 package:696,178 bytes/eight entries/four matching payloads; native DLL
  DA6DF30CCE03B2BE7B19687AE605F53E8DA6B24C23DBBBE7AB06778CEA4A4375. Other three payloads
	unchanged from21. Official Exp uninstall/install/configuration each exits0; all four installed22
  hashes match. Seven shared hashes remain unchanged after deployment; frozen .n21 evidence untouched.
- Preserve21's accepted normal supplied-reply listening/stop/reopen checks below. Speaker and
  immediate-switch gates reopen for corrected live edge acceptance, including solution transition;
  checklist90/114 complete,19 partial,two blocked,three open. Dashboards remain historical87/114.
  No more user listening is requested now; automated checks are next after approved replacement.
- User now authorizes Exp lifecycle work without repeated permission prompts. Old41552 is closed;
  private silent22 startup reuses native19 settings/reader-version.txt under native22-exp-monitor.
	Startup is responsive with seven protected hashes unchanged, silent external speech and no input/
  microphone gates. Navigation is blocked before its first click: documented foreground helper and
  one restore/activate fallback both refuse. Authoritative diagnostics show local active session,
  not minimized, non-RDP; cause remains unknown. Cursor restored/session stopped. No prompt/fixture
  admitted. One manual activation can unblock the remaining agent-driven setup; no listening needed.
	The foreground-help card timed out without an answer; do not resend it automatically. Fresh
  read-back still shows50984 not foreground and both VS processes responsive. No further input.
  Next: fresh metadata and corrected automated edges after foreground is available. Never reuse
  consumed fixtures or retired tuples. Main40292 remains untouched/responsive. No commit/push/main
  installation/dashboard run. Microphone/input remain gated off. Native
  automatic completion/capture, live dictation and UIA TextPattern freshness/Narrator remain open.
- Changed in22: SettingsView, VoicePackage/VoiceRuntimeSettings, SpeechWorkerHost, native backend/
  controller, manifest; settings/playback/read-aloud/entrypoint regressions; README/state/summary/
  flows/design/checklist. No reusable new script was authored; existing helpers were reused.

## Historical retired0.5.21 acceptance and runtime identity (never reuse)

- Fresh approval covered one official replacement and one private launch. Old owned Exp16912
  closes gracefully; its exact monitor reports exit0/seven unchanged shared hashes, no children.
  Closed log9,849 package entries/one retained error. Installer uninstall/install/configuration
  each exits0; installed0.5.21 in Extensions\ydhw240i.ta1 independently matches all four hashes.
- New private audible Exp41552 launched via native21-exp-monitor into files\native21-exp-o83,
  reusing private19 settings/version paths and seven protected receipts. Responsive startup passes;
  current main HWND0x12C0B5C, instance080de587-78fb-4d9d-988c-28180ca129c4. Agent opened solution,
  Chat/new empty session and refreshed Settings to This solution; effective Speaker Off verified.
  Freshly approved guarded sample insertion succeeded, independent exact61-character read-back
  preceded one Send, and the draft emptied. Current sole trusted idle writable native target:
  session3e066b2a-5506-476b-aa75-2d35ad922a46, clientMicrosoft.VisualStudio.Copilot.Harness.Sdk,
  epoche4f847c8-1b4e-485f-84a6-65b8f218dcbe. Never reuse retired20 tuples.
- Freshly approved acceptance21-settings-enable was Added once with Speaker Off. Explicit
  Settings enable reached native Speaking at0.9 seconds, then eight seconds elapsed before
  agent-restored explicit Off. USER CONFIRMED audible start and stop. Saved This solution/toolbar
  Off and both private XML Speaker=false verify. Post-stop: no exposed native status/floating
  Reader and no direct owned Reader child. Same Reader reopen verifies Stopped twice five seconds
  apart, no autoplay; one failed menu lookup was corrected by one menu reset, without re-admission.
  Seven protected shared hashes unchanged after listening. Fixture ID/approval consumed.
  This closes supplied-reply Speaker/stop/reopen, not live fault injection, microphone interaction
  or automatic native completed-reply capture. Reader remains open Stopped; Exp/monitor stay alive.
- Bounded reviewbf9a67e7-cf2b-4cd4-9d78-2d156bc555c3 completed with three findings, corrected
  above. Before those edge gates reopened, the listening receipt yielded92/114 complete,17 partial,
  two blocked,three open. This is historical, not the current22 checklist count.
- Current activity-log helper cannot open runtime.xml while VS holds it (file-sharing IOException).
  No current zero-error/final-count claim; exact closed-log and exit receipt await an approved close.

- User requested continued autonomous work. Debugger follow-up verified installed Failed/
  ReaderTimeout persisted before/after explicit latest replay, command/view null and stopping
  task complete. A completed task was not used as Stop proof. Native adapter omitted the existing
  reset; the five-second Start budget was shorter than supported15-second worker bootstrap.
- Added driver ReaderStopped observation from correlated acknowledged Stop/completion; native
  explicit replay alone can reset Failed using that proof. Passive updates and unverified Stop
  cannot reset. Start now20 seconds (bootstrap15 + Speak/options5); controls remain5 seconds.
  Native recovery tests fail against untouched0.5.20; corrected native plus cold-start tests pass.
- Final isolated .n21-o83/.n21-t83 VS MSBuild no-deploy build and IDE build pass. Six targeted
  routes pass1,794 assertions: native838/automatic211/queue533/driver113/binding68/reopen31.
  Strict package guard0.5.21 passes684,914 bytes/four payload hashes; existing toolbar warning
  only. No repeated60-route sweep, source staging/commit, push or dashboard run.
  Initial validation used an incorrect driver switch and selected the default320-assertion
  route; it was not counted as driver proof. Final correct playback-driver route passes113.
- Runtime21 supplied-reply listening is accepted, with remaining broader gates above. Approvals
  for replacement/launch/sample/fixture are consumed; obtain fresh
  confirmation before any further listed mutating script run. Leave main40292 untouched. Shared
  graphs/instructions/retained .n19/.n20 and other artifacts remain untouched. Changed this increment:
  shared policy/driver, NativeReplyPlayback, manifest, native/policy/driver/binding regressions,
  README/state/summary/flows/design/checklist/script execution date.

## Historical candidate0.5.20 diagnosis and acceptance receipts (retired instance)

- Debugger investigation405156df-bd6e-4048-b3d1-4a6c1501ed4e verified live PIDs, metadata,
  installed DLL match and matching loaded symbols. One retained-fixture Settings Off-to-On
  reproduction reached effective On, but the ReportPlaybackFailure breakpoint did not hit
  within25.041 seconds and no new failure log entry appeared. Original exception Message,
  StackTrace and source remain unknown; no verified root cause or correction. Cleanup verified:
  Settings explicitly Off, sole diagnostic breakpoint removed, debugger detached, both VS
  processes alive and cursor stopped. Monitor untouched; no re-admission/source/build/deploy.

- User explicitly approved sending a harmless sample prompt rather than requiring manual text.
  First guarded insertion failed on foreground activation; exact TextPattern read-back confirmed
  the draft still empty. Supported foreground fallback plus guarded insertion then succeeded;
  independent exact read-back preceded one Send. Post-send draft is empty. Sample requested only
  Ready, no tools/files. Target is now Observed/trusted/idle/writable/non-transcript:
  session47276bc4-9814-4948-bd1a-3718abc9566e, clientMicrosoft.VisualStudio.Copilot.Harness.Sdk,
  epochcd89f1a3-57b7-4b13-b26d-57183fc37153. Empty-chat target absence was resolved by the prompt;
  this still does not prove native completed-reply capture.
- Effective Speaker Off verified before fresh acceptance20-settings-enable admission: Added
  through the real installed producer/helper, with fresh pinned metadata. This ID is consumed;
  do not resend it. Agent then explicitly enabled Settings for the replay/active-stop check.
  No Speaking status was observed within20 seconds; the intended eight-second speaking interval
  was therefore not exercised. Explicit Off restored; toolbar Off and Saved to This solution
  verified. No audible pass or active-stop pass claimed.
- Content-free running log now has364 package entries/one error: Native reply playback failed:
  System.InvalidOperationException (-2146233079). Current origin/epoch remains eligible and
  unchanged. Investigate this runtime failure before another listening request. Do not re-admit
  the fixture or reuse UIA transcript polling as a completion feed. No source/build/deployment
  changes were made in this resumed test. Main installation/push remain prohibited.

- Resumed2026-11-24: old PID41368 is gone; its prior monitor is unavailable in this tool
  session, so exact exit/post-exit receipt was not recovered. Freshly approved private launch
  PID16912 passes responsive startup/seven protected hashes; monitor native20-resume24-monitor
  remains attached. Current main HWND0x8417CA, instance1aa58cad-17f5-452b-91f6-828bd7bd390e.
- Root cause of the prior Off/On mismatch confirmed from isolated XML: Global speaker=false,
  Solution speaker=true. The higher-priority solution override masked Global Off. No runtime
  correction was needed for that mismatch. Settings restored before solution load also initially
  showed This solution unavailable; invoking its actual View/Other Windows Settings command
  refreshed context. Solution scope was selected and explicitly saved Off; both private XML
  Speaker values and exposed toolbar now verify Off.
- Agent opened the repository solution and Chat using UI skills, without draft changes/Send.
  An existing history session and then an empty new session expose zero metadata targets;
  the empty session does expose the supported toolbar. No supplied fixture was admitted and
  no listening pass is claimed. Need a supported live conversation before the final fixture.
  Do not infer an eligible native origin from toolbar visibility or bypass strict admission.

- User ended manual testing for today. No more test replies or speech admissions; resume only
  after resolving the setup blocker without another repeated uncheck/ready loop. UI/state and
  source diagnosis can be agent-driven; actual listening still requires user confirmation.
- Settled read-back: Settings checkbox explicitly Off, status "Saved to Global defaults.",
  but effective toolbar Speaker still On. Scope masking, persistence/publication or another
  cause is not yet established. No0.5.20 replay fixture was admitted; acceptance20-settings-enable
  remains unused. Do not count the corrected enable/active-stop check as passed.
- Two attempts to open the scope selector, including the documented foreground helper,
  failed with foreground-activation-failed before scope selection. Stop input retries;
  no temporary-window scope selection was verified. Cursor restored in both finally blocks.
  Inspect scope precedence/private Speaker fields and callbacks read-only before asking for
  further testing. Keep the three queue-policy/focus/manual-Play passes; do not repeat them.
- Owned Exp was not closed; native20-exp-monitor remains its lifecycle monitor. Revalidate
  PID/HWND and metadata before reuse; if it exits, retrieve that same monitor's exit/hash
  receipt. No additional build, sweep, dashboard run, deployment, commit or push occurred.

- Manual blocker found: user explicitly enabled Settings, but effective Speaker On left Reader
  Stopped. Fresh metadata remains sole/current/trusted/idle with the same origin/epoch. Source
  confirms Settings only called passive UpdateRuntimeSettings; toolbar alone requested latest
  replay. Do not count that check as passed or retry the installed0.5.19 unchanged.
- Source0.5.20 adds a post-successful-save explicit effective Off-to-On event to the existing
  guarded latest-replay path. Passive refresh/inheritance, masked On, failed saves and disposal
  remain non-replaying; constructor/SaveAsync() compatibility retained. Actual-DLL Settings
	regressions added. Agent39a40557-4d8a-4534-86aa-9f60563c2e0e completed isolated .n20-o82/
  .n20-t82 build, settings641/native824 (1,465 assertions) and strict684,402-byte package guard.
  IDE build passes; only the existing toolbar warning remains.
- Freshly approved official0.5.20 Exp replacement: uninstall/install/configuration each exit0;
  installed identity/all four payload hashes match in Extensions\hj3qd2mf.rzt. Old owned
  Exp44216 closes exit0, no children, seven unchanged shared hashes. Closed log10,623 package
  entries/one TaskCanceledException native-playback diagnostic; do not claim zero errors.
- User asked to consolidate slow operations into scripts. Added/indexed Start-IsolatedExp.ps1;
  parse/relative-path refusal pass and actual approved private launch41368 is responsive, with
  seven unchanged protected hashes and no mic/input gates. Monitor native20-exp-monitor remains
  attached until this owned process exits. Private settings/version paths reuse native19-exp-o81
  to preserve choices. Startup HWND0x1130ECE was replaced; current observed start window
  0x121A8A is advisory. Never reuse stale handles/old metadata tuples.
- Fresh instance8d4aea59-2eb7-40c6-a4f2-e0da31e7fc14 now exposes one trusted/idle/writable
  non-transcript chat after user setup. Current main HWND0x2A1836; new epoch
  d84fc50a-ebf3-4c88-85df-f693c2f010fe, retained sessioncbdff3af-015c-4096-9255-2df0d1a75a81.
  Remembered effective Speaker On is verified after private restart. The supplied inbox is
  new/empty: first explicitly turn Off, admit a fresh silent fixture, then test Settings On
  latest replay and active Off stop/hide. Revalidate before admission. No main install, push
  or repeated full sweep.

## Consolidated native Speaker/queue/reopen increment0.5.19

- New native dispatcher adapter reuses internal bounded policy/driver, canonical inbox references,
  actual controller state/Stop retirement, capture suppression, scoped toolbar/settings and
  non-activating presentation. Explicit arrivals remain caller-supplied, not native completion proof.
- Consolidated review found four defects plus one manual-Speaker-Off follow-up; all corrected
  and source closure complete. Corrected isolated MSBuild/package guard pass (683,378 bytes).
	Seven affected routes pass1,781 assertions; corrected actual-DLL native route passes824,
  eight affected routes total2,605. SDK-transitive resolver/nonpublic reflection fixture issues
	are fixed. The one final60-route sweep completed exit0 with15,515 assertions; agent
  83e120f1-31d9-4647-8298-bfdab4435b4c retrieved its original execution. Root independently
  verified60 report records and the15,515 assertion sum in native19-final-sweep.json. No
  separate full-output log was captured; optional-callback/stale-recording and recovered
  speech-starvation diagnostics were reported. Do not start a duplicate sweep.
- User approves consolidated implementation, targeted tests as needed and one final suite/review.
	Earlier Exp package was installed before review fixes. User freshly approved corrected
  replacement: official uninstall/install/configuration eachexit0, all four payload hashes match,
  seven shared hashes unchanged. Private audible Exp44216 launched with no mic/input/insertion
	gates. User selected a live conversation; metadata now exposes one eligible observed target.
  Revalidate instance/session/client/epoch before each supplied admission. Monitor shell
  native19-exp-monitor owns this exact process and post-exit hashes.
  Fresh confirmation is required before another listed replacement-script run. No main install/push.
- User-requested dashboard refresh at23:09 ran once and verified checklist/Markdown parity:
  87/114 complete,22 in progress,two blocked,three open. Rows now distinguish concrete native
  wiring/offline proof from pending live acceptance; no acceptance row was marked complete.
- Live supplied-reply acceptance: Speaker On; Alpha Added and native Speaking/Detailed.
  User completed audible/paused-version/section-two/close checks without reporting a failure.
  Beta Added for reopening; initial focus test was inconclusive because the textbox had not
  already been focused. With Reader closed and the Exp textbox focused, fresh Gamma Added
  without agent activation/input; native status Speaking -> Finished/Detailed. User explicitly
  confirms continued typing and retained textbox focus. Do not resend an admitted fixture.
  Three-policy queue and remaining Speaker/stop/reopen acceptance are next. Supplied completed
  flags and playback do not establish an automatic native completed-reply feed.
- User selected Finish current, then latest; fresh A/B/C each Added with fresh metadata and
  pinned origin. Initial status lookup found no exposed Reader yet; later status Finished/
	Detailed. User did not follow that run: audible order unconfirmed, not failed. Fresh approved
  numbered retest admitted1/2/3 through the saved helper with fresh metadata and pinned origin;
	status Finished/Detailed. User explicitly confirms ONE finished -> THREE; TWO did not play.
  Finish current, then latest passes live supplied-reply acceptance. Switch immediately and
  read-every-reply checks are next. Chat TTS did not overlap playback; order is user-confirmed,
  not inferred from Finished.
  Saved the reusable content-free Send-NativeReplyFixtures.ps1 helper and indexed it for
  remaining approved queue checks. No dashboard regeneration or additional sweep was run.
- Approved Switch immediately retest: three fresh numbered fixtures Added through the helper;
	status Finished/Detailed. User confirms ONE and TWO were cut short just after starting and
	THREE played. Immediate switching passes this supplied-reply check. The user-proposed
  longer-running check also passes: three fresh fixtures Added with eight-second waits between
	admissions, status Finished/Detailed, and user confirms it worked. Read every reply in order
  also passes: three fresh fixtures Added, status Finished/Detailed, and user confirms complete
  sequential reading. Remaining Speaker/stop/reopen checks are next.
- Effective Speaker Off verified before/after one fresh manual-Play fixture returned Added.
	User confirms all three checks pass: manual opening stayed stopped, explicit Play worked
  while automatic Off, and Stop/close/reopen stayed stopped. Next: explicitly enable Speaker
  to replay the retained latest fixture, then turn it Off during speech and verify stop/hide.
  Settings checkbox is tri-state On/Off/inherit; source verifies inherited values are shown
  dimmed, not a third playback mode.
- Closed four checklist rows: supplied-reply automatic reopen/focus and all three queue policies.
  Current checklist91/114 complete (80%),18 partial,two blocked,three open. Generated dashboards
  still show the approved23:09 snapshot87/114; obtain fresh approval before the next generator
  run. Native automatic completed-reply capture remains unproved.
- Current speech mode: user explicitly enabled TTS in this chat and requested no solution-name
  prefix; push remains off. Do not inherit either mode into a new chat.

## Prior verified ingress and microphone-level foundation

- Separate Debug/Exp/native-preview explicit inbox and external Reader stdin sender use bounded framing, kernel peer verification, pre-content actual-instance greeting, native trust/idle/epoch recapture and bounded immutable catalogs. Metadata remains content-free/replyFeed=false; completed is asserted by the producer, not proved by a native event.
- Manual opening awaits Stop, rechecks origin/selection/operation, and retains the same reply's view/position without autoplay. External amplitude uses the pill's measured source with negotiated bounded/coalesced telemetry and peer/session/generation/Listening fences. No in-IDE capture or PCM transfer; live Mic/pill appearance is unverified.
- 0.5.17 real ingress returned Added/Duplicate, but VS retained the disposed prepared pane root. Corrected0.5.18 retains a non-focusable stretching ContentControl root and swaps its child; hiding/disposal use current NativeView. Existing lifecycle/operation fences remain.

## Verified candidate0.5.18

- Isolated no-deploy Visual Studio MSBuild Rebuild and IDE build pass. Native635/explicit116/metadata136 pass887 targeted assertions. The approved full sweep passes60 serial routes/15,036 assertions, confirmed against its saved report. Only unchanged toolbar VSTHRD010 remains.
- Strict package:622,420 bytes, eight entries/four matching runtime hashes, forbidden references and manifest60/80/97. Official Exp uninstall/install/configuration all exit0; installed identity/version/four hashes match.
- Sole actual Observed/trusted/idle/writable/non-transcript target: Added then Duplicate. The existing prepared Reader stays unchanged until manual opening, which displays the supplied three-section reply with truthful header and Stopped/Detailed state.
- Concise saves privately and pauses; navigation reaches section2. Dismissal stops by the existing HideAsync->StopAsync contract; manual reopen preserves Concise/section2 without autoplay. Both switches while already Paused retain section2 and remain Paused, saving each choice. Final isolated choice is Detailed; no speech worker starts.
- UIA TextPattern reports old Detailed text after the Concise document swap. Installed offline Windows OCR verifies actual cropped Concise paragraphs and freshly bounded Detailed section2 rendering. The new parameterized read-only Read-ScreenshotText.ps1 passes parsing, positive OCR and uninstalled-language refusal; no dependencies/models/downloads added. Three owned screenshots and the temporary UI tree are deleted. OCR does not prove Narrator/text-pattern freshness or visual contrast.
- Owned Exp PID30196 closes gracefully; its monitor reports exact exit0. Closed log:14 package entries/zero errors. No owned process/children; seven unchanged shared preference hashes. No agent prompt, microphone, insertion, clipboard mutation or Send. UI indicator stopped.
- Session receipts: wire18-sweep.json, exp-wire18-runtime.xml, exp-wire18-shared-settings-before.csv and private exp-wire18 settings/preference. Metadata IDs are stale after exit; never reuse them.
- Earlier0.5.17 remains separate:60 routes/15,033 assertions,621,908-byte package, exit0/no owned children,17 entries/two deliberate malformed-envelope errors and seven unchanged shared hashes.

## Remaining work and limits

- Final approved dashboard refresh succeeds:87/114 complete (76%),22 in progress/two blocked/three open; not a testing-completion percentage. That one-run approval is consumed; do not rerun without fresh approval.
- Automatic native capture, complete live Speaker/queue/reopen acceptance, live Copilot reply-version correlation and originating-draft/microphone/unplug checks remain incomplete or default-off. Concrete native wiring now exists in source; Gamma confirms supplied-reply typing-focus preservation, not native completion/capture.
- TextPattern freshness/Narrator, visual contrast, multiple DPI/system High Contrast and recovery-window keyboard reachability remain open. Atomic native insertion is unsupported; best-effort UIA cannot remove focus/edit races and uncertain mutation is never retried.
- Final scoped manual commit/release review remains. No candidate staging/commit/push yet. Skills v31 were already committed locally as783b2f6 in their own repository. Push notifications are now off; TTS remains on in this chat.
- Changed: explicit shared protocol/transport/inbox; Reader sender/entry; VS native delivery/presentation/package/toolbar/frontend/project links/manifest; input-level IPC/server; regression fixtures/routes; README/summary/flows/decisions/checklist/state/dashboard/script index and the read-only OCR helper.
- Graph lookup friction: earlier caller query failed with a duplicate SpeechOptionsSnapshot key; later dismissal lookup had no matching symbol. Exact source verifies dismissal. No graph/toolkit repair attempted.
