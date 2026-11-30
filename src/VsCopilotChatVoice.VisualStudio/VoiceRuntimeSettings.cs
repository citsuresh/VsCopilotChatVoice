using System;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.Settings;
using VsCopilotChatVoice.Speech;
using VsCopilotChatVoice.Transcription;

namespace VsCopilotChatVoice.VisualStudio;

internal sealed class VoiceAppearanceSettings
{
    internal int Theme { get; }
    internal double FontSize { get; }
    internal VoiceAppearanceSettings(int theme, double fontSize)
    {
        if (theme < 0 || theme > 3) throw new ArgumentOutOfRangeException(nameof(theme));
        if (fontSize < 10 || fontSize > 28) throw new ArgumentOutOfRangeException(nameof(fontSize));
        Theme = theme; FontSize = fontSize;
    }
}

internal static class VoiceRuntimeSettings
{
    private static readonly object Sync = new object();
    private static SpeechOptionsSnapshot speech = new SpeechOptionsSnapshot("", 0, 100);
    private static AudioPolicySettings audio = new AudioPolicySettings(OtherAudioPolicy.Off, 25);
    private static VoiceAppearanceSettings appearance = new VoiceAppearanceSettings(0, 13);
    private static InputPillStyle pillStyle = new InputPillStyle(VoiceOverrides.DefaultPillColor, VoiceOverrides.DefaultPillTransparency);
    private static bool speakerEnabled;
    private static VoiceReplyQueuePolicy queuePolicy = VoiceReplyQueuePolicy.FinishCurrentThenLatest;
    private static MicRecordingMode micMode = MicRecordingMode.Toggle;
    private static bool autoSend;
    private static bool livePreview;
    private static bool showReader = true;
    private static int recordLimit = VoiceOverrides.DefaultRecordLimit;
    private static RecordingSource recordingSource = RecordingSource.Microphone;
    private static TranscriptionSetupState transcription = TranscriptionSetup.Evaluate(null, null);
    private static MeetingAudioSettings meetingAudio = new MeetingAudioSettings(MeetingAudioMode.Mute, 25);
    internal static event EventHandler? Changed;

    internal static SpeechOptionsSnapshot Speech
    {
        get { lock (Sync) return speech; }
    }

    internal static InputPillStyle PillStyle
    {
        get { lock (Sync) return pillStyle; }
    }

    internal static AudioPolicySettings Audio
    {
        get { lock (Sync) return audio; }
    }

    internal static VoiceAppearanceSettings Appearance
    {
        get { lock (Sync) return appearance; }
    }

    internal static bool SpeakerEnabled
    {
        get { lock (Sync) return speakerEnabled; }
    }

    internal static VoiceReplyQueuePolicy QueuePolicy
    {
        get { lock (Sync) return queuePolicy; }
    }

    internal static MicRecordingMode MicMode
    {
        get { lock (Sync) return micMode; }
    }

    // The effective "send after inserting" choice. Off until a settings load says otherwise.
    internal static bool AutoSend
    {
        get { lock (Sync) return autoSend; }
    }

    // The effective "show live transcript while recording" choice. Off until a settings load says otherwise.
    // Whether the Reader window is shown while read aloud speaks (on by default; off keeps reading in the background).
    internal static bool ShowReader
    {
        get { lock (Sync) return showReader; }
    }

    internal static bool LivePreview
    {
        get { lock (Sync) return livePreview; }
    }

    // The effective recording source: the microphone (default) or the computer's own audio output.
    internal static RecordingSource RecordingSource
    {
        get { lock (Sync) return recordingSource; }
    }

    // Whether the Whisper engine and model chosen in Settings are usable, and the sentence that says why not. Dictation (the Mic button and the
    // recording key) is available only when this is Ready; the files are checked each time the settings are refreshed.
    internal static TranscriptionSetupState Transcription
    {
        get { lock (Sync) return transcription; }
    }

    // The effective longest recording in seconds.
    internal static int RecordLimit
    {
        get { lock (Sync) return recordLimit; }
    }

    internal static MeetingAudioSettings MeetingAudio
    {
        get { lock (Sync) return meetingAudio; }
    }

    internal static void SetAppearance(VoiceAppearanceSettings value)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        lock (Sync) appearance = value;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    internal static void SetMeetingAudio(MeetingAudioSettings value)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        lock (Sync) meetingAudio = value;
    }

    internal static void SetAudio(AudioPolicySettings value)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        lock (Sync) audio = value;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    internal static void Set(EffectiveVoiceSettings effective, AudioPolicySettings audioSettings)
    {
        if (effective == null) throw new ArgumentNullException(nameof(effective));
        if (audioSettings == null) throw new ArgumentNullException(nameof(audioSettings));
        lock (Sync)
        {
            SetEffective(effective, audioSettings);
        }
        Changed?.Invoke(null, EventArgs.Empty);
    }

    internal static EffectiveVoiceSettings Refresh(ScopedSettingsStore store, string? solutionPath, VoiceOverrides window)
    {
        if (store == null) throw new ArgumentNullException(nameof(store));
        if (window == null) throw new ArgumentNullException(nameof(window));
        EffectiveVoiceSettings effective = store.Load(solutionPath, window);
        var audioSettings = new AudioPolicySettings((OtherAudioPolicy)effective.AudioPolicy.Value, effective.DuckPercent.Value);
        var appearanceSettings = new VoiceAppearanceSettings(effective.Theme.Value, effective.FontSize.Value);
        lock (Sync)
        {
            SetEffective(effective, audioSettings);
            appearance = appearanceSettings;
        }
        Changed?.Invoke(null, EventArgs.Empty);
        return effective;
    }

    private static void SetEffective(EffectiveVoiceSettings effective, AudioPolicySettings audioSettings)
    {
        speech = new SpeechOptionsSnapshot(effective.VoiceName.Value, effective.Rate.Value, effective.Volume.Value);
        speakerEnabled = effective.SpeakerEnabled.Value;
        queuePolicy = effective.QueuePolicy.Value;
        micMode = effective.MicMode.Value;
        autoSend = effective.AutoSend.Value;
        livePreview = effective.LivePreview.Value;
        showReader = effective.ShowReader.Value;
        recordLimit = effective.RecordLimit.Value;
        recordingSource = effective.RecordingSource.Value;
        pillStyle = new InputPillStyle(effective.PillColor.Value.Length == 0 ? VoiceOverrides.DefaultPillColor : effective.PillColor.Value, effective.PillTransparency.Value);
        transcription = TranscriptionSetup.Evaluate(effective.TranscriptionEngine.Value, effective.TranscriptionModel.Value);
        meetingAudio = new MeetingAudioSettings((MeetingAudioMode)effective.MeetingAudio.Value, effective.MeetingDuckPercent.Value);
        audio = audioSettings;
    }
}
