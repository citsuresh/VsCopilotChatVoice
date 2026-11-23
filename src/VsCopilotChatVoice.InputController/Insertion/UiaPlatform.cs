#nullable enable
using System;
using System.Collections.Generic;

namespace VsCopilotChatVoice.Gestures;

// The thin UI Automation layer behind the real provider (UiaChatProvider). Everything that touches the managed UI Automation client,
// Win32 or processes sits behind these small interfaces so the provider logic is tested only against fakes. The one real
// implementation (UiaRealPlatform.cs) is compiled only into the external controller and opt-in smoke executable,
// never into the Reader, VSIX or regression test executable.
//
// Deliberately absent from every interface: Invoke, click, focus, activate, select and window management. The Send button can
// be found and described but never pressed, and nothing here can take focus. The only effect interfaces besides the element's
// ValuePattern write are the opt-in paste services at the end of this file: a clipboard that saves and restores plain text,
// and a key sender whose chords are limited to Ctrl+V, Ctrl+A and Delete (never Enter, so Send can never be pressed).

internal enum UiaProviderRefusal
{
    None, NotSupported, WorkerTimeout, WorkerFaulted, WorkerDisposed, WorkerBusy, WindowGone, OwnerPidMismatch,
    OwnerProcessChanged, ElementNotFound, ElementAmbiguous, ElementStale, ElementChanged, ElementHidden, HostMismatch,
    PasswordField, NotEnabled, ReadOnly, NotFocused, ForegroundChanged, NoReadablePattern, ReadFailed, TextIncomplete,
    BaselineChanged, RevisionChanged, ChatStateUnknown, ChatBusy, IdentityMismatch, WriteFailed, ReadBackFailed,
    DraftNotEmpty, PayloadInvalid, ClipboardUnsupportedFormats, ClipboardBusy, ClipboardFailed, KeySendFailed, Cancelled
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

// ---- Opt-in clipboard paste support -------------------------------------------------------------------------
// The real implementations exist only in UiaRealInput.cs (external controller and smoke executable). The provider uses them for the
// TextPatternClipboard mechanism only when UiaPasteServices is supplied at Attach; without it that mechanism refuses NotSupported.

internal enum UiaClipboardSaveStatus { Saved, UnsupportedFormats, Busy, Failed }

// A private, opaque copy of what the clipboard held so it can be put back. Never logged, reported or serialized.
internal sealed class UiaClipboardSnapshot
{
    internal UiaClipboardSnapshot(string? text) => Text = text;

    // null = the clipboard was empty.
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
internal enum UiaKeyChord { Paste = 1, SelectAll = 2, Delete = 3 }

// NotSent: nothing reached the keyboard queue. Uncertain: some or all of it may have been delivered.
internal enum UiaKeySendResult { NotSent, Sent, Uncertain }

internal interface IUiaKeySender
{
    // The implementation re-checks that expectedForeground is still the foreground window immediately before sending.
    UiaKeySendResult Send(UiaKeyChord chord, IntPtr expectedForeground);
}

internal sealed class UiaPasteServices
{
    internal UiaPasteServices(IUiaPasteClipboard clipboard, IUiaKeySender keys, bool persistentClipboardRecovery = false,
        int verifyAttempts = 10, TimeSpan? verifyInterval = null, Action<TimeSpan>? sleep = null)
    {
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
    // true = leave the pasted text on the clipboard as the recovery copy instead of restoring the previous contents.
    internal bool PersistentClipboardRecovery { get; }
    // Bounded polling of the draft after the paste chord, inside the same worker job.
    internal int VerifyAttempts { get; }
    internal TimeSpan VerifyInterval { get; }
    internal Action<TimeSpan> Sleep { get; }
}
