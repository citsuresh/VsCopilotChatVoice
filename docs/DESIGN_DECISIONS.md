# Design decisions

Append-only dated log. Supersede a decision with a new entry rather than rewriting history.

## 2026-12-03 - Carry append mutation certainty explicitly

- **Decision:** `DraftInsertResult` carries whether the append operation reached the mutation boundary. Only a failed result marked as confirmed no-write may enter the bounded automatic retry path; an attempted failed result is retained as `InsertUncertain` and is reconciled without blind retry.
- **Rationale:** Inferring certainty from the status string alone can classify a failed write or failed read-back as safe, allowing a duplicate transcript. A single explicit boolean preserves the existing policy and recovery flow without adding another orchestration layer.

## 2026-12-03 - Remove the legacy reader fallback

- **Decision:** Delete the legacy `ReaderToolWindowControl` Speak/Cancel/sample surface and make `ReaderToolWindow` native-reader-only. A disabled preview gate now fails explicitly instead of showing the old prototype UI.
- **Rationale:** The old fallback made a correctly installed package appear to be using stale reader code and exposed prepared sample content unrelated to the current native reader. Keeping two presentation paths also made Exp validation ambiguous.
- **Boundary:** The external Reader executable remains because it is the speech worker used by the native reader; it is not the removed Tool Window prototype.

## 2026-12-04 - Retry safe insertion failures before recovery

- **Decision:** The initial insertion completion performs at most two asynchronous retries, with a short delay, only when recovery reports no possible draft mutation and the refusal or commit notice reason is a transient pre-mutation failure. This includes policy-level `InsertFailed` and `TargetBusy` outcomes because the guarded policy contract confirms those outcomes did not mutate the draft. Recovery is presented only after those attempts fail.
- **Rationale:** A transient worker, element or observation failure should not force the user to recover manually when the composer was never changed. The mutation uncertainty flags remain authoritative; writes, uncertain read-back and changed identity/draft states are never retried automatically.
- **Decision:** A successful automatic retry uses the same session success transition as a successful manual retry, clearing retained recovery and hiding the recovery surface. The manual recovery form closes when the refreshed presentation contains no recovery actions, which is the confirmed-insertion state.
- **Decision:** The external controller writes content-free insertion retry decisions and results to a per-owner temporary trace file, alongside stderr, so live Exp failures can be distinguished from ineligible retries without recording transcript text.
- **Decision:** Confirmed pre-write failures no longer retain a recovery dialog after the bounded automatic retry budget. The dialog remains only when the guarded result says a write or read-back may have mutated the draft, preserving the no-duplicate safeguard.
- **Decision:** An uncertain result is first reconciled by rereading the same bound composer and comparing the guarded expected post-insert draft. A confirmed match is treated as already inserted and closes recovery; an unavailable or mismatched read never triggers another write automatically.
- **Decision:** Insert-only operations do not inspect dynamic Send/Stop/Cancel controls. Button discovery remains enabled only when Send after insertion is explicitly authorized, because those controls are unrelated to writing the composer and can make UIA observation time out while the visible textbox remains unchanged.
- **Decision:** The recovery dialog is manually positioned near the lower-right of the originating Visual Studio window and clamped to that monitor's work area; it falls back to centered placement when the target rectangle is unavailable.
- **Rationale:** The recovery action is about the chat composer, so default screen-centered placement is unnecessarily distant from the input the user is trying to repair.

## 2026-12-04 - Bound recovery retry and scope UIA to the composer

- **Decision:** Recovery retry is asynchronous, bounded to 15 seconds, cancellable, and guarded by an attempt identity that must still be current immediately before mutation. The recovery surface always receives a terminal result so its buttons/status can be restored.
- **Rationale:** Per-operation UIA timeouts do not stop a System.Windows.Automation call that has already entered a poisoned STA worker. Waiting synchronously on the WinForms thread can therefore leave “Trying to insert again...” indefinitely, and a late worker result must never mutate a superseded draft.
- **Decision:** Insertion-only retry UIA searches identify the composer input and do not traverse the dynamic results pane for Send/Stop/Cancel controls. Button discovery remains scoped to the composer ancestor only when send-state observation is explicitly required.
- **Rationale:** Recording/transcription/insertion do not depend on the response ListView. Removing that coupling avoids blocking on a changing results tree while preserving the existing guarded send path.
- **Alternative:** Increase UIA operation timeouts or blindly repeat the broad search; rejected because neither bounds a stuck call nor prevents stale late mutation.

## 2026-12-02 - Reconcile recreated chat observations during recovery retry

- **Decision:** Recovery retry may accept a new observation epoch and revision only when the VS instance, chat window, owner process, session ID and client ID are unchanged. The fresh target is still resolved and the UIA provider rechecks the current draft and mutation boundary before writing.
- **Rationale:** Copilot Chat can recreate its passive observation while the visible conversation remains the same, which previously caused `SameOrigin` to reject a valid retry. Session/window identity and the live UIA guards preserve protection against rebinding to another conversation or overwriting a changed target during the retry.
- **Alternative:** Require the original observation epoch and revision; rejected because it fails when the visible chat is rebound without changing the conversation.

## 2026-11-20 - Independent repository and process boundary

- **Decision:** Keep the VSIX, bundled reader/toolkit and eventual companion skill in this
  repository. Keep speech and reader execution outside `devenv.exe`; VoiceType remains a
  separate optional microphone backend.
- **Rationale:** Read-aloud must work without installing a transcription engine, while IDE
  integration stays small and speech lifetime remains outside the IDE.
- **Alternative:** Extend the VoiceType solution or copy its engine/models; rejected in favor
  of an independently installable product. No engine/model or external extension source copied.

## 2026-11-20 - Preserve the audited reader during migration

- **Decision:** Migrate the reader and executable regression harness without behavioral
  changes; retain the prototype namespace, labels, palette and existing preference location.
- **Rationale:** Preserve the tested navigation, highlighting, ownership and restart behavior
  before introducing production integration and theming.
- **Alternative:** Rebrand/refactor during the scaffold; deferred to keep migration reviewable.

## 2026-11-20 - Reading mode is immediately persistent

- **Decision:** Save Concise/Detailed selection immediately with atomic replacement and
  restore it before auto-play. Missing preference defaults to Detailed. Missing Concise
  content displays Detailed with a warning without overwriting a saved Concise choice.
- **Rationale:** The next reply/process restart must use the chosen mode. Switching the
  current reply maps by section ID and pauses rather than unexpectedly restarting speech.
  Preference failures remain visible; tests inject isolated paths.
- **Alternative:** Save only on exit or silently replace unavailable Concise; rejected because
  crashes or incomplete reply variants would lose intent.

## 2026-11-20 - Explicit Exp-only installation and load verification

- **Decision:** Leave build-time deployment disabled. Use the official installer with
  `/rootSuffix:Exp`, wait for the post-install `/RootSuffix Exp /UpdateConfiguration`,
  then verify the package's initialization message in a fresh launch activity log.
- **Rationale:** SDK deployment copied files but failed enablement with VSSDK1031. The
  installer plus post-install refresh succeeded and actual package initialization was observed.
  File presence, registry probes or installer exit status alone do not prove package loading.
- **Alternative:** Continue relying on SDK copying, manually patch registration or reset the
  experimental hive; not used. CopilotUsageMeter supplied a conceptual deployment precedent.
  No normal-instance installation until Exp testing passes and the user explicitly approves.

## 2026-11-20 - Approved toolbar and reader lifecycle (not implemented)

- **Decision:** Target `Mic | Speaker toggle | Settings | Customize AI` below the chat input.
  Speaker remembers automatic read-aloud: on shows/restores and allows new-reply speech;
  off hides, stops speech and suppresses automatic opening without discarding the latest reply.
  Minimize and X hide temporarily, retaining reply/position and Speaker state.
- **Rationale:** Distinguish disabling automatic speech from temporarily dismissing the reader.
  Settings must synchronize the toggle and reading mode and offer isolated voice/rate/volume,
  Preview and Reset without changing Windows settings.
- **Alternatives:** A separate automatic-opening button or X terminating the production
  reader; not selected. The current prototype still closes on X; theme/bridge/settings are pending.

## 2026-11-20 - Explicit companion delivery, not an assumed chat event

- **Decision:** Plan a local VS-instance-specific command bridge/toolkit and explicitly
  installed companion skill. Do not describe a skill as an automatic response subscription.
- **Rationale:** Toolbar insertion uses unsupported internal WPF surfaces unless a supported
  API is established; automatic response capture likewise needs a verified mechanism.
- **Alternative:** Assume a VSIX installs a skill or exposes a public Copilot response hook;
  unsupported and not implemented.

## 2026-11-20 - Disabled, conservative toolbar shell before backend activation

- **Decision:** Add Mic, an unchecked Speaker toggle and Settings immediately before the
  internal Copilot tool picker only when bounded discovery finds a unique visible picker and
  a horizontal StackPanel through single-child wrappers. Keep all three disabled with explicit
  unavailable-state accessibility/tooltips and dynamic VS resource references. Dispose only
  owned controls/timer subscriptions; rediscover after visibility, layout or lifetime changes.
- **Rationale:** Establish the approved in-chat location without implying working dictation,
  saved automatic state or settings. An unsupported layout must be reported, not restructured.
- **Alternatives:** Main IDE toolbar, arbitrary Grid surgery, clickable no-op controls or a
  second Speaker preference; not used. Keep speech and settings work in later phases.
- **Validation:** Reuse the existing executable harness with optional reflection-based toolbar
  checks against the actual VSIX assembly; no new test framework/project or reader behavior
  change. Synthetic WPF results do not establish native Copilot runtime/theme compatibility.

## 2026-11-20 - Grouped native toolbar icons, not dialog buttons

- **Decision:** At the user's request, use compact flat toolbar button/toggle styles with a
  single subtle, rounded, VS-resource-bound border around Mic, Speaker and Settings. Set
  explicit zero minimum sizes so theme defaults cannot expand individual 28-DIP icon buttons.
- **Rationale:** Live Exp inspection and the screenshot showed dialog-style minimums expanding
  Mic/Settings to 112 physical pixels while Speaker occupied 42 at the observed DPI. Grouping
  communicates ownership without three separate dialog-button rectangles.
- **Alternative:** Keep dialog styles or add a new custom control template; rejected in favor
  of existing WPF toolbar resources, dynamic VS border color and system disabled-text color.

## 2026-11-20 - Companion policy source belongs in the skills repository

- **Decision:** Maintain `vs-copilot-chat-voice` in Visual-Studio-Copilot-Skills, separate from
  the application. This supersedes the initial repository-boundary entry's co-location of
  the eventual companion skill; VSIX/reader/toolkit implementation remains in this repository.
- **Rationale:** Reuse the skills repository's discovery, generated index, reviewed update and
  explicit installation workflow without treating application installation as skill activation.
- **Alternative:** Bundle/copy skill source or speech helpers into the VSIX; not used.

## 2026-11-20 - Tighten the group border without shrinking glyphs

- **Decision:** Reduce the group outer height from its original 34-DIP nominal size to an
  explicit 24 DIPs, remove vertical group padding, and use 28-by-22-DIP buttons while keeping
  14-DIP glyphs, horizontal spacing, border weight and corner radius unchanged.
- **Rationale:** The user approved the flat icons but observed that their shared border was
  taller than neighboring control borders. Explicit outer height also prevents DPI-rounded
  border thickness from growing an auto-sized group beyond the measured target.
- **Alternative:** Shrink icon glyphs or merely remove vertical padding; neither addresses
  the requested border alignment while preserving the approved icon appearance as directly.

## 2026-11-20 - Native reader presentation with external audio execution (planned)

- **Decision:** Replace the planned standalone production overlay with a native VS Tool Window,
  floating on first use and thereafter following VS-managed docking/pinning/layout. Keep speech,
  microphone capture and transcription outside devenv.exe. Selectively reuse VoiceType capture,
  transcription and pill code in an extension-owned host; manually provision external Whisper
  engine/models or Browse existing paths, with no model downloads through extension or skill.
- **Rationale:** Native tool-window behavior meets the user's positioning/docking request without
  reimplementing the VS window manager. Audio remains isolated; mic functionality does not require
  the standalone VoiceType app or companion skill. Preserve existing reader CLI/tests during reuse.
- **Supersedes:** The initial entirely external production-reader UI and optional VoiceType-app
  discovery direction, not the current prototype implementation. See IMPLEMENTATION_PLAN.md;
  its decomposition must be confirmed before production code changes.

## 2026-11-20 - Explicit recording gestures, cancellation and recovery (planned)

- **Decision:** Hold-to-talk defaults to release-on-Mic auto-send eligibility and release-outside
  insert-only review; toggle mode follows the auto-send setting. Optional Chat-scoped solitary
  Right Ctrl requests capture immediately, invalidating tentative Ctrl-combination gestures.
  Esc cancels recording/transcription and invalidates late callbacks. Never overwrite changed
  drafts, auto-send existing combined drafts, or route to arbitrary foreground controls.
- **Rationale:** Preserve fast dictation with an intentional review gesture and safe shortcut
  handling. Single-owner capture across instances prevents conflicting depressed mic states.
- **Recovery:** Completed text for an unreachable originating chat is copied to the clipboard
  with truthful pill confirmation; failed copying retains explicit recovery. Incomplete/cancelled
  text never enters the draft. Error/fallback pills last at least 10 seconds, acknowledgements
  3 seconds, active status until resolved; persistent setup failures retain accessible badges.

## 2026-11-20 - Scoped personal settings and separate reply navigation (planned)

- **Decision:** Global defaults < solution overrides < temporary VS-window overrides, selected
  at the top of Settings. Durable personal settings are app-local rather than repo files;
  same-solution instances can use distinct temporary voices. Native VS persists layout separately.
- **Rationale:** Support simultaneous agents without forcing team-shared preferences or a complex
  profile system. Inheritance is explicit; updates must not overwrite other scopes or trigger audio.
- **Reader:** Capture replies separately with paired versions, labelled reply navigation distinct
  from sentence/paragraph arrows, and configurable new-reply queue handling. Theme-based colors
  allow personal overrides; High Contrast wins. Exact chat-scroll matching is optional/experimental
  and will be dropped if unreliable. Unsettled working defaults are identified in the draft plan.

## 2026-11-21 - Bounded read-only chat contract discovery before mutation

- **Decision:** Keep the Debug/Exp/launch-gated probe read-only and follow only observed binding
  paths. Resolve public properties from the nearest declaring type, preserve private-getter
  refusal, and report reflection ambiguity per connection without terminating the listener.
- **Rationale:** Live Copilot bindings expose typed session identity and observable chat events;
  accessibility titles/runtime IDs do not prove identity. The inherited-property regression
  first failed on the unfixed DLL, then passed alongside actual IPC recovery after the fix.
- **Alternatives:** Do not guess IDs, stringify arbitrary objects, read unrelated content, or
  enable insertion/send before identity, draft and state contracts are verified. Unsupported
  contracts remain explicit capability gaps rather than success-shaped fallbacks.

## 2026-11-21 - Passive native state observations before command guards

- **Decision:** Count Prompt notifications without reading draft content; associate them with a
  fresh observation epoch and one exact native root. Subscribe to observed trust/responding
  streams, leaving unavailable values null. Replacement, hiding, unloading or ended feeds
  invalidate observations. Keep IPC inspect-only until native behavior and atomic guards pass.
- **Rationale:** Text equality cannot detect an ABA edit, and absent readiness cannot safely
  imply trusted/idle. Subscription lifetime and late callbacks need separate regression checks.
- **Alternatives:** Foreground paste, guessed readiness, and treating observation as permission
  to send remain rejected. Isolate VS-only cleanup scheduling from standalone IPC test execution.
- **Native limitation:** Public installed metadata shows the composer does not notify property
  changes. Expose missing input-replacement notifications explicitly; do not treat synthetic
  notification fixtures as proof of native coverage or enable mutation on that assumption.

## 2026-11-21 - Terminal observation cleanup independent of client activity

- **Decision:** Terminal invalidation automatically queues UI teardown, deferred until constructor
  subscriptions have returned their handles. Preserve primitive status/revision/capability values
  but clear native/model references and subscriptions. Owner disposal shares the same cleanup.
- **Rationale:** Independent review and a failing regression showed chat closure otherwise retained
  all five subscriptions until another inspect. Background terminal events and synchronous
  subscription completion also require cleanup without reviving an invalid epoch.
- **Alternative:** Do not rely on future polling or owner shutdown to release a closed conversation.

## 2026-11-21 - Version-specific immutable-input evidence, not notification inference

- **Decision:** Treat the installed SDK's setter-free, nonvirtual PromptInput getter and direct
  constructor-only field metadata as evidence for a future fail-closed stable-input check.
  Keep reporting missing composer notifications; no runtime guard is enabled by this research.
- **Rationale:** Getter-only alone does not prove an immutable binding. The exact getter/field
  shape is verified without reading private values; changed SDK shapes must be unavailable
  rather than assumed equivalent. Root/composer replacement and draft/state guards still apply.
- **Alternatives:** Do not assume native lifetime from synthetic fixtures, blindly construct a
  backend send request, infer completed-reply identity from response Content, or silently skip
  metadata dependency failures. Use exact public-type reads instead of whole-assembly inventory.

## 2026-11-21 - Separate guarded draft insertion from native send

Superseded before deployment by the fail-closed decision below; these snapshot guards were not atomic.

- **Decision:** Add an additional process-local Debug/Exp gate for native UI-thread draft insertion.
  Revalidate exact session/client/epoch/revision/input, readiness and supported immutable input
  lifetime before the setter; preserve existing drafts with an append and verify read-back.
  Do not expose send while its acceptance and reply correlation remain unverified.
- **Rationale:** Native insertion can be tested independently without changing the approved
  disabled toolbar or trusting foreground input. A setter/transport failure may occur after
  mutation; store uncertain outcomes and deduplicate the complete request rather than retry.
- **Bounds:** The 128-entry ledger never silently evicts identities. Report capacity/refusal
  explicitly; keep original request parameters for reconciliation. Responses/logs contain no draft.
- **Alternatives:** No foreground paste, draft overwrite, combined-draft auto-send, blind retries,
  or success-shaped acknowledgement after failed read-back. Keep normal/ungated VS unchanged.

## 2026-11-21 - Refuse native insertion without authoritative atomic editing

- **Decision:** Remove the native draft read/write transaction and its callback surface. Every
  valid insertion request returns `Rejected / NativeAtomicInsertionUnsupported`, with no mutation.
  Keep bounded framing, explicit capability reporting and non-evicting request reconciliation.
- **Evidence:** Independent review reproduced trust/busy changes and concurrent draft replacement
  after the last copied snapshot. Neither constructor-only input metadata nor observer/ledger locks
  fence native producers; post-write uncertainty cannot restore an overwritten draft.
- **Transport:** Start one deadline before the first asynchronous write and include response reads.
  Dispose the actual pipe on expiry, preserve the complete request and never retry automatically.
  A real non-reading-peer test verifies backpressure and elapsed disposal, not just parsing.
- **Boundary:** Test safe refusal only, save the verified increment and stop as requested. Native
  insertion remains blocked; no send, reply delivery, microphone or production migration is enabled.

## 2026-11-21 - Guarded external UIA insertion as the PoC 1 fallback

- **Decision:** The user chose guarded UIA typing with read-back while native atomic editing stays
  unproven. `scripts\agent\Insert-ChatDraftUia.ps1` reuses the AgentDebugToolkit `type --paste --verify`
  primitive (clipboard snapshot/restore, history exclusion, read-back) that the agent-orchestrator's
  Send script already relies on, but adds the draft guard that script lacks: it refuses unless the
  Send button exists and is disabled (empty draft, not busy), refuses non-Exp targets and trust/folder
  banners, never clears, never clicks Send and reports a mismatch as `DraftChanged`.
- **Rejected:** Reusing `Send-CopilotPrompt.ps1` unchanged (it clears the input, destroying a draft, and
  sends); backend `SendAsync` (bypasses the draft and changes product behavior).
- **Limit:** Not atomic. The Send button is re-checked right before typing, but text typed after that is
  detected only afterwards: a clipboard paste keeps it and adds ours (reported, never cleared), while a
  writable ValuePattern would replace the whole draft (method reported). It also needs foreground focus and the clipboard. It stays an external experiment and
  is not a production insertion path until a live Exp proof and user approval exist.
- **Live result and reversal (same day):** In a signed-in Exp chat that reported "an operation is
  blocking user input", the guards passed but paste read-back never landed, Ctrl chords and End were
  dropped and focus moved to Git Changes. The Send button proved unreliable as an emptiness signal, so
  TextPattern text is the read-back signal. A first `-Append` design (foreground switch, SetFocus,
  Ctrl+End) was withdrawn after two runs failed there, and `-Append` became passive (user prepares
  focus and caret). A probe showed the toolkit's Ctrl chords work in a normal window, and the main VS
  chat accepts Ctrl+End, so the fault was that Exp instance. After restarting Exp, paste into an empty
  draft worked, and `-Append -PlaceCaret` (opt-in; one Ctrl+End after focusing, refusing if the input
  leaves the tree, text changes or the caret is not at the end) appended correctly to 1-, 2- and 14-line
  drafts with the end scrolled out of view. Nothing was sent. Added `-Append -Paste` for long text: it
  uses the toolkit's `paste-text` verb (current caret, no click, clipboard restored) after the same
  guards, polls the read-back for up to 5 s, and was proved live with 11,091 characters. A review also
  led to: UIA read errors map to `Failed`, text starting with a hyphen is refused (CLI option parsing)
  and plain `-Append` is passive only unless the person changes focus during the call. By user request,
  `-Append -Paste` onto a non-empty draft now prepends a line break (read-back accepts LF, CRLF or CR);
  `-NoLeadingNewline` opts out. The break is part of the pasted text, never a typed Enter, because Enter
  would send the message. Proved live on Exp. Still not
  atomic and still an external
  experiment; a native editor-buffer edit remains an unresearched alternative.

## 2026-11-21 - PoC 2: native tool window with an external speech worker over a named pipe

- **Decision:** The reader presentation is a native VS tool window (`ToolWindowPane`, floating-first). Speech
  runs in the bundled Reader exe started as `--speech-worker <pipe>`; the package owns a current-user-only
  `NamedPipeServerStream` and exchanges JSON lines (`speak {gen,text}`, `cancel {gen}`, `shutdown` out;
  `progress {gen,offset}`, `completed`, `cancelled`, `error` back). The window highlights words from the
  worker's offsets, so devenv never synthesizes speech or opens an audio device.
- **Safety rules:** one active generation; the host drops any message not matching it, and `Cancel()`
  deactivates immediately so late progress cannot revive speech; the control re-checks its own generation on the
  UI thread after the marshal. EOF, an invalid or oversize line (262,144 bytes), a host-bound message type from the
  worker, an unrequested `cancelled` or a pipe client PID different from the started worker fault the host and tear
  it down. Writes are bounded (5 s). `Dispose` does the shutdown handshake and kill on a background task so the UI
  thread never waits.
- **Rejected:** In-process `SpeechSynthesizer` (the IDE would own audio and its failures); stdout/stdin pipes
  (no PID/identity check, mixes with diagnostics); reusing the full reader window as the presentation (not
  dockable, own theme); a lazily auto-started worker per reply (kept lazy per first Speak, reused after).
- **Gotchas found:** `AutomationProperties.Name` on the status TextBlock hides its displayed text from UIA, so it
  was removed and the status is read as the control's text. An intermittent failure (1 in 7 runs) of the existing
  integration check "Selecting Detailed did not replace Concise on disk" (preference-save test, unrelated to this
  change) appeared once; two later runs passed. Not investigated here.
- **Result:** Proceed with caveats; see IMPLEMENTATION_PLAN.md section 6 for what was and was not tested live.

## 2026-11-21 - PoC 3: pure gestures, explicit fake lifecycle and thread-owned arbitration

- **Decision:** Keep Ctrl decisions in a pure, serialized state machine with generation-tagged backend
  acknowledgements. Request on down; defer hold finalization until ready if release wins startup.
  A first toggle tap is tentative until up; later Ctrl combinations invalidate only a tentative stop
  tap, not the established toggle. Esc/focus cancel all phases and invalidate late results/releases.
- **Boundary:** This proof has no microphone, recording, transcription or delivery. The VSIX observer
  uses Debug + exact Exp suffix + launch opt-in; preview handlers observe already-handled events
  without changing `Handled`. It shares conservative toolbar picker discovery and accepts only
  active-window Chat keyboard focus. Log only counters and decision/state/generation, never key
  contents, draft/reply text or audio. Launch Left/Toggle flags are test knobs, not saved settings.
