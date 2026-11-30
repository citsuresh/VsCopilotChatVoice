#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using ReadAlongTrial;

namespace VsCopilotChatVoice.Settings;

internal enum SettingOrigin { BuiltIn, Global, Solution, Window }
internal enum VoiceSetting { SpeakerEnabled, VoiceName, Rate, Volume, AudioPolicy, DuckPercent, Theme, FontSize, PillColor, PillTransparency, HoldKey, QueuePolicy, MeetingAudio, MeetingDuckPercent, MicMode, AutoSend, LivePreview, RecordLimit, RecordingSource, TranscriptionEngine, TranscriptionModel, ShowReader, FastTranscription, BringForward, VoiceFeatures }
internal enum HoldGestureKey { LeftCtrl, RightCtrl }
internal enum MicRecordingMode { Toggle, Hold }

// What a recording listens to: the microphone, or the computer's own audio output (what you hear, through the default playback device).
internal enum RecordingSource { Microphone, ComputerAudio }
internal enum VoiceReplyQueuePolicy { FinishCurrentThenLatest, SwitchImmediatelyToLatest, ReadEveryReplyInOrder }

internal readonly struct EffectiveSetting<T>
{
    internal T Value { get; }
    internal SettingOrigin Origin { get; }
    internal EffectiveSetting(T value, SettingOrigin origin) { Value = value; Origin = origin; }
}

internal sealed class VoiceOverrides
{
    internal bool? SpeakerEnabled { get; }
    internal string? VoiceName { get; }
    internal int? Rate { get; }
    internal int? Volume { get; }
    internal int? AudioPolicy { get; }
    internal int? DuckPercent { get; }
    internal int? Theme { get; }
    internal int? FontSize { get; }
    // Pill look: "#RRGGBB" (null = the pill's default colour) and how see-through the pill is, 0 (solid) to 80 percent.
    internal string? PillColor { get; }
    internal int? PillTransparency { get; }
    internal HoldGestureKey? HoldKey { get; }
    internal VoiceReplyQueuePolicy? QueuePolicy { get; }
    // Reader audio while an online meeting is in progress: 0 = mute (keep reading silently), 1 = duck to MeetingDuckPercent,
    // 2 = ignore meetings. MeetingDuckPercent is the share of the normal volume kept while ducking.
    internal int? MeetingAudio { get; }
    internal int? MeetingDuckPercent { get; }
    internal MicRecordingMode? MicMode { get; }
    // Send the dictated text after inserting it, but only into an empty composer and only when the chat is idle. Off by default.
    internal bool? AutoSend { get; }
    // Show an interim transcript on the pill while recording (a preview only: the final pass is what is inserted). Off by default.
    internal bool? LivePreview { get; }
    // Whether the Reader window is shown while read aloud speaks. Unset = shown. When off, reading still happens in the background.
    internal bool? ShowReader { get; }
    // The longest single recording in seconds (the recording stops by itself, with a beep and a pill message, when it is reached).
    internal int? RecordLimit { get; }
    internal RecordingSource? RecordingSource { get; }
    // The user's chosen Whisper engine (whisper-cli.exe) and model (ggml-*.bin). They belong to the machine, so they are read from the Global
    // scope only (see EffectiveVoiceSettings); dictation is off until both name existing files.
    internal string? TranscriptionEngine { get; }
    internal string? TranscriptionModel { get; }
    // "Faster transcription (shorter audio window)": the final pass limits the engine's audio window to the recording's length plus a fixed
    // margin (TranscriptionSetup.FastWindowMarginSeconds), for recordings up to about 20 seconds. Global scope only, like the engine and model.
    // Unset = off. (Older builds also saved a "fastMargin" value; it is read and ignored, and dropped on the next save.)
    internal bool? FastTranscription { get; }
    // "Bring Visual Studio to the front when inserting dictation": when the text is ready and another window is in front, the chat window is
    // brought forward (and restored if minimized) before insertion. Global scope only. On unless the settings file says bringForward="false"
    // (a quiet off switch; there is no Settings entry for it).
    internal bool? BringForward { get; }
    // The extension switches its voice features on by itself when it loads (Mic, read aloud, dictation, the controller). Global scope only. On unless
    // the settings file says voiceFeatures="false" (a quiet off switch; there is no Settings entry for it). Takes effect when Visual Studio starts.
    internal bool? VoiceFeatures { get; }

