# Code summary

VsCopilotChatVoice is an independent Visual Studio Copilot Chat voice integration under
development. Its .NET Framework 4.8 solution contains a thin AsyncPackage VSIX, a separate
x64 WPF/System.Speech reader, an external-use net48 capture library, and an executable regression harness.

Watcher repair (local 2026-11-30): `ChatTranscriptReader` attaches underlying WPF item identities to `ChatItemInfo`.
`ChatTranscriptBuffer` (in shared `ChatTranscriptAnalyzer.cs`) retains a bounded known turn across identity-overlapping headerless tails.
`ReplyMonitor` resets this state at chat/lifecycle boundaries and closes/logs incomplete streams after sustained extraction loss;
the existing analyzer, stability tracker and stream planner still own classification, completion gating and no-replay checks.
`ChatTranscriptReaderRegressionTests` exercises the production extractor with offscreen WPF peers. See KEY_FLOWS.md.
The 0.5.105 follow-up makes responding observation independent of extraction, retries unavailable metadata and invalidates
stale cached lists for throttled rediscovery. `ChatTranscriptReader` bounds the attempted tail traversal and aggregate
character/marker budgets, refuses incomplete classifications, and excludes body markers inside tool subtrees.
`Directory.Build.props` owns the shared preview build version and absolute default `bin\<version>` output; the VSIX project
uses that version in its package filename. Speech/capture boundaries and reference-identity admission remain unchanged.
The local 2026-12-01 follow-up freezes a bounded row-identity baseline in `ChatTranscriptBuffer.BeginReplyTurn` when `ReplyMonitor` confirms a new turn.
Each snapshot's assistant body identities must be outside that baseline; caching a post-turn row before its body marker appears does not disqualify it.
Admission is rechecked per snapshot rather than latched after the first fresh body. Speech and capture remain external.
Local 2026-12-02 startup follow-up (0.5.103, uninstalled): `ChatTranscriptReader` also captures bounded logical item identities
independently of peer realization and retains the exposed preceding question. `ChatTranscriptBuffer` freezes the complete idle
startup identity baseline, admitting an initial turn only for an unchanged old prefix followed by new ordered question/header/body
identities. Unknown/oversized controls and changed prefixes fail closed; existing per-snapshot body freshness still applies.
Monitor/extraction, block and streaming checks pass offline; Exp acceptance and other missed-read-aloud causes remain open.
The 0.5.129 consecutive-turn candidate renews that complete logical fence only at confirmed completion.
`ChatTranscriptBuffer` also validates the completed-history prefix per active appended snapshot; `ReplyMonitor`
can arm a fully exposed empty native appended turn before its new-tail references change. See KEY_FLOWS.md;
offline fixtures do not establish Exp audible acceptance.
Local sentence-start trial: `ReplyBlockConverter` offers opt-in conservative plain-prose sentence chunks without changing ordinary conversion.
`ReplyStreamPlanner` uses identical chunking for incremental/final snapshots; `ReplyMonitor` holds candidate prefixes for two eligible observations
before admission/append, retaining exact committed-block comparison, turn/identity gates and final stable-idle completion. The frozen `.n100-ss1524`
trial had one user-confirmed complete, repeat-free multipart case with pauses. The follow-up `.n101-pg1621` package is now installed in Exp as 0.5.101.
Local paragraph-gap follow-up: `ChatTranscriptAnalyzer` also supplies streaming-only text with explicit paragraph boundaries between bodies and
after an identified body immediately followed by an identified tool. Ordinary `Text` remains unchanged. `ReplyBlockConverter` reports blocks
closed by an actual blank line; the opt-in planner can propose these without waiting for another readable block. Monitor growth/finalization
share this representation and the existing candidate/prefix/identity gates. Focused pre-commit regressions pass; the user confirmed shorter pauses
and no repeats in the multipart retest. Playback timing diagnostics use the existing package-owned `ReaderSpeechBackend.Log` delegate, so the
reusable playback controller does not directly require a VS Shell logging assembly in standalone tests.

Recovery retry (local 2026-11-30): the external controller's RecoveryForm adds a keyboard-reachable Try inserting again action. OriginRecoveryPresenter
uses RecoveryRetryResult to distinguish confirmed insertion from failure/possible insertion; ChatCommitSession releases only the owning confirmed
transcript or preserves its uncertainty warning. InsertionCoordinator reruns insertion with the original metadata identity/revision and Send disabled.
See KEY_FLOWS.md for the recovery chain. No speech, capture or insertion ownership moves into Visual Studio.

Settings appearance (local 2026-11-30): `SettingsView` paints a background-only alpha preview with contrasting text/caret and owns the Windows
ColorDialog via a small native-window owner adapter. A picker delegate enables isolated tests; accepted RGB values use the existing scoped save
pipeline, while transparency stays separate. Theme/High Contrast subscriptions are released on disposal. Forms/Drawing are framework UI references only.
Settings version header (local 2026-12-02, 0.5.104): `SettingsView` reads its loaded assembly's build-generated informational
version (without build metadata) into a fixed wrapping accessible header above the scrollable form. No settings/schema or speech changes.
The 0.5.105 Reader header uses the same `ExtensionVersion` helper. `CapturedReply` owns an immutable UTC receipt instant
supplied by local capture/import; `NativeReaderView.CreateDelivered` formats that original instant in local date/time/offset.
Streaming, playback and reopened views retain it. Header metadata stays outside the spoken/scrolled document and follows existing theme/accessibility rules.
The 0.5.106 follow-up moves receipt labels into visual-only paragraphs immediately before each received section.
`ReplyStreamRegistry` captures one local UTC instant per accepted append and retains `ReceivedReplyBlock` values;
`NativeReplyPlayback.SyncStream` forwards those unchanged, so delayed queue presentation/recreated views preserve arrival times.
`NativeReaderView.AddReceipt` adds no speech/navigation Segment; timestamps are italic, themed and included in document copying.
The installed version stays in the fixed header; initial section receipt instants still come from `CapturedReply`.

Live pill style (local 2026-11-30): `VoiceRuntimeSettings` publishes the effective immutable `InputPillStyle`; `ChatInputWiring` forwards changes through
the negotiated owner/session-bound `InputControllerClient` connection. `CapturePill` retains/replays the style across host launches; capture-mode
`PillHost` gives controller styles priority over standalone disk polling. No settings-path transfer, new assembly dependency or capture ownership change.

Installed preview lifecycle (2026-11-30): `DebugInstanceGate` / `FeatureGates` centralize preview admission and explicit overrides.
`ControllerLifecycle` models package-owned controller lifetime; `ControllerSupervisor` performs launches and idle-stop requests without taking
ownership of externally supplied controllers. Installed Debug self-enables, while launch helpers explicitly select disabled/external/package capture
and preserve insertion suppression. The external server serializes Start preparation and shutdown admission, revalidating stop/activity after awaits.
No capture, transcription or speech moves into devenv. Default packaging resolves controller and PillHost outputs separately, or uses a shared OutDir.

## Components

```mermaid
graph LR
	VSIX[VisualStudio VSIX shell] -->|build order and bundled executable only| Reader[Reader WPF process]
	Tests[Reader.Tests executable harness] -->|project reference| Reader
	Tests -->|project reference, external tests only| Capture[Capture net48 library / NAudio]
	Future[Planned toolkit and companion skill] -.->|not implemented| VSIX
```

Current input-control responsibility (source44): InputGestureCoordinator owns one selected
recording mode for both mouse and keyboard, snapshotting it into CtrlGestureDetector at Start.
ChatInputWiring consumes live mode changes for the next operation and presents source/mode-aware
guidance; SettingsView labels the persisted HoldKey identity as Recording key. ChatToolbarIntegration
hosts a themed vector TTS toggle with Checked/Unchecked persistence and fenced passive refresh.
No capture/speech ownership or dependency moves into VS. Confirmed call chains remain in KEY_FLOWS.md.

