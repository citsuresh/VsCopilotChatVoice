#nullable enable
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VsCopilotChatVoice.Pill;

// External-process pill window. A thin WPF adapter over the pure PillModel/PillPlacement/PillAppearance logic: it never decides
// what to show or where, it only draws a presentation at the pixel bounds it is given and hides itself when it is told the
// pill cannot be placed correctly. Click-through and never activated (see PillWindowStyles). The look follows VoiceType's
// CompactOverlayWindow (revision 7c0b6f8): a compact fully rounded 180x44 pill showing only white waveform bars while listening.
// Its primary-screen bottom-centre placement, drop shadow (clipped by a window sized to the placement bounds) and silent color
// fallback are not used. States with a message use the same height and a wider pill with text.
// Construct and use on one STA dispatcher thread. The host process must be per-monitor DPI aware for exact scaling.
internal sealed class PillWindow : Window, IPillSurface
{
    internal const double CompactWidthDip = 180;
    internal const double MessageWidthDip = 300;
    internal const double PillHeightDip = 44;
    private const double BarWidthDip = 3;
    private const double BarGapDip = 2;
    private const double BarMinimumDip = 3;
    private const double BarMaximumDip = 30;
    private const double RowMarginDip = 14;

    private readonly Border pill = new Border { CornerRadius = new CornerRadius(PillHeightDip / 2), SnapsToDevicePixels = true };
    private readonly StackPanel bars = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly Rectangle[] barShapes = new Rectangle[PillWaveform.BarCount];
    private readonly TextBlock primary = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock secondary = new TextBlock { FontSize = 10.5, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly StackPanel textColumn = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
    private readonly PillWaveform waveform = new PillWaveform();
    private IntPtr handle;
    private Guid waveformRequest;

    internal PillWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        Focusable = false;
        IsHitTestVisible = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000;
        Top = -32000;
        Width = CompactWidthDip;
        Height = PillHeightDip;
        UseLayoutRounding = true;

        for (int i = 0; i < barShapes.Length; i++)
        {
            barShapes[i] = new Rectangle { Width = BarWidthDip, Height = BarMinimumDip, RadiusX = 1, RadiusY = 1, Margin = new Thickness(0, 0, BarGapDip, 0), VerticalAlignment = VerticalAlignment.Center };
            bars.Children.Add(barShapes[i]);
        }
        textColumn.Children.Add(primary);
        textColumn.Children.Add(secondary);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(RowMarginDip, 0, RowMarginDip, 0) };
        row.Children.Add(bars);
        row.Children.Add(textColumn);
        pill.Child = row;
        Content = pill;
    }

    // The handle is cached only after the click-through and no-activate styles are applied and verified, so a failed attempt is
    // retried rather than leaving a usable window without them.
    internal IntPtr Handle
    {
        get
        {
            if (handle == IntPtr.Zero)
            {
                IntPtr created = new WindowInteropHelper(this).EnsureHandle();
                PillWindowStyles.ApplyRequiredStyles(created);
                handle = created;
            }
            return handle;
        }
    }

    // The width a caller must use for placement while this state is shown: compact (bars only) while listening, wider with a message otherwise.
    internal static double WidthDipFor(PillState state) => state == PillState.Listening ? CompactWidthDip : MessageWidthDip;

    internal bool TextVisible => textColumn.Visibility == Visibility.Visible;
    internal string PrimaryText => primary.Text;
    internal double TextMaxWidth => textColumn.MaxWidth;
    internal string? SecondaryText => secondary.Visibility == Visibility.Visible ? secondary.Text : null;
    internal bool BarsVisible => bars.Visibility == Visibility.Visible;
    internal double[] BarHeights()
    {
        double[] heights = new double[barShapes.Length];
        for (int i = 0; i < heights.Length; i++) heights[i] = barShapes[i].Height;
        return heights;
    }

    // Draws the presentation at the placement bounds, or hides the window when there is nothing to show or no safe place for
    // it (a default placement has no valid bounds and counts as unsafe). The window is never activated, so Visual Studio keeps
    // focus throughout. Any failure while drawing hides the window before the exception propagates. Pass advanceWaveform false
    // for layout-only updates (scroll, move, resize) so the bars move once per audio level sample, not once per call.
    internal void Apply(PillPresentation presentation, PillPlacementResult placement, PillAppearanceResult appearance, bool advanceWaveform = true)
    {
        if (presentation == null) throw new ArgumentNullException(nameof(presentation));
        if (appearance == null) throw new ArgumentNullException(nameof(appearance));
        if (!presentation.IsVisible || !placement.Visible || !placement.Bounds.IsValid)
        {
            HidePill();
            return;
        }

        try
        {
            IntPtr hwnd = Handle;
            ApplyAppearance(appearance);
            ApplyContent(presentation, advanceWaveform);
            PillWindowStyles.Place(hwnd, placement.Bounds, false);
            if (!PillWindowStyles.IsVisible(hwnd)) Show();
        }
        catch
        {
            HidePill();
            throw;
        }
    }

    // Window.Hide alone would keep the waveform history, so the controller's Hide always goes through HidePill.
    void IPillSurface.Apply(PillPresentation presentation, PillPlacementResult placement, PillAppearanceResult appearance, bool advanceWaveform) =>
        Apply(presentation, placement, appearance, advanceWaveform);

    void IPillSurface.Hide() => HidePill();

    internal void HidePill()
    {
        waveform.Reset();
        waveformRequest = Guid.Empty;
        if (handle != IntPtr.Zero && IsVisible) Hide();
    }

    internal void ApplyAppearance(PillAppearanceResult appearance)
    {
        Brush foreground;
        if (appearance.UseSystemColors)
        {
            pill.Background = SystemColors.WindowBrush;
            pill.BorderBrush = SystemColors.WindowTextBrush;
            pill.BorderThickness = new Thickness(2);
            foreground = SystemColors.WindowTextBrush;
        }
        else
        {
            uint argb = appearance.Argb;
            pill.Background = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
            pill.BorderThickness = new Thickness(0);
            foreground = PillContrast.PrefersLightText(argb) ? Brushes.White : Brushes.Black;
        }
        primary.Foreground = foreground;
        secondary.Foreground = foreground;
        foreach (Rectangle bar in barShapes) bar.Fill = foreground;
    }

    internal void ApplyContent(PillPresentation presentation, bool advanceWaveform = true)
    {
        PillText text = PillMessages.For(presentation);
        primary.Text = text.Primary;
        secondary.Text = text.Secondary ?? string.Empty;
        secondary.Visibility = text.Secondary == null ? Visibility.Collapsed : Visibility.Visible;
        SetAccessibleName(text);

        bool listening = presentation.State == PillState.Listening;
        // Listening shows only the bars (the text stays in the accessible name); other states show only their message.
        bars.Visibility = listening ? Visibility.Visible : Visibility.Collapsed;
        textColumn.Visibility = listening ? Visibility.Collapsed : Visibility.Visible;
        // A horizontal StackPanel gives its children unbounded width, so ellipsis trimming needs an explicit limit.
        textColumn.MaxWidth = MessageWidthDip - RowMarginDip * 2;
        if (waveformRequest != presentation.RequestId)
        {
            waveform.Reset();
            waveformRequest = presentation.RequestId;
        }
        if (listening)
        {
            if (advanceWaveform) waveform.Push(presentation.Level);
            double[] heights = waveform.Heights(BarMinimumDip, BarMaximumDip);
            for (int i = 0; i < heights.Length; i++) barShapes[i].Height = heights[i];
        }
    }

    private void SetAccessibleName(PillText text) =>
        System.Windows.Automation.AutomationProperties.SetName(this, text.Secondary == null ? text.Primary : text.Primary + ". " + text.Secondary);
}