    internal VoiceOverrides(bool? speakerEnabled = null,
        string? voiceName = null, int? rate = null, int? volume = null, int? audioPolicy = null,
        int? duckPercent = null, int? theme = null, int? fontSize = null, string? pillColor = null, int? pillTransparency = null,
        HoldGestureKey? holdKey = null, VoiceReplyQueuePolicy? queuePolicy = null,
        int? meetingAudio = null, int? meetingDuckPercent = null, MicRecordingMode? micMode = null, bool? autoSend = null, bool? livePreview = null, int? recordLimit = null, RecordingSource? recordingSource = null, string? transcriptionEngine = null, string? transcriptionModel = null, bool? showReader = null, bool? fastTranscription = null, bool? bringForward = null, bool? voiceFeatures = null)
    {
        if (transcriptionEngine != null && !IsTranscriptionPath(transcriptionEngine)) throw new ArgumentException("Invalid transcription engine path.", nameof(transcriptionEngine));
        if (transcriptionModel != null && !IsTranscriptionPath(transcriptionModel)) throw new ArgumentException("Invalid transcription model path.", nameof(transcriptionModel));
        if (recordingSource.HasValue && !Enum.IsDefined(typeof(RecordingSource), recordingSource.Value))
            throw new ArgumentOutOfRangeException(nameof(recordingSource));
        if (recordLimit.HasValue && (recordLimit.Value < MinimumRecordLimit || recordLimit.Value > MaximumRecordLimit))
            throw new ArgumentOutOfRangeException(nameof(recordLimit));
        if (voiceName != null && (voiceName.Length > 256 || voiceName.Any(char.IsControl) ||
            !string.Equals(voiceName, voiceName.Trim(), StringComparison.Ordinal)))
            throw new ArgumentException("Invalid speech voice name.", nameof(voiceName));
        if (rate.HasValue && (rate.Value < -10 || rate.Value > 10))
            throw new ArgumentOutOfRangeException(nameof(rate));
        if (volume.HasValue && (volume.Value < 0 || volume.Value > 100))
            throw new ArgumentOutOfRangeException(nameof(volume));
        if (audioPolicy.HasValue && (audioPolicy.Value < 0 || audioPolicy.Value > 2))
            throw new ArgumentOutOfRangeException(nameof(audioPolicy));
        if (duckPercent.HasValue && (duckPercent.Value < 0 || duckPercent.Value > 100))
            throw new ArgumentOutOfRangeException(nameof(duckPercent));
        if (theme.HasValue && (theme.Value < 0 || theme.Value > 3))
            throw new ArgumentOutOfRangeException(nameof(theme));
        if (fontSize.HasValue && (fontSize.Value < 10 || fontSize.Value > 28))
            throw new ArgumentOutOfRangeException(nameof(fontSize));
        if (pillColor != null && !IsPillColor(pillColor))
            throw new ArgumentException("The pill colour must be #RRGGBB.", nameof(pillColor));
        if (pillTransparency.HasValue && (pillTransparency.Value < MinimumPillTransparency || pillTransparency.Value > MaximumPillTransparency))
            throw new ArgumentOutOfRangeException(nameof(pillTransparency));
        if (holdKey.HasValue && !Enum.IsDefined(typeof(HoldGestureKey), holdKey.Value))
            throw new ArgumentOutOfRangeException(nameof(holdKey));
        if (queuePolicy.HasValue && !Enum.IsDefined(typeof(VoiceReplyQueuePolicy), queuePolicy.Value))
            throw new ArgumentOutOfRangeException(nameof(queuePolicy));
        if (meetingAudio.HasValue && (meetingAudio.Value < 0 || meetingAudio.Value > 2))
            throw new ArgumentOutOfRangeException(nameof(meetingAudio));
        if (meetingDuckPercent.HasValue && (meetingDuckPercent.Value < 0 || meetingDuckPercent.Value > 100))
            throw new ArgumentOutOfRangeException(nameof(meetingDuckPercent));
        if (micMode.HasValue && !Enum.IsDefined(typeof(MicRecordingMode), micMode.Value))
            throw new ArgumentOutOfRangeException(nameof(micMode));
        SpeakerEnabled = speakerEnabled;
        VoiceName = voiceName;
        Rate = rate;
        Volume = volume;
        AudioPolicy = audioPolicy;
        DuckPercent = duckPercent;
        Theme = theme;
        FontSize = fontSize;
        PillColor = pillColor;
        PillTransparency = pillTransparency;
        HoldKey = holdKey;
        QueuePolicy = queuePolicy;
        MeetingAudio = meetingAudio;
        MeetingDuckPercent = meetingDuckPercent;
        MicMode = micMode;
        AutoSend = autoSend;
        LivePreview = livePreview;
        ShowReader = showReader;
        RecordLimit = recordLimit;
        RecordingSource = recordingSource;
        TranscriptionEngine = transcriptionEngine;
        TranscriptionModel = transcriptionModel;
        FastTranscription = fastTranscription;
        BringForward = bringForward;
        VoiceFeatures = voiceFeatures;
    }

    // A chosen file path: not empty, at most 1000 characters, no control characters, quotes or leading/trailing spaces. Whether the file exists
    // is checked where it is used (it can disappear later); this only keeps stored text sane.
    internal static bool IsTranscriptionPath(string text) =>
        text.Length > 0 && text.Length <= 1000 && string.Equals(text, text.Trim(), StringComparison.Ordinal) && text.IndexOf('"') < 0 && !text.Any(char.IsControl);