The 0.5.7 VSIX retains the compact grouped toolbar shell beside Customize AI with conservative
WPF discovery. Settings now opens its scoped dockable tool window; Mic and Speaker remain disabled.
The native prepared-fixture reader uses an external speech worker, while metadata/probe bridges
remain independently gated and do not provide production insertion or reply delivery. The user
approved the earlier 24-DIP group-height correction in Exp; full runtime acceptance remains separate.
Phase 4a adapts VoiceType capture/WAV/level logic at revision7c0b6f8 with recorded permission.
The capture project is not referenced or bundled by VSIX/Reader; no engine/model assets are copied.
The current native reader owns the Reader Tool Window presentation; the legacy Speak/Cancel sample fallback has been removed. The external worker remains the speech backend.
Phase 2 part 1 moves its speech-free document/navigation/preference types into
`src\Shared\ReaderDocument.cs`, compiled into Reader and VSIX. Their public names/behavior and
standalone assembly identity remain unchanged; the speech-owning ReaderWindow/CLI stay external.
Candidate30 adds a separate literal document path for explicitly copied text; existing paired
reply parsing is unchanged. The package owns this manual in-memory selection/reopen/retirement,
independent of native reply identity, catalog admission and automatic policy.
The native single-reply view is launch-gated for the approved Exp environment. The 0.4.3 audited single-reply
playback controller/typed external-worker adapter are wired into the native prepared-reply view; there is no legacy
Speak/Cancel fallback. Native frame/layout/focus/theme acceptance remains pending. The owner separates
reply/version/operation and speech-generation lifetimes,
dispatcher-bound selection/state, true acknowledged pause/resume and bounded event coalescing.
It has no preference-file, scrolling, activation or focus side effects; typed dispatcher change/task
notifications support presentation without polling. Prompt/version/operation revalidation fences synchronous
notification reentrancy before completion/seek restart/state commands/accepted Ready. NativeReaderView loads/saves through the shared
preference model, displays failure/missing-version notices and preserves silent open/paused switching;
its post-notification continuations preserve newer explicit choices and close/disposal intent.
Displayed status/warning Text binds to stable-ID accessible Names with polite live settings. A small
private VersionChoice RadioButton subtype marks only originating native/model Checked events, consuming
their origin before RadioButton group callbacks. A monotonic request revision captured before OnClick
fences superseded native Click and same-version saves; genuine same-mode peers persist immediately.
Nested peer/Click choices remain synchronous with inherited WPF automation/style/focus and no auto speech.
View disposal retires intent before owner shutdown; scoped Esc now includes owned buttons/radios while
leaving their other keys and dropdown/edit/scrollbar/slider native handling untouched.
Candidate31's private ReaderTextBox/ReaderTextPeer keep the control and automation peer stable,
forwarding a cached ITextProvider to the current document's native provider. Native providers
are retained per variant document, rather than repeatedly allocating peers on each switch;
document changes invalidate accessible children and notify existing text listeners. No private
WPF reflection, reconstructed text, focus change or speech ownership is introduced.
ReaderFrameLifecycle adds an owned Advise sink without replacing frame helpers; close requests Stop,
whereas docking/visibility/unload do not change playback lifetime. No new preference schema is added.
Actual built/installed model checks pass 379 assertions; all seven earlier routes and the targeted
independent audit pass. Exp 0.4.1 package/metadata loading and clean graceful shutdown are verified,
not migrated reader/layout/playback acceptance.

The 0.2.12 PoC build retains that toolbar appearance and adds `ChatBridgePoc`, explicitly
gated to Debug + Exp + launch environment opt-in. Its current-user-only named pipe defaults to inspecting
live WPF metadata through observed Session/Composer/ChatLog and composer-input/action paths,
plus inspected typed session-ID fields and passive draft-revision/trust/responding observation;
an additional launch gate accepts insertion-capability requests through `ChatDraftPoc` but always
refuses unproved native atomic editing. The unfenced draft getter/setter transaction was removed.
It cannot send or deliver replies. Production plans in
IMPLEMENTATION_PLAN.md supersede optional-VoiceType-app discovery with selective external-host
source reuse and native reader presentation. Capture source reuse is implemented for external probes only
(Phase 4a); production capture integration and full reader-feature migration remain planned. The native
presentation preview is implemented below.

The 0.3.0 PoC 2 build adds a native floating tool window (View > Other Windows > Copilot Voice
Reader (Preview)) with an external headless speech worker. devenv hosts presentation only; the worker
is the bundled `VsCopilotChatVoice.Reader.exe --speech-worker <pipe>`, talking JSON lines over a
current-user-only named pipe. The shared protocol/host files in `src\Shared` are compiled into the
VSIX, the Reader and the test project. This is a preview proof, not the production reader.

The 0.3.2 PoC 3 build adds a Debug/Exp/environment-gated log-only `ChatGesturePoc`, a pure
Ctrl gesture state machine and a same-user/session nonblocking recording mutex. The observer
shares the toolbar's verified picker, attaches to the nearest chat panel and queues fake
capture acknowledgements. It never handles input, opens a microphone, edits or sends. Physical
Right Ctrl proof remains unavailable; ordinary Ctrl shortcuts passed live in Exp.
Release-side invalidation and Ctrl-up held-input checks guard native shortcut key-down suppression;
Escape up also cancels. Patched physical Toggle/shortcut/Escape-release passed in Exp;
two live Exp instances proved focus-cancelled ownership handoff and reacquisition. The bounded
result is accepted with release-side adaptation; microphone/production input remains unimplemented.

## Structural symbols

The 0.4.0 Phase 1 foundation adds a separately gated metadata-only endpoint. `ChatMetadataBridge`
reuses conservative discovery and extracted exact native binding capture, tracking one observation
epoch per supported chat anchor. Shared typed requests/targets/responses and the server/client handle
current-user, kernel-peer-checked discovery and per-connection correlation/lifetime fences. No draft,
reply, editing, send or microphone is exposed. The approved ambiguity-recovery fix and stronger
negative tests passed independent audit closure. Native instance checks passed; conversation-target
status and epoch retirement/recreation passed on the first populated SDK chat. Acceptance remains
metadata-only: two live SDK chats, cross-instance isolation and graceful shutdown are now verified.
Blank/history-only surfaces without a live supported binding still expose no target.

### VsCopilotChatVoice.VisualStudio

| Symbol | File | Responsibility |
| --- | --- | --- |
| `VsCopilotChatVoice.VisualStudio.VoicePackage` | `src\VsCopilotChatVoice.VisualStudio\VoicePackage.cs` | Background-loadable package; owns/disposes toolbar, gated bridge/gesture observers and native IVsSolutionEvents subscription; passive solution/admission/presentation settings refresh with fail-closed playback availability; tool-window creation, dynamic VS resources and activity logging. |
| `ChatToolbarIntegration` | `src\VsCopilotChatVoice.VisualStudio\ChatToolbarIntegration.cs` | Bounded visible-picker discovery, conservative placement, accessible controls, duplicate/lifetime handling; measured mic interior fill with separate recording highlight and reset on detach. No speech or SDK dependencies. |
| `ChatBridgePoc` | `src\VsCopilotChatVoice.VisualStudio\ChatBridgePoc.cs` | Opt-in Exp pipe, bounded native target discovery and separately gated atomic-insertion capability refusal. No draft mutation or send/reply protocol. |
| `ChatTargetObservation` | `src\VsCopilotChatVoice.VisualStudio\ChatTargetObservation.cs` | Passive native-target epoch and draft-notification counter, trust/responding streams, automatic terminal teardown and primitive diagnostic retention. Does not read/write a draft or invoke commands. |
| `ChatDraftPoc` | `src\VsCopilotChatVoice.VisualStudio\ChatDraftPoc.cs` | Explicit unsupported-atomic-edit refusal, bounded request validation, cancellation, non-evicting request deduplication and immutable-slot metadata checks; no draft access or send. |
| `ChatGesturePoc` | `src\VsCopilotChatVoice.VisualStudio\ChatGesturePoc.cs` | Gated chat-root preview-event observer, focus/lifetime cancellation, counters/decisions, fake asynchronous readiness/stop/result and thread-affine mutex adapter. No audio or delivery. |
| `ChatInputWiring` | `src\VsCopilotChatVoice.VisualStudio\ChatInputWiring.cs` | Independent Debug/Exp offline/capture opt-ins; saved-key/mic external status lifecycle, bounded acknowledged reader-stop barrier before Start, dispatcher/session/generation fences, coalesced negotiated level feedback, visible Failed retirement and speech-pause cleanup. No in-IDE capture/transcription or delivery. |
| `ReadAloudCaptureStop` | `src\VsCopilotChatVoice.VisualStudio\ReadAloudCaptureStop.cs` | Registers native/legacy/settings Preview stop callbacks; blocks extension-owned speech starts and awaits existing UI retirement plus verified owned-worker exit. Returns a recording-lifetime pause; cancellation observes late cleanup. No content IPC or synthesis. |
| `ChatMetadataBridge` | `src\VsCopilotChatVoice.VisualStudio\ChatMetadataBridge.cs` | Gated metadata endpoint adapter; composite native identity/epoch capture, per-anchor passive observation, UI-thread retirement and package disposal. |
| `PublicReplyConnectionProbe` | `src\VsCopilotChatVoice.VisualStudio\PublicReplyConnectionProbe.cs` | Separate Debug/Exp diagnostic: bounded trusted-target wait, public broker/active-session identity match and short interaction event-count subscription with owned cleanup. No contents/delivery/session creation/resume. Live29 obtained proxy but active getter returned null; matching/subscription remain unproved and automatic feed disabled. |
| `ExplicitReplyDelivery` / `ExplicitReplySelection` | `src\VsCopilotChatVoice.VisualStudio\ExplicitReplyDelivery.cs` | Separate Debug/Exp/native-preview explicit-source gate; owns endpoint/inbox and emits unique sole-target Added arrivals. Exact retained-reference origin/epoch checks distinguish idle start eligibility from active busy-origin lifetime; latest selection stays strict. No automatic native completion capture or Send. |
Native orchestration/retirement flows are indexed in `KEY_FLOWS.md`; current live acceptance receipts are in `PROJECT_STATE.md`.
| `SettingsToolWindow` / `SettingsView` | `src\VsCopilotChatVoice.VisualStudio\SettingsToolWindow.cs`, `SettingsView.cs` | Dockable (floating-by-default) scoped speech/audio/appearance settings view. Actually edited fields save as narrow patches immediately (sliders debounced400ms), preserving external Speaker/queue changes; live window merge and persisted effective appearance/audio. Reset is the footer button. Explicit checked effective Off-to-On emits post-save SpeakerEnableRequested; ordinary refresh/inheritance/other fields remain passive. Pane-constructor view/lazy package store support early VS restoration. Opened from View > Other Windows (`0x0101`), chat-toolbar gear and reader-header gear. |
| `VsThemedStyles` | `src\VsCopilotChatVoice.VisualStudio\VsThemedStyles.cs` | Self-contained XAML styles (Button, IconButton, VersionChoice, RadioButton, CheckBox, ComboBox, ComboBoxItem, Slider) driven only by `EnvironmentColors` brush keys; disabled controls dim by opacity; selected/hover/pressed states use an accent `MainWindowActiveDefaultBorder` border (the HoverActive/Down fills are light plates in dark themes, remapped in `Parse`). Used by SettingsView and NativeReaderView; the accent (checkbox, slider, selected Concise/Detailed segment, text highlight) is `MainWindowActiveDefaultBorder`; no dependency on VS-internal themed-dialog styles. |
| `SpeechPreview` | `src\VsCopilotChatVoice.VisualStudio\SpeechPreview.cs` | Settings Preview helper: sends options plus text and waits for the worker's Completed/Faulted (or cancel/timeout) so the host is not torn down at the options acknowledgement. |

