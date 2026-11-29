# Voice input and reader implementation plan

Draft: 2026-11-20. Records the design discussion after toolbar checkpoint `ee55bb6`.
Updated: 2026-11-21. All three bounded PoCs are accepted with recorded limitations and pushed
through `64451c8`; verified metadata-only Phase 1 is committed/pushed as `9fca48c`.
Production decomposition approved 2026-11-21; Phase 2 preparation has started with the detailed
breakdown below approved. Later phase acceptance gates still apply. Keep implementation changes
reviewable and within approved scope; the current batching policy below supersedes interim testing.
This is a living plan: update it from implementation/testing evidence and user-approved
enhancements as work proceeds. Do not treat every design suggestion as approved scope.

### Current execution policy (user approved,2026-11-25)

Finish remaining implementable work in batches with build/compile checks only. Defer regression,
Exp reinstall/runtime, hardware and manual checks to one consolidated final testing phase; do
not rerun accepted component cases between changes. Added regression code may compile now but
must be labelled unexecuted. Acceptance-only checklist items stay open. Automatic native capture
and guarded Send remain blocked on their missing contracts; the automatic pill watcher remains
user-deferred. This does not authorize unsafe substitutes, main installation, new Send or push.

**2026-11-27 scoped repair:** the user resumed live dictation checks and requested fixes for
Mic focus loss and image-clipboard refusal. Run focused no-deploy regression checks for this
repair; the earlier compile-only policy still defers the broad final acceptance sweep. Obtain
fresh approval before Exp replacement/controller restart, preserve retained recovery until the
user explicitly Copies/Dismisses it, and leave Send/main installation disabled.

**2026-11-27 follow-up:** the user rejected clipboard preparation workarounds and requested
end-to-end insertion repair, approving build/Exp replacement/testing. Explicit recovery Copy
replaces old clipboard formats with Unicode text; it must not require reconstructing the
previous image/rich/private data. Automatic paste and restoring smoke still preserve originals.
Support bounded public rich-text bytes and round-trippable canonical RGB BITFIELDS bitmaps;
keep origin/revision/focus/empty-draft guards and no Send. UI testing must respect the desktop
safety guard and report blockers; source/offline success is not live insertion acceptance.

**2026-11-27 consolidated testing update:** the user requested independent implementation in
parallel and one combined final verification/Exp session rather than repeated serial installations.
Pill completion/compatibility, Mic mode/settings and bounded reliable reply-source investigation
may proceed with disjoint ownership. Coordinate shared files and run builds/tests serially only
after the implementation batch is ready. Intermediate Exp checks are reserved for essential
native-contract blockers, not each source increment. Keep unexecuted tests labelled; do not hide
a missing authoritative reply source behind UIA heuristics. Obtain fresh confirmation before each
listed mutating script, final Exp replacement/restart or other separately gated action. No main
installation, automatic Send, commit or push is authorized by this testing policy.

**Source44 combined batch (supersedes42's independent Ctrl Hold decision):** saved recording mode
defaults to Toggle, with Hold selectable, and applies to both Mic and the Recording key (renamed
from Hold key without changing saved XML). Active operation mode/ownership is fixed through retirement;
settings changes apply to the next operation. TTS icon/visible On-Off/accessibility persistence is
implemented independently of authoritative capture proof.44 no-deploy solution build, ten focused
routes/2,939 assertions and739,186-byte clean-VSIX guard pass.42's private mode UI passed;
intermittent hardware start/stop and insertion delay are deferred. The user approved final44 cleanup,
replacement/restart/UI verification.44 official Exp replacement/configuration and four installed hashes
pass; a clear recheck allowed responsive44 startup with seven package entries/zero errors. Subsequent
input refused on raw Windows QUNS_BUSY2; no actual fullscreen/presentation is verified. Continue the
already-approved private44 control check when input is permitted, without another launch, and record
actual results in README. Later clear checks permitted real mouse/native Toggle plus keyboard Space
TTS persistence (four private saves, final Off/revision4), Recording key label/help/Left Ctrl and solution
Hold/Toggle save-close-reopen. Window Hold override, inherited key/disabled identity, Window-only Reset
and empty-chat recreation pass without XML changes. On/Off pixel counts verify rendered difference and
exact Off restoration; glyph recognition, audible output, Narrator/TextPattern freshness, other DPI/contrast
and deliberate recording-key/Mic acceptance remain manual.55 package entries/zero errors and seven
unchanged hashes pass. Final main-VS foreground/focus restored; pointer left alone after user input.
Reliable automatic capture remains unproved; no UIA transcript polling is authoritative.

**2026-11-28 manual controls follow-up:** Test1 records pending theme-derived button states and
stronger neutral group contrast; face/profile+waves is discussed, not selected. Test2 confirms
keyboard focus/Space but exposes late voice-button tab order. The requested local correction
uses a Local Mic0/TTS1/Settings2 group bound one-way to the adjacent native tab slot, preserving
native indices, group boundaries, disabled skips and all gestures. No-deploy builds and147
actual-WPF toolbar assertions pass; source-only, not installed/live-accepted. The user explicitly
says no new Exp installation yet. Test3 Settings keyboard Enter passes. Test4 Mic Toggle fails:
insertion summary appears without insertion; the user reports background recovery, but read-only
window lookups find no exposed recovery surface. Preserve the runtime; no automatic retry,
Copy/Dismiss or restart. Diagnose guarded insertion/recovery presentation locally, verify, then
obtain fresh approval for one combined deployment and repeat Test4. Non-recording tests may continue;
broad acceptance/reliability gates remain open. No failure cause or successful retention is inferred.

**2026-11-28 Test13 Settings synchronization repair:** user reports toolbar TTS Off leaves the
reopened This-solution checkbox On. The retained pane skips reload on an unchanged solution path;
local source now flushes pending sliders and reloads the selected scope, preserving inheritance and
failed pending edits/error without automatic retry or passive replay/save. Actual-DLL red reproduction
then878 scoped-settings assertions and no-deploy builds pass. Installed44 is unchanged; repeat Test13
only after the separately approved combined Exp repair. Original checkbox restoration is unconfirmed.

**2026-11-28 Reader font gesture proposal (not implemented):** manual Test8 passes Font size
keyboard adjustment/persistence/restoration. User proposes focused native Reader Ctrl+mouse wheel
using that same setting, not a second zoom state. Plan one size step/notch within existing10..28,
immediate reply/corresponding Settings feedback, coalesced Font-size-only scoped saving and explicit
failure/rollback handling. Preserve ordinary wheel scroll, playback/position/Follow, paused versions,
pending edits and external speech/capture. Focus Reader before Ctrl to avoid the chat recording key.
Add a short Font size shortcut hint only after the gesture is implemented. Isolated regression and
later approved Exp acceptance remain required; this proposal does not authorize deployment.

**2026-11-28 optional output-gain proposal (future scope, not implemented):** Test11 passes Volume
reduction/original restoration. User asks for boost beyond100%. Existing worker/capability Volume
is System.Speech0..100; keep it unchanged. Separate external gain/limiting would require output-path
design preserving word timing, pause/resume/Stop, audio policy and cleanup, with boost Off by default,
clipping protection and explicit unsupported/failure handling. Review scope/range and validate safely
before implementation; no DSP dependency, production code, system audio or deployment change yet.

**Candidate41 clipboard proof:** native publication must settle Windows CloseClipboard format
synthesis before acknowledging its sequence; retain the owner on the UIA worker through restore,
then dispose it before worker teardown. Real transient write/restore and restoring recovery smoke
pass after this repair. Real composer smoke and synthetic actual-host Prepare/Complete now pass,
including exact marker cleanup and clipboard restoration; generated bitmap/PNG/RTF/Xaml preservation
also passes. Microphone/transcription and live edit/switch/cancel remain separate and unproved.
Four capture requests were cancelled during synthetic-test windows; native Ctrl chords can reach
the enabled Hold-key observer, so no-microphone activity cannot be inferred from a synthetic transcript.
Require disabled capture/hotkey handling for synthetic insertion probes. Two connection errors were
followed by explicit reconnect and later acknowledged cancellation/Idle; normal user-initiated Mic
acceptance remains the next check, not an already verified outcome.

### Approved delivery bridge (2026-11-25)

After the bounded public active-session diagnostic returned null, the user approved an explicit
copy-finished-reply -> Read copied reply -> native Reader/external-speech preview instead of
blocking delivery on further automatic-source research. Candidate0.5.30 implements this behind
the existing Debug/Exp gate; focused offline checks pass. The user accepted actual copied speech,
closing while speaking and silent reopening with the retained highlight in installed Exp30.
The command intentionally reads clipboard text once, labels source/completion as
unverified, retains only an in-memory literal Detailed reply and preserves saved version choices
and stopped reopening. No native identity is fabricated, no automatic capture is claimed and no
UIA transcript polling becomes authoritative. Automatic reply-source and later acceptance gates
below remain open; this bridge does not replace them or enable main-instance installation.

## 1. Architecture and distribution

- Keep the approved `Mic | Speaker | Settings | Customize AI` chat-toolbar layout and sizing.
- Host the production reader presentation in a native VS Tool Window: floating on first use,
  then dockable, tabbed, pinnable and auto-hideable. VS owns layout/position/size persistence.
  Do not force floating on later openings or implement competing geometry persistence.
- Keep speech synthesis outside `devenv.exe`, reusing the existing net48 Reader executable
  as the speech-worker starting point. Preserve the standalone prototype CLI and regression
  behavior while extracting the production UI/playback boundary. oever instantiate its
  current speech-owning ReaderWindow inside VS.
- Add an external Windows .oET voice host for selected VoiceType capture/transcription code
  and pill presentation. Validate source provenance, notices, dependencies and deployment
  runtime before copying. The existing VoiceType source targets .NET 8; choose a supported,
  available deployment runtime rather than assuming that source target is the final package.
- Bundle our hosts/UI with the VSIX. Do not copy VoiceType's tray, personal configuration,
  history, global input injection or unrelated features.
- Keep Whisper executable/DLLs and models outside the VSIX, conventionally under
  `%USERPROFILE%\.copilot\toolkits\VsCopilotChatVoice\whisper\<version>` and `models`.
  Browse supports existing installations elsewhere. Neither extension nor skill downloads
  models; there is no Download button. Initially document manual engine provisioning too.
- Keep personal settings in app-owned LocalAppData storage, not tracked solution/repo files.
  Do not migrate unrelated VoiceType settings or change Windows-wide speech settings.
- The extension does not require the companion skill for Mic or Settings. The skill alone
  creates no buttons and cannot record. Automatic speech requires a verified reply-delivery
  source; skill installation is not an implicit Copilot event hook.

## 2. Microphone behavior

### Mouse and keyboard gestures

- Default mode: **Hold to talk**. Mouse down records; release over Mic finalizes, inserts
  and sends when auto-send is enabled. Release outside Mic finalizes and inserts only.
  Capture the mouse so release is observed; evaluate the actual release location.
- **Click to toggle**: first click records and leaves Mic depressed; second click finalizes.
  Auto-send follows the setting. Do not leave a depressed button after failure/cancellation.
- **Esc**, while the owning VS instance has focus, cancels recording or transcription.
  A subsequent release and any late worker results do nothing. Never insert/send cancelled text.
- Optional Chat-only keyboard gesture: Right Ctrl alone by default; configurable Left Ctrl.
  Request capture on key-down with no artificial 300 ms delay. Capture can briefly occur
  during Ctrl combinations; explain this when enabling the shortcut. No continuous idle audio.
- Hold mode ends on Ctrl release; toggle mode confirms a solitary Ctrl tap on key-up.
  Other keys/buttons invalidate the tentative gesture without swallowing normal shortcuts.
  Ctrl+C while an established toggle recording is running must not stop/cancel that recording.
  Ignore key auto-repeat and handle modifiers already held; never activate outside Chat.
- Keyboard recording uses the same mode/auto-send setting. There is no keyboard equivalent
  of release-outside; use auto-send Off to review. Focus loss never sends.

### State, targeting and feedback

- Explicit states: idle, starting, listening, transcribing, committing, cancelled/error.
  Serialize transitions and identify every recording/request; disable overlapping operations.
- Only one recording owner across this user's VS instances. Acquire ownership atomically;
  reject a competing start with a pill message without depressing its button. No takeover.
  Release after capture stops; serialize that instance's finalization separately. Crashes must
  not leave stale ownership. Never use a persisted PID/handle as authoritative ownership.
- Disable Mic when its chat is already responding. Validate backend/model/device before capture.
  Block recording until our active read-aloud is stopped; do not automatically resume it later.
- Use actual audio amplitude for smooth inner Mic fill with a fixed outline and a separate
  recording-state highlight. Feed Mic and VoiceType-style wave pill from the same capture.
- Keep the pill compact, non-focus-stealing and positioned over the originating chat textbox,
  preferably lower-center above its controls, without obscuring existing draft text. Verify
  anchoring across scrolling, DPI, moving/resizing, minimizing and multiple monitors. Hide a
  misplaced pill rather than drawing over another window; the toolbar remains informative.
- Show Starting mic until capture is actually ready, then Listening, Transcribing and useful
  gesture/cancellation hints. Do not promise zero microphone initialization latency.
- Insert only a completed, successful transcript into the verified originating conversation.
  Snapshot the target and draft revision; never overwrite a draft or use arbitrary foreground
  paste. An existing unchanged draft gets appended text, but the combined draft is never auto-sent.
- If the draft changes or Copilot starts responding during finalization, do not auto-send or
  overwrite the draft. Keep completed text for explicit recovery and explain through the pill.
- If the originating chat is unreachable, copy only the completed, uncancelled transcript to
  the clipboard and show confirmation. On clipboard failure retain it for recovery and report
  the failure. Do not claim success or automatically redirect insertion to another chat.
- Recovery must be reachable through the originating instance's UI (for example a Copy action
  in its status/details surface); do not rely on making a click-through pill interactive.
- Verify insertion before Send. If send acceptance is uncertain, report it and never retry
  automatically. Deduplicate commands/results to prevent duplicate insertion/submission.
- Never put partial transcripts, diagnostic output or error/status messages into the draft.
- Error and clipboard-fallback pills last at least **10 seconds**; cancellation acknowledgements
  **3 seconds**. Active status persists until completion/cancellation. Persistent setup failures
  retain an accessible warning badge on the affected toolbar button, within its existing bounds.
- Distinguish silence, audio with no recognized text, timeout, invalid/missing model, device
  loss and worker failure. Badges/tooltips explain the problem and lead to relevant settings.
