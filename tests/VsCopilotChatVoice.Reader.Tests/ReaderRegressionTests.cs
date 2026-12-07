using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization.Json;
using System.Speech.Synthesis;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ReadAlongTrial;

internal static class ReadAlongNavigationTests
{
    private static int assertions;
    private static readonly string PreferenceFile = Path.Combine(Path.GetTempPath(), "ReadAlongPreference-" + Guid.NewGuid().ToString("N") + ".txt");
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    private static void VerifyOwnership()
    {
        Window owner = new Window { ShowActivated = false, ShowInTaskbar = false };
        try
        {
            IntPtr hwnd = new WindowInteropHelper(owner).EnsureHandle();
            MethodInfo parse = typeof(Program).GetMethod("ParseOwner", BindingFlags.Static | BindingFlags.NonPublic);
            Check((IntPtr)parse.Invoke(null, new object[] { "0x" + hwnd.ToInt64().ToString("X") }) == hwnd, "Live owner handle was not parsed");
            foreach (string invalid in new[] { null, "", "1234", "0x", "0x0", "0xBADHEX", "0x7FFFFFFFFFFFFFFF" })
            {
                bool rejected = false;
                try { parse.Invoke(null, new object[] { invalid }); }
                catch (TargetInvocationException ex) { rejected = ex.InnerException is ArgumentException; }
                Check(rejected, "Invalid or stale owner accepted: " + invalid);
            }
            ReaderWindow owned = new ReaderWindow(null, null, hwnd, null, PreferenceFile);
            try
            {
                Field<SpeechSynthesizer>(owned, "speech").SetOutputToNull();
                IntPtr child = new WindowInteropHelper(owned).EnsureHandle();
                Check(!owned.Topmost, "Overlay is desktop-topmost");
                Check(!owned.ShowInTaskbar, "Owned overlay has a separate taskbar button");
                Check(GetWindow(child, 4) == hwnd && new WindowInteropHelper(owned).Owner == hwnd, "Native owner is not the selected window");
                Check((GetWindowLong(child, -20) & 8) == 0, "Native topmost style is enabled");
            }
            finally { owned.Close(); }
        }
        finally { owner.Close(); }
    }

    private static T Field<T>(ReaderWindow window, string name)
    {
        return (T)typeof(ReaderWindow).GetField(name, Private).GetValue(window);
    }

    private static void Call(ReaderWindow window, string name, params object[] arguments)
    {
        typeof(ReaderWindow).GetMethod(name, Private).Invoke(window, arguments);
    }

    private static void Check(bool result, string description)
    {
        assertions++;
        if (!result) throw new InvalidOperationException(description);
    }