| `ReaderToolWindow` | `src\VsCopilotChatVoice.VisualStudio\ReaderToolWindow.cs` | Native-only float-first ToolWindowPane registration inside a stable non-focusable WPF host captured by VS. Stops/fences child replacement, retains the same reply's view/position, exposes the current native child for hiding and owns frame notifications/sink/view disposal. VS manages geometry. Disabled preview configuration fails explicitly; no legacy fallback. |
| `NativeReaderPreview` | `src\VsCopilotChatVoice.VisualStudio\NativeReaderPreview.cs` | Exp/main-instance environment gate, isolated preference override and repo-standard FileAndForget observation for the native reader. No legacy sample view, reply feed or automatic speech. |
| `NativeReplyPlayback` | `src\VsCopilotChatVoice.VisualStudio\NativeReplyPlayback.cs` | Native shared-policy adapter over canonical supplied replies and external controller speech. Retains detached pending-Stop ownership; retirement first disconnects dispatcher-owned policy/view callbacks without acknowledging worker exit, then independently awaits verified current/previous view retirement. No authoritative native completion source. |
| `NativeReaderView` | `src\VsCopilotChatVoice.VisualStudio\NativeReaderView.cs` | Owning-dispatcher presentation over the audited owner; shared documents/navigation/preferences, native accessible transport/version/Follow, exact word seek, focused-text keyboard scope, wrapping and dynamic VS/system/High Contrast resources. Copied replies use literal Detailed text and an unverified-source/completion label. No speech ownership or visibility-disposal coupling. |
| `CopiedReply` | `src\VsCopilotChatVoice.VisualStudio\CopiedReply.cs` | One explicit injected clipboard read; bounded Unicode/control/line validation and immutable in-memory Detailed-only paragraph conversion. Manual metadata, no fabricated conversation identity, clipboard monitor/writer or persistence. |
| `ReaderFrameLifecycle` | `src\VsCopilotChatVoice.VisualStudio\ReaderFrameLifecycle.cs` | Owned IVsWindowFrame2.Advise subscription implementing Notify/Notify2/Notify3; ref save-options preserved, explicit close Stop observed asynchronously, other frame notifications no-op, exact Unadvise. Missing registration disables Play. Synthetic tests do not prove native close delivery/retention. |
| `ReaderPlaybackController` / `ReaderPlaybackPhase` | `src\VsCopilotChatVoice.VisualStudio\ReaderPlaybackController.cs` | Audited single-reply owner: dispatcher affinity, segment/suffix/word selection, section-ID variant mapping, acknowledged pause/resume, exactly-once completion, bounded early-event coalescing and launch/session/operation fences. Strong RetirePlaybackAsync retains all outstanding startups through Stop/disposal/replacement and preserves raw worker failure/refusal; abandoned late launches retire independently after dispatcher shutdown without blocking ordinary replacement startup. Unverified retirement blocks launch. Changed/background tasks connect only the gated view. |
| `ReaderSpeechBackend` / `IReaderSpeechBackend` / `IReaderSpeechSession` | `src\VsCopilotChatVoice.VisualStudio\ReaderSpeechBackend.cs` | Internal typed test seam and real SpeechWorkerHost adapter; cancellable external startup, prompt generation and native Cancel awaiting exact verified host retirement before success; audio restoration in finally. No System.Speech or Reader assembly reference. |
| `VoiceCommands.vsct` | `src\VsCopilotChatVoice.VisualStudio\VoiceCommands.vsct` | View > Other Windows Reader, Settings and explicit Read copied reply commands; copied reading adds no shortcut. |

### Shared (compiled into VSIX, Reader and Tests)

| Symbol | File | Responsibility |
| --- | --- | --- |
| `SpeechWorkerProtocol` / `WorkerMessage` / `BoundedLineReader` / `ReplyText` | `src\Shared\SpeechWorkerProtocol.cs` | Message DTO, size limits, strict parser, bounded line reader and the word/offset model. |
| `SpeechWorkerHost` | `src\Shared\SpeechWorkerHost.cs` | Pipe server, bounded serialized writes, worker PID/generation/command checks and cancellation epochs. RetireAsync exposes exact single-flight verified worker-exit completion, reused by native cancellation, failed/cancelled startup and capture barrier. Capture-only launch/Speak suspension and owned-host registry; ordinary Cancel compatibility unchanged. |
| `SpeechOptionsSnapshot` / `SpeechOptionsWire` | `src\Shared\SpeechOptions.cs` | Internal sealed immutable speech-free voice/default/rate/volume snapshot and strict schema1 profile codec, linked into Reader/VSIX/Tests. Settings/runtime supplies the effective snapshot; configured-speech Host API/current-generation OptionsApplied event applies it only in the external worker. |
| `SpeechVoiceCapability` / `SpeechCapabilityReport` / `RememberedVoiceAvailability` / `SpeechCapabilities` | `src\Shared\SpeechCapabilities.cs` | Internal speech-free versioned engine/voice/default/bounds DTO, strict bounded UTF8 serialization/parser and explicit remembered-name availability without substitution. Source-linked into Reader/VSIX/Tests. |
| `SpeechCapabilityQuery` | `src\Shared\SpeechCapabilityQuery.cs` | Internal unwired owned-child Reader query; API-entry deadline, dedicated orchestration/bounded drains, pool-independent waits/prelaunch expiry fence and exact-child cleanup. Source-linked into Reader/VSIX/Tests; original queued-deadline finding closed independently. Native synchronous calls remain nonpreemptible. |
| `ReaderBlockValidation` / `TextToken` | `src\Shared\ReaderBlockValidation.cs` | Internal pure header/number/token/readability/section-ID validation extracted without changing legacy order/messages/formatting/offsets; source-linked into Reader/VSIX/Tests and reused by the captured-history model. |

Gesture sources are compiled into VSIX and Tests only:

