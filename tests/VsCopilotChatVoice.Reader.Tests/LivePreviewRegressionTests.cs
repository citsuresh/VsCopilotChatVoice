#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.InputController;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.VoiceRunner;

// The opt-in live transcript: the Start flag, preview text bounds, the pill protocol line, the pill model and controller sizing,
// the in-memory audio copy and the interim loop (with a fake engine). Nothing here records, runs whisper or shows a window.
internal static class LivePreviewRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Rejects<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { assertions++; return; }
        throw new InvalidOperationException(message);
    }

    internal static int Run()
    {
        string temp = Path.Combine(Path.GetTempPath(), "vcv-live-preview-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            StartFlags();
            TextBounds();
            ProtocolLine();
            Model();
            ControllerSizing();
            Bridge();
            Buffer(temp);
            Loop(temp);
            Console.WriteLine("Live preview regression checks passed: " + assertions + " assertions.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Live preview regression failed: " + error.Message);
            return 1;
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static void StartFlags()
    {
        Guid session = Guid.NewGuid();
        foreach (var (send, preview, suffix) in new[] { (false, false, ""), (true, false, "|1"), (false, true, "|2"), (true, true, "|3") })
        {
            var message = new InputMessage(InputMessageKind.Start, session, 3, 42, 0x1234, null, send, preview);
            string frame = InputControllerProtocol.Format(message);
            Check(frame.EndsWith("|" + 0x1234 + suffix, StringComparison.Ordinal) && frame.Length <= InputControllerProtocol.MaximumFrameBytes,
                "Start flags were not formatted as " + (suffix.Length == 0 ? "absent" : suffix) + ".");
            InputMessage parsed = InputControllerProtocol.Parse(frame);
            Check(parsed.AutoSend == send && parsed.LivePreview == preview && parsed.WindowHandle == 0x1234, "Start flags did not round-trip: " + suffix);
        }
        string start = InputControllerProtocol.Format(new InputMessage(InputMessageKind.Start, session, 3, 42, 0x1234));
        foreach (string bad in new[] { "0", "8", "12", "02", " 2", "2 ", "+2", "" })
            Rejects<InvalidDataException>(() => InputControllerProtocol.Parse(start + "|" + bad), "Invalid Start flags accepted: '" + bad + "'.");
        string stop = InputControllerProtocol.Format(new InputMessage(InputMessageKind.Stop, session, 3, 42));
        Rejects<InvalidDataException>(() => InputControllerProtocol.Parse(stop + "|5|2"), "A Stop frame carried the preview flag.");
        Rejects<ArgumentException>(() => new InputMessage(InputMessageKind.Start, session, 3, 42, null, null, false, true), "Preview without the origin window was accepted.");
        Rejects<ArgumentException>(() => new InputMessage(InputMessageKind.Stop, session, 3, 42, null, null, false, true), "Preview on Stop was accepted.");
    }

    private static void TextBounds()
    {
        Check(PillPreviewText.Normalize(null) == "" && PillPreviewText.Normalize(" \r\n\t ") == "", "Blank text was not empty.");
        Check(PillPreviewText.Normalize("  hello\r\n  world\t again ") == "hello world again", "Whitespace did not collapse.");
        Check(PillPreviewText.Normalize("a\u0007b​c\u001Bd") == "abcd", "Control or format characters survived.");
        Check(PillPreviewText.Normalize("ok 😀 x \uD83D y \uDE00 z") == "ok 😀 x y z", "Surrogates were not kept whole or dropped when broken.");
        string words = string.Join(" ", Enumerable.Range(0, 300).Select(i => "word" + i));
        string tail = PillPreviewText.Normalize(words);
        Check(tail.Length <= PillPreviewText.MaximumCharacters && tail[0] == '…' && tail.EndsWith("word299", StringComparison.Ordinal) &&
            tail.Substring(1).StartsWith("word", StringComparison.Ordinal), "Long text did not keep the newest whole words behind an ellipsis.");
        Check(PillPreviewText.IsAcceptable(tail) && PillPreviewText.Normalize(tail) == tail, "Normalized long text is not stable.");
        string wide = string.Concat(Enumerable.Repeat("漢字 ", 600));
        string wideTail = PillPreviewText.Normalize(wide);
        Check(Encoding.UTF8.GetByteCount(wideTail) <= PillPreviewText.MaximumUtf8Bytes && PillPreviewText.IsAcceptable(wideTail), "Wide text exceeded the byte bound.");
        string emoji = string.Concat(Enumerable.Repeat("😀", 500));
        string emojiTail = PillPreviewText.Normalize(emoji);
        Check(!char.IsLowSurrogate(emojiTail[1]) && PillPreviewText.IsAcceptable(emojiTail), "Truncation split a surrogate pair.");
        Check(!PillPreviewText.IsAcceptable("") && !PillPreviewText.IsAcceptable("a  b") && !PillPreviewText.IsAcceptable(" a") &&
            !PillPreviewText.IsAcceptable("a\nb") && !PillPreviewText.IsAcceptable(new string('x', PillPreviewText.MaximumCharacters + 1)),
            "Un-normalized or oversized text was acceptable.");
    }

    private static void ProtocolLine()
    {
        Guid id = Guid.NewGuid();
        Check(!PillPreviewText.TryBuildLine(Guid.Empty, "hello", out _) && !PillPreviewText.TryBuildLine(id, "  \n ", out _), "A preview line was built without id or text.");
        foreach (string text in new[] { "hello world", "café 漢字 😀", string.Join(" ", Enumerable.Range(0, 400).Select(i => "w" + i)) })
        {
            Check(PillPreviewText.TryBuildLine(id, text, out string line) && line.Length <= PillHostProtocol.MaximumInputLineLength, "A preview line was not built.");
            Check(PillHostProtocol.TryParse(line, out PillHostCommand command) && command.Kind == PillHostCommandKind.Preview && command.RequestId == id &&
                command.Text == PillPreviewText.Normalize(text), "A preview line did not round-trip.");
        }
        string Encode(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
        string head = "preview " + id.ToString("D") + " ";
        foreach (string bad in new[]
        {
            head + Encode("a  b"), head + Encode(" lead"), head + Encode("line\nbreak"), head + Encode("bell\u0007"),
            head + Convert.ToBase64String(new byte[] { 0xC3, 0x28 }), head + "aGk", head + "aGk= ", head + "aGl=", head + "!!!!",
            head + Encode(new string('x', PillPreviewText.MaximumCharacters + 1)), "preview " + Guid.Empty.ToString("D") + " " + Encode("hi"),
            "preview " + id.ToString("D"), head + Encode("hi") + " extra", head.TrimEnd(), "preview  " + id.ToString("D") + " " + Encode("hi"),
        })
            Check(!PillHostProtocol.TryParse(bad, out _), "A malformed preview line was accepted: " + (bad.Length > 60 ? bad.Substring(0, 60) : bad));
        Check(!PillHostProtocol.TryParse("ready " + id.ToString("D") + new string(' ', 1) + new string('x', 200), out _) &&
            !PillHostProtocol.TryParse("level " + new string('1', 300), out _), "A long non-preview line was accepted.");
        Check(!PillHostProtocol.TryParse(head + new string('A', PillHostProtocol.MaximumInputLineLength), out _), "An oversized preview line was accepted.");
    }

    private static void Model()
    {
        var model = new PillModel();
        Guid id = Guid.NewGuid(), other = Guid.NewGuid();
        model.Start(id, PillHint.None, 0);
        Check(!model.Preview(id, "early"), "Preview was accepted before capture was ready.");
        model.Ready(id);
        Check(model.Preview(id, "hello there") && model.Current.HasPreview && model.Current.Preview == "hello there", "Preview was not shown while Listening.");
        Check(!model.Preview(id, "hello there"), "An identical preview counted as a change.");
        Check(!model.Preview(other, "stale") && model.Current.Preview == "hello there", "A preview for another request was shown.");
        Check(!model.Preview(id, "a  b") && model.Current.Preview == "hello there", "Un-normalized preview text was accepted.");
        model.Level(id, 0.5);
        Check(model.Current.Preview == "hello there" && model.Current.Level == 0.5, "A level update dropped the preview.");
        model.Transcribing(id);
        Check(model.Current.State == PillState.Transcribing && model.Current.HasPreview, "The preview was not kept while transcribing.");
        Check(!model.Preview(id, "late"), "A late preview changed the text after Stop.");
        model.Committing(id);
        Check(!model.Current.HasPreview && model.Current.Preview.Length == 0, "The preview outlived the transcription.");
        foreach (Func<PillModel, Guid, bool> end in new Func<PillModel, Guid, bool>[] { (m, r) => m.Cancel(r, 0), (m, r) => m.Fail(r, PillFailure.Timeout, 0) })
        {
            var next = new PillModel();
            Guid request = Guid.NewGuid();
            next.Start(request, PillHint.None, 0); next.Ready(request); next.Preview(request, "words");
            end(next, request);
            Check(!next.Current.HasPreview && next.Current.Preview.Length == 0, "A cancel or failure notice kept the preview.");
        }
    }

    private sealed class Surface : IPillSurface
    {
        internal PillPresentation? Last;
        public void Apply(PillPresentation presentation, PillPlacementResult placement, PillAppearanceResult appearance, bool advanceWaveform) => Last = presentation;
        public void Hide() { }
    }

    private static void ControllerSizing()
    {
        var sizes = new List<(double Width, double Height)>();
        PillPlacementInput Placement()
        {
            var input = new PillPlacementInput
            {
                Anchor = new PillRect(0, 0, 1000, 400), DraftKnown = true, VisibleArea = new PillRect(-100, -500, 1100, 600), DpiScale = 1,
            };
            return input;
        }
        var surface = new Surface();
        PillPlacementInput? last = null;
        var controller = new PillHostController(surface, () => last = Placement(), () => 0, PillAppearance.Resolve(null, 0.7, false),
            state => state == PillState.Listening ? 180 : 300, 32, previewWidthDip: 300, previewHeightDip: 85);
        Guid id = Guid.NewGuid();
        controller.Start(id, PillHint.None, 0);
        controller.Ready(id);
        Check(last != null && last.PillWidthDip == 180 && last.PillHeightDip == 32, "Listening without preview was not compact.");
        Check(controller.Preview(id, "first words"), "The controller did not redraw a preview.");
        Check(last!.PillWidthDip == 300 && last.PillHeightDip == 85 && surface.Last!.Preview == "first words", "The preview pill was not enlarged.");
        controller.Transcribing(id);
        Check(last.PillHeightDip == 85, "The preview pill shrank while the final pass ran.");
        controller.Committing(id);
        Check(last.PillHeightDip == 32, "The pill stayed enlarged after the preview ended.");

        var plain = new PillHostController(surface, () => last = Placement(), () => 0, PillAppearance.Resolve(null, 0.7, false),
            state => state == PillState.Listening ? 180 : 300, 32);
        Guid second = Guid.NewGuid();
        plain.Start(second, PillHint.None, 0); plain.Ready(second); plain.Preview(second, "words");
        Check(last.PillHeightDip == 32 && last.PillWidthDip == 180, "A surface without preview room was enlarged.");
    }

    private static void Bridge()
    {
        var lines = new List<string>();
        var bridge = new PillRunnerBridge(lines.Add);
        Check(!bridge.Preview("hello") && lines.Count == 0, "A preview was sent without an active request.");
        Guid id = bridge.Begin(PillHint.None);
        Check(bridge.Preview("  hello\n world ") && PillHostProtocol.TryParse(lines.Last(), out PillHostCommand command) &&
            command.Kind == PillHostCommandKind.Preview && command.RequestId == id && command.Text == "hello world", "The bridge did not send a normalized preview.");
        Check(!bridge.Preview(" \n ") && lines.Count == 2, "A blank preview was sent.");
        bridge.Cancel();
        Check(!bridge.Preview("after"), "A preview was sent after the request ended.");
    }

    private static void Buffer(string temp)
    {
        Rejects<ArgumentOutOfRangeException>(() => new LiveAudioBuffer(3), "An odd capacity was accepted.");
        var buffer = new LiveAudioBuffer(10);
        buffer.Append(new byte[] { 1, 2, 3, 4, 5, 6 }, 6);
        buffer.Append(new byte[] { 7, 8, 9, 10, 11, 12 }, 6);
        Check(buffer.Bytes == 10, "The buffer exceeded its capacity.");
        Check(buffer.SnapshotTail(4).SequenceEqual(new byte[] { 7, 8, 9, 10 }) && buffer.SnapshotTail(100).Length == 10, "The tail snapshot was wrong.");
        buffer.Append(new byte[] { 1, 2, 3 }, 3);
        Check(buffer.Bytes == 10, "A full buffer accepted more audio.");
        var odd = new LiveAudioBuffer(8);
        odd.Append(new byte[] { 1, 2, 3 }, 3);
        Check(odd.Bytes == 2, "A partial sample was kept.");

        string path = Path.Combine(temp, "probe.wav");
        LiveAudioBuffer.WriteWave(path, new byte[] { 1, 0, 2, 0 });
        byte[] wave = File.ReadAllBytes(path);
        Check(wave.Length == 48 && Encoding.ASCII.GetString(wave, 0, 4) == "RIFF" && BitConverter.ToInt32(wave, 4) == 40 &&
            Encoding.ASCII.GetString(wave, 8, 8) == "WAVEfmt " && BitConverter.ToInt32(wave, 24) == 16000 && BitConverter.ToInt16(wave, 34) == 16 &&
            BitConverter.ToInt32(wave, 40) == 4, "The interim WAV header was wrong.");
        Rejects<IOException>(() => LiveAudioBuffer.WriteWave(path, new byte[2]), "An existing WAV was overwritten.");
        File.Delete(path);
    }

    private static void Loop(string temp)
    {
        // Enough audio for passes: the fake engine checks the WAV it is given and answers with numbered text.
        var buffer = new LiveAudioBuffer(CaptureSession.BytesPerSecond * 30);
        buffer.Append(new byte[LivePreview.MinimumBytes], LivePreview.MinimumBytes);
        var shown = new List<string>();
        var seen = new List<string>();
        int calls = 0;
        TranscriptionResult Fake(string wave, CancellationToken token)
        {
            seen.Add(wave);
            Check(File.Exists(wave) && Path.GetDirectoryName(wave) == temp && Path.GetFileName(wave).StartsWith(RecordingHygiene.FilePrefix, StringComparison.Ordinal),
                "The interim WAV was not a swept recording file in the recording directory.");
            Check(new FileInfo(wave).Length == 44 + Math.Min(buffer.Bytes, LivePreview.WindowBytes), "The interim WAV did not hold the latest audio.");
            int n = Interlocked.Increment(ref calls);
            buffer.Append(new byte[LivePreview.MinimumNewBytes], LivePreview.MinimumNewBytes);
            return new TranscriptionResult(TranscriptionStatus.Succeeded, "pass " + n, "", 0);
        }
        using (var preview = new LivePreview(buffer, temp, Fake, shown.Add, CancellationToken.None, intervalMilliseconds: 20))
        {
            preview.Begin();
            SpinWait.SpinUntil(() => shown.Count >= 3, 5000);
            preview.Stop();
            Check(shown.Count >= 3 && shown[0] == "pass 1", "Interim passes were not shown.");
            int after = shown.Count;
            Thread.Sleep(100);
            Check(shown.Count == after, "A pass was shown after Stop.");
        }
        Check(seen.All(path => !File.Exists(path)) && Directory.GetFiles(temp).Length == 0, "Interim WAV files were left behind.");

        // Too little audio: no pass at all.
        var quiet = new LiveAudioBuffer(CaptureSession.BytesPerSecond * 30);
        quiet.Append(new byte[1000], 1000);
        int quietCalls = 0;
        using (var preview = new LivePreview(quiet, temp, (w, t) => { quietCalls++; return new TranscriptionResult(TranscriptionStatus.Succeeded, "x", "", 0); },
            _ => { }, CancellationToken.None, intervalMilliseconds: 20))
        {
            preview.Begin();
            Thread.Sleep(200);
        }
        Check(quietCalls == 0, "A pass ran on less than the minimum audio.");

        // Stop cancels a pass in flight promptly and the file is still removed; nothing is shown afterwards.
        var blocking = new LiveAudioBuffer(CaptureSession.BytesPerSecond * 30);
        blocking.Append(new byte[LivePreview.MinimumBytes], LivePreview.MinimumBytes);
        string? blockedWave = null;
        var entered = new ManualResetEventSlim();
        var blockedShown = new List<string>();
        var stopClock = System.Diagnostics.Stopwatch.StartNew();
        using (var preview = new LivePreview(blocking, temp, (w, t) =>
        {
            blockedWave = w; entered.Set();
            t.WaitHandle.WaitOne(10000);
            return new TranscriptionResult(TranscriptionStatus.Cancelled, "", "", -1);
        }, blockedShown.Add, CancellationToken.None, intervalMilliseconds: 20))
        {
            preview.Begin();
            Check(entered.Wait(5000), "The blocking pass did not start.");
            stopClock.Restart();
            preview.Stop();
            Check(stopClock.ElapsedMilliseconds < 2000, "Stop did not cancel the pass in flight promptly.");
        }
        Check(blockedWave != null && !File.Exists(blockedWave) && blockedShown.Count == 0, "A cancelled pass left a file or showed text.");

        // The owner's cancellation also ends the loop; repeated failures give up quietly.
        var cancelled = new CancellationTokenSource();
        int failures = 0;
        var traces = new List<string>();
        var failing = new LiveAudioBuffer(CaptureSession.BytesPerSecond * 30);
        failing.Append(new byte[LivePreview.MinimumBytes], LivePreview.MinimumBytes);
        using (var preview = new LivePreview(failing, temp, (w, t) =>
        {
            failing.Append(new byte[LivePreview.MinimumNewBytes], LivePreview.MinimumNewBytes);
            Interlocked.Increment(ref failures);
            throw new IOException("engine down");
        }, _ => { }, cancelled.Token, text => { lock (traces) traces.Add(text); }, intervalMilliseconds: 20))
        {
            preview.Begin();
            SpinWait.SpinUntil(() => { lock (traces) return traces.Any(t => t.StartsWith("live-preview gave-up", StringComparison.Ordinal)); }, 5000);
            Thread.Sleep(100);
            Check(failures == 3, "The preview did not give up after three failures: " + failures);
            lock (traces) Check(traces.All(t => !t.Contains("engine down")), "A trace carried an exception message.");
            cancelled.Cancel();
        }
        Check(Directory.GetFiles(temp).Length == 0, "Failed passes left files behind.");
    }
}
