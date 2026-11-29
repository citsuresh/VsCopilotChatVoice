using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using VsCopilotChatVoice.History;

namespace VsCopilotChatVoice.VisualStudio;

[Guid(WindowGuidString)]
public sealed class ReaderToolWindow : ToolWindowPane
{
    public const string WindowGuidString = "9a1e7c3d-5b2f-4e68-8d4a-7c6b5a493827";
    private readonly ContentControl? nativeHost;
    private ReaderFrameLifecycle? lifecycle;
    private bool disposed;
    private long presentation;
    private CapturedReply? displayedReply;

    public ReaderToolWindow() : base(null)
    {
        Caption = "Copilot Voice Reader (Preview)";
        string packageFolder = Path.GetDirectoryName(typeof(ReaderToolWindow).Assembly.Location) ?? "";
        string workerPath = Path.Combine(packageFolder, "Reader", "VsCopilotChatVoice.Reader.exe");
        bool silent = Environment.GetEnvironmentVariable(ReaderToolWindowControl.SilentVariable) == "1";
        if (NativeReaderPreview.IsEnabled())
        {
            var view = NativeReaderPreview.Create(workerPath, silent, () =>
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                ErrorHandler.ThrowOnFailure(((IVsWindowFrame)Frame).Hide());
            }, OpenSettings);
            nativeHost = CreateNativeHost(view);
            Content = nativeHost;
            lifecycle = new ReaderFrameLifecycle(view);
        }
        else Content = new ReaderToolWindowControl(workerPath, silent);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    internal void ShowWithoutActivation()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (disposed) throw new ObjectDisposedException(nameof(ReaderToolWindow));
        IntPtr foreground = GetForegroundWindow();
        IInputElement? focus = Keyboard.FocusedElement;
        ErrorHandler.ThrowOnFailure(((IVsWindowFrame)Frame).ShowNoActivate());
        if (GetForegroundWindow() != foreground || !ReferenceEquals(Keyboard.FocusedElement, focus))
            throw new InvalidOperationException("Automatic reader presentation changed focus.");
    }

    // Replaces a displayed reply with the empty "waiting for the next reply" view, so the window can be shown before any reply has arrived
    // (or after the chat changed) without showing another chat's old text. Does nothing when no reply is displayed.
    internal void ResetToWaiting()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (disposed || nativeHost == null || displayedReply == null || Frame is not IVsWindowFrame) return;
        string folder = Path.GetDirectoryName(typeof(ReaderToolWindow).Assembly.Location) ?? "";
        bool silent = Environment.GetEnvironmentVariable(ReaderToolWindowControl.SilentVariable) == "1";
        var previous = nativeHost.Content as NativeReaderView;
        var view = NativeReaderPreview.Create(Path.Combine(folder, "Reader", "VsCopilotChatVoice.Reader.exe"), silent, () =>
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            ErrorHandler.ThrowOnFailure(((IVsWindowFrame)Frame).Hide());
        }, OpenSettings);
        var replacement = new ReaderFrameLifecycle(view);
        try
        {
            replacement.Attach(Frame);
            lifecycle?.Dispose();
            previous?.Dispose();
            nativeHost.Content = view;
            lifecycle = replacement;
            displayedReply = null;
            presentation++;
        }
        catch
        {
            try { replacement.Dispose(); }
            finally { view.Dispose(); }
            throw;
        }
    }

    // Hides the window without stopping playback: used when "Show the Reader window while reading" is turned off while the Reader is open,
    // so the reply keeps being read in the background.
    internal void HideFrameKeepReading()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (disposed || Frame is not IVsWindowFrame frame) return;
        ReaderWindowState.ExpectClose();
        ErrorHandler.ThrowOnFailure(frame.Hide());
    }

    // VS captures pane Content when creating its frame; retain that root and replace its child.
    private static ContentControl CreateNativeHost(NativeReaderView view) => new ContentControl
    {
        Content = view,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch,
        Focusable = false,
        IsTabStop = false
    };

    internal NativeReaderView? NativeView
    {
        get
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return nativeHost?.Content as NativeReaderView;
        }
    }

    // Runs the package's Settings command, so the reader needs no reference to the package or the settings store.
    private static void OpenSettings()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (!(Microsoft.VisualStudio.Shell.Package.GetGlobalService(typeof(SVsUIShell)) is IVsUIShell shell)) throw new InvalidOperationException("The Visual Studio shell is unavailable.");
        Guid commandSet = VoicePackage.CommandSet;
        object? argument = null;
        ErrorHandler.ThrowOnFailure(shell.PostExecCommand(ref commandSet, (uint)VoicePackage.ShowSettingsToolWindowCommandId, 0, ref argument));
    }

    public override void OnToolWindowCreated()
    {
        base.OnToolWindowCreated();
        ThreadHelper.ThrowIfNotOnUIThread();
        lifecycle?.Attach(Frame);
    }

    internal async Task PresentAsync(CapturedReply reply, Func<CancellationToken, Task<bool>> isCurrent, CancellationToken cancellation)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        if (!NativeReaderPreview.IsEnabled()) throw new InvalidOperationException("Delivered native replies require the isolated native preview gate.");
        await PresentOnMainThreadAsync(reply, isCurrent, cancellation, ThreadHelper.JoinableTaskFactory);
    }

    private async Task PresentOnMainThreadAsync(CapturedReply reply, Func<CancellationToken, Task<bool>> isCurrent,
        CancellationToken cancellation, JoinableTaskFactory taskFactory)
    {
        await taskFactory.SwitchToMainThreadAsync(cancellation);
        if (disposed) throw new ObjectDisposedException(nameof(ReaderToolWindow));
        long request = checked(++presentation);
        ContentControl host = nativeHost ?? throw new InvalidOperationException("The native reader host is unavailable.");
        var previous = host.Content as NativeReaderView ?? throw new InvalidOperationException("The native reader view is unavailable.");
        bool retained = ReferenceEquals(displayedReply, reply);
        long stoppingAt = retained ? previous.Controller.Operation : checked(previous.Controller.Operation + 1);
        if (!retained) await previous.StopAsync();
        await taskFactory.SwitchToMainThreadAsync(cancellation);
        if (disposed || request != presentation || previous.IsDisposed || previous.Controller.Operation != stoppingAt)
            throw new OperationCanceledException("The reader presentation was superseded.");
        if (!await isCurrent(cancellation)) throw new OperationCanceledException("The reply origin changed before presentation.");
        await taskFactory.SwitchToMainThreadAsync(cancellation);
        if (disposed || request != presentation || previous.IsDisposed || previous.Controller.Operation != stoppingAt)
            throw new OperationCanceledException("The reader presentation was superseded.");
        if (retained) return;
        string folder = Path.GetDirectoryName(typeof(ReaderToolWindow).Assembly.Location) ?? "";
        var view = NativeReaderView.CreateDelivered(new ReaderSpeechBackend(Path.Combine(folder, "Reader", "VsCopilotChatVoice.Reader.exe"),
            Environment.GetEnvironmentVariable(ReaderToolWindowControl.SilentVariable) == "1",
            () => VoiceRuntimeSettings.Speech, () => VoiceRuntimeSettings.Audio), NativeReaderPreview.PreferencePath(), reply,
            () =>
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                ErrorHandler.ThrowOnFailure(((IVsWindowFrame)Frame).Hide());
            }, NativeReaderPreview.Observe);
        view.OpenSettings = OpenSettings;
        var replacement = new ReaderFrameLifecycle(view);
        try
        {
            replacement.Attach(Frame);
            lifecycle?.Dispose();
            previous.Dispose();
            host.Content = view;
            lifecycle = replacement;
            displayedReply = reply;
        }
        catch
        {
            try { replacement.Dispose(); }
            finally { view.Dispose(); }
            throw;
        }
    }

    protected override void Dispose(bool disposing)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        try
        {
            if (disposing)
            {
                disposed = true;
                presentation++;
                displayedReply = null;
                try { lifecycle?.Dispose(); }
                finally
                {
                    lifecycle = null;
                    if (nativeHost != null)
                    {
                        try { NativeView?.Dispose(); }
                        finally { nativeHost.Content = null; }
                    }
                    else (Content as IDisposable)?.Dispose();
                }
            }
        }
        finally { base.Dispose(disposing); }
    }
}