Metadata contracts/server and `PipePeerIdentity` are also compiled into VSIX/Tests; the
bounded speech/framing, capability contracts/query and shared reader model sources are compiled into the Reader. `ChatBridgeContracts.cs` defines
`BridgeRequest`, `BridgeTarget`, `BridgeResponse` and strict bounded schema parsing;
`ChatMetadataServer.cs` defines the owned endpoint and read-only peer/lifetime-verifying client.
`PipePeerIdentity.cs` shares current-user pipe ACL and safe-handle kernel peer checks with speech.

| Symbol | File | Responsibility |
| --- | --- | --- |
| `CtrlGestureDetector` / `GestureDecision` | `src\Shared\CtrlGestureDetector.cs` | Serialized pure Hold/Toggle state machine, configurable Ctrl side, tentative gestures, startup races and cancellation/late-result fencing. |
| `InputGestureCoordinator` / `InputGestureDecision` | `src\Shared\InputGestureCoordinator.cs` | Phase5 speech-free mouse/keyboard intent over the Ctrl detector, backend/read-aloud-stop gates, physical press fencing, review-only intent and generation-correlated lifecycle. Consumed only by gated offline input wiring; linked into VSIX/Tests, not Reader; no capture/mutation/send. |
| `InputControllerProtocol` / `InputMessage` / `InputControllerClient` | `src\Shared\InputControllerProtocol.cs`, `InputControllerClient.cs` | Source-linked status-only IPC, default Offline fence or explicit capture selection, strict 128-byte framing, current-user kernel peer/session/generation checks and bounded queues. Optional CaptureWindowMetadata negotiation permits a positive HWND on Start only; default traffic/responses remain five fields. Five-second commands; bounded terminal tracking; owned-pipe cancellation. No text/audio/path payload. |
| `ExternalCaptureDriver` / `CaptureOutcome` | `src\Shared\ExternalCaptureDriver.cs` | External-process-only Phase5 adapter: coordinator decisions to ownership + `CaptureSession`, release after confirmed retirement, ceiling review-only; pending native cleanup retains session/mutex for retry, completed timeout does not, and failed owned-WAV deletion is explicit/retryable. Linked only into Reader.Tests; never into the VSIX. Synthetic sources only. |
| `GuardedCommitPolicy` / `CommitDecision` / `ICommitTarget` / `ICommitClipboard` | `src\Shared\GuardedCommitPolicy.cs` | Pure Phase5 commit/recovery policy: lazy dispatcher binding, 4,096-id cap without replay eviction, exact-origin/revision append, verify before one never-retried send, retained recovery and explicit cancellation refusal reasons. Append failure statuses guarantee no mutation; uncertainty is throw/null. Linked into Tests and external InputController for recovery Copy composition; no native insertion. |
| `SingleThreadGuard` | `src\Shared\SingleThreadGuard.cs` | Unchanged first-use thread binding extracted for Tests, InputController and external Reader; avoids importing commit/recovery logic into Reader. |
| `BridgeCommitMapper` / `DraftTextKnowledge` | `src\Shared\BridgeCommitMapper.cs` | Pure fail-closed mapping of the passive bridge's `BridgeTarget` to `CommitOrigin`/`CommitTargetState` (unknown trust/busy/emptiness resolve to the safer answer; no content read). Linked only into Reader.Tests. |
| `ChatCommitSession` / `RecoveryView` / `CommitNotice` / `CommitMessages` | `src\Shared\ChatCommitSession.cs` | Pure per-chat recovery model over one `GuardedCommitPolicy`: origin refusal, content-free notices, Copy/Dismiss/Cancel recovery view, reason-to-message table. Linked into Tests and external InputController; actual origin/transcript feed not registered. |
| `ExternalDraftContract` / `ExternalDraftBinding` / `IExternalDraftHelper` | `src\Shared\ExternalDraftContract.cs` | Pure Part3 identity-to-HWND/prompt and revision-guarded append contract with correlated append-only/readback acknowledgements, explicit uncertainty and no retry. Linked into Tests and external InputController for immutable recovery binding; native/legacy UIA unsupported. `InputHelperRegressionTests` / `--input-helper-probe`: 66 fake assertions. |
| `GuardedClipboardAdapter` / `IGuardedClipboardBackend` / `ClipboardWriteReceipt` | `src\Shared\GuardedClipboardAdapter.cs` | Pure Part4 STA/dispatcher and reentrant fences; injected revision-guarded backend; one write, exact acknowledgement or visible policy Copy failure retaining text. Linked into Tests and external InputController with RecoveryClipboardBackend; real access only via explicit gated smoke until runtime integration. `InputClipboardRegressionTests` / `--input-clipboard-probe`: 43 fake assertions. |
| `OriginRecoveryPresenter` / `RecoveryPresentation` / `IOriginRecoverySurface` | `src\Shared\OriginRecoveryPresenter.cs` | Pure Part5 originating-instance/HWND/chat and displayed-request-bound Copy/dismiss callbacks, content-free notices, explicit native unsupported declaration; stale/reentrant/thread/detach fences. Linked into Tests and external InputController; fake surface verified, actual UI host not registered. `InputSurfaceRegressionTests` / `--input-surface-probe`: 33 assertions. |
| `RecordingOwnership` / `OwnershipResult` | `src\Shared\RecordingOwnership.cs` | Current-user ACL-restricted Local mutex, nonblocking ownership, abandonment reporting, local recursive-acquire refusal and thread-affine release/disposal. |

Settings sources are compiled into VSIX and Tests, not Reader. The 0.5.7 Settings foundation consumes
scoped speech/audio/appearance state; later separately gated native Speaker/queue wiring is described
above. Ungated Mic/Speaker previews remain disabled and speech execution stays external.

| Symbol | File | Responsibility |
| --- | --- | --- |
| `SettingsIdentity` | `src\Shared\SettingsIdentity.cs` | Fully qualified Windows solution paths, case/dot/extended-prefix normalization and stable SHA256 scope keys; no raw solution paths in filenames. |
| `VoiceOverrides` / `EffectiveVoiceSettings` / `EffectiveSetting` / `HoldGestureKey` | `src\Shared\ScopedVoiceSettings.cs` | Immutable scoped overrides and per-value inheritance origin; saved validated HoldKey defaults to Left Ctrl, with a pure environment-override resolver and no gesture-library dependency. No audio or availability enumeration. |
| `VoiceSettingsPatch` / `VoiceScopeSnapshot` / `ScopedSettingsStore` | `src\Shared\ScopedVoiceSettings.cs` | Selected-field merge under bounded exclusive file-handle locks, strict XML schema/revisions, atomic writes, one-time untouched legacy import and owned metadata-only watcher invalidation/error/disposal. Persists speech, audio-policy and appearance fields; window values remain temporary and precedence is window > solution > global. |
| `VoiceRuntimeSettings` | `src\VsCopilotChatVoice.VisualStudio\VoiceRuntimeSettings.cs` | Effective runtime snapshot and external voice capability/selection state; Refresh resolves a complete scoped snapshot before atomic replacement, preserving window > solution > global precedence across native solution transitions. Used by Preview/native playback. |
| `SettingsView` | `src\VsCopilotChatVoice.VisualStudio\SettingsView.cs` | Scoped WPF editor with edited-field-only persistence, live window patches, inheritance/clear/reset, voice/rate/volume Preview/Stop, audio/appearance controls and separate explicit Speaker-enable intent. Hold key is Global/Solution editable and startup-applied; temporary Window scope is read-only for this restart-only choice. |
| `AudioPolicy` | `src\VsCopilotChatVoice.VisualStudio\AudioPolicy.cs` | External Core Audio session duck/suppress policy with VS/worker exclusion, per-session restoration and partial-failure rollback. |

Captured-history source is compiled into VSIX, external Reader and Tests. Slice D adds an opt-in
external Reader consumer; the VSIX has no production reply-feed consumer.

