#nullable enable
using System;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.InputController;

// External composition seam only: the verified origin producer and accessible instance UI remain required inputs.
internal sealed class RecoveryActionController
{
    private readonly ChatCommitSession session;
    private readonly OriginRecoveryPresenter presenter;
    private readonly ExternalDraftBinding binding;
    private readonly Func<ExternalDraftBinding?> inspectOrigin;

    private RecoveryActionController(ExternalDraftBinding binding, ICommitTarget target, RecoveryClipboardBackend clipboard,
        IOriginRecoverySurface surface, Func<ExternalDraftBinding?> inspectOrigin)
    {
        this.binding = binding;
        this.inspectOrigin = inspectOrigin;
        session = new ChatCommitSession(binding.Origin, target, new GuardedClipboardAdapter(clipboard));
        presenter = new OriginRecoveryPresenter(binding, session, new Surface(binding, surface, inspectOrigin, clipboard));
    }

    internal static RecoveryActionController? Create(string? captureGate, string? inputGate, bool experimentalOwner,
        ExternalDraftBinding binding, ICommitTarget target, RecoveryClipboardBackend clipboard,
        IOriginRecoverySurface surface, Func<ExternalDraftBinding?> inspectOrigin)
    {
#if !DEBUG
        return null;
#else
        if (captureGate != "1" || inputGate != "1" || !experimentalOwner) return null;
        if (binding == null || target == null || clipboard == null || surface == null || inspectOrigin == null)
            throw new ArgumentNullException("Recovery composition requires every verified external input.");
        return new RecoveryActionController(binding, target, clipboard, surface, inspectOrigin);
#endif
    }
    internal CommitNotice Complete(CommitRequest request)
    {
        ExternalDraftBinding? current = inspectOrigin();
        if (current == null || !binding.SameTarget(current))
            throw new InvalidOperationException("Recovery origin unavailable; keep the completed request in its external owner.");
        if (request.AutoSend) throw new InvalidOperationException("Recovery composition cannot authorize send.");
        CommitNotice notice = session.Commit(request);
        presenter.Refresh();
        return notice;
    }
    internal void Refresh() => presenter.Refresh();
    internal void Detach() => presenter.Detach();
    internal RecoveryView View => session.View;

    private sealed class Surface : IOriginRecoverySurface
    {
        private readonly ExternalDraftBinding binding;
        private readonly IOriginRecoverySurface surface;
        private readonly Func<ExternalDraftBinding?> inspect;
        private readonly RecoveryClipboardBackend clipboard;
        internal Surface(ExternalDraftBinding binding, IOriginRecoverySurface surface,
            Func<ExternalDraftBinding?> inspect, RecoveryClipboardBackend clipboard)
        { this.binding = binding; this.surface = surface; this.inspect = inspect; this.clipboard = clipboard; }
        public Guid InstanceId => surface.InstanceId;
        public IntPtr Window => surface.Window;
        public bool IsAlive
        {
            get { ExternalDraftBinding? current = inspect(); return surface.IsAlive && current != null && binding.SameTarget(current); }
        }
        public void Present(RecoveryPresentation presentation)
        {
            CommitNotice? notice = presentation.Notice;
            if (notice?.Outcome == CommitOutcome.ClipboardFailed && clipboard.LastReason != RecoveryClipboardReason.None)
                notice = new CommitNotice(notice.RequestId, notice.Outcome, notice.Reason,
                    notice.Message + " Clipboard refusal: " + clipboard.LastReason + ".", notice.NoticeSeconds,
                    notice.TextMayBeInDraft, notice.IsDuplicate, notice.View);
            surface.Present(new RecoveryPresentation(presentation.View, notice, presentation.Copy, presentation.Dismiss, presentation.Retry));
        }
    }
}