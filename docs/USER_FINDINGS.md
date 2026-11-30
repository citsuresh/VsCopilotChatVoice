# User findings and suggestions

Things the user noticed or suggested while testing. They are written down here and are NOT fixed until the user says so. Each entry says what was
seen, what is expected, and a starting point in the code (not a diagnosis). Newest last. Status values: Noted (waiting for the user's go-ahead),
In progress, Fixed (with the version).

## 1. Pill colour shows empty in Settings (2026-11-29, seen in 0.5.98)

- **Status:** Implemented and installed in Exp 0.5.99. The box shows the effective colour with italic inherited styling and a contrast-aware preview;
  leaving it unchanged saves nothing. User confirmed the colour picker; inherited-colour visual acceptance was not separately reported.
- Pre-commit 0.5.100 also fixes clearing an existing saved override immediately before focus leaves the textbox. Actual-DLL regression passes;
  that follow-up is not installed or live-accepted.
- **Seen:** In Settings > the pill colour box ("Pill colour (#RRGGBB)") is empty.
- **Expected:** It shows the colour currently in use (the effective colour, as the other settings show their inherited value), not a blank box.
- **Starting point:** `src\VsCopilotChatVoice.VisualStudio\SettingsView.cs`. The box is `pillColor` (a `TextBox`); `ApplyOverrideControls` fills it with
  `selected.PillColor ?? ""` (the value set at the chosen scope only), so an unset colour shows blank. Other fields in the same method fall back to the
  inherited value (`inheritedValues.…`). The tooltip says "Leave blank for the default colour", so the blank is by design today; the change is to show
  the effective colour (for example as the box's text or a dimmed placeholder) while still saving "unset" when it is left alone.
- **To check when fixing:** the settings probe covers this page (`--settings-probe`). Only the pill transparency has a stored default constant
  (`VoiceOverrides.DefaultPillTransparency`); no default colour value was found in the code, so the colour the pill really uses when this is blank
  (most likely derived from the Visual Studio theme) has to be located first.

## 2. Recovery window: a third button to try inserting again (2026-11-30, suggested on 0.5.98)

- **Status:** Implemented and installed in Exp 0.5.99; live retry/focus/keyboard acceptance is pending. Visual Studio MSBuild and focused offline regression
  checks pass. The original chat identity and draft revision remain pinned; retry never sends, a failed retry keeps the original transcript/window,
  and an uncertain insertion disables further retries while preserving Copy/Dismiss.
- **Seen / wanted:** The recovery window (shown when the dictated text could not be inserted) has two buttons, Copy and Dismiss transcript. The user wants
  a third, "Try again", that attempts the insertion once more with the kept transcript.
- **Starting point:** `src\Shared\OriginRecoveryPresenter.cs` builds the window's actions (labels such as `DismissLabel`; actions run through
  `Execute(displayed, copy)` and `ChatCommitSession.Copy()` / `Dismiss()` in `src\Shared\ChatCommitSession.cs`). The insertion path to call again is
  `InsertionCoordinator.Complete` / `CaptureInsertionHost.CompleteAsync` in `src\VsCopilotChatVoice.InputController\InsertionRuntime\`; the
  controller keeps the transcript while recovery is pending (`HasPendingWorkAsync`).
- **Points to settle first:** (1) a retry must run all the usual guards again (right window, chat input focus, draft unchanged) and may bring Visual
  Studio forward; (2) what a retry does if the draft changed meanwhile; (3) the retained text must stay until the retry succeeds, so a failed retry
  returns to the same recovery window; (4) keyboard access and the accessible name of the new button.