| Symbol | File | Responsibility |
| --- | --- | --- |
| `CapturedConversationIdentity` / `CapturedReplyInput` / `CapturedReplyBlock` / `CapturedReply` / `CapturedReplySnapshot` | `src\Shared\CapturedReplyCatalog.cs` | Internal immutable instance/session/client identity and defensive captured variants/snapshots around a mutable caller DTO; completion is caller-asserted, not native authority. Optional Concise remains absent. |
| `CapturedReplyCatalog` / `CaptureReplyResult` | `src\Shared\CapturedReplyCatalog.cs` | Locked in-memory catalog: ordered bounded append, exact stable-ID dedup/conflict/capacity outcomes, explicit selection/manual-arrival flags, clear/disposal and no persistence/eviction. Future callers must surface refusals. |
| `ExplicitReplyRequest` / `ExplicitReplyResponse` / `ExplicitReplyProtocol` | `src\Shared\ExplicitReplyProtocol.cs` | Separate bounded version1 supplied-completed-reply envelope; native instance/session/client/epoch, stable reply ID and supplied variants. Source-linked into VSIX, Reader sender and Tests; metadata protocol remains content-free. |
| `ExplicitReplyInbox` | `src\Shared\ExplicitReplyInbox.cs` | VSIX/Tests-only current/trusted/idle target admission, epoch retirement, immutable existing bounded catalogs and sole-current-target manual latest selection. No preference IO or native authority fabricated from completion assertion. |
| `ExplicitReplyServer` / `ExplicitReplyClient` | `src\Shared\ExplicitReplyTransport.cs` | Current-user named pipe, kernel peer/server PID checks, correlated outcomes and15-second closed-stream deadlines; no automatic retry or reply logging. Reader CLI supplies one explicit frame on stdin. |
| `ExplicitReplyCommand` | `src\VsCopilotChatVoice.Reader\ExplicitReplyCommand.cs` | External Reader `--deliver-native-reply <VS-pid>` sender; replaces client PID, reports outcome/type only and creates no speech/UI. Does not install/update the companion skill. |

Phase6 slice B sources and their slice A policies compile into external Reader and Tests, not VSIX.
Slice D adds external Reader entry and injected native-event seams; default-off factories still add
no startup/native feed activation. Existing unbound UI/default behavior stays unchanged.

| Symbol | File | Responsibility |
| --- | --- | --- |
| `ReplyPlaybackPolicy` / `ReplyQueuePolicy` / `ReplyPlaybackPhase` / `ReplyPlaybackAction` | `src\Shared\ReplyPlaybackPolicy.cs` | Serialized pure decisions over an owned existing catalog: finish-then-latest, immediate-after-Stop-ack, read-all; explicit skipped IDs, unchanged history bounds/dedup, Speaker Off/defaults, pause/resume/stop and existing capture/read-aloud-stop signal fencing. No UI/reader/speech execution. |
| `ReplyPlaybackDecision` / `IReplyPlaybackClock` | `src\Shared\ReplyPlaybackPolicy.cs` | Immutable content-free command identity/reply generation/reason/admission/skip receipts; injected monotonic five-second deadlines and dispatch validation. Completion across pending start/pause/resume retires obsolete acknowledgements. |
| `SpeakerStateModel` / `ISpeakerPreferences` | `src\Shared\SpeakerStateModel.cs` | Mandatory path/backend injection, existing Speaker-only patch and scope resolution, temporary Window override, exact save receipts, atomic refreshed snapshot and explicit error/thread/reentrancy fences. No default preference path or filesystem implementation. |
| `ReplyPolicyRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ReplyPolicyRegressionTests.cs` | Fake-only queue533/automatic177/Speaker89 routes; isolated memory preferences, actual external Reader policy presence and VSIX exclusion. No live proof. |
| `SpeakerPreferences` | `src\Shared\SpeakerPreferences.cs` | Exact opt-in storage port, pinned injected directory root, atomic ScopedSettingsStore persistence without legacy import, read-only missing-file behavior, corruption propagation and Speaker-only global/solution patches. |
| `ReplyDeliveryAdapter` / `ICompletedReplySource` | `src\Shared\ReplyDeliveryAdapter.cs` | Gated source subscription with per-event source/input origin fences, caller-completion checks, explicit catalog admission statuses, bounded catalog semantics and late-callback disposal. No authoritative native event implementation. |
| `ReplyPolicyDriver` / `IReplyPlaybackReader` / `ReplyReaderSignal` | `src\Shared\ReplyPolicyDriver.cs` | Serialized bounded command/signal dispatch into reader entry-point port; generation/command/action acknowledgement fences, completion/failure, existing capture signals and Tick deadlines. Publishes ReaderStopped proof for explicit failure recovery; Start20s and Stop/Pause/Resume5s. Ordinary close awaits Stop or confirmed instance disposal. Native dispatcher teardown may explicitly detach a closing policy without changing ReaderStopped; its owner separately verifies worker retirement. Failed-but-verified-stopped close preserves Failure. |
| `ReplyPolicyRuntime` | `src\Shared\ReplyPolicyRuntime.cs` | Default-off external composition of real injected Speaker storage, same-origin reply admission and driver; confirmed preference changes before policy adoption, no past-reply replay, cleanup on failed construction; failed source retirement cannot skip driver Stop/disposal. No CLI/UI activation. |
| `ReplyIntegrationRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ReplyIntegrationRegressionTests.cs` | Isolated persistence77, fake delivery40 and driver111; attachment rollback, independent source/driver retirement, actual Reader inert-factory and VSIX isolation checks, no real preferences/speech/chat. |
| `ReaderReplyBinding` / `IReaderReplyEntryPoint` / `ReaderEntrySignal` / `ReaderReplyRuntime` | `src\Shared\ReaderReplyBinding.cs` | External Reader-only exact-opt-in policy composition and verified entry-state/generation mapping; forwards user version pause and retains bindings through Stop acknowledgement or actual entry disposal. No VSIX compilation. |
| `ReaderReplyDocuments` | `src\Shared\ReaderReplyBinding.cs` | In-memory paired-document preparation through the existing validated Reader schema; section correlation, remembered variant intent and absent-Concise fallback before presentation replacement. |
| `OwnedResourceCleanup` | `src\Shared\OwnedResourceCleanup.cs` | Pure ordered all-resource/all-operation retirement with aggregate failure propagation; source-linked into Reader/VSIX/tests for reader/settings/package/metadata ownership, no process/audio implementation. |
| `ErrorBoundaryRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ErrorBoundaryRegressionTests.cs` | Fake resource cleanup, actual-DLL cancellation/deferred-release seams and Reader diagnostic redaction; no real preferences/audio/UI/processes. |
| `ExternalFailureCleanupRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ExternalFailureCleanupRegressionTests.cs` | Fake owned worker/pill/engine/owner processes, simulated ready-source unplug, failed output drains, content-free diagnostics and exact child/WAV/mutex retirement; no real audio, VS or clipboard. |
| `NativeReplySubscription` / `INativeReplyEvents` | `src\Shared\NativeReplySubscription.cs` | Provider-injected completed-event subscription, origin/validation fences, defensive snapshots, bounded dispatcher backlog and explicit content-free refusals/disposal. No concrete live provider or default subscription. |
| `ReaderReplyBindingRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ReaderReplyBindingRegressionTests.cs` | Speech-free binding68 and native-subscription29 routes with fake clocks/entries/events/dispatchers, preference-error fallback, outer-runtime affinity/cleanup, attachment rollback and uniquely owned preference directories. |
| `ReaderReopenCoordinator` / `IReaderReopenHost` / `ReaderReopenContext` / `ReaderReopenIntent` | `src\Shared\ReaderReopenCoordinator.cs` | Exact-opt-in external-only completed-reply/catalog admission, ordered pending delivery, correlated non-activating host-show acknowledgement, intent/path forwarding and owned timer/source/host cleanup. No concrete window/process factory, live subscription or preference IO. |
| `ReaderReopenSignal` / `ReaderReopenStatus` | `src\Shared\ReaderReopenCoordinator.cs` | Content-free generation/presentation/focus acknowledgement and explicit suppression/timeout/origin/failure/cleanup outcomes. |
| `ReaderReopenRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ReaderReopenRegressionTests.cs` | Reopen31 and cleanup61 fake routes; immutable pending data, bounds/origin/gates, timer-owned constructor rollback, full terminal-failure disposal and callback inertness, ordinary dismissal/reopen, pinned temporary mode paths and dispatcher affinity. |

Slice E acceptance tooling: `Test-VsixInstallation.ps1` retains installed mode and adds strict isolated
build entry/hash/reference/prefix/size verification; `Test-VsixPayloadGuard.ps1` supplies15 archive
fixture assertions and installed-mode compatibility. `Invoke-OfflineRegressionSweep.ps1` runs
allowlisted offline routes serially; `Test-OfflineRegressionSweep.ps1` uses a single-route fake executable
to verify stderr, exit and summary guards without recursively running the full sweep.

### VsCopilotChatVoice.InputController

Slice8 source-links the existing GuardedCommitPolicy/ChatCommitSession/ExternalDraftContract/
GuardedClipboardAdapter/OriginRecoveryPresenter unchanged into this external process (also Tests,
still excluded from Reader/VSIX). Slice C adds explicitly gated capture-to-insertion and standalone external recovery presentation; no VSIX/Reader insertion references.

