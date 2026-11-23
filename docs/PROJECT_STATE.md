# Project state

Updated: 2026-11-23. Working baseline HEAD531fb0f (f21ad8d insertion/paste provider and supervisor live-smoke notes); Phase6 slice B committed26cc32f. Slice C changes are uncommitted/unstaged. Pre-existing graph/instruction/speech artifacts are preserved.

## Current focus: Phase5 slice C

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
- Phase6 policies/adapters remain default-off; native completed-reply feed and actual speech entry binding await separate work. Reader packaging equivalence to isolated output is not newly claimed.
- No new live test is authorized by this offline slice. Await separate supervisor validation/approval.