- **Ownership:** Use a current-user ACL-restricted named `Local\` mutex with `WaitOne(0)`, not a PID
  file or live-owner takeover. Report abandonment separately as a crashed previous owner. Windows
  mutex ownership is thread-affine, so fake acquire/stop/release/dispose stay on the UI thread;
  future external capture must marshal stop acknowledgement to that owning thread. Prevent same-
  thread recursive acquisition from creating two local owners. Hold until capture-stop acknowledgement,
  not until a potentially long transcription finishes; serialize finalization in the state machine.
- **Alternatives rejected:** A timing threshold before requesting capture, global keyboard hooks,
  arbitrary foreground input, silent abandoned-owner recovery and treating synthetic WPF events as
  physical-key proof. An intentionally queued dispatcher callback models fake backend readiness,
  not an artificial gesture activation delay; its narrow analyzer suppression documents that distinction.
- **Evidence/decision:** 165 full gesture assertions include actual-DLL fixtures and real two-process
  contention/crash recovery. Installed observer attached in Exp and normal Ctrl+V/A/C preserved exact
  scratch text; reader Speak/Cancel remained usable. Physical Right Ctrl/repeat/Esc/focus/toggle and
  two VS instances remain open because the toolkit cannot send side-specific held modifiers.
  **Adapt:** retain the optional gate pending manual coexistence proof; mouse/reader are independent.

## 2026-11-21 - PoC 3 release-side guards for native suppressed key-down

- **Evidence:** Physical Left Ctrl Toggle starts and second solitary tap stops in Exp. Native Chat
  sometimes exposes other key-up without its key-down, including the requested shortcut/Esc exercise.
  The old detector mistook a tentative stop chord for a solitary Ctrl tap. Exact actual-DLL reflection
  reproduced 0.3.1 `Stopping / FinalizeCapture`; the same sequence on 0.3.2 stays `Listening / None`.
- **Decision:** Any other release invalidates a tentative gesture. Sample other held inputs again on
  Ctrl release to guard the opposite release ordering. Escape release cancels if its down was not
  observed. Preserve immediate capture request, normal routing, established toggle, generation guards
  and the no-hook boundary. Cancel-on-release is a fallback, not a claim of immediate native down delivery.
- **Validation:** All six suites pass; gesture 209 full / 196 pure checks include both release orders,
  startup and active toggle plus Escape release in every lifecycle stage. Official Exp install/refresh
  exited 0 with matching 0.3.2 DLL; observer reattached. Patched physical Toggle/shortcut/Esc checks
  remain pending. Keep the optional gate; do not promote to production or invent an early-down capability.

## 2026-11-21 - PoC 3 final bounded result: accept with native release-side adaptation

- **Evidence:** Patched Left Ctrl Toggle remains Listening through Ctrl+A/C (StopTapInvalidated),
  finalizes once on a later solitary tap and cancels on EscapeRelease. Two live task Exp instances
  cancel/release before the other acquires; both allow a later start. No focus-loss finalization/result
  or overlapping active owner appeared; both dedicated logs have zero package errors. Live-VS proof
  is safe focus handoff, not crash/Busy proof; real two-process tests separately prove Busy/abandonment.
- **Decision:** Accept the authorized fake-capture PoC, with an explicit release-side native adaptation.
  Keep Ctrl optional/gated, default Right Ctrl unchanged, configurable Left Ctrl used for live testing.
  Direct native shortcut/Esc down, physical Right Ctrl, microphone latency/hardware, cross-session,
  missing decisive key-up and live-VS crash recovery remain unproved. No production phase is authorized.
- **Fallback:** If a later native surface suppresses both decisive edges, defer/drop Ctrl rather than
  install global hooks or claim immediate cancellation. Mouse delivery and external reader playback
  stay independent. This supersedes the earlier pending physical/two-instance result, not its history.

## 2026-11-21 - Phase 1 approved: metadata before production delivery

- **Scope:** Start the confirmed production decomposition with contracts/lifetime/metadata IPC only.
  Native session GUID plus client ID identifies a conversation; an observation epoch and fresh instance
  GUID fence lifetimes. PIDs/HWNDs/solution paths/titles alone do not substitute for these identities.
- **Transport:** A current-user-only per-PID discovery pipe performs a fresh instance handshake;
  kernel peer PID checks bind its endpoints. GUIDs are correlation, not secrets/authentication tokens.
  Request ID/sequence replay guards are per connection, bounded to 64 requests; reconnects are fresh
  read-only queries. Mutating retry/dedup semantics must be designed when actual delivery is integrated.
- **Reuse:** Extract exact existing native capture rules and share safe-handle pipe identity/security
  and bounded framing. Preserve default speech framing behavior; metadata requests select strict UTF-8
  and a smaller bound. Do not replace passive counters with an invented native atomic-edit authority.
- **Evidence:** Reproduced framework JSON reader accepting a second trailing root; explicit root-end
  validation now rejects it. Seven routes pass, including 54 contracts assertions. Native acceptance
  and independent audit remain open; no Phase 2, microphone, delivery or main installation is implied.
- **Audit checkpoint:** Independent review found binding ambiguity escaping the new listener's
  per-request capture handler; parent reproduced permanent fault and retry timeout on the binary.
  Correction and stronger capacity/acknowledgement negative tests await user approval. No deployment
  before resolution; this evidence does not revise the accepted PoC results.

## 2026-11-21 - Phase 1 approved recovery fix; native conversation gate stays open

- **Decision:** Contain binding ambiguity narrowly at the metadata capture boundary, log it and
  return `TargetUnavailable` rather than fault the listener. Preserve explicit capacity/correlation
  refusals; do not add a broad catch or silently assume a valid target.
- **Evidence:** User-approved recovery, request 64/65 boundary and independently wrong acknowledgement
  ID/sequence tests pass. Contracts now have 131 full / 126 pure assertions; independent targeted
  audit closed all three items. Other suites passed, with an unchanged preference-save I/O failure
  passing on immediate integration rerun.
- **Native result so far:** Exp-only 0.4.0 installation/refresh exited 0 with matching DLL. Two same-
  solution instances have distinct lifetime GUIDs, pinned reconnections and a background query that
  preserved the other instance's foreground. Both package logs have zero errors. No speech or Send.
- **Acceptance boundary:** The fresh blank session currently returns no native target; its cause
  remains unconfirmed. Require populated-chat, two-chat and recreation/epoch evidence before accepting
  Phase 1. Do not substitute a title or successful instance handshake for conversation identity,
  auto-send a probe to make a target appear, or proceed to Phase 2 on synthetic tests alone.

## 2026-11-21 - Phase 1 exact native status and observed-epoch lifetime proof

- **Decision:** Add only a read-only test-executable status inspector, reusing typed exchange,
  bounded framing, kernel peer identity and pinned handshake. No production/VSIX runtime change,
  auto-send or diagnostic content channel is needed for native exact-target refusal checks.
- **Evidence:** Five isolated inspector assertions bring contracts to 136 full / 131 pure. All seven
  routes and VS MSBuild/IDE build pass; the installed VSIX DLL remains unchanged. Exp A's populated
  SDK target retains its identity/epoch across reads, refuses wrong epochs, retires on history
  navigation and acquires a new epoch on reopening the same verified session. The old epoch remains
  refused; the current one succeeds. Background populated status preserves the other instance's focus.
- **Limits:** Four deliberate UnknownTarget probes log expected InvalidDataException failures.
  Exp B's selected history view and fresh blank views expose no native target; their cause remains
  unconfirmed. Refusing A's tuple in B is not proof of a second positive binding. Keep Phase 1 open
  until distinct live conversation origin/isolation and task-instance shutdown are verified.

## 2026-11-21 - Phase 1 final result: accept metadata-only live-binding foundation

- **Evidence:** Two same-solution Exp instances expose distinct live SDK session/epoch tuples under
  distinct instance lifetimes. Exact status succeeds, A's old conversation is refused after switching,
  and each instance refuses the other's tuple. Earlier history/reopen and background-focus proofs
  remain valid. Seven expected UnknownTarget failures are logged, with no other package errors.
- **Cleanup:** Both task instances accepted CloseMainWindow, completed waited exit and disappeared;
  their endpoints no longer accept clients. Exit codes were not retrieved. Main VS stayed running;
  no forced/main-instance shutdown, deployment, speech, recording or bridge Send was performed.
- **Decision/limits:** Accept the approved metadata-only phase; all seven regression routes and
  targeted runtime audit closure pass. Blank/history-only surfaces without a supported live binding
  remain unavailable; do not fabricate IDs or readiness. Native ambiguity/capacity/timeout/pending-
  IPC failure injection is not claimed. Reader migration/delivery stay in separately gated phases.
- **Commit boundary:** Source/project/doc changes are reviewed and uncommitted. Local commit and
  push require explicit approval; no personal settings, reply/audio contents or proof logs belong in it.
- **Approval:** The user subsequently approved the local Phase 1 commit only; no push approval.

## 2026-11-21 - Phase 1 pushed; Phase 2 reader reuse breakdown prepared

- **Evidence:** The user approved pushing and starting the next phase. Remote main was verified
  exactly at `9fca48c`; the working tree was clean before Phase 2 documentation preparation.
- **Proposed boundary (awaiting confirmation):** Extract the existing document/navigation/preference
  types through Compile links, keeping the speech-owning ReaderWindow and standalone behavior outside
  VS. Reuse the saved reading choice, map reordered variants by section ID and keep switches paused.
  Add actual external pause/resume acknowledgement and asynchronous bounded transport rather than
  blocking the IDE or simulating pause through cancellation. Preserve separate playback/UI lifetimes.
- **Presentation/acceptance:** An Exp-only opt-in migrated single-reply view uses prepared paired
  content and isolated proof preferences, never a fabricated reply feed. Native frame close/hide,
  docking/auto-hide and reparenting need separate runtime proof; generic visibility loss is not owner
  destruction. Manual open does not start speech or change future Speaker state. VS persists layout.
- **Deferred:** Scoped settings/voice/appearance overrides, automatic Speaker/history/queues, reply
  delivery, microphone/VoiceType/model work and main installation. No new runtime change, commit or
  push is implied by preparing the breakdown; implementation follows its confirmation gate.

## 2026-11-21 - Phase 2 confirmed; preserve shared reader implementation first

- **Decision:** The user confirmed the Phase 2 breakdown. Start with a literal extraction of
  existing speech-free document/navigation/preference types through Reader/VSIX Compile links;
  keep ReaderWindow, System.Speech, CLI/window lifetime and palette unchanged in the Reader.
- **Rationale:** Reuse tested step-prefix/word offsets, reordered section matching and atomic
  choice persistence without two diverging implementations or a speech-bearing VSIX dependency.
  Shared WPF document types are presentation data, not microphone/synthesis execution.
- **Validation boundary:** Actual-DLL model parity checks and the seven existing regression routes
  precede external playback/native integration. No pause/resume or native UI migration is claimed
  by extraction. Existing nullable behavior is retained under #nullable disable in shared source.
- **Result:** Model 379 and all seven preserved routes pass; VS MSBuild/IDE build and independent
  targeted regression audit pass. Exp 0.4.1 manifests/DLL/bundled Reader match, installed model and
  self-tests pass, package/metadata loading has zero package errors, and graceful task-only shutdown
  removes the endpoint. This accepts extraction, not full native reader/layout/playback migration.
- **Checkpoint:** The user explicitly approved a local reviewed extraction commit only; no new push.

## 2026-11-21 - Extraction pushed; bounded external state acknowledgements next

- **Approval:** The user explicitly pushed `da8fd78` and requested continuing the confirmed Phase 2.
- **Implementation boundary:** Keep native preview/probe synchronous wrappers for compatibility,
  but new playback uses asynchronous serialized/bounded pipe writes and genuine external pause/resume.
  Correlate state acknowledgements with speech generation and a separate command ID; never publish
  paused/resumed from command submission alone or let stale state errors alter current speech.
- **Validation:** Include raw silent-worker observation to prove progress actually stops rather than
  relying on the host's paused-event filter. Full native reader/controller integration remains later;
	0.4.2 VS MSBuild/IDE builds and all eight routes pass (speech 93); native loading remains pending.
- **Audit gate:** Independent silent reproducers found queued replacement Speak can outrun Cancel,
  and legacy Cancel's new TimeoutException escapes its UI handler. Obtain explicit fix approval,
  add those exact regression cases and re-audit before native playback wiring/deployment. Passing
  the current suites is not acceptance of these uncovered interleavings or exception contracts.

## 2026-11-21 - Approved transport audit fixes and final combined review

- **Decision:** The user approved both reproduced fixes. Increment a cancellation epoch even when
  idle and check the start's captured epoch under the mutation lock; reject earlier queued starts
  without allocating speech generations, but permit later deliberate Play. Preserve legacy Cancel's
  InvalidOperationException contract while keeping asynchronous timeout information explicit.
- **Evidence:** Exact queued replacement/idle-start and actual non-reading-pipe timeout tests pass;
  independent narrow closure closes both findings with no significant new directly coupled issue.
  All eight routes pass, speech 104. Unchanged isolated model preference File.Replace failed twice
  before a passing rerun; it was not fixed. No 0.4.2 Exp or native-reader acceptance is claimed.
- **Approval/review:** The user approved a local transport commit and continuation, not push. Finish
  the confirmed Phase 2 reader before later phases. The requested combined review follows all
  implementation phases and supplements, rather than replaces, per-phase checks and blocker closure.

## 2026-11-21 - Bounded unwired single-reply playback owner before native view

- **Decision:** Add an internal VSIX controller and typed external-worker/session adapter, not the
  visible view or frame. Keep one supplied reply, separate reply/version/operation/prompt-generation
  fences and explicit owning-dispatcher access, including continuations without SynchronizationContext.
  The owner accepts the already loaded Concise/Detailed choice; preference load/save and controls
  remain the following view's responsibility through the existing shared model.
- **Rationale:** Isolate exactly-once sequential completion, suffix/step offsets, acknowledged true
  pause/resume, section-ID mapping and Stop/hide/startup races before native layout/focus migration.
  Retired sessions are cancelled/disposed by exact local identity; a launch ignoring cancellation
  may clean only its own returned resource. Normal completed segments reuse the same session.
  A later start awaits the owner's existing-session retirement asynchronously, without a UI wait
  or dependence on an obsolete launch that ignored cancellation.
- **Bounds:** Coalesce progress monotonically with sticky completion, at most 16 generation slots
  before Speak returns and one queued dispatcher callback per prompt; overflow is an explicit error.
  No synchronous UI waits, automatic error retries or controller activation/scroll/focus effects.
- **Alternatives:** Duplicate Compile-linked controller tests, BCL-only untyped production delegates,
  an over-general playback framework and new test packages/projects were rejected. Internal typed
  interfaces plus framework RealProxy test injection exercise the actual VSIX DLL without public APIs.
- **Acceptance boundary:** 0.4.3 is uninstalled and the native PoC/ReaderWindow are unchanged. The parent
  independently verified a fixed 0.4.2 transport package in Exp; that is not 0.4.3 controller/view/frame
  acceptance. The new executable route covers actual adapter/child workers, not native layout or UI.
  Parent-owned independent targeted review and the next native-view/Exp gates remain required.
- **Automated evidence:** Final no-deploy VS MSBuild passes (existing toolbar warning only).
  Actual-DLL playback 148 passed before eight serial routes: speech 104, toolbar 62, bridge 209,
  gesture 209, contracts 136, model 379, self 1,868 and integration 292/seven mappings. No flake
  occurred on that final run; the pre-existing preference issue is unchanged, not resolved.

## 2026-11-21 - Pre-audit operational exception boundary correction

- **Decision:** Narrow controller startup/state/cancellation catches to expected IO, invalid/disposed
  state, cancellation and timeout failures, with access/Win32 failures at startup. Unexpected
  programmer exceptions fault operation tasks rather than being converted to successful Error results.
- **Evidence:** New fake cases reproduce the former swallowed launch programmer exception and cover
  launch/speak/pause/resume/cancel plus stale launch/resource fences. Final no-deploy VS MSBuild and
  all nine serial routes pass: playback 190; eight prior route counts remain unchanged. Independent
  review and unwired native-view/Exp gates remain pending; no deployment or preference fix occurred.

## 2026-11-21 - Explicit natural-completion outcome for pending state changes

- **Decision:** Internal Pause/Resume tasks return true for confirmed state and false when their exact
  prompt completed naturally. Track the last completed generation for a request racing completion;
  keep explicit cancellation, stale-generation refusal, timeouts and faults distinct.
- **Evidence:** Independent review and primary reproduction found cancellation-first Pause/Resume
  callbacks could discard legitimate completion and leave section0 in Error. Both completion/outcome
  orders, intermediate/final sections, duplicates and real-host exact-generation cases now pass:
  playback220, speech110 and all seven preserved routes; no-deploy MSBuild/IDE builds pass.
- **Alternative:** Ignore every OperationCanceledException, delay the handler or rely on dispatcher
  scheduling order; rejected because these hide genuine failures or retain the race. No wire-schema
  change or new exception framework is needed; independent targeted closure remains required.
- **Workflow approval:** The user approved relevant audit corrections and commits when required.
  Continue all remaining phases autonomously; park blockers and continue independent items without
  treating parked gates as passed. Push/main-instance installation still require separate approval.
- **Closure:** Independent playback220/speech110 and actual-DLL host/adapter/controller injections
  close the finding, with genuine cancellation, duplicate completion and Stop/Dispose cleanup intact.
  No significant coupled issue remains; natural race frequency and native presentation remain unproved.

## 2026-11-21 - Gated native prepared-reply presentation and owned frame advice

- **Decision:** Wire the audited single-reply owner only into a new internal native view selected by
  Debug + exact /RootSuffix Exp + launch VSCOPILOTCHATVOICE_READER_PREVIEW=1. Preserve the old ungated
  Speak/Cancel control and standalone ReaderWindow. The only supplied production content is an explicitly
  labelled five-section paired fixture; no Copilot feed or text-bearing metadata is implied.
- **Reuse:** DocumentBuilder, ReadingNavigation and ReplyVersionPreference retain their shared behavior
  and existing preference location. Load before playback; missing Concise keeps saved intent and reports
  fallback. Explicit radio Click, including an already-selected Detailed fallback, saves immediately.
  Expected I/O/access/invalid-data failures remain visible; tests/native proof can inject isolated paths,
  with any runtime path override restricted to the same Debug/Exp gate. No new schema/settings exists.
- **Presentation:** Dispatcher-bound Changed notification plus observed task-only background work avoid
  polling and duplicated playback ownership. FileAndForget/injected reporting preserves unexpected task
  faults, including autonomous advance/queued drain failures. Intentionally aborted stale dispatcher
  drains are expected lifetime cancellation, not false UI errors. Shared word/step offsets, paused
  reordered-version selection, Follow suspension/restoration and native keyboard scope are reused.
- **Frame:** Keep float-first registration and VS-managed layout. IVsWindowFrame2.Advise adds an owned
  Notify/Notify2/Notify3 sink rather than replacing VSFPROPID_ViewHelper. The referenced compile-time SDK
  requires OnClose(ref uint); preserve incoming options. Explicit close requests asynchronous Stop;
  Esc requests Stop/Hide. Other frame notifications and WPF unload/visibility/reparent/auto-hide are not
  disposal or Stop. Missing/failed advice disables Play rather than claiming close safety. Pane teardown
  retires the exact subscription/view/controller/base pane without synchronously waiting for cancellation.
- **Appearance/focus:** Use dynamic owning VS/system resources for content/markers/highlight/selection,
  warnings/disabled/focus; opaque system High Contrast overrides theme. Native controls and text wrap.
  Manual wheel/scrollbar browsing suspends Follow; explicit Follow/seek restores it without focusing
  Chat/editor. Reader-text-only Space/arrows/bounds/Esc do not intercept native controls, Tab, modified,
  already-handled or repeated keys; no global keyboard handlers or geometry persistence was added.
- **Rejected:** Instantiate/reference the synthesis-owning ReaderWindow in VS, duplicate/Compile-link
  the owner, stop/dispose on generic WPF visibility changes, blindly displace frame helpers, block the UI
  for cancellation, fabricate Concise/reply feeds, or add Settings/Speaker/microphone in this increment.
- **Evidence/limits:** Actual-DLL native route179 reuses playback typed fakes and isolated repo-local
  preferences for synthetic presentation/resource/keyboard/frame/startup/hide/shutdown checks. Parent
  frozen 0.4.3 Exp loading/transport (owner220/self1,868/raw paused worker/clean task exit) is verified,
  but current 0.4.4 remains uninstalled. Parent independent targeted review and all native frame/layout/
  keyboard/theme/DPI/two-instance gates remain open; synthetic success never passes native acceptance.

## 2026-11-21 - Fence synchronous presentation/task-observer reentrancy (0.4.5)

- **Evidence:** Independent review found a Medium introduced defect: one mailbox contained progress and
  completion; highlighting synchronously raised Run.RequestBringIntoView, whose handler called FrameClosed.
  Drain continued after Stop and started the next section. The permanent test first failed against the
  unchanged 0.4.4 actual DLL with during=Stopped, after=Speaking, launches=2. User approved related fixes.
- **Decision:** Treat Changed/BackgroundWork observers as reentrancy boundaries. Revalidate current prompt,
  operation and version before old completion/automatic Seek restart/state-command submission/accepted
  Ready continues. Capture invalidation operation before callbacks and check again after background-task
  observers before advancing; only the current lifetime may perform follow-on work.
- **Coupled view boundary:** Synchronous version notification also reproduced an older save overwriting a
  newer explicit preference. Retain newer version intent, skip preference writes after disposal, and fence
  Follow/navigation and explicit frame hiding after synchronous close/disposal. Do not reinterpret a simple
  Stop as an unrelated version change; a still-current explicit version choice remains persistable.
- **Alternatives rejected:** Delay notifications/completion, suppress BringIntoView, block/retry on the UI,
  ignore every cancellation, or duplicate the controller. Reentrant same-prompt Pause must still allow valid
  early completion, and later explicit Play must remain available.
- **Synthetic evidence:** Actual native route301 covers exact highlighted-Run close and Stop/Dispose/version/
  seek reentrancy across progress/completion, seek restart, Starting/accepted Ready, pending Pause/Resume,
  background-task observers and view continuations. Playback220/speech110 remain unchanged. No native VS
  launch/deployment or parent helper/state changes occurred; independent narrow closure and every migrated
  native runtime gate remain pending. Manifest 0.4.5 identifies this runtime correction, not native acceptance.

## 2026-11-21 - Native accessible text and supported non-click radio selection (0.4.6)

- **Prior closure/native boundary:** Independent 0.4.5 reentrancy closure passed (Stopped, one launch/exact
  cleanup; native301/playback220), with no significant coupled issue. Parent frozen official Exp installation
  matched binaries and installed checks; restored gated Play/frame advice, actual non-silent worker, floating
  X/worker cleanup, actual menu reopen without worker/autoplay and graceful task/worker exit are verified.
  This is bounded close/reopen proof, not full layout/focus/theme/version or retained-position acceptance.
- **Reproduced defect:** Native UIA could not obtain actual status/warning content: fixed generic Names
  overrode it, with no usable text/value pattern. Before changes, actual WPF peer tests on unchanged 0.4.5
  returned Playback status instead of displayed Stopped/section text. The actual radio selection provider
  also changed IsChecked without applying/saving Concise. Both observations are permanent regressions.
- **Decision:** Bind status/preference/frame accessible Names one-way to displayed Text; preserve IDs and
  polite live settings. Stable per-word status text does not change Name or cause per-word live-property
  updates. Handle non-click Checked version selection through the existing owner/preference path. A small
  private RadioButton subtype marks native OnClick, avoiding Checked/Click double execution while retaining
  explicit already-selected Detailed fallback/save. Inherit native automation peer/role/style/focus/keyboard;
  do not add a custom provider, polling, owner, or speculative mouse-focus workaround.
- **Synthetic evidence:** Actual-DLL native348 includes existing reentrancy checks plus held peer Name/state/
  section changes, visible load/save/frame/operational/unexpected errors, cleared warning Names, quiet word
  progress, actual SelectionItemProvider.Select and native OnClick, disabled variant refusal, paused section
  mapping/exact worker retirement and no automatic speech. Source/manifest is 0.4.6, uninstalled; new narrow
  independent closure and live read-only accessibility proof remain pending.
- **Parked native input:** Toolkit select-item refused before action because its selection container was
  missing (actionAttempted=false); it never mutated a native version. Foreground interference separately
  blocked a physical radio click. Do not call either a native version proof or an established package defect.
  Preserve parent comparison/state/helper/index and keep later Settings/capture/main installation out of scope.

## 2026-11-21 - Preserve genuine accessible choice through synchronous refresh (0.4.7)

- **Original evidence:** Independent 0.4.6 closure found a Medium directly coupled defect. While Detailed
  spoke, highlighted Run.RequestBringIntoView invoked the actual Concise SelectionItemProvider.Select;
  Refresh still held its broad flag, so genuine Checked was suppressed with no Click fallback. A permanent
  test first failed on the unchanged actual 0.4.6 DLL: checked=True/modelConcise=False/Speaking/cancels=0.
  Ordinary native348/playback220 passed; 0.4.6 was never installed. This is reproducible source behavior,
  separate from the parent's blocked live input/toolkit selection-container cases.
- **Decision:** Suppress model synchronization by the desired choice already matching controller mode,
  not by a refresh-wide boolean. Genuine peer changes and native Click run synchronously from Follow;
  no dropping, queuing, delay or global guard. Deduplicate only native OnToggle's Checked from later Click,
  leaving the Click handler's nested same-radio peer intent available. Preserve exactly-once native Click,
  already-selected Detailed fallback/save and existing owner/view version/operation/lifetime fences.
- **Coupled shutdown:** Permanent actual-peer test reproduced a still-enabled choice during controller
  disposal notification after its model was already Disposed. Retire view intent before controller.Dispose;
  final Refresh disables controls, peer Select refuses, and late native Click/Checked submit nothing/save
  nothing. This changes view ordering only; the audited owner and its task-failure semantics are unchanged.
- **Synthetic evidence:** Native412 preserves native348 plus 64 actual peer/native Click synchronous Follow,
  nested newer/same-radio preference, Stop/close/disposal, expected save-failure, no-save model synchronization
  and stale-event/shutdown/late negatives. Native role/style/focus/keyboard and accessible Names stay intact.
  Source/manifest is 0.4.7, uninstalled; new independent narrow closure and live accessibility/input gates
  remain pending. No synthesis, owner duplication, schema, mouse-focus workaround, deployment, VS UI or
  parent state/helper/index/comparison change is introduced.

## 2026-11-21 - Explicit selection origins/revisions and owned-control Escape (0.4.8)

- **Original proof:** Independent 0.4.7 Follow closure passed, but a native Checked callback's actual peer
  request matching the original model was ignored; older unconditional Click then overwrote it. Permanent
  original-DLL tests reproduced both directions (version1 -> version2/opposite mode/Paused/cancel1) and
  owned Play/radio Esc refusal (handledFalse/hide0/Speaking/cancel0). No 0.4.7 installation occurred.
- **Decision:** Model equality does not establish origin: genuine same-mode Checked may request immediate
  persistence. The private VersionChoice marks only model setter/native's originating Checked event and
  consumes its marker before base RadioButton group callbacks. Nested peer Checked on the original radio
  within stacked OnToggle remains genuine. Capture a monotonic selection request before native OnClick;
  reject superseded Click and same-version save continuations, preserving newest intent/failure notices.
  Only native's own paired Checked waits for its once-only Click. Inherit native automation/focus/style;
  do not add custom providers, broad suppression, delays, retries or preference/schema/owner changes.
- **Keyboard contract:** Section 3 approves focused-reader Esc stop/hide, not text-only Escape. Accept owned
  buttons/radios/surface/text only for unmodified/unhandled/nonrepeat Esc, retaining reply/position. Keep
  all other native button keys/Tab, dropdown/edit/scrollbar/slider and outside-view handling untouched.
  No speculative word-click focus intervention is introduced.
- **Synthetic evidence:** Native560 includes both-direction exact two-peer/longer round trips, a third
  nested native click on either radio, later Click peers, nested model Checked/Unchecked, immediate matching-
  mode persistence, same-version locked-file expected save-failure retention, fallback/disposal and every
  owned-control Esc/cleanup/retained-position/late-event path. Radio fixtures call actual WPF OnClick;
  bare synthetic Click cannot bypass revision tagging. Source/manifest 0.4.8 is uninstalled; independent
  scoped closure and native input/accessibility/layout acceptance remain pending. Existing warning-name
  intermittency is unconfirmed, not evidence for an IO blame, blanket retry or unrelated preference fix.
- **Verification stop:** Isolated native560 passes, but both final serial native attempts failed; all nine
  other routes retain their passing counts. One recorded latest model/radio agreed while File.Replace save
  reported `Unable to remove the file to be replaced.`; underlying cause is unconfirmed. The last serial
  round-trip saved-choice/radio assertion also failed without a precise state snapshot, so its cause is not
  assigned. Stop before installation rather than relax assertions, add retries or speculate about binding/
  preferences. Source0.4.8 all-ten/reliable selection closure is blocked, not complete.

## 2026-11-21 - Independent scoped voice storage while native acceptance is parked (0.5.0)

- **Boundary:** Follow the user's instruction to park blockers and continue independent work. Preserve
  uninstalled native0.4.8 as a frozen session artifact; do not interpret subsequent passing native560
  as closure of its two earlier failures. Implement storage/model only, without Settings/toolbar activation,
  voice enumeration/application, microphone, reply delivery or main installation.
- **Model:** Immutable nullable overrides distinguish inheritance from explicit false/zero and empty
  engine-default voice. Resolve built-in < global < solution < window and retain each value's origin.
  Initial fields are reading mode, desired Speaker, voice name, rate and volume; other Phase3 fields/UI
  remain planned. Desired values are not active playback/Speaker state.
- **Persistence:** App-local strict versioned XML, one global file and SHA256-normalized solution-path
  files, avoid a dependency or duplicating metadata JSON parsing. Unknown/corrupt data refuses both read
  and update. Selected-field patches reread under an exclusive empty lock-file handle; adjacent flushed
  temporary files replace/move atomically. Kernel handle lifetime provides cross-process/session crash
  release without persisted PID or live-owner takeover; five-second contention failures remain explicit.
- **Migration/notifications:** First explicit global access imports only existing Concise/Detailed through
  its unchanged helper; existing global data then wins. Do not rewrite/mirror the legacy file or persist
  temporary window values. Owned filesystem notifications expose invalidation/error only, never automatic
  playback, recording or control changes. Future UI performs storage off-thread and dispatches asynchronously.
- **Alternatives rejected:** Whole-document/all-scope replacement risks unrelated lost updates; PID lock
  files leave stale owners; silently resetting invalid data loses intent. Actual voice support remains an
  external-worker capability gate, not inferred from a valid string or every Windows Settings voice.
- **Evidence:** No-deploy VS MSBuild/package and IDE builds pass; linked126/combined actual-DLL253 settings
  assertions and all ten preserved routes pass in one serial run. Real children prove merged field/revision
  updates, refusal of live-owner takeover, release/crash recovery and empty owner metadata. Schema/access/
  atomic-save/watcher failures and untouched legacy/window isolation pass. Independent settings review
  remains pending; no native or full Phase3 acceptance, installation, commit or push is claimed.

## 2026-11-21 - Park scoped persistence after fresh independent verification failure

- **Evidence:** The parent 0.5.0 serial run passed settings253 and ten preserved routes. A fresh
  independent settings run exited1 during the real two-child rate/volume merged-update check;
  ScopedSettingsStore.Save/File.Replace reported `Unable to remove the file to be replaced.`
  The child and linked/actual-DLL leg were not printed. DLL identity matched; no retry was run,
  no source was changed and isolated roots were removed.
- **Decision:** Park reliable persistence acceptance and retain the verified 0.5.0 package outside
  the repository alongside blocked0.4.8. Continue independent external speech capability work
  without activating the store, Settings or audio. Earlier passes do not close either reliability gate.
- **Rationale/alternatives:** No underlying cause is established. Similar native/preference error text
  does not establish a common cause. Do not replace atomic primitives, add repeat-to-green retries,
  weaken assertions or blame the environment without evidence. Revisit retained failures with the user.

## 2026-11-21 - Read-only external voice capabilities and queued-deadline correction

- **Boundary:** Add Reader-only headless metadata discovery, not Settings activation or speech Preview.
  System.Speech remains external; strict speech-free contracts/query are source-linked into consumers.
  Report actual engine names/cultures/enabled/default identity and supported rate/volume/no pitch,
  rather than assuming all Windows Settings voices are available or substituting missing selections.
- **Process contract:** One bounded schema1 UTF8 report, concurrent bounded stdout/stderr drains,
  nonzero discovery/output errors and exact owned-child cancellation/cleanup. Caller timeout is at most
  30 seconds; cleanup waits share two seconds. Direct CLI has no watchdog; synchronous native calls
  are not preempted. This is not an unconditional native wall-clock guarantee.
- **Evidence:** Implementer/independent capability136 pass; final settings route fails unchanged
  File.Replace at VerifyStore151, while ten other routes pass. An earlier ten-second real-child timeout
  lacks elapsed/PID/substage evidence; later375ms direct execution/passing probes do not explain it.
- **Authorized correction:** Independent actual-DLL starvation reproduces a100ms query completing
  after3554ms with Win32Exception instead of timeout. Start deadline/cancellation ownership before
  scheduling and prevent expired late launch; do not assume pool-based timers can run when the pool
  is exhausted. Add isolated permanent deadline/cancellation starvation coverage and preserve exact
  cleanup. Target0.5.2 needs retained-reviewer closure;0.5.1 is preserved uninstalled, not accepted.

## 2026-11-21 - Close pool-independent capability scheduling correction (0.5.2)

- **Decision:** Capture the absolute deadline at API entry and use narrowly owned dedicated
  orchestration/drains with pool-independent waits and prelaunch expiry checks. Pool-based callbacks
  cannot guarantee timely retirement under starvation. Preserve native-call nonpreemption and explicit
  owned cleanup/errors; do not pretend a timeout can preempt synchronous Start/Kill/dispose.
- **Evidence:** Build/package and parent IDE build pass. Implementer/retained-reviewer capability152
  pass once. With a sole worker held3503ms, exact-DLL deadline/cancellation complete127ms, owned child
  exits, and expired entry completes0ms with zero starts after late callbacks. Missing executable fails
  legitimately15ms before expiry. Original finding closed/high confidence; no significant coupled finding.
- **Limits:** Supplemental fixture/reflection checks never executed; cold-start ten-second timeout
  cause remains unknown. Final settings concurrent child fails unchanged File.Replace; ten other routes
  pass. No native/storage/fullPhase3 acceptance or installation follows this narrow closure.

## 2026-11-21 - Advance history data independently of parked integrations

- **Decision:** Follow the user's park-and-continue instruction with a bounded speech-free in-memory
  captured-history model. Active Settings/appearance depends on native/persistence reliability;
  selective capture reuse needs permission/hardware; production insertion and reply feeds remain
  unsupported. Implement no dependent activation or fake completion claim to bypass those gates.
- **Scope:** Immutable completed caller-supplied variants, instance/session/client identity, stable-ID
  dedup/conflict refusal, explicit bounded capacity and navigation/manual-arrival state. No persisted
  text, WPF document retention, fabricated Concise, queue policy, Speaker/audio, toolbar or delivery.
- **Alternative:** Halt all work or activate unsupported integrations; neither follows the approved
  independent-work boundary. Foundation tests/review do not establish native feed or Phase6 acceptance.

## 2026-11-21 - Immutable captured-history model and shared legacy validation (0.5.3)

- **Decision:** Bind a locked catalog to immutable instance/session/ordinal-client identity and copy
  completed caller DTOs into immutable variants/snapshots. Completion remains caller-asserted, not SDK
  authority. Exact ordered payload plus nullable metadata deduplicates a reused ID; conflicts/capacity
  return distinct outcomes without mutation/eviction. Future callers must handle refusals visibly.
- **Reuse:** Extract pure ReaderBlockValidation for catalog and ReaderDocument, preserving legacy
  signatures, permissive IDs/numbers, prefix-only steps, error order, formatting and spoken offsets.
  Stronger production bounds/readable-body checks remain confined to the new model.
- **Bounds/lifecycle:**64 replies/1M raw Text units,128 blocks per variant/100K per block,128-unit IDs,
  256-unit clients/1024-unit metadata. Separate navigation/manual-arrival flags clear only on Latest;
  no arrival forces current selection, queue/audio or UI. Owned clear/dispose releases payload references.
- **Evidence:** Implementer/independent history651 pass once and parent IDE build passes. HEAD review
  confirms legacy parity, no significant finding. Settings child File.Replace remains failed/parked;
  eleven other preserved routes pass. Source0.5.3 is uninstalled, data-only, not fullPhase6 acceptance.

## 2026-11-21 - External immutable speech-option boundary (0.5.4, review pending)

- **Decision:** Use a distinct configured-speech command and immutable voice/rate/volume snapshot;
  older workers must refuse rather than silently ignore options. Keep selection/property mutation in
  the external worker at replacement boundaries, after previous-prompt retirement. Default means the
  worker-initial engine identity/rate/volume, restored for subsequent legacy Speak.
- **Evidence contract:** Generation-correlated applied getters confirm configuration, not successful
  speech completion. Preserve bounded command writes/acknowledgements, cancellation epochs, actual
  pause/resume, offsets and legacy frame sequence; explicit read-only queries prove legacy defaults.
  Missing/disabled/ambiguous choices fail without substitution. No Settings/backend/UI consumer is wired.
- **Verification:** No-deploy build/options422 pass with real null-output worker. Twelve preserved
  routes pass, existing settings child File.Replace fails without retry/fix. Independent boundary review
  is pending; source is uninstalled, with no Windows-wide setting change or fullPhase3/native acceptance.

## 2026-11-21 - External option review closure and precise default semantics

- **Evidence:** Independent once-probe422/source review passes with no significant issue; binary and
  harness copies match, zero owned Readers/fixtures remain. Parent IDE build passes. Null-output real
  getters/default/reset/missing-name/lifetime proof is distinct from synthetic unavailable/ambiguous,
  hostile acknowledgement and ordering cases.
- **Clarification:** Empty voice chooses the worker-initial identity only; configured rate/volume are
  explicit. Legacy Speak restores all initial values. Matched command0 evidence proves applied getters,
  not synthesis-start/natural-completion success. Positive-command read-only queries cannot acknowledge
  configured startup. Retirement waits5000ms outside callback locks; native calls are not preempted.
- **Limits:** No consumer, actual voice uninstall/disable, audible/nativeExp, persistence or fullPhase3
  acceptance follows this bounded closure. Keep source0.5.4 uninstalled and blockers parked.

## 2026-11-21 - Atomic-save lock cause found; bounded retry (0.5.5)

- **Evidence:** A standalone File.Replace stress in %TEMP% failed with Win32 1175 in about 1.5-3% of
  back-to-back saves and 6-12% at 0.1-2s spacing, always recovering on retry (median 1ms, max 21ms).
  MoveFileEx replace-existing failed at a similar rate (Win32 5), so swapping primitives does not help.
  The same stress inside the repo bin folder had 0 failures in 3,000 saves plus 200 spaced saves. Restart
  Manager reported no locker. Defender real-time, Defender for Endpoint and Search Indexer are active; the
  location dependence fits scanner/indexer handles, but the process was not identified (no admin tooling).
- **Decision:** New shared AtomicFileReplace.Publish retries only IOException Win32 1175/32/33 for a 1s
  budget (2ms doubling to 100ms), leaving both files unchanged between attempts; other errors and budget
  expiry surface unchanged. Both ReplyVersionPreference.Save and ScopedSettingsStore.Save use it. A
  persistent lock can block the calling thread up to about 1s before the existing visible save warning.
- **Result:** Deterministic integration checks (transient lock clears, persistent lock bounded and
  non-destructive, non-transient error not retried) pass; integration is 298. Settings route passed 5 of
  5 and native route 3 of 3 afterwards, versus repeated earlier failures. That is strong, not conclusive,
  evidence for the 10% temp-folder rate; native Exp acceptance remains separate.

## 2026-11-21 - VoiceType source reuse permitted

- **Decision:** The user explicitly permits selective copying of the local VoiceType source (revision
  7c0b6f8, no tracked LICENSE/NOTICE) into this repository for the Phase 4 external capture host. This
  closes the permission gate; it does not widen scope. Copy only what the plan lists (capture, amplitude,
  WAV session writing, bounded process ownership); never the tray, personal settings, history, hotkey hooks,
  clipboard helper, models or binaries. Record provenance in the copied files and README.

## 2026-11-21 - Defer live-chat reader acceptance to delivery integration

- **Decision:** Do not block Phase 3 on automatic reader reopen after a hidden/unpinned window receives a
  new reply or on Concise/Detailed acceptance against real replies. Both require the verified reply-delivery
  path and belong to Phase 6/integration acceptance; Phase 3 uses prepared fixtures for settings and
  persistence validation.
- **Rationale:** The current reader preview has no real reply producer, so testing those behaviors now would
  prove only a proxy. Keeping the boundary explicit prevents Phase 3 settings work from claiming live-chat
  behavior while preserving the requirement for later delivery validation.

## 2026-11-21 - Approved persistence deadline and diagnostic closure (0.5.6)

- **Decision:** After independent0.5.5 baseline build/settings253/native560/integration298 passed once,
  the user explicitly approved R1/R2. Cap lock-retry sleep to remaining time and refuse another attempt
  after expiry; retain both operational preference save/cleanup failures as an IOException with visible
  messages and AggregateException inner causes, compatible with existing reader failure handlers.
- **Rationale:** A pre-sleep expiry check alone admits late successful retries; a finally cleanup failure
  can otherwise replace the original save diagnostic. Private retry/cleanup boundaries permit controlled
  clock and real locked-file tests without a public test API or changed caller signatures.
- **Alternatives:** Do not replace atomic primitives, silently swallow cleanup, expose a top-level aggregate
  outside existing IOException filters, or rely solely on scheduling-sensitive sleep tests. Native calls
  remain nonpreemptible; a retry budget is not an unconditional whole-call deadline. Locker identity remains
  unproven despite the earlier location-dependent stress evidence.
- **Executed evidence:** No-deploy VS MSBuild/IDE builds pass; integration320/seven mappings (22 added
  deadline/cleanup assertions), settings253/native560/model379/Reader1868 pass once serially. Independent
  correction closure remains pending; no new Exp installation, audible proof, commit or push.

## 2026-11-21 - Phase 3 completion before capture; combined execution/UI review

- **Decision:** Finish persistence increment1, execution increment2 and combined Settings/reader-appearance
  UI increment3, then acceptance/documentation/manual commit review in increment4. The user approved one
  combined2/3 audit, while targeted tests still run after coherent edits. Only Settings enables; Mic/Speaker
  remain disabled. Audio policy applies to both Preview and native reader, independently of skill TTS.
- **Reset:** Global Restore defaults resets built-ins; Solution/Window Clear overrides inherits the lower
  scope. Individual fields offer inheritance. Never erase another scope or change Windows settings.
- **Sequencing:** Complete automated/official isolated Exp checks before asking for remaining perceptual
  user checks. Phase3 acceptance and commit precede any Phase4a capture. Real-chat reopen/variant acceptance
  stay Phase6 requirements, not Phase3 blockers. No push/main-instance installation is authorized.

## 2026-11-21 - Persistence correction independent closure (0.5.6)

- **Evidence:** Independent no-deploy build and once-serial integration320/seven mappings,
  settings253/native560 pass with exit0; diff whitespace check passes. R1/R2 are closed, with no new
  in-scope finding. Private tests exercise actual production methods; the original failure in the real
  locked-file cleanup test is injected, while full Save double-failure wiring is source-reviewed.
- **Boundary:** No native Exp, audible, full Phase3 or broad persistence-reliability acceptance follows.
  Locker identity remains unproven; no installation, capture, commit or push occurred during review.

## 2026-11-21 - Settings UI/runtime increment (0.5.7)

- **Decision:** Complete the approved Settings surface through the existing toolbar button while keeping
  Mic and Speaker disabled. Store speech, audio-policy and appearance fields through the existing scoped
  global/solution/window model with window > solution > global precedence and explicit Clear/Restore behavior.
- **Rationale:** This keeps user settings local and reversible, preserves Concise/Detailed persistence, and
  avoids activating microphone or automatic reply delivery before their later phases. Preview and native
  reader playback use the same effective runtime snapshot, while speech remains external to devenv.exe.
- **Audio boundary:** Duck/suppress other application sessions only; exclude VS and the external reader worker,
  snapshot each session before mutation, restore unchanged sessions after success/cancellation/failure, and
  attempt rollback on partial mutation failure. Unavailable selected voices are reported rather than silently
  substituted.
- **Validation boundary:** Actual-DLL settings271, toolbar62 and native560 pass. Exp installation, audible
  preview, audio restoration perception, live theme/DPI/High Contrast/accessibility and final commit remain
  manual/official validation gates; real-chat reopen and Concise/Detailed acceptance remain Phase6 work.

- **2026-11-22 Settings as a tool window with apply-on-change:** Tools > Options is dockable and applies changes
  immediately, so Settings moved from a modal DialogWindow to SettingsToolWindow/SettingsView (floating by default)
  and the Apply button was removed (checkbox/combo/theme save on change, sliders debounce 400 ms). Rejected: keeping the
  dialog (not dockable, Apply is not VS tool-window convention). Lessons: VS reads ToolWindowPane.Content before
  OnToolWindowCreated, so build the view in the pane constructor; a persisted floating window is restored before
  package InitializeAsync, so the settings store is created lazily. The reader header has a Settings gear that posts
  the Settings command with IVsUIShell.PostExecCommand (theme, font size and voice live in Settings).
- **2026-11-22 Theme switching:** Reader controls must not hold locally assigned resolved brushes (they freeze the
  theme active at that moment: black squares after dark to light). Controls follow dynamic resources via the style and
  NativeReaderView re-applies its theme on VSColorTheme.ThemeChanged. Settings checkbox/slider use
  MainWindowActiveDefaultBorder (AccentMedium and the tab keys are pale greys; this key matches the Options checkbox)
  as the single accent, also for the selected Concise/Detailed segment, hover/press borders and text highlight. Inherited
  tri-state checkboxes show the inherited value dimmed. Rejected: VS's public VsResourceKeys control styles (they render the
  classic tool-window look, not the modern Options controls).

## 2026-11-22 - Bounded external capture reuse while Phase 3 finishes separately

- **Decision:** Adapt the authorized committed VoiceType7c0b6f8 WaveInEvent capture, PCM RMS and RIFF
  writer into a net48 Capture library referenced only by the external regression executable. Do not
  copy local VoiceType edits, logging/tray/configuration/transcription or engine/model assets; no VSIX
  reference/bundling/runtime activation is added. The user confirmed the single review increment and
  allowed a gated maximum-three-second hardware probe while Phase3 final work remains separate.
- **Rationale/learnings:** Keep the existing 16kHz PCM16 mono/WAV approach but retain stop acknowledgement
  until capture ends, preserve failures instead of swallowed catches, never overwrite caller files,
  delete cancelled/failed owned files and publish only after cleanup. Use the WinMM default-input mapper,
  not an assumption that device0 is the Windows default. Source Ready proves native start success only
  (superseded below by the R1 correction).
- **Precision:** Integer ticks determine whole sample ceilings; floating-point100ms conversion otherwise
  lost one sample. Aggregate RMS/peak normalize by32768 to represent the full negative PCM endpoint.
- **Limits/alternatives:** Dedicated driver ownership avoids source lifecycle overlap without UI/global
  hooks. The two-second stop-ack and four-second Dispose waits cannot forcibly interrupt synchronous
  native/file calls; do not advertise unconditional whole-call deadlines. Production source settings,
  live amplitude/pill, transcription and cross-instance ownership wiring remain later phases.
- **Evidence (as first recorded; counts and audit status superseded by the R1 and re-audit notes below):**
  Synthetic187 and fourteen preserved routes pass in isolated output; the gated default-device
  probe returned1.65seconds/52,800bytes and deleted its WAV. Independent final audit remains pending;
  these results do not close Phase3 manual gates or fullPhase4 acceptance.
- **Audit correction (R1 and re-audit F1, approved/autopilot-authorized):** NAudio 2.1.0 `StartRecording` queues the recording loop, which then
  unconditionally sets Capturing, so a Stop/Cancel issued before loop entry is lost and stalls to the
  two-second acknowledgement timeout. `WaveInAudioSource` now publishes Ready from the first delivered
  buffer and `Start` waits for it (two-second startup limit; early stop/failure before audio fails startup).
  Stop then only reaches a running loop. A synthetic NAudio-loop model covers early Stop/Cancel and a
  loop that never starts (218 assertions after the re-audit F1 fix: a failed startup now reports its own timeout and the source acknowledges that stop itself instead of adding a second two-second wait). The real device was re-probed afterwards (1.60 seconds/51,200 bytes, valid levels, WAV deleted). The earlier
  statement that Ready proves native start success only is superseded.

## 2026-11-22 - Phase 5 foundation without production mutation or hardware

- **Decision:** Implement the approved gesture/policy foundation independently of the missing external
  transcription/model/pill backend. Reuse the Ctrl state model for keyboard and mouse lifecycle,
  with separate physical mouse press/release tracking and sticky review-only intent.
- **Rationale:** Preserve the established keyboard behavior while testing mouse startup/cancellation
  races without microphone access. Readiness/stop acknowledgements are caller inputs, not inferred success.
- **Alternative/boundary:** Do not enable Mic or treat policy eligibility as a native atomic contract.
  The external helper can replace text or race focus; it is not invoked by this increment. Actual capture
  reuse is confined to the external synthetic adapter in Part2; live insertion/send remain gated.

## 2026-11-22 - Phase 5 Part 2 capture driver lives in Shared, linked only externally

- **Decision:** `ExternalCaptureDriver` is a Shared source linked only into the external test executable. The
  five-minute ceiling maps to a dedicated `CaptureLimitReached` coordinator/detector event (finalize, review-only)
  rather than a user release. Ownership is released only after the capture session retires.
- **Rationale:** Shared holds `RecordingOwnership`; moving it into Capture would duplicate the type (CS0436) where both are linked.
  A static test guards that the VSIX never mentions Capture, NAudio or the driver.
- **Alternative/boundary:** Putting the driver in the Capture library was rejected for that duplication. Abandonment
  is only observable from a separate process, and the observing handle must exist before the owner dies; the test
  creates its ownership object before the child abandons the mutex.

## 2026-11-22 - Phase 5 Part 3 commit policy is adapter-only and tests-linked

- **Decision:** `GuardedCommitPolicy` is a pure Shared source with `ICommitTarget`/`ICommitClipboard` interfaces, linked only into
  the external test executable (no VSIX consumer). A pending recovery refuses new commits (`RecoveryPending`, not recorded so the id
  can be retried); the refused text is not retained, so a caller must keep it or gate new captures while `HasRecovery`.
- **Rationale:** Native atomic draft insertion is unsupported and the external helper is non-atomic, so the policy states the guarded
  contract (append only at the snapshot revision, verify before send, one never-retried send) and proves it with fakes.
  Overwriting a retained recovery would silently lose the earlier transcript. Decisions carry no text; requests compare by digest.
- **Alternative/boundary:** Queuing multiple recoveries or redirecting to another chat was rejected. Linking into the VSIX is deferred
  until a guarded target implementation is proven.
- **Audit follow-up (same day):** Decided and cancelled ids are kept for the whole session (one small dictionary entry per decided request, unbounded for the session, cleared on `Shutdown`) because
  evicting them from the 64-entry decision window let a late result or replay run again; the window only bounds stored decisions/digests.
  A commit while one is in flight is refused and `Cancel` cannot undo it, so re-entrant adapters cannot double-run or report a false cancel.
  Recovery is not origin-scoped, so one policy instance per chat session is required. `TextMayBeInDraft` marks uncertain/unverified
  inserts, whose retained text may duplicate draft text if copied. Callers must call `ClearRecovery` on user cancel or dismiss.

## 2026-11-22 - Phase 4b transcription runner: explicit paths, no fallback, no stderr

- **Decision:** The external runner takes only a user-provided engine `.exe` and ggml model path; it never searches, falls back or downloads.
  Paths must be normalized absolute local paths (no quotes, NUL, UNC or `..`). Each request owns a kill-on-close Job Object. Success needs
  exit 0 and non-empty trimmed stdout; stdout is bounded (64 KiB default) and stderr is drained but never reported.
- **Rationale:** VoiceType's silent engine fallbacks could run an unintended binary or model. Engines can echo recognized text or paths on
  stderr, so `Detail` is a fixed message. A Job Object ends the engine's children on timeout/cancel, which killing only the engine would not.
- **Alternative/boundary:** Reusing VoiceType's runner wholesale was rejected; only the job wrapper and argument shape were adapted. A child
  spawned before job assignment is not contained (a suspended-start fix is deferred). `LeadingArguments` is a restricted test/wrapper hook,
  never a user setting. Pill, amplitude feedback, notices and live acceptance remain later 4b work.

  ## 2026-11-22 - Phase 4b pill model: pure logic first, hide when misplaced, report invalid settings

  - **Decision:** Pill state, placement and appearance live in `src\Shared\PillPresentation.cs` as pure, caller-clocked logic with no UI. Placement
    anchors to the originating chat input and hides the pill when it cannot be placed correctly (invalid DPI/size/anchor, minimized or covered owner,
    no room, off-screen, unmeasured or covered draft); it never clips or falls back to primary-screen bottom-centre. Invalid colour/opacity (including
    an alpha that makes the pill nearly invisible) is reported with an explicit default; High Contrast returns an opaque pill using system colours.
    Only a user-initiated start/rejection supersedes an unexpired error or clipboard notice; `Abandon` does not. A commit in flight is not cancellable.
  - **Rationale:** The plan requires a misplaced pill to be hidden and recovery to be reachable through the originating instance, not a click-through
    pill. Pure logic can be verified without a window, microphone or engine. VoiceType's `PillAppearance` silently falls back on invalid input,
    which hides user mistakes, so only its default values were reused. The clipboard notice may be the only confirmation that a transcript was copied.
  - **Alternative/boundary:** Copying VoiceType's overlay windows directly was rejected for now (primary-screen geometry, focus behaviour). The WPF
    window will be a thin external adapter over this model.

## 2026-11-23 - Phase 4b pill window: external adapter, click-through, own project, live level polled

- **Decision:** `PillWindow` lives in a new net48 WPF project `src\VsCopilotChatVoice.Pill` that the VSIX never references. It is a code-only,
  borderless, topmost, `ShowActivated=false` window with `WS_EX_TRANSPARENT | NOACTIVATE | TOOLWINDOW | LAYERED` (and `APPWINDOW` removed), moved with
  `SetWindowPos(SWP_NOACTIVATE)` to the exact pixel bounds from `PillPlacement`, and hidden whenever the presentation or placement is not visible.
  Text comes from `PillMessages`, which maps enumerations to fixed strings (no transcript, path or exception text). The waveform is 28 bars (VoiceType-style compact 180x44 pill, bars only while Listening; 300 wide with text otherwise) from a ring
  buffer fed by `CaptureSession.Level` (polled by the host; there is no event). `PillPresentation.cs` and `PillContent.cs` are linked, not referenced,
  into both the Pill project and the test exe.
- **Rationale:** The pill must never steal focus from the chat draft the user is dictating into, and Visual Studio must stay free of WPF windows,
  capture and model code. Linking the pure files avoids duplicate types (CS0436) that a ProjectReference plus the tests' own links would create. Polling a
  property avoids a cross-thread event surface for a 30-60 Hz visual.
- **Alternative/boundary:** Putting action buttons on the pill was rejected (plan: recovery is reached through the originating instance). Copying
  VoiceType's overlay was rejected (primary-screen geometry). A host process (not built) must be per-monitor DPI aware. The visible probe is gated by
  `VSCOPILOTCHATVOICE_PILL_UI=1` and needs user approval; real-VS anchoring, DPI change, move/resize and multi-monitor behaviour are unverified.

## 2026-11-23 - Phase 4b pill host: pure controller, strict line protocol, textbox-only anchor

- **Decision:** The host process is a thin shell (`src\VsCopilotChatVoice.PillHost`) over three pure, probed pieces: `PillHostController` (model, placement, level poller, surface), `PillHostProtocol` (stdin commands) and `PillAnchorMapper` (measurement to placement). Commands carry enumerations and a Guid only, never text; lines are ASCII, at most 128 characters, and numbers are refused for enums. Any controller fault hides the pill and exits 2; stdin EOF hides and exits 0. `--test-anchor` is refused (exit 4) unless `VSCOPILOTCHATVOICE_PILL_UI=1`, and with no anchor the pill stays hidden.
- **Rationale:** Keeps devenv.exe free of capture, WPF and model code, makes the host unit-testable without a window, and means a malformed or hostile line cannot show transcript text or move the pill.
- **Alternative/boundary:** Anchoring to the whole chat tool window was rejected (the user wants the pill centred on the prompt textbox; a partly clipped textbox hides it). The real UIA textbox measurer, mic-button amplitude and runner wiring are not built; real-VS follow, DPI and multi-monitor behaviour are unverified.

## 2026-11-22 - Phase 5 insertion/recovery continuation: bounded pure session, lazy dispatcher handoff

- **Decision:** Unknown draft emptiness maps to an existing draft (no auto-send). `ChatCommitSession` owns one policy for one
  origin because recovery is not origin-scoped; origin mismatch refuses without touching adapters or recording the request.
  Native atomic insertion remains unsupported; mapping and recovery are fake-adapter foundations, not production adapters/UI.
- **Thread boundary:** Keep lazy first-caller binding in `SingleThreadGuard`. A pure policy/session may be built on one thread
  and handed to its dispatcher before first use. Unlike `RecordingOwnership` and `ExternalCaptureDriver`, construction owns no
  thread-bound native resource; constructor-thread binding would reject that handoff. All later state operations must use the
  bound thread; rejection precedes mutation/adapters. This does not add a guard to `InputGestureCoordinator`.
- **Capacity/recovery:** Supersede the Part 3 unbounded decided-id dictionary with a 4,096-distinct-id cap: new commits/cancels
  refuse explicitly, known ids still replay/refuse, and recovery Copy/dismissal remain available. Do not expire recovery text:
  silent time-based deletion loses the user's transcript. Release only after confirmed Copy, explicit dismissal/cancel or shutdown.
  Cancellation after capacity/shutdown reports SessionLimit/Shutdown, preserving the bool policy API for existing callers.
- **Adapter contract:** Append failure/busy/revision/unreachable statuses promise no insertion; uncertain effects throw or return
  null and are never retried. An Inspect exception is unreachable, not authority to redirect to another chat.
- **Alternatives/boundary:** Evicting decided ids permits re-execution; constructor binding blocks dispatcher handoff; expiry
  silently loses text. All are rejected. Parts 3/4/5 (external-helper contract, real clipboard adapter, originating-instance recovery
  UI) and capture/transcription lifecycle wiring remain deferred; no live insertion, send, microphone or real-data clipboard proof.
- **Checks:** Approved F1/F2/F4 fixes plus documented lazy binding pass recovery290/target55/commit198/capture-adapter212/foundation203
  with isolated no-deploy outputs. Worker exceptions remain visible and joins are bounded; exact cap/replay/tombstone/recovery
  boundary tests use only synthetic requests and fake adapters. Final sweep and independent audit are separate gates.
- **Blocked final verification:** No-deploy build passed; eight final-sweep routes passed before the actual-DLL gesture probe
  failed (handled native event not observed or changed). Later routes and the final audit were not run; no gesture fix or cause
  is established. Task outputs were removed. Phase5 dashboard checks distinguish these fake proofs from pending acceptance.
- **Approved retry:** Fresh isolated no-deploy build plus one actual-DLL gesture rerun passed209 without gesture edits.
  Remaining final-sweep routes passed, including recovery290/capture250/self1868/integration320; no cause for the earlier
  observer failure is established. Independent final audit and fresh output cleanup remain separate gates.
- **Approved final-audit callback fixes:** F1/F2 approved 2026-11-22: revalidate shutdown after initial Inspect and unsuccessful
  unreachable copying, refusing without later append/retention. Confirmed Copy clears only the request whose text it copied;
  a synchronous adapter may dismiss A and retain B before returning, so unconditional clearing silently loses B. No broader
  gesture changes, callback locks or new wiring. Fake callbacks check shutdown from both reachable/unreachable Inspect,
  false/throwing copy shutdown, and exact B text plus busy/uncertain view remaining after Copy A. Affected probes pass once
  (commit198/target55/recovery324/foundation203), then the full18-probe/self1868/integration320 serial sweep passes.
  Independent closure found no scoped defects: F1/F2/consumer and 34 new assertions checked; all20 routes pass (6,877 assertions)
  with deployment disabled, binary/VSIX isolation and dashboard parity checked. CallbackFixes/CallbackAudit outputs removed.
  Existing toolbar VSTHRD010 warning and packaged Reader mismatch remain report-only/uninvestigated. No production acceptance or commit approval.

## 2026-11-22 - VoiceType notice recorded; live engine acceptance uses VoiceType's engine in place

- **Notice:** the owner confirmed VoiceType is their own repository and approved recording the reuse. `NOTICE.md` lists the
  files adapted from VoiceType `7c0b6f8`. No licence terms were invented (VoiceType has no tracked LICENSE/NOTICE).
- **Live acceptance:** the opt-in `--transcription-live-probe` uses the engine and model VoiceType currently uses
  (`whisper-cli.exe`, `ggml-base.en.bin`) from their existing folder; nothing is copied, bundled or downloaded. Audio is
  synthesized with System.Speech (no microphone) and transcript text is never printed.
  Alternative rejected: copying the engine or model into the repository (binaries must not be committed).
- **Visible pill probe:** run once with approval; focus unchanged (6 assertions).
- **Blocked marker:** `- [!]` in the checklist now means blocked on the user or an external input; the dashboard shows it in
  red and does not count it as done.
- **Pill anchor (user request):** the host must pass the chat prompt textbox bounds as the placement anchor, not the chat panel
  or window; the pill is centred horizontally on the textbox. Whether to also centre it vertically (when the draft is empty)
  is an open question; today it sits in the lower part of the textbox, above the controls row and below any draft.

## 2026-11-22 - Phase 5 continuation Part 3 stays an offline external-helper contract

- **Decision:** Newly authorized Parts 3-5 resume one offline work item at a time. Part 3 is a typed, test-only contract,
  not a production helper or native editing capability. Bind immutable instance/session/client/epoch to HWND/prompt;
  require unchanged revision, trusted readiness and a correlated append-only, exact-readback, advancing-revision reply.
  Missing, mismatched or attempted-but-negative acknowledgements throw uncertainty; the owning policy retains recovery
  and deduplicates. Neither executor nor helper retries or redirects.
- **Rationale:** Passive bridge metadata and an HWND do not prove atomic draft authority. The existing UIA script is
  non-atomic and cannot implement this guarantee. Fakes establish required future adapter behavior, not real insertion proof.
- **Alternative rejected:** Wrapping the legacy paste/ValuePattern helper as if it were revision-guarded, or introducing
  production wiring under offline approval. Native atomic insertion remains unsupported. No live UI, clipboard, mic or send.
- **Verification:** Isolated no-deploy build and serial helper66/commit198/target55/recovery324/foundation203/capture-adapter212
  pass. New contract is absent from rebuilt VSIX DLL and Reader.exe. Independent Part 3 audit pending.
- **Part 3 audit closure:** Independent isolated build and six serial probes pass 1,058 assertions, no scoped findings;
  all six helper types present in Tests, absent from Reader/VSIX.

## 2026-11-22 - Phase 5 continuation Part 4 is an offline guarded STA clipboard adapter

- **Decision:** Inject a backend into the test-only adapter, require the owning STA at first use and fence subsequent
  foreign/reentrant calls. Forward exact bounded text and observed revision to one backend transaction; report confirmed
  Copy only for an advancing revision plus exact-readback acknowledgement. No automatic retry, clipboard restoration,
  native call or production consumer. The future backend must compare revision before writing and verify while owning
  the transaction; fakes do not establish a Windows clipboard guarantee.
- **Rationale:** Failure/uncertainty must retain the policy's exact text for explicit Copy retry. Pure construction may
  happen before dispatcher handoff because it acquires no native resource; rejected MTA calls do not bind it. Reuse
  SingleThreadGuard and the existing recovery policy rather than duplicating retention or exception-to-notice mapping.
- **Alternative rejected:** Using WPF/WinForms clipboard APIs or live data under offline approval, or retrying a write
  whose effect is unknown. Production backend and originating-instance UI remain separate work/acceptance gates.
- **Verification:** Isolated no-deploy build/seven serial routes pass clipboard43/helper66/commit198/target55/recovery324/
  foundation203/capture-adapter212. New adapter/backend absent from Reader/VSIX. Part 4 independent audit pending.
- **Part 4 audit closure:** Independent isolated build/seven probes pass 1,101 assertions, no scoped findings;
  all four clipboard types present in Tests, absent from Reader/VSIX.

## 2026-11-22 - Phase 5 continuation Part 5 exposes only a pure originating-surface contract

- **Decision:** The presenter supplies named Copy/dismiss callbacks to a fake originating-instance surface. Bind full
  session origin and instance/HWND, recheck the surface before effects and after callbacks, and capture the displayed
  recovery request id rather than acting on arbitrary newer retention. Native atomic insertion is always unsupported.
  Reuse session notices/views and SingleThreadGuard; detach presentation never discards session-owned text.
- **Rationale:** Recovery must remain accessible even when the chat is unreachable, but stale A actions must not silently
  Copy or dismiss B. A Copy callback can replace retention or invalidate the UI host; publish only the current view to
  the still-owning surface. Surface failures propagate explicitly; no global/foreground-window redirection or retry.
- **Alternative rejected:** Making the click-through pill interactive, constructing a real WPF host or claiming native
  authority under offline approval. The future host must implement accessible keyboard actions and minimum notice
  timing; this pure contract/fake probe does not establish those production/live guarantees.
- **Verification:** Isolated no-deploy build/eight serial input routes pass 1,134 assertions (surface33); fake Copy/dismiss,
  stale actions, callback B recovery, surface failures/changes and thread/reentrant/detach fences checked. Part 5 audit pending.
- **Part 5 audit outcome:** Independent build/eight serial routes pass 1,134 assertions and all three types are excluded
  from Reader/VSIX (packaged binaries included). No presenter runtime defect. F1: Isolation checks presenter/interface
  but omits RecoveryPresentation; proposed additional test condition is under15 minutes/Low Risk and awaits approval.
  No fix applied, no final sweep/audit yet, no staging/commit/push.

**Final offline Phase 5 closure (2026-11-22):** The approved F1 exclusion condition is applied and independently verified.
One isolated no-deploy solution build and 23-route serial sweep pass 7,019 assertions; no scoped findings.
Helper66/clipboard43/surface33; all 13 continuation types excluded from Reader/VSIX and packaged binaries.
Production helper/clipboard/UI/lifecycle and native/live acceptance remain gated; this is offline contract proof only.

## 2026-11-22 - Phase 5 offline lifecycle authorization and guarded UIA fallback choice

- **Decision:** The user authorized offline external capture/transcription wiring into the gesture lifecycle and chose
  UI Automation text insertion with a revision guard as the fallback. These items are authorized but not implemented;
  native atomic insertion stays unsupported. The reviewed offline foundation/contracts are locally committed in `cded787`.
- **Rationale:** Continue the selected external-process direction without putting Capture/NAudio, microphone capture or
  transcription in devenv.exe. The fallback must preserve exact originating-chat identity, changed-draft refusal,
  uncertainty retention and no automatic retry; choosing UIA does not prove atomic compare-and-append or validate the
  existing non-atomic helper. Fake/offline checks do not establish live no-overwrite acceptance.
- **Alternatives and gates:** Do not treat the prior native-unsupported result as a reason to block the approved offline
  fallback design, or treat offline approval as permission for live microphone, real clipboard, insertion/send or
  deployment. Those actions and any new commit/push require separate explicit approval.

## 2026-11-22 - Saved Ctrl-side setting, Left Ctrl default and startup-only application

- **Decision:** Store validated `HoldKey` (`LeftCtrl` or `RightCtrl`) in the existing schema-1 scoped settings.
  Unconfigured profiles use Left Ctrl; Global/Solution persist and reset restores inheritance. The selector is read-only
  in Window scope because a temporary override cannot survive the required restart; the pure scoped model still resolves it.
  The gated observer consumes the effective key at package startup; `VSCOPILOTCHATVOICE_GESTURE_LEFT=1` overrides
  it with Left Ctrl without changing saved values. Other environment values follow the saved setting.
- **Rationale:** Make the hold key configurable without a launch variable. Keep the settings enum independent of
  gesture types because the settings source is also linked externally. No personal settings file is modified.
- **Alternative rejected:** Recreating or rebinding the detector on each settings change could cancel or reinterpret
  an in-flight gesture. The setting saves immediately but requires restarting VS to change an existing observer;
  the UI and README state this. Pure detector defaults, gesture gates and disabled microphone controls are unchanged.
- **Verification:** Isolated no-deploy solution build and six serial routes pass: settings397 (43 new checks on each
  linked-source/actual-DLL implementation), gesture209, foundation203, toolbar62, external settings-consumer25 and
  native-reader626. No microphone, live chat input, deployment, commit or push.
- **Independent audit blocker:** Selector saving uses the existing all-fields path; inherited controls displaying
  built-in values can overwrite unrelated inherited settings. Proposed localized HoldKey-only save plus editor
  regression checks await user approval; no fix applied. Independent no-deploy build passed, but settings stopped
  on a 273-character fixture lock-file path after the audit redirected TEMP/TMP into its long OutDir; remaining
  audit routes were not run. The original six-route results are separate from this incomplete independent sweep.

## 2026-11-22 - Approved hold-key-only editor save

- **Decision:** Save only `VoiceSetting.HoldKey` from the selector; merge that patch into `loadedOverrides`, notify
  settings changes, and keep the existing all-fields Reset path. The loading and Window-scope gates remain in place.
- **Rationale:** Unrelated inherited values must not become overrides just because the hold key changes. Do not
  reload controls, apply unrelated runtime presentation values, or stop/flush the debounce timer: pending slider edits
  remain in the controls and save through their original path later.
- **Verification:** User-approved isolated editor checks and independent sweep are in progress. Use short, separately
  owned OutDir/TEMP/TMP paths to avoid the first audit's long-path fixture failure. No live actions or commit/push.

## 2026-11-22 - Pill look is sent to the external host over stdin; compact 32 DIP geometry; Phase 5 offline wiring authorised

- **Decision:** The pill host accepts a `style #RRGGBB 0.NN` stdin command (also `#AARRGGBB`). The look (colour, opacity)
  is stored by the VSIX as scoped settings (`PillColor` `#RRGGBB`, `PillTransparency` 0-80%, default 30% = opacity 0.7)
  and reaches the host only through that command; the VSIX never references the pill window or host. The pill is 32 DIP
  tall with a 4 DIP gap above the controls row, anchored to the text row only. Fonts are 12 pt / 9.5 pt.