Source42 adds request-scoped `inserted <guid>` through CapturePill/PillRunnerBridge/PillHostProtocol/
PillHostController/PillModel. CaptureControllerServer publishes it only after insertion returns true
and final cancellation sealing confirms success. Matching Transcribing/Committing requests reuse
guarded hidden completion; transcription-only3-second notices and other terminal durations remain.
Protocol regressions cover both host modes and state/dwell fences; the existing insertion-coordinator
fake capture fixture now checks actual pill routing, held completion and final-seal cancellation.
IDE no-deploy build passes; these added checks are compiled, not executed. No verification reads change.

| Symbol | File | Responsibility |
| --- | --- | --- |
| `RecoveryClipboardBackend` / `RecoveryClipboardReason` | `src\VsCopilotChatVoice.InputController\RecoveryClipboard.cs` | STA guarded explicit Copy replaces all previous formats with Unicode transcript text, without reading the original clipboard. Bounded lock retries, owner/sequence checks, exact receipts and content-free reasons; uncertainty retains recovery. Only gated smoke snapshots/restores originals. No preferences. |
| `IRecoveryClipboardPort` / `ClipboardSnapshot` / `ClipboardStamp` / `ClipboardBitmap` | `src\VsCopilotChatVoice.InputController\ClipboardSnapshot.cs` | Shared bounded clipboard representation: exact byte-format data and reconstructable bitmap dimension/stride/depth/pixels, plus sequence/owner stamps. Contracts remain external to VSIX/Reader. |
| `NativeRecoveryClipboard` | `src\VsCopilotChatVoice.InputController\NativeRecoveryClipboard.cs` | Win32 message-only owner/open-lock, bounded public HGLOBAL bytes and round-tripping bitmaps. Preallocated publication closes to settle Windows format synthesis, then bounded strict owned-stamp reacquisition precedes acknowledgement. Unsupported/private handles refuse; no speech/mic/draft/UI read. |
| `RecoveryPasteClipboard` | `src\VsCopilotChatVoice.InputController\RecoveryPasteClipboard.cs` | UIA-worker-STA transient paste backend over the shared native port: original-data and sequence/owner fences before Unicode publication, locked exact restore verification and visible single-use failures. Owns in-memory saved state; no automatic retry or user clipboard clearing. |
| `UiaRealClipboard` | `src\VsCopilotChatVoice.InputController\Insertion\UiaRealInput.cs` | Lazily owns one native port on the UIA worker through paste/restore; delegates snapshot guards to RecoveryPasteClipboard and disposes the port before provider-worker teardown. External controller/standalone insertion helper only, not VSIX/Reader. |
| `RecoveryActionController` | `src\VsCopilotChatVoice.InputController\RecoveryActionController.cs` | Debug/capture/input/verified-Exp-owner gated composition of unchanged per-origin recovery and presenter with injected registry/surface. Exposes Copy/dismiss callbacks and visible adapter refusal. No concrete VS UI/origin feed registered. |
| `InsertionCoordinator` / `InsertionTargetModel` | `src\VsCopilotChatVoice.InputController\InsertionRuntime\InsertionCoordinator.cs` | Exact dual opt-in, frozen metadata/provider identity and revision, one best-effort empty-draft insertion, never Send, explicit Copy-only retained recovery with presentation retry. All effects injected. |
| `ICaptureInsertion` | `src\VsCopilotChatVoice.InputController\InsertionRuntime\CaptureInsertionContract.cs` | External Prepare/Complete/Cancel lifecycle port, fakeable without compiling native bindings into Tests. |
| `CaptureInsertionHost` / `MetadataInsertionResolver` / `ProviderInsertionAdapter` / `InsertionRecoverySurfaces` | `src\VsCopilotChatVoice.InputController\InsertionRuntime\CaptureInsertionHost.cs` | Gate-only external STA/recovery dispatcher, peer-verified sole-target metadata resolution, existing UIA adapter and bounded provider worker, guarded clipboard and non-activating Copy/Dismiss form; pending recovery refuses new recording. |
| `UiaGuardedInputFocuser` / `IUiaInputFocuser` / `IUiaInputClicker` | `src\VsCopilotChatVoice.InputController\Insertion\UiaInputFocuser.cs` | Injected frozen-element focus with owner/lifetime/foreground/visibility/runtime-key preflight and post-click checks; no activation. |
| `UiaRealInputClicker` | `src\VsCopilotChatVoice.InputController\InsertionRuntime\UiaRealInputClicker.cs` | Controller-only bounded-point mouse click, frozen-input hit containment, owner/foreground/modifier guards and partial-button release; never keyboard Send. |
| `InputInsertionCoordinatorRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\InputInsertionCoordinatorRegressionTests.cs` |301 assertions through fake metadata/clipboard/keys/focus/recovery plus fake PCM/engine capture; actual controller inclusion and Reader/VSIX exclusion. |

Standalone net48 x64 console endpoint, built by the solution but not referenced or packaged by the VSIX.
`InputControllerOptions` preserves exact offline mode and adds explicit capture mode with user-supplied engine/
model configuration and exact hardware gate. `Program` monitors owner exit and selects `InputControllerServer`
(unchanged offline acknowledgements) or `CaptureControllerServer` (shared recording worker and bounded engine).
`InputControllerConnection` owns current-user ACL/kernel peer validation, fresh session binding, bounded
serialized status writes and the negotiated latest-value scalar-level pump. InputControllerClient validates
level capability/peer/session/ready-generation without acknowledging commands or extending deadlines.
The capture backend references Capture externally, source-links pure RunnerOptions
and, for optional pill presentation, the existing PillRunnerBridge and pure pill protocol/model/controller.
VoiceRunner, pill-window and launcher assemblies are not dependencies. CapturePill owns a separately launched
explicit PillHost, validates HWND ownership and queues bounded/flushed status-only writes; host loss is a
content-free optional diagnostic, not capture failure. CaptureControllerServer maps shared recording Ready/
levels/Stopped and post-cleanup terminal outcomes to the bridge. No host is launched without the option and
a usable originating HWND. The VSIX capture frontend/read-aloud stop remain explicitly Debug/Exp gated;
slice C separately gates capture transcript delivery to the external insertion/recovery runtime. It source-links the existing adapter/provider/platform/STA/clipboard-paste files and pure metadata protocols, excludes UiaSmokeRunner, and negotiates HWND metadata even without a pill. The HWND getter explicitly checks its owning dispatcher before native
handle access; the coordinator needs no new affinity pragma. Slice5 is offline-verified; live acceptance
remains separate.

PillHost's optional trailing --capture-lifecycle mode uses PillChatReader geometry only (no draft/text-pattern
reads), PillAnchorMapper/OutsideTextbox containment and a timed, non-inserting TranscriptionComplete notice.
Standalone pill behavior is unchanged; the VSIX does not contain these pill sources. See KEY_FLOWS.md.

### VsCopilotChatVoice.Reader

All reader symbols retain the `ReadAlongTrial` namespace. The document/navigation/preference
symbols now live in `src\Shared\ReaderDocument.cs` and are also compiled into VSIX; the table's
ReaderPrototype locations below apply only to Program/ReaderWindow.

| Symbol | File | Responsibility |
| --- | --- | --- |
| `Program` | `src\VsCopilotChatVoice.Reader\ReaderPrototype.cs` | STA entry point, ordered CLI validation, live owner HWND validation, self-tests. |
| `ReaderWindow` | `src\VsCopilotChatVoice.Reader\ReaderPrototype.cs` | Reader UI, playback lifetime, highlighting, Follow and version switching. |
| `DocumentBuilder` / `ReplyBlock` | `src\Shared\ReaderDocument.cs` | JSON block validation, display/spoken document construction and cross-version section matching; separate literal LoadPlainReply path leaves default paired-reply parsing unchanged. |
| `ReadingNavigation` / `ReadingPosition` | `src\Shared\ReaderDocument.cs` | Sentence/paragraph movement and text-pointer seeking. |
| `Segment` / `WordAnchor` | `src\Shared\ReaderDocument.cs` | Section identity and spoken-offset-to-display mapping. |
| `ReplyVersionPreference` | `src\Shared\ReaderDocument.cs` | Immediate, atomic Concise/Detailed preference persistence. |
| `AtomicFileReplace` | `src\Shared\ReaderDocument.cs` | Shared Replace/Move publisher for preference and scoped settings; only 1175/32/33 retry within remaining budget. Private deterministic retry boundary; legacy preference cleanup retains simultaneous causes as IOException. No storage-path or token changes. |
| `SpeechWorker` | `src\VsCopilotChatVoice.Reader\SpeechWorker.cs` | Headless pipe client (`--speech-worker <pipe> [--silent]`): owns synthesis, real prompt-preserving pause/resume and correlated state acknowledgements; reports progress and ignores superseded prompts. |
| `SpeechCapabilityDiscovery` | `src\VsCopilotChatVoice.Reader\SpeechCapabilityDiscovery.cs` | Reader-only headless `--speech-capabilities` collection/output before window construction; owns/disposes System.Speech, returns actual installed/default metadata, no Speak/selection/preference writes. Not linked into Tests/VSIX. |

