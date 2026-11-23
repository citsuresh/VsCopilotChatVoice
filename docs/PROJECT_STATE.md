# Project state

Updated: 2026-11-23. Working baseline HEADd3d8cde; prior slice C is committed. Phase6 slice D changes are uncommitted/unstaged. Pre-existing graph/instruction/speech artifacts are preserved.

## Current focus: Phase6 slice D

- Exact-opt-in external Reader factory now binds the existing delivery/runtime/driver to injected entry operations. No default CLI/startup activation, concrete native source, toolbar change, automatic reopen or live subscription.
- Native-event subscription abstraction validates/defensively snapshots replies, marshals bounded delivery onto the owning dispatcher, retains synchronous replay, fences origin/disposal and surfaces refusals/faults. Source authority remains injected and unverified live.
- Existing Reader Start/Pause/Resume/Stop and actual speech-state acknowledgements reuse generation fencing, completion/failure and heartbeat deadlines. Remembered Concise/Detailed and paused current-reply section switching are preserved; no past replay on Speaker On. Capture/read-aloud signals remain injectable only.
- Close detaches after acknowledged Stop or actual external speech disposal, retaining timeout/failure reasons. Isolated VSIX packaging now selects the fresh OutDir Reader payload instead of stale default-bin output; manifest version unchanged.
- Approved audit fix restores visible Detailed preference-read fallback for corruption/IO/access-denied without modifying saved bytes; unexpected/notice failures propagate. One final51-route serial sweep passes14,037 assertions: reader-reply-binding56, native-reply-subscription25, existing driver107; all prior routes pass. Fresh isolated Rebuild passes with zero new warnings; exact four-file runtime payload/hash/reference checks and BOM-free manifest60/80/97 pass, version0.5.16 unchanged. Independent focused audit recheck reports no significant issues. README contains the full measured counts; no live action was performed.
- Changed: shared ReaderReplyBinding/NativeReplySubscription and coupled driver close; external Reader entry/project; VSIX payload path only; fake tests/project/dispatcher; sweep registration; README/checklist/dashboard/summary/flows/decisions/state/script index. Graphs/instructions and protected capture/insertion/recovery/pill/audio sources remain untouched.

## Previous completed focus: Phase5 slice C

- External InputController capture-to-insertion production composition implemented offline, default off. Exact INPUT_INSERT=1 plus INPUT_CAPTURE=1; unchanged offline CLI never creates it. Capture still independently needs hardware approval/gate. Existing Debug/Exp metadata bridge must already be enabled; missing/ambiguous origin resolves to recovery, never fabricated insertion.
- Freeze owner/HWND, sole peer-verified metadata chat/epoch/native revision and the provider's input binding before recording. After transcription/WAV cleanup, recheck metadata and frozen input, focus only an already-bound element through injected guards, run the existing AcceptBestEffortGuard empty-draft writer, read back exactly, never Send or retry insertion.
- Cancellation remains effective through metadata/focus/provider preflight; first mutation atomically admits the request. Earlier Cancel prevents publication/insertion; later Cancel is honestly Ignored. Independent audit identified and corrected premature terminal sealing; new preflight/clipboard-snapshot/late-admission race fakes pass.
- Refusals retain transcripts in unchanged commit/recovery contracts. Standalone external non-activating Copy/Dismiss form, guarded persistent manual Copy, failed Copy retains, failed surface preserves text for a presentation-only retry, pending recovery refuses another recording. Controller exit releases memory; no crash persistence.
- Final verification: fresh no-deploy isolated solution Rebuild and standalone InsertSmoke restore/Rebuild pass, zero new warnings (known toolbar VSTHRD010:55 only). One full49-route serial sweep passes13,937 assertions: coordinator301, provider2002, paste363, adapter563, backend426; every prior route passes. Independent targeted recheck confirms both reported cancellation issues resolved. VSIX exclusions and packaged DLL equality pass. InsertSmoke was compiled only, never launched.
- Modified: controller server/Program/project, provider focus/admission/partial native element, separated InsertionRuntime and pure focus port; InsertSmoke/test source includes, fake probe/dispatcher/isolation checks, serial runner and README/checklist/dashboard/CODE_SUMMARY/KEY_FLOWS/DESIGN_DECISIONS/state/script index.
- Protected CapturePill/PillHost/AudioPolicy/Reader/VSIX packaging and version0.5.16 unchanged. No live UIA/mic/clipboard/chat, VS/Exp launch, installation, Send, staging, commit or push.

## Remaining risks and next acceptance

- Native atomic insertion is unsupported. Best-effort UIA cannot close focus/edit races; an uncertain paste may leave text in the draft or clipboard and is never retried.
- Metadata has no explicit HWND-to-chat map: sole supported target plus unique verified input is a conservative assumption; exact-origin controller acceptance remains unverified live. The old supervisor smoke proved only one standalone paste on Exp.
- Real recovery-window keyboard reachability and originating-instance association remain unverified. Missing metadata recovers but cannot insert. Send stays absent/off; checklist117/119 remain partial.
- Phase6 policies/adapters and new external Reader/native-source seams remain default-off. Authoritative native reply delivery, real speech/capture integration, automatic reopen and live version correlation still await supervisor acceptance.
- No new live test is authorized by this offline slice. Await separate supervisor validation/approval.