    internal const int MinimumRecordLimit = 10;
    // Five minutes is the capture session's own ceiling.
    internal const int MaximumRecordLimit = 300;
    internal const int DefaultRecordLimit = 120;

    internal const int MinimumPillTransparency = 0;
    // At most 80 percent see-through, matching the pill's 0.2 opacity floor.
    internal const int MaximumPillTransparency = 80;
    internal const int DefaultPillTransparency = 30;
    // The colour the pill uses when no scope sets one (the Settings page shows it). Must equal PillAppearance.DefaultArgb without the alpha byte
    // (a test checks it); this file cannot reference the pill code.
    internal const string DefaultPillColor = "#283593";

    internal static bool IsPillColor(string text)
    {
        if (text.Length != 7 || text[0] != '#') return false;
        for (int i = 1; i < 7; i++)
            if (!Uri.IsHexDigit(text[i])) return false;
        return true;
    }
}

internal sealed class EffectiveVoiceSettings
{
    internal EffectiveSetting<bool> SpeakerEnabled { get; }
    internal EffectiveSetting<string> VoiceName { get; }
    internal EffectiveSetting<int> Rate { get; }
    internal EffectiveSetting<int> Volume { get; }
    internal EffectiveSetting<int> AudioPolicy { get; }
    internal EffectiveSetting<int> DuckPercent { get; }
    internal EffectiveSetting<int> Theme { get; }
    internal EffectiveSetting<int> FontSize { get; }
    internal EffectiveSetting<string> PillColor { get; }
    internal EffectiveSetting<int> PillTransparency { get; }
    internal EffectiveSetting<HoldGestureKey> HoldKey { get; }
    internal EffectiveSetting<VoiceReplyQueuePolicy> QueuePolicy { get; }
    internal EffectiveSetting<int> MeetingAudio { get; }
    internal EffectiveSetting<int> MeetingDuckPercent { get; }
    internal EffectiveSetting<MicRecordingMode> MicMode { get; }
    internal EffectiveSetting<bool> AutoSend { get; }
    internal EffectiveSetting<bool> LivePreview { get; }
    internal EffectiveSetting<bool> ShowReader { get; }
    internal EffectiveSetting<int> RecordLimit { get; }
    internal EffectiveSetting<RecordingSource> RecordingSource { get; }
    // Global scope only: a Solution or Window value is ignored, so the extension and the controller (which reads the global file) agree.
    internal EffectiveSetting<string> TranscriptionEngine { get; }
    internal EffectiveSetting<string> TranscriptionModel { get; }
    internal EffectiveSetting<bool> FastTranscription { get; }
    internal EffectiveSetting<bool> BringForward { get; }
    internal EffectiveSetting<bool> VoiceFeatures { get; }