- **Rationale:** Keeps presentation out of devenv.exe's dependencies and lets the user tune the look. A 44 DIP pill did
  not fit above the controls row at 150% scale; 32 DIP + 4 DIP needs 54 px of the roughly 63 px available.
- **User decisions (2026-11-22):** Offline wiring of external capture and transcription into the Phase 5 gesture
  lifecycle is authorised (no live microphone). The Phase 5 insertion fallback is UI Automation text insertion with a
  revision guard; live insertion still needs approval.
- **Open:** A launcher that reads the saved settings and sends `style`, and the real read-only UIA prompt-textbox measurer,
  are not built. Live checks (follow-the-chat, High Contrast, notice timing, live microphone, Phase 5 gestures) remain gated.
- **Verification:** Isolated no-deploy build; protocol 264, host 66, pill 151, anchor 34, window 108, settings 155 pass;
  the VSIX project compiles.

## 2026-11-22 - Prompt-textbox measurer: read-only UIA on a background thread, host-owned, textbox-only anchor

- **Decision:** `PillHost` measures the originating chat itself. `PillChatReader` (read-only UI Automation, no input, focus
  or scrolling) finds the single visible Edit named "Ask Copilot" and uses its `WpfTextViewHost` parent as the prompt
  textbox (the edit alone is only the text view). It reads geometry, owner, monitor work area, DPI, minimized state, whether
  another process's window covers six sample points, and the draft line rectangles; one character is read to learn whether
  the draft is empty and is discarded. `PillChatPoller` runs it every 250 ms on an MTA background thread into a
  `PillMeasurementCache`; a reading older than 1.5 s counts as none, so a stalled chat hides the pill. A change posts
  `Refresh` to the dispatcher; a vanished window ends the host. The UI-thread placement source only reads the cache.
