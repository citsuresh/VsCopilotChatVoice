#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace VsCopilotChatVoice.VisualStudio;

internal enum OtherAudioPolicy { Off, Duck, Suppress }

internal sealed class AudioPolicySettings
{
    internal OtherAudioPolicy Policy { get; }
    internal int DuckPercent { get; }
    internal AudioPolicySettings(OtherAudioPolicy policy, int duckPercent)
    {
        if (duckPercent < 0 || duckPercent > 100) throw new ArgumentOutOfRangeException(nameof(duckPercent));
        Policy = policy; DuckPercent = duckPercent;
    }
}

// One audio session of another process as the policy sees it. The live source wraps Core Audio; tests supply fakes.
internal sealed class AudioSessionHandle
{
    internal AudioSessionHandle(string key, uint processId, Func<float> getVolume, Action<float> setVolume, Func<bool> getMute, Action<bool> setMute)
    {
        Key = key ?? throw new ArgumentNullException(nameof(key));
        ProcessId = processId;
        GetVolume = getVolume ?? throw new ArgumentNullException(nameof(getVolume));
        SetVolume = setVolume ?? throw new ArgumentNullException(nameof(setVolume));
        GetMute = getMute ?? throw new ArgumentNullException(nameof(getMute));
        SetMute = setMute ?? throw new ArgumentNullException(nameof(setMute));
    }
    internal string Key { get; }
    internal uint ProcessId { get; }
    internal Func<float> GetVolume { get; }
    internal Action<float> SetVolume { get; }
    internal Func<bool> GetMute { get; }
    internal Action<bool> SetMute { get; }
}

// Ducking is process-wide and reference-counted: every scope shares one set of ducked sessions, a session already ducked by an
// overlapping scope is never ducked again (so its captured original is the real one), and only the last scope to end restores.
// Speech worker processes are never ducked, because Windows remembers an application's volume and a worker that exits while ducked
// would make every later worker start quieter.
internal sealed class AudioPolicyScope : IDisposable
{
    internal const string ReaderWorkerProcessName = "VsCopilotChatVoice.Reader";
    private static readonly object gate = new object();
    private static readonly List<SessionVolume> ducked = new List<SessionVolume>();
    private static int holders;
    private static Func<IReadOnlyList<AudioSessionHandle>> sessionSource = EnumerateSessions;
    private static Func<uint, string?> processNameOf = ProcessName;
    private readonly bool held;
    private bool disposed;

    private sealed class SessionVolume
    {
        internal readonly AudioSessionHandle Session;
        internal readonly float Original;
        internal readonly bool Muted;
        internal readonly bool MuteChanged;
        internal readonly float Applied;
        internal SessionVolume(AudioSessionHandle session, float original, bool muted, bool muteChanged, float applied)
        { Session = session; Original = original; Muted = muted; MuteChanged = muteChanged; Applied = applied; }
    }

    private AudioPolicyScope(bool held) { this.held = held; }

    internal static AudioPolicyScope Begin(AudioPolicySettings settings, int? excludedProcessId = null)
    {
        if (settings == null) throw new ArgumentNullException(nameof(settings));
        if (settings.Policy == OtherAudioPolicy.Off) return new AudioPolicyScope(false);
        lock (gate)
        {
            try { Apply(settings, excludedProcessId); }
            catch
            {
                if (holders == 0) RestoreAll();
                throw;
            }
            holders++;
            return new AudioPolicyScope(true);
        }
    }

    internal static IDisposable UseSessionsForTest(AudioSessionHandle[] sessions, Func<uint, string?> processName)
    {
        if (sessions == null) throw new ArgumentNullException(nameof(sessions));
        if (processName == null) throw new ArgumentNullException(nameof(processName));
        lock (gate)
        {
            if (holders != 0) throw new InvalidOperationException("Audio is ducked; test sessions cannot replace the live source.");
            sessionSource = () => sessions;
            processNameOf = processName;
        }
        return new TestSessions();
    }

    private sealed class TestSessions : IDisposable
    {
        public void Dispose()
        {
            lock (gate)
            {
                ducked.Clear();
                holders = 0;
                sessionSource = EnumerateSessions;
                processNameOf = ProcessName;
            }
        }
    }

