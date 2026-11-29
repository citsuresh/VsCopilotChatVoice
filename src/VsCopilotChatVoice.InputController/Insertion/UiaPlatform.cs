#nullable enable
using System;
using System.Collections.Generic;
using VsCopilotChatVoice.InputController;

namespace VsCopilotChatVoice.Gestures;

// The thin UI Automation layer behind the real provider (UiaChatProvider). Everything that touches the managed UI Automation client,
// Win32 or processes sits behind these small interfaces so the provider logic is tested only against fakes. The one real
// implementation (UiaRealPlatform.cs) is compiled only into the external controller and opt-in smoke executable,
// never into the Reader, VSIX or regression test executable.
//
// Deliberately absent from every interface: Invoke, click, focus, activate, select and window management. The Send button can
// be found and described but never pressed, and nothing here can take focus. The only effect interfaces besides the element's
// ValuePattern write are the opt-in paste services at the end of this file: a clipboard that saves and restores bounded formats,
// and a key sender whose chords are limited to Ctrl+V, Ctrl+A and Delete (never Enter, so Send can never be pressed).

internal enum UiaProviderRefusal
{
    None, NotSupported, WorkerTimeout, WorkerFaulted, WorkerDisposed, WorkerBusy, WindowGone, OwnerPidMismatch,
    OwnerProcessChanged, ElementNotFound, ElementAmbiguous, ElementStale, ElementChanged, ElementHidden, HostMismatch,
    PasswordField, NotEnabled, ReadOnly, NotFocused, ForegroundChanged, NoReadablePattern, ReadFailed, TextIncomplete,
    BaselineChanged, RevisionChanged, ChatStateUnknown, ChatBusy, IdentityMismatch, WriteFailed, ReadBackFailed,
    DraftNotEmpty, PayloadInvalid, ClipboardUnsupportedFormats, ClipboardBusy, ClipboardFailed, KeySendFailed, Cancelled,
    // The chat does not show exactly one enabled, invokable Send button (and no Stop/Cancel button) to press.
    SendButtonUnavailable,
    // Appending to an existing draft needs the caret at the very end with nothing selected, or the paste would land mid-text.
    CaretNotAtEnd
}

// Content-free by construction: the message never carries draft or transcript text.
internal sealed class UiaProviderException : Exception
{
    internal UiaProviderException(UiaProviderRefusal reason, bool operationMayHaveRun = false)
        : base("UI Automation provider refusal: " + reason)
    {
        Reason = reason;
        OperationMayHaveRun = operationMayHaveRun;
    }

    internal UiaProviderRefusal Reason { get; }
    // True when a timed-out job had already started and so may still complete (and mutate) on the hung worker thread.
    internal bool OperationMayHaveRun { get; }
}

// Thrown by an element for any access to an element that no longer exists (a replaced or collapsed UI).
internal sealed class UiaElementStaleException : Exception
{
    internal UiaElementStaleException() : base("The UI Automation element is no longer available.") { }
}

internal interface IUiaDesktop
{
    // false when the handle is not a live window.
    bool TryGetWindowOwner(IntPtr window, out int processId);
    // false when the process is gone or its start time cannot be read; pairs a pid with its lifetime.
    bool TryGetProcessStartTicks(int processId, out long startTicks);
    IntPtr ForegroundWindow();
}

internal struct UiaTextRead
{
    internal UiaTextRead(string? text, bool complete)
    {
        Text = text;
        Complete = complete;
    }

    internal string? Text { get; }
    // false when the text pattern could not return the whole document within the requested bound.
    internal bool Complete { get; }
}

internal struct UiaCaretRead
{
    internal UiaCaretRead(bool? atEnd, bool? hasSelection)
    {
        AtEnd = atEnd;
        HasSelection = hasSelection;
    }

    internal bool? AtEnd { get; }
    internal bool? HasSelection { get; }
}