    internal EffectiveVoiceSettings(VoiceOverrides global, VoiceOverrides solution, VoiceOverrides window)
    {
        if (global == null) throw new ArgumentNullException(nameof(global));
        if (solution == null) throw new ArgumentNullException(nameof(solution));
        if (window == null) throw new ArgumentNullException(nameof(window));
        SpeakerEnabled = Resolve(false, global.SpeakerEnabled, solution.SpeakerEnabled, window.SpeakerEnabled);
        Rate = Resolve(0, global.Rate, solution.Rate, window.Rate);
        Volume = Resolve(100, global.Volume, solution.Volume, window.Volume);
        AudioPolicy = Resolve(0, global.AudioPolicy, solution.AudioPolicy, window.AudioPolicy);
        DuckPercent = Resolve(25, global.DuckPercent, solution.DuckPercent, window.DuckPercent);
        Theme = Resolve(0, global.Theme, solution.Theme, window.Theme);
        FontSize = Resolve(13, global.FontSize, solution.FontSize, window.FontSize);
        HoldKey = Resolve(HoldGestureKey.LeftCtrl, global.HoldKey, solution.HoldKey, window.HoldKey);
        QueuePolicy = Resolve(VoiceReplyQueuePolicy.FinishCurrentThenLatest, global.QueuePolicy, solution.QueuePolicy, window.QueuePolicy);
        MeetingAudio = Resolve(0, global.MeetingAudio, solution.MeetingAudio, window.MeetingAudio);
        MeetingDuckPercent = Resolve(25, global.MeetingDuckPercent, solution.MeetingDuckPercent, window.MeetingDuckPercent);
        MicMode = Resolve(MicRecordingMode.Toggle, global.MicMode, solution.MicMode, window.MicMode);
        AutoSend = Resolve(false, global.AutoSend, solution.AutoSend, window.AutoSend);
        LivePreview = Resolve(false, global.LivePreview, solution.LivePreview, window.LivePreview);
        ShowReader = Resolve(true, global.ShowReader, solution.ShowReader, window.ShowReader);
        RecordLimit = Resolve(VoiceOverrides.DefaultRecordLimit, global.RecordLimit, solution.RecordLimit, window.RecordLimit);
        RecordingSource = Resolve(VsCopilotChatVoice.Settings.RecordingSource.Microphone, global.RecordingSource, solution.RecordingSource, window.RecordingSource);
        TranscriptionEngine = global.TranscriptionEngine != null ? new EffectiveSetting<string>(global.TranscriptionEngine, SettingOrigin.Global) : new EffectiveSetting<string>("", SettingOrigin.BuiltIn);
        TranscriptionModel = global.TranscriptionModel != null ? new EffectiveSetting<string>(global.TranscriptionModel, SettingOrigin.Global) : new EffectiveSetting<string>("", SettingOrigin.BuiltIn);
        FastTranscription = global.FastTranscription.HasValue ? new EffectiveSetting<bool>(global.FastTranscription.Value, SettingOrigin.Global) : new EffectiveSetting<bool>(false, SettingOrigin.BuiltIn);
        BringForward = global.BringForward.HasValue ? new EffectiveSetting<bool>(global.BringForward.Value, SettingOrigin.Global) : new EffectiveSetting<bool>(true, SettingOrigin.BuiltIn);
        VoiceFeatures = global.VoiceFeatures.HasValue ? new EffectiveSetting<bool>(global.VoiceFeatures.Value, SettingOrigin.Global) : new EffectiveSetting<bool>(true, SettingOrigin.BuiltIn);
        PillTransparency = Resolve(VoiceOverrides.DefaultPillTransparency, global.PillTransparency, solution.PillTransparency, window.PillTransparency);
        PillColor = window.PillColor != null ? new EffectiveSetting<string>(window.PillColor, SettingOrigin.Window) :
            solution.PillColor != null ? new EffectiveSetting<string>(solution.PillColor, SettingOrigin.Solution) :
            global.PillColor != null ? new EffectiveSetting<string>(global.PillColor, SettingOrigin.Global) :
            new EffectiveSetting<string>("", SettingOrigin.BuiltIn);
        VoiceName = window.VoiceName != null ? new EffectiveSetting<string>(window.VoiceName, SettingOrigin.Window) :
            solution.VoiceName != null ? new EffectiveSetting<string>(solution.VoiceName, SettingOrigin.Solution) :
            global.VoiceName != null ? new EffectiveSetting<string>(global.VoiceName, SettingOrigin.Global) :
            new EffectiveSetting<string>("", SettingOrigin.BuiltIn);
    }

    internal HoldGestureKey GetHoldKey(string? leftOverride) =>
        leftOverride == "1" ? HoldGestureKey.LeftCtrl : HoldKey.Value;

    private static EffectiveSetting<T> Resolve<T>(T baseline, T? global, T? solution, T? window) where T : struct =>
        window.HasValue ? new EffectiveSetting<T>(window.Value, SettingOrigin.Window) :
        solution.HasValue ? new EffectiveSetting<T>(solution.Value, SettingOrigin.Solution) :
        global.HasValue ? new EffectiveSetting<T>(global.Value, SettingOrigin.Global) :
        new EffectiveSetting<T>(baseline, SettingOrigin.BuiltIn);
}

internal sealed class VoiceSettingsPatch
{
    private readonly VoiceOverrides values;
    private readonly HashSet<VoiceSetting> fields;

    internal VoiceSettingsPatch(VoiceOverrides values, IEnumerable<VoiceSetting> fields)
    {
        this.values = values ?? throw new ArgumentNullException(nameof(values));
        if (fields == null) throw new ArgumentNullException(nameof(fields));
        this.fields = new HashSet<VoiceSetting>();
        foreach (VoiceSetting field in fields)
            if (!Enum.IsDefined(typeof(VoiceSetting), field) || !this.fields.Add(field))
                throw new ArgumentException("Unknown or repeated settings field.", nameof(fields));
    }