- Engine/model selection, Refresh and Browse are supported. Validate compatibility, remember
  the chosen model, and report a deleted/unloadable selection; never silently change models.

## 3. Speaker, reader and reply history

- Speaker remembers automatic-read preference; Off stops playback, clears pending speech,
  hides the reader and retains captured replies/preferences. On restores the reader and permits
  subsequent automatic playback. Actual playback controls stay local to the originating instance.
- Keep each completed assistant reply as a distinct history item, with ordered blocks/sections,
  a stable conversation/reply identity, and supplied Concise/Detailed variants. Reject malformed
  pairs and deduplicate deliveries. Never fabricate a Concise version or speak partial streams.
- Maintain history for captured replies in that conversation during the session; do not imply
  access to uncaptured old messages or add persistent reply-text history in this implementation.
- New-reply policy setting: finish current then latest; switch immediately to latest; or read
  every reply in order. Never append arriving text to a prompt already being spoken. Bound any
  queue/history resource usage explicitly and report capacity limits; never silently drop items
  in read-every-reply mode. Speaker Off and cancellation invalidate pending callbacks.
- Add labelled Previous reply / Next reply, a `Reply N of M` picker with previews, and Latest.
  These are distinct from current within-reply arrows. Switching replies stops playback; Play
  reads the selected item. Manual older-reply browsing suspends automatic jumps/interruptions;
  arrivals show an indicator. Latest returns to live mode under the chosen queue policy.
- Preserve sentence/paragraph navigation, word seeking/highlighting, Follow and section-aware
  Concise/Detailed switching. A version switch stays paused until Play, preserving prior behavior.
- Reader keyboard scope is its focused tool window only: arrows match existing navigation,
  Space plays/pauses, Alt+Left/Right selects replies, Home/End seeks current-reply bounds,
  Tab navigates controls. Esc hides/stops. Respect dropdown/edit-control key handling and avoid
  double invocation. Showing a reader for a new reply must not steal typing focus.
- Tool-window X hides/stops rather than destroys reply history or changes Speaker preference;
  later automatic delivery may reopen it while Speaker is On. Auto-hide/docking itself must
  not be interpreted as a Speaker preference change. VS/host shutdown releases resources.

## 4. Settings, appearance and scope

- One Settings UI with **Apply changes to**: global defaults, this solution, this VS window
  (temporary). Precedence: window > solution > global; indicate inherited values and offer
  Use inherited value. Same solution path shares overrides across instances; window overrides
  distinguish simultaneous agents in the same solution and disappear when that instance exits.
- User-wide engine discovery/paths are resources rather than per-window installations. Voice,
  rate/volume, appearance, reading policy, mic mode/auto-send and selected model may be scoped.
- Store durable settings locally with schema/version validation, serialized atomic scoped
  updates and cross-instance notifications; preserve other windows' changes. Surface invalid
  data/access/save failures. Do not silently reset corrupted preferences or overwrite scopes.
- Migrate the existing remembered Concise/Detailed choice without changing it unexpectedly.
  VS persists tool-window layout separately; do not promise window-layout isolation by voice scope.
- Offer actually available speech voices with language, speed, volume, Preview/Stop and Reset.
  Pitch is conditional on verified engine/voice support; a decorative ineffective slider is not
  acceptable. Do not claim every Windows Settings voice is accessible to System.Speech.
- Theme defaults to the owning VS instance, updates live, and permits Light/Dark choices plus
  user font/font-size, text-color (including yellow), background and highlight overrides.
  Add A-/A+ to the reader. Include readable contrast/focus/disabled/error states and live preview.
- High Contrast takes precedence with system colors and opaque content. Native floating VS
  chrome stays native: opacity customization is limited to supported content/background rendering,
  not a promise of the old transparent standalone window. Large text wraps/scrolls without clipping.
- Apply settings safely: volume promptly, voice/rate at a suitable playback boundary; record
  with a settings snapshot, applying model/mode changes to the next session. Updating defaults
  must not start another window's recording/speech or change its active Speaker control state.

## 5. Working defaults and explicitly experimental scope

The following fill previously unanswered choices for this draft; they are not shipped behavior:

- Auto-send **On** initially; all review, existing-draft, target and race-condition guards win.
- At **five minutes**, stop recording, finalize and insert for review without auto-send. Tell
  the user why capture stopped. This safety threshold is subject to hands-on testing.
- Speaker On reads the latest completed captured reply when available, then follows new replies.
- New-reply default: **finish current, then read latest**. Preserve skipped items in history.
- Experimental chat-scroll synchronization is Off by default. Try mapping conversation, reply
  and block identity to exact chat elements; explicit reader navigation may scroll without
  stealing focus. Automatic speech advance does not scroll Chat. Virtualized/repeated/collapsed
  content must not cause approximate matches. Drop this feature if reliable targeting fails;
  it is not a dependency for history, playback or release.
- No extra sentence/paragraph pause controls, named agent presets, global hotkeys, team-shared
  settings, model downloader or unrelated VoiceType features in this plan.

## 6. Implementation phases and acceptance gates

### Bounded proofs of concept before the full migration

Run these as Phase 1 work, starting with the chat bridge. Use disposable test content and
existing provisioned resources; no model downloads or normal-instance installation. Keep code
reusable where sound, but do not migrate the whole reader/VoiceType app just to prove a hook.

1. **Exact chat bridge and reply identity.** In Exp, target one known conversation for guarded
   insertion/send and receive a completed reply through a verified delivery mechanism. Exercise
   two chats/instances, changed drafts, busy state, chat recreation and duplicate delivery.
   A prepared explicit bridge message proves transport, not automatic Copilot capture; record
   the distinction. Pass only with correct-origin behavior and safe refusal on ambiguity.
   Native scroll anchors are optional and must not hold up the required bridge decision.
2. **Native tool window with external speech.** Use one prepared reply to prove floating-first,
   docking/pinning/layout restoration, user-activated keyboard focus without activation stealing,
   theme updates and external speech progress/cancellation with in-process word highlighting.
   Pass only if the IDE does not own speech synthesis and late worker events cannot revive it.
3. **Ctrl-only gesture and capture lifecycle.** In the actual Chat textbox/panel, prove solitary
   Right Ctrl down/up, normal Ctrl shortcuts, repeat suppression, startup/release races, Esc
   during capture/transcription, focus loss and competing starts from two instances. Use an
	 existing engine/model for one end-to-end recording when available. For the currently authorized
   bounded PoC 3, use fake capture only: no recording, microphone, model download or source copying.
   Observe actual startup
   behavior rather than claiming immediate readiness. Do not use global hooks as a shortcut.
   If Ctrl cannot coexist safely, defer this optional gesture and retain mouse-mode delivery.

For each PoC record tested behavior, unsupported cases and a proceed/adapt/drop decision in
this plan or existing project-state docs. Required bridge/window failures require a reported
architecture decision before migration; optional Ctrl/scroll failures do not block mouse input
or reader playback. No independent new markdown tracking files are needed.

The following PoC 1 native-probe increments are historical. The accepted bounded fallback is
the external guarded UIA insertion/read-back and completed-reply observer described in README;
native atomic editing and production automatic delivery remain unsupported. Later "stop" notes
apply to their historical increments, not the currently authorized fake-capture PoC 3.

PoC 1 progress: the current UIA surface exposes input/messages but no verified stable
conversation ID. A Debug/Exp/environment-gated, current-user-only read-only diagnostic pipe
has been added to inspect real binding metadata before enabling any mutation. Build, 56
probe/IPC assertions and the existing 62 toolbar assertions pass. Live binding identity,
guarded insertion/send and completed-reply delivery are not yet proved.
The corrected 0.2.5 Exp installer and configuration refresh both exited 0; installed version
and audited DLL hash are verified. Foreground access recovered after the desktop obstruction
was removed. A disposable chat was created, preserving existing conversations.
Do not interpret these results as completed PoC 1 or authorize other phases automatically.
Independent review identified two verified medium-severity IPC findings. The user approved
both: reject malformed/disconnected requests locally, and explicitly dispose timed-out pipe
operations. The actual-listener tests now pass 56 assertions, including recovery after idle,
partial, malformed and oversized exchanges and clean shutdown. A captured timeout/EOF race
is corrected by checking cancellation after read/capture. Independent re-review confirms both
resolved with no new high-confidence findings. Both fixes also passed in live Exp: a rejected
request left the listener available; an idle client was terminated after 15,006 ms, and the
next inspection succeeded while the stalled client remained open.
An explicit no-deploy Rebuild corrected a stale packaged version; actual ZIP version and DLL
hash are verified. There is no approval to advance to other PoCs/phases yet.
The disposable chat's binding is `HarnessSessionViewModel`; observed public metadata includes
`Session: IBackendSession`, `Composer: PromptComposerViewModel`, `ChatLog: ChatLogViewModel`
and `IsResponding: Boolean`. The shallow identity whitelist returns no IDs; inspect these
specific binding paths before proposing guarded mutation, rather than guessing a target ID.
A rendered workspace-trust warning initially blocked input/send testing. The user explicitly
approved trust; native Trust once removed the warning. No permanent trust option was selected,
and no prompt entry, submission or reply capture occurred.
The 0.2.6 diagnostic adds one-level metadata inspection only for Session, Composer and ChatLog,
including public inherited-interface identities, with no private/content getter reads or deeper
recursion. Expanded 64 probe/IPC and unchanged 62 toolbar assertions pass; actual package version
and DLL hash are verified. Exp-only 0.2.6 installation/refresh exited 0, with matching installed
hash and a working initial probe on the Sessions list. Independent review found an inherited
binding-property collision: name-only GetProperty can throw AmbiguousMatchException, which
escapes current handlers and faults the listener. Reproduced against the current DLL; live
occurrence has not been established. The user approved appropriate fixes autonomously. An added
regression reproduced the fault against 0.2.6. The 0.2.7 fix resolves nearest declared public
properties, preserves private-getter refusal and contains ambiguity per connection. Expanded
78 probe/IPC + 62 toolbar assertions pass; independent re-review confirms the collision resolved
without new in-scope findings. Exp-only installation/refresh exited 0 and installed hash matches.
Live bindings reveal typed CopilotSessionId (public Guid and ClientId.Id), Composer.PromptInput,
Session.ChatEvents and SessionCommands. These observed contracts are the next bounded inspection
targets, not verified production APIs. Stable identity and guarded input/send/delivery still
require actual evidence. The user also permits copying required VoiceType source when the
microphone phase is reached; no source/models have been copied and no later phase was started.
Reviewed 0.2.7 work is saved in local checkpoint `50938af` with user approval; no push.
The 0.2.8 read-only increment extracts only inspected Guid/client-ID fields and inventories
the two observed composer paths; 84 probe/IPC + 62 toolbar checks pass and independent review
reports no high-confidence findings. Exp installation/refresh exited 0. Live extraction proves
Guid/client identity remains stable through trust, renamed title, submission, switch and reopen;
another conversation has a different Guid. A uniquely targeted, generated UIA prompt was read
back exactly, sent once and answered exactly POC_BRIDGE_OK; cleared draft confirms acceptance.
No existing chats were used, no repository code was submitted, and no voice/pipe mutation API
was enabled. Prompt has a public setter and INotifyPropertyChanged in inspected SDK metadata.
Proceed/adapt: use native UI-thread target/draft-revision/state guards rather than foreground
paste for production. Next PoC work is the guarded command prototype and completed-reply
delivery/lifetime matrix. UIA smoke success does not prove those contracts or complete PoC 1.

The 0.2.8 typed-identity increment is saved as local checkpoint `1755792`; no push.
The next independently reviewable slice is passive target/state observation before mutation.
Version 0.2.9 observes one exact native root, Prompt notifications without content reads,
trust/responding streams and read-only/transcript flags. Observation epochs are invalidated
by binding replacement, hiding/unloading and terminal feeds; unknown values remain unavailable.
Build and 138 bridge probe/IPC + 62 toolbar assertions pass, including ABA changes and late
callbacks. Independent 0.2.10 re-review and live SDK state validation pass. This does not yet prove
atomic guarded insert/send, complete draft-change coverage in native VS or completed-reply delivery.
Installed SDK metadata confirms the composer lacks PropertyChanged. Report this capability
gap explicitly rather than assume input-replacement notifications; evaluate exact input lifetime
and per-command reference validation before enabling mutation. The root and prompt do notify.
Review reproduced closed-target subscription retention in 0.2.9. The approved autonomous
0.2.10 fix queues teardown on terminal invalidation, handles constructor callbacks, releases
native/model references and preserves primitive terminal diagnostics. The close-without-another-
inspection regression failed before the fix and passes afterward. Independent re-review found
no new in-scope findings and verified actual background bridge disposal. Exp installation/refresh
exited 0 with matching 0.2.10 manifest/DLL. Native trust transitions, A-B-A draft revisions,
busy-to-idle after one exact generated prompt/reply, cleared draft and unchanged chat identity
passed. Leaving history invalidated the target; reopening preserved chat/reply identity with a
fresh observation epoch. No Send retry occurred. Proceed with bounded native command/reply
contract discovery; do not waive the input-replacement gap or infer native command acceptance
from UIA smoke. PoC 1 is incomplete; the pipe remains inspect-only and other phases are not started.

Further read-only contract research resolves the earlier blank property-type lookup: public
metadata requires the installed Copilot contracts plus PublicAssemblies/PrivateAssemblies
dependency folders. In SDK 18.13.0.0, the nonvirtual public PromptInput getter has no setter,
and its direct field-read body references a constructor-only instance field of the same type.
This can inform a fail-closed, per-loaded-SDK stable-input capability check; it is not currently
implemented in the bridge and does not waive root/composer reference or draft-revision checks.
The backend exposes SendAsync(ChatSendRequest, CancellationToken) returning
Task<CopilotMessageResponse>; response Content/Status/Error alone do not establish interaction
identity or acceptance semantics. Native ChatLog.Entries contains ChatContentPartViewModel
with typed InteractionId, IsComplete, IsFromUser and content-part Id. These are metadata only:
no live content getter/feed or backend send was used. Verify the native composer-command path,
acceptance, completed-entry correlation and content behavior before enabling the guarded protocol.
Avoid whole-assembly inventory: unrelated .NET 10 exports require different dependencies;
the reusable helper intentionally reads exact requested types and reports failures explicitly.

