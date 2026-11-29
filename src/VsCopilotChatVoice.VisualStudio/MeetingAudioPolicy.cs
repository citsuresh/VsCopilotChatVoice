using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using VsCopilotChatVoice.Settings;
using VsCopilotChatVoice.Speech;

namespace VsCopilotChatVoice.VisualStudio;

// What the Reader does with its own audio while the user is in an online meeting.
internal enum MeetingAudioMode { Mute = 0, Duck = 1, Off = 2 }

internal sealed class MeetingAudioSettings
{
    internal MeetingAudioMode Mode { get; }
    internal int DuckPercent { get; }
    internal MeetingAudioSettings(MeetingAudioMode mode, int duckPercent)
    {
        if (!Enum.IsDefined(typeof(MeetingAudioMode), mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        if (duckPercent < 0 || duckPercent > 100) throw new ArgumentOutOfRangeException(nameof(duckPercent));
        Mode = mode; DuckPercent = duckPercent;
    }
}

// Heuristic meeting detection: a meeting is assumed while an application other than this extension, Visual Studio and
// VoiceType holds the microphone open (Windows privacy ConsentStore: LastUsedTimeStop == 0). Reads only application
// names from the registry, never window titles, call content or accounts. Any failure means "no meeting" (fail open).
internal static class MicrophoneMeetingDetector
{
    private const string ConsentKey = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
    // Applications that legitimately hold the microphone for dictation or for this extension itself.
    internal static readonly string[] DefaultExclusions = { "devenv", "VsCopilotChatVoice", "VoiceType", "whisper" };
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(2);
    private static readonly object Sync = new object();
    private static DateTime checkedAt = DateTime.MinValue;
    private static bool cached;

    // Pure decision used by tests and by the registry reader: an entry counts when it is in use and not excluded.
    internal static bool Evaluate(IEnumerable<KeyValuePair<string, bool>> microphoneUsers, IEnumerable<string>? exclusions = null)
    {
        string[] excluded = (exclusions ?? DefaultExclusions).Where(x => !string.IsNullOrEmpty(x)).ToArray();
        return microphoneUsers.Any(user => user.Value && !excluded.Any(x => user.Key.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0));
    }

    internal static bool IsMeetingActive()
    {
        lock (Sync)
        {
            if (DateTime.UtcNow - checkedAt < CacheLifetime) return cached;
            checkedAt = DateTime.UtcNow;
            try { cached = Evaluate(ReadMicrophoneUsers()); }
            catch { cached = false; }
            return cached;
        }
    }

    private static IEnumerable<KeyValuePair<string, bool>> ReadMicrophoneUsers()
    {
        var users = new List<KeyValuePair<string, bool>>();
        using (RegistryKey? root = Registry.CurrentUser.OpenSubKey(ConsentKey))
        {
            if (root == null) return users;
            AddUsers(root, users, skip: "NonPackaged");
            using (RegistryKey? classic = root.OpenSubKey("NonPackaged")) { if (classic != null) AddUsers(classic, users, skip: null); }
        }
        return users;
    }

    private static void AddUsers(RegistryKey key, List<KeyValuePair<string, bool>> users, string? skip)
    {
        foreach (string name in key.GetSubKeyNames())
        {
            if (skip != null && string.Equals(name, skip, StringComparison.OrdinalIgnoreCase)) continue;
            using (RegistryKey? app = key.OpenSubKey(name))
            {
                if (app == null) continue;
                object? start = app.GetValue("LastUsedTimeStart"), stop = app.GetValue("LastUsedTimeStop");
                bool inUse = start is long started && started != 0 && stop is long stopped && stopped == 0;
                users.Add(new KeyValuePair<string, bool>(name, inUse));
            }
        }
    }
}

internal static class MeetingAudioPolicy
{
    // Test seam: the detector used for live playback decisions.
    internal static Func<bool> MeetingProbe = MicrophoneMeetingDetector.IsMeetingActive;

    // Pure: the speech options actually used for one utterance. Mute keeps reading and highlighting silently (volume 0);
    // Duck keeps DuckPercent of the configured volume; Off, or no meeting, leaves the options unchanged.
    internal static SpeechOptionsSnapshot Adjust(SpeechOptionsSnapshot options, MeetingAudioSettings settings, bool meetingActive)
    {
        if (options == null) throw new ArgumentNullException(nameof(options));
        if (settings == null) throw new ArgumentNullException(nameof(settings));
        if (!meetingActive || settings.Mode == MeetingAudioMode.Off) return options;
        int volume = settings.Mode == MeetingAudioMode.Mute ? 0 : (int)Math.Round(options.Volume * settings.DuckPercent / 100.0);
        return new SpeechOptionsSnapshot(options.Voice, options.Rate, Math.Max(0, Math.Min(100, volume)));
    }

    internal static SpeechOptionsSnapshot ForPlayback(SpeechOptionsSnapshot options)
    {
        MeetingAudioSettings settings = VoiceRuntimeSettings.MeetingAudio;
        if (settings.Mode == MeetingAudioMode.Off) return options;   // Off never even probes the registry.
        bool meeting;
        try { meeting = MeetingProbe(); } catch { meeting = false; }
        return Adjust(options, settings, meeting);
    }
}