    internal VoiceOverrides Apply(VoiceOverrides current)
    {
        if (current == null) throw new ArgumentNullException(nameof(current));
        return new VoiceOverrides(
            fields.Contains(VoiceSetting.SpeakerEnabled) ? values.SpeakerEnabled : current.SpeakerEnabled,
            fields.Contains(VoiceSetting.VoiceName) ? values.VoiceName : current.VoiceName,
            fields.Contains(VoiceSetting.Rate) ? values.Rate : current.Rate,
            fields.Contains(VoiceSetting.Volume) ? values.Volume : current.Volume,
            fields.Contains(VoiceSetting.AudioPolicy) ? values.AudioPolicy : current.AudioPolicy,
            fields.Contains(VoiceSetting.DuckPercent) ? values.DuckPercent : current.DuckPercent,
            fields.Contains(VoiceSetting.Theme) ? values.Theme : current.Theme,
            fields.Contains(VoiceSetting.FontSize) ? values.FontSize : current.FontSize,
            fields.Contains(VoiceSetting.PillColor) ? values.PillColor : current.PillColor,
            fields.Contains(VoiceSetting.PillTransparency) ? values.PillTransparency : current.PillTransparency,
            fields.Contains(VoiceSetting.HoldKey) ? values.HoldKey : current.HoldKey,
            fields.Contains(VoiceSetting.QueuePolicy) ? values.QueuePolicy : current.QueuePolicy,
            fields.Contains(VoiceSetting.MeetingAudio) ? values.MeetingAudio : current.MeetingAudio,
            fields.Contains(VoiceSetting.MeetingDuckPercent) ? values.MeetingDuckPercent : current.MeetingDuckPercent,
            fields.Contains(VoiceSetting.MicMode) ? values.MicMode : current.MicMode,
            fields.Contains(VoiceSetting.AutoSend) ? values.AutoSend : current.AutoSend,
            fields.Contains(VoiceSetting.LivePreview) ? values.LivePreview : current.LivePreview,
            fields.Contains(VoiceSetting.RecordLimit) ? values.RecordLimit : current.RecordLimit,
            fields.Contains(VoiceSetting.RecordingSource) ? values.RecordingSource : current.RecordingSource,
            fields.Contains(VoiceSetting.TranscriptionEngine) ? values.TranscriptionEngine : current.TranscriptionEngine,
            fields.Contains(VoiceSetting.TranscriptionModel) ? values.TranscriptionModel : current.TranscriptionModel,
            fields.Contains(VoiceSetting.ShowReader) ? values.ShowReader : current.ShowReader,
            fields.Contains(VoiceSetting.FastTranscription) ? values.FastTranscription : current.FastTranscription,
            fields.Contains(VoiceSetting.BringForward) ? values.BringForward : current.BringForward,
            fields.Contains(VoiceSetting.VoiceFeatures) ? values.VoiceFeatures : current.VoiceFeatures);
    }

    internal bool IsSpeakerOnly => fields.Count == 1 && fields.Contains(VoiceSetting.SpeakerEnabled);
}

internal sealed class VoiceScopeSnapshot
{
    internal long Revision { get; }
    internal VoiceOverrides Values { get; }
    internal VoiceScopeSnapshot(long revision, VoiceOverrides values)
    {
        if (revision < 0) throw new ArgumentOutOfRangeException(nameof(revision));
        Revision = revision;
        Values = values ?? throw new ArgumentNullException(nameof(values));
    }
}

internal sealed class ScopedSettingsStore
{
    private readonly string root;
    private readonly string legacyPath;
    private readonly bool importLegacy;
    private static readonly string[] Attributes = { "version", "revision", "speaker", "concise", "voice", "rate", "volume", "audioPolicy", "duckPercent", "theme", "fontSize", "pillColor", "pillTransparency", "holdKey", "queuePolicy", "meetingAudio", "meetingDuckPercent", "micMode", "autoSend", "livePreview", "recordLimit", "recordingSource", "transcriptionEngine", "transcriptionModel", "showReader", "fastTranscription", "fastMargin", "bringForward", "voiceFeatures" };
    internal static string DefaultRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VsCopilotChatVoice", "Settings");
    internal static string DefaultLegacyPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChatVoice", "reader-version.txt");

    internal ScopedSettingsStore(string root, string legacyPath) : this(root, legacyPath, true) { }

    internal ScopedSettingsStore(string root, string legacyPath, bool importLegacy)
    {
        SettingsIdentity.CanonicalPath(root);
        SettingsIdentity.CanonicalPath(legacyPath);
        this.root = Path.GetFullPath(root);
        this.legacyPath = Path.GetFullPath(legacyPath);
        this.importLegacy = importLegacy;
    }

    private string GlobalPath => Path.Combine(root, "global.xml");
    private string SolutionPath(string solution) => Path.Combine(root, "solution-" + SettingsIdentity.SolutionKey(solution) + ".xml");

    private FileStream Acquire(string path)
    {
        Directory.CreateDirectory(root);
        var deadline = Stopwatch.StartNew();
        while (true)
        {
            try { return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException ex) when ((ex.HResult & 0xffff) == 32 || (ex.HResult & 0xffff) == 33)
            {
                if (deadline.Elapsed >= TimeSpan.FromSeconds(5))
                    throw new TimeoutException("Another settings update did not release its file lock.", ex);
                Thread.Sleep(10);
            }
        }
    }

    internal VoiceScopeSnapshot ReadGlobal()
    {
        using var held = Acquire(GlobalPath);
        VoiceScopeSnapshot current = Read(GlobalPath);
        return current;
    }

    internal VoiceScopeSnapshot ReadSolution(string solution)
    {
        string path = SolutionPath(solution);
        using var held = Acquire(path);
        return Read(path);
    }