    private static FrameworkElement Find(DependencyObject root, string id)
    {
        FrameworkElement element = root as FrameworkElement;
        if (element != null && AutomationProperties.GetAutomationId(element) == id) return element;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            FrameworkElement found = Find(VisualTreeHelper.GetChild(root, i), id);
            if (found != null) return found;
        }
        return null;
    }

    private static void VerifyLayout(ReaderWindow window, double width, double height)
    {
        Border shell = (Border)window.Content;
        shell.Measure(new Size(width, height)); shell.Arrange(new Rect(0, 0, width, height)); shell.UpdateLayout();
        string[] ids = { "CloseReader", "FollowSpeech", "PreviousParagraph", "NextParagraph", "PreviousSentence", "PlaySample", "NextSentence", "StopSpeech" };
        foreach (string id in ids)
        {
            Button button = Find(shell, id) as Button;
            Check(button != null, "Missing grouped control: " + id);
            Point topLeft = button.TranslatePoint(new Point(), shell);
            Check(topLeft.X >= 0 && topLeft.Y >= 0 && topLeft.X + button.ActualWidth <= width && topLeft.Y + button.ActualHeight <= height, "Control clipped: " + id);
            button.ApplyTemplate();
            Border surface = button.Template.FindName("Surface", button) as Border;
            Check(surface != null && surface.CornerRadius.TopLeft >= 8, "Default square button template remains: " + id);
            Check(!String.IsNullOrEmpty(AutomationProperties.GetName(button)) && button.ToolTip != null, "Grouped button has no accessible label: " + id);
        }
        FrameworkElement transport = Find(shell, "SentenceTransport");
        FrameworkElement rail = Find(shell, "ParagraphNavigation");
        Button play = Field<Button>(window, "play");
        Point playPosition = play.TranslatePoint(new Point(), shell);
        Check(Math.Abs(playPosition.X + play.ActualWidth / 2 - width / 2) < 1, "Playback button is not centered");
        Check(Find(transport, "PreviousSentence") != null && Find(transport, "NextSentence") != null, "Sentence buttons are not beside playback");
        Check(Find(rail, "PreviousParagraph") != null && Find(rail, "NextParagraph") != null && Find(transport, "PreviousParagraph") == null, "Paragraph controls are not separate");
        Check(Find(transport, "StopSpeech") == null && Find(transport, "FollowSpeech") == null, "Stop/Follow remain crowded with playback");
        Check(Field<RichTextBox>(window, "reader").ActualHeight > 70, "Grouped controls leave too little reading space");
        foreach (string id in new[] { "ReplyConcise", "ReplyDetailed" })
        {
            RadioButton choice = Find(shell, id) as RadioButton;
            Check(choice != null && !String.IsNullOrEmpty(AutomationProperties.GetName(choice)), "Missing accessible reply-version choice");
            Point topLeft = choice.TranslatePoint(new Point(), shell);
            Check(topLeft.X >= 0 && topLeft.Y >= 0 && topLeft.X + choice.ActualWidth <= width && topLeft.Y + choice.ActualHeight <= height, "Reply-version selector is clipped");
        }
    }

    private static void WriteReply(string path, params ReplyBlock[] blocks)
    {
        using (Stream output = File.Create(path)) new DataContractJsonSerializer(typeof(List<ReplyBlock>)).WriteObject(output, new List<ReplyBlock>(blocks));
    }

    private static void VerifyVersions()
    {
        string detailed = Path.GetTempFileName(), concise = Path.GetTempFileName(), status = Path.GetTempFileName();
        ReaderWindow window = null;
        try
        {
            WriteReply(detailed,
                new ReplyBlock { Id = "a", Kind = "paragraph", Text = "Detailed alpha begins here. More detail follows." },
                new ReplyBlock { Id = "b", Kind = "paragraph", Text = "Detailed bravo has extra words. Another detailed sentence." });
            WriteReply(concise,
                new ReplyBlock { Id = "b", Kind = "paragraph", Text = "Brief bravo." },
                new ReplyBlock { Id = "a", Kind = "paragraph", Text = "Brief alpha." });
            string originalDetailed = File.ReadAllText(detailed), originalConcise = File.ReadAllText(concise);
            window = new ReaderWindow(status, detailed, IntPtr.Zero, concise, PreferenceFile);
            Field<SpeechSynthesizer>(window, "speech").SetOutputToNull();
            Check(!Field<bool>(window, "concise") && Field<RadioButton>(window, "detailedChoice").IsChecked == true, "Default reply version is not Detailed");
            Check(Field<RadioButton>(window, "conciseChoice").IsEnabled, "Supplied Concise version is unavailable");
            VerifyLayout(window, 520, 370); VerifyLayout(window, 420, 280);
            List<Segment> detailedSegments = Field<List<Segment>>(window, "segments");
            int middle = detailedSegments[1].Spoken.IndexOf("extra", StringComparison.Ordinal);
            Call(window, "Seek", new ReadingPosition(1, middle), true);
            Prompt oldPrompt = Field<Prompt>(window, "activePrompt");
            Call(window, "SwitchVersion", true);
            Check(Field<string>(window, "phase") == "paused" && Field<Prompt>(window, "activePrompt") == null, "Speaking version switch did not pause/cancel");
            Check(Field<int>(window, "index") == 0 && Field<List<Segment>>(window, "segments")[0].Id == "b", "Version switch did not map by section ID");
            Check(Field<int>(window, "positionOffset") == 0 && Field<WordAnchor>(window, "activeWord").Display.Text == "Brief", "Version switch did not highlight the matching section start");
            Check(Field<RichTextBox>(window, "reader").Document == Field<FlowDocument>(window, "conciseDocument"), "Concise document was not displayed");
            Check(Field<RadioButton>(window, "conciseChoice").IsChecked == true && Field<RadioButton>(window, "detailedChoice").IsChecked == false, "Version selection state is incorrect");
            Check(File.ReadAllText(status).Contains("version=Concise"), "Status did not report Concise version");
            DateTime settled = DateTime.UtcNow.AddMilliseconds(300);
            PumpUntil(delegate { return DateTime.UtcNow >= settled; }, TimeSpan.FromSeconds(3));
            Check(Field<string>(window, "phase") == "paused" && Field<int>(window, "index") == 0 && Field<Prompt>(window, "activePrompt") == null, "Obsolete callbacks changed the selected version");

            ReaderWindow targetWindow = window;
            int progress = 0;
            Field<SpeechSynthesizer>(window, "speech").SpeakProgress += delegate(object sender, SpeakProgressEventArgs e)
            {
                targetWindow.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!Object.ReferenceEquals(e.Prompt, Field<Prompt>(targetWindow, "activePrompt"))) return;
                    List<Segment> current = Field<List<Segment>>(targetWindow, "segments");
                    int index = Field<int>(targetWindow, "index");
                    WordAnchor expected = current[index].FindWord(Field<int>(targetWindow, "promptOffset") + e.CharacterPosition);
                    if (expected == null) return;
                    Check(Object.ReferenceEquals(Field<WordAnchor>(targetWindow, "activeWord"), expected), "Version speech highlighted a word from another version");
                    progress++;
                }));
            };
            Call(window, "TogglePlayback");
            Check(Field<string>(window, "phase") == "speaking" && Field<int>(window, "promptOffset") == 0, "Play did not start the selected version");
            Prompt currentPrompt = Field<Prompt>(window, "activePrompt");
            Check(!Object.ReferenceEquals(oldPrompt, currentPrompt), "Version switch reused obsolete prompt");
            Call(window, "SwitchVersion", true);
            Check(Object.ReferenceEquals(currentPrompt, Field<Prompt>(window, "activePrompt")), "Selecting the current version restarted speech");
            PumpUntil(delegate { return Field<string>(targetWindow, "phase") == "finished"; }, TimeSpan.FromSeconds(15));
            Check(progress >= 4, "Selected-version speech progression not exercised");
            Call(window, "SwitchVersion", false);
            Check(Field<string>(window, "phase") == "paused" && Field<int>(window, "index") == 0 && !Field<bool>(window, "concise"), "Finished switch did not map the final section");
            Check(Field<RichTextBox>(window, "reader").Document == Field<FlowDocument>(window, "detailedDocument"), "Detailed document was not restored");
            Check(Field<FlowDocument>(window, "conciseDocument").Blocks.FirstBlock.Background == null, "Old version paragraph acquired unexpected highlighting");
            Call(window, "Start"); Call(window, "PauseResume");
            Call(window, "SwitchVersion", true);
            Check(Field<string>(window, "phase") == "paused" && Field<Prompt>(window, "activePrompt") == null, "Paused version switch resumed speech");
            Call(window, "Stop"); Call(window, "SwitchVersion", false);
            Check(Field<string>(window, "phase") == "paused", "Stopped version switch failed to await Play");
            for (int i = 0; i < 6; i++)
            {
                bool selected = i % 2 == 0;
                Call(window, "SwitchVersion", selected);
                Check(Field<bool>(window, "concise") == selected && Field<Prompt>(window, "activePrompt") == null, "Rapid switch lost state or started speech");
                Check(Field<List<Segment>>(window, "segments")[Field<int>(window, "index")].Id == "a", "Rapid switch lost matching section");
            }
            Check(originalDetailed == File.ReadAllText(detailed) && originalConcise == File.ReadAllText(concise), "Switching mutated source reply files");
            Check(File.ReadAllText(status).Contains("version=Detailed"), "Status did not return to Detailed");

            DocumentBuilder.ValidateVersions(detailedSegments, Field<List<Segment>>(window, "conciseSegments"));
            foreach (List<Segment> invalid in new[] { new List<Segment> { new Segment { Id = "a" } }, new List<Segment> { new Segment { Id = "a" }, new Segment { Id = "missing" } }, new List<Segment> { new Segment { Id = "a" }, new Segment { Id = "a" } } })
            {
                bool rejected = false;
                try { DocumentBuilder.ValidateVersions(detailedSegments, invalid); }
                catch (ArgumentException) { rejected = true; }
                Check(rejected, "Unmatched version sections accepted");
            }
        }
        finally
        {
            if (window != null) window.Close();
            File.Delete(detailed); File.Delete(concise); File.Delete(status);
        }
    }

    private static void VerifyTransitions()
    {
        ReaderWindow animated = new ReaderWindow(null, null, IntPtr.Zero, null, PreferenceFile) { Left = -10000, Top = -10000 };
        bool ended = false;
        animated.Closed += delegate { ended = true; };
        Field<SpeechSynthesizer>(animated, "speech").SetOutputToNull();
        try
        {
            animated.Show();
            Check(Field<string>(animated, "phase") == "speaking", "Animated entrance did not auto-play");
            PumpUntil(delegate { return animated.Opacity > 0.999 && ((TranslateTransform)((Border)animated.Content).RenderTransform).Y < 0.01; }, TimeSpan.FromSeconds(3));
            Check(((SolidColorBrush)((Border)animated.Content).Background).Color.A == 255, "Animation left pale yellow translucent");
            Call(animated, "TogglePlayback");
            Check(Field<string>(animated, "phase") == "paused" && AutomationProperties.GetName(Field<Button>(animated, "play")) == "Resume", "Combined button failed to pause");
            Call(animated, "TogglePlayback");
            Check(Field<string>(animated, "phase") == "speaking" && AutomationProperties.GetName(Field<Button>(animated, "play")) == "Pause", "Combined button failed to resume");
            animated.Close();
            if (SystemParameters.ClientAreaAnimation)
            {
                Check(!ended && Field<string>(animated, "phase") == "closing", "Close did not defer for animation");
                Check(Field<Prompt>(animated, "activePrompt") == null && !((UIElement)animated.Content).IsEnabled, "Close did not cancel speech and disable input immediately");
                animated.Close();
            }
            PumpUntil(delegate { return ended; }, TimeSpan.FromSeconds(3));
            Check(Field<string>(animated, "phase") == "closed", "Close animation did not finish cleanup");
        }
        finally { if (!ended) { typeof(ReaderWindow).GetField("allowClose", Private).SetValue(animated, true); animated.Close(); } }
    }

    private static void PumpUntil(Func<bool> condition, TimeSpan timeout)
    {
        DispatcherFrame frame = new DispatcherFrame();
        DateTime deadline = DateTime.UtcNow + timeout;
        DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(10) };
        timer.Tick += delegate { if (condition() || DateTime.UtcNow >= deadline) frame.Continue = false; };
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
        Check(condition(), "Playback condition timed out");
    }

    private static void VerifyAtomicPublish()
    {
        VerifyAtomicRetryBoundaries();
        string directory = Path.Combine(Path.GetTempPath(), "ReadAlongAtomic-" + Guid.NewGuid().ToString("N"));
        string target = Path.Combine(directory, "version.txt");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(target, "Detailed");
            Stopwatch clock = Stopwatch.StartNew();
            System.Threading.Tasks.Task release;
            using (FileStream held = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                release = System.Threading.Tasks.Task.Run(() => { System.Threading.Thread.Sleep(200); held.Dispose(); });
                ReplyVersionPreference.Save(target, true);
                long elapsed = clock.ElapsedMilliseconds;
                release.Wait();
                Check(elapsed >= 150, "Save did not wait for the transient lock to clear");
            }
            Check(ReplyVersionPreference.Load(target), "Save after a transient lock did not persist the choice");
            Check(Directory.GetFiles(directory, "*.tmp").Length == 0, "Retried save left a temporary file");

            string pending = target + ".pending.tmp";
            File.WriteAllText(pending, "Detailed");
            clock.Restart();
            using (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { AtomicFileReplace.Publish(pending, target, TimeSpan.FromMilliseconds(250)); Check(false, "A persistent lock did not surface"); }
                catch (IOException) { }
            }
            Check(clock.ElapsedMilliseconds >= 200 && clock.ElapsedMilliseconds < 1250, "Persistent lock retry was not bounded");
            Check(ReplyVersionPreference.Load(target) && File.Exists(pending), "Persistent lock changed the target or lost the pending file");
            File.Delete(pending);

            clock.Restart();
            try { AtomicFileReplace.Publish(Path.Combine(directory, "missing.tmp"), target, TimeSpan.FromMilliseconds(1000)); Check(false, "A missing pending file did not surface"); }
            catch (IOException) { }
            Check(clock.ElapsedMilliseconds < 500, "A non-transient error was retried");

            VerifyPreferenceCleanup(pending);
        }
        finally { try { Directory.Delete(directory, true); } catch (IOException) { } }
    }

    private static Exception InvocationFailure(MethodInfo method, params object[] arguments)
    {
        try { method.Invoke(null, arguments); }
        catch (TargetInvocationException ex) { return ex.InnerException; }
        throw new InvalidOperationException("The tested operation unexpectedly succeeded.");
    }

    private static void VerifyAtomicRetryBoundaries()
    {
        MethodInfo retry = typeof(AtomicFileReplace).GetMethod("PublishWithRetry", BindingFlags.Static | BindingFlags.NonPublic);
        Check(retry != null, "Missing atomic retry boundary");
        foreach (int code in new[] { 1175, 32, 33 })
        {
            int attempts = 0;
            TimeSpan elapsed = TimeSpan.FromMilliseconds(249);
            var sleeps = new List<int>();
            var locked = new IOException("Transient publication lock", unchecked((int)0x80070000) | code);
            Exception terminal = InvocationFailure(retry,
                (Action)(() => { attempts++; if (attempts == 1) throw locked; }),
                TimeSpan.FromMilliseconds(250), (Func<TimeSpan>)(() => elapsed),
                (Action<int>)(milliseconds => { sleeps.Add(milliseconds); elapsed += TimeSpan.FromMilliseconds(milliseconds); }));
            Check(ReferenceEquals(terminal, locked), "Expiry replaced the original lock exception");
            Check(attempts == 1, "Publication retried after expiry and could succeed late");
            Check(sleeps.Count == 1 && sleeps[0] == 1, "Retry sleep exceeded the remaining budget");
        }

        int calls = 0, waits = 0, reads = 0;
        var failure = new IOException("Lock outlasted budget", unchecked((int)0x80070020));
        Exception expired = InvocationFailure(retry,
            (Action)(() => { calls++; throw failure; }), TimeSpan.FromMilliseconds(250),
            (Func<TimeSpan>)(() => TimeSpan.FromMilliseconds(++reads == 1 ? 249 : 251)),
            (Action<int>)(milliseconds => waits++));
        Check(ReferenceEquals(expired, failure) && calls == 1 && waits == 0,
            "Expiry between retry admission and sleep was not refused");

        calls = 0; waits = 0;
        TimeSpan clock = TimeSpan.Zero;
        retry.Invoke(null, new object[]
        {
            (Action)(() => { if (++calls == 1) throw failure; }), TimeSpan.FromMilliseconds(250),
            (Func<TimeSpan>)(() => clock),
            (Action<int>)(milliseconds => { waits++; clock += TimeSpan.FromMilliseconds(milliseconds); })
        });
        Check(calls == 2 && waits == 1 && clock == TimeSpan.FromMilliseconds(2), "An in-budget retry did not succeed");

        calls = 0; waits = 0;
        Exception exactExpiry = InvocationFailure(retry,
            (Action)(() => { calls++; throw failure; }), TimeSpan.FromMilliseconds(250),
            (Func<TimeSpan>)(() => TimeSpan.FromMilliseconds(250)), (Action<int>)(milliseconds => waits++));
        Check(ReferenceEquals(exactExpiry, failure) && calls == 1 && waits == 0, "Exact expiry admitted another retry");

        calls = 0; waits = 0;
        Exception overshoot = InvocationFailure(retry,
            (Action)(() => { calls++; if (calls == 1) throw failure; }), TimeSpan.FromMilliseconds(250),
            (Func<TimeSpan>)(() => clock), (Action<int>)(milliseconds => { waits++; clock = TimeSpan.FromMilliseconds(400); }));
        Check(ReferenceEquals(overshoot, failure) && calls == 1 && waits == 1, "Scheduling overshoot started a late publication");
    }

    private static void VerifyPreferenceCleanup(string pending)
    {
        MethodInfo cleanup = typeof(ReplyVersionPreference).GetMethod("CleanupPending", BindingFlags.Static | BindingFlags.NonPublic);
        Check(cleanup != null, "Missing preference cleanup boundary");
        File.WriteAllText(pending, "Detailed");
        var publication = new IOException("Original publication failure", unchecked((int)0x80070020));
        using (new FileStream(pending, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Exception terminal = InvocationFailure(cleanup, pending, publication);
            Check(terminal is IOException, "Double failure escaped the reader's IOException reporting contract");
            var causes = terminal.InnerException as AggregateException;
            Check(causes != null && causes.InnerExceptions.Count == 2 && ReferenceEquals(causes.InnerExceptions[0], publication),
                "Double failure lost the original publication exception");
            Check(causes.InnerExceptions[1] is IOException || causes.InnerExceptions[1] is UnauthorizedAccessException,
                "Double failure lost its cleanup exception");
            Check(terminal.Message.Contains(publication.Message) && terminal.Message.Contains(causes.InnerExceptions[1].Message),
                "Double failure did not expose both causes to the existing reader warning");
            Check(File.ReadAllText(pending) == "Detailed", "Failed cleanup changed pending content");
            Exception single = InvocationFailure(cleanup, pending, null);
            Check(single is IOException && !(single.InnerException is AggregateException), "Single cleanup failure changed its exception contract");
        }
        cleanup.Invoke(null, new object[] { pending, publication });
        Check(!File.Exists(pending), "Successful cleanup did not remove its owned pending file");
    }

    private static void VerifyPreferences()
    {
        string directory = Path.Combine(Path.GetTempPath(), "ReadAlongPreferences-" + Guid.NewGuid().ToString("N"));
        string preference = Path.Combine(directory, "settings", "version.txt");
        string detailed = Path.Combine(directory, "detailed.json"), concise = Path.Combine(directory, "concise.json");
        Directory.CreateDirectory(directory);
        ReaderWindow window = null;
        try
        {
            Check(!ReplyVersionPreference.Load(preference), "Missing preference did not default to Detailed");
            Check(!Directory.Exists(Path.GetDirectoryName(preference)), "Reading a missing preference created files");
            WriteReply(detailed, new ReplyBlock { Id = "a", Kind = "paragraph", Text = "Detailed first reply with more explanation." });
            WriteReply(concise, new ReplyBlock { Id = "a", Kind = "paragraph", Text = "Brief first reply." });
            window = new ReaderWindow(null, detailed, IntPtr.Zero, concise, preference);
            Field<SpeechSynthesizer>(window, "speech").SetOutputToNull();
            Call(window, "SwitchVersion", true);
            Check(ReplyVersionPreference.Load(preference), "Selecting Concise did not persist immediately");
            Check(Field<string>(window, "phase") == "paused" && Field<Prompt>(window, "activePrompt") == null, "Saving a choice started speech in the current reply");
            string saved = File.ReadAllText(preference);
            Call(window, "SwitchVersion", true);
            Check(File.ReadAllText(preference) == saved, "Same-choice selection changed the preference");
            window.Close(); window = null;

            WriteReply(detailed, new ReplyBlock { Id = "next", Kind = "paragraph", Text = "New detailed reply with a fresh section ID." });
            WriteReply(concise, new ReplyBlock { Id = "next", Kind = "paragraph", Text = "New concise reply." });
            VerifyReopenedProcess(detailed, concise, preference, "Concise");
            window = new ReaderWindow(null, detailed, IntPtr.Zero, null, preference);
            Field<SpeechSynthesizer>(window, "speech").SetOutputToNull();
            Check(!Field<bool>(window, "concise") && !Field<RadioButton>(window, "conciseChoice").IsEnabled, "Missing summary did not show Detailed");
            Check(Field<TextBlock>(window, "preferenceNotice").Visibility == Visibility.Visible, "Missing saved summary was not explained");
            Check(ReplyVersionPreference.Load(preference), "Missing summary overwrote the saved Concise choice");
            window.Close(); window = null;
            VerifyReopenedProcess(detailed, concise, preference, "Concise");

            window = new ReaderWindow(null, detailed, IntPtr.Zero, concise, preference);
            Field<SpeechSynthesizer>(window, "speech").SetOutputToNull();
            Check(Field<bool>(window, "concise"), "Concise was not restored before Loaded");
            Call(window, "SwitchVersion", false);
            Check(!ReplyVersionPreference.Load(preference), "Selecting Detailed did not replace Concise on disk");
            window.Close(); window = null;
            VerifyReopenedProcess(detailed, concise, preference, "Detailed");
            Check(Directory.GetFiles(Path.GetDirectoryName(preference), "*.tmp").Length == 0, "Atomic preference save left temporary files");

            File.WriteAllText(preference, "invalid preference");
            window = new ReaderWindow(null, detailed, IntPtr.Zero, concise, preference);
            Field<SpeechSynthesizer>(window, "speech").SetOutputToNull();
            Check(!Field<bool>(window, "concise") && Field<TextBlock>(window, "preferenceNotice").Text.Contains("Could not load"), "Malformed preference was silently ignored");
            Check(File.ReadAllText(preference) == "invalid preference", "Loading a bad preference silently overwrote it");
            Call(window, "SwitchVersion", true);
            Check(ReplyVersionPreference.Load(preference) && Field<TextBlock>(window, "preferenceNotice").Visibility == Visibility.Collapsed, "Explicit selection did not recover from a malformed preference");
            window.Close(); window = null;

            ReplyVersionPreference.Save(preference, false);
            window = new ReaderWindow(null, detailed, IntPtr.Zero, concise, preference);
            Field<SpeechSynthesizer>(window, "speech").SetOutputToNull();
            using (FileStream held = new FileStream(preference, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Call(window, "SwitchVersion", true);
                Check(Field<bool>(window, "concise") && Field<TextBlock>(window, "preferenceNotice").Text.Contains("Could not save"), "Save failure did not leave the current choice available with an explicit warning");
                Call(window, "Start");
                Check(Field<TextBlock>(window, "preferenceNotice").Visibility == Visibility.Visible, "Playback hid the persistence warning");
                Call(window, "Stop");
            }
            Check(!ReplyVersionPreference.Load(preference), "Failed save corrupted the last valid preference");
            Check(Directory.GetFiles(Path.GetDirectoryName(preference), "*.tmp").Length == 0, "Failed save left a temporary file");
            window.Close(); window = null;
            using (FileStream held = new FileStream(preference, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                window = new ReaderWindow(null, detailed, IntPtr.Zero, concise, preference);
                Field<SpeechSynthesizer>(window, "speech").SetOutputToNull();
                Check(!Field<bool>(window, "concise") && Field<TextBlock>(window, "preferenceNotice").Text.Contains("Could not load"), "Read failure was silently treated as a missing preference");
                window.Close(); window = null;
            }
        }
        finally
        {
            if (window != null) window.Close();
            File.Delete(detailed); File.Delete(concise); File.Delete(preference);
            if (Directory.Exists(Path.GetDirectoryName(preference))) Directory.Delete(Path.GetDirectoryName(preference));
            Directory.Delete(directory);
        }
    }

    private static void VerifyReopenedProcess(string detailed, string concise, string preference, string expected)
    {
        ProcessStartInfo start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
            "--verify-reopen \"" + detailed + "\" \"" + concise + "\" \"" + preference + "\" " + expected)
        { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        using (Process child = Process.Start(start))
        {
            Check(child.WaitForExit(15000), "Reopened reader process did not finish");
            string output = child.StandardOutput.ReadToEnd(), error = child.StandardError.ReadToEnd();
            Check(child.ExitCode == 0 && output.Contains("PASS: reopened " + expected), "Cross-process preference or auto-play failed: " + output + error);
        }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--explicit-reply-probe") return ExplicitReplyRegressionTests.Run();
        if (args.Length == 2 && args[0] == "--error-boundaries-probe") return ErrorBoundaryRegressionTests.Run(args[1]);
        if (args.Length == 1 && args[0] == "--external-failure-cleanup-probe") return ExternalFailureCleanupRegressionTests.Run(
            Path.Combine(AppContext.BaseDirectory, "VsCopilotChatVoice.VoiceRunner.exe"), Path.Combine(AppContext.BaseDirectory, "VsCopilotChatVoice.PillHost.exe"));
        if (args.Length >= 1 && args[0] == "--p6f-fake-child") return ExternalFailureCleanupRegressionTests.FakeChild(args);
        if (args.Length == 1 && args[0] == "--reader-reopen-probe") return ReaderReopenRegressionTests.Run(false);
        if (args.Length == 1 && args[0] == "--reader-reopen-cleanup-probe") return ReaderReopenRegressionTests.Run(true);
        if (args.Length == 1 && args[0] == "--reader-reply-binding-probe") return ReaderReplyBindingRegressionTests.Run(false);
        if (args.Length == 1 && args[0] == "--native-reply-subscription-probe") return ReaderReplyBindingRegressionTests.Run(true);
        if (args.Length == 1 && args[0] == "--input-insertion-coordinator-probe") return InputInsertionCoordinatorRegressionTests.Run();
        if (args.Length == 2 && args[0] == "--speaker-persistence-probe") return ReplyIntegrationRegressionTests.Run("speaker", args[1]);
        if (args.Length == 2 && args[0] == "--reply-delivery-probe") return ReplyIntegrationRegressionTests.Run("delivery", args[1]);
        if (args.Length == 2 && args[0] == "--playback-driver-probe") return ReplyIntegrationRegressionTests.Run("driver", args[1]);
        if (args.Length == 1 && args[0] == "--recovery-clipboard-probe") return RecoveryClipboardRegressionTests.Run();
        if (args.Length == 2 && args[0] == "--reply-queue-probe") return ReplyPolicyRegressionTests.Run("queue", args[1]);
        if (args.Length == 2 && args[0] == "--automatic-playback-probe") return ReplyPolicyRegressionTests.Run("automatic", args[1]);
        if (args.Length == 2 && args[0] == "--speaker-state-probe") return ReplyPolicyRegressionTests.Run("speaker", args[1]);
        if (args.Length == 2 && args[0] == "--input-pill-probe") return InputPillRegressionTests.Run(args[1]);
        if (args.Length == 2 && args[0] == "--pill-appearance-sync-probe") return InputPillRegressionTests.RunStyles(args[1]);
        if (args.Length == 1 && args[0] == "--input-pill-isolation-probe") return InputPillIsolationRegressionTests.Run();
        if (args.Length == 3 && args[0] == "--chat-hwnd" && args[2] == "--capture-lifecycle") return InputPillRegressionTests.FakeHost();
        if (args.Length == 5 && args[0] == "--input-pill-backend-host") return InputBackendRegressionTests.HostChild(int.Parse(args[1]), args[2], args[3], args[4], pill: true);
        if (args.Length == 2 && args[0] == "--input-pill-owner") return InputBackendRegressionTests.OwnerChild(args[1], pill: true);
        if (args.Length == 2 && args[0] == "--input-read-aloud-probe") return InputReadAloudRegressionTests.Run(args[1]);
        if (args.Length == 2 && args[0] == "--input-read-aloud-child") return InputReadAloudRegressionTests.ReaderChild(args[1]);
        if (args.Length == 2 && args[0] == "--input-capture-wiring-probe") return InputCaptureWiringRegressionTests.Run(args[1]);
        if (args.Length == 3 && args[0] == "--input-capture-wiring-host") return InputCaptureWiringRegressionTests.Host(int.Parse(args[1]), args[2]);
        if (args.Length == 2 && args[0] == "--input-backend-probe") return InputBackendRegressionTests.Run(args[1]);
        if (args.Length == 5 && args[0] == "--input-backend-host") return InputBackendRegressionTests.HostChild(int.Parse(args[1]), args[2], args[3], args[4]);
        if (args.Length == 2 && args[0] == "--input-backend-owner") return InputBackendRegressionTests.OwnerChild(args[1]);
        if (args.Length == 2 && args[0] == "--input-wiring-stall") return InputWiringRegressionTests.Stall(int.Parse(args[1]));
        if (args.Length == 3 && args[0] == "--input-wiring-probe") return InputWiringRegressionTests.Run(args[1], args[2]);
        if (args.Length == 1 && args[0] == "--input-capture-probe") return InputCaptureRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--input-commit-probe") return InputCommitRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--input-foundation-probe") return InputFoundationRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--input-target-probe") return InputTargetMappingRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--input-recovery-probe") return InputRecoveryRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--input-helper-probe") return InputHelperRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--input-clipboard-probe") return InputClipboardRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--input-surface-probe") return InputSurfaceRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--input-insertion-adapter-probe") return InputInsertionAdapterRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--input-uia-provider-probe") return InputUiaProviderRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--input-uia-paste-probe") return InputUiaPasteRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--capture-probe") return CaptureRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--capture-hardware-probe") return CaptureRegressionTests.Hardware();
        if (args.Length == 1 && args[0] == "--transcription-probe") return TranscriptionRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--transcription-live-probe") return TranscriptionLiveRegressionTests.Run();
        if (args.Length >= 2 && args[0] == "--fake-engine") return TranscriptionRegressionTests.FakeEngine(args);
        if (args.Length == 1 && args[0] == "--pill-probe") return PillRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--pill-window-probe") return PillWindowRegressionTests.Run();
        if (args.Length == 2 && args[0] == "--recovery-form-a11y-probe") return RecoveryFormAccessibilityRegressionTests.Run(args[1]);
        if (args.Length == 1 && args[0] == "--pill-host-probe") return PillHostRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--voice-runner-probe") return VoiceRunnerRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--pill-host-protocol-probe") return PillHostProtocolRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--live-preview-probe") return LivePreviewRegressionTests.Run();