### VsCopilotChatVoice.Capture (external-use library; no VSIX wiring)

| Symbol | File | Responsibility |
| --- | --- | --- |
| `CaptureSession` / `CaptureResult` / `CaptureState` / `CaptureStopReason` | `src\VsCopilotChatVoice.Capture\CaptureSession.cs` | Single-use source driver, explicit ready/stop/cancel/failure states, exact sample/byte ceilings, WAV ownership and cleanup evidence. Every event removal/resource retirement is attempted before completion settles; actual NativeCleanupPending and retryable signal cleanup distinguish failed capture from pending native work. |
| `RecordingOperation` / `RecordingProgress` | `src\VsCopilotChatVoice.Capture\RecordingOperation.cs` | Shared VoiceRunner/controller recording lifecycle on one ownership thread: defer early Stop until Ready, retire native capture before releasing ownership/transcribing, delete only an owned WAV; additional Ready-handler removal cannot skip session/file cleanup and its failures aggregate. |
| `RecordingHygiene` | `src\VsCopilotChatVoice.Capture\RecordingHygiene.cs` | Exact private-recording filename/one-hour stale sweep and device-failure classification; optional sweep/reporting failures use content-free stderr/Trace plus atomic failure evidence when sinks themselves fail. Consumed through external Capture, not duplicated source. |
| `IAudioSource` / `WaveInAudioSource` | `src\VsCopilotChatVoice.Capture\AudioSource.cs` | External NAudio default-device adapter; 16 kHz PCM16 mono, source-ready/data/stopped events (Ready = first delivered buffer; Start waits for it within a two-second limit), serialized driver-owned Start/Stop/Dispose. Adapted VoiceType source provenance is in the file. |
| `PcmWaveWriter` | `src\VsCopilotChatVoice.Capture\PcmWaveWriter.cs` | Adapted RIFF/data header writer, PCM sample statistics, aggregate RMS/peak and finalized sizes; stream/file ownership stays with CaptureSession. |
| `EngineConfiguration` / `EngineValidator` / `EngineValidation` | `src\VsCopilotChatVoice.Capture\Transcription\TranscriptionEngine.cs` | Phase 4b: user-provided engine `.exe`/ggml model/language validation (normalized absolute local paths only, ggml magic check, restricted `LeadingArguments`); no search, fallback or download. |
| `TranscriptionRunner` / `TranscriptionResult` / `TranscriptionStatus` | `src\VsCopilotChatVoice.Capture\Transcription\TranscriptionRunner.cs` | Bounded, cancellable external engine run: concurrent bounded stdout/stderr drains, 25 ms timeout/cancel polling, success only on exit 0 with non-empty text, no transcript/stderr in `Detail`. External/test use only. |
| `PillModel` / `PillPlacement` / `PillAppearance` | `src\Shared\PillPresentation.cs` | Phase 4b pure pill logic (no UI, unwired): request-id state machine with 10 s error/clipboard and 3 s cancel notices, hide-when-misplaced placement over the originating chat input (unmeasured draft hides), strict colour/opacity validation with explicit defaults. Linked into the test executable only; `--pill-probe` in `PillRegressionTests.cs` (132). |
| `LevelMeter` | `src\VsCopilotChatVoice.Capture\LevelMeter.cs` | Pure dBFS-mapped RMS level (-60 dB floor) with attack/release smoothing driven by PCM duration; feeds `CaptureSession.Level` (zero unless Recording with data in the last 500 ms). No UI consumer yet. |
| `PillMessages` / `PillWaveform` / `PillContrast` | `src\Shared\PillContent.cs` | Pure pill text table (enumerations only, no transcript/path/exception text), 28-bar waveform history, luminance-based text contrast. |
| `PillLevelPoller` | `src\Shared\PillLevelPoller.cs` | Pure level sampler for the pill host (injected `Func<double>` source, caller-supplied clock, 50 ms cadence, reports sampled vs changed, ends on state change or source fault). Unwired. |
| `PillWindow` / `PillWindowStyles` | `src\VsCopilotChatVoice.Pill\` | External WPF pill adapter (project `VsCopilotChatVoice.Pill`, never in the VSIX): click-through, no-activate tool window drawn at placement bounds or hidden; High Contrast system colours. Unwired; visible behaviour needs the gated probe. |
| `PillHostController` / `IPillSurface` | `src\Shared\PillHostController.cs` | Pure pill host logic: owns `PillModel`, placement and `PillLevelPoller`, renders to an `IPillSurface` once per level sample, hides on fault. `PillWindow` implements the surface. |
| `PillHostProtocol` | `src\Shared\PillHostProtocol.cs` | Strict stdin command parser/dispatcher for the pill host (ASCII, 128 chars max, enum names only, no text payloads). |
| `PillAnchorMapper` / `PillChatMeasurement` | `src\Shared\PillAnchorMapper.cs` | Pure mapping of prompt-textbox bounds, DPI, monitor and owner state to `PillPlacementInput`; null/clipped textbox hides the pill. |
| `Program` (PillHost) | `src\VsCopilotChatVoice.PillHost\Program.cs` | External WinExe (never in the VSIX): STA dispatcher, 50 ms tick, bounded stdin reader, exit codes 0/2/3/4; `--test-anchor` gated by `VSCOPILOTCHATVOICE_PILL_UI=1`; no real textbox measurer yet. |
| `Program` / `PillRunnerBridge` / `RunnerOptions` (VoiceRunner) | `src\VsCopilotChatVoice.VoiceRunner\` | Manual-start external console exe (never in the VSIX; references Capture): starts the PillHost, owns its stdin, validates the user-provided engine/model and runs `TranscriptionRunner` on one file; pure bridge/status mapping and strict options, exit codes 0/1/2/3/5. Gated `--record-seconds 1..30` delegates recording/ownership/hygiene/cleanup to shared Capture RecordingOperation. PillRunnerBridge.Record publishes terminal outcomes only after cleanup; cleanup failure emits WorkerFailure, not an already-ended success/cancel. Existing file-mode behavior, 50 ms level and presentation preserved. Bridge/options remain source-linked into tests; hygiene/core are consumed from Capture (`--voice-runner-probe` 193). |
| `ProcessJob` | `src\VsCopilotChatVoice.Capture\Transcription\ProcessJob.cs` | Kill-on-close Job Object per request (adapted from VoiceType `ChildProcessJob`); contains the engine and its children. |

### VsCopilotChatVoice.Reader.Tests

| Symbol | File | Responsibility |
| --- | --- | --- |
| `ReadAlongNavigationTests` | `tests\VsCopilotChatVoice.Reader.Tests\ReaderRegressionTests.cs` | Executable WPF/navigation/preference/ownership and child-process regression checks; no Test Explorer adapter. |
| `CaptureRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\CaptureRegressionTests.cs` | `--capture-probe`: 250 synthetic assertions (including live level) without microphone access. `--capture-hardware-probe`: explicit environment/user gate, maximum three-second PCM result, only duration/bytes/levels output and temporary WAV deletion. Capture is referenced only by external tests, VoiceRunner and InputController, never VSIX. |
| `InputBackendRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\InputBackendRegressionTests.cs` | `--input-backend-probe <controller exe>`: 426 fake-source/fake-engine checks over shared recording, status-only IPC, failure/cancel/cleanup, capability fencing, delayed transcription, actual synthetic owner exit, bounded PID-marker sharing and recording pill terminal-after-cleanup/failure override. Host/owner fixture routes exist only in this test executable; production has no fake-capture bypass. |
| `InputCaptureWiringRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\InputCaptureWiringRegressionTests.cs` | `--input-capture-wiring-probe <VSIX DLL>`: 219 fake CaptureBackend/actual-DLL/synthetic-chat gate, saved-key/mic, delayed completion, deadline, failure/cancel/retirement and retry assertions. No hardware, real engine/chat or delivery; fake host route is test-only. |
| `InputReadAloudRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\InputReadAloudRegressionTests.cs` | `--input-read-aloud-probe <VSIX DLL>`: 73 fake-reader/actual-DLL owned-exit, native-stop/launch, timeout, late-cancel/dispose, all-reader stop fan-out and late aggregate-diagnostic checks; no synthesis/audio/mic or real chat. Reuses typed fake-reader seam and status-only fake controller. |
| `TranscriptionRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\TranscriptionRegressionTests.cs` | `--transcription-probe`: 96 synthetic assertions using the test exe as a fake engine (`--fake-engine <mode>`); no real engine, model or microphone. |
| `TranscriptionLiveRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\TranscriptionLiveRegressionTests.cs` | `--transcription-live-probe`: opt-in (`VSCOPILOTCHATVOICE_LIVE_ENGINE=1` plus `VSCOPILOTCHATVOICE_ENGINE`/`VSCOPILOTCHATVOICE_MODEL`); real engine on synthesized speech, 9 assertions; no microphone, transcript never printed. |
| `PillRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\PillRegressionTests.cs` | `--pill-probe`: 151 synthetic assertions over the pill state machine, placement and appearance; no UI, settings or microphone. |
| `PillWindowRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\PillWindowRegressionTests.cs` | `--pill-window-probe`: 108 assertions (messages, waveform, contrast, window styles, content on a never-shown window). `--pill-window-visible-probe`: gated by `VSCOPILOTCHATVOICE_PILL_UI=1` and user approval; paints the pill briefly and checks focus is unchanged. |
| `PillHostRegressionTests` / `PillHostProtocolRegressionTests` / `PillAnchorRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\` | `--pill-host-probe` (66), `--pill-host-protocol-probe` (141), `--pill-anchor-probe` (34): fake surface, parser/dispatcher and anchor mapping; no UI, microphone or chat. |
| `InputFoundationRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\InputFoundationRegressionTests.cs` | `--input-foundation-probe`: synthetic Phase5 gesture/gate/lifecycle checks; no microphone, live draft/send or preferences. 203 assertions; the capture adapter and commit policy have their own routes below. |
| `InputTargetMappingRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\InputTargetMappingRegressionTests.cs` | `--input-target-probe`: 55 assertions over synthetic `BridgeTarget` snapshots (fail-closed mapping, ambiguity, policy integration with a mapped fake target); no draft text, clipboard, send or microphone. |
| `InputRecoveryRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\InputRecoveryRegressionTests.cs` | `--input-recovery-probe`: 324 assertions over `ChatCommitSession` with fake target/clipboard (retention, Copy/Dismiss/Cancel, unreachable, replay, shutdown, send outcomes, message coverage, bounded worker threads, exact id cap/recovery at capacity, post-Inspect/copy shutdown, exact newer text and busy/uncertain views surviving re-entrant Copy); no UI, clipboard, send or microphone. |
| `InputCommitRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\InputCommitRegressionTests.cs` | `--input-commit-probe`: 198 assertions with fake target/clipboard adapters (recovery, clipboard fallback, verify-before-send, single send, dedup/cancel/eviction, re-entrancy, privacy, source isolation); no clipboard, input, send or microphone. |
| `InputCaptureRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\InputCaptureRegressionTests.cs` | `--input-capture-probe`: 214 synthetic assertions for the external capture adapter (contention, child-process abandonment, cancellation/loss, faults, ceilings, stuck-stop disposal, VSIX and Reader isolation of Capture/NAudio/driver/commit policy); no microphone. |
| `ToolbarRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ToolbarRegressionTests.cs` | Optional reflection-based checks against the actual VSIX toolbar class using offscreen synthetic WPF chat controls; no speech/preferences. |
| `BridgePocRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\BridgePocRegressionTests.cs` | Optional actual-VSIX checks for gating, metadata, public/interface identity fields, private/content getter exclusion and hidden windows, plus isolated real-listener timeout/recovery/shutdown checks. No VS input/speech/preferences. |
| `SpeechWorkerRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\SpeechWorkerRegressionTests.cs` | `--speech-worker-probe`: 110 protocol/model/fake-peer/real silent-worker assertions, correlated state, explicit natural-completion outcome, raw pause silence/resume, deadlines, cancelled/late startup, queued-start cancellation, legacy timeout compatibility and disposal. Transport and completion-outcome audit closure pass. |
| `GestureRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\GestureRegressionTests.cs` | `--gesture-probe [VSIX-DLL]`: pure/fake lifecycle including suppressed key-down and both release orders, real two-process contention/abandonment and actual-DLL WPF observer; 196 / 209 assertions. Isolated mutex names; no microphone. |
| `ContractRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ContractRegressionTests.cs` | `--contracts-probe [VSIX-DLL]`: schema/framing, lifetime/target/order/replay guards, real peer/process isolation, cancellation/late-provider, ambiguity recovery, capacity and acknowledgement tests plus DLL gates; 131 / 136 assertions. `--metadata-inspect` and exact-target `--metadata-status` are read-only. |
| `ReaderModelRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ReaderModelRegressionTests.cs` | `--reader-model-probe <VSIX-DLL>`: 379 actual shared type ownership/dependency, document parity, step/word/sentence navigation, malformed-variant and isolated interoperable-preference assertions. |
| `ReaderPlaybackRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ReaderPlaybackRegressionTests.cs` | `--reader-playback-probe <VSIX-DLL>`: 220 actual controller/internal typed RealProxy seam and real silent external-worker adapter assertions; suffix/step offsets, variant mapping, completion/state-outcome orders, bounded early events, cancellation/late resources, dispatcher affinity without SynchronizationContext, independent owners and operational-vs-programmer exception boundaries. No Compile-linked controller or VS UI. |
| `NativeReaderRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\NativeReaderRegressionTests.cs` | `--native-reader-probe <VSIX-DLL>`: latest recorded native626 covers synthetic presentation/Name/Follow/lifetime, version-selection/persistence, owned-control Esc, settings/theme integration and Preview with isolated preferences. Earlier 0.4.8 failures are historical; persistence corrections passed independent closure. Full manual native/live-reply acceptance remains separate. |
| `DraftPocRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\DraftPocRegressionTests.cs` | Actual-VSIX mutation-surface removal, capability refusal, validation, cancellation, deduplication/conflicts/capacity and immutable-slot checks; no live VS input. |
| `SettingsRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\SettingsRegressionTests.cs` | `--settings-probe [VSIX-DLL]`: latest combined actual-DLL route460; isolated inheritance/migration/schema/access/atomic-failure/watcher cases, real merged-update/owner-release/crash child processes, five-second lock deadline, failure-notice retention, pending-save/callback retirement and Debug/Exp preview-root isolation. Private child route refuses non-test roots. No production files, VS or audio touched. |
| `SpeechCapabilityRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\SpeechCapabilityRegressionTests.cs` | `--speech-capabilities-probe <VSIX-DLL>`: 152 actual-DLL/schema/availability/process/real external no-speech assertions, isolated child overflow/backpressure/cancellation/timeout/cleanup and pool-starvation/expired-entry negatives. Targeted independent scheduling closure passes. |
| `SpeechOptionsRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\SpeechOptionsRegressionTests.cs` | `--speech-options-probe [VSIX-DLL]`: 422 checks (186linked/187actual-DLL/49shared real-worker/dependency) for profile/framing/configuration/default/lifetime; independent once-baseline review passed. No UI/global-settings/audible acceptance. |
| `ReplyHistoryRegressionTests` | `tests\VsCopilotChatVoice.Reader.Tests\ReplyHistoryRegressionTests.cs` | `--reply-history-probe [VSIX-DLL]`: 651 linked/actual-DLL/legacy checks for immutable data, identity/completion/pairs/dedup/conflicts, exact capacity/atomicity, navigation/flags and lifetime/concurrency. Independent once-baseline/source review passes; no feed/UI/audio acceptance. |

RecoveryFormAccessibilityRegressionTests adds an actual-InputController reflection probe for the
existing private recovery form, without extracting it or adding it to the VSIX/Reader. The form
gets static action metadata, tab order and a Dismiss CancelButton; status retains its displayed
notice as its accessible name. Offline callback checks are not physical Escape/Narrator proof.

NativeReaderPreview also resolves the package's scoped settings store. An explicitly supplied
settings root is honored only by the existing Debug/Exp/native-preview gate, with legacy import
disabled and all global/solution files pinned there. Default storage and migration stay unchanged
outside that opt-in; invalid active roots propagate failure rather than reading shared preferences.

See `docs/KEY_FLOWS.md` for traced end-to-end call flows.

Build/test commands, reply data contract and verified Exp installation steps are in `README.md`.