    private static void Apply(AudioPolicySettings settings, int? excludedProcessId)
    {
        try
        {
            uint process = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            uint? excluded = excludedProcessId.HasValue ? (uint?)excludedProcessId.Value : null;
            foreach (AudioSessionHandle session in sessionSource())
            {
                uint pid = session.ProcessId;
                if (pid == 0 || pid == process || (excluded.HasValue && pid == excluded.Value)) continue;
                if (ducked.Exists(known => known.Session.Key == session.Key)) continue;
                if (string.Equals(processNameOf(pid), ReaderWorkerProcessName, StringComparison.OrdinalIgnoreCase)) continue;
                float original = session.GetVolume();
                bool muted = session.GetMute();
                float applied = settings.Policy == OtherAudioPolicy.Suppress ? 0f : original * settings.DuckPercent / 100f;
                bool muteChanged = settings.Policy == OtherAudioPolicy.Suppress;
                var captured = new SessionVolume(session, original, muted, muteChanged, applied);
                ducked.Add(captured);
                try
                {
                    session.SetVolume(applied);
                    if (settings.Policy == OtherAudioPolicy.Suppress) session.SetMute(true);
                }
                catch (Exception applyError)
                {
                    try
                    {
                        Restore(captured);
                        ducked.Remove(captured);
                    }
                    catch (Exception restoreError) when (restoreError is COMException || restoreError is InvalidCastException || restoreError is Win32Exception)
                    {
                        // The session stays tracked so the last scope retries it, and the failed restore is reported with the original error.
                        throw new IOException("Other-application audio could not be restored after a failed volume change.", new AggregateException(applyError, restoreError));
                    }
                    throw;
                }
            }
        }
        catch (COMException ex) { throw new IOException("Other-application audio policy is unavailable.", ex); }
        catch (InvalidCastException ex) { throw new IOException("The default audio endpoint does not expose session volume control.", ex); }
        catch (Win32Exception ex) { throw new IOException("Other-application audio policy failed.", ex); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (!held) return;
        lock (gate)
        {
            if (holders == 0 || --holders != 0) return;
            RestoreAll();
        }
    }

    // Restores only sessions still at the level this policy applied, so a volume the user changed meanwhile is kept.
    private static void RestoreAll()
    {
        List<Exception> errors = new List<Exception>();
        foreach (SessionVolume session in ducked)
        {
            try
            {
                float current = session.Session.GetVolume();
                bool muted = session.Session.GetMute();
                bool muteUnchanged = !session.MuteChanged || muted == true;
                if (Math.Abs(current - session.Applied) < 0.005f && muteUnchanged) Restore(session);
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is Win32Exception)
            { errors.Add(ex); }
        }
        ducked.Clear();
        if (errors.Count != 0) throw new AggregateException("One or more audio sessions could not be restored.", errors);
    }

    private static void Restore(SessionVolume session)
    {
        session.Session.SetVolume(session.Original);
        session.Session.SetMute(session.Muted);
    }

    private static string? ProcessName(uint processId)
    {
        try
        {
            using (var process = System.Diagnostics.Process.GetProcessById((int)processId)) return process.ProcessName;
        }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    private static IReadOnlyList<AudioSessionHandle> EnumerateSessions()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        Check(enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out IMMDevice device), "GetDefaultAudioEndpoint");
        Guid iid = typeof(IAudioSessionManager2).GUID;
        Check(device.Activate(ref iid, 23, IntPtr.Zero, out object managerObject), "Activate");
        var manager = (IAudioSessionManager2)managerObject;
        Check(manager.GetSessionEnumerator(out IAudioSessionEnumerator sessionEnumerator), "GetSessionEnumerator");
        Check(sessionEnumerator.GetCount(out int count), "GetCount");
        var sessions = new List<AudioSessionHandle>(count);
        for (int i = 0; i < count; i++)
        {
            Check(sessionEnumerator.GetSession(i, out IAudioSessionControl control), "GetSession");
            var control2 = (IAudioSessionControl2)control;
            Check(control2.GetProcessId(out uint pid), "GetProcessId");
            Check(control2.GetSessionInstanceIdentifier(out string instance), "GetSessionInstanceIdentifier");
            var volume = (ISimpleAudioVolume)control;
            sessions.Add(new AudioSessionHandle(instance ?? ("pid:" + pid + "#" + i), pid,
                () => { Check(volume.GetMasterVolume(out float level), "GetMasterVolume"); return level; },
                level => { Guid context = Guid.Empty; Check(volume.SetMasterVolume(level, ref context), "SetMasterVolume"); },
                () => { Check(volume.GetMute(out bool mute), "GetMute"); return mute; },
                mute => { Guid context = Guid.Empty; Check(volume.SetMute(mute, ref context), "SetMute"); }));
        }
        return sessions;
    }

    private static void Check(int hresult, string operation)
    {
        if (hresult < 0) Marshal.ThrowExceptionForHR(hresult);
    }

    private enum EDataFlow { Render, Capture, All }
    private enum ERole { Console, Multimedia, Communications }
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), ClassInterface(ClassInterfaceType.None)] private class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IMMDeviceEnumerator
    { int EnumAudioEndpoints(EDataFlow dataFlow, uint stateMask, out object devices); int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice endpoint); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IMMDevice
    { int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.Interface)] out object interfacePointer); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IAudioSessionManager2
    { int GetAudioSessionControl(ref Guid audioSessionGuid, uint streamFlags, out IAudioSessionControl sessionControl); int GetSimpleAudioVolume(ref Guid audioSessionGuid, uint streamFlags, out ISimpleAudioVolume audioVolume); int GetSessionEnumerator(out IAudioSessionEnumerator sessionEnum); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IAudioSessionEnumerator
    { int GetCount(out int count); int GetSession(int index, out IAudioSessionControl session); }
    [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IAudioSessionControl { }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IAudioSessionControl2
    { int GetState(out int state); int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name); int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid eventContext); int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path); int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid eventContext); int GetGroupingParam(out Guid groupingId); int SetGroupingParam(ref Guid groupingId, ref Guid eventContext); int RegisterAudioSessionNotification(IntPtr newNotifications); int UnregisterAudioSessionNotification(IntPtr notifications); int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id); int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id); int GetProcessId(out uint processId); }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface ISimpleAudioVolume
    { int SetMasterVolume(float level, ref Guid eventContext); int GetMasterVolume(out float level); int SetMute(bool mute, ref Guid eventContext); int GetMute(out bool mute); }
}