// One UI Automation element. Any member may throw UiaElementStaleException (or any other exception), which the provider
// treats as a stale element and refuses; it never re-resolves silently.
internal interface IUiaElement
{
    // Stable for the lifetime of the element; a replaced element gets another key.
    string RuntimeKey { get; }
    string Name { get; }
    string AutomationId { get; }
    string ClassName { get; }
    // AutomationId of the parent element, or null when there is none.
    string? ParentAutomationId { get; }
    bool IsOffscreen { get; }
    bool IsEnabled { get; }
    bool HasKeyboardFocus { get; }
    bool IsPassword { get; }
    bool SupportsValue { get; }
    bool SupportsText { get; }
    // Capability description only; no member can invoke it.
    bool SupportsInvoke { get; }
    // null = unknown or no value pattern.
    bool? ValueIsReadOnly { get; }
    // Text pattern document range read-only attribute; null = the control does not say (reported, never assumed known).
    bool? TextIsReadOnly { get; }
    string? ReadValue();
    UiaTextRead ReadText(int maxCharacters);
    UiaCaretRead ReadCaret();
    // Replaces the complete value (ValuePattern.SetValue). Called only by the guarded ValuePattern writer.
    void SetValue(string value);
}

// The only action a chat button exposes: press it once. Implemented solely by the real binding in its own source-scanned file
// (never by IUiaElement itself) and used solely by the provider's guarded send, which is default-off and never used for Steer or Stop.
internal interface IUiaSendButton
{
    void Invoke();
}

internal sealed class UiaTreeFind
{
    internal UiaTreeFind(IReadOnlyList<IUiaElement> inputs, IReadOnlyList<IUiaElement> buttons)
    {
        Inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
        Buttons = buttons ?? throw new ArgumentNullException(nameof(buttons));
    }

    // Edit controls with exactly the requested name.
    internal IReadOnlyList<IUiaElement> Inputs { get; }
    // Button controls whose name is one of the requested names.
    internal IReadOnlyList<IUiaElement> Buttons { get; }
}

internal interface IUiaTree
{
    // One bounded search of the window's descendants. Reads only; never changes the UI.
    UiaTreeFind Find(IntPtr window, string inputName, IReadOnlyList<string> buttonNames);
}

// A tree that can answer later reads of an already identified prompt box from just its chat panel, which is much cheaper than searching the
// whole window. Used only after the prompt box has been bound by a full Find; it falls back to a full Find whenever it has no usable panel.
internal interface IUiaScopedTree : IUiaTree
{
    UiaTreeFind FindScoped(IntPtr window, string inputName, IReadOnlyList<string> buttonNames);
}

// ---- Opt-in clipboard paste support -------------------------------------------------------------------------
// The real implementations exist only in UiaRealInput.cs (external controller and smoke executable). The provider uses them for the
// TextPatternClipboard mechanism only when UiaPasteServices is supplied at Attach; without it that mechanism refuses NotSupported.

internal enum UiaClipboardSaveStatus { Saved, UnsupportedFormats, Busy, Failed }

// A private, opaque copy of what the clipboard held so it can be put back. Never logged, reported or serialized.
internal sealed class UiaClipboardSnapshot
{
    internal UiaClipboardSnapshot(string? text) => Text = text;
    private UiaClipboardSnapshot(ClipboardSnapshot native, bool nativePayload) => Native = native;
    internal static UiaClipboardSnapshot FromNative(ClipboardSnapshot native) =>
        new UiaClipboardSnapshot(native ?? throw new ArgumentNullException(nameof(native)), true);
    internal ClipboardSnapshot? Native { get; }

    // String-only seam retained for fakes; native snapshots carry typed formats, not reconstructed text.
    internal string? Text { get; }
}

internal sealed class UiaClipboardSave
{
    internal UiaClipboardSave(UiaClipboardSaveStatus status, UiaClipboardSnapshot? snapshot)
    {
        if (status == UiaClipboardSaveStatus.Saved && snapshot == null) throw new ArgumentException("A saved clipboard needs a snapshot.", nameof(snapshot));
        Status = status;
        Snapshot = snapshot;
    }

    internal UiaClipboardSaveStatus Status { get; }
    internal UiaClipboardSnapshot? Snapshot { get; }
}

