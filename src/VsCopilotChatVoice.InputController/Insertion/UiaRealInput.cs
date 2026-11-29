#nullable enable
using System;
using System.Runtime.InteropServices;
using VsCopilotChatVoice.InputController;

namespace VsCopilotChatVoice.Gestures;

// The real clipboard and keyboard bindings behind the TextPatternClipboard mechanism. Compiled ONLY into the opt-in smoke
// executable and external controller; never referenced by the VSIX or the regression test
// executable, and never run by the offline probes (the probe only source-scans this file).
//
// Clipboard: bounded native snapshots preserve reconstructable bitmap and byte-based formats in memory. The shared backend
// fences every write/restore by exact sequence and owner; private/unreconstructable formats still refuse before mutation.
// Keys: exactly three fixed chords (Ctrl+V, Ctrl+A, Delete). There is no submit key and no free-form key API, so Send cannot be
// pressed. It never focuses or activates a window: it refuses unless the expected window is already the foreground window,
// and refuses while the user is physically holding a modifier.

internal sealed class UiaRealClipboard : IUiaPasteClipboard, IDisposable
{
    private NativeRecoveryClipboard? port;
    private RecoveryPasteClipboard? backend;
    private bool disposed;
    private readonly Action<string>? report;
    internal UiaRealClipboard(Action<string>? report = null) => this.report = report;
    private RecoveryPasteClipboard Backend
    {
        get
        {
            if (disposed) throw new ObjectDisposedException(nameof(UiaRealClipboard));
            return backend ??= new RecoveryPasteClipboard(port ??= new NativeRecoveryClipboard());
        }
    }
    public UiaClipboardSave Save()
    {
        UiaClipboardSave saved = Backend.Save();
        if (report != null) report("insertion-clipboard-save:" + Backend.LastReason);
        return saved;
    }
    public bool TrySetText(string text)
    {
        bool written = Backend.TrySetText(text);
        if (report != null) report("insertion-clipboard-write:" + Backend.LastReason);
        return written;
    }
    public bool Restore(UiaClipboardSnapshot snapshot)
    {
        bool restored = Backend.Restore(snapshot);
        if (report != null) report("insertion-clipboard-restore:" + Backend.LastReason);
        return restored;
    }
    public void Dispose()
    {
        if (disposed) return;
        port?.Dispose();
        port = null; backend = null; disposed = true;
    }
}

internal sealed class UiaRealKeySender : IUiaKeySender, IUiaTextTyper
{
    private const ushort VkControl = 0x11;
    private const ushort VkV = 0x56;
    private const ushort VkA = 0x41;
    private const ushort VkDelete = 0x2E;
    private const ushort VkEnd = 0x23;
    private const uint InputKeyboard = 1;
    private const uint KeyUp = 0x0002;
    private const uint KeyExtended = 0x0001;
    private const uint KeyUnicode = 0x0004;
    private const int TypeChunkCharacters = 16;

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int virtualKey);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Key;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public IntPtr Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X;
        public int Y;
        public uint Data;
        public uint Flags;
        public uint Time;
        public IntPtr Extra;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    public UiaKeySendResult Send(UiaKeyChord chord, IntPtr expectedForeground)
    {
        Input[] sequence;
        switch (chord)
        {
            case UiaKeyChord.Paste: sequence = Chord(VkControl, VkV); break;
            case UiaKeyChord.SelectAll: sequence = Chord(VkControl, VkA); break;
            case UiaKeyChord.Delete: sequence = new[] { Key(VkDelete, false), Key(VkDelete, true) }; break;
            // End is a navigation key, so it is sent with the extended-key flag (otherwise it can act as numpad 1).
            case UiaKeyChord.CaretToEnd: sequence = new[] { Key(VkControl, false), Key(VkEnd, false, true), Key(VkEnd, true, true), Key(VkControl, true) }; break;
            default: return UiaKeySendResult.NotSent;
        }
        if (expectedForeground == IntPtr.Zero || GetForegroundWindow() != expectedForeground) return UiaKeySendResult.NotSent;
        // A modifier the user is physically holding would turn the chord into a different command.
        foreach (int modifier in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C })
            if ((GetAsyncKeyState(modifier) & 0x8000) != 0) return UiaKeySendResult.NotSent;

        uint sent = SendInput((uint)sequence.Length, sequence, Marshal.SizeOf(typeof(Input)));
        if (sent == sequence.Length) return UiaKeySendResult.Sent;
        if (sent == 0) return UiaKeySendResult.NotSent;
        // Part of the chord went out: release Ctrl so it cannot stay held, and report the uncertainty.
        SendInput(1, new[] { Key(VkControl, true) }, Marshal.SizeOf(typeof(Input)));
        return UiaKeySendResult.Uncertain;
    }

    // Text typing fallback (used only when the clipboard cannot be saved). Plain text goes out as Unicode key events, never as a
    // virtual key, so it cannot produce a shortcut, a line break or a submit: anything with control characters is refused up front.
    // It goes out in small chunks and the foreground window and the modifier keys are re-checked before each one; if the user
    // switches window or presses a modifier part-way, the rest is not typed and the result is Uncertain.
    public UiaKeySendResult Type(string text, IntPtr expectedForeground)
    {
        if (IntPtr.Size != 8 || !UiaTextTyping.IsTypeable(text) || expectedForeground == IntPtr.Zero) return UiaKeySendResult.NotSent;
        bool any = false;
        int index = 0;
        while (index < text.Length)
        {
            if (GetForegroundWindow() != expectedForeground) return any ? UiaKeySendResult.Uncertain : UiaKeySendResult.NotSent;
            foreach (int modifier in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C })
                if ((GetAsyncKeyState(modifier) & 0x8000) != 0) return any ? UiaKeySendResult.Uncertain : UiaKeySendResult.NotSent;
            int end = Math.Min(text.Length, index + TypeChunkCharacters);
            if (end < text.Length && char.IsHighSurrogate(text[end - 1])) end++;
            var inputs = new Input[(end - index) * 2];
            for (int i = index, k = 0; i < end; i++)
            {
                inputs[k++] = UnicodeKey(text[i], false);
                inputs[k++] = UnicodeKey(text[i], true);
            }
            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input)));
            if (sent != inputs.Length) return any || sent != 0 ? UiaKeySendResult.Uncertain : UiaKeySendResult.NotSent;
            any = true;
            index = end;
        }
        return UiaKeySendResult.Sent;
    }

    private static Input UnicodeKey(char unit, bool up)
    {
        var input = new Input { Type = InputKeyboard };
        input.Data.Keyboard = new KeyboardInput { Key = 0, Scan = unit, Flags = KeyUnicode | (up ? KeyUp : 0) };
        return input;
    }
    private static Input[] Chord(ushort modifier, ushort key) => new[]
    {
        Key(modifier, false), Key(key, false), Key(key, true), Key(modifier, true),
    };

    private static Input Key(ushort virtualKey, bool up, bool extended = false)
    {
        var input = new Input { Type = InputKeyboard };
        input.Data.Keyboard = new KeyboardInput { Key = virtualKey, Flags = (up ? KeyUp : 0) | (extended ? KeyExtended : 0) };
        return input;
    }
}
