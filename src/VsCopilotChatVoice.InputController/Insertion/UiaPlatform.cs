#nullable enable
using System;
using System.Collections.Generic;

namespace VsCopilotChatVoice.Gestures;

// The thin UI Automation layer behind the real provider (UiaChatProvider). Everything that touches the managed UI Automation client,
// Win32 or processes sits behind these small interfaces so the provider logic is tested only against fakes. The one real
// implementation (UiaRealPlatform.cs) is compiled only into the opt-in smoke executable, never into the controller, the
// VSIX or the regression test executable.
//
// Deliberately absent from every interface: Invoke, click, focus, activate, select, clipboard, key input and window
// management. The Send button can be found and described but never pressed, and nothing here can take focus.

internal enum UiaProviderRefusal
{
    None, NotSupported, WorkerTimeout, WorkerFaulted, WorkerDisposed, WorkerBusy, WindowGone, OwnerPidMismatch,
    OwnerProcessChanged, ElementNotFound, ElementAmbiguous, ElementStale, ElementChanged, ElementHidden, HostMismatch,
    PasswordField, NotEnabled, ReadOnly, NotFocused, ForegroundChanged, NoReadablePattern, ReadFailed, TextIncomplete,
    BaselineChanged, RevisionChanged, ChatStateUnknown, ChatBusy, IdentityMismatch, WriteFailed, ReadBackFailed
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