// Extends the existing ICommitClipboard (TrySetText: true only when the text is known to be on the clipboard). Save must refuse
// (UnsupportedFormats) whenever it cannot restore every format faithfully, and Restore must put the snapshot back only when
// nothing else has changed the clipboard since TrySetText, returning true only after a verified restore.
internal interface IUiaPasteClipboard : ICommitClipboard
{
    UiaClipboardSave Save();
    bool Restore(UiaClipboardSnapshot snapshot);
}

// The only key chords this layer can ever send. There is deliberately no Enter, so Send cannot be pressed.
// CaretToEnd (Ctrl+End) only moves the caret to the end of the draft and clears a selection; it changes no text.
internal enum UiaKeyChord { Paste = 1, SelectAll = 2, Delete = 3, CaretToEnd = 4 }

// NotSent: nothing reached the keyboard queue. Uncertain: some or all of it may have been delivered.
internal enum UiaKeySendResult { NotSent, Sent, Uncertain }

internal interface IUiaKeySender
{
    // The implementation re-checks that expectedForeground is still the foreground window immediately before sending.
    UiaKeySendResult Send(UiaKeyChord chord, IntPtr expectedForeground);
}

// Fallback for when the clipboard cannot be saved and restored faithfully (for example it holds an image or another private
// format): the text is typed as Unicode characters instead of pasted, so the clipboard is never touched. It can type text only:
// control characters (Enter, Tab, line breaks) are refused, so it cannot press Send or move focus. Like the chord sender it
// re-checks that expectedForeground is still the foreground window, and that no modifier is held, before every chunk.
// NotSent: nothing reached the keyboard queue. Uncertain: part or all of it may have been delivered.
internal interface IUiaTextTyper
{
    UiaKeySendResult Type(string text, IntPtr expectedForeground);
}

internal static class UiaTextTyping
{
    internal const int MaximumCharacters = 1000;

    // True when every character is ordinary text: no controls (including line breaks), no unpaired surrogates, at most 1000 chars.
    internal static bool IsTypeable(string? text)
    {
        if (string.IsNullOrEmpty(text) || text!.Length > MaximumCharacters) return false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c < 0x20 || (c >= 0x7F && c <= 0x9F)) return false;
            if (char.IsHighSurrogate(c)) { if (i + 1 >= text.Length || !char.IsLowSurrogate(text[i + 1])) return false; i++; }
            else if (char.IsLowSurrogate(c)) return false;
        }
        return true;
    }
}

internal sealed class UiaPasteServices
{
    internal UiaPasteServices(IUiaPasteClipboard clipboard, IUiaKeySender keys, bool persistentClipboardRecovery = false,
        int verifyAttempts = 10, TimeSpan? verifyInterval = null, Action<TimeSpan>? sleep = null, IUiaTextTyper? typer = null)
    {
        Typer = typer;
        if (verifyAttempts < 1 || verifyAttempts > 40) throw new ArgumentOutOfRangeException(nameof(verifyAttempts));
        TimeSpan interval = verifyInterval ?? TimeSpan.FromMilliseconds(50);
        if (interval < TimeSpan.Zero || interval > TimeSpan.FromMilliseconds(250)) throw new ArgumentOutOfRangeException(nameof(verifyInterval));
        PasteClipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        Keys = keys ?? throw new ArgumentNullException(nameof(keys));
        PersistentClipboardRecovery = persistentClipboardRecovery;
        VerifyAttempts = verifyAttempts;
        VerifyInterval = interval;
        Sleep = sleep ?? System.Threading.Thread.Sleep;
    }

    internal IUiaPasteClipboard PasteClipboard { get; }
    internal IUiaKeySender Keys { get; }
    // Optional typing fallback for a clipboard that cannot be saved; null keeps the old behaviour (refuse, text goes to recovery).
    internal IUiaTextTyper? Typer { get; }
    // true = leave the pasted text on the clipboard as the recovery copy instead of restoring the previous contents.
    internal bool PersistentClipboardRecovery { get; }
    // Bounded polling of the draft after the paste chord, inside the same worker job.
    internal int VerifyAttempts { get; }
    internal TimeSpan VerifyInterval { get; }
    internal Action<TimeSpan> Sleep { get; }
}