    // Read-only views for other processes (the pill host): no lock file, no directory creation and no legacy import, so they
    // never write settings. Safe without the lock because Save publishes each file atomically. Revision 0 = not saved yet.
    internal VoiceScopeSnapshot PeekGlobal() => Read(GlobalPath);
    internal VoiceScopeSnapshot PeekSolution(string solution) => Read(SolutionPath(solution));

    internal VoiceScopeSnapshot UpdateGlobal(VoiceSettingsPatch patch) => Update(GlobalPath, patch, true);
    internal VoiceScopeSnapshot UpdateSolution(string solution, VoiceSettingsPatch patch) => Update(SolutionPath(solution), patch, false);

    private VoiceScopeSnapshot Update(string path, VoiceSettingsPatch patch, bool global)
    {
        if (patch == null) throw new ArgumentNullException(nameof(patch));
        using var held = Acquire(path);
        VoiceScopeSnapshot current = Read(path);
        VoiceOverrides values = current.Values;
        var updated = new VoiceScopeSnapshot(checked(current.Revision + 1), patch.Apply(values));
        Save(path, updated);
        return updated;
    }

    internal EffectiveVoiceSettings Load(string? solution, VoiceOverrides window)
    {
        if (window == null) throw new ArgumentNullException(nameof(window));
        VoiceOverrides global = ReadGlobal().Values;
        return new EffectiveVoiceSettings(global, solution == null ? new VoiceOverrides() : ReadSolution(solution).Values, window);
    }