if (args.Length == 1 && args[0] == "--record-limit-probe") return RecordLimitRegressionTests.Run();
if (args.Length == 1 && args[0] == "--computer-audio-probe") return ComputerAudioRegressionTests.Run();
if (args.Length == 1 && args[0] == "--chat-monitor-probe") return ChatMonitorRegressionTests.Run();
if (args.Length == 1 && args[0] == "--reply-blocks-probe") return ReplyBlockConverterRegressionTests.Run();
if (args.Length == 1 && args[0] == "--reply-stream-probe") return ReplyStreamRegressionTests.Run();
if (args.Length == 2 && args[0] == "--reply-monitor-stream-probe") return NativeReaderRegressionTests.RunMonitorStream(args[1]);
if (args.Length == 2 && args[0] == "--reply-monitor-startup-probe") return NativeReaderRegressionTests.RunMonitorStartup(args[1]);
if (args.Length == 1 && args[0] == "--transcription-setup-probe") return TranscriptionSetupRegressionTests.Run();
if (args.Length == 1 && args[0] == "--engine-check-probe") return EngineCheckRegressionTests.Run();
if (args.Length == 1 && args[0] == "--foreground-access-probe") return ForegroundAccessRegressionTests.Run();
if (args.Length == 1 && args[0] == "--controller-lifecycle-probe") return ControllerLifecycleRegressionTests.Run();
if (args.Length == 2 && args[0] == "--controller-supervisor-probe") return ControllerSupervisorRegressionTests.Run(args[1]);
        if (args.Length == 1 && args[0] == "--pill-anchor-probe") return PillAnchorRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--pill-measure-probe") return PillMeasureRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--pill-style-probe") return PillStyleWatcherRegressionTests.Run();
        if (args.Length == 1 && args[0] == "--pill-window-visible-probe") return PillWindowRegressionTests.Visible();
        if (args.Length >= 1 && args[0] == "--reply-history-probe") return ReplyHistoryRegressionTests.Run(args);
        if (args.Length >= 1 && args[0] == "--speech-options-probe") return SpeechOptionsRegressionTests.Run(args);
        if (args.Length >= 1 && args[0] == "--speech-capabilities-probe") return SpeechCapabilityRegressionTests.Run(args);
        if (args.Length >= 1 && args[0] == "--speech-capability-starvation-child") return SpeechCapabilityRegressionTests.StarvationChild(args);
        if (args.Length >= 1 && args[0] == "--speech-capability-child") return SpeechCapabilityRegressionTests.Child(args);
        if (args.Length >= 1 && args[0] == "--settings-probe") return SettingsRegressionTests.Run(args);
        if (args.Length >= 1 && args[0] == "--settings-child") return SettingsRegressionTests.Child(args);
        if (args.Length == 3 && args[0] == "--speech-worker" && args[2] == "--silent") return ReaderPlaybackRegressionTests.RetirementChild(args[1]);
        if (args.Length == 2 && args[0] == "--native-reader-probe") return NativeReaderRegressionTests.Run(args[1]);
        if (args.Length == 2 && args[0] == "--native-reader-accessibility-probe") return NativeReaderAccessibilityRegressionTests.Run(args[1]);
        if (args.Length == 2 && args[0] == "--reader-playback-probe") return ReaderPlaybackRegressionTests.Run(args[1]);
        if (args.Length == 2 && args[0] == "--reader-model-probe") return ReaderModelRegressionTests.Run(args[1]);
        if (args.Length >= 1 && args[0] == "--contracts-probe") return ContractRegressionTests.Run(args);
        if (args.Length == 2 && args[0] == "--metadata-owner-child") return ContractRegressionTests.ChildMain(args[1]);
        if (args.Length >= 1 && (args[0] == "--metadata-inspect" || args[0] == "--metadata-status")) return ContractRegressionTests.Inspect(args);
        if (args.Length >= 1 && args[0] == "--gesture-probe") return GestureRegressionTests.Run(args);
        if (args.Length == 3 && args[0] == "--gesture-owner-child") return GestureRegressionTests.OwnerChild(args[1], args[2]);
        if (args.Length == 1 && args[0] == "--speech-worker-probe") return SpeechWorkerRegressionTests.Run();
        if (args.Length == 2 && args[0] == "--toolbar") return ToolbarRegressionTests.Run(args[1]);
        if (args.Length == 2 && args[0] == "--bridge-probe") return BridgePocRegressionTests.Run(args[1]);
        if (args.Length == 5 && args[0] == "--verify-reopen")
        {
            ReaderWindow reopened = new ReaderWindow(null, args[1], IntPtr.Zero, args[2], args[3]) { Left = -10000, Top = -10000, ShowInTaskbar = false };
            try
            {
                Field<SpeechSynthesizer>(reopened, "speech").SetOutputToNull();
                bool expected = args[4] == "Concise";
                Check(Field<bool>(reopened, "concise") == expected, "Reopened process did not restore its mode");
                Check(Field<RadioButton>(reopened, expected ? "conciseChoice" : "detailedChoice").IsChecked == true, "Reopened selector disagreed with the document");
                Check(Field<RichTextBox>(reopened, "reader").Document == Field<FlowDocument>(reopened, expected ? "conciseDocument" : "detailedDocument"), "Reopened document was not the selected version");
                reopened.Show();
                Check(Field<string>(reopened, "phase") == "speaking" && Field<Prompt>(reopened, "activePrompt") != null, "Restored version did not auto-play on opening");
                Check(Field<int>(reopened, "index") == 0 && Field<int>(reopened, "promptOffset") == 0, "New reply inherited the previous reply position");
                Check(Field<List<Segment>>(reopened, "segments")[0].Spoken.StartsWith(expected ? "New concise" : "New detailed"), "Reopened speech used the old reply or wrong version");
                Console.WriteLine("PASS: reopened " + args[4] + "; auto-play of fresh content verified.");
                return 0;
            }
            finally { typeof(ReaderWindow).GetField("allowClose", Private).SetValue(reopened, true); reopened.Close(); }
        }
        try { return Run(); }
        finally { File.Delete(PreferenceFile); }
    }

    private static int Run()
    {
        VerifyOwnership();
        VerifyTransitions();
        VerifyVersions();
        VerifyAtomicPublish();
        VerifyPreferences();
        ReaderWindow window = new ReaderWindow(null, null, IntPtr.Zero, null, PreferenceFile);
        try
        {
            SpeechSynthesizer speech = Field<SpeechSynthesizer>(window, "speech");
            speech.SetOutputToNull();
            Check(((SolidColorBrush)((Border)window.Content).Background).Color.A == 255, "Panel is not opaque");
            Check(((SolidColorBrush)((Border)window.Content).Background).Color == Color.FromRgb(255, 249, 207), "Pale yellow changed");
            window.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Check(Field<string>(window, "phase") == "speaking" && Field<Prompt>(window, "activePrompt") != null, "Panel did not auto-play on load");
            Call(window, "Stop");
            Check(!Field<RadioButton>(window, "conciseChoice").IsEnabled && Field<RadioButton>(window, "detailedChoice").IsChecked == true, "Legacy sample silently offers a missing Concise version");
            VerifyLayout(window, 520, 370);
            VerifyLayout(window, 420, 280);

            FlowDocument document = new FlowDocument();
            List<Segment> segments = new List<Segment>();
            segments.Add(DocumentBuilder.Add(document, "first", "paragraph", "Alpha one. Bravo two. Charlie three.", 0));
            segments.Add(DocumentBuilder.Add(document, "second", "paragraph", "Delta four. Echo five.", 0));
            Field<RichTextBox>(window, "reader").Document = document;
            typeof(ReaderWindow).GetField("segments", Private).SetValue(window, segments);
            int bravo = segments[0].Spoken.IndexOf("Bravo", StringComparison.Ordinal);
            int charlie = segments[0].Spoken.IndexOf("Charlie", StringComparison.Ordinal);
            int two = segments[0].Spoken.IndexOf("two", StringComparison.Ordinal);
            int echo = segments[1].Spoken.IndexOf("Echo", StringComparison.Ordinal);

            Call(window, "Seek", new ReadingPosition(0, bravo), false);
            Check(Field<Prompt>(window, "activePrompt") == null && Field<string>(window, "phase") == "stopped", "Selection started speech");
            Check(Field<WordAnchor>(window, "activeWord").Display.Text == "Bravo", "Selection highlight is wrong");
            Call(window, "Navigate", 1, false);
            Check(Field<int>(window, "positionOffset") == charlie, "Forward sentence did not seek");
            Call(window, "Navigate", 1, true);
            Check(Field<int>(window, "index") == 1 && Field<int>(window, "positionOffset") == 0, "Forward paragraph did not seek");
            Call(window, "Navigate", -1, false);
            Check(Field<int>(window, "index") == 0 && Field<int>(window, "positionOffset") == charlie, "Reverse sentence did not cross paragraph");
            Call(window, "Stop");
            Check(Field<int>(window, "positionOffset") == charlie, "Stop discarded selected position");

            Call(window, "Start");
            Check(Field<int>(window, "promptOffset") == charlie, "Play ignored selection");
            Call(window, "PauseResume");
            Check(Field<string>(window, "phase") == "paused" && speech.State == SynthesizerState.Paused, "Pause failed");
            Check(Field<Button>(window, "play").IsEnabled, "Play cannot resume a paused prompt");
            Check(AutomationProperties.GetName(Field<Button>(window, "play")) == "Resume", "Combined icon semantics are stale");
            Call(window, "Navigate", -1, false);
            Check(Field<string>(window, "phase") == "paused" && Field<int>(window, "positionOffset") == bravo, "Paused seek did not retain paused mode");
            Check(Field<Prompt>(window, "activePrompt") == null && AutomationProperties.GetName(Field<Button>(window, "play")) == "Resume", "Paused seek retained obsolete prompt or wrong playback icon");
            Check(speech.State != SynthesizerState.Paused, "Cancelled paused synthesizer was not released");

            Call(window, "Seek", new ReadingPosition(0, two), false);
            int verifiedProgress = 0;
            bool sawFirstSlicedWord = false;
            bool sawNextParagraph = false;
            speech.SpeakProgress += delegate(object sender, SpeakProgressEventArgs e)
            {
                window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!Object.ReferenceEquals(e.Prompt, Field<Prompt>(window, "activePrompt"))) return;
                    int segment = Field<int>(window, "index");
                    int originalOffset = Field<int>(window, "promptOffset") + e.CharacterPosition;
                    WordAnchor expected = segments[segment].FindWord(originalOffset);
                    if (expected == null) return;
                    Check(Object.ReferenceEquals(Field<WordAnchor>(window, "activeWord"), expected), "Live sliced speech highlighted wrong word");
                    Check(Field<int>(window, "positionOffset") == expected.Start, "Live navigation position is stale");
                    verifiedProgress++;
                    if (segment == 0 && originalOffset == two) sawFirstSlicedWord = true;
                    if (segment == 1) sawNextParagraph = true;
                }));
            };
            Call(window, "Start");
            PumpUntil(delegate { return Field<string>(window, "phase") == "finished"; }, TimeSpan.FromSeconds(15));
            Check(verifiedProgress > 2 && sawFirstSlicedWord && sawNextParagraph, "Did not verify sliced progress and paragraph continuation");
            Check(Field<Button>(window, "play").IsEnabled && AutomationProperties.GetName(Field<Button>(window, "play")) == "Play", "Completion controls are wrong");

            Call(window, "Start");
            Check(Field<int>(window, "index") == 0 && Field<int>(window, "promptOffset") == 0, "Finished playback did not restart");
            Prompt previous = Field<Prompt>(window, "activePrompt");
            Call(window, "Seek", new ReadingPosition(1, echo), true);
            Check(!Object.ReferenceEquals(previous, Field<Prompt>(window, "activePrompt")), "Playing seek reused the old prompt");
            Check(Field<string>(window, "phase") == "speaking" && Field<int>(window, "promptOffset") == echo, "Playing seek did not continue from target");
            Call(window, "PauseResume");
            Call(window, "Start");
            Check(Field<string>(window, "phase") == "speaking" && AutomationProperties.GetName(Field<Button>(window, "play")) == "Pause", "Play failed to resume paused speech");
            Call(window, "Stop");
            DateTime settled = DateTime.UtcNow.AddMilliseconds(500);
            PumpUntil(delegate { return DateTime.UtcNow >= settled; }, TimeSpan.FromSeconds(3));
            Check(Field<string>(window, "phase") == "stopped" && Field<int>(window, "index") == 1 && Field<int>(window, "positionOffset") == echo, "Cancelled callbacks moved stopped position");
            Check(Field<Prompt>(window, "activePrompt") == null && Field<Button>(window, "play").IsEnabled, "Stop left speech active");
            Console.WriteLine("PASS: " + assertions + " playback/state assertions; " + verifiedProgress + " live progress mappings; speech output suppressed.");
            return 0;
        }
        finally { window.Close(); }
    }
}