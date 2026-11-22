#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VsCopilotChatVoice.Gestures;

// The real clipboard and keyboard bindings behind the TextPatternClipboard mechanism. Compiled ONLY into the opt-in smoke
// executable (src\VsCopilotChatVoice.InsertSmoke); never referenced by the controller, the VSIX or the regression test
// executable, and never run by the offline probes (the probe only source-scans this file).
//
// Clipboard: plain text only. Save refuses whenever the clipboard holds any format other than text (and the locale entry the
// system adds with it), because those cannot be put back faithfully. Restore runs only if nothing else changed the clipboard
// since our own write.
// Keys: exactly three fixed chords (Ctrl+V, Ctrl+A, Delete). There is no submit key and no free-form key API, so Send cannot be
// pressed. It never focuses or activates a window: it refuses unless the expected window is already the foreground window,
// and refuses while the user is physically holding a modifier.

internal sealed class UiaRealClipboard : IUiaPasteClipboard
{
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();

    private static readonly HashSet<string> AllowedFormats = new HashSet<string>(StringComparer.Ordinal)
    {
        DataFormats.UnicodeText, DataFormats.Text, DataFormats.OemText, DataFormats.Locale,
    };

    private uint writtenSequence;
    private bool wroteText;

    public UiaClipboardSave Save()
    {
        try
        {
            IDataObject? data = Clipboard.GetDataObject();
            if (data == null) return new UiaClipboardSave(UiaClipboardSaveStatus.Failed, null);
            string[] formats = data.GetFormats(false);
            if (formats.Length == 0) return new UiaClipboardSave(UiaClipboardSaveStatus.Saved, new UiaClipboardSnapshot(null));
            bool hasText = false;
            foreach (string format in formats)
            {
                if (!AllowedFormats.Contains(format)) return new UiaClipboardSave(UiaClipboardSaveStatus.UnsupportedFormats, null);
                if (format != DataFormats.Locale) hasText = true;
            }
            if (!hasText) return new UiaClipboardSave(UiaClipboardSaveStatus.UnsupportedFormats, null);
            string? text = data.GetData(DataFormats.UnicodeText, false) as string;
            if (text == null) return new UiaClipboardSave(UiaClipboardSaveStatus.UnsupportedFormats, null);
            return new UiaClipboardSave(UiaClipboardSaveStatus.Saved, new UiaClipboardSnapshot(text));
        }
        catch (System.Runtime.InteropServices.ExternalException) { return new UiaClipboardSave(UiaClipboardSaveStatus.Busy, null); }
        catch (Exception) { return new UiaClipboardSave(UiaClipboardSaveStatus.Failed, null); }
    }

    public bool TrySetText(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        wroteText = false;
        try
        {
            Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, text), true, 5, 20);
            if (!string.Equals(Clipboard.GetText(TextDataFormat.UnicodeText), text, StringComparison.Ordinal)) return false;
            writtenSequence = GetClipboardSequenceNumber();
            wroteText = true;
            return true;
        }
        catch (Exception) { return false; }
    }

    public bool Restore(UiaClipboardSnapshot snapshot)
    {
        if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
        try
        {
            // Another writer changed the clipboard after us: its content wins, we never overwrite it.
            if (!wroteText || GetClipboardSequenceNumber() != writtenSequence) return false;
            if (snapshot.Text == null)
            {
                Clipboard.Clear();
                return !Clipboard.ContainsText();
            }
            Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, snapshot.Text), true, 5, 20);
            return string.Equals(Clipboard.GetText(TextDataFormat.UnicodeText), snapshot.Text, StringComparison.Ordinal);
        }
        catch (Exception) { return false; }
    }
}

internal sealed class UiaRealKeySender : IUiaKeySender
{
    private const ushort VkControl = 0x11;
    private const ushort VkV = 0x56;
    private const ushort VkA = 0x41;
    private const ushort VkDelete = 0x2E;
    private const uint InputKeyboard = 1;
    private const uint KeyUp = 0x0002;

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

    private static Input[] Chord(ushort modifier, ushort key) => new[]
    {
        Key(modifier, false), Key(key, false), Key(key, true), Key(modifier, true),
    };

    private static Input Key(ushort virtualKey, bool up)
    {
        var input = new Input { Type = InputKeyboard };
        input.Data.Keyboard = new KeyboardInput { Key = virtualKey, Flags = up ? KeyUp : 0 };
        return input;
    }
}