- **Modes:** `--measure-once <hwnd>` is read-only and prints numbers; `--chat-hwnd <hwnd>` paints and, like
  `--test-anchor`, needs `VSCOPILOTCHATVOICE_PILL_UI=1`. The handle must be a devenv.exe window. ControlsTop stays null
  because the real controls row (attach, picker, mic, send) lies below the textbox.
- **Alternatives rejected:** Calling UIA on the UI thread (a 150 ms tree search would freeze the pill); anchoring to the
  Edit (too narrow); anchoring to the whole tool window (user wants the textbox); in-process measurement in the VSIX.
- **Finding:** On the real Exp chat at 150% the textbox host is 798x39 px (26 DIP), shorter than the 54 px a 32 DIP pill
  plus 4 DIP gap needs, so a single-line draft box hid the pill as NoRoom. Resolved by the overhang decision below.
- **Verification:** Isolated no-deploy build; `--pill-measure-probe` 61, anchor 34, host 66, protocol 264 pass;
  `--measure-once` run on the real Exp window (no painting). Live follow-the-chat remains gated.

## 2026-11-22 - Pill overhangs a textbox that is too short

- **Decision (user):** "try to fit it as much inside the textbox as possible. its okay if it goes outside the textbox due to
  available space or any other reason."
- **Rule (`PillPlacement.Compute`):** Use the normal position (gap above the controls row or the textbox bottom) when it
  fits inside the textbox and clears the draft. Otherwise, with an empty draft, centre the pill vertically on the textbox
  (with a controls row, the smaller of that and the gap above the row, so the row is never covered); with a draft in the
  way, put the pill just above the textbox. A textbox narrower than the pill still hides it (NoRoom), an unmeasured
  draft still hides it, and an overhang outside the visible area hides it rather than being clipped.
- **Alternatives rejected:** Shrinking the pill further (unreadable at 26 DIP); placing it on the usage-meter strip
  (not tied to the textbox the user chose as the anchor).
- **Consequence:** `WouldCoverDraft` is no longer produced (the enum value stays). Tests for the 200% DPI, shallow-anchor,
  draft-boundary and real single-line cases now expect an overhang. Live painting still needs approval.

## 2026-11-22 - The pill host reads the saved look itself

- **Decision:** Instead of a separate launcher process relaying `style` lines, the anchored host modes poll the saved
  settings (`PillStyleWatcher`) and apply them through the same `style` protocol path. The launcher that starts the host
  remains a separate, unbuilt item and only passes `--chat-hwnd` and `--solution`.
- **Read-only:** `ScopedSettingsStore.PeekGlobal/PeekSolution` read without the lock file, without creating folders and
  without the legacy import that `ReadGlobal` performs, so a host started before the VSIX can never lock in a default
  global file. Reading without the lock is safe because `Save` publishes atomically.
- **Limits:** The window-scope override exists only inside one VS window, so the host sees global and solution scope only.
  A malformed or invalid file keeps the current look. `--solution` must be an absolute .sln/.slnx path, else exit 4.
- **Alternatives rejected:** The VSIX sending `style` (it must not reference the host or pill); a launcher relaying lines
  (a second process and protocol hop for no gain); the host calling `ReadGlobal`/`Load` (they write on first use).
- **Verification:** `--pill-style-probe` 25 assertions with fake readers and one isolated temporary store; all other pill
  probes and `--settings-probe` still pass; isolated PillHost and VSIX builds succeed. Nothing was painted.

## 2026-11-22 - The pill host polls the system High Contrast state

Decision: the host reads High Contrast through SystemParametersInfo every 500 ms and calls PillHostController.SetHighContrast, which re-resolves the look from the last saved colour and opacity and redraws only on a change. Why: a live check showed the host evaluated High Contrast only at startup and on a style command, and the style watcher fires only when saved settings change, so a runtime switch was never applied. Rejected: relying on the cached WPF SystemParameters.HighContrast (not refreshed reliably from a background poll) and having the extension send a style line (the host is meant to stand alone).

## 2026-11-22 - The pill launcher is a manual PowerShell script that owns the host's stdin

Decision: the external launcher is `scripts\agent\Start-PillHost.ps1`, run by hand for one chosen Visual Studio window (user choice), not a new project or a watcher yet. Why a long-running script: the host exits when stdin closes, so the launcher must keep the pipe open; this is also the channel the later runner wiring will write state commands to. The host still exits by itself when its window is gone, and stopping the launcher closes the pipe so the host exits too (checked live). Rejected for now: a new exe project and an automatic per-window watcher (deferred, still an open checklist item), and starting the host from the VSIX (it must not reference the host or pill).

## 2026-11-22 - Runner wiring is a manual-start controller exe with a pure bridge

Decision: `src\VsCopilotChatVoice.VoiceRunner` (net48 console exe, references Capture) starts the pill host, owns its stdin and runs `TranscriptionRunner` for a user-provided engine, model and wav, driving the pill through `PillRunnerBridge`. The user chose manual start; the VSIX does not launch or reference it. The bridge and option parser live in the controller project and are linked into the test exe, not in `src\Shared`, because Shared is linked into the host, which does not reference Capture. Rules: engine, model and language are only what the user passes (no search, download, bundling or silent fallback); engine problems other than the model map to `WorkerFailure` because no new `PillFailure` was added; transcript text never reaches the pill or the console (status and character count only); a lost host turns writes into no-ops instead of failing the run. Not included: gestures, capture-driven level feed and insertion (Phase 5), the mic-button amplitude fill. Why not a script: the bridge is tested offline against the host's own protocol parser and `PillModel`. A pipe between supervising agents was discussed and not pursued (monitoring is nearly free, UI Automation is still needed for cards and prompts).

## 2026-11-22 - Saved hold-key field-only save: independent offline closure

- **Decision:** Retain the approved HoldKey-only save and existing inheritance, Reset and pending-slider paths;
  no broader gesture or settings behavior change. This closes the earlier saved-key audit blocker and pending
  verification entries above; their original failure evidence is preserved.
- **Verification:** Independent source review found no scoped defects. Restored no-deploy solution build and one
  six-route serial sweep pass 1,557 assertions: settings432 (35 actual-editor checks), gesture209, foundation203,
  toolbar62, external settings-consumer25 and native-reader626. OutDir/TEMP/TMP were each 49 characters; both
  owned validation roots were removed. The earlier handled-native-event gesture failure did not reproduce in this
  fresh independent sweep; its cause remains unestablished and no gesture behavior or assertion was changed.
- **Limits:** Saved-key checklist complete offline only. Native Exp/live gates remain unverified; no microphone,
  insertion/send, clipboard, deployment, staging, commit or push. Parallel project/source changes are untouched.

## 2026-11-22 - Live microphone acceptance runs through a gated record mode of the external controller
- **Decision:** `VoiceRunner --record-seconds 1..30` records the default microphone through `CaptureSession`, feeds the live
  level to the pill, transcribes a temporary WAV and always deletes it. It is refused (exit 2) unless
  `VSCOPILOTCHATVOICE_CAPTURE_HW=1` is set, and prints only durations, levels, status, character count and the timing.
- **Why:** the extension must not use the microphone or reference Capture, so the approved Phase 4b acceptance had to run
  from the external process; a gate and a mandatory deletion keep a manual hardware run explicit and private.
- **Result:** one approved run with the Exp instance open recorded 6.80 s, the real engine returned 63 characters (exit 0),
  the WAV was deleted and no host or engine process remained. The gesture-driven path stays Phase 5.
- **Finding:** engine builds differ greatly. On a 4.8 s speech WAV the newer VoiceType `whisper-cli` (in its app output
  folder) took 1.3 s alone (1.96 s through the controller); the older copy under `Tools\whisper\Release` took about 28 s
  (encode 23 s) with the same model. The engine path is always user-provided and never searched for; the user should
  point at the faster build.
- **Alternatives rejected:** a hardware switch inside the VSIX (breaks the clean-VSIX rule); keeping the WAV for debugging
  (private audio).