    private static VoiceScopeSnapshot Read(string path)
    {
        FileStream stream;
        try { stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); }
        catch (FileNotFoundException) { return new VoiceScopeSnapshot(0, new VoiceOverrides()); }
        catch (DirectoryNotFoundException) { return new VoiceScopeSnapshot(0, new VoiceOverrides()); }
        using (stream)
        {
            if (stream.Length > 16384) throw new InvalidDataException("Settings file exceeds its size limit.");
            try
            {
                using var reader = XmlReader.Create(stream, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4096
                });
                if (reader.MoveToContent() != XmlNodeType.Element || reader.Name != "voiceSettings" || reader.NamespaceURI.Length != 0)
                    throw new InvalidDataException("Expected scoped voice settings.");
                for (int i = 0; i < reader.AttributeCount; i++)
                {
                    reader.MoveToAttribute(i);
                    if (reader.NamespaceURI.Length != 0 || !Attributes.Contains(reader.Name))
                        throw new InvalidDataException("Unknown settings attribute.");
                }
                reader.MoveToElement();
                if (reader.GetAttribute("version") != "1") throw new InvalidDataException("Unsupported settings schema version.");
                long revision = XmlConvert.ToInt64(reader.GetAttribute("revision") ?? throw new InvalidDataException("Missing settings revision."));
                if (revision < 1) throw new InvalidDataException("Invalid settings revision.");
                string? speaker = reader.GetAttribute("speaker");
                string? rate = reader.GetAttribute("rate"), volume = reader.GetAttribute("volume"), audioPolicy = reader.GetAttribute("audioPolicy"),
                    duckPercent = reader.GetAttribute("duckPercent"), theme = reader.GetAttribute("theme"), fontSize = reader.GetAttribute("fontSize"),
                    pillTransparency = reader.GetAttribute("pillTransparency"), meetingAudio = reader.GetAttribute("meetingAudio"),
                    meetingDuckPercent = reader.GetAttribute("meetingDuckPercent");
                var values = new VoiceOverrides(speaker == null ? null : XmlConvert.ToBoolean(speaker),
                    reader.GetAttribute("voice"),
                    rate == null ? null : XmlConvert.ToInt32(rate), volume == null ? null : XmlConvert.ToInt32(volume),
                    audioPolicy == null ? null : XmlConvert.ToInt32(audioPolicy), duckPercent == null ? null : XmlConvert.ToInt32(duckPercent),
                    theme == null ? null : XmlConvert.ToInt32(theme), fontSize == null ? null : XmlConvert.ToInt32(fontSize),
                                        reader.GetAttribute("pillColor"), pillTransparency == null ? null : XmlConvert.ToInt32(pillTransparency),
                    ParseHoldKey(reader.GetAttribute("holdKey")), ParseQueuePolicy(reader.GetAttribute("queuePolicy")),
                    meetingAudio == null ? null : XmlConvert.ToInt32(meetingAudio),
                    meetingDuckPercent == null ? null : XmlConvert.ToInt32(meetingDuckPercent),
                    ParseMicMode(reader.GetAttribute("micMode")),
                    reader.GetAttribute("autoSend") is string autoSend ? XmlConvert.ToBoolean(autoSend) : (bool?)null,
                    reader.GetAttribute("livePreview") is string livePreview ? XmlConvert.ToBoolean(livePreview) : (bool?)null,
                    reader.GetAttribute("recordLimit") is string recordLimit ? XmlConvert.ToInt32(recordLimit) : (int?)null,
                    ParseRecordingSource(reader.GetAttribute("recordingSource")),
                    ReadPath(reader.GetAttribute("transcriptionEngine")), ReadPath(reader.GetAttribute("transcriptionModel")),
                    reader.GetAttribute("showReader") is string showReader ? XmlConvert.ToBoolean(showReader) : (bool?)null,
                    reader.GetAttribute("fastTranscription") is string fastTranscription ? XmlConvert.ToBoolean(fastTranscription) : (bool?)null,
                    reader.GetAttribute("bringForward") is string bringForward ? XmlConvert.ToBoolean(bringForward) : (bool?)null,
                    reader.GetAttribute("voiceFeatures") is string voiceFeatures ? XmlConvert.ToBoolean(voiceFeatures) : (bool?)null);
                bool empty = reader.IsEmptyElement;
                reader.ReadStartElement();
                if (!empty) reader.ReadEndElement();
                if (reader.MoveToContent() != XmlNodeType.None) throw new InvalidDataException("Trailing settings data.");
                return new VoiceScopeSnapshot(revision, values);
            }
            catch (Exception ex) when (ex is XmlException || ex is FormatException || ex is ArgumentException || ex is OverflowException)
            {
                throw new InvalidDataException("Malformed scoped voice settings.", ex);
            }
        }
    }

    private static HoldGestureKey? ParseHoldKey(string? value) => value switch
    {
        null => null,
        "LeftCtrl" => HoldGestureKey.LeftCtrl,
        "RightCtrl" => HoldGestureKey.RightCtrl,
        _ => throw new InvalidDataException("Invalid stored hold key.")
    };

    private static VoiceReplyQueuePolicy? ParseQueuePolicy(string? value) => value switch
    {
        null => null,
        "FinishCurrentThenLatest" => VoiceReplyQueuePolicy.FinishCurrentThenLatest,
        "SwitchImmediatelyToLatest" => VoiceReplyQueuePolicy.SwitchImmediatelyToLatest,
        "ReadEveryReplyInOrder" => VoiceReplyQueuePolicy.ReadEveryReplyInOrder,
        _ => throw new InvalidDataException("Invalid stored reply queue policy.")
    };

    private static string? ReadPath(string? value) => value == null ? null : VoiceOverrides.IsTranscriptionPath(value) ? value : throw new InvalidDataException("Invalid stored transcription path.");

    private static RecordingSource? ParseRecordingSource(string? value) => value switch
    {
        null => null,
        "Microphone" => VsCopilotChatVoice.Settings.RecordingSource.Microphone,
        "ComputerAudio" => VsCopilotChatVoice.Settings.RecordingSource.ComputerAudio,
        _ => throw new InvalidDataException("Invalid stored recording source.")
    };

    private static MicRecordingMode? ParseMicMode(string? value) => value switch
    {
        null => null,
        "Toggle" => MicRecordingMode.Toggle,
        "Hold" => MicRecordingMode.Hold,
        _ => throw new InvalidDataException("Invalid stored Mic recording mode.")
    };

    private static void Save(string path, VoiceScopeSnapshot snapshot)
    {
        string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        Exception? failure = null;
        bool created = false;
        try
        {
            try
            {
                using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    created = true;
                    using var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false, true), CloseOutput = false });
                    writer.WriteStartElement("voiceSettings");
                    writer.WriteAttributeString("version", "1");
                    writer.WriteAttributeString("revision", snapshot.Revision.ToString(CultureInfo.InvariantCulture));
                    VoiceOverrides values = snapshot.Values;
                    if (values.SpeakerEnabled.HasValue) writer.WriteAttributeString("speaker", XmlConvert.ToString(values.SpeakerEnabled.Value));
                    if (values.VoiceName != null) writer.WriteAttributeString("voice", values.VoiceName);
                    if (values.Rate.HasValue) writer.WriteAttributeString("rate", XmlConvert.ToString(values.Rate.Value));
                    if (values.Volume.HasValue) writer.WriteAttributeString("volume", XmlConvert.ToString(values.Volume.Value));
                    if (values.AudioPolicy.HasValue) writer.WriteAttributeString("audioPolicy", XmlConvert.ToString(values.AudioPolicy.Value));
                    if (values.DuckPercent.HasValue) writer.WriteAttributeString("duckPercent", XmlConvert.ToString(values.DuckPercent.Value));
                    if (values.Theme.HasValue) writer.WriteAttributeString("theme", XmlConvert.ToString(values.Theme.Value));
                    if (values.FontSize.HasValue) writer.WriteAttributeString("fontSize", XmlConvert.ToString(values.FontSize.Value));
                    if (values.PillColor != null) writer.WriteAttributeString("pillColor", values.PillColor);
                    if (values.PillTransparency.HasValue) writer.WriteAttributeString("pillTransparency", XmlConvert.ToString(values.PillTransparency.Value));
                    if (values.HoldKey.HasValue) writer.WriteAttributeString("holdKey", values.HoldKey.Value.ToString());
                    if (values.QueuePolicy.HasValue) writer.WriteAttributeString("queuePolicy", values.QueuePolicy.Value.ToString());
                    if (values.MeetingAudio.HasValue) writer.WriteAttributeString("meetingAudio", XmlConvert.ToString(values.MeetingAudio.Value));
                    if (values.MeetingDuckPercent.HasValue) writer.WriteAttributeString("meetingDuckPercent", XmlConvert.ToString(values.MeetingDuckPercent.Value));
                    if (values.MicMode.HasValue) writer.WriteAttributeString("micMode", values.MicMode.Value.ToString());
                    if (values.AutoSend.HasValue) writer.WriteAttributeString("autoSend", XmlConvert.ToString(values.AutoSend.Value));
                    if (values.LivePreview.HasValue) writer.WriteAttributeString("livePreview", XmlConvert.ToString(values.LivePreview.Value));
                    if (values.ShowReader.HasValue) writer.WriteAttributeString("showReader", XmlConvert.ToString(values.ShowReader.Value));
                    if (values.RecordLimit.HasValue) writer.WriteAttributeString("recordLimit", XmlConvert.ToString(values.RecordLimit.Value));
                    if (values.RecordingSource.HasValue) writer.WriteAttributeString("recordingSource", values.RecordingSource.Value.ToString());
                    if (values.TranscriptionEngine != null) writer.WriteAttributeString("transcriptionEngine", values.TranscriptionEngine);
                    if (values.TranscriptionModel != null) writer.WriteAttributeString("transcriptionModel", values.TranscriptionModel);
                    if (values.FastTranscription.HasValue) writer.WriteAttributeString("fastTranscription", XmlConvert.ToString(values.FastTranscription.Value));
                    if (values.BringForward.HasValue) writer.WriteAttributeString("bringForward", XmlConvert.ToString(values.BringForward.Value));
                    if (values.VoiceFeatures.HasValue) writer.WriteAttributeString("voiceFeatures", XmlConvert.ToString(values.VoiceFeatures.Value));
                    writer.WriteEndElement();
                    writer.Flush();
                    stream.Flush(true);
                }
                AtomicFileReplace.Publish(pending, path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is XmlException || ex is ArgumentException)
            {
                failure = ex;
                throw;
            }
        }
        finally
        {
            try { if (created) File.Delete(pending); }
            catch (Exception cleanup) when (cleanup is IOException || cleanup is UnauthorizedAccessException)
            {
                if (failure != null) throw new AggregateException("Settings save and temporary-file cleanup failed.", failure, cleanup);
                throw;
            }
        }
    }

    internal IDisposable Watch(string? solution, Action<bool> changed, Action<Exception> failed)
    {
        if (changed == null) throw new ArgumentNullException(nameof(changed));
        if (failed == null) throw new ArgumentNullException(nameof(failed));
        string? solutionName = solution == null ? null : Path.GetFileName(SolutionPath(solution));
        Directory.CreateDirectory(root);
        return new SettingsMonitor(root, solutionName, changed, failed);
    }

    private sealed class SettingsMonitor : IDisposable
    {
        private readonly object lifetime = new object();
        private readonly FileSystemWatcher watcher;
        private readonly string? solutionName;
        private readonly Action<bool> changed;
        private readonly Action<Exception> failed;
        private bool disposed;

        internal SettingsMonitor(string root, string? solutionName, Action<bool> changed, Action<Exception> failed)
        {
            this.solutionName = solutionName;
            this.changed = changed;
            this.failed = failed;
            watcher = new FileSystemWatcher(root, "*.xml") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
            watcher.Changed += OnChanged;
            watcher.Created += OnChanged;
            watcher.Deleted += OnChanged;
            watcher.Renamed += OnRenamed;
            watcher.Error += OnError;
            try { watcher.EnableRaisingEvents = true; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                watcher.Dispose();
                throw;
            }
        }

        private void Notify(string? name)
        {
            lock (lifetime)
            {
                if (disposed) return;
                if (string.Equals(name, "global.xml", StringComparison.OrdinalIgnoreCase)) changed(true);
                else if (solutionName != null && string.Equals(name, solutionName, StringComparison.OrdinalIgnoreCase)) changed(false);
            }
        }

        private void OnChanged(object sender, FileSystemEventArgs e) => Notify(e.Name);
        private void OnRenamed(object sender, RenamedEventArgs e) { Notify(e.OldName); Notify(e.Name); }
        private void OnError(object sender, ErrorEventArgs e)
        {
            lock (lifetime) { if (!disposed) failed(e.GetException()); }
        }

        public void Dispose()
        {
            lock (lifetime) { if (disposed) return; disposed = true; }
            watcher.Dispose();
        }
    }
}