PoC 2 result (2026-11-21, 0.3.0, Exp only; the user authorized the next scope): **proceed with caveats.**
Built: a native floating tool window (View > Other Windows > Copilot Voice Reader (Preview)) with Speak/Cancel,
a status line and a sample reply in a themed `FlowDocumentScrollViewer`, driven by an external headless
speech worker (`VsCopilotChatVoice.Reader.exe --speech-worker <pipe>`) over a current-user-only named pipe
(JSON lines; `speak`/`cancel`/`shutdown` out, `progress`/`completed`/`cancelled`/`error` back). devenv hosts
presentation only; synthesis stays in the worker. The host keeps one active generation and drops everything
else, so a late `progress`/`completed` cannot revive cancelled speech; the control re-checks its own generation
on the UI thread. Unrequested `cancelled`, wrong-direction messages, EOF, bad or oversize lines and a worker PID
that is not the pipe client fault the host and tear it down; teardown runs off the UI thread.
Tested: 51 `--speech-worker-probe` assertions (protocol, word model, fake worker, malformed/oversize lines, PID
mismatch, a real silent worker with progress/cancel/replace, kill-worker fault, dispose kills worker). Live in Exp:
the menu command is registered and opens the window floating; the status showed Speaking, "Speaking: word N of
56" and Finished; Cancel gave Cancelled and stayed Cancelled for 4 s while the worker went on; a second Speak
after Cancel ran to word 56 of 56; the user heard the speech and saw the highlight follow it; the Exp activity
log shows the package and window loading with no error from this package; the worker process is gone after
the Exp IDE closes (checked twice); the floating window came back on the next launch (layout restoration for
the floating case).
Not yet tested: docking and pinning by the user, user-activated keyboard focus and absence of activation
stealing, live theme switching (brushes are `EnvironmentColors` resource references, not observed changing),
two IDE instances at once, high DPI, and worker crash recovery in the live window (probed only). Unsupported
or not attempted: speech from a worker the package did not start, and an automatic reply feed (PoC 1 supplies
the identity side). Decision: proceed to the production reader phase on this design; adapt by adding the
docking/focus/theme checks to that phase's acceptance gates. Does not start PoC 3 or any later phase.

PoC 3 result (2026-11-21, 0.3.2, Exp only): **adapt / proceed with the bounded design, keeping optional Ctrl gated.**

- Implemented: pure serialized `CtrlGestureDetector`, Right Ctrl/Hold defaults and configurable Left
  Ctrl/Toggle; immediate capture request on down, repeat/held-input suppression, tentative key/mouse
  cancellation, solitary-up toggle confirmation/stop, release-before-ready deferral and generation-fenced
  ready/stop/result. Esc/focus cancellation prevents later release/results from finalizing or sending.
- Implemented: ACL-restricted current-user `Local\` recording mutex, zero-wait acquire, explicit Busy
  and AcquiredAfterAbandonment, no persisted PID/live-owner takeover, same-thread lifetime and recursive
  local-acquire suppression. Release follows capture-stop acknowledgement; finalization stays serialized.
- Implemented: Debug + exact Exp suffix + `VSCOPILOTCHATVOICE_GESTURE_POC=1` log-only observer on the
  nearest supported chat panel via the toolbar's verified picker. Preview down/up use handledEventsToo;
  no handler changes Handled. Only active-window/inside-chat keyboard focus is accepted. Mouse, focus,
  visibility, unload, binding replacement and deactivation invalidate tentative/active work as appropriate.
  Counters/decisions/state/generation only are logged; no individual keys, chat contents or audio.
- Native adaptation: Chat sometimes suppresses ordinary shortcut/Esc key-down while delivering key-up.
  The 0.3.1 Toggle proof exposed a stop-tap guard gap. 0.3.2 invalidates tentative gestures on other key
  releases, samples still-held inputs at Ctrl release for the opposite release ordering, and cancels on
  Escape release. Actual old/new DLL reproduction changed Stopping/FinalizeCapture to Listening/None.
  No global hook, Handled change, activation delay or promise of early native down cancellation was added.
- Automated: 196 pure/fake/real-process assertions; 209 including actual-DLL WPF observer fixtures.
  Both shortcut release orders, startup races, Esc release at all stages, focus/late callbacks and
  unchanged Handled/focused-scope/teardown are covered. Two real child processes racing elect exactly
  one owner, refuse a live owner without waiting, acquire after release and report a crashed owner as
  abandonment. Prior suites pass: speech51, toolbar62, bridge209, self1,868, integration292/seven mappings.
  An earlier unchanged integration layout-sensitive failure passed reruns; the known preference-save
  flake remains unresolved. Neither is claimed fixed.
- Deployment: official Exp-only 0.3.1 and 0.3.2 installer/configuration routes exited0. Current packaged,
  built and installed 0.3.2 DLL match SHA256 8CE4EB2C72E7F487851C3C00A555E457369EB7CD8BC56F89CB362C6D38594E83.
  Both live task Exp observers attached with zero package errors. No main-instance install/deployment.
- Live Hold (0.3.1, unchanged hold/repeat logic): configurable Left Ctrl because the keyboard has no
  Right Ctrl. 2.67-second/68-repeat and 6.07-second/173-repeat holds each requested once and finalized
  once on release; 241 repeat-ignore decisions across runs. Active focus loss and mouse cancellation
  produced no finalization/result, and a later release was ignored. User confirmed Ctrl+A/C/V work;
  independent toolkit Ctrl+V/A/C scratch tests read back exactly, restored clipboard and sent nothing.
- Live Toggle (patched0.3.2): first tap confirmed Listening; Ctrl+A/C each StopTapInvalidated and retained
  Listening; next solitary tap finalized once. A fresh toggle cancelled on EscapeRelease without
  finalization/result; ordinary mouse and reader Speak/Cancel remained available.
- Live two instances (same solution, patched0.3.2): first owner cancelled on focus loss at09:09:04.346UTC
  before second acquired at09:09:04.988; second cancelled at09:09:06.518 before first reacquired at
  09:09:07.116. Final focus loss cancelled that owner. No overlapping active owners, no late result or
  finalization on focus loss and zero package errors. This proves focus-cancelled ownership handoff,
  not simultaneous live-VS Busy/abandonment; those cases are independently real-process-tested above.
- Unsupported/unmeasured: physical Right Ctrl, early native shortcut/Esc down delivery, actual microphone
  startup latency, capture/transcription/hardware/model failures, cross-logon-session arbitration, live-VS
  crash recovery, missing native key-up, lock/sleep and the broader input/layout/SDK matrix. Fake readiness
  is not microphone latency. No recording, model/download, VoiceType copying, settings UI or insert/send.
- Decision: accept the bounded PoC with the release-side adaptation; keep the optional gesture gated until
  production capture integration and wider native checks establish safe behavior. If a future Chat surface
  suppresses both decisive edges, defer/drop Ctrl and retain mouse delivery/reader playback. This completes
  the authorized fake-capture proof, not production phases or a promise of immediate chord cancellation.

### Production phases

Historical native-probe gate: 0.2.12 withdrew 0.2.11's unfenced native insertion after
independent review reproduced edits and trust/busy changes after final snapshot capture.
The additional Debug/Exp gate accepts only explicit unsupported-atomic-edit refusals; no native
draft getter/setter transaction remains. Client writes/reads share an actual disposal deadline.
Build, 209 bridge/IPC and 62 toolbar assertions plus real client backpressure/output-shape tests
pass. Independent re-review closed both findings and the live task-result leak. Safe Exp tests
verified default refusal/recovery and optional refusal/reconciliation/conflicts without mutation.
No native target was present, so no positive insertion proof is claimed. Native insertion requires
an authoritative atomic API, not copied snapshots or observer locks. Native insertion remains unsupported;
the later accepted PoC 1 proof uses the separately documented guarded external fallback. This historical
gate is not authorization to implement production send, reply feed, microphone or another phase.

1. **Contracts, lifetime and capability probes.** Establish live VS/conversation identity,
   request generations and a current-user-only local bridge with validated messages, correlated
   acknowledgements, process ownership and bounded payloads. Validate native floating tool-window
   creation/no-focus-steal, exact chat input/send targeting and Ctrl key-down/up feasibility in
   Exp before committing to unsupported hooks. Probe completed-reply delivery separately; no
   assumed public Copilot subscription. Stop and report a blocked required capability.
2. **Native reader plus external speech.** Separate the current speech-owning reader UI,
   preserve reusable document/navigation behavior and prototype regression routes, and connect
   a native tool window to the external speech worker. Verify progress/highlighting, seek,
   pause/cancel and stale-event rejection. Verify floating-first and VS layout restoration.
3. **Scoped settings and reader appearance.** Implement scope resolution, storage/migration,
   cross-instance changes, speech controls and themed accessible reader content. Make Settings
   functional independently of Mic/model/skill availability; test two instances of one solution
   with different temporary voices and concurrent preference writes.
4. **External microphone, pill and model discovery.** Selectively reuse VoiceType capture,
   waveform, WAV/transcriber/process lifecycle; add amplitude feedback, engine/model validation,
   notification durations and atomic recording ownership. Verify on real hardware with a
   manually provisioned engine/model. Wire cancellation into owned backend work, not just UI.
5. **Mic gestures and guarded commit.** Connect mouse modes, optional Ctrl-only gesture,
   Esc, audio stop/read-aloud interaction and exact-origin insert/send. Test release-outside,
   startup/release races, draft/busy/focus changes, clipboard recovery and competing instances.
   Never terminate another instance's shared engine to cancel one request.
6. **Production reply delivery, Speaker and history.** Wire the verified explicit bridge/feed,
   stable identities, automatic toggle behavior, three queue policies, history and reply picker.
   A skill-driven explicit delivery path is not a universal automatic capture guarantee. Any
   companion-skill source/installation update is coordinated separately after the real protocol
   exists; do not silently edit the other repository or installed skills. Show honest capability
   status when no reply source is connected, and test missing skill/VSIX/worker independently.
7. **Optional chat-scroll experiment and release hardening.** Attempt precise reply/block
   scrolling; remove/defer it if unreliable. Complete multi-instance, hardware, lifecycle,
   keyboard/accessibility, theme/high-contrast/DPI, deployment and failure-matrix checks.

### Phase 1 implementation decomposition (approved 2026-11-21)

Purpose: turn the reusable proof boundaries into instance/conversation contracts and lifetime
management before migrating reader features. Approval covers starting Phase 1, not automatic
deployment, commits/pushes or skipping later acceptance gates. Retain the existing preview gates.

1. **Typed identities and metadata contracts.** Define a versioned envelope with a fresh
   VS-instance lifetime ID, request correlation ID, native conversation identity and target epoch.
   The existing probe reads `CopilotSessionId.Guid` and `CopilotClientId.Id`; carry both, rather
   than substituting chat titles, solution paths, HWNDs, PIDs or UIA runtime IDs. Keep observation,
   speech and capture generations distinct. Validate required fields, bounds and supported versions;
   reject unknown/invalid identities explicitly. No draft/reply text in this increment.
2. **Originating-target lifetime.** Adapt the conservative discovery and passive observation
   boundaries rather than reimplementing their reflection/notification rules. Register each supported
   chat binding under its verified identity and epoch; refuse ambiguity and stale epochs. Preserve
   unknown trust/responding state rather than assuming ready. Chat/context/input replacement,
   hide/unload, ended notifications and package shutdown invalidate the binding and pending work.
   Marshal WPF operations/cleanup through the existing UI-thread scheduling pattern. A notification
   counter remains advisory metadata, not an authoritative atomic-edit permission.
3. **Bounded, metadata-only IPC.** Add per-instance discovery, handshake and capability/status
   requests with correlated acknowledgements. Reuse proven current-user ACL, bounded framing,
   real read/write deadline and lifetime-disposal patterns. Verify live peer identity for the selected
   endpoint; a PID alone is not a lifetime identity. Malformed/version-mismatched, cancelled,
   disconnected, duplicate and out-of-order requests must not affect another instance or survive
   target/instance disposal. Advertise only actual capabilities: native atomic editing and a production
   reply feed remain unsupported. Do not add insertion, Send, reply capture or speech commands here.
4. **Regression and native acceptance.** Extend the existing executable harness with an isolated
   contract/lifetime route; retain all six documented baseline suites. Test identical solution paths
   in different instance lifetimes, multiple conversation bindings, changed/reused identities, unknown
   state, malformed/oversize messages, timeout/recovery, cancellation and late callbacks. Exercise real
   two-process endpoint isolation. Build with VS MSBuild, bump the manifest for runtime changes and
   validate only in Exp: two chats, two instances, recreation, correct-origin metadata, no focus steal
   and no draft/reply content in logs. Obtain the independent phase regression audit and resolve its
   findings under the approval gate; no main-instance installation, automatic commit or push.

Reuse boundaries confirmed from current source: `ChatBridgePoc.CaptureOnUiThread` reads the
native composite identity and calls `ChatTargetObservation.Snapshot`; the observation manages
binding generations, draft notifications and lifetime cleanup. Shared speech framing already
exists, but its speech-command envelope is not the production chat contract. Extract only a genuinely
shared mechanism when implementation needs it; preserve the existing proof routes and speech behavior.

**Exit gate:** origin/lifetime and metadata IPC pass their regression/native checks without enabling
Mic, changing reader behavior or claiming an insertion/reply authority. Guarded external UIA delivery
remains a separately proved fallback; mapping it to production identities must be validated when
integrated, not assumed from titles/runtime IDs. Only then proceed to Phase 2's real reader migration.
Recording, VoiceType reuse, models, settings, delivery/history and broader UI work stay in later phases.

Phase 1 checkpoint (0.4.0, 2026-11-21): typed metadata contracts, per-target passive observation
epochs, per-process discovery/fresh instance handshake and metadata-only list/status are implemented.
The native adapter reuses the extracted `ChatBridgePoc.CaptureTarget` verification; unknown readiness
is retained. Shared `PipePeerIdentity` and bounded framing serve metadata and existing speech routes.
Frames use strict UTF-8 and reject unknown/duplicate root fields and trailing JSON roots (the framework
reader's trailing-root acceptance was reproduced and fixed). Limits are 65,536 bytes, 32 targets,
64 requests per connection and a 15-second whole-connection deadline. Replay/order fences are scoped
to a connection; a reconnect is fresh read-only metadata, not a production mutation retry protocol.
Provider cancellation is bounded even when a test provider ignores cancellation; its late result
cannot cross connections. No input, content, send, speech or automatic reply operation is exposed.
VS MSBuild and seven routes pass: contracts 136 (131 without DLL), gesture 209, speech 51, toolbar 62,
bridge 209, self 1,868, integration 292. Only the existing toolbar analyzer warning remains.
An unchanged preference-save `File.Replace` I/O failure passed on immediate integration rerun;
it was not fixed here. Independent audit reproduced capture's `AmbiguousMatchException` escaping
per-request containment and permanently faulting the listener; parent confirmed EOF and retry timeout.
The user approved narrow capture-boundary containment and regression strengthening. The failure now
logs and returns `TargetUnavailable`, and next-client recovery passes. Request 64 succeeds, request
65 refuses without capture and closes the connection, and a new client recovers. Independently wrong
acknowledgement request IDs and sequences are rejected. Independent targeted closure ran the full
131-assertion route and closed all three items with no outstanding targeted finding.

Native checkpoint: official 0.4.0 Exp installation/configuration refresh exited 0; the installed DLL
matched the built SHA256 `7D19774A76A06B3DEDBCFB461D61154568FB9DF56CE503D1D3579CB69C8570CA`.
Two task Exp instances opened the same solution, returned distinct instance GUIDs and accepted
fresh handshake/list connections pinned to their respective lifetimes. An Exp A query while Exp B's
settled main window was foreground left that same window foreground. Both package logs have zero
errors before negative status probes, and only counts/decisions, not draft/reply contents. Restored sample readers were hidden;
no speech, input insertion or Send was initiated.

The user-selected populated SDK conversation in Exp A now returns a real session GUID/client ID/epoch,
trusted=true, responding=false and explicit read-only/transcript=false flags. Repeated list/status
queries preserve the epoch and exact status succeeds. Returning to history removes the target and
refuses its old tuple. Reopening the uniquely selected same conversation (identity verified by GUID,
not title) creates a new epoch; the old epoch stays refused and the current one succeeds. A populated
background status query preserves Exp B's foreground. Seven controlled UnknownTarget probes (five
in A, two in B) logged expected InvalidDataException errors; no other package errors appeared.

A test-executable-only --metadata-status route adds five isolated assertions and reuses typed
ExchangeAsync, strict framing, kernel server-PID and pinned-lifetime checks under one 15-second
deadline. VS MSBuild/IDE build and all seven suites pass on the first rerun after this helper;
the installed VSIX DLL hash is unchanged. No new extension deployment/version bump was needed.

Final native proof: both user-prepared live SDK conversations return distinct session GUIDs/epochs
under their own instance GUIDs, with exact status Ok and known trusted/idle/read-only/transcript state.
A's conversation switch changes session/epoch and refuses its old tuple. Both A-to-B and B-to-A
foreign tuples are UnknownTarget while own tuples succeed. Both task instances accepted
CloseMainWindow, completed waited exit and were confirmed absent; their named endpoints then timed
out on bounded connection attempts. Exit codes were not retrieved. Hosting main VS stayed running
and untouched; no forced shutdown or main installation.

Decision: **proceed / accept Phase 1's metadata-only foundation**. The blank New session and some
history-only surfaces exposed no target, cause unconfirmed; retain explicit unavailable behavior
until a supported live SDK binding exists, without inventing identity/readiness. Carry that limitation
into delivery integration rather than auto-send a probe to make a session appear.
Native ambiguity/capacity/timeouts and pending-IPC shutdown are still automated/child-process proof,
not live-VS failure-injection claims. No bridge Send is used to create a session.
Phase 1's regression, targeted audit closure and required native origin/lifetime gates pass. Phase 2
runtime has not started. The user approved the local commit and subsequently the push; `9fca48c`
is verified on remote main. No main-instance deployment is approved.

### Phase 2 implementation decomposition (approved 2026-11-21)

Purpose: migrate the actual single-reply reading experience into the native tool window, with
all synthesis still in the external worker. The user requested starting the next phase after
pushing Phase 1. This breakdown is the confirmation boundary before changing production reader
code; the user confirmed it before implementation. It is not an additional PoC or permission to implement later phases. Implement/review the
parts in order, preserving the standalone reader and the existing ungated sample preview.

**Current-source evidence.** `ReaderPrototype.cs` contains the reusable `WordAnchor`, `Segment`,
`ReadingPosition`, `ReadingNavigation`, `ReplyBlock`, `DocumentBuilder` and `ReplyVersionPreference`
alongside the speech-owning `ReaderWindow`. Version switching cancels the old prompt, maps by
section ID (including differently ordered variants), selects that section's first word and remains
paused. Seek uses segment-relative offsets; live progress adds `promptOffset`. Stop retains the
selected position, while Play after completion restarts at the beginning. The native PoC control
instead renders one plain sample with `ReplyText`, always follows its highlight, and offers only
Speak/Cancel. The current worker protocol has speak/cancel/shutdown but no pause/resume or state
acknowledgements. Its host writes can wait synchronously; do not run those waits on the IDE UI
thread in the migrated reader. Graph queries confirm the original switch/seek flow, but the graph
does not list the newer native reader/worker symbols; current source is authoritative for those.

1. **Shared document/navigation/preference extraction.** Move only the reusable types above into
   shared source compiled by Reader and VSIX, following existing Compile-link patterns. Keep names,
   public signatures, parsing/formatting, sentence detection, spoken step prefixes and section matching
   unchanged. Keep `ReaderWindow`, its System.Speech owner, CLI/window hooks, animations and standalone
   palette in the Reader project. No VSIX reference to System.Speech or the speech-owning executable
   assembly. Reuse the existing preference path/load/save semantics, not a second saved choice or a
   new settings schema. Test reorder/malformed/missing variants, word/prefix offsets and source-file
   immutability before connecting native playback. Characterize existing behavior rather than silently
   fixing unrelated prototype defects or the known preference flake.
2. **External playback and lifecycle.** Extend the speech-only protocol/host/worker narrowly with
   generation-correlated pause/resume commands and state acknowledgements. Pause preserves the actual
   prompt; do not simulate it by cancel/re-speak or claim paused before the worker confirms. Keep
   speak/cancel/shutdown/progress/completed behavior and bounds compatible with prior routes. Serialize
   outbound operations off the UI thread, bound writes/reads and close the actual owned pipe on failure
   or cancellation. The native playback owner tracks reply/version lifetime, segment/selected position,
   prompt-relative base offset and speech generation separately. Completed segments advance exactly
   once; selected-word seeking and navigation cancel the old generation and submit the selected suffix
   only when currently playing. Stop/hide/disposal invalidate queued UI callbacks and retain position;
   finished Play restarts. Version switch cancels, maps by section ID and remains paused until Play.
   A cancelled/hidden start cannot attach a late worker or begin speaking after launch completes. Reject
   stale progress/completion/state acknowledgements at both pipe and UI boundaries; explicit worker
   failure updates status and allows a deliberate retry, never an automatic audio restart.
3. **Native presentation and frame lifetime.** Add the migrated view behind a Debug + exact Exp +
	  launch-only reader-preview gate (`VSCOPILOTCHATVOICE_READER_PREVIEW=1`), retaining the old
   prepared-sample PoC when off until acceptance. Use an explicitly labelled prepared Detailed/Concise
   fixture, not an assumed Copilot reply source or a new text-bearing metadata endpoint. Provide accessible
   Play/Pause/Resume, Stop, distinct sentence/paragraph controls, word seeking, Follow and version choices.
   Load the saved choice before playback; absent Concise shows Detailed with a notice without rewriting
   saved Concise. Explicit choice saves immediately, with visible load/save failures. Tests and native
   proof inject isolated preference paths (constructor/test configuration; any launch override remains
   Debug/Exp-only). All WPF access and cleanup marshal to the UI thread. Manual wheel/scrollbar browsing
   suspends Follow; explicit Follow/seek restores it, without stealing Chat/editor focus.
   Bind content, markers, highlights and accessible states to owning VS/system resources; custom
   appearance/font controls and scoped settings remain Phase 3. Use focused-reader-only keyboard handling
   for transport/navigation and Tab; respect version/control key handling and avoid double invocation.
   Esc and tool-window X stop/hide but retain the reply/position; opening manually never starts speech.
   Distinguish explicit close/hide from docking, tabbing, auto-hide and temporary WPF unload/reparenting;
   do not dispose or change a future Speaker preference merely because a docked view changes visibility.
   VS owns floating-first and later layout persistence; no custom geometry or forced refloating.
4. **Regression, review and Exp acceptance.** Extend the existing executable harness rather than adding
   a framework/project. Add a native-reader route against the actual DLL with injected fake playback,
   dispatcher/lifetime checks and isolated preferences. Extend silent real-worker tests for genuine
   pause/resume (progress stops, same prompt continues), segment/seek offsets, cancellation and independent
   hosts; deterministic fake-peer tests cover late/out-of-order acknowledgements, startup/hide/disposal
   races and stalled writes. Preserve all seven current routes (contracts 136, gesture 209, speech 51,
   toolbar 62, bridge 209, self-test 1,868, integration 292); update counts only from executed results.
   Build with VS MSBuild and DeployExtension=false, bump the manifest for runtime changes, verify the
   packaged/installed version and DLL, then use the official Exp-only installation route. Independent
   regression audit is required; surface its findings and obtain approval before applying audit fixes.
   Native gates: floating first use, manual docking/pinning/tabbing and restored layout, keyboard-only
   transport/focus scope, paused section-aware version switch and reopen, seek/highlight/Follow, theme/
   High Contrast/readability at narrow or high-DPI sizes, no activation theft, close/hide/startup races,
   external-worker cleanup and two same-solution instances with isolated state/preferences/workers.
   Record untested cases honestly; request manual docking/theme/second-instance help only if automation
   cannot prove the case. Do not claim native frame semantics from offscreen WPF tests alone.

**Exit gate:** the migrated single-reply view preserves the prototype's document/navigation/version
and preference behavior, native layout/focus/lifetime gates pass and audio remains external. Required
frame/focus/playback failures need a reported adapt/drop decision, not a workaround affecting the IDE.
Phase 1 metadata stays content-free and disabled toolbar controls stay disabled. No microphone, capture,
VoiceType copying, models, scoped Settings/voice controls, Speaker activation, automatic opening/delivery,
reply history/queue policy or chat-scroll synchronization in this increment. No main-instance install,
automatic deployment, new commit or push without their separate explicit approvals.

Preparation checkpoint: push of `9fca48c` is verified against remote main. No Phase 2 runtime/test/project
file was changed, no Exp launched and no build was needed for this documentation-only decomposition.
CODE_SUMMARY/KEY_FLOWS remain unchanged because no structure or runtime flow has changed.

Part 1 implementation checkpoint (0.4.1): the approved extraction moves the existing seven public types
unchanged to Shared\ReaderDocument.cs, linked into Reader/VSIX without a System.Speech/Reader assembly
reference in VSIX. ReaderWindow/CLI remain in the Reader assembly. --reader-model-probe adds actual-DLL
model/navigation/preference checks; manifest 0.4.1 reflects the expanded assembly. VS MSBuild and IDE
build pass; model 379 and all seven prior routes pass unchanged on the first run. Independent targeted
regression audit reports no outstanding finding. Native sample view, speech protocol and metadata runtime
are unchanged. Official Exp install/configuration refresh exited 0, packaged/installed manifests are
0.4.1 and VSIX DLL/bundled Reader match build hashes. Model 379 against the installed DLL and installed
Reader self 1,868 pass. A fresh task Exp logs package/metadata initialization, serves hello/list and
has zero package errors; graceful close/wait removes the endpoint while protected main stays running.
No speech, draft/Send or microphone started. This is an extraction/load checkpoint, not full Phase 2
layout/focus/playback acceptance. Keep the next parts and their required native gates open. The user
approved the reviewed local extraction checkpoint; no additional push is approved.

Subsequent user approval pushed extraction checkpoint `da8fd78` (verified on remote main) and
continued the next increment. External transport changes are under validation as 0.4.2: asynchronous
bounded commands, cancellable launch/connect and generation/command-correlated real pause/resume.
Legacy preview/probe wrappers remain; migrated native playback ownership/presentation are not yet
connected. VS MSBuild/IDE builds and all eight routes pass: speech 104, toolbar 62, bridge 209,
gesture 209, contracts 136, model 379, self-test 1,868 and integration 292/seven mappings.
The extended route proves raw real-worker pause silence/same-prompt resume, actual five-second
backpressure/state deadlines and cancelled/late startup. Initial regression failures were corrected
by preserving explicit fault refusal and distinguishing actual backpressure from scheduling latency.
Independent targeted audit independently reproduced two introduced regressions: queued replacement
Speak can reactivate after Cancel captures the old generation (High), and legacy Cancel now exposes
TimeoutException outside the existing UI filter (Medium). The user approved both fixes. Cancellation
epochs reject earlier queued replacements/first starts while allowing later deliberate Play; the
legacy Cancel wrapper preserves InvalidOperationException with the timeout as its inner cause.
Exact silent regressions and independent narrow closure pass (104 speech assertions). The unchanged
isolated model File.Replace failed twice, then passed; no preference code/test was changed.
Installed Exp remains 0.4.1; 0.4.2 native loading/full playback acceptance are not claimed. The user
approved a local transport checkpoint and continuation, not a push or main-instance installation.

User request 2026-11-21: after completing all implementation phases, perform a combined cross-phase
review of integration, lifecycle/ownership, compatibility, error paths and regression/runtime evidence.
This supplements existing per-phase independent checks; do not postpone a known blocker until that
final review or mark later phases complete without their own implementation and acceptance gates.

Bounded continuation (0.4.3): transport checkpoint `bdb1328` is committed locally, not pushed. The
parent independently installed a fixed 0.4.2 snapshot in Exp: version/binary matches, peer-checked
metadata hello/list, installed Reader self 1,868, installed-worker genuine pause silence/resume and
clean shutdown, unchanged preview Speaking/Finished twice, zero package activity errors and task-only
VS/worker/endpoint cleanup passed. Native Cancel UI raced silent completion and is not positively
proved. This accepts transport/loading evidence only; it does not accept migrated view/frame behavior.

The next approved owner increment adds `ReaderPlaybackController` and internal typed
`ReaderSpeechBackend`/session adapter, with an actual-VSIX-DLL `--reader-playback-probe` executable
route. It implements distinct reply/version/operation/generation fences, dispatcher-bound model/state
even without a test SynchronizationContext, suffix/step offsets, exactly-once sequential completion,
backend-acknowledged same-prompt pause/resume, paused section-ID version mapping, deliberate error
retry and exact-resource Stop/hide/disposal/startup cancellation. Events coalesce with bounded early
generation slots and one queued dispatcher callback; obsolete launches cannot attach/dispose a newer
session. Tests use internal typed RealProxy fakes and the actual external-worker adapter without new
packages/projects or public APIs. Choice injection uses the existing shared model; visible preference
load/save/controls follow later, with no new schema or preference location.

The native PoC control and standalone ReaderWindow are untouched. Owner automation is not migrated
presentation or native Exp acceptance: part 3 (gated view/frame/keyboard/Follow/theme/preferences) and
the full part 4 native matrix remain open. 0.4.3 is uninstalled; no deployment/UI automation, commit,
staging or push is part of this owner increment. Parent obtains independent targeted review before
continuing. Leave Phase 2's exit gate unchecked until migrated view/native gates pass.

Final owner automation: VS MSBuild with DeployExtension=false passes with the existing toolbar
warning only. After the last source change, actual-DLL playback 190 passed first, followed serially
by speech 104, toolbar 62, bridge 209, gesture 209, contracts 136, model 379, Reader self 1,868 and
integration 292/seven live mappings; all exit codes zero. No preference flake occurred on that run;
the unchanged known File.Replace flake remains unresolved. No 0.4.3 native runtime acceptance or
independent review closure is claimed by these results.
The pre-audit contributor-contract correction narrows startup/state/cancellation exception handlers
to expected operational failures. Unexpected programmer exceptions propagate through faulted tasks,
with precise fake launch/speak/pause/resume/cancel and stale-launch cases; resource/fencing semantics
remain unchanged. No unrestricted production Exception handler or generalized exception framework
is added.

Independent owner review passed playback190 but reproduced one Medium race in both Pause and Resume:
the host cancels a pending state acknowledgement before raising normal completion; cancellation-first
dispatcher ordering produced Error at section0 and discarded legitimate completion. Primary reproduced
both actual-DLL cases. The user approved relevant audit fixes and commits when required, with no push
or main-instance installation approval. Blocked items may be parked while independent work continues;
parked gates are not passed and dependent safety checks must not be bypassed.

The correction uses an internal Task<bool> state outcome: true confirms state, false identifies natural
completion of the exact prompt. Matching requests racing already processed completion also return false;
unrelated stale/cancelled generations still refuse and genuine cancelled acknowledgements still fail.
The controller leaves Pausing/Resuming until matching completion advances exactly once. Both callback
orders, Pause/Resume, final/intermediate sections, duplicates and real-host terminal/refusal behavior
pass. Final VS MSBuild/IDE build and all nine serial routes pass: playback220, speech110, toolbar62,
bridge209, gesture209, contracts136, model379, self1,868 and integration292/seven mappings. No flake.
Independent narrow closure passes playback220/speech110 and extra actual-DLL host/session/controller
protocol injections for pending and completed-before-request Pause/Resume, terminal outcome before
completion, duplicate/final completion, genuine cancellation and Stop/Dispose fencing. No significant
coupled issue remains. This is deterministic ordering/ownership proof, not natural race frequency;
no migrated view or 0.4.3 native acceptance is claimed. Proceed to the gated native-view increment.

Parent frozen-owner checkpoint (0.4.3): official Exp installer/UpdateConfiguration exited 0;
packaged/installed manifests and VSIX DLL/bundled Reader hashes matched the frozen package.
Installed actual-DLL owner220, Reader self1,868 and the actual installed-worker raw 300 ms pause
silence/same-prompt resume/child shutdown passed. Fresh task Exp served pinned metadata hello/list
with no supported targets, restored the old preview without speech/input/Send and logged four package
entries with zero errors. Graceful close/wait removed the task and endpoint while protected main VS
remained responding. Layout was restored, not reset. This proves frozen-owner loading/transport only;
source 0.4.4 is uninstalled and migrated native acceptance remains separate.

Part 3 source checkpoint (0.4.4): the existing float-first ToolWindowPane selects NativeReaderView only
under Debug + exact /RootSuffix Exp + VSCOPILOTCHATVOICE_READER_PREVIEW=1. Gate off preserves the old
PoC control; standalone ReaderWindow/synthesis/CLI are unchanged. A labelled five-section paired fixture,
shared document/navigation/preference types and the audited owner provide accessible native transport,
sentence/paragraph navigation, word seeking, Follow and paused section-ID version switching. Choice is
loaded before any speech; missing Concise does not rewrite saved intent. Explicit radio Click saves
immediately, including already-selected Detailed, with expected load/save/access/invalid-data failures
visible. The existing preference path remains; an isolated launch override is honored only under the
same Debug/Exp gate. Dynamic owning VS/system content/highlight/selection/error/disabled/focus resources
switch to opaque system High Contrast rendering; text and controls wrap. Manual wheel/scrollbar gestures
suspend Follow, explicit seek/Follow restores it, and focused-text-only keyboard handling respects native
control focus, handled/repeat/modifiers and Tab. No Chat/editor scrolling or activation is introduced.

Owner Changed notifications run on its explicit dispatcher; queued drains/autonomous operations and
UI tasks are observed through FileAndForget or injected test reporting, without polling. Unexpected
programmer faults remain task failures and visible/reported; intentionally aborted stale drains do not
produce false errors. An owned IVsWindowFrame2.Advise sink implements Notify/Notify2/Notify3 without
replacing VSFPROPID_ViewHelper. The project's referenced SDK requires OnClose(ref uint), not the earlier
out preflight spelling; incoming save flags are unchanged. Explicit close requests asynchronous Stop
while permitting VS's close contract; Esc requests Stop/Hide without waiting. Show/move/size/dock,
visibility/unload/reparent/tab/auto-hide do not dispose or stop. Missing/failed registration disables Play.
Shutdown disposes the exact owned controller/sink and base pane even if sink retirement fails.

The actual-DLL --native-reader-probe adds 179 synthetic assertions in the existing executable project,
reusing the internal typed playback fake seam and isolated repo-local preference paths. It covers gates,
preferences/failures, silent construction, progress/completion/pending-state presentation, reordered
versions, word/prefix offsets, Follow, keyboard scope, theme/High Contrast/narrow wrapping and synthetic
frame/startup/hide/shutdown races. Playback220 and all eight earlier routes remain required: speech110,
toolbar62, bridge209, gesture209, contracts136, model379, Reader self1,868, integration292/seven mappings.
Run all ten serially after the final edit with VS MSBuild/DeployExtension=false. No new package/project,
Compile-linked controller, schema, microphone, Speaker, reply feed or auto playback was added.

Part 4 remains open: parent independent targeted review and Exp native close subscription delivery/
retention, floating/docking/pinning/tabbing/auto-hide/layout, keyboard focus without activation theft,
paused versions/seek/Follow, live themes/High Contrast/DPI/narrow readability, external-worker cleanup
and two-instance isolation. Synthetic sinks are not proof of native frame semantics. No 0.4.4 deployment,
VS launch, main-instance changes, staging, commit/push or later Settings/capture phase is part of this
source task. Keep the Phase 2 exit gate unchecked; park any native blocker honestly.

Approved part 3 reentrancy correction (0.4.5): independent review found a Medium introduced defect when
Drain published progress synchronously through Changed -> Refresh -> highlighted Run.RequestBringIntoView.
A one-shot handler closing the view retired the prompt, but the same Drain still consumed queued completion
and launched the next section. Before any production correction, the permanent actual-DLL test was built
against the unchanged 0.4.4 DLL and failed with during=Stopped, after=Speaking, launches=2.

The root correction strengthens current-prompt checks with operation/version identity and revalidates after
Notify before completion, automatic Seek restart, backend Pause/Resume submission and accepted-start Ready.
Completion captures its invalidation epoch before callbacks and revalidates after BackgroundWork observers
before advancing. No delay, broad framework, duplicated owner or suppression of legitimate notifications/
completion was introduced. A same-prompt reentrant Pause still processes sticky early completion; later
deliberate Play remains allowed. Tightly coupled view continuation tests also reproduced an older version
save overwriting a newer explicit choice after reentry; view guards now preserve that version intent, skip
shutdown preference writes and avoid stale Follow/navigation or retired-frame hiding after close/disposal.

Native actual-DLL checks now pass 301 synthetic assertions, including synchronous Run close/Stop/Dispose/
version/seek, seek restart, Starting/accepted Ready, pending Pause/Resume, background-task completion
notifications and relevant view continuations. Preserved actual-DLL playback220 and speech110 pass;
all ten serial routes remain required after the final source edit. Manifest is 0.4.5; source is uninstalled.
Independent narrow review closure and all native Exp gates remain pending. These are deterministic synthetic
reentrancy proofs, not native close delivery, runtime race frequency, layout/theme/focus or Phase 2 acceptance.
No parent-owned project-state/scripts/helpers, Phase 4 comparison content, deployment, VS UI, staging or
commit/push is changed by this correction.

Subsequent 0.4.5 result: independent reentrancy closure passed with Stopped/one launch/exact cleanup,
native301/playback220 and no significant coupled issue. Parent official frozen-0.4.5 Exp installation
matched manifests/hashes; installed native301/playback220/Reader self1,868 passed. The restored gated
floating view had enabled Play (frame advice available) and started its actual installed non-silent worker.
Native X removed the floating HWND and worker; the actual View > Other Windows command reopened a new
floating HWND without a worker/autoplay. Graceful task Exp close/wait removed all workers and preserved
protected main VS. Accept that bounded floating close/cleanup/reopen case only; retained position and the
remaining docking/theme/focus/keyboard/version/two-instance matrix are not established by it.

Approved accessibility correction (0.4.6): native UIA found generic fixed status/warning Names and no
usable text/value pattern exposing their actual phase/section/error. Permanent actual WPF peer tests
were first compiled against the unchanged 0.4.5 DLL: status GetName returned Playback status rather than
displayed Stopped/section text, and SelectionItemProvider.Select set Concise IsChecked=true while the
model stayed Detailed and no preference was saved. This confirms the synthetic non-click selection
path; it is not a native toolkit selection proof. That tool refused before action for a missing selection
container (actionAttempted=false). A physical radio click was separately blocked by foreground interference;
native version/input proof is parked, not diagnosed as a package defect.

Status/preference/frame Names now bind directly to displayed Text with their stable IDs and polite live
settings. Word-only progress leaves status Name unchanged. Native radio non-click Checked selection
applies/saves through the existing view/owner; a small private RadioButton subtype distinguishes native
OnClick so Checked plus Click cannot duplicate work, while already-selected Detailed Click still saves
fallback intent. It inherits the native peer/selection role/style/keyboard/focus; no custom provider, polling
or speculative mouse-focus change is introduced. The owner, speech transport and standalone reader are
unchanged. Actual-DLL native checks pass 348 synthetic assertions, covering peer Names for state/section,
visible load/save/frame/operational/unexpected errors, cleared warnings, quiet word progress, native radio
Select/OnClick, paused section mapping/worker retirement, disabled versions and no automatic speech.

Manifest/source is 0.4.6, uninstalled. Prescribed no-deploy VS MSBuild/package and all ten routes passed
serially after the final source edit; native348/playback220/speech110 and prior counts match. Packaged DLL
matches the tested DLL. An initial five-second RealAdapter worker-start timeout left no worker; isolated
playback and the complete serial rerun passed without source/timeout changes. New independent
narrow closure and parent live read-only accessibility proof remain pending. Keep full Phase 2 unchecked
and native version/input/layout/theme/focus cases parked where blocked. No deployment/VS UI/staging/
commit/push, parent state/helpers/index or Phase 4 comparison is changed by this source correction.

Approved directly coupled accessible-choice correction (0.4.7): independent 0.4.6 closure reproduced
Detailed speech -> highlighted Run.RequestBringIntoView -> actual Concise SelectionItemProvider.Select.
Refresh's global flag remained set through Follow and suppressed genuine Checked with no subsequent Click.
The permanent actual-WPF-peer test first failed on unchanged 0.4.6 (DLL SHA256
5143FCE1BBBD3F03FED48D26D11D6A3FA302037B5BE61B06F54E0FADA0F76056) with
checked=True, modelConcise=False, Speaking, cancels=0. No 0.4.6 installation occurred.

Remove refresh-wide suppression. Checked already matching controller mode is model synchronization;
otherwise a live non-native-toggle selection applies/saves synchronously, even within Follow callbacks.
Native Click is never emitted by model synchronization. Limit native Checked/Click deduplication to
VersionChoice.OnToggle, not the full Click call stack, so a later same-radio peer choice during an older
Click is not swallowed. Preserve already-selected Detailed fallback/save and all existing operation/version/
lifetime continuation fences. A tightly coupled permanent test also reproduced selection against an already
disposed controller during final Refresh; mark view intent retired before owner shutdown notifications.
Final/late disabled peer selection refuses, and native late Click/Checked do not submit work/save.

Actual-DLL native412 retains native348 plus 64 synchronous peer/Click Follow, nested newer/same-radio choice,
preference/save-failure, stopped/closed/disposed lifetime, model-sync/no-save and stale-event assertions.
No owner/transport/standalone changes, delayed/deferred intent, broad guard, mouse-focus workaround or
new settings/schema are introduced. Source/manifest 0.4.7 remains uninstalled; independent narrow closure
and parent live read-only accessibility/input proof remain pending. Prescribed no-deploy MSBuild/package
and all ten final serial routes passed: native412/playback220/speech110/toolbar62/bridge209/gesture209/
contracts136/model379/Reader self1,868/integration292/seven mappings. Only the pre-existing toolbar warning
appeared on source rebuild. One initial existing fallback-save assertion passed on rerun with diagnostic-only
test text changed, not production preference/layout code; its cause remains unconfirmed. Preserve parent
state/helper/index and the following Phase 4 comparison; no UI/deployment/staging/
commit/push or later implementation phase is part of this correction.

Final bounded selection/keyboard correction (0.4.8): independent 0.4.7 Follow selection closure passed,
but native Concise.Checked -> actual peer Detailed.Select still lost to older unconditional Concise.Click;
reverse direction failed too. Before production changes, permanent actual-DLL probes on unchanged 0.4.7
(SHA256 6EBB28CEBF4D61D9CF57FE7BA2FCBB670183C837807D8F420638F660E4B2084B) reproduced
version1 -> version2/opposite mode/Paused/cancel1 in both directions. Owned Play/radio Esc returned false,
hide0/Speaking/cancel0, contradicting section 3's focused-reader stop/hide contract. No 0.4.7 install occurred.

Use explicit tightly scoped setter/native event origins, not model equality: VersionChoice consumes each
origin in OnChecked before RadioButton group callbacks, ignoring only native's own paired Checked and the
model write's own Checked. Nested peer events on that same control while OnToggle remains stacked are
genuine, including matching-model persistence. Capture a monotonic request revision before native OnClick;
commit Click only when still current and fence same-version save continuations against newer requests.
No delay, drop of current intent, custom automation provider, broad toggle/refresh suppression, preference
schema, owner/transport change or speculative word-click focus change is added.

Native560 retains prior presentation/lifetime evidence plus both-direction exact two-peer sequences,
longer round trips, third nested native clicks on either radio, later Click peers, nested model Checked/
Unchecked callbacks, genuine same-mode saves, same-version expected save-failure retention, fallback and
disposal. Radio fixtures use actual WPF OnClick, not bare RaiseEvent bypassing native intent tagging.
Unmodified/unhandled/nonrepeat Esc accepts the owned reader surface/text/buttons/radios, stops/hides once
and retains reply/position. All other button keys/Tab and dropdown/edit/scrollbar/slider/outside-view/native
handled-repeat-modifier paths remain untouched; permanent actual-DLL tests include exact cleanup and late
events after every owned-control Esc. These are synthetic controls/frame tests, not native input proof.

Source/manifest 0.4.8 is uninstalled; scoped independent closure and all parked live/manual gates remain
separate. Run prescribed no-deploy MSBuild/package and all ten final routes serially, retaining playback220/
speech110/toolbar62/bridge209/gesture209/contracts136/model379/Reader self1,868/integration292/seven mappings.
Preserve parent state/SCRIPTS/helpers/comparison. No UI/deployment/staging/commit/push, agents or next-phase
implementation occurs here. Parent's intermittent cleared-warning assertion remains cause-unconfirmed;
no blanket retries, silent success, binding workaround or preference/layout edits are introduced.

0.4.8 stop checkpoint: prescribed no-deploy build/package passes; isolated native560 passes. Both final
serial attempts passed playback220/speech110/toolbar62/bridge209/gesture209/contracts136/model379/
Reader self1,868/integration292/seven mappings, but failed native. First precise new-sequence snapshot:
Detailed model/radio correct, saved Concise, visible save error `Unable to remove the file to be replaced.`
The unchanged shared Save's File.Replace is inspected; underlying cause remains unconfirmed. Unchanged
isolated native560 passed again, then the last serial attempt failed its nested peer round-trip saved-choice/
radio assertion; last failure cause is unconfirmed. Stop before further speculative loops, assertion weakening,
binding workarounds or preference edits. All-ten source closure is not passed; 0.4.8 remains uninstalled.

### Phase 3 independent foundation (0.5.0; storage/model only)

**Current continuation (2026-11-21, 0.5.7):** Independent0.5.5 baseline build/settings253/native560/
integration298 passed once. The approved R1/R2 persistence corrections remain closed. The 0.5.7
Settings increment wires the Settings button, scoped speech/audio/appearance persistence, external Preview,
worker-aware audio restoration and native reader runtime appearance. Actual-DLL settings271, toolbar62 and
native560 pass after the increment; the independent audit fixes scope persistence, worker exclusion and
partial-mutation rollback. Exp installation, audible/audio/theme/accessibility acceptance and final commit
remain pending. Keep Mic/Speaker disabled; Phase4 starts only after those Phase3 gates and the local commit.

User-approved adaptation: park native0.4.8's two final verification failures and continue independent
work. Its verified frozen package remains outside the repository and is not installed. Current0.5.0
source retains that native gate unchanged and adds no active UI/audio consumer.

Part1 implements immutable reading-mode/desired-Speaker/voice/rate/volume overrides with explicit
inheritance origins (built-in < global < solution < temporary window), structural validation and
selected-field patches. App-local versioned XML uses global/canonical-solution-hash files, bounded
exclusive empty file-handle locks, latest-snapshot merging, flushed adjacent temporaries and atomic
replacement/move. Window values never persist. First explicit global access imports legacy mode once
through the original helper without rewriting it; corrupt/invalid/access/save/cleanup/watcher failures
surface, not reset/fallback. Watchers invalidate exact relevant scopes without reading or applying values.

Build/package with DeployExtension=false and IDE build pass. --settings-probe passes126 linked/253
combined actual-DLL assertions, including real two-child merged updates/revisions, live-owner contention,
release/crash recovery, five/eight-second lock bounds, strict schema/DTD/size/access negatives, atomic-save
retention/temporary cleanup and watcher lifecycle. All ten preserved routes pass once on0.5.0 source:
native560/playback220/speech110/toolbar62/bridge209/gesture209/contracts136/model379/Reader1868/
integration292/seven mappings. Native560's one pass does not close the earlier native reliability issue.
Fresh independent settings verification then failed at `SettingsRegressionTests.VerifyProcesses`,
the real two-child rate/volume update: `ScopedSettingsStore.Save`/`File.Replace` reported
`Unable to remove the file to be replaced.` The output did not identify the child or linked/actual-DLL
leg. The supplied DLL hash matched; the reviewer ran once without retry and removed isolated roots.
Park the 0.5.0 persistence gate and retain its verified frozen package outside the repository. Its cause
is unconfirmed, including whether it shares any cause with the native preference failures. No speculative
atomic-primitive replacement, retries, acceptance, installation or checkpoint commit is authorized by
the earlier single passing run. Reliable independent closure remains required.

Next independent parts: external-worker actual voice/capability/options contract; additional appearance,
mic/model/user-wide resource fields; scoped Settings UI and safe owning-window synchronization. Voice
availability and supported pitch are not inferred; changing desired defaults cannot activate another
window's Speaker/audio. Storage stays off the UI thread and observer dispatch is asynchronous. No current
reader, toolbar or worker calls the store. Full Phase3/native Exp gates remain unchecked.

**Phase boundary clarification (2026-11-21):** The reader's automatic reopen when a hidden or unpinned
window receives a new reply, and acceptance of Concise/Detailed behavior against live Copilot replies,
require the real reply-delivery path. They are Phase 6/integration acceptance items, not Phase 3 blockers.
Phase 3 may validate settings and persistence with prepared fixtures, but must not claim those live-chat
behaviors until the delivery path exists.

#### Part 2 external read-only capabilities (0.5.2; targeted review closed, unwired)

The Reader-only `--speech-capabilities` branch runs before window construction and owns/disposes
System.Speech without Speak, voice selection or preference changes. One strict bounded schema1 JSON
report identifies engine/installed name+canonical culture+enabled/default metadata, rate -10..10,
volume0..100 and unsupported pitch. Names remain private to local callers, not proof summaries.
Internal DTO/parser and owned-child query are source-linked into Reader/VSIX/Tests; synthesis-bearing
discovery is Reader-only. Remembered-name availability is explicit, without silent substitution.
No current Settings/Speaker/backend consumer, Preview audio or voice-option application is activated.

Limits: 65,536-byte stdout, 8,192-byte stderr, 64 voices, 256-code-unit names, 85-code-unit cultures;
caller timeout above zero/up to30 seconds, two-second shared cleanup wait budget. Direct CLI discovery
has no independent watchdog and synchronous native Start/Kill/dispose calls are not preemptible by
the timer. Do not claim an unconditional whole-call wall-clock guarantee.

No-deploy MSBuild/package and capability136 pass; independent baseline136 also passes. The final
serial settings route failed File.Replace at VerifyStore151; ten other preserved routes pass unchanged.
Native/storage gates remain parked. Earlier first real-child query timed out at its configured ten
seconds; exact elapsed/PID/exit/substage were not recorded. Later direct execution375ms and unchanged
probes passed; cause and reliable cold-start behavior remain unconfirmed.

Independent review reproduced one Medium, high-confidence scheduling defect against the exact DLL:
sole worker occupied3.5s, a100ms query remained incomplete250ms then failed3554ms with Win32Exception,
not TimeoutException. Timeout/cancellation accounting starts inside queued Task.Run; queued work can
outlive the deadline and launch afterward. Authorized narrowly scoped correction: establish deadline/
cancel ownership at API entry, reject expired/retired launch, complete promptly without depending on
a starved pool, preserve exact child cleanup/errors and add permanent isolated actual-DLL starvation
regressions. Target0.5.2; no parked-code edits or installation. Reuse the retained reviewer for narrow
closure after final once-serial verification, without repeating cold/IO failures to green.

Correction0.5.2 captures the API-entry deadline and uses dedicated orchestration/drain threads,
pool-independent deadline/cancel waits and a prelaunch expiry fence. Native calls remain nonpreemptible.
No-deploy MSBuild/package and parent IDE build pass. Final capability152 and retained-reviewer
baseline152 pass once. Independent isolated sole-worker starvation3503ms yields nonexistent-path
Win32Exception15ms (within100ms budget), hanging-child timeout127ms, cancellation127ms, exact child
exit and expired-entry0ms/zero starts even after callbacks release. Original finding CLOSED/high
confidence; no new significant thread/drain/cleanup finding. Supplemental checks blocked by fixture
scheduling/reflection did not execute and were not retried. Zero review children/fixtures remained.
Final settings failed again in its real child at VerifyProcesses270; all ten other preserved routes
passed unchanged. Keep native/storage/cold-start/fullPhase3 gates separate and source uninstalled.

#### Part 3 external speech-option boundary (next independent item)

Implement only the planned voice/rate/volume execution boundary, not Settings/toolbar activation.
Use a speech-free immutable snapshot (empty/default voice, rate -10..10, volume0..100, no pitch)
and a distinct bounded configured-speech command so older workers refuse rather than ignore options.
Apply each explicit snapshot in the external worker at replacement-prompt boundaries; no mid-prompt
changes, Windows-wide setting mutation, missing/disabled/ambiguous voice substitution or default bleed
into legacy Speak. Preserve existing host signatures, framing, generation/command fences, prompt offsets,
true pause/resume, cancellation epochs and legacy CLI/wire behavior.

Validate structural inputs before enqueue, confirm actual installed/enabled unique selection in the
worker and surface generation-correlated errors explicitly. Add a uniquely named typed host entrypoint
without introducing reflection-overload ambiguity. Use minimal correlated applied-option evidence for
silent real-worker tests; queued writes are not a claim that speech/configuration succeeded.
Verify actual voice/rate/volume/default restoration, exact scalar limits, invalid/unavailable selections,
replacement/paused/state/completion/cancellation races and legacy behavior using null output, no names in
proof summaries. No speech-bearing code in VSIX/tests, no store consumer, UI Preview, audio playback
activation, capture/models/source copying or installation. Preserve thirteen existing routes and review
the new boundary independently; native/storage/Exp/fullPhase3 gates remain parked.

Implemented0.5.4 with immutable SpeechOptionsSnapshot, unique Host.SpeakWithOptionsAsync and distinct
speak-options/applied/query framing. Worker retires the previous prompt before mutation, verifies actual
enabled unique voice and getters, reports correlated applied evidence and restores initial voice/rate/volume
for legacy Speak. Ack confirms properties, not successful speech completion. No store/UI/backend consumer.
No-deploy build/package and options422 pass; thirteen preserved routes ran once, settings child File.Replace
failed unchanged, other twelve passed. Initial raw fixture's first-frame assumption was corrected to
current-generation metadata ordering, preserving real generation fences. Independent review is pending;
source uninstalled and fullPhase3/native/storage gates remain open.

Independent once-probe422/source review now passes without significant finding; binary/harness copies
matched and no owned Readers/fixtures remain. Parent IDE build passes. Split186linked/187actual-DLL/
49shared worker-dependency checks. Applied command0 must match pending/current generation and getters;
query positive-command acknowledgements cannot complete a configured start. Empty voice selects initial
identity only; requested rate/volume remain explicit. Legacy restores all three initialization values.
Retirement waits5000ms outside the callback lock; timeout closes the worker, while ordinary option refusal
signals current generation and allows deliberate recovery. Native calls are not preemptible. No actual
voice uninstall/disable, audible, nativeExp, storage or fullPhase3 acceptance is claimed.

### Phase 4 source comparison preparation (read-only; implementation pending)

Local VoiceType revision `7c0b6f8` was inspected without running it, reading personal configuration,
recording, provisioning models or copying source. This is a preliminary source comparison, not a
runtime parity audit or Phase 4 acceptance.

| Area | Observed VoiceType approach | Boundary for this repository |
| --- | --- | --- |
| Capture/WAV/amplitude | NAudio 16 kHz, 16-bit mono capture with PCM RMS and WAV writing. | Potential selective reuse in an external host only; readiness, stop/finalization, bounded data and cancellation still need tests and hardware proof. |
| Transcription/process | External runner, sequential output drains, stdout-derived text and model fallback. | Require bounded cancellable process ownership, concurrent output drains, an explicit successful transcript contract and refusal of missing/invalid selected models. Do not copy silent fallback or binary/model packaging. |
| Gesture ownership | Global hotkey hooks and shortcut suppression. | Retain the chat-scoped detector and nonblocking current-user/session mutex; no global hooks or suppression. Native release-side limits remain explicit. |
| Pill placement/appearance | Compact overlay positions at primary-screen bottom center; invalid color parsing silently falls back. | Anchor the external non-focus-stealing pill to the originating chat and validate placement/DPI; hide when misplaced. Report invalid settings and preserve High Contrast, rather than adopting silent defaults or fixed primary-screen geometry. |
| Clipboard | Text-only backup/restore, swallowed backup/restore failures and blocking retry sleeps. | Do not reuse this helper for guarded insertion/recovery. Preserve verified target/read-back rules, truthful clipboard failure reporting and explicit completed-transcript recovery. |

No tracked LICENSE/NOTICE/COPYING was found during the bounded provenance check. Establish source
permission and required notices before any copying; absence of a license is not permission. Park this
source-reuse gate for user review while continuing independent reader/settings work. Do not edit
VoiceType, the skills repository or installed skills. No capture/transcription/pill is implemented by
this comparison.

**Update 2026-11-21:** the user explicitly granted permission to selectively copy VoiceType source for this
phase (see DESIGN_DECISIONS). The gate is closed; the scope limits above still apply.

### Phase 4a external capture core (0.5.5 baseline; unwired, bounded)

Prove the capture lifecycle independent of any UI, VSIX wiring, model or transcription.

- New external net48 project `src\VsCopilotChatVoice.Capture` (net48 avoids requiring a separate .NET runtime
  on user machines; VoiceType itself is net8.0-windows, so copied code is adapted, not referenced). NAudio 2.1.0
  is the only package; no models, engines or downloads beyond that package.
- Pure `CaptureSession` state machine over an `IAudioSource`: Idle, Starting, Recording, Stopping, Completed,
  Cancelled, Failed. Handle stop before the source is ready, cancel at every state, duplicate Start/Stop, late
  data or completion after cancel (ignored), source failure, and explicit duration and byte ceilings. Cancel never
  yields a result. Cancellation must reach the source and writer, not only the state flag.
- Copied/adapted from VoiceType only: 16 kHz 16-bit mono capture, PCM RMS level meter, WAV session writing.
  Writer targets a caller-supplied isolated path, bounds size, finalizes the header on stop, and deletes the file
  on cancel or failure. Keep provenance comments naming the source revision (7c0b6f8).
- `--capture-probe` in the test exe uses a synthetic source only (no microphone) and covers the lifecycle,
  bounds, WAV correctness (header/length/RMS), cancel cleanup and no leaked files/handles/processes.
- A separate `--capture-hardware-probe`, gated by env `VSCOPILOTCHATVOICE_CAPTURE_HW=1`, records at most 3 seconds
  from the default microphone into an isolated temp file, prints only duration, byte count and peak/RMS level,
  then deletes the file. It is run only with the user's go-ahead; audio and transcripts are never stored or logged.
- Not in this increment: transcription, model/engine discovery, pill UI, gestures, VSIX bundling or wiring, insert/send.

**2026-11-22 implementation:** The user confirmed one Phase4a review increment and authorized a gated
hardware probe after synthetic checks, while Phase3 final/manual work continues separately in parallel.
The external-use Capture library and two existing-harness routes are implemented; synthetic 218 (after
the R1/F1 fixes) and all fourteen preserved routes pass serially from isolated output (routes last run before the capture-only F1 fix). The disabled hardware gate refuses;
the approved default-device run returned1.65seconds/52,800bytes and deleted its WAV. This is bounded
capture proof only (re-probed after R1/F1: 1.60 seconds/51,200 bytes, RMS 0.0246, peak 0.268, WAV deleted), not transcription/pill/production ownership or
fullPhase4 acceptance. Audit R1/R2 and re-audit F1-F5 are fixed. Source comparison reuses VoiceType's committed7c0b6f8 capture/WAV/RMS, adds
acknowledged stop and explicit failure/ownership cleanup, and leaves its dirty working tree untouched.
Exact tick/sample ceilings replace floating-point duration conversion; normalized RMS/peak use32768.
Stop acknowledgement waits2seconds and Dispose waits4seconds; synchronous native/file calls remain
nonpreemptible. Phase3 files, deployment, commit/push and curated checklist acceptance are not changed
by the capture increment. The independent audit's approved R1 fix makes Ready mean the first delivered
buffer (startup-bounded) because NAudio queues its recording loop; synthetic coverage is now 218
assertions and the real device was re-probed afterwards with valid levels.

### Phase 4b external transcription, pill and model discovery (in progress)

**2026-11-22 first increment (runner and validation only, unwired):** `Capture\Transcription` adds `EngineValidator`, `ProcessJob`
(adapted from VoiceType `7c0b6f8` `ChildProcessJob`) and `TranscriptionRunner`. The caller supplies a normalized absolute engine `.exe`,
a ggml model and a language; there is no search, fallback or download. Each request owns a kill-on-close Job Object, stdout is bounded,
stderr is never reported, and success needs exit 0 with non-empty text. `--transcription-probe` (96 synthetic assertions, a fake engine
that is the test exe itself, repeated 15 times) passes; `--capture-probe` still passes 218. An independent audit's findings F1-F6 are
fixed (stderr not reported, safe WAV path, restricted `LeadingArguments`, job-assign race, engine-pid tracked tests). Remaining: pill UI
adapted from VoiceType, amplitude feedback, notices, and live engine/model acceptance (needs a user-provided
path and approval). A child spawned before job assignment is not contained (suspended start deferred).

**2026-11-22 pill model (pure, unwired):** `src\Shared\PillPresentation.cs` adds `PillModel` (request-id state machine; 10 s error/clipboard and
3 s cancel notices), `PillPlacement.Compute` (lower-centre over the originating chat input, hidden when misplaced or when the draft is unmeasured,
never clipped) and `PillAppearance` (strict colour/opacity parsing with explicit invalid-setting reporting, High Contrast opaque system colours).
Linked into the test exe only; `--pill-probe` passes 132 synthetic assertions after the audit fixes (alpha floor, notices survive `Abandon`,
commit not cancellable). The window itself (non-focus-stealing WPF, external only) is still to do.

**2026-11-23 pill window (external, not wired):** `src\VsCopilotChatVoice.Pill` (net48 WPF, not referenced by the VSIX) draws `PillPresentation` as a click-through, never-activated, hidden-by-default window with a live waveform. Audit fixes applied; `--pill-window-probe` passes 108 synthetic assertions. The look follows VoiceType: compact 180x44 fully rounded pill with only 28 white bars while Listening (text stays in the accessible name); message states are 300 wide. Known limitation: it is a global topmost window, so the host must hide it when the owner is covered or minimized. The host process, level polling, real-VS follow and the gated `--pill-window-visible-probe` remain to do.


### Phase 5 slice 6: approved external UIA fallback design (drafted, not implemented)

The 2026-11-22 design approval selects external UIA as the fallback investigation direction;
it does not waive no-overwrite/exact-origin requirements. Native atomic insertion is unsupported.
The detailed safety ranking, limitations and recovery rules are in the dated slice6 decision in
`docs\DESIGN_DECISIONS.md`. This section supersedes historical deferral notes for design only;
no production reading, insertion, send or clipboard adapter is added.
**Status (2026-11-23):** an offline-only, opt-in, unwired adapter (`UiaDraftAdapter.ccs`, fakes only, `--input-insertion-adapter-probe`) now implements this design; see `docs\DESIGN_DECISIONS.md`. No real provider or live use.

**Smallest pure offline contract: reuse, do not duplicate.** Existing `CommitOrigin`,
`ExternalDraftBinding`, `ExternalDraftRequest`, `ExternalDraftReply`, `IExternalDraftHelper`,
`ExternalDraftContract`, `ICommitTarget` and `ChatCommitSession` already express the transaction.
They remain linked only into Tests. A later authorized external adapter can source-link these
same files into an external project, never the VSIX; no new DTO, interface or fake route is needed
for this design. Existing helper66/commit198/target55/recovery324/clipboard43/surface33 assertions
are historical contract tests, not provider, focus, clipboard or live-delivery proof.

Proposed transaction (not a wired runtime flow):

1. At Start, an external adapter privately captures the complete draft and freezes the request ID,
   owning instance/process identity and existing native session/client/epoch, HWND, prompt identity
   and Start revision into `ExternalDraftBinding`/`CommitRequest`. Use `BridgeCommitMapper` for
   fail-closed metadata mapping; a poll counter or text hash is not an atomic revision authority.
   The existing capture status-pipe session and pill HWND alone cannot establish this binding.
2. Select a proven backend before any mutation: direct ValuePattern read/set, then TextPattern
   read with clipboard paste, then synthetic keys, ranked by reduced clipboard/focus dependencies.
   Unsupported patterns are explicit refusals, not permission to blindly downgrade. Bare SetValue,
   paste and keys have no atomic revision guard and remain `LegacyUiaUnsupported`.
3. On completed transcription, enter the originating `ChatCommitSession` on its serialized
   dispatcher with one frozen active request context. The external `ICommitTarget` adapter maps
   AppendText to `ExternalDraftContract.Append` using that same request ID and Start binding.
   Draft/transcript/read-back content is private external memory, never capture status IPC.
4. Before writing, revalidate exact instance/chat/epoch/HWND/prompt, known trust/idle state,
   unchanged foreground window and focused prompt, complete baseline and Start revision.
   An initially empty draft must still be unchanged; becoming empty after an edit is not permission.
   Never select-all, clear, replace a selection, activate, SetFocus, switch tabs or redirect to another
   prompt. A provider must enforce the guard at the mutation boundary, not only during preflight.
5. Return Inserted only for a correlated, append-only, exact-full-draft read-back acknowledgement
   with an advancing revision. Read-back is baseline plus the precisely chosen append payload,
   with no trimming, lost prefix, duplicate suffix or unaccounted provider transformation. Missing
   or mismatched acknowledgement after an attempt is uncertainty, never a non-mutation failure.
6. Run the existing policy verification and default-off send gate. No send for existing/unknown
   draft content, review-only results, changed focus/origin/revision or uncertain insertion.
   A future Send implementation must additionally enforce the verified post-append state at its
   own action boundary; the policy's last Inspect is not atomic. Attempt once; never retry an
   uncertain append or send, or downgrade to another transport after an attempted mutation.
7. Changed/busy origins retain recovery; switched/gone origins take the existing unreachable
   clipboard/recovery path, never the newly active chat. Use `OriginRecoveryPresenter` and
   `GuardedClipboardAdapter` only through separately authorized implementations. Failed Copy
   retains text; presentation detach does not discard it. A vanished HWND has no reachable Copy
   surface there, and current owner-exit shutdown is not durable recovery storage.

**Implementation admission:** No presently reviewed UIA primitive meets the guarded mutation
boundary by itself. Repeated reads, an observer revision, a local lock and a successful post-write
read do not close user-edit/focus/chat-switch races. Until a provider/helper demonstrates the
missing guarantee, strict automatic insertion refuses without mutation and send stays off.
An explicitly approved best-effort manual experiment would be a distinct capability, not
`RevisionGuardedAppend`; this design does not authorize that weaker behavior.

**Next offline acceptance, when adapter code is authorized:** fake-only capability/read failures;
same-caption/different-instance, same-HWND/different-chat and replaced-prompt refusals; empty,
unchanged nonempty, changed and edit-and-revert drafts; edits/focus changes between inspect and
write; preserved prefix/exact suffix; lost/late/mismatched acknowledgements; no retry/transport
downgrade; send-off/existing-draft/review-only gating and before-send state changes; busy/switched/
closed-window recovery, failed Copy retention and unavailable recovery surface. Real UIA atomicity,
origin/focus and clipboard guarantees need separately approved live evidence, not only fake tests.

Slice6 is documentation-only: no build/test rerun or version bump, no runtime/dependency changes,
and no live UIA/window/chat, clipboard, microphone, insertion/send, launch/install or publishing.

### Phase 5 continuation: insertion/recovery contract foundation (pure, fakes only)

**2026-11-22 production wiring slice 2 (four-part decomposition approved; offline implementation):** shared
recording audit fixes are now user-approved and implemented: compatible/bounded test PID reads, and VoiceRunner
terminal reporting only after WAV cleanup with cleanup-failure override. Independent fresh isolated no-deploy
build and all18 serial routes pass3,868 assertions (backend426/wiring219/runner193); no remaining scoped findings,
forbidden VSIX payloads/references zero. Initial parent timeout did not recur; cause unestablished. Candidate
0.5.11 (BOM-free) not installed here; user reports Exp0.5.10 from HEAD6364e04. AudioPolicy.cs stays untouched.
The following original slice2 audit blockage is historical; both fixes and offline verification are now closed.

Shared RecordingOperation/RecordingHygiene in external Capture serves VoiceRunner and a separate InputController
capture backend. Explicit --capture configuration and exact hardware gate are required; --offline remains
unchanged and VSIX still accepts only Offline capability. Native retirement precedes ownership release and
transcription; Stopped is separate from bounded transcription completion, owned-WAV cleanup precedes terminal
status, and Cancel/owner/disconnect retire the owned engine and WAV. Status-only IPC remains text/audio/path-free.
Parent fake-only backend330, wiring219 and runner193 pass. Independent audit blocked on a PID-marker sharing
race; remaining17 routes unrun. Source review also found VoiceRunner ends its pill request before WAV cleanup;
both fixes await approval. Fresh VSIX payload/reference exclusions pass. Candidate0.5.10 not installed,
current Exp0.5.9 unchanged. Next: acknowledged read-aloud stop and explicitly gated real-backend frontend;
guarded insertion/send and originating-instance recovery follow separately. Four live gates stay blocked and
fresh live approval is required. Earlier slice 1 installation statements below describe its offline closure,
not current installed readiness. No microphone, real engine, clipboard, live chat, installation, stage/commit/push.

**2026-11-22 production wiring slice 1 (code-only authorization):** connect the saved Hold key and gated mic
press/release to the existing coordinator and a separately started offline external endpoint. Debug/Exp plus exact
`VSCOPILOTCHATVOICE_INPUT_OFFLINE=1` is required; disabled-by-default mic becomes explicitly offline only after
endpoint binding and supported chat attachment. Share pure bounded protocol/client source, never a controller,
Capture, NAudio, runner, pill, launcher or model reference/content in the VSIX. Current-user ACL/kernel PID checks,
fresh connection sessions/generations, bounded writes/acknowledgements, native-handle cancellation and explicit
timeouts/disconnects are part of this first slice. The standalone InputController owns status-only fake acknowledgements;
it is not the real capture/transcription backend. VoiceRunner and committed pill-cover files remain untouched.

Acceptance: strict gate/defaults and wire bounds; saved Ctrl side, startup release, repeats, mouse release outside,
offline Esc/focus/capture-loss cancellation, late/duplicate fencing, real external status-only IPC, actual-DLL adapter,
deadline/disconnect cleanup and package exclusion. Independent regression audit follows the isolated build and
serial routes. No Exp installation/restart, microphone, real draft insertion/send, clipboard, staging/commit/push.
Next slices add acknowledged read-aloud stop and real external capture/transcription, then guarded insertion and
originating-instance recovery adapters. All four live-production gates remain blocked pending those and fresh approval.

Observer-only evidence: the user confirmed empty/unchanged draft in Exp 0.5.7; content-free logs prove Left-Ctrl
hold/release/repeats and focus-loss cancellation. Ctrl+Esc opened Start; direct Esc stays offline-test-only, with no
global hook or shortcut suppression added. This partial observer check does not satisfy production/live acceptance.

Slice1 offline closure: independent isolated no-deploy solution build and one serial 14-route sweep pass2,897
assertions (new wiring213); no high-confidence scoped findings. Actual status-only child IPC, compiled extension
adapter, native-handle timeout disposal and all external payload exclusions verified. Candidate0.5.8 remains
uninstalled; native event acceptance and four live-production gates are not completed. No staging/commit/push.

Continuation Parts 1, 2 and 6 and offline Parts 3-5 are implemented and audited; production helper, clipboard and
originating-instance recovery UI wiring remain open. Native atomic insertion is unsupported. The reviewed offline
work is committed locally in `cded787` (no push).
On 2026-11-22 the user authorized offline capture/transcription gesture-lifecycle wiring through an external host
and chose UI Automation text insertion with a revision guard as the fallback. These implementation items are open,
not yet implemented; preserve exact-origin/no-overwrite/no-retry recovery constraints. Capture and transcription
stay outside devenv.exe, with no VSIX reference to Capture/NAudio. No live microphone, real-data clipboard,
insertion/send, deployment or new commit/push is authorized by this offline decision.

- **Saved hold key:** `HoldKey` uses the existing scoped settings store, defaults to Left Ctrl and keeps
  `VSCOPILOTCHATVOICE_GESTURE_LEFT=1` as a launch override. Global/Solution edits save immediately but apply on
	VS restart; Window scope is read-only for this choice. The selector saves only HoldKey without changing inherited
  fields or pending slider edits. Independent short-path no-deploy build/six serial routes pass 1,557 assertions,
  including settings432 with 35 actual-editor checks; source review found no scoped defects. No microphone use.
- **Part 1 target mapping:** `BridgeCommitMapper` maps passive `BridgeTarget` metadata to exact session/client/epoch
  origin and target state. Missing/ambiguous/replaced/read-only/transcript targets fail closed; unknown trust is
  untrusted, unknown responding is busy, and unknown draft emptiness means existing draft (no auto-send).
  Test-exe only; `--input-target-probe` passes 55 assertions; independent Part 1 audit found no findings.
- **Part 2 recovery model:** `ChatCommitSession` owns one `GuardedCommitPolicy` per originating chat because policy
  recovery is not origin-scoped. Wrong-origin requests are refused without adapter calls or recording the id.
  Content-free `CommitNotice`/`RecoveryView` expose Copy/dismiss while text is retained; failed Copy retains text,
  explicit dismissal/owning cancellation releases it, and uncertain insertion warns of duplicate risk.
  New work during recovery is refused; callers must keep the refused text. Copy must be reachable from the
  originating instance UI, not the click-through pill; this UI is deferred. Part 2 audit fixes F1-F4 applied.
- **Part 6 hardening:** Policy/session lazily bind to the first caller so construction on another thread before
  dispatcher handoff is allowed; later cross-thread state calls throw. Unlike ownership/capture driver construction,
  this pure session acquires no thread-bound native resource. `InputGestureCoordinator` remains caller-serialized.
  At 4,096 distinct decided/cancelled ids, new work refuses with SessionLimit; known ids replay/refuse and Copy/dismiss
  remain available. Cancellation reports SessionLimit/Shutdown explicitly. Recovery has no time expiry: no silent
  transcript deletion. Append failure/busy/revision/unreachable statuses guarantee no insertion; throw/null mean
  uncertainty and are never retried. Approved Part 6 F1/F2/F4 fixes and lazy-binding F3 documentation are implemented.
- **Verified checks:** recovery290/target55/commit198/capture-adapter212/foundation203 pass. Initial actual-DLL gesture
  observer failure did not reproduce on the approved fresh no-deploy build/single gesture209 rerun; cause unestablished,
  no gesture behavior changed. Remaining sweep and independent final audit passed all18 probes, self1868/integration320
  (capture250 includes parallel Phase 4b checks), with isolated preferences and deployment disabled. Binary/VSIX isolation,
  docs/dashboard parity checked; all task-owned isolated outputs removed. These are synthetic proofs, not production acceptance.
- **Approved callback fixes:** Final-audit F1/F2 now applied: check shutdown after initial Inspect and unsuccessful
  unreachable copying, returning Refused/Shutdown; successful Copy clears retention only if its request still owns it.
  Fake callbacks prove no append/recovery restoration after inspection/copy shutdown and B's exact text plus busy/uncertain
  recovery view surviving A's successful Copy. Affected probes pass once (commit198/target55/recovery324/foundation203),
	then all18 probes/self1868/integration320 pass one serial sweep. Independent callback closure finds no scoped defects;
  all20 routes pass (6,877 assertions), binary/VSIX isolation and dashboard parity checked. CallbackFixes/CallbackAudit outputs removed.
  Earlier supplemental reproduction tooling failure was not a required-check failure; permanent fakes now exercise both issues.
  Packaged/isolated Reader byte mismatch stays report-only/uninvestigated. No production gesture changes/wiring/staging/commit/push.
- **New offline authorization / Part 3:** Supersedes the earlier Parts 3-5 deferral for pure/fake work only, one work item
  at a time. Test-only `ExternalDraftContract` binds full originating identity to HWND/prompt, fences revision/trust/readiness,
  correlates acknowledgements and requires append-only exact readback plus advancing revision. Native and legacy UIA
  insertion remain unsupported; exceptions preserve uncertainty through the existing recovery policy without retry.
  New `--input-helper-probe` passes 66 assertions; related commit198/target55/recovery324/foundation203/capture-adapter212
  pass serially after an isolated no-deploy build. Independent Part 3 audit pending. Offline guarded clipboard Part 4 and
  originating-instance Copy surface Part 5 are authorized next; production wiring and all live validation remain gated.
- **Part 3 closure / Part 4 active:** Independent build and six serial routes pass 1,058 assertions; no scoped findings;
  all six helper types confined to Tests. Part 4 is an injected fake-backend STA clipboard contract with a revision-guarded
  write and exact acknowledgement, never automatic retry. It does not add a real clipboard implementation or host wiring.
	Isolated no-deploy build/seven serial routes pass clipboard43/helper66/commit198/target55/recovery324/foundation203/
  capture-adapter212. Fake recovery retains text on uncertainty/exception and releases only on confirmed explicit Copy;
  foreign/MTA/reentrant calls refuse before backend work. Independent Part 4 audit pending.
- **Part 4 closure / Part 5:** Independent isolated build/seven probes pass 1,101 assertions, no scoped findings;
  all four clipboard types test-only. Pure OriginRecoveryPresenter binds fake surface identity/HWND to the session and
  displayed recovery id; stale actions cannot Copy/dismiss newer text. Copy callbacks refresh newer recovery, errors surface
  explicitly, detach preserves retention, and native insertion stays unsupported. Future actual UI must provide accessible
  keyboard actions and notice minimum duration; no real UI host is implemented. Isolated no-deploy build/eight serial
  input routes pass 1,134 assertions (surface33). Part 5 independent audit pending; production/live gates remain blocked.
  Part 5 independent audit now passes the build/eight probes (1,134 assertions) and all three surface-type binary/package
  exclusions; no presenter runtime defect found. F1 requests the missing RecoveryPresentation exclusion condition in
  InputSurfaceRegressionTests.Isolation (test-only, under15 minutes/Low Risk). Await explicit approval; final sweep/audit
  remains pending. Parts 3-4 are audited complete offline; production/native/UI/live acceptance is still blocked.
  F1 now explicitly approved and applied as the one additional test-only RecoveryPresentation exclusion condition.
  Affected routes and final serial sweep/audit are active; no production code or wiring change.
  F1 recheck passes the isolated no-deploy build/eight serial input routes (1,134 assertions; surface33 unchanged).
  Final offline Parts3/4/5 closure: independent no-deploy build/one 23-route serial sweep pass 7,019 assertions;
  F1 closed, no scoped findings. All 13 continuation types excluded from Reader/VSIX and packaged binaries; no Capture/
  NAudio references or package entries. Newest docs/checklist/dashboard parity checked. Helper66/clipboard43/surface33;
  baseline counts unchanged. Eight task-owned OutDirs removed. Production/native/UI/lifecycle/live gates remain blocked;
  supervisor commit gates preserved, no staging/commit/push. Packaged/fresh Reader byte mismatch is report-only.
- **Dashboard:** Active Phase 5 work uses `[~]`; user/external blockers use `[!]` plus a short `Blocked:` reason (including
  commit approval). Other open items use `[ ]`, verified completion `[x]`. Regenerate via New-FeatureDashboard.ps1 after
  checklist edits and at task end; never hand-edit Progress
  or derived HTML/Markdown dashboards. Production/live gates remain open.

### Independent Phase 6 captured-history data foundation (0.5.3; unused, bounded review passed)

Under the user's park-and-continue instruction, active Settings/appearance depends on the parked
native/persistence gates; VoiceType reuse depends on permission/hardware; production insert/send
and reply feeds remain unsupported. Advance only the independent speech-free in-memory history
model from section3, not those integrations or full Phase6 acceptance.

- Bind one catalog to immutable instance-lifetime/native-session/client conversation identity,
  not a PID, solution path or arbitrary foreground window. Transport epoch/trust/completion proof
  remains the future verified producer's responsibility; this model creates no capture authority.
- Store caller-supplied completed Detailed and optional Concise blocks as defensive immutable
  values. Reuse existing readability/section-pair validation without retaining WPF documents,
  changing standalone parsing or fabricating Concise. Reject incomplete/malformed/wrong-origin items.
- Stable supplied reply IDs deduplicate only identical payloads; conflicting reuse refuses atomically.
  Distinct IDs with identical text remain distinct. Arrival order stays explicit; no persistent text.
- Bound history at64 replies,1,000,000 retained UTF16 text units,128 blocks per variant and100,000
  text units per block. Capacity rejects without eviction/partial mutation; never silently drop.
- Previous/Next/Latest are explicit catalog selection only. Arrivals do not force an older selection
  to jump. Retain a manual-browsing/new-arrival indicator until explicit Latest. Do not activate
  Speaker, auto-play, queue policies, toolbar/view or delivery; those need separate integration.
- Verify linked/actual-DLL immutable snapshots, identity/dedup/conflicts/pairs/capacity boundaries,
  independent same-solution instance models, navigation and clear/disposal. Add one existing-harness
  route, preserve all twelve current routes, then independent bounded review. No new test framework,
  models, recording, source copying, installation or push. This is an unused data foundation only.

Implemented0.5.3 with CapturedReplyCatalog/immutable values plus an internal ReaderBlockValidation
helper preserving old Reader behavior. Catalog/helper link into VSIX/Tests; only helper links into Reader.
Production-only IDs/body/non-step-number restrictions do not change legacy parsing/permissiveness.
Capture validates caller origin/completion, copies/validates both variants, matches section IDs, then
returns Added/Duplicate/ConflictingReplyId/CapacityExceeded atomically. Metadata is nullable/max1024;
IDs/anchors max128, client IDs max256 through the existing BridgeProtocol check. Text budget counts
raw Text.Length across both variants, including markup/whitespace, excluding separately bounded metadata.
Arrivals never move existing selection; Previous/Next mark manual even at bounds; only Latest clears
manual/new-arrival flags. Future consumers must surface enum refusals; none currently exists.

Build/package and parent IDE build pass. History651 (318linked/319actual-DLL/14legacy) and retained
eleven unaffected routes pass; settings fails its existing child File.Replace/VerifyProcesses270, without
retry/fix. Independent once-baseline651/source comparison found no significant issue or legacy order/
message/format/offset change. No review fixture/process was created. This is bounded data review only,
not epoch/trust/native completion, feed, queue policy, Speaker, Exp/audio or fullPhase6 acceptance.

**Reply identity design note (PoC 1 findings, 2026-11-21; design input only, not implemented in the
extension).** `scripts\agent\Read-ChatRepliesUia.ps1` and `Wait-ChatReplyUia.ps1` are read-only UIA
helpers proved on Exp; Phase 6 may reuse their findings, not their code path as a production feed.

- Observed identity inputs: the transcript exposes no stable reply id. A reply is the last assistant turn
  (headed `GitHub Copilot`) up to its completion footer; it can hold several bodies and tool items. Identity
  is therefore content-derived: SHA-256 of the joined body text, plus the conversation identity from Phase 1
  and the turn ordinal seen in that tree window.
- Completion rule: footer present (`PART_LikeButton`, or the cost/model footer text when the Like button is
  absent), Send visible with Cancel offscreen, no later turn, and the same hash on two consecutive polls.
  Never speak a partial stream (one live poll showed a short partial body as Complete while idle, so settle
  across several polls and do not trust a single observation); a pending approval keeps the chat busy, so it blocks delivery rather than
  completing it.
- Duplicates: an identical-text reply (for example `Done`) matches the previous hash, so a hash alone cannot
  prove novelty. Accept it only when the chat was seen busy or a newer turn appeared since the baseline.
  Deduplicate deliveries on (conversation, hash, turn ordinal), not hash alone.
- Limits to carry into Phase 6: the tree is virtualized, so turn ordinals and `MessageCount` shift between
  calls and old replies cannot be enumerated (matches "do not imply access to uncaptured old messages");
  cancelled replies, Deny outcomes, a second chat and very long transcripts are not yet observed; one Exp
  build only; UIA polling is an observation fallback, not the "verified explicit bridge/feed" this phase
  requires. Report honest capability status when only this fallback is available.
- Concise/Detailed variants are not derivable from the transcript; they still have to be supplied by the
  explicit delivery path. The observer never fabricates them.

For every meaningful phase: build only affected projects initially, run the smallest existing
regression route covering it, then have an independent regression audit. Surface findings and
obtain approval for audit fixes; do not silently apply them. Escalate to full suites where shared
behavior changes and at integration milestones. Add harness routes/tests as needed, not a new
framework by default. New-runtime tests need native validation rather than net48-only proxies.
Run the relevant final suite once after the phase's last edit; do not claim manual runtime gates
from synthetic tests alone. Update README and affected design/flow documentation with each part.

## 7. Required negative-scenario matrix

- Missing/invalid/incompatible/unreadable engine or model; empty folder with/without an external
  selection; model/device removed while active; insufficient memory/disk; corrupted settings.
- Permission/device failure, silence, clipping, short press, startup-stop race, release outside
  and out/back, repeated key/click events, simultaneous starts, Ctrl shortcuts, Esc while held
  and during transcription/commit, and results arriving after cancellation.
- Chat recreation/close/switch, draft edits, busy-state changes, insertion verification failure,
  uncertain submission, clipboard contention/failure, incomplete/duplicate/out-of-order replies.
- Sleep/lock/minimize/focus/capture loss; graceful shutdown and worker/backend crash/restart;
  stale recording ownership; multiple VS instances and two instances of the same solution.
- Speech queue changes, manual older-reply browsing, missing Concise, unavailable voice, audio
  output failure and late progress callbacks after seeking, cancellation or reply replacement.
- Temp audio is removed after completion/cancellation and safely scoped crash leftovers cleaned
  on restart. Never log transcripts/audio or ship personal settings, captured replies or models.
  Report cleanup failures without masking the original failure; retain recovery text only in
  the originating session, and clear it explicitly on cancellation/shutdown.
- Preserve the baseline standalone reader and 62-check toolbar route. Existing intermittent
  preference-persistence failure and unapplied glyph-assertion finding remain tracked separately;
  do not call them resolved or silently include their fixes in this work.

## Completion and approval

The deliverable is working behavior verified in Exp, not just builds or disabled controls.
Keep automatic deployment disabled. No main-instance installation, commit or push without
explicit user approval. Bounded PoC 1/2 proofs are accepted with their documented limitations;
PoC 3's fake-capture proof is accepted with release-side adaptation. Physical Right Ctrl and early
native down delivery remain unproved. This is not approval for
production migration, actual microphone work or proceeding past an unresolved required capability.