## 2026-11-22 - The pill host hit-tests the pill's own rectangle, not only the textbox
- **Decision:** `PillHostController` takes an optional `boundsCovered` check and, after computing a visible placement, hides
  the pill when it reports the final rectangle covered. The host wires it to `PillChatReader.IsRectCovered`, the same
  `WindowFromPoint` rule the textbox poll uses (a point owned by another process's window, or by none, counts as covered).
- **Why:** the poll samples only inside the textbox, but the topmost pill can overhang it or sit in the strip above it, so a
  window covering only that strip left the pill floating over it. Running the check at render time also shortens the lag from
  the 250 ms poll to the 50 ms level cadence while listening. It uses no UI Automation, so it is safe on the dispatcher thread.
- **Alternatives rejected:** owner-based z-order (the pill is a separate process and window; owning it needs the chat window
  in the pill's process); sampling a fixed band around the textbox (guesses the pill size and mis-hides near window edges).
- **Live result (2026-11-22, Exp, 150%):** a topmost non-activating window over only the strip above the textbox left the old
  host's pill visible and hid the new host's. The check is sample-based: a cover that misses every sample point is not seen.

## 2026-11-22 - First input wiring slice is explicitly status-only and external

- **Decision:** A separate Debug/Exp offline gate routes the saved Hold key and mic lifecycle through the existing
  coordinator to a separately started InputController. Its pure protocol carries bounded statuses only; the VSIX
  references no external controller, Capture/NAudio, runner, pill, launcher or model assembly/content.
- **Why:** Prove actual IPC and native presentation ownership without unauthorized audio/delivery or changes to
  the independently owned one-shot VoiceRunner. Offline acknowledgements cannot be mistaken for recorded audio.
  Read-aloud-stop acknowledgement and real capture/transcription are explicitly deferred; `readAloudStopped=true`
  is valid only for this endpoint, which cannot record. Every result is review-only and has no delivery consumer.
- **Reliability:** Fresh sessions/generations, kernel peer checks, bounded pending commands and monotonic five-second
  acknowledgement deadlines fence late/replayed work. A stalled-child probe exposed non-preemptible Framework pipe
  reads; timeout/cancellation now closes the owned pipe, rather than merely cancelling its token.
- **Alternatives rejected:** Change the owned runner entrypoint or load it by reflection; bundle a controller in the
  VSIX; activate real microphone under a fake gate. All broaden ownership or permission scope unnecessarily.
- **Limits:** Candidate 0.5.8 is not installed. Live microphone/insertion/send/clipboard and main-instance install,
  staging/commit/push remain unapproved. Ctrl+Esc's Windows Start behavior is not overridden; Esc is checked offline.
- **Verification:** Independent isolated no-deploy build and 14 serial routes pass2,897 assertions (wiring213);
  no high-confidence scoped defects, all external payloads excluded. This closes the offline wiring slice, not
  native Exp event acceptance. New graph symbols are not yet registered; exact-source audit used instead.

## 2026-11-22 - Small fixes after the offline wiring live check

- **Decision:** A failed connect attempt while the lifecycle is Idle no longer applies BackendFailed/CaptureStopped (they
  only produced ignored-decision log pairs on every 2 s retry); an active operation is still cancelled on disconnect.
  The missed first Ctrl hold is documented, not fixed: it is the 2 s toolbar/observer/wiring polling after a chat UI rebuild.
  VoiceRunner gets `RecordingHygiene`: a one-hour-old `vcv-record-<32 hex>.wav` sweep at record start (age limit protects a
  concurrent controller's live file; exact-name match protects everything else) and `TimeoutException` joins the expected
  recording failures so the existing `finally` deletes the wave and the exit path stays defined.
- **Alternatives rejected:** polling faster (the toolbar walks every window's visual tree); sweeping by name only (could
  delete another controller's live recording); catching all exceptions in Record (hides programming errors).
- **Verification:** voice-runner probe 193 and wiring probe 215 assertions; other input probes unchanged; VSIX payload
  unchanged apart from the version (0.5.9, Exp only).

## 2026-11-22 - Phase 5 slice 2: shared external recording and truthful backend capability

- **Decision:** Extract RecordingOperation and move RecordingHygiene into the existing external Capture library.
  VoiceRunner and InputController reuse one recording/ownership/hygiene/cleanup implementation; InputController
  reuses pure RunnerOptions source and TranscriptionRunner, never the runner assembly or pill. An owned worker
  preserves thread-affine recording mutex acquire/release, waits for native retirement and releases ownership
  before transcription. CreateNew ownership is explicit so failure cannot delete a pre-existing foreign file.
- **Decision:** Keep explicit offline mode unchanged. Separate capture mode requires user-supplied configuration
  and exact hardware gate plus fresh operational approval. Advertise CaptureBackend rather than impersonating
  Offline; the existing VSIX client refuses it. Status-only IPC reports retired capture promptly as Stopped, then
  bounded transcription and WAV cleanup before a terminal status. Cancel/owner/disconnect retire owned work;
  cancellation-versus-terminal commitment is fenced and cleanup failures cannot become Complete or Cancelled.
- **Alternatives rejected:** Copying VoiceRunner's capture loop/hygiene; referencing its executable; switching
  mutex ownership across async threads; releasing ownership before native cleanup; carrying transcripts/paths
  over the status pipe; applying the offline five-second completion budget to transcription; silently enabling
  physical recording through the existing offline extension gate. No model search/download or live operations.
- **Verification:** Shared core/backend fake-only probe330, existing wiring219 (215 retained) and VoiceRunner193;
  6.5-second delayed fake transcription and actual synthetic owner exit included. Isolated no-deploy build has
  only the pre-existing toolbar VSTHRD010 warning. Independent audit pending; candidate0.5.10 not installed.
  Acknowledged read-aloud stop, real-backend frontend activation and guarded insertion/send/recovery remain open.
- **Independent audit outcome:** Fresh no-deploy build succeeds and VSIX0.5.10 excludes every forbidden payload/
  assembly reference. First backend route fails on an immediately-read PID marker sharing violation; the other
  17 routes are not run. Source review confirms VoiceRunner ends its pill request within transcription before
  owned-WAV cleanup, so a later cleanup failure cannot replace the earlier terminal notice. Both fixes await
  approval; parent330/219/193 passes are not independent closure. No audit fixes or live actions performed.

## 2026-11-22 - AudioPolicy reports a failed restore instead of swallowing it

- **Decision:** when applying a duck/mute fails part-way, the already-captured session is restored and untracked only if the restore succeeds. If the restore itself fails (COM, invalid cast or Win32 error) the session stays tracked so `Dispose` retries it, and an `IOException` carrying both errors (`AggregateException`) is thrown. Any other restore error rethrows the original apply error.
- **Why:** the old `catch { }` removed the session from tracking first and ignored the restore failure, so other applications could stay ducked or muted with no report and no retry. `IOException` is used because the callers already map COM, invalid cast and Win32 errors to it; an `AggregateException` would have escaped them.
- **Verification:** extension project builds with no errors in the isolated copy; there is no offline test for `AudioPolicy` (needs real audio sessions), so manual duck/suppress acceptance (checklist, Phase 3) stays open. Ships with the next VSIX version (0.5.10, Exp only).

## 2026-11-22 - Approved slice 2 audit fixes: marker sharing and terminal-after-cleanup

- **Decision:** Keep production PID publication unchanged. The test-only marker consumer opens with FileShare.ReadWrite
  and briefly retries sharing/incomplete-content errors within a fixed deadline; positive invariant PID parsing is
  mandatory. Regressions hold shared/exclusive writers open and publish partial content; invalid markers fail explicitly.
- **Decision:** PillRunnerBridge.Record owns the recording outcome boundary: run the shared RecordingOperation and
  non-terminal engine callback, finish owned WAV cleanup, then publish success/cancel/failure. Cleanup aggregates emit
  WorkerFailure before rethrow, overriding even an otherwise successful/cancelled/failed engine result. Check cancellation
  after cleanup; Program logs/holds the final outcome without trying to replace an already-ended request. Existing
  file-mode Transcribe retains its semantics and shares only the outcome mapper. No duplicated capture or engine code.
- **Alternatives rejected:** File.Exists as proof a marker is readable; unbounded retry; changing production PID writing;
  ending the pill request inside the recording transcription callback; reactivating an ended request after cleanup fails.
- **Verification:** Parent backend426 (new marker/terminal-order/failure-override/cancellation regressions) and runner193
  pass. Initial backend status timeout did not reproduce unchanged; cause unestablished. Fresh independent sweep pending.
  Candidate0.5.11 is BOM-free because slice2 changes the VSIX status protocol; user reports installed Exp0.5.10 from
  HEAD6364e04. AudioPolicy.cs unchanged. No Exp, install, microphone, real engine, draft/send/clipboard, staging/commit/push.
- **Independent closure:** Fresh isolated no-deploy build and one serial18-route sweep pass3,868 assertions:
  backend426/wiring219/foundation203/input-capture213/input-commit198/input-target55/input-recovery324/
  input-helper66/input-clipboard43/input-surface33/runner193/capture250/transcription96/settings432/gesture209/
  toolbar62/native626/playback220. No remaining high-confidence scoped findings. VSIX0.5.11 forbidden payloads/
  assembly references zero; source/package manifests BOM-free. Prior parent status timeout did not recur; cause
  remains unknown. No new warnings or live actions. This closes offline slice2 verification, not frontend/live acceptance.

## 2026-11-22 - Reader keeps the audio policy across consecutive paragraphs
- **Context:** User-verified in Exp 0.5.12: between paragraphs other audio briefly returned to full volume, then ducked again.
- **Cause:** `ReaderSpeechBackend.Session` released the policy on every worker `Completed` event and re-applied it on the next `SpeakAsync`; the controller reuses the same session for the next paragraph, so only the gap was audible.
- **Decision:** On `Completed`, release after a 2 s grace delay; `SpeakAsync` cancels the pending release (ticket check) and reuses the live scope. Fault, Cancel, Stop and Dispose still release immediately; the last paragraph releases after the grace delay.
- **Alternatives rejected:** Holding the scope for the whole controller lifetime (would keep other audio ducked after playback finishes); releasing in the controller (the audio policy belongs to the speech backend). Settings changes made mid-playback apply on the next Play, not the next paragraph.
- **Verification:** Builds clean; reader playback probe 220 assertions pass; 0.5.13 (HEAD plus this and the COM-layout fix) installed in Exp only. Manual check pending.
## 2026-11-22 - AudioPolicy COM layout: IAudioSessionControl2 must include the base notification slots
- **Context:** In the native reader, paragraph 1 ducked only other apps, but paragraph 2 ducked the reader's own voice.
- **Cause:** The hand-declared `IAudioSessionControl2` skipped `RegisterAudioSessionNotification` and `UnregisterAudioSessionNotification` (the last two `IAudioSessionControl` methods), shifting every later vtable slot, so `GetProcessId` returned garbage (read-only probe: pids like 1563900336). The pid 0, VS-process and worker exclusions never matched once the worker's session existed (it does not yet exist on paragraph 1).
- **Decision:** Declare the two slots. Confirmed with the read-only `scripts\agent\Watch-AudioSessions.ps1`, which then shows real pids. User-verified in Exp 0.5.12.
- **Alternatives rejected:** Excluding by executable name or process tree (hides the layout bug); skipping Begin/Release between paragraphs (not the cause).

## 2026-11-22 - Phase 5 slice 3: independent capture frontend opt-in and terminal retirement

- **Decision:** Keep the existing offline gate and Offline-only client behavior unchanged. Add exact
  VSCOPILOTCHATVOICE_INPUT_CAPTURE=1, additionally requiring Debug and RootSuffix Exp; capture selection
  takes precedence when both opt-ins are present. Require CaptureBackend capability in that mode, never
  downgrade silently. The controller is separately started and hardware still requires fresh approval/exact
  external hardware gate. The VSIX contains only presentation, pure gestures and status-only IPC.
- **Decision:** Separate five-second command acknowledgements from terminal capture/transcription deadlines
  (640 seconds after Ready, 610 after Stopped, covering external 30/600-second maxima plus cleanup).
  Failed visibly retires the current coordinator generation to Idle with a notice retained until deliberate
  retry; spontaneous Cancelled and Complete racing cancellation retire without accepting a result. Automatic
  Stopped first advances Listening to Stopping without redundantly dispatching Stop. Terminal retirement
  similarly does not dispatch Cancel back to an already-retired external operation.
- **Alternatives rejected:** Reusing the offline gate to permit hardware capability; sharing the offline
  five-second result deadline with transcription; treating Failed as success or leaving Listening stale;
  sending transcript/audio/path data over the lifecycle pipe; wiring acknowledged reader stop without a
  verified acknowledgement path. Read-aloud stop and guarded insertion/send/recovery remain separate slices.
- **Verification:** Fresh independent isolated no-deploy build and all19 serial routes pass4,087 assertions
  (capture-wiring219; existing18 unchanged at3,868), no high-confidence scoped runtime findings. New route
  includes command deadlines, cancellation-racing-Complete and clean fake-controller exit. VSIX0.5.14
  forbidden payloads/references zero; manifests BOM-free; only existing toolbar VSTHRD010 remains.
  Pre-existing packaging bundles default-bin Reader, whose hash differs from isolated Reader; equivalence
  is not claimed and that unrelated packaging rule is unchanged. All validation roots removed.
  Candidate0.5.14 is uninstalled; user reports Exp0.5.13. AudioPolicy.cs and ReaderSpeechBackend.cs untouched;
  no mic, real engine/chat/clipboard/send, Exp launch/install, stage/commit/push.
- **Supervisor re-verification (2026-11-22):** Separate isolated build of the working tree (all four projects exit 0,
  zero warnings, including the VSTHRD110 discard fix in ReaderSpeechBackend.cs) and a full 19-route sweep all pass,
  including capture-wiring 219 and wiring 219; the VSIX payload is the manifest, DLL, pkgdef and Reader only, with no
  forbidden references. No live use: the capture-mode controller requires the hardware gate, so the Exp check of
  this slice stays blocked on fresh microphone approval.

## 2026-11-22 - Computer-audio input parked as an opt-in backlog item

- **Decision:** Record system-loopback capture as a proposed backlog item, not a scheduled phase. It would be a second IAudioSource beside the microphone, off by default and behind its own opt-in. Start only after Phase 5 live acceptance.
- **Rationale:** Useful for dictating from calls, videos or tutorials, but it captures other people's audio and, unless excluded, the reader's own speech (self-feedback with read-aloud and the ducking policy). Those risks need explicit design and approval first.
- **Alternatives rejected:** Replacing the microphone with loopback (breaks dictation); always-on mixing of both sources (privacy and feedback risk).

## 2026-11-22 - Phase 5 slice 4: acknowledge owned speech-worker exit before capture Start

- **Finding:** Native reader StopAsync invalidates playback and reuses session CancelAsync, but the host's
  CancelAsync completes after writing cancellation, not after the worker stops. Worker Cancelled exists but
  idle Cancel does not acknowledge, and the host deliberately ignores confirmations of its own cancellation.
- **Decision:** Reuse native Stop/retirement and existing worker shutdown/teardown. Register native, legacy
  reader and settings Preview stop surfaces, block extension-owned launches/queued Speak while waiting/
  recording, and return a content-free local acknowledgement only after exact owned speech-process exit.
  No new speech/capture wire envelope or protected backend/audio-policy change is needed. Single-flight
  teardown verifies exit after graceful wait/owned-process kill; failure remains an explicit start blocker.
- **Decision:** Keep coordinator Starting and withhold external Start until acknowledged within five seconds.
  Revalidate on the owning dispatcher (including deadline/client/generation/cancellation) before Start;
  failure displays ReadAloudStopFailed and retires to Idle. Pending cancellation retires locally without
  external commands; late acknowledgements release obsolete pauses only. Retain speech suppression until
  matching capture Stopped or terminal/cancel retirement, not throughout transcription. Capture gate only;
  ordinary offline and reader Cancel semantics unchanged. Scope is this extension's owned workers, not
  script TTS/unrelated applications/another VS instance; no automatic playback resume is added.
- **Alternatives rejected:** Treating Cancel write/Stopped UI phase as acoustic retirement; relying on
  uncorrelated Cancelled or pipe EOF; adding a new worker stop protocol when exact owned-process exit already
  provides stronger proof; stopping unrelated processes; enabling audio/capture in devenv.exe.
- **Verification:** Offline fake-reader route61 includes actual child exit without synthesis, typed native
  stop/launch fencing, late paragraph rejection, timeout/cancel/disposal/idle checks. Existing targeted
  capture219/offline219/playback220 pass. Independent fresh no-deploy build and all21 serial routes
  pass4,259 assertions (reader-stop61, input-capture214, silent-speech110; other measured counts in README),
  no high-confidence scoped findings. Audit build emitted0warnings; VSIX0.5.15 forbidden payloads/references
  zero and manifests BOM-free. Existing default-bin/isolated Reader hash mismatch remains report-only.
  Candidate0.5.15 uninstalled; protected audio hashes unchanged; all owned validation roots removed.
  Concurrent HEADfcc8f13 adds only approved backlog documentation; runtime is unchanged. No live or
  repository-publishing actions by this task.

- **Supervisor verification (2026-11-22):** isolated fresh rebuild of the four projects; 21 routes pass (19 earlier routes plus input-read-aloud 61 and speech-worker 110, 4,259 assertions in total). VSIX 0.5.15 payload is the manifest, DLL, pkgdef and bundled Reader only; manifest is BOM-free. Diff review: the pause and kill apply only to speech hosts this process owns, are gated by the capture frontend opt-in, and report an unconfirmed exit as a failure. My build shows one VSTHRD010 warning in ChatToolbarIntegration.cs line 55; it also appears when HEAD is built in a clean worktree, so slice 4 did not introduce it.

## 2026-11-22 - Phase 5 slice 5: optional external capture pill (closure pending)

- **Decision:** Source-link the existing pure PillRunnerBridge and PillHostProtocol/model into the external
  controller, not a pill/runner assembly or the VSIX. Launch only the explicit --pill-host executable and only
  for a usable same-owner HWND. Missing/crashed/blocked hosts are content-free optional diagnostics, not
  capture/transcription failures. Bounded queues and a flushed 500 ms write deadline isolate presentation.
- **Decision:** Negotiate CaptureWindowMetadata only for the optional controller; extend Start alone with
  a strictly positive decimal HWND. Default/offline traffic and all responses retain five status-only fields.
  Malformed metadata is a protocol refusal; a missing/stale/wrong-owner handle is a no-pill operation.
  Snapshot the originating handle before the unchanged acknowledged reader-stop barrier; no chat text.
- **Decision:** Add host --capture-lifecycle mode that never requests a draft/text pattern and maps geometry
  wholly above the textbox, hiding when containment/visibility is unsafe. Existing standalone placement
  keeps its prior behavior. Complete in this mode shows a three-second transcription-complete/non-inserted
  notice directly from Transcribing; existing cancel/error notices expire after three/ten seconds. Terminal
  transitions end Listening/levels, and owner exit/disconnect shuts down all presentation immediately.
- **Alternatives rejected:** Reading even one draft character in the new capture path; silently discovering
  hosts; adding pill/Capture/runner/model code to the VSIX; using Committing/Inserting to claim a transcription
  succeeded; changing existing standalone Complete semantics; synchronously blocking capture on host writes.
- **Verification so far:** Fake-only input-pill route passes274 assertions, including actual-DLL HWND metadata,
  lifecycle/levels, optional-host loss, cancel/failure/owner/engine/WAV cleanup, geometry and timed notices.
  First probe found buffered raw stdin; explicit per-frame flushing fixed delivery. Isolated solution compiles
  but new ChatInputWiring thread-affinity warnings remain after the attempted guards. Paused for focused fix;
  zero-warning changed-file build, final full sweep, independent audit and package checks are not complete.
  0.5.16 candidate uninstalled; protected audio files unchanged; no live or publishing actions.

## 2026-11-22 - Slice 5 dispatcher fix and offline closure

- **Decision:** Remove the conditional coordinator VerifyAccess and the new getter-call pragma. Enforce
  CheckAccess explicitly at the owning ChatGesturePoc dispatcher before reading the HWND, throwing on a
  wrong-thread read. This preserves actual WPF instance affinity without introducing an inferred global
  main-thread contract through Publish/retirement/read-aloud continuations. Existing slice4 stop/generation
  fencing is unchanged. The actual-DLL regression verifies correct originating HWND and worker-thread refusal.
- **Alternatives rejected:** Broad threading-warning suppression; replacing the instance dispatcher with
  an assumed global VS thread; unrelated toolbar, protected reader-backend or audio-policy changes.
- **Verification:** Independent read-only regression audit found no scoped issues. Fresh isolated no-deploy
  VS MSBuild Rebuild has zero warnings in changed files; only known HEAD toolbar VSTHRD010:55 remains.
  One full final serial sweep passes37 routes /9,411 assertions; counts per route are in README (pill-input275,
  offline-wiring221, pill-model155; voice-runner193/capture-backend426 unchanged). Hardware/visible-pill/live
  routes excluded; existing synthesis tests use suppressed/null output. New pill test uses fake hosts/PCM/
  engines. VSIX0.5.16:484,078 bytes, zero forbidden payloads/references, known external source types absent
  from packaged DLL/Reader, packaged DLL equals fresh rebuild, source/package manifests BOM-free.
  Existing default-bin Reader differs from isolated Reader; equivalence not claimed. Protected audio hashes
  match; graphs/instructions/speech artifacts and other-agent notes preserved. Candidate uninstalled; no live,
  installation, staging, commit or push. This closes the prior offline build blocker, not live acceptance.

- **Supervisor verification, slice 5 (2026-11-22):** isolated fresh rebuild of the VisualStudio, InputController, VoiceRunner, PillHost and Reader.Tests projects; only the pre-existing ChatToolbarIntegration.cs VSTHRD010 warning appears. All 35 probe routes I ran pass (including input-pill 275, input-wiring 221, speech-options 422, reply-history 651). VSIX 0.5.16 payload is unchanged in shape (manifest, DLL, pkgdef, bundled Reader) with no Capture, NAudio, Pill, runner or controller reference. Review: the window handle is a negotiated, positive, Start-only metadata field; the controller needs an absolute .exe path to launch the pill host, checks that the window belongs to the owner process, and a missing or crashed host never fails capture. No live pill painting yet; that is the next Exp check.

## 2026-11-22 - Slice 6 approved draft fallback design (offline only, not implemented)

**Decision:** Reuse the existing pure external-helper, commit and recovery contracts without adding
types or a fake route. Design an external UIA adapter, not a native insertion API, and retain strict
no-overwrite/exact-origin admission. This is the approved fallback direction, not proof that UIA
can satisfy every guarantee. Capture/transcription, draft reads and any future mutation stay external;
the VSIX gains no Capture, NAudio, runner, controller, pill, launcher, model or delivery dependency.
Current status IPC remains content-free. No runtime behavior, manifest or protected audio file changes.

### Safety ranking and supported operations

Rank by direct target addressing and reduced dependence on global focus/clipboard, only after the
common guards below are proved. Actual pattern support on the originating composer is unverified
here; no real UIA query was run. None of these primitives supplies compare-revision-and-append.

| Rank | Option | Read/write and target proof | No-overwrite/focus limitations |
| --- | --- | --- | --- |
| 1 | ValuePattern read and SetValue | Read the complete Value from one enabled, writable, uniquely bound prompt. Address that exact element without activation or keyboard input; write only the complete expected baseline-plus-append value. | SetValue replaces the entire draft, not just a suffix. An empty/unchanged preflight is insufficient: an intervening edit can be erased while final read-back still matches. Require a verified provider-side conditional mutation guard; otherwise refuse. Provider focus behavior must also be verified; no SetFocus or activation workaround. |
| 2 | TextPattern read plus clipboard paste | Read the complete DocumentRange; TextPattern itself cannot insert. A separately approved paste operation needs a verified collapsed caret at the document end, the exact still-focused prompt and unchanged owning foreground window. | Paste can replace a selection or hit another control after focus changes. Never select-all, clear or replace selected text. Require a mutation-boundary revision/selection/focus guard; checking immediately before Ctrl+V is not atomic. Clipboard preparation/restoration introduces additional failure and privacy risks. |
| 3 | Synthetic text keys | Read the complete draft through a supported value/text pattern, then dispatch only to the independently verified original focused prompt with a collapsed end caret. | Key/layout/IME/shortcut and partial-dispatch risks are greatest; Enter is not text insertion, and Ctrl+Esc can be global. No activation, caret-repositioning keys, special-key send fallback or automatic retry. Without an action-boundary guard this is inadmissible. |

The prior `Insert-ChatDraftUia.ps1` exploration can reactivate Exp and has non-atomic checks; it is
not a production `RevisionGuardedAppend` implementation. No script/toolkit changes or execution
are part of slice6. Unsupported patterns/read failures are explicit refusals. Select a backend before
an attempt; after any possible mutation, never retry via a lower-ranked mechanism.

### Origin, baseline and focus proofs

- Freeze one Start transaction: request ID, verified VS process/instance identity, native
  `CommitOrigin` session/client/epoch, HWND, bounded non-content prompt identity and Start revision.
  Pair the HWND with the original process lifetime; a recycled handle or identical caption is not
  identity. A shared AutomationId/Name is not a unique prompt identity. Replaced UIA elements/chat
  epochs invalidate the binding rather than silently reacquiring whichever input is active.
- `ExternalDraftBinding.SameTarget` expresses instance/origin/HWND/prompt equality. The external
  implementation must establish that those fields describe the same real composer, using verified
  metadata and element ownership, not labels or the pill's anchoring HWND. The capture protocol's
  session GUID identifies an IPC session, not the originating conversation. Metadata bridge
  revisions remain advisory unless their complete mutation coverage/boundary is proved.
- At Start, privately read the entire draft in the external adapter. Before append, require the
  same baseline and Start revision, known trust, editable prompt and known idle chat. Empty at Start
  is safe only while still unchanged. A draft edited then emptied/reverted must fail its revision
  guard even when the current text equals the baseline. Hash equality, repeated stable reads and
  observer polling cannot prove that no edit occurred or that a next write is still safe.
- Preserve user focus: require the original foreground window and actual focused composer, never
  SetForegroundWindow, Activate, SetFocus, click, tab-switch or Ctrl+End to reacquire it. Record
  observations again before/after each effect and fail closed on unknown/change. These observations
  detect some races, not all: a focus change after preflight requires an independent action-boundary
  guard. An adapter must not claim a later focus check can undo misdirected input or stolen focus.
- All successful methods preserve the entire baseline and append only the chosen payload. An
  unchanged nonempty baseline may be appended to, never replaced by transcript-only text; it always
  disables automatic send. Compute any separator once as part of the append payload, not ad hoc in
  each transport. A failed preflight has no effects; there is no clear/rollback of user draft text.

**Non-atomic boundary:** Plain ValuePattern, clipboard paste and synthetic keys cannot prove the
required no-overwrite/exact-origin guarantee across their read/action gap. A local lock serializes
this adapter, not the user's editor. Exact final text can hide an overwritten intervening edit.
Keep these backends `LegacyUiaUnsupported` unless an independently verified conditional operation
enforces the frozen revision/origin/focus at the mutation boundary. Fakes may advertise
`RevisionGuardedAppend` to test policy, but do not establish a live capability. Best-effort manually
approved UIA experimentation is a distinct future decision, not an implicit relaxation here.

### Exact acknowledgement and smallest reusable contract

- Use `IExternalDraftHelper.Inspect(origin)` and `Append(ExternalDraftRequest)` unchanged. The
  external per-chat adapter holds a single frozen active request context while calling its existing
  `ChatCommitSession`; helper request ID must be the same commit ID, never a new delivery attempt.
  Baseline text, selected payload and full expected read-back are private adapter memory, not new
  public DTO fields, capture pipe frames, diagnostics or persistent files. A future helper can live
  inside the external controller; this design adds no separate transcript transport.
- `ExternalDraftContract.Append` checks backend, exact binding, trust, Start revision and readiness,
  then validates `ExternalDraftReply`: matching request/binding, Inserted, MutationAttempted,
  AppendOnly, ExactReadBack=true and an advancing NewRevision. The helper must compare the complete
  actual draft to baseline plus append payload, not merely find the transcript somewhere in it.
  Default comparison is ordinal full-string equality. Only a separately verified provider rule may
  normalize CRLF/lone CR to LF on both sides; no trimming, whitespace collapsing, Unicode rewriting,
  lost prefix or duplicate suffix can count as success.
- Revalidate binding/focus and read the same prompt after the action within a bounded deadline.
  Provider output must be complete, not accessibility Name/placeholder, truncated text or stale
  cached data. Then `ICommitTarget.VerifyAppended` provides the existing second policy check; it
  must reuse the transaction's full expected-draft receipt, not search for a substring.
- RevisionMismatch/Busy/Unreachable/Failed assert no mutation. An attempted/partial write, thrown
  provider call, timeout, lost/wrong/late acknowledgement or incomplete/mismatched read-back cannot
  use those statuses as a success-shaped or no-effect fallback. Propagate throw/null uncertainty
  into the existing policy, retain the transcript, warn it may already be present and never retry.
  Correlated read-back verifies the observed result, not the missing atomicity guarantee.

### Send remains independently default-off

The future external request producer sets `CommitRequest.AutoSend=false` unless a separate explicit
send authorization and a proved send adapter are present. Capture/pill gates do not grant send.
Reuse `GuardedCommitPolicy`: only completed, fully verified insertions can reach send; review-only,
pre-existing/unknown drafts, cancellation, changed origin, busy state or changed post-append revision
prevent it. A fresh before-send inspection must equal the verified NewRevision and exact full draft,
with unchanged prompt/focus. The adapter additionally enforces these at the Send action boundary;
the current policy's inspect-then-Send sequence alone is not atomic.

Prefer a uniquely bound Send control's supported InvokePattern over Enter/global keys, but Invoke
also needs a proved conditional origin/draft guard and same-request acceptance evidence. A cleared
draft or a new busy indicator alone is not acceptance proof. `ICommitTarget.Send` returns Accepted,
Rejected or Uncertain; exceptions/lost acknowledgements are Uncertain, attempted at most once.
Never issue Enter as a retry or resend retained text automatically. Existing 4,096-ID replay/cancel
fencing remains in force; do not construct a fresh policy to bypass a decided request.

### Failure/recovery and clipboard boundaries

| Event | Existing policy/recovery disposition |
| --- | --- |
| Draft changed before mutation, including edit-and-revert | RevisionMismatch / DraftChanged; no mutation or send; retain text for Copy/dismiss. |
| Busy or unknown readiness | Busy / TargetBusy; no mutation or send; retain text. |
| Different chat/epoch/instance/prompt, focus lost, or HWND gone | Treat the original target as unavailable; never redirect or reactivate. Use the originating session's unreachable/recovery path. |
| Write/read-back uncertain | InsertUncertain or InsertUnverified; retain text with duplicate-risk notice; no retry/send/rollback. |
| Verified insert, state changes before send | Preserve the inserted draft; StateChangedBeforeSend, no send. |
| Send rejection/uncertainty | SendRejected / SendUncertain; keep the existing inserted-state notice and never retry sending. |

`ChatCommitSession` owns recovery per originating chat. For an unreachable origin, the existing
policy first tries its injected `ICommitClipboard`; confirmed Copy reports ClipboardCopied, failure
retains text with a visible ClipboardFailed notice. Changed drafts/uncertainty retain without that
automatic Copy. Reuse `GuardedClipboardAdapter` for an authorized backend, exact receipt and
thread/reentrancy checks; there is no real clipboard implementation in this slice. No false success,
silent clipboard default, text logging or attempt to paste recovery into the newly active chat.

Paste transport clipboard staging is not recovery Copy: a future transport must preserve all
supported existing formats or refuse before changing them, verify the staged data/clipboard
ownership, and restore only while it still owns the staged sequence. Never overwrite another app's
subsequent clipboard write. A fixed restoration delay does not prove paste consumed the data;
early restoration can paste unrelated previous content. Unconfirmed consumption/restoration is an
explicit failure/uncertainty, not permission to clear the draft or retry. These constraints require
new fake/live evidence when a real paste backend is authorized; the recovery Copy tests do not prove them.

Present accessible Copy/dismiss through `OriginRecoveryPresenter` on a verified originating-instance
surface, not the click-through pill. Failed Copy keeps text; detach/unavailable surface is not
dismissal. A switched chat may have recovery UI in the same verified instance without granting
insertion into that chat. A vanished originating HWND has no reachable surface there: retain while
the external session lives, do not attach its callbacks to a different HWND. Current owner-exit
shutdown is not durable recovery; no recovery after owner/controller termination is promised.
Surviving-owner UI/persistence or approved clipboard-on-exit needs separate implementation/acceptance,
not unapproved transcript files. This limitation remains a production recovery blocker.

**Alternatives rejected:** Promoting the legacy UIA script as atomic; using content hashes/poll
revisions/local locks as a compare-and-append guarantee; clearing/replacing a changed draft;
focus stealing or automatic transport downgrade; reading/passing text through the VSIX/status pipe;
blind clipboard restoration; Enter/global-key send; automatic retry on uncertain results; new pure
abstractions duplicating existing contracts; claiming live or durable recovery proof from fake tests.

**Verification/scope:** Existing helper, policy, mapper, recovery/presentation code and helper fake
tests inspected. Docs-only changes; no build or probes rerun, and no assertion counts newly measured.
No real UIA/window/chat, insertion/send, clipboard, microphone, pill painting, Exp launch/install,
DPI, stage/commit/push. Registered graph query returned `symbol not found`; source fallback used.
Checklist116 is design-drafted/in-progress, not implemented; production/live acceptance stays pending.

## 2026-11-22 - Phase 6 slice A pure queue/playback/Speaker models

- **Decision:** Add only test-linked Shared pure types over the existing immutable captured-history
  values/catalog. Speaker defaults Off; finish-current-then-latest is the queue default. No UI, speech,
  audio, process, feed, capture wiring or VSIX/runtime/manifest changes. Keep supplied Detailed/Concise
  values intact; never fabricate variants or treat caller completion as native delivery authority.
- **Queue semantics:** Keep accepted unstarted arrivals in catalog order until a start boundary.
  ReadAll selects the first without skipping; latest policies select the newest and return skipped IDs,
  retaining every history item. Switching policy before selection can still choose older deferred replies;
  already skipped/started IDs are not resurrected. Immediate switching sends one Stop and waits for its
  acknowledgement; arrivals while stopping coalesce at the next selection. Reuse catalog64/1M text-unit
  limits, exact stable-ID dedup/conflict and atomic refusal, rather than adding eviction or another budget.
- **Playback semantics:** Decisions carry a command ID separate from the reply generation. A future
  adapter must validate IsCurrentCommand on the serialized owner immediately before dispatch; late starts
  cannot escape a capture/Off/Stop fence. Acknowledgements have five-second injected-clock deadlines;
  timeout/failure stops and blocks future starts until reader silence is explicitly confirmed for reset.
  Pause keeps user intent across arrivals/policy changes. Stop and Speaker Off cancel pending speech,
  not history; Speaker On permits subsequent arrivals, never replays Off-period history. Disposal only
  invalidates the model; a future adapter remains responsible for stopping/releasing actual resources.
- **Capture semantics:** Reuse InputGestureDecision/GestureState plus the existing readAloudStopped
  acknowledgement concept, not a new worker or pipe. The same owning coordinator lifetime must supply
  monotonic capture generations. RequestReadAloudStop blocks speech, stops current playback and clears
  pre-stop pending intent while retaining history. Explicit barrier acknowledgement is not inferred from
  an arbitrary reader command acknowledgement. Starting/Listening/Stopping/Cancelling remain blocked;
  Transcribing/Idle retire without automatic resume of interrupted playback. Arrivals during capture stay
  pending until explicit Resume or a new post-capture reply. Old/unprepared/unverified signals fail closed.
  This models suppression only and does not grant permission to record or establish real worker silence.
- **Speaker scope:** Reuse SettingsIdentity, Speaker-only VoiceSettingsPatch and existing Window >
  Solution > Global > built-in Off resolution. Require an injected path and preference port, with no default
  path or concrete filesystem backend. Global/Solution remembered state belongs to that port; Window is
  model-local and expires with its instance. Use inherited/null preserves existing scope semantics.
  Update receipts must match the requested value; errors propagate rather than reset to Off. Refresh
  applies Global/Solution together only after both reads succeed. Reject reentrant/foreign-thread edits;
  preserve all other fields through selected-field patches. Fake tests never access real preferences.
- **Independent fix:** Review found completion racing a pending pause/resume acknowledgement could
  strand or resurrect a finished reply. Matching-generation terminal completion now retires current and
  command ID during Starting/Playing/Pausing/Paused/Resuming, preserving paused intent and existing
  Stopping/Failed fences. Four fake race cases verify no old acknowledgement/dispatch or repeated A and
  correct progression to B. Reviewer re-read the actual fix/tests and closed the finding.
- **Verification:** Targeted fresh-output queue533/automatic177/Speaker89 pass799 assertions; actual
  Reader/VSIX type exclusions included. Fresh isolated no-deploy VS MSBuild Rebuild has zero new warnings,
  only existing toolbar VSTHRD010:55. Final coverage uses the reusable serial runner:40 routes, including
  the preserved37 baseline routes; per-route assertion counts are in README. Existing speech routes use
  suppressed/null output; new routes use only fake clocks/readers/memory preferences. No live speech/mic,
  real chat reading, Exp install/launch, staging/commit/push. Graph resolved catalog; direct known-file
  source reads were used where the graph's filtered scope/gesture inventory did not resolve current types.
- **Alternatives rejected:** Adding policies to the VSIX now; wiring a real reader/controller/storage
  adapter; queue/history eviction; automatic old-reply replay on Speaker On or dictation end; trusting stale
  callbacks or description-only review closure; default/real preference paths or a separate Speaker schema.

## 2026-11-22 - Supervisor verification: Phase 6 slice A (offline queue, playback and Speaker models)

Independent fresh isolated rebuild of VisualStudio, InputController, VoiceRunner, PillHost and Reader.Tests (no new warnings) plus the saved offline sweep runner: 40 serial routes, 10,210 assertions, matching the agent's report. The VSIX project does not compile the new Shared files and the VSIX binaries are unchanged (0.5.16). Models are test-only; production wiring stays pending. Per the user's priority direction, Phase 4/5 blockers now come before further Phase 6 work; this slice was chosen only because no unblocked Phase 5 work existed at the time.

## 2026-11-22 - Phase 5 slice 8 external guarded clipboard recovery

- **Decision clarified before coding:** the unchanged Copy contract acknowledges text present and then
  clears retention. It has no clipboard lease/paste-consumption receipt. Automatic restoration could
  delete the only copy;10seconds describes notice duration, not expiry. User selected **Persistent Copy;
  restore only smoke tests**. Production successful recovery Copy therefore remains persistent; failed
  writes also attempt conditional rollback, never restoring another app's changed clipboard.
- **Implementation:** existing pure contracts unchanged, source-linked only into external controller and
  Tests. New guarded backend/native port uses owning STA/message-only window, bounded20-attempt/200-ms
  retry budget before effects, original owner/sequence comparison, copied supported-format bytes, all
  publication memory allocated before clearing, exact post-write receipt and close/refusal reporting.
  Persistent text replacement carries forward non-text formats. Smoke writes/verifies/restores a fixed
  synthetic marker under the same open lock. No real clipboard work outside the explicit smoke gate or
  a future gated, authorized origin-action composition.
- **Fail closed:**64formats/16MiB; refuse bitmap/palette/metafile/owner-display/private handles, unreadable
  or oversized snapshots and HTML/RTF, avoiding stale alternate text or silent non-text loss. Unicode
  comparison ignores allocator padding and auto-generated ANSI/OEM/locale only when Unicode exists on
  both sides; non-text bytes remain exact. Failed/uncertain publication is never automatically recopied.
  Snapshot/read/write/restore/close/owner/sequence reasons contain no text or paths. Native OS/delayed
  rendering calls remain non-preemptible, and failed rollback/process exit cannot promise restoration.
  Global clipboard history/cloud retention are not controlled or represented as excluded here.
- **Action scope:** gated external RecoveryActionController requires a supplied verified Exp owner,
  immutable origin registry and accessible IOriginRecoverySurface. Reuse same request/chat policy and
  displayed-request fences; report concrete backend refusal alongside the existing notice. No send.
  Registry must retain original binding for recovery, not treat active-chat identity as the Copy target.
  Fake callbacks test reachability/stale-origin refusal; no actual instance UI or authoritative completed
  transcript feed is registered. Existing status-only pipe cannot carry that data, and protected shared
  capture/pill server files are intentionally untouched. This is not live reachable-UI acceptance.
- **Validation plan:** fake-only new recovery-clipboard route plus unchanged recovery324/clipboard43/
  surface33; fresh isolated no-deploy build/full serial sweep, existing Phase6 routes preserved without
  new Phase6 work. Real smoke not run here; supervisor live Exp-machine-session clipboard/UI acceptance
  remains pending. No installs/main VS/send/DPI/microphone/stage/commit/push or manifest bump.
- **Targeted verification:** new route53 plus unchanged324/43/33 pass453 fake assertions. Independent
  audit found unpaired surrogate replacement could return false exact success; strict UTF16 validation
  now refuses InvalidText before opening, and strict publication encoding plus malformed/valid-pair
  tests are source-verified closed. Final fresh isolated Rebuild has zero new warnings, known toolbar
  VSTHRD010:55 only. Actual controller ungated smoke exits2 before native access. Real smoke unrun.
- **Final verification:** all41 serial offline routes pass10,263 assertions after the last code edit.
  VSIX0.5.16 payload/reference exclusions pass; protected sources and pure contracts are unchanged.
  Live clipboard and registered originating-instance Copy UI remain pending, not accepted as done.
- **Alternatives rejected:** timed restoration after successful Copy without retaining a second copy;
  copying text into logs/status IPC; text-only snapshot that destroys other formats; blind rollback on
  competitor sequence change; trying uncertain mutation again; claiming the supplied fake surface is a
  live registered VS action; editing other workers' CapturePill/CaptureControllerServer/PillHost files.

## 2026-11-23 Supervisor verification: slice 8 clipboard recovery adapter

- Independently verified from a synced isolated copy: five projects build with only the known VSTHRD010 warning, the full serial sweep passes (41 routes, 10,263 assertions), and the VSIX 0.5.16 payload has no Capture/NAudio/runner/pill/model files and a BOM-free manifest.
- Persistent Copy is a supervisor assumption chosen while the user was away (Copy keeps the dictated text on the clipboard so recovered text is not lost; only smoke tests and failed-write rollback restore the previous clipboard). To be confirmed by the user.
- Item 121 stays partial: no live clipboard run and no registered originating-instance Copy UI yet.

## 2026-11-22 - Phase 5 slice 7: non-blocking isolated pill, pre-warm, short-recording cancel (offline only)

**Context:** Live testing of the slice5 pill showed a late first-press pill, a pill failure that could
stall or fail capture, and a `CaptureControllerFailed` IOException on quick presses.

**Root causes:** (1) The IOException: a Stop is only honoured after Ready, so a tap yields a tiny WAV;
`RecordingOperation` passed every recording to the engine, whisper.cpp refuses input under 1 s, and
`CaptureControllerServer` maps any non-success status to Failed. Live timing (0.3-0.8 s after
CaptureStopped) matches engine and model load. (2) The old `CapturePill.Host` ran `Process.Start`
synchronously under a lock on the command loop, `Dispose` blocked up to 4 s, and the writer closed
the pipe before killing the process, so a stalled host could block the kill and be orphaned.
(3) The redirected stdin pipe is unbuffered, so the first write blocks until the host reads; a cold
WPF host starts reading late and the 500 ms write limit marked it lost (the earlier one-off WriteTimeout).

**Decisions:** The controller skips the engine for recordings under 1 s (`MinimumTranscribableDuration`,
enabled only by the controller `Program`, default off so shared `RecordingOperation`/VoiceRunner and
existing tests are unchanged) and ends them as Cancelled plus a pill `PillFailure.TooShort` notice
(3 s). The extension already treats Cancelled cleanly, so no VSIX change or version bump. `CapturePill`
is a non-blocking, fault-isolated wrapper: one worker thread per host launches the process and writes
frames from a bounded queue (queued start while cold, level lines dropped under pressure, other
overflow means lost); a lost host is killed before anything waits on its pipe; the diagnostic callback
cannot throw into capture; respawn is lazy, or immediate only when the host lived 2 s or more; the
first write gets a 10 s startup allowance and later writes 500 ms. The capture backend pre-warms the
host for the owner's main window handle right after binding; a different or invalid handle falls back
to the lazy launch (an invalid handle no longer closes a warm host). The PillHost measurer idles at 1 s
and returns to 250 ms while the pill is shown or commanded.

**Assumptions:** The engine is a per-request process, so model load happens inside Transcribing and
there is no earlier model-init stage; no new pill hint or protocol field was added (it would also break
the existing assertion that Transcribing has no secondary text). The owner's `MainWindowHandle` equals
the handle the extension sends when the chat is docked. Silent or empty-transcript recordings of 1 s or
more keep ending as Failed (existing behaviour and tests).

**Alternatives rejected:** Raising or removing the write limit globally (a hung host would never be
detected); catching the IOException in the extension (hides real engine failures); moving the minimum
into `RecordingOperation` (shared with VoiceRunner); a Transcribing secondary text; bundling or
loading the model early.

**Verification/scope:** `--input-pill-isolation-probe` 223 assertions plus the documented routes
(`--pill-window-probe` 111 and `--pill-host-protocol-probe` 265 changed by the new enum value). Fixed
offline only; live retest of first-press pill, pre-warm window match, idle cost and Start-to-Ready is
pending. No microphone, install, Exp launch, staging or commit.

## 2026-11-23 - Slice 6 offline UIA insertion adapter implemented (unwired)

**Decision:** Implemented the slice 6 design as UiaDraftHelper/UiaCommitTarget in
`src\VsCopilotChatVoice.InputController\Insertion\UiaDraftAdapter.cs` behind small observer/writer/sender interfaces, with fakes
only and `--input-insertion-adapter-probe` (548 assertions). Existing helper, policy, recovery and clipboard contracts are unchanged.
The controller project excludes the file (`Compile Remove`); only Reader.Tests links it. No real UIA provider exists, nothing is wired
or enabled by default, send stays off and policy-gated, and no live validation was done.

**Assumptions:** (1) A non-empty draft is refused by default (`DraftNotEmpty`); `AllowNonEmptyDraft` opts into the design's append
with one separator and never auto-sends. (2) Ranking is decided once at Begin among writers that declare the mutation-boundary guard and
that the observation supports (paste/keys also need a collapsed caret); falling past an inadmissible writer before any attempt is not a
downgrade, but after a possible write there is no retry, downgrade or no-effect status. (3) The one allowed attempt is consumed only when a
write is about to be issued, so a request refused earlier (stale, foreign or legacy binding) does not burn it. (4) Read-back re-reads a
bounded number of times only while the draft is unchanged or momentarily unreadable (provider lag), and never rewrites. (5) An unrestored
clipboard is reported, not treated as failure. (6) The adapter never claims atomic no-overwrite; a falsely guarded writer can hide an
overwrite behind an exact read-back, so the real writer's guard needs its own live proof.

**Alternatives rejected:** Compiling it into the controller or VSIX; a real UIA/clipboard/key implementation before approval; automatic
retry or downgrade after a possible write; normalizing read-back text; treating exact read-back as proof of no overwrite.

**Verification/scope:** Isolated no-deploy builds of Reader.Tests, InputController and the VSIX pass (known VSTHRD010 warning only). Serial
probes: insertion-adapter 548, commit 198, target 55, recovery 324, clipboard 43, surface 33. Checklist item 117 stays in progress; 119 and
122 stay blocked. No staging, commit, push, install, VS launch, microphone or real clipboard use.

## 2026-11-24 - Slice 6b real UIA provider and opt-in live smoke (offline; live smoke pending)

**Decision:** Added the real provider behind the slice 6 interfaces (UiaChatProvider, UiaStaWorker, UiaPlatform, UiaSmokeRunner, UiaRealPlatform) on the external
InputController side (excluded from the controller build, never referenced by the VSIX) and an opt-in console, src\VsCopilotChatVoice.InsertSmoke (not in the slnx, no project
references). The real UIA calls sit in one file (UiaRealPlatform.cs) that Reader.Tests does not link; everything else is tested against fake desktop/tree/elements
(--input-uia-provider-probe, 1,890 assertions). The provider attaches by explicit hwnd plus owner pid and process start time, never focuses or activates, never invokes any
button, reads through ValuePattern then TextPattern with bounded waits on one lazy STA worker, and writes only via ValuePattern.SetValue. Clipboard and key writers are explicit NotSupported.

**Honest guard / user-approved experiment:** The ValuePattern writer cannot enforce an atomic mutation boundary, so it declares EnforcesMutationBoundaryGuard=false and the
slice 6 adapter still refuses it by default (MutationGuardUnavailable). The slice 6b request explicitly approves a best-effort, non-atomic experiment, so a new opt-in
UiaInsertionOptions.AcceptBestEffortGuard admits a writer implementing IUiaBestEffortGuardWriter { PerformsBoundaryPreflight = true } (preflight in the same worker job just before
SetValue: origin, pid, element identity, revision, focus, emptiness). The report says BestEffortGuard=true and ClaimsAtomicNoOverwrite=false; send still needs a true guard. The
revision is poll-based and cannot see an edit that was made and reverted. The contract (RevisionGuardedAppend) is unchanged.

**Other decisions:** A preflight refusal is Rejected (no effect); a SetValue throw or a timeout after the job started is Uncertain; a timeout poisons the worker and later calls refuse.
A stale or replaced element latches until an explicit Rebind(); a second visible input yields PromptNotUnique. Smoke restore uses the tracked revision so a concurrent user edit is
never overwritten (

**Alternatives rejected:** Putting the smoke in the controller or VSIX; auto-focus or activation to make the chat foreground (the smoke offers --wait-seconds polling instead);
implementing clipboard/keys in this slice; claiming the preflight as an atomic guard.

**Unverified live assumptions:** Send/Stop/Cancel button names; whether the input keeps the name Ask Copilot once non-empty (bound once and cached); one FindAll cost on devenv against the
5 s default; ValuePattern vs TextPattern trailing-newline differences. The real binding is compile-checked and source-scanned only; the supervisor runs the live smoke on an Exp instance.

**Verification:** Isolated no-deploy builds of InputController, VSIX, InsertSmoke and Reader.Tests pass; probes: uia-provider 1890, insertion-adapter 568, commit 198, target 55, recovery 324,
clipboard 43, surface 33; the smoke exe prints {"smoke":"inert"...} and exits 2 without the gate. Item 117 stays in progress; 119 and 122 stay blocked.

## 2026-11-23 Supervisor verification: pill isolation fix and offline UIA insertion provider

- Both slices were built by sub-agents in separate git worktrees and merged by hand onto slice 8 (docs merged by appending dated sections). Verified from a synced isolated copy: five projects plus InsertSmoke build with only the known VSTHRD010 warning; the full serial sweep passes (44 routes, 12,948 assertions: pill-isolation 223, insertion-adapter 568, uia-provider 1,890, pill-window 111, pill-host-protocol 265).
- VSIX version is not bumped: nothing in the extension package changed. The InsertSmoke console is outside the solution and the controller build excludes the Insertion folder.
- Assumptions chosen without the user: the 1 s minimum-recording cutoff (whisper.cpp limit) ends short taps as Cancelled with a pill notice; a best-effort non-atomic ValuePattern writer is admitted only through the explicit AcceptBestEffortGuard option, so Send still needs a true guard.
- Still pending live: first-press pill, pre-warm window match and idle cost, and the insertion smoke on Exp (item 117 stays partial).

## 2026-11-23 - Phase 6 slice B: default-off external production composition

- **Decision:** Compile the slice A policies and concrete adapter composition into external Reader and
  Tests, not VSIX. No startup/native subscription or speech activation is added; all factories accept
  only the exact injected opt-in string1. No VSIX version bump, installation or live action.
- **Persistence:** Reuse ScopedSettingsStore's exclusive lock, durable temporary write/atomic replace,
  strict bounded XML reader and revision-preserving patches. Preserve its original two-argument
  constructor/default legacy behavior; add an explicit no-import overload. SpeakerPreferences pins an
  injected directory root, permits only Speaker/global/identified-solution patches, never touches a
  default path, and uses Peek for missing-read/no-write behavior. Corruption propagates without replacing
  data or resetting the last confirmed model state. Window values remain session-only.
- **Delivery authority:** Source inspection confirms BridgeResponse.ReplyFeed=false; no authoritative
  completed native reply event exists to subscribe to. The same-origin injected event-source contract
  is therefore an adapter seam, not a fabricated live feed or new UIA scraper. Existing ReplyBlock data,
  catalog identity/order/dedup/capacity rules and explicit refusal outcomes are reused unchanged.
- **Playback boundary:** Start/Pause/Resume/Stop dispatch through IReplyPlaybackReader; acknowledgements
  require exact generation/command/action and unchanged reader origin. Completion retires state commands,
  respecting paused intent. Immediate switches and close await Stop acknowledgement. The existing
  five-second Tick deadline fails visibly; the host must pump Tick. Aggregate read-aloud silence remains
  a separately supplied verified signal, never inferred from a command write or one reader stop. Native
  PlayAsync/PauseAsync/StopAsync/state/retirement binding and live acceptance remain pending.
- **Reuse/boundaries:** Extract unchanged SingleThreadGuard so Reader does not import commit/recovery
  logic. No protected capture/pill/insertion/recovery/audio file is modified. Existing settings defaults,
  UI and worker startup remain unchanged. Source-linked policies intentionally now exist in Reader;
  older isolation assertions retain VSIX exclusion and require external Reader presence instead.
- **Verification:** New isolated/fake probes77/34/107; preserved policy533/177/89, settings432, history651.
  Eight targeted routes pass2,100 assertions; fresh isolated no-deploy Rebuild has zero new warnings,
  known toolbar VSTHRD010:55 only. Final47-route serial sweep passes13,186 assertions; all previous
  routes green. UIA1,910 reflects binary-layout-dependent isolation checks, not protected-source edits.
  VSIX forbidden payload/reference checks pass and manifest is unchanged; default-bin Reader packaging
  equivalence to isolated output is not claimed. Constructor
  reflection now selects the requested arity; no settings assertion was removed. A new pause-race
  fixture was corrected to honor the existing user's paused intent rather than changing production policy.
- **Rejected:** Persisting reply text, reading real preferences in tests, legacy migration through the
  new Speaker port, treating metadata completion as native authority, wiring unverified speech starts,
  accepting stale/wrong-origin acknowledgements, or enabling toolbar/CLI behavior implicitly.

## 2026-11-25 - Slice 6c clipboard-paste mechanism after the live PromptReadOnly finding (offline; live smoke pending)

**Finding:** The first live smoke on an Exp chat input refused with PromptReadOnly: the real input exposes TextPattern only (valuePattern false, textPattern true, enabled,
focused, draft empty, one Send button), so a ValuePattern writer cannot work. The only viable mechanism is focus-then-clipboard-paste (Ctrl+V).

**Decision:** UiaChatProvider gains a best-effort ClipboardPaste writer, present only when UiaPasteServices is supplied (default none: the previous behaviour is unchanged and
the capability report says clipboardPaste NotSupported). It admits only an empty draft read through TextPattern, an enabled, focused, foreground input, the same pid/hwnd and
process start, no busy chat, a plain caret at the end and no selection. The paste runs as one worker job: preflight, save the clipboard, set the text, re-run the preflight,
send Ctrl+V, bounded TextPattern read-back that the draft equals the text. Send is never pressed or invoked. It declares EnforcesMutationBoundaryGuard=false and is admitted
only through AcceptBestEffortGuard; the report says BestEffortGuard=true, ClaimsAtomicNoOverwrite=false. PromptReadOnly now means only that TextPattern reports a read-only
document; an unknown read-only flag is treated as writable because the exact read-back is the proof.

**Clipboard:** The task named an existing RecoveryClipboard abstraction; none exists (the existing contract is ICommitClipboard). IUiaPasteClipboard extends it with Save and
Restore instead of duplicating a clipboard layer. The real implementation (UiaRealInput.cs, compiled only into InsertSmoke) is a strict text-only whitelist; any other format
(for example HTML or RTF copied from Visual Studio) makes Save refuse with ClipboardUnsupportedFormats and nothing is touched. Restore happens only after the draft read-back
proved the paste was consumed and only if the clipboard sequence number is unchanged; an unverified or uncertain paste leaves the clipboard for recovery, and persistent-recovery
mode never restores. The key sender can send only Ctrl+V, Ctrl+A and Delete, checks the foreground window, refuses while a modifier key is down and releases Ctrl after a partial send.

**Smoke clean-up:** The smoke clears only the marker it inserted: select-all, then delete, each only while the draft still equals the marker exactly (re-read between the two keys);
anything else is left in place and reported (status restore-failed), and an unrestored clipboard reports clipboard-not-restored. The JSON line adds pasteStage, clipboardChanged,
clipboardRestored, clipboardLeftForRecovery, markerClearKeysSent, textReadOnlyKnown and textReadOnly (content-free).

**Alternatives rejected:** Typing the text with synthetic keys (no atomicity, layout dependent); auto-focusing or activating the chat (the smoke still offers --wait-seconds);
a free-form key API; restoring the clipboard before the draft read-back; claiming the poll-based revision as an atomic guard.

**Verification:** Isolated no-deploy builds of InputController, VSIX, InsertSmoke and Reader.Tests; probes: uia-paste 361 (new), uia-provider 1912, insertion-adapter 569,
commit 198, target 55, recovery 324, clipboard 43, surface 33. Fixed by the new probe: the smoke result captured the clipboard facts after computing its status. Unverified live: whether
GetSelection on an empty WPF editor returns a range, foreground and focus at Ctrl+V time, and whether the real clipboard sequence check holds. The real clipboard and SendInput
code is compile-checked and source-scanned only; item 117 stays in progress and the live paste smoke is still pending.

## 2026-11-23 - Supervisor note: paste mechanism merge
Merged from worktree wt-insert into main on top of Phase 6 slice B. Supervisor-measured counts in main: --input-uia-paste-probe 361, --input-uia-provider-probe 1,989 (higher than the 1,912 above because main compiles more files into the isolation scan), --input-insertion-adapter-probe 569. InsertSmoke needed the SingleThreadGuard.cs include after slice B moved it into GuardedCommitPolicy's dependencies. Live finding recorded above: PromptReadOnly on the real Exp input. Supervisor also ran the gated real-clipboard recovery smoke on a plain-text clipboard (PASS, original text restored); with an HTML-bearing clipboard it refused UnsupportedFormat and left the clipboard unchanged. The live paste smoke has not run yet.

## 2026-11-23 - Live paste smoke passed on Exp (supervisor)
On a fresh Exp instance with a new chat session, the chat input clicked and a plain-text clipboard, InsertSmoke returned status ok: mechanism TextPatternClipboard, capability verdict BestEffortClipboardPaste (valuePattern false, textPattern true, clipboardPaste Supported), readBackExact true, markerClearKeysSent true, restored true, clipboardRestored true, sendInvoked false, 6.3 s. The input showed its empty placeholder afterwards. Still unproven: repeated runs, a draft the user typed, HTML/RTF clipboards (refuse by design), a busy chat and production wiring into the controller. Item 119 stays in progress.

## 2026-11-23 - Phase5 slice C: default-off external capture-to-insertion wiring

- **Decision:** Compile the existing insertion adapter/provider/STA and native clipboard/key bindings into external InputController, with separated InsertionRuntime composition. Preserve InsertSmoke source links and default provider/smoke behavior. No Reader/VSIX packaging, protected pill/audio source or version change. Program creates the runtime only in capture mode with exact INPUT_INSERT=1 plus INPUT_CAPTURE=1; offline mode remains unchanged.
- **Identity assumption:** Status IPC supplies HWND and owner, not chat identity. Reuse the current-user, kernel-peer-verified metadata client and BridgeCommitMapper; require a sole supported target, freeze instance/session/client/epoch/native revision before recording, and recheck it plus the frozen UIA input binding before insertion. The existing Debug/Exp METADATA_POC bridge must already be enabled. It has no explicit HWND-to-chat association; sole target plus unique input is a conservative assumption, not live proof. Missing/ambiguous metadata refuses insertion and retains explicit recovery instead of inventing an origin.
- **Effects:** Admit only the existing AcceptBestEffortGuard empty-draft path. ValuePattern and clipboard-paste writers retain their own boundary preflight/read-back; no retries/downgrades or Send. Focus runs through an injected guarded port, checks owner/lifetime/HWND/foreground/frozen runtime key/visibility/enabled state before and after, and the real clicker additionally proves hit-point containment in that input. It never activates VS, clicks Send or reads a different chat as fallback.
- **Cancellation audit:** Independent review caught terminal sealing before metadata/focus preflight, then an accepted-Cancel CAS/token-publication race. Keep request cancellation active through provider preflight; atomically admit immediately before ValuePattern write or clipboard publication (first mutation). Accepted cancellation state is authoritative even before token publication. After mutation admission, a late Cancel is honestly Ignored; it cannot claim to undo clipboard/input effects. Fake barriers cover preflight cancellation, cancellation during clipboard save, accepted state before token publication and admitted-mutation completion.
- **Recovery:** Reuse unchanged ChatCommitSession, OriginRecoveryPresenter and GuardedClipboardAdapter. Suppress the policy's automatic unreachable Copy; publish only a manual Copy callback on a standalone external non-activating Copy/Dismiss form. Failed Copy retains text, successful Copy is persistent, presentation failure reports explicitly and retains text for presentation-only retry. Pending recovery rejects another recording; cancel retires forms/session, owner/controller exit releases in-memory text. Native originating-instance UI embedding and crash persistence remain absent.
- **Limitations:** UIA is non-atomic; no no-overwrite guarantee beyond the approved best-effort checks. An uncertain paste can leave text in draft/clipboard; do not retry or claim unconditional restoration. Metadata association, real focus/keyboard reachability/recovery UI and controller insertion remain unverified live. The earlier passing standalone Exp smoke is not production acceptance. Send is absent/off; checklist117/119 remain partial.
- **Verification:** Fresh isolated no-deploy solution Rebuild and standalone InsertSmoke restore/Rebuild pass with zero new warnings (known toolbar VSTHRD010:55 only). One final49-route serial sweep passes13,937 assertions; coordinator301, provider2002, paste363, adapter563 and backend426 use fake desktop/clipboard/keys/PCM/engine sources and temporary paths only. Both audit issues are fixed and independently rechecked; all earlier routes and VSIX payload/reference/type exclusions pass, packaged DLL matches the isolated build. No live UIA/clipboard/microphone, smoke, VS/Exp launch, install, stage, commit or push.

## 2026-11-23 - Phase6 slice D: offline external Reader entry and native-event seams

- **Decision:** Reuse ReplyPolicyRuntime/ReplyDeliveryAdapter/ReplyPolicyDriver through a ReaderReplyBinding and injectable IReaderReplyEntryPoint. The external ReaderWindow supplies existing Start/Pause/Resume/Stop, actual-state acknowledgements and reply-generation completions/failures. Exact injected opt-in1 is required while stopped; no CLI/startup environment consumer or concrete native provider is selected, so default legacy autoplay and toolbar state are unchanged.
- **Native authority:** INativeReplyEvents is a provider contract, not a claim that the current metadata bridge provides a reply feed. BindNativeReplyDelivery marshals completed-event snapshots onto the owning Reader dispatcher. Snapshot validation uses the existing catalog; accepted backlog is bounded128, ordering/deduplication/capacity remain existing catalog/policy responsibilities, origin changes and invalid events report content-free refusal. Synchronous replay waits for a consumer; late callbacks are inert and scheduler/consumer faults unsubscribe then propagate.
- **Version/pause:** Prepare validated paired documents in memory before changing presentation. Load the existing remembered choice; absent Concise never writes preferences. Preserve section identity and paused current-reply switching, forward its user pause to policy, and route opted-in Play/Pause/Stop through the driver. Immediate policy retains the existing user-pause latch: newer arrival may retire paused speech, but cannot automatically start the replacement. Enabling Speaker never replays old replies.
- **Acknowledgement/cleanup:** Do not equate a submitted speech operation with Speaking/Paused/Stopped. The existing heartbeat runs model deadlines and shows driver failure. Failed playback that has verified Stop can detach without clearing its reason. A timed-out Stop remains unverified until the external host actually disposes its speech instance; only that Closed path calls ReaderDisposed to finish detachment. No capture/read-aloud signal source is newly wired live.
- **Packaging:** Explicit isolated OutDir selects the freshly built Reader exe/config for VSIX payloads; default builds retain their existing directory. This closes the stale-default-bin validation caveat without adding a runtime dependency. Manifest version is unchanged; required packaging metadata is separate from the four permitted runtime files.
- **Assumptions/alternatives:** Offline binding factories, not a new native reader UI or automatic reopen feature, are the approved delivery surface. Native source authority and live lifecycle remain pending. Rejected: selecting a live UIA/native scraper, importing real user preferences into tests, treating Cancel submission as acknowledged silence, routing speech into devenv, or enabling playback from an environment variable alone.
- **Approved audit fix:** Restore the legacy visible Detailed fallback for corrupt, IO-failed or access-denied delivered-reply preference reads. The narrow helper preserves saved bytes and reports the original error; programmer/notice failures still propagate. Regression cases use owned files and injected exceptions only, never real preference permissions.
- **Offline evidence:** One final51-route serial sweep after the last code edit passes14,037 assertions; new fake binding56/subscription25 and existing driver107 remain green. Fresh no-deploy Rebuild passes, zero new warnings (baseline toolbar55 only); archive allowlist, all four runtime file hashes, manifest prefix60/80/97 and forbidden assembly references pass. Manifest remains0.5.16. Independent focused recheck of the approved preference fix reports no significant issues. Full per-route counts are recorded in README. No live microphone/chat/clipboard/VS/Exp, audible speech, Send, installation, stage, commit or push.

## 2026-11-23 - Slice E: offline reopen lifecycle and acceptance guards

- **Chosen scope:** Advance Phase6 automatic reopen plus its focused Phase7 cleanup and reusable package/full-sweep checks in one external-only change set. Defer broad capture/process/handle/clipboard cleanup; no live/default activation or final release acceptance is implied.
- **Reopen contract:** Exact injected opt-in1; reuse ReplyDeliveryAdapter and the existing immutable bounded catalog. A fresh accepted same-origin completed reply may create one injected host. Speaker Off, pause or dictation suppress opening; old/duplicate/conflicting/rejected replies cannot reopen. Dismissal permits only a fresh future reply. Presentation failure latches without automatic retry. A concrete host factory and authoritative native reply source remain absent.
- **Presentation and intent:** A current-generation ShowWithoutActivation acknowledgement must assert unchanged focus within five seconds before any reply delivery. Pending accepted replies retain order and immutable data, rather than coalescing away ReadAll history. A local context carries pinned absolute preference paths and current Speaker/pause/dictation intent; the future host must apply them to existing playback/version semantics. No new preferences are read/written by the coordinator and no text/path crosses IPC.
- **Cleanup:** Inject a dispatcher-owned timer and host lease; detach before disposal, fence obsolete factory results/callbacks, clear pending/catalog on shutdown and attempt remaining cleanup even if timer disposal fails. Expected host cleanup failures report content-free failure; unexpected programmer/timer errors propagate. Fake disposal counts prove this seam only, not real OS handle/process cleanup.
- **Packaging:** Extend Test-VsixInstallation with a backward-compatible Build parameter set instead of saving a near-copy verifier. Default boundaries: four runtime files plus existing packaging metadata, build hashes, manifest60/80/97, identity/version and forbidden assembly references. Report bytes; do not invent a size budget. Tests mutate local archives and verify legacy installed-mode behavior without installation.
- **Approved audit closure:** Terminal failures initially retired only the host while retaining source/timer/catalog ownership. With user approval, fully dispose the coordinator on terminal failure (including host cleanup failure), preserve its failure notice and fence all saved callbacks. Ordinary successful dismissal still retires only the host so a fresh reply may reopen. Tests verify source0/timer1/disposed catalog, no callbacks after failure and cleanup completion even when timer disposal throws. Independent focused recheck closes the finding with no significant new issues.
- **Verification/limits:** One final54-route serial sweep after the last code edit passes14,159 assertions; fake reopen31/cleanup58/package15 and all earlier probes pass. Provider isolation inventory now2039; all other prior counts are unchanged. Fresh isolated no-deploy Rebuild passes with zero new warnings (baseline toolbar55 only); actual package/hash/reference/prefix checks pass, version0.5.16,568,558 bytes. Documentation/backtick-corruption and whitespace checks pass; dashboard regenerated. Real reopen/focus, broad cleanup and final all-production-wired/live acceptance stay partial; no audible speech/mic/clipboard/chat/VS/Exp, Send, stage, commit or push.

## 2026-11-23 - Slice F: explicit failures and all-owned-resource retirement

- **Decision:** Review source-owned catch/fallback and diagnostic boundaries without mechanically removing catches. Preserve typed refusals, expected cancellation, optional pill degradation and the legacy visible Detailed preference fallback. Functional result surfaces remain distinct from diagnostic logging; CLI failures report fixed context, exception type and HRESULT rather than messages/stacks that can contain private text or paths.
- **Ownership:** Failure notification must not prevent owned-worker retirement or remaining subscriber notifications. A failed output drain cannot become successful partial transcription. Cleanup is attempted for every owned resource before aggregate failure is propagated; bounded fake process tests do not claim that a failed native cleanup always succeeds.
- **Reader boundaries:** All native subscription scheduling paths retire the subscription on dispatch failure. Reopen construction uses the same full disposal path if synchronous reply replay fails after acquiring its timer. Read-aloud stop gathers synchronous callback failures while still stopping other readers and owned workers, and cannot acknowledge recording admission as successful on any failed stop.
- **Frontend:** Native cancellation retains a failure notice instead of unconditional Cancelled. Deferred audio restoration reports a content-free diagnostic. Settings/package/metadata teardown attempts remaining ownership after failures; settings close cancels pending discovery/preview launch, flushes pending preferences and prevents stale callbacks from restarting saves/timers. No AudioPolicy behavior, production gate or live reply source is changed.
- **Further traced boundaries:** Reader close fences callbacks before attempting every source/timer/speech/final-driver operation. ReplyPolicyRuntime marks disposal before aggregating source and driver retirement, so unsubscribe failure cannot leave playback active. Invalid-colour fallback still keeps the old colour and permits unrelated saves, but its notice is no longer overwritten by Saved; failed scope refresh does not report successful discovery/reset.
- **External outcomes:** Failed output drains cannot deliver partial text as Completed. Cancellation/timeout needs verified process termination; otherwise the result is Failed. Requested transcription cancellation stays Cancelled. Pill stdin faults exit nonzero rather than appearing as normal EOF. Worker diagnostic Error payloads and runner option/startup errors are content-free; callback failures cannot skip later subscribers or owned-worker teardown.
- **Independent review findings:** F1: completed capture failure containing TimeoutException was confused with pending cleanup and retained ownership after discarding the session (medium lifecycle risk, several-hour estimate). F2: cancelled stop fan-out did not observe late AggregateException diagnostics (small/low risk). F3: subscription replay could throw after event attachment, before the caller owned an adapter, leaking the subscriber (medium callback risk, several-hour estimate). F4: one throwing source event removal skipped remaining capture cleanup/completion (medium cleanup risk, several-hour estimate). All are within the approved error/cleanup scope; fixes retain pending cleanup ownership, independently attempt event removal/cleanup, roll back failed subscription initialization and observe every admitted late stop error. Final recheck remains pending.
- **Protocol distinction:** The existing speech-worker malformed-input contract reports Error/EOF with exit0; speech-option regression coverage explicitly expects it. Host callers do not interpret that process exit as speech success, so this established contract is preserved rather than mechanically changed.
- **Outer-runtime recheck:** F5: ReaderReplyRuntime mutated its disposal/pause-registration state before the inner dispatcher guard rejected a wrong-thread call (1-2-hour estimate, low risk). F6: a policy cleanup error skipped entry-binding disposal even when the driver had already closed (1-2-hour estimate, low-to-medium risk). The outer guard now runs before any mutation, and cleanup independently attempts conditional binding retirement while preserving both errors. Tests go through the actual returned outer runtime, not only the shared helper; wrong-thread rejection preserves current-reply pause switching, and combined delivery/entry errors still leave zero subscribers immediately. Entry-attachment construction also rolls back before propagating failure. Final compiled recheck remains pending.
- **Cleanup/reporting clarification:** Locked owned-WAV deletion remains failed and retryable with retained path evidence, not Cancelled/success; foreign collision files are never deleted. Optional orphan sweeping/pill reporting attempts fixed stderr/Trace diagnostics, records atomic sink/callback failure evidence and cannot fail capture solely because all logging sinks are unavailable. NativeCleanupPending reports actual driver-task liveness instead of inferring it from TimeoutException; only genuine pending native cleanup retains the session/thread-affine mutex for caller retry. Each capture event removal and RecordingOperation's additional Ready removal is independently recorded before remaining retirement/completion. Permanently blocked native calls and the existing pre-job-assignment child-spawn race are explicitly unresolved native acceptance risks.
- **Runner integration F7:** Windows PowerShell Stop preference treated expected native stderr as a terminating error before exit/PASS checks (under-one-hour estimate, low risk). Scope Continue only around native collection, restore Stop in finally, preserve every output line and retain strict nonzero/single-summary validation. The new fake-executable fixture proves stderr+exit0+one receipt succeeds, exit7 with PASS fails, and absent/duplicate summaries fail;6 assertions, no production fake bypass or recursive full sweep. The initial fixture default-path failure was corrected by resolving PSScriptRoot after parameter binding; the five remaining targeted routes then pass687 assertions. Final full sweep remains pending.
- **Alternatives rejected:** Broad silent catches, logging raw exceptions, substituting partial stdout for completed transcription, claiming submitted Stop as acknowledged silence, removing approved preference/capability fallbacks, or exercising a real microphone/clipboard/VS instance to prove fake logic.
- **Verification:** New fake error-boundary and external failure/cleanup routes plus expanded existing routes are registered in the serial runner. Final independent review, fresh isolated build, full serial counts and strict VSIX evidence remain pending at this intermediate documentation snapshot. The manifest stays0.5.16; no live/Exp/install/Send/microphone/stage/commit/push action is authorized or performed.

## 2026-11-23 - Slice F final measured verification and review closure

- **Decision:** Complete the offline source error/logging review; keep live-dependent Phase6/7 cleanup, reopen, playback and final-release acceptance partial. No gate/default behavior changes or native reply source are enabled. Preserve the prior intermediate findings above as history rather than rewriting them.
- **Measured results:** One final serial sweep after the last code/script edit passes57 routes/14,430 assertions. New routes: error-boundaries26, external-failure-cleanup155 and offline-sweep6. Expanded binding68/subscription29, delivery40/driver111, reopen31/cleanup61, read-aloud73 and settings439 pass; every earlier route passes. README records all57 measured counts.
- **Build/package:** Fresh isolated no-deploy solution Rebuild passes with zero changed-file warnings; only the untouched toolbar line55 VSTHRD010 remains. Strict actual VSIX verification passes version0.5.16,574,702 bytes, exact four runtime files plus required metadata, all four fresh build hashes, forbidden assembly references and manifest60/80/97. No Capture/NAudio/runner/pill/launcher/controller/engine/model is bundled or referenced by the VSIX.
- **Independent review:** Source recheck closes F1-F7 with no remaining scoped finding; targeted rechecks total979 assertions. Final documentation/dashboard parity is reviewed separately against the measured sweep/build/package evidence. NativeReaderView/AudioPolicy and protected graphs/instructions remain unedited by this slice; the user's slice E Exp checks and separate accessibility work are outside this offline verification.
- **Limits:** Owned fake processes/WAVs and injected clipboard/settings sources do not prove hardware unplug, native permission/kill/wait failure, real VS exit, clipboard/focus races or final release acceptance. Permanently blocked native calls and the existing pre-job-assignment spawn race remain risks. Existing external speech tests suppress audio. No live/Exp/install/Send/microphone/stage/commit/push action.
- **Final parity closure:** Independent recheck verifies all57 README counts/registrations/receipts and all114 checklist/dashboard item texts/statuses (86 complete,17 active,4 blocked,7 open;75%). No remaining in-scope defect; older unrelated pill summary counts and the baseline toolbar warning are report-only. Source stays frozen for integration. Supervisor-reported additional whole-solution/InsertSmoke builds passed; their independent F sweep is outstanding, and separate accessibility/Settings3-route/1,146-assertion evidence is not added to F totals.

## 2026-11-23 - Slice G2 control accessibility (offline; version stays 0.5.16)

- **Decision:** Mic keyboard operation is guidance only: the mic keeps mouse-only hold-to-record and its ToolTip/HelpText name the configured Left/Right Ctrl hold key, require keyboard focus in the attached Copilot Chat input and state that Enter or Space on the button does not record. The accessible Name is unchanged. The existing private RecoveryForm gets static automation names, accessible name/description/role, tab order status/Copy/Dismiss and CancelButton bound to Dismiss, edited in place. The pill source was already correct (AutomationProperties.Name = Primary[. Secondary] per state), so only tests were added.
- **Rationale:** Enter/Space as a hold would rely on key auto-repeat and could bypass the identity, availability and ownership gates that the mouse and Ctrl paths enforce. Static form/button metadata contains no transcript or path; the status label keeps its displayed content-free notice as its accessible name. Extracting or widening the private form only for testing would change product structure for no behaviour gain.
- **Alternatives rejected:** Click or Space/Enter activation of the mic; a pill live region; making RecoveryForm internal or extracting it; claiming Escape works because CancelButton.PerformClick succeeds (it is not an Escape test and a hidden form may refuse it); promising Alt+Tab access to the non-activating form.
- **Verification:** Initial agent nine-route run passed 1,353 assertions. Independent review corrected offline guidance to explicitly promise no microphone and made the recovery probe STA thread background, so timeout cannot retain the executable. Supervisor no-deploy build and ten routes pass 1,576 assertions: mic267, recovery-form25, pill-window150 and unchanged adjacent routes including offline-wiring221. The VSIX stays0.5.16 with only the DLL, pkgdef, Reader.exe and config; final integrated sweep remains separate.
- **Limits:** Physical Escape, keyboard reachability of the recovery window, Narrator output and label-change announcements are live-unverified; checklist accessibility item stays open.

## 2026-11-23 - Isolate scoped settings before native-preview acceptance

- **Decision:** Resolve the package store through the existing native Debug/Exp preview gate. A separately explicit `VSCOPILOTCHATVOICE_SETTINGS_ROOT` pins global and solution settings to that fully qualified directory, disables legacy import and refuses invalid roots. Main, Release and inactive/unconfigured previews keep existing defaults.
- **Rationale:** Package initialization loads global settings even without opening Settings, and VS may restore a persisted Settings pane before initialization finishes. Isolating only the reader-version file cannot protect shared scoped settings. The same store factory now covers both initialization and restored panes without copying user preferences.
- **Alternatives rejected:** Launching first and restoring user preferences afterward, relying on the Settings pane remaining closed, or resetting the experimental hive. A general production settings-path override is unnecessary; reuse the accepted preview gate instead.
- **Limits:** This enables only safe isolated settings acceptance, not microphone, insertion, automatic playback or a production reply source. Missing reads can create lock files, but no settings XML or legacy import. Live acceptance and final integration evidence remain separate.

## 2026-11-23 - Explicit reply ingress before native automatic playback

- **Decision:** Implement the plan's explicit supplied-reply path as a separate Debug/Exp/native-preview opt-in endpoint. Reuse user-only pipe ACLs, kernel peer identity, bounded framing, native metadata identity/epoch and the existing immutable catalog; do not extend the metadata-only protocol with text or claim an automatic Copilot feed.
- **Rationale:** Existing native metadata proves a target, not completed reply content or paired variants. The explicit producer supplies completed Detailed/optional Concise and a stable reply ID; current native trust/idle/epoch is recaptured before admission. Added acknowledges memory retention only. Missing native authority refuses instead of adopting a guessed HWND, transcript hash or foreground target.
- **Presentation:** Manual Reader opening selects only a sole current target, awaits existing Stop, revalidates origin and reader operation after asynchronous work, and reuses the native view/external speech controller. Reopening the same retained reply preserves position. Saved Concise and paused current-reply version switching remain unchanged. No automatic focus/Show, Speaker policy or synthesis is added to the IDE.
- **Alternatives rejected:** Promote UIA transcript polling to a verified production source; inject text into the metadata endpoint; use the external synthesis-owning ReaderWindow as the production presentation; silently install/update the companion skill; announce Added as playback or Send success.
- **Scope/acceptance:** Candidate0.5.17; final integrated explicit contract/inbox/real-pipe/actual-sender116, native actual-DLL632 and unchanged metadata136 pass. The sender checks a content-free instance greeting before transferring content. Independent review, including that greeting, reports no significant findings. A fresh no-deploy Rebuild and strict package guard pass. These checks do not prove live native delivery, automatic capture/reopen, real reply-version correlation or hardware acceptance; the full serial sweep and native acceptance remain separate gates.

## 2026-11-23 - Share external measured levels with the native Mic

- **Decision:** Negotiate optional CaptureLevels/CaptureWindowLevels and BindLevels; send a bounded integer0-1000 Level from the same RecordingOperation source already driving the external pill. Coalesce to one latest value on each side, retaining existing peer/session/generation and command-deadline guards. Reset on every capture retirement and toolbar detach.
- **Rationale:** Native presentation needs amplitude without referencing Capture/NAudio, transferring PCM or creating a second recording source. Fixed outline, animated clipped fill and separate recording highlight distinguish measured silence from not recording. Older capture endpoints remain usable without telemetry; old frontends safely refuse an unfamiliar advertised capability.
- **Alternatives rejected:** Poll a microphone inside devenv, send audio or transcript over the status pipe, enqueue every sample, let levels acknowledge Start or prolong its deadline, or display synthetic amplitude when none is available.
- **Verification/limits:** Final integrated backend446/capture-wiring426/toolbar67/offline-wiring241/pill290/read-aloud73 pass1,543 assertions. Includes scalar bounds, wrong peer/session, future/pre-Ready/late generations, unchanged acknowledgement deadline, same-source pill parity and reset/teardown checks. Combined with explicit/native/metadata routes, nine routes pass2,427 assertions. Live microphone, visual/High Contrast/Narrator and Exp0.5.17 runtime acceptance remain open.

## 2026-11-23 - Retain the native Tool Window content root

- **Evidence:** After the user initialized a real supported idle conversation, the actual sender received Added/Duplicate but manual0.5.17 Reader opening still displayed the disposed prepared fixture. Reassigning ToolWindowPane.Content after frame creation did not replace VS's captured WPF root; view-only tests did not cover that host boundary.
- **Decision:** Candidate0.5.18 keeps one non-focusable/stretching ContentControl as the native pane root and replaces only its child. The package's unavailable-reply path and pane disposal use the current NativeView. Legacy PoC content and existing Stop/origin/operation/frame/version fences remain unchanged.
- **Alternatives rejected:** Recreate or forcibly close the VS frame, set undocumented frame properties, reuse the standalone synthesis-owning ReaderWindow, or accept successful transport/view tests as proof of displayed native replacement.
- **Verification:** Fresh isolated no-deploy Rebuild and IDE build pass; native635/explicit116/metadata136 pass. The three added actual-DLL host assertions verify visual replacement under the same captured root, no extra keyboard stop and visual retirement. Strict0.5.18 package guard passes622,420 bytes/four runtime hashes/eight entries/forbidden references/manifest prefix. Full sweep and fresh native Exp verification remain pending;0.5.17 positive native presentation is not accepted.

## 2026-11-23 - Confirm the retained native host with actual supplied-reply Exp checks

- **Evidence:** Corrected0.5.18 passes60 serial routes/15,036 assertions and official Exp installation/payload verification. A sole real trusted idle target returns Added/Duplicate without replacing the existing prepared view. Manual opening displays the supplied three-section reply; private saved choices, both already-paused version switches and section2 retention pass. Graceful Exp exit0,14 package entries/zero errors, no owned process/children and seven unchanged shared preference hashes pass.
- **Preserved behavior:** Explicit dismissal calls the existing HideAsync->StopAsync path. Same-reply reopening retains version/position and stays stopped rather than autoplaying; no new paused-after-dismissal requirement or controller change is introduced.
- **Verification boundary:** Live UIA TextPattern retains old Detailed text after the Concise document swap. Installed offline Windows OCR verifies cropped actual Concise and Detailed rendering; the reusable read-only helper refuses absent recognizers without downloads. This does not establish fresh accessibility text, Narrator, automatic capture/reopen, Speaker/queue integration or hardware/insertion acceptance.

## 2026-11-23 - Distinguish explicit Settings enable from passive synchronization

- **Evidence:** Installed0.5.19's Settings checkbox made effective Speaker On while the native
  Reader remained Stopped with a current eligible origin. Only the toolbar called the explicit
  latest-replay operation; the generic Settings callback correctly stayed future-only.
- **Decision:** Preserve passive runtime synchronization. After successful explicit checked
  persistence, Settings emits intent only for an effective Off-to-On transition; the package
  routes it through the existing guarded native enable operation. Constructor/save reflection
  entry points remain compatible; disposed views release the callback.
- **Alternatives:** Making all settings refreshes replay was rejected because scope loads,
  unrelated edits and inheritance must not replay history. Forcing the user to use only the
  toolbar was rejected because both user-facing enable controls must behave consistently.
- **Verification:** Add isolated actual-DLL scope, passive-refresh, masked-override, failed-save
  and disposal regressions. Candidate0.5.20 requires targeted validation and a freshly approved
  Exp-only replacement/retest; no native completion-feed or main-installation claim.

## 2026-11-24 - Separate cold-start budget and explicitly recover stopped native failures

- **Evidence:** Debugger read-back at the installed enable path confirmed Failed/ReaderTimeout,
  no pending command and no new command after explicit latest replay. The native adapter never
  used the existing failure reset. New actual-DLL recovery cases fail against unchanged0.5.20.
- **Decision:** Use a20-second Start budget for the existing15-second external bootstrap plus
  five-second Speak/options acknowledgement; keep Stop/Pause/Resume bounded at five seconds.
  Only explicit replay may reset failure, using the driver's acknowledged Stop/completion proof.
  A completed task alone is not proof; failed/timed-out Stop stays blocked. Passive settings
  loads and new arrivals must not reset failure or replay history.
- **Alternatives:** Globally lengthening all command deadlines weakens Stop and was rejected.
  Unconditionally resetting on enable or treating task completion as silence was rejected.
  Exact native cold-start timing remains to be accepted in Exp; a longer budget is not a claim
  of observed speech or automatic completed-reply capture.
- **Verification:** Exact synthetic startup/control thresholds, held native launch beyond five
  seconds, stop-proof publication, passive non-recovery and explicit latest recovery. Fresh
  Exp-only installation approval and runtime acceptance remain required.

## 2026-11-24 - Preserve external settings and require exact native retirement

- **Evidence:** Bounded manual review found ordinary Settings saves overwrote externally changed
  Speaker/queue values, Stop completed before its owned worker exited, and solution transitions
  retained cached preferences. Actual-DLL regressions reproduce the first two against unchanged21.
- **Decision:** Save only actually edited fields using existing scoped patches/live window merge;
  resolve persisted effective presentation/audio afterward. Keep explicit checked Off-to-On replay
  intent distinct from passive saves. Reuse the host's exact single-flight retirement task for native
  cancellation, startup failure and abandoned sessions; failed retirement visibly fences replay.
  Subscribe to native solution open/after-close, passively refresh complete effective runtime values
  and recheck before admission/presentation; read errors suspend availability rather than using stale
  previous-solution values. Preserve precedence and external speech/capture ownership.
- **Alternatives:** Reloading or writing every control can discard pending edits or restore stale
  preferences. Pipe flush/Dispose completion and local Stopped labels are not worker-exit proof.
  Longer Stop deadlines or replay on passive solution events were rejected; five-second controls and
  twenty-second startup remain unchanged. No silent defaults or automatic failure recovery.
- **Verification:** Candidate22's two builds, ten targeted routes/2,898 assertions and strict package
  guard pass. Production held-child tests verify pending Stop until exact exit and replacement only
  afterward; injected retirement failure blocks replay. Idle capture-stop tests distinguish initial
  abandoned-session retirement from forbidden re-cancellation. Live corrected Exp edge/solution
  acceptance remains pending; installed21's normal listening receipt is not erased or promoted to
  authoritative native completion capture. No deployment/main installation/commit/push.

## 2026-11-25 - Complete stopped native-owner retirement without an unnecessary dispatcher post

- **Evidence:** A dedicated STA actual-DLL regression fails against unchanged22 when retirement is
  followed immediately by dispatcher shutdown, even with no view or speech. The previous cleanup
  always queued work. This reproduces a shutdown defect but does not attribute the earlier stackless
  production diagnostic by itself.
- **Decision:** Start final Stop synchronously on the owning dispatcher. Await both existing and final
  retirement tasks, then clean up inline if still on that dispatcher; otherwise dispatch cleanup as
  before. Preserve single-flight retirement, callback detachment, driver ownership and real failures.
- **Alternatives:** Swallowing TaskCanceledException, reporting success before worker exit, or broadly
  changing command scheduling were rejected. Active asynchronous shutdown remains a separate live gate.
- **Verification:** Candidate23 no-deploy/IDE builds, four targeted routes/1,265 assertions, strict
  package and all four official Exp-installed hashes pass. Idle/no-view and stopped-view regressions
  pass alongside held-worker retirement. Live owner shutdown verification is pending interactive access;
  no automatic native completion, main installation, commit or push is inferred.

## 2026-11-25 - Accept stopped-owner shutdown only after closing the actual native reader owner

- **Evidence:** After manual harmless sample setup, a fresh trusted idle native target accepted one
  controlled reply with Speaker Off. The actual Reader command attached that supplied reply to its
  native owner; Stopped/Detailed and zero workers persisted five seconds later.
- **Decision:** Accept the reproduced stopped-owner shutdown correction from the exact process exit,
  closed package log, child cleanup and protected-preference receipts. Do not extend that acceptance
  to active-worker dispatcher shutdown or automatic native completed-reply capture.
- **Verification:** Owned23 Exp50772 exits0; original monitor confirms seven unchanged shared hashes.
  Closed log1,025 package entries/zero errors, no direct children, private Speaker settings Off.
  Runtime IDs and the one fixture ID are retired. Main installation, commit and push did not occur.
- **Alternatives:** Startup-only zero-error logs, a completed fixture flag or successful pipe admission
  are insufficient. Broader release/capture gates remain partial; no further user listening is needed
  for this stopped-owner case.

## 2026-11-25 - Separate native dispatcher teardown from verified worker retirement

- **Evidence:** A dedicated STA actual-DLL regression fails against unchanged23 when held speech
  retirement completes after dispatcher shutdown. Its final cleanup still needs the dead dispatcher.
- **Decision:** Detach native policy/view callbacks synchronously on the owning dispatcher before
  waiting. Explicit closing-policy detachment does not alter ReaderStopped or acknowledge worker
  exit. Preserve pending-Stop ownership after view detachment and saved disposed-controller retirement;
  the single-flight owner task independently awaits both exact worker cleanup promises.
- **Failure contract:** Keep ordinary controller operational Error presentation, but retain its raw
  worker-retirement promise as well. Cancellation exceptions/negative acknowledgements cannot become
  successful owner retirement. Log unexpected retiring-command errors without a dispatcher dependency.
- **Alternatives:** Blocking the VS dispatcher, swallowing shutdown cancellation, prematurely calling
  ReaderDisposed as exit proof and treating view disposal/local Stopped as process exit were rejected.
  External Reader close semantics and explicit UI-thread model/command dispatch remain unchanged.
- **Verification:** Candidate24 no-deploy and IDE builds pass; seven targeted routes pass2,174
  assertions. Twelve held-retirement shutdown cases cover manual/automatic speech, Speaker Off
  detachment and pre-disposed views, each with success, exception or refusal, on a real dedicated
  dispatcher synchronization context. Strict697,202-byte package guard passes. Candidate24 is not
  installed; live active shutdown and startup-in-flight shutdown remain separate open gates.

## 2026-11-25 - Accept established active native-reader shutdown from exact live process receipts

- **Evidence:** Official24 Exp installation matches all four payloads. One controlled supplied reply
  opened through the actual Reader command, Stopped/Detailed. Manual Play with Speaker Off reached
  Speaking and exact owned worker18436, both rechecked immediately before graceful VS close.
- **Decision:** Accept this established manual-reader active-shutdown case. Exp19136 and worker18436
  exit0; closed log721 package entries/zero errors; zero remaining children; seven shared and three
  private global/solution/version preference hashes unchanged. No listening or microphone was needed.
- **Boundaries:** Startup-in-flight shutdown, automatic native completion and broader release gates
  remain open. Fixture completion assertions and successful admission are not native completion proof.
  All runtime IDs and the single fixture are retired. Main installation, commit and push did not occur.

## 2026-11-25 - Retain late startup ownership independently of the native dispatcher

- **Evidence:** A dedicated STA actual-adapter regression fails against unchanged25 when a
  cancelled external launch returns after dispatcher shutdown. Earlier Stop/disposal/replacement
  can also obscure that outstanding launch if only the latest session's retirement is retained.
- **Decision:** Track outstanding startup promises separately from the ordinary retirement chain.
  Strong owner teardown awaits all of them plus raw worker retirement. Check launch cancellation
  before attachment, and retire an abandoned local result directly after dispatcher shutdown,
  with a narrow fallback when shutdown cancels the queued teardown invocation. Internal session
  CancelAsync explicitly supports this off-dispatcher shutdown path; ordinary commands do not.
- **Alternatives:** Serializing ordinary replacement startup behind an obsolete ignored-cancellation
  launch would regress established behavior. Disposing without awaiting cancellation, suppressing
  failure/refusal or trusting a local Stopped phase would weaken exact worker-exit proof.
- **Verification:** Candidate26 no-deploy and IDE builds, seven targeted routes/2,381 assertions
  and strict697,714-byte package pass. Twenty-four native startup shutdown cases and a superseded
  launch/controller race cover acknowledged success, held cleanup, original failure/refusal,
  exactly-once disposal and preserved replacement independence. Installed Exp stays25; live
  startup-in-flight shutdown and authoritative native completion remain unproved.

## 2026-11-25 - Accept the observed Starting-state native shutdown from exact live receipts

- **Evidence:** Official26 Exp payloads match the built candidate. After one malformed local
  fixture attempt aborted before delivery, fresh user approval allowed one corrected Added
  admission. The Reader shortcut opens its actual delivered Stopped/Detailed view with no worker.
  Manual Play yields Starting plus exact owned worker48912; Starting is rechecked immediately
  before gracefully closing only Exp16312. Both processes exit0; closed log533 package entries/
  zero errors; zero children; seven shared/three private preference hashes unchanged.
- **Decision:** Accept this scoped live manual startup-state shutdown alongside24's established
  active-speech shutdown and26's24-case offline startup matrix. Retire all runtime/fixture IDs.
- **Boundaries:** The live status does not distinguish pending launch from pending Speak
  acknowledgement, or prove all timing/failure permutations. No automatic native completion,
  microphone, main installation, full sweep, commit or push is implied. Broader release gates
  remain partial; no user listening was needed for exact shutdown/exit verification.

## 2026-11-25 - Refuse malformed explicit input and cancel owned server I/O by stream lifetime

- **Evidence:** The earlier missing-kind fixture fails before delivery with InvalidDataException,
  which escaped the sender's IOException filter. A final27 real-pipe regression also reproduced
  AggregateException/ObjectDisposedException in net48 CancelIoEx while disposing the server:
  native cancellation callbacks can outlive the stream handle closed by another callback.
- **Decision:** Add only InvalidDataException to the sender's bounded diagnostic filter. For the
  owned server pipe, use stream closure for pending connection/read/write cancellation rather
  than native cancellation callbacks. Continue to link actual server/deadline tokens, pass them
  to the consumer and check them before admission/acknowledgement. Preserve refused/uncertain
  delivery, no retry, peer/instance/request correlation and visible operational failures.
- **Alternatives:** Swallowing AggregateException/ObjectDisposedException from cancellation,
  removing deadlines or returning successful delivery after a cancelled consumer would conceal
  ownership or admission errors. No shared speech-worker cancellation behavior was changed.
- **Verification:** Candidate27 no-deploy/IDE builds and strict697,714-byte package verification
  pass. Four targeted routes pass2,055 assertions. Explicit480 includes malformed real-client
  refusals followed by success,64 real-pipe shutdown cases and incomplete-frame/held-consumer
  deadlines; two extra explicit runs each pass480. Installed26 remains closed/unchanged; no
  Exp27 acceptance, full sweep, native automatic completion, commit, push or main installation.

## 2026-11-25 - Replace triple-modifier window shortcuts with Alt-free chords

- **Decision:** Reader defaults to Ctrl+K then Ctrl+Shift+R; Settings to Ctrl+K then Ctrl+Shift+S.
  Keep the existing VS-global commands/handlers and leave personal keymaps untouched.
- **Rationale:** Ctrl+Alt+Shift can activate desktop click-through modifier modes. Neither new
  step uses Alt; the current live VS profile reports no exact existing match. Source28 is a
  shortcut-only package revision; earlier25/27 live receipts do not validate the new chords.

## 2026-11-25 - Explicit copied-text delivery bridge, without native completion claims

- **Decision:** Implement the user-approved Read copied reply preview behind the existing
  Debug/Exp gate. Read Unicode clipboard text once on explicit invocation; validate bounded
  text and keep a fresh immutable Detailed-only reply in memory. Use the existing native
  pane/controller and external speech, with explicit start, stopped retained reopening and
  package-owned strong retirement. Label source/completion as unverified, without a fabricated
  native identity, catalog admission, monitoring, logging or persistence.
- **Rationale:** The bounded29 public active-session getter returned null despite a native chat
  target. An explicit manual bridge can deliver usable reading without treating UIA transcript
  polling, a supplied completed flag, Idle or a pre-final hook as native completion authority.
  Existing automatic-source and live acceptance requirements remain open.
- **Alternatives:** Do not keep extending source research before delivering this approved
  bridge. Do not apply paired-reply Markdown parsing to arbitrary copied code/markup or invent
  Concise text; use a separate literal path while preserving existing default parsing and the
  saved-choice/missing-version fallback. Supplied arrivals must not interrupt manual selection;
  an explicit Speaker enable with an available supplied reply can return to native policy.
- **Verification:** No-deploy solution build and focused native1,164/standalone320 assertions
  pass with isolated preferences and fake clipboard/backend. Actual menu, clipboard and external
  speech acceptance awaits a separately approved Exp-only replacement; no main installation.

## 2026-11-25 - Keep Reader TextPattern current without replacing its UI element

- **Evidence:** Earlier native version switching rendered the new document but UIA TextPattern
  returned the previous version. The public WPF RichTextBoxAutomationPeer implementation retains
  a TextAdaptor created for the owner's TextContainer; changing Document does not replace that
  adaptor. This is source evidence, not a new runtime reproduction.
- **Decision:** A private RichTextBox peer exposes one stable ITextProvider facade. Every method
  delegates to the current document's native provider, including calls through a cached pattern.
  Retain providers per fixed variant document and route events through the stable peer; invalidate
  children and notify existing text listeners on a document change. Native range behavior stays
  native; an already-held old document range is not rewritten into the new document.
- **Alternatives:** Replacing the Reader control/peer risks focus and automation identity;
  moving/rebuilding document blocks risks existing word anchors. Private WPF reflection and a
  manually reconstructed text provider are unnecessary. This changes neither speech ownership
  nor version preference/paused-switching policy.
- **Verification:** Candidate31 no-deploy Visual Studio solution build passes. Cached-pattern,
  version round-trip, identity, saved-choice and no-launch checks are authored/compiled but not
  executed. The user deferred regression/runtime testing to one final phase; no31 installation.

## 2026-11-25 - Heuristic UIA reply watcher for automatic reading, and an explicit mic launcher

- **Decision:** At the user's request, add an external watcher (`Watch-ChatRepliesAuto.ps1`) that observes finished Copilot replies through the existing read-only UIA observer and delivers each new one, Detailed-only with code blocks omitted, through the existing explicit-reply pipe to the native inbox. Add `Start-ExpVoiceSession.ps1` to launch Exp with the opt-in gates and, only with `-EnableMic`, the external capture controller.
- **Rationale:** The public active-session getter returned null, so no native completed-reply source exists. The user accepted a UIA-observed fallback. It is labelled HEURISTIC: completion (footer present, chat idle, settled hash) can misjudge, and it is not native completion proof. The watcher baselines the current reply so nothing already shown is read at startup, never retries a delivery, and logs only hashes and counts.
- **Alternatives:** Keep copied-text only (rejected by the user); poll the transcript inside the VSIX (rejected: UIA stays outside devenv); auto-start the mic at launch (rejected: recording only while the Mic is used, behind an explicit `-EnableMic`).
- **Verification:** Offline block-conversion self-test (12 checks) only. Live auto-reading, speech and mic acceptance are pending.

## 2026-11-25 - Regenerate text providers on every Reader document change

- **Decision:** `ReaderTextPeer` starts a new provider generation on each document change and never reuses a base adaptor after the first change.
- **Rationale:** WPF recreates a document's TextSelection on attach and the native adaptor subscribes only at construction, so a cached provider kept for a revisited document would miss selection-change events (reviewer finding). Source-level fix; not live-reproduced.
- **Alternatives:** Keep per-document caches (rejected: stale selection subscription); replace the control/peer (rejected: breaks focus and playback ownership).
- **Verification:** Native 1,170 / accessibility 83 / playback 232 assertions pass; live selection events unverified.

## 2026-11-26 - Meeting-aware Reader audio: per-utterance mute or duck from a microphone-use heuristic

- **Decision:** Add MeetingAudio (Mute default, Duck, Ignore) and MeetingDuckPercent (default 25) as scoped settings. Before each Reader utterance, `MeetingAudioPolicy` checks whether another application holds the microphone (Windows privacy ConsentStore, LastUsedTimeStop == 0, excluding devenv, VoiceType, VsCopilotChatVoice, whisper) and, during a meeting, lowers the speech volume to 0 (mute) or to the percentage (duck). Reading and highlighting continue.
- **Rationale:** Speaking into a live call disturbs others. Volume 0 keeps the read-along working and avoids a new silent code path; the registry read is cheap (cached 2 s) and fail-open. Only application names are read.
- **Alternatives:** Pause playback during meetings (rejected: loses place and needs resume rules); detect meetings by window title (rejected: reads personal content); change system or other apps' volume (rejected: would also lower the meeting itself).
- **Limits:** Heuristic. Browser calls and any other microphone-holding app count; a meeting with no microphone user is missed; applies at paragraph start, not mid-paragraph.
- **Verification:** Offline settings probe 730 assertions; live and audible acceptance pending.

## 2026-11-27 - Preserve composer focus and image clipboard during dictation

- **Decision:** Handle owned Mic preview mouse events before ButtonBase's default focus handling,
  without disabling keyboard accessibility. Reuse a shared bounded native clipboard snapshot/port
  for transient UIA paste and explicit recovery Copy. Preserve reconstructable 24/32-bit bitmap
  data, PNG and safe HGLOBAL metadata; refuse unsupported/private/rich-text formats before mutation.
- **Rationale:** Live39 transcription succeeded but Mic took composer focus; Ctrl attempts instead
  refused the image clipboard. These are separate insertion failures. Saved clipboard data must
  survive our transient paste, and a newer writer must always win. Generic insertion recovery
  displays Copy/Dismiss guidance rather than claiming the clipboard copy itself failed.
- **Bounds:** 64 formats/16 MiB of snapshot data, not a peak-memory guarantee. Native allocation
  and verification require additional bounded copies. Indexed/paletted, other-depth, compressed,
  masked or non-round-tripping bitmaps remain refused.
- **Verification boundary:** Exact original format/data verification occurs under the clipboard
  lock; after releasing the native owner window, sequence/owner checks guard retirement. Do not
  claim an unconditional post-close format guarantee or desktop clipboard acceptance from fake
  tests. Uncertainty must refuse mutation, retain the original and never trigger an automatic retry.
- **Alternatives:** Disable Mic focusability, refocus an invalidated origin, clear the clipboard,
  drop image formats or remove insertion/clipboard guards; rejected because they hide failure,
  damage accessibility or risk the user's draft/clipboard. Speech/capture stay external; Send stays off.

## 2026-11-27 - Separate explicit transcript Copy from temporary paste preservation

- **Decision:** An explicit Copy transcript replaces all previous clipboard formats with verified
  Unicode text. It does not snapshot the original clipboard. Keep sequence/owner fencing, bounded
  lock retries and retained transcript on failed/uncertain publication. No automatic retry or
  rollback follows an uncertain explicit Copy; the clipboard may have changed and failure is visible.
- **Rationale:** Live40 insertion rejected image data; recovery Copy also required a supported
  original snapshot. Copying a word from Chat carried RTF/Xaml and still failed. The user recovered
  only through Notepad, then explicitly rejected that workaround. Preserving old image/formatted
  payloads in a successful text Copy can also make a destination paste the image instead of text.
- **Separate contract:** Temporary automatic paste and restoring smoke still snapshot/restore
  originals. Public HTML/RTF/Xaml are bounded opaque HGLOBAL bytes, not parsed or regenerated.
  Canonical uncompressed RGB BITFIELDS bitmaps require the existing exact reconstruction test;
  other masks/compression/private handles remain refused.
- **Reversal:** This supersedes explicit Copy's historical non-text-format retention/conditional
  rollback requirement, not automatic-paste preservation or stale-origin refusal. A plain-text-only
  clipboard-preparation workaround and silently dropping formats during temporary paste were rejected.
- **Verification:** Isolated build and focused fake/generated-GDI checks pass. Exp replacement and
  controlled real insertion are approved but not yet performed; a UI safety guard blocked the first
  live attempt before input. Native microphone, clipboard restoration and insertion remain unproved.

## 2026-11-27 - Settle native clipboard formats before acknowledging publication

- **Decision:** Keep the paste owner alive for its UIA-worker lifetime. After publication, close the
  clipboard so Windows finishes format synthesis, capture the still-owned stamp and reacquire with
  bounded strict sequence/owner checks before verification. Dispose the port on that worker before
  teardown; repeated provider disposal is harmless.
- **Evidence:** The real transient adapter failed even with a persistent owner. A controlled probe
  measured15094 ->15097 across CloseClipboard with the same owner. Requesting text aliases before
  close returned no handles, so synthesis could not be forced under the original lock.
- **Alternatives:** Ignore sequence changes or overwrite after uncertain ownership (rejected);
  manually regenerate ANSI/OEM/locale formats (rejected: duplicates Windows conversion semantics).
  Releasing/reacquiring the lock is intentional; a new writer wins and causes refusal, never rollback.
- **Verification:** Four focused routes pass3,176 assertions. Real transient Save/write/restore,
  exact post-owner-disposal original comparison and restoring recovery smoke pass. The failed test's
  retained original was explicitly restored under exact owned-marker checks. This is clipboard proof,
  not microphone/production-coordinator or real composer acceptance; desktop input remains blocked.
- **Follow-up live evidence:** after the safety state cleared, real composer insertion/read-back,
  marker-only cleanup and clipboard restoration passed. Actual CaptureInsertionHost Prepare/Complete
  with a synthetic transcript and real metadata/focus guards also passed. A generated native
  bitmap/PNG/RTF/Xaml round-trip preserved both the fixture and original user clipboard exactly.
  The first synthetic admission used an extra stamp guard and cancelled before writing; the corrected
  uncancelled fixture leaves production guards intact. Microphone/transcription and live edit/switch/
  cancel remain separate acceptance. No Send, main installation, commit or push. The later capture-health
  correction below supersedes the initial no-recording assertion.

## 2026-11-27 - Separate synthetic insertion keys from live capture acceptance

- **Evidence:** Four real capture requests were cancelled during synthetic insertion-test windows.
  WPF key handlers pass Ctrl chords to the existing Hold-key observer without an injected-key filter;
  the logs do not individually distinguish injected and physical input. Audio capture cannot be excluded.
  Two connection errors were followed by an explicit reconnect and later acknowledged cancellations/Idle.
- **Decision:** Require caller-disabled capture/hotkey handling and explicit -CaptureHotkeyDisabled
  confirmation before the reusable synthetic probe can touch process/UI state. Keep actual microphone
  acceptance user-initiated and separate. No production gesture semantics or cancellation guards change.
- **Alternative:** Treat a synthetic transcript/no explicit Mic click as proof of no microphone activity;
  rejected because the fixture still generates native Ctrl+V/Ctrl+A events.
- **Verification:** PowerShell syntax/embedded C# compilation and omission refusal before process/UI
  access pass. The disabled-capture live rerun and unresolved-original retention branch remain unexecuted.

## 2026-11-27 - Distinguish verified insertion from transcription-only pill completion

- **Evidence:** The user confirmed one real Mic insertion on installed41 ("yes it works"), but reported
  delayed pill dismissal after text appeared. Source routes capture-lifecycle `complete` to a3-second
  transcription-only notice, even after guarded insertion; verification and clipboard restoration also
  precede the terminal event. No runtime latency measurement or profiler attach was performed.
- **Decision:** Source42 adds `inserted <guid>` through PillRunnerBridge/PillHostProtocol/HostController.
  Publish only after CompleteAsync returns true and final cancellation sealing confirms success. The
  matching Transcribing request passes through existing Committing/Complete model guards to Hidden;
  an already Committing matching request uses the same Complete behavior. No unconditional hide/abandon.
- **Preserved:** Transcription-only3-second completion,3-second cancellation/too-short and10-second
  error/recovery/clipboard dwell; stale/duplicate/state/shutdown fences; all verification and clipboard
  restoration reads, external capture/speech and never Send. No presentation architecture migration.
- **Validation:** IDE no-deploy build passes. Added synthetic protocol/state/dwell and fake actual-controller
  routing checks compile but remain unexecuted because the terminal could not initialize. Installed41
  remains unchanged; no UI/audio/settings mutation. One user-confirmed insertion does not complete
  changed-draft/chat-switch/cancel/recovery or full acceptance.

## 2026-11-27 - Saved Toggle-default Mic mode without changing Ctrl Hold

- **Decision:** Add scoped MicRecordingMode Toggle/Hold; Toggle is the user-approved default.
  Save immediately through existing narrow patches, inheritance and Reset. Missing XML attributes
  use the new default without rewriting personal settings; invalid values fail explicitly.
- **Lifetime:** One detector/generation stream selects mouse mode at Start and retains it until
  retirement. Settings changes update the next mouse gesture; configured Ctrl keeps Hold semantics.
  Starting/Listening retain visibly active feedback and mode-specific guidance. Send remains manual.
- **Alternative:** Switch the detector mode in flight or change Ctrl to Toggle along with Mic;
  rejected to preserve current operation ownership and established keyboard behavior.
- **Validation:** Combined focused checks pass3,484 assertions across ten routes after fixing test
  insertion scopes and SDK fixture resolution. Final no-deploy build passes. Source42 is not installed;
  native click-to-toggle, persisted UI choice and post-insertion pill dismissal remain Exp acceptance.

## 2026-11-28 - TTS presentation and accessibility independent of capture proof

- **Decision:** Source43/44 retains the existing ToggleButton/policy and replaces the speaker glyph
  with a theme-bound T plus speech waves. Explicit checked appearance reuses the Mic active styling.
  Checked/Unchecked persist user and native automation toggles, unlike Click alone; fenced refresh
  and rollback never save, and detach removes both handlers. Legacy automation identity is retained.
- **Reason:** Local transparent/zero-border values hid the checked state; native Toggle need not
  raise Click. The user explicitly requested UI work in the combined batch, not parked behind capture.
- **Boundary:** No default-on, feed, external synthesis/capture or paused-version behavior change.
  Automatic native completion remains unproved; supplied flags/UIA polling do not provide that proof.
- **Verification:**44 toolbar93/persistence77/automatic211/state89 pass against actual DLL/fakes.
  Theme/visible toggle and persistence acceptance in running44 Exp remain pending.

## 2026-11-28 - Recording key follows the selected recording mode

- **Decision:** At the user's request, supersede27's independent Ctrl Hold behavior. Mic and the
  configured Ctrl use one selected Toggle/Hold mode, snapshotted at Start through retirement.
  Dynamic settings affect only the next recording; input ownership, generations, shortcut/chord
  invalidation, autorepeat/cancel guards and manual Send remain unchanged.
- **Presentation/compatibility:** Label the selector Recording key, with mode-aware help and save/
  failure status. Keep holdKey XML/enum/inheritance unchanged; key identity still requires restart,
  while recording mode updates immediately. Reject changing an operation's mode/owner mid-flight.
- **Verification:**44 no-deploy build and ten focused routes pass2,939 assertions, including both
  Ctrl keys, keyboard Toggle/early stop, live mode switches in both directions, shortcuts and
  actual settings accessibility/error persistence.739,186-byte package guard passes. No real
  microphone, draft change, deployment or authoritative reply capture acceptance is claimed.

## 2026-11-28 - Voice toolbar tab order follows its native insertion slot

- **Decision:** Keep the owned Border nonfocusable with Local tab navigation and Mic/TTS/Settings
  indices0/1/2. Bind only its outer TabIndex one-way to the first native tab entry in the adjacent
  branch. Continue containers are flattened even when focusable; native non-Continue groups are
  atomic, None subtrees are skipped, and no-entry branches retain their own index. Stable refresh
  re-resolves the source, rebinding only when it changes; index changes propagate without refresh.
- **Reason:** Default maximum indices put injected buttons after explicit-index native controls.
  Global0/1/2 would wrongly precede unrelated controls, and wrapper defaults can hide native indices.
  Do not rewrite native indices, add an owned container stop or intercept Tab/Shift+Tab.
- **Verification:** The regression reproduces the old late placement. Corrected no-deploy builds and
 147 actual-WPF toolbar assertions pass with cancelled public focus previews, disabled skips, native
  indices/groups, live binding and recreation. Native focusable containers remain legitimate native
  stops; the nonfocusable-wrapper group fixture respects that distinction. Installed44 is unchanged;
  live tab-order acceptance awaits later approved installation. Theme/frame polish remains separate.

## 2026-11-30 - Recovery retry preserves the original chat and uncertainty

- **Decision:** Explicit Try inserting again reruns the external insertion guards against the original instance/chat and metadata draft revision,
  never whichever chat is currently open. Changed drafts remain copy-only recovery. Retry never sends, even for an originally auto-send-enabled recording.
- **Reason:** A fresh provider is useful after a transient focus/clipboard failure, but a fresh baseline alone would authorize the wrong chat or edited
  draft. Keep the original retained transcript until insertion is confirmed. Propagate possible insertion back to that retained session and disable
  retry so a verification failure cannot duplicate text. Failed retries reuse the existing recovery window rather than creating another one.
- **Alternative:** Rebind freely on each click or treat every retry failure as proof that nothing was inserted; rejected because those shortcuts can
  misroute or duplicate the transcript. Live acceptance remains pending; no installation or VS restart is implied by offline checks.

## 2026-11-30 - Recover virtualized transcript prefixes only through item identity

- **Decision:** Retain a single bounded transcript tail after an assistant header is actually recognized. Reuse its missing prefix only when the current
  tail overlaps the retained suffix in order by underlying WPF item reference identity. Never anchor on text, a recyclable peer/container, boxed values
  or duplicate identities. Known prefix rows need not themselves provide an identity. Chat/context switches and monitor stop/start reset retention.
- **Reason:** Live debugger state showed an open one-block stream and `no-assistant-turn` despite an active, non-delivering watcher with baseline complete.
  A rendered header is not a durable turn identity. Treating arbitrary body rows as assistant output or returning the last cached snapshot could read a
  user prompt, an old reply or partial text as a completed answer. Identity overlap preserves observed paragraphs without those guesses.
- **Failure policy:** Bound retention to 512 rows / 262,144 characters. Unknown or reordered tails are unavailable. After 20 continuous seconds of loss,
  close/log an open stream as incomplete regardless of responding state, retaining its stream ID to prevent whole-reply replay. Do not claim to recover
  unseen text. Existing stable-look, baseline, responding and stream-prefix checks remain in force.
- **Verification:** No-deploy solution/package build, IDE test-project build and six focused routes / 1,139 assertions pass. This is offline proof only;
  no Exp replacement/restart or main-instance installation was authorized for the repair. Native row-identity availability and live reproduction remain pending.

## 2026-11-30 - Validate the frozen watcher artifact independently of parallel source work

- **Decision:** Following explicit approval, replace/restart Exp with the already built/tested `.n99-wf194` package, retaining version 0.5.99 and identifying
  the repaired extension by SHA-256 `5634ACCD97DE536418C5678D7B34C60F398E54DB7769112B3857EEF148C6AB1F`. Do not rebuild/deploy later parallel changes implicitly.
  Keep both normal VS instances and shared preferences untouched; reuse existing private Exp preferences, with no target chat submission or recording.
- **Evidence:** Official replacement/configuration exited 0; installed hashes match. Fresh Exp 38292 is responsive with zero package errors. Native rows
  shrank from 21 to 2 while four bodies / 3765 characters survived as `source=Recovered`. Startup baseline suppression still applied. This establishes
  actual native identity-backed prefix recovery, not a new completed reply's audible acceptance; that remains pending.

## 2026-11-30 - Diagnose recurring loss without relaxing identity guards; deploy combined source next time

- **Evidence:** Exp accepted a one-block stream at 17:48:02 local and closed it incomplete at 17:48:26 after continuous extraction loss. Independent
  content-free UI observation found four bodies and an idle chat without an assistant header. Earlier successful prefix recovery does not prove a fix.
- **Decision:** Add fixed recovery rejection reasons and bounded numeric reference-index overlap diagnostics, plus logical/exposed row counts, raw
  marker counts and observed baseline/responding/stream flags. Preserve extraction/admission/completion/no-replay rules rather than guessing roles
  or relaxing overlap without evidence. The log reader keeps an exact whitelist and unchanged default output; no reply text or native identity is logged.
- **Deployment change (user):** Supersede the preceding frozen-artifact deployment approach for the next approved installation: freshly Rebuild the
  current combined worktree, preserving both agents' changes; deploy to Exp and relaunch only after approval, then verify Choose colour... beside
  the pill hex textbox. This diagnostic-build approval alone does not permit installation/restart. The earlier package lacks the parallel colour picker.
- **Verification:** Fresh combined no-deploy solution Rebuild and IDE test-project build pass. Seven routes plus synthetic log-checker tests pass 2,482
  assertions, including the actual Settings DLL's colour picker; strict 20-file package guard passes. Output `.n99-wd195` is not installed. Runtime
  instances, installed Exp DLL and protected shared preferences remain unchanged. Live diagnostic capture/colour-picker placement remain pending approval.

## 2026-11-30 - Resolve pill appearance in the owning VS and forward only effective values

- **Evidence:** The user saved a Solution colour while the capture pill remained blue. The running capture host had no solution argument and read Global
  only; temporary Window overrides cannot be recovered from any preference file. Settings preview/picker persistence alone did not update that host.
- **Decision:** Publish validated effective RGB/transparency with the existing runtime settings snapshot. Negotiate a bounded appearance-only command on
  the owner/session-verified controller pipe; send on connection and actual changes, independent of recording generations. Keep existing lifecycle frames
  and older-backend behavior unchanged. Retain/replay the style across host launches, ahead of Start, and give it priority over capture-host disk polling.
- **Reason:** The VS process already owns scope precedence, solution transitions and temporary overrides. Sending effective values needs no new pipe,
  settings file, solution-path transfer or restart on each edit. Appearance commands cannot start/stop capture or authorize insertion/Send. High Contrast
  remains authoritative. Failures use existing controller/frontend reporting; optional host failure remains isolated from capture.
- **Alternative:** Pass a solution path only at process launch or write Window overrides to disk; rejected because the former stays stale after solution
  changes and cannot represent Window scope, while the latter changes temporary-preference lifetime and introduces unnecessary persistence.
- **Verification:** No-deploy combined solution/package build, IDE test-project build, strict package guard and eight focused routes / 3,414 assertions pass.
  No live instance was replaced; matching extension/controller/pill-host deployment and native visual acceptance remain pending approval.

## 2026-11-30 - Permit inserted rows inside a complete ordered identity overlap

- **Evidence:** Exp diagnostics recorded `cache=8 anchor=4 overlap=4 matched=3 anchors=4,5,6,-1,-1,7` after three blocks streamed. New tool/body rows
  separated a known suffix from its retained footer. Responding became false; extraction still failed and the stream closed incomplete after 20 s.
- **Decision:** Match every retained suffix identity as an ordered subsequence of the current tail, allowing only previously unknown, non-null
  identities between matches. A known identity encountered out of order fails; incomplete, duplicate, unanchored and unidentified overlap stays
  unavailable. Rebuild the snapshot from retained prefix plus all current rows; retain classification, bounds, baseline, completion and no-replay guards.
- **Alternatives:** Requiring adjacency rejects growing replies. Dropping missing old rows, matching reply text, ignoring known-identity reordering or
  returning the old snapshot could fabricate continuity/completion; rejected. Do not relax stream-prefix mismatch or stable idle completion.
- **Verification:** Both new reproductions failed before the fix. Combined no-deploy solution Rebuild, IDE test-project build, seven routes / 2,498
  assertions and strict 20-file package guard pass; parallel appearance sync also passes 127 assertions. Actual WPF peers and immediate streaming /
  finalization are covered without live chat, speech or production preferences. User approved Exp redeployment; native acceptance is not yet claimed.

## 2026-11-30 - Preserve explicit launcher modes and serialize shutdown admission

- **Context:** Installed Debug now self-enables. An unset capture gate therefore no longer implements the launch helpers' promised microphone-off
  default. Package-managed capture also bypassed their external-controller-only insertion suppression. Both were introduced in the combined batch.
- **Decision:** Preserve installed self-enabling, but make each launch helper explicitly select disabled, external or package-managed capture.
  Package children honor insertion gate `0`; `-PackageController` does not require `-EnableMic`. Do not change saved automatic-send preferences.
- **Shutdown:** Serialize Start preparation through active-task publication against shutdown admission. After asynchronous pending-work checks,
  revalidate the current stop request, activity and operation version under the admission lock before cancellation. A pre-await idle snapshot is not
  permission to stop a newly admitted capture. Deterministic suspended-dispatcher and fake-preparation regressions cover the interleavings.
- **Alternatives:** Turning installed self-enabling off would change normal installation behavior. Rechecking an unlocked busy flag alone would leave
  an admission race. Neither is used. External-controller ownership remains external; no adopted-process restart/termination policy is introduced.
- **Delivery:** Build Debug version 0.5.100 for user installation, retaining identity/compatibility and CLR assembly version. This is offline-verified
  preview work, not a main-instance installation or native acceptance claim. The earlier ordered-recovery case separately passed live in Exp 0.5.99:
  two progressively appended seven-block streams completed and the user confirmed multipart Reader capture.

## 2026-12-01 - Microphone startup limit raised to six seconds

- **Decision:** `WaveInAudioSource.DefaultStartupTimeout` is six seconds (was two). The `CaptureSession.Dispose` driver wait and the
  `ExternalCaptureDriver` retirement wait are ten seconds so they outlast a stalled startup plus the two-second stop acknowledgement.
- **Rationale:** Over Remote Desktop the redirected microphone delivered its first buffer after 2.1-2.5 s (three probes), so the two-second limit
  mapped a working microphone to `DeviceLost` ("The microphone was lost. Nothing was inserted.").
- **Alternatives:** Making the startup wait cancellable would keep the limit short for cancels but does not fix slow devices; not done.

## 2026-12-01 - Fail closed on stale post-turn assistant bodies

- **Evidence:** After a confirmed new user turn, WPF virtualization briefly exposed a body from the retained prior assistant reply. The monitor later offered that old text, and the inbox correctly returned `Duplicate`; the visible new reply was therefore not the payload that reached delivery.
- **Decision:** Preserve row identity through transcript analysis and mark a snapshot fresh only when its selected assistant body contains an identity absent from the pre-observation cache. After a new turn, block streaming and completion until that freshness marker appears. Do not match by reply text or weaken the duplicate catalog.
- **Reason:** Text-only admission can mistake a stale re-exposed body for the current response, while an identified new body provides the existing identity-anchored recovery contract. Missing or unknown identities remain unavailable rather than guessed.
- **Verification:** Add pure regression coverage for the exact old-body/new-user/new-assistant sequence. Runtime Exp retest remains pending; no main-instance deployment or commit is implied.

## 2026-12-01 - Freeze reply freshness at the confirmed turn boundary

- **Evidence:** In Exp 67128 the new assistant row entered the cache without a body marker at 14:02:10.175 local. The same row acquired its marker/text on the next poll at 14:02:10.284. The preceding-poll comparison never admitted it. The external fallback delivered at 14:02:39.428 and speech progress began at 14:02:40.717; audible output remains unconfirmed.
- **Decision:** Supersede the preceding-poll freshness rule above. Capture the bounded, fully identified transcript once at the confirmed new-turn boundary. Require all selected assistant body identities on every snapshot to be non-null and absent from that frozen baseline. Reset clears the baseline; unavailable boundary identity fails closed with a diagnostic.
- **Alternatives:** Comparing with the previous poll rejects staged row realization. Latching freshness after one valid snapshot could admit an old body when virtualization falls back. Both are rejected; text-based catalog deduplication remains unchanged.
- **Verification:** The focused monitor probe passes 155 assertions and streaming passes 44, including staged markers, stable completion exactly once, old/mixed/unknown body refusal and reset. The correction has not been installed or live-accepted.

## 2026-12-01 - Opt-in canonical sentence chunks for the internal streaming trial

- **Baseline:** Internal-only logs show first body at 15:12:11.417 local, streaming Added at 17.708 (23 ms admission), and first speech progress at 18.838: 6.291 s before admission and 1.130 s afterward. The existing planner withheld the final readable block. These stage diagnostics establish onset latency, not CPU cost or exact audible-start time.
- **Decision:** Add a streaming-only conversion mode for conservative plain prose. A sufficiently long sentence with at least three words, ending in punctuation and followed by a capitalized word with at least three letters exposed, can form a candidate. Common abbreviations, decimals and ellipses do not create early boundaries; formatting delimiters stop further early splitting. Headings/list items/code retain existing conversion. Require candidate-prefix equality on two eligible observations before admission/append. Reset candidates on missing identity, non-responding state or stream/chat lifecycle retirement.
- **Invariant:** Use the same sentence mode for stream growth and finalization; compare exact ID/kind/text/number against every already committed block. Never reinterpret the previously spoken prefix as a whole paragraph. Keep the final fragment withheld until the next chunk or stable-idle completion. Preserve the existing 60-block bound and reserve the last slot for the truncation warning. Ordinary completed/manual conversion, Speaker policy, source identity and external synthesis ownership stay unchanged.
- **Alternatives and limits:** Simply releasing the last paragraph speaks unfinished text. Switching back to paragraph conversion at completion causes mismatch or replay. Sentence splitting can increase speech-command gaps and hit the block limit earlier; ambiguous syntax still waits. Punctuation/stability cannot guarantee the model will not revise a sentence; a changed committed prefix still closes the stream rather than replaying or guessing. No measured speedup is claimed before an approved live trial.
- **Validation boundary:** Add focused synthetic regression cases for sentence growth, final tails, candidate stability, ambiguous/structured text, prefix changes and capacity; compile only. The user deferred regression execution until pre-commit. No deployment, runtime input, preference change, commit or push is part of this implementation.

## 2026-12-01 - Preserve completed body boundaries during streaming tool pauses

- **Evidence:** The user heard all six blocks without repeats but reported inter-paragraph pauses. Existing logs show 5.119 s and 9.505 s from speech completion to next dispatch. Body text/count stayed at 451 characters / one body and 772 characters / two bodies until another body appeared, despite a following tool row. The planner always withheld the last converted block; sentence splitting stops at formatting, so complete body tails could wait through tool execution. These are stage measurements, not CPU profiles or exact audible-gap measurements.
- **Decision:** Preserve separate body boundaries in streaming-only text, adding a closing blank line for an identified assistant body immediately followed by an identified tool. Use that same representation for growth and finalization. Report blank-line-completed block counts from the existing converter and let the opt-in planner propose them, still requiring two matching eligible observations. A single trailing newline, an early footer, an unidentified tool or an intervening unrealized row is not a closing signal. Validate every available committed block even if the current snapshot no longer exposes its closing delimiter.
- **Invariants and alternatives:** Ordinary reply text, completed/manual conversion, catalog deduplication, new-turn/frozen-body admission and external speech ownership remain unchanged. Preserve the 60-block cap with a reserved truncation slot and stable-idle reply completion. Do not release an arbitrary unchanged final fragment after a timer or weaken sentence ambiguity checks. A structural body boundary remains a preview heuristic, not authoritative response completion; later revisions fail closed instead of replaying. Generation/tool waits can still exceed available speech.
- **Validation boundary:** Add synthetic formatted-body/tool-pause, recovered-header, blank-line, candidate-stability, changed-prefix, finalization and truncation regressions; compile only while regression execution remains user-deferred. No installation, runtime input, preference change, commit or push is authorized by this source correction. Measured improvement requires a later approved Exp retest.

## 2026-12-01 - Keep playback diagnostics behind the existing speech logger

- **Evidence:** The approved pre-commit actual-DLL playback route reproduced `FileNotFoundException` for `Microsoft.VisualStudio.Shell.Framework` after the new controller diagnostics called `ActivityLog` directly. The reusable controller previously ran with a supplied dispatcher and fake speech backend outside Visual Studio.
- **Decision:** Route the content-free timing messages through the existing `ReaderSpeechBackend.Log` delegate, which the package connects to its reader logger and clears on shutdown. Do not copy VS Shell assemblies into the test output or add test-only assembly resolution to hide the production coupling.
- **Verification:** Fresh isolated no-deploy Rebuild and IDE build pass; actual-DLL playback passes 247 assertions within the 13-route / 2,548-assertion pre-commit sweep. The installed Exp remains the earlier live-tested paragraph-gap package; this logging-only correction is offline-verified, not reinstalled.

## 2026-12-02 - Prove an initial turn against an idle logical-item baseline

- **Evidence:** The monitor recognized a new user turn only when an existing assistant snapshot reported later turns. Headerless startup can produce no assistant snapshot at all, leaving a subsequently observed answer ineligible despite responding being seen.
- **Decision:** Preserve the existing startup settling and new-turn/fresh-body guards. When the settled chat is confirmed idle, freeze a bounded, fully identified logical-item baseline, including unrealized rows. Retain the exposed preceding question during tail extraction. An initial turn can then be established only when the old logical prefix is unchanged and question, assistant header and all selected body identities appear afterward in order. Freeze that old baseline for the usual per-snapshot body checks; discard it on monitor/chat reset.
- **Alternatives and limits:** Responding alone, changed text or a newly realized assistant header cannot authorize reading old history. Do not guess missing roles, truncate a logical baseline or bypass identity checks. Unsupported controls, unknown/duplicate/value identities, more than 512 logical rows, unavailable question context, changed prefixes or no confirmed idle baseline leave the new path unavailable. This remains a preview heuristic, not authoritative native completion; unrelated missed-read-aloud causes and live acceptance stay open.
- **Verification:** Offline monitor/extraction checks pass 210 assertions, including first-turn completion exactly once and stale/invalid/reordered/reset/character-limit refusals; block and streaming routes pass 16 and 98. Direct-bin Visual Studio MSBuild and IDE builds pass. No deployment, speech, recording, preferences change, commit or push; real Exp eligibility must be verified before an approved main installation.

## 2026-12-02 - Separate activity observation from conservative reply admission

- **Decision:** Observe/retry public responding metadata independently of transcript extraction. Invalidate failed or unavailable cached peers for throttled rediscovery. Bound attempted tail rows and aggregate character/marker traversal, refusing incomplete classifications; carry tool ancestry so nested tool body viewers are not assistant prose. Keep fixed content-free phase diagnostics in the existing logger and extend its strict privacy whitelist.
- **Rationale and alternatives:** The orchestration watcher demonstrates independent activity probes, stale-pane reacquisition and structural tool filtering, but its permissive idle/footer completion and scrolling cannot safely replace reference-identity new-turn/freshness proof. Do not copy those shortcuts or infer that a headerless body belongs to a new answer. These source-level repairs do not establish the failing runtime stage or close broad long-chat acceptance.
- **Artifact decision:** At the user's request, default all projects to the absolute repository `bin\<version>` through one shared build-version property and include that version in the VSIX name. Retain the same-build executables, DLLs and PDBs together; never reconstruct symbol compatibility from a nominal version or rebuild a published folder. Explicit OutDir overrides and legacy publisher behavior remain available. No automatic deployment or commit is enabled.

## 2026-12-02 - Display original receipt time and installed version in Reader

- **Decision:** Store an immutable absolute UTC receipt instant on each locally captured/imported reply, separate from payload matching and transport input. Show its original local date, time to seconds and UTC offset in the fixed Reader header alongside the installed extension version. Reuse one loaded-assembly informational-version helper with Settings. Waiting/preview content has no fabricated receipt time.
- **Rationale and alternatives:** The user needs to identify the last reply visible/heard when reporting monitor failures. Displaying view-creation, latest append or playback time would misidentify retained/reopened replies. Receipt does not establish audible playback; metadata is excluded from spoken text, keyboard stops and live announcements. The local receipt is not a server timestamp or a change to completion/provenance checks. Explicit instants at the existing internal constructor make preservation tests deterministic without sleeps or production clock overrides.

## 2026-12-02 - Preserve receipt instants per section instead of only in the header

- **Decision:** Supersede the header timestamp with an 11-DIP italic visual-only paragraph before each received section. Keep the extension version in the header. Initial sections use the captured reply's original UTC instant; streamed append batches capture their own local UTC instant before notification and retain it in the bounded registry. Queued presentation/recreation must never restamp them. A constructor-supplied registry clock supports deterministic tests without sleeps.
- **Rationale and alternatives:** A single reply-start time cannot reveal multipart arrival gaps. A changing header would lose earlier arrival evidence; view-time stamping would measure queue delay instead. Separate metadata paragraphs avoid altering spoken text, word anchors, section counts or seek targets while allowing Select All/plain-text/RTF copying of the whole visible reply. Italic type distinguishes metadata without relying on low-contrast tint; existing theme/High Contrast foregrounds remain authoritative. No extra live announcement, focus target or speech content is added.
- **Limits/deployment:** These are local accepted-section times, with shared instants for co-accepted sections, not token-generation or playback evidence. The intermittent replay report remains unexplained; the user says its gap was not very long, so the20s source lead is not attributed to that case. The user explicitly requests main redeployment and waives Exp testing for this106 deployment; offline checks and safe exact-target lifecycle gates still apply. Preserve the published105 outputs untouched.

## 2026-12-07 - Retain streamed-prefix identity through idle completion

- **Evidence:** In installed 0.5.123, the reader log records an initial 100-character speech command at 13:22:54, the stream closing for no growth at 13:23:36, and the same turn being delivered whole as 15 blocks at 13:23:37, starting again with a 100-character command. The new actual-DLL regression fails against the frozen 0.5.123 DLL because the idle timeout clears the original stream and its delivered prefix.
- **Decision:** An idle or unknown responding state after 20 seconds without streaming growth emits one content-free waiting diagnostic but does not close the registry or discard prefix tracking. Stable completion still validates the committed blocks and appends only the remaining blocks to that stream. Resumed growth resets the diagnostic. Existing chat/turn/monitor boundaries, changed-prefix refusal and extraction-loss closure remain in force.
- **Rationale and alternatives:** A delay is neither proof of completion nor permission to replay. Merely increasing the timeout or deduplicating by block length does not preserve identity. Keeping the existing bounded stream state lets confirmed completion use the already-established no-replay path without guessing new text or changing speech ownership. Runtime acceptance still requires separately approved Exp validation; no installation is part of this source repair.
- **Verification:** The actual-DLL monitor-stream route passes 35 assertions against 0.5.124 after failing against frozen 0.5.123. Six focused routes pass 684 assertions, and Visual Studio MSBuild/IDE builds pass without deployment. A broader native-reader assertion about passive Speaker synchronization fails on both fixed and frozen builds and remains separate; live Exp acceptance is pending.

## 2026-12-07 - Prove an empty active turn across busy startup

- **Evidence:** Exp 0.5.124 switched chat/context while responding, settled without a logical idle baseline, extracted 129 then 232 characters, and never advanced beyond `NewTurnUnconfirmed`. The actual-DLL startup fixture reproduces the missing admission against frozen 0.5.124.
- **Decision:** Preserve the earliest bounded, complete logical identity fence during busy/unknown startup. A separate path must observe an empty assistant turn with trusted responding evidence, pin its existing question/header identities, and account for every old row after that header as a realized footer/tool. Only later body identities outside the fence, in order under the same anchored question/header, may begin the turn. All old logical identities must remain in order. The proof survives a busy settled baseline and can end settling early; completion still requires the existing matching observations and ordinary delivery guards.
- **Rationale and alternatives:** Waiting until idle alone still discards the first reply. Accepting responding alone or merely a newly realized body could read old history. Reusing the strict idle-startup appended-question rule alone cannot recognize a question already present at the chat switch. The separate empty-turn proof preserves that rule and blocks latent old bodies, including bodies never realized when the fence was captured. Unsupported/missing metadata or no provably empty observed turn still fails closed.
- **Boundary:** No keyboard hooks, outgoing-prompt interception, new native API assumptions, speech ownership changes or main-instance installation. New source builds only into 0.5.125; frozen earlier binaries remain intact. Seven focused offline routes pass 819 assertions and both builds pass; Exp audible/no-replay acceptance remains pending.

## 2026-12-07 - Arm a fully exposed native first turn before row recreation

- **Evidence:** Repeated Exp 0.5.127 fresh-chat observations showed the exact `Microsoft.VisualStudio.Copilot.UI.HarnessUi.Sessions.HarnessResponseHeaderViewModel` before its accessibility name became an assistant label, followed by complete logical-row reference replacement in the same list/session. The first completed reply was never admitted; the next question/reply in that same chat was delivered and spoken.
- **Decision:** Use that exact underlying native model type as assistant-role evidence, retaining the original accessibility name and all conflicting body/footer/tool guards. When trusted responding proves an empty native first turn, establish its existing turn baseline immediately only if every logical row is exposed in order, the preceding question occupies the entire prefix, and every post-header row is a proven non-body footer/tool. Delivery still requires a fresh body and unchanged stable completion. Reference replacement after this established history-free turn follows the existing confirmed-turn path.
- **Safety/alternatives:** Do not bypass `HistoryChanged`, match text identities, or rebaseline replaced history. Any extra/unrealized preceding history, unseen old tail, populated answer, missing responding proof, stale fence or reset blocks this early shortcut and retains the previous startup proof. Exact native role recognition alone would still lose the delayed body's anchored proof after reference churn; early confirmation alone without complete history-free exposure could replay restored replies.
- **Boundary:** Offline 0.5.128 candidate only; Exp deployment, first/second-reply audible acceptance and retained-prefix/tool-gap acceptance are separate. Speech/capture/transcription and preferences are unchanged.

## 2026-12-07 - Renew the logical fence after each confirmed native reply

- **Evidence:** Exp 0.5.128 admitted/spoke the first 43-character reply after pre-churn empty-turn confirmation. A tab/list rediscovery supplied an idle logical baseline, allowing the second 57-character reply. The third native question/header appeared immediately as the latest empty turn (`later=0`), without a reset; its tool/multipart answer reached 2,336 characters and idle while admission remained `NewTurnUnconfirmed`. Source tracing confirms `ReadTail` ends at the latest preceding question, and retirement previously left `turnBaseline` consumed with no reusable logical fence. The former second-turn fixture deliberately exposed `later>0` and therefore did not cover this transition.
- **Decision:** At confirmed completion, validate/copy complete bounded logical identities into the next append fence and retire the old turn proof. Reuse the unchanged-prefix/ordered-question-header-body append rule. A new empty native responding turn may establish admission before its new tail references change only when every appended logical row is exposed in order and its post-header tail is proven non-body footer/tool. Preserve the completed history prefix throughout the active turn and revalidate it plus ordered new-turn identities per snapshot before streaming/delivery and again at renewal. Missing/changed/unsupported history refuses eligibility or renewal; it is never arbitrarily rebased.
- **Rationale/alternatives:** Observing `responding=true`, text growth/length or `later>0` alone is insufficient. Waiting for the short legacy later-turn interval fails once native headers are recognized immediately. Rebaselining while idle/busy could absorb or replay restored rows; renewal is restricted to the already-confirmed completion boundary. Keeping the old fence while active allows new-tail reference replacement but blocks fresh-looking old bodies under historical headers or changed old history. Identical next replies use the ordinary `BeginNewTurn` completion reset rather than text deduplication. The bounded logical reads reuse the existing snapshot where possible and perform no extra peer walks.
- **Boundary:** 0.5.129 offline candidate; first-turn behavior, retained stream prefixes, external audio/capture/transcription and preferences are unchanged. Frozen installed 0.5.128 is preserved. Exp deployment/audible three-turn and tool-gap acceptance remain separate.
- **Verification:** Visual Studio MSBuild/IDE builds and strict 20-runtime-file package verification pass. Seven focused routes pass 1,409 assertions, including actual-DLL native sequence 458 and shared monitor 507. The corrected sequence fails frozen 0.5.128 at second empty-turn admission; recorded frozen128 VSIX/DLL/Reader/harness hashes remain unchanged. No deployment, restart, live UI/debugger work or commit is part of this candidate.
