#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// Exercises the real private RecoveryForm inside the actual InputController executable through reflection. The form is created but
// never shown (the presentation is unavailable, so Present hides it), so no window is painted, no clipboard is touched and no
// insertion runs. Physical Escape delivery, focus reachability and Narrator output cannot be proven offline and stay live-unverified.
internal static class RecoveryFormAccessibilityRegressionTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static int assertions;
    private static void Check(bool condition, string reason)
    { assertions++; if (!condition) throw new InvalidOperationException(reason); }

    private static Form CreateForm(Assembly controller, out object surfaces)
    {
        Type origin = controller.GetType("VsCopilotChatVoice.Gestures.CommitOrigin", true)!;
        Type backend = controller.GetType("VsCopilotChatVoice.Gestures.ExternalDraftBackend", true)!;
        Type binding = controller.GetType("VsCopilotChatVoice.Gestures.ExternalDraftBinding", true)!;
        object originValue = Activator.CreateInstance(origin, Any, null, new object[] { Guid.NewGuid(), "synthetic-client", Guid.NewGuid() }, null)!;
        object bindingValue = Activator.CreateInstance(binding, Any, null, new object[] { Guid.NewGuid(), originValue, new IntPtr(0x2000), "synthetic-prompt", 1L,
            (bool?)true, (bool?)false, Enum.Parse(backend, "RevisionGuardedAppend") }, null)!;
        Type factory = controller.GetType("VsCopilotChatVoice.InputController.InsertionRecoverySurfaces", true)!;
        surfaces = Activator.CreateInstance(factory, Any, null, new object[] { new IntPtr(0x3000), new Action<string>(line => { }) }, null)!;
        return (Form)factory.GetMethod("Create", Any)!.Invoke(surfaces, new[] { bindingValue })!;
    }

    private static void Present(Assembly controller, Form form, string message, bool available, Action? copy, Action? dismiss, Action? retry = null)
    {
        Type view = controller.GetType("VsCopilotChatVoice.Gestures.RecoveryView", true)!;
        Type presentation = controller.GetType("VsCopilotChatVoice.Gestures.RecoveryPresentation", true)!;
        object viewValue = Activator.CreateInstance(view, Any, null, new object?[] { available, Guid.NewGuid(), message, false, null }, null)!;
        object value = Activator.CreateInstance(presentation, Any, null, new object?[] { viewValue, null, copy, dismiss, retry }, null)!;
        form.GetType().GetMethod("Present", Any)!.Invoke(form, new[] { value });
    }

    private static Button Find(Form form, string name)
    {
        Control[] found = form.Controls.Find(name, true);
        Check(found.Length == 1 && found[0] is Button, "Expected exactly one button named " + name);
        return (Button)found[0];
    }

    // Button.PerformClick refuses on a hidden form, so the Click handler is raised through OnClick to test the callback wiring itself.
    private static void RaiseClick(Button button) => typeof(Button).GetMethod("OnClick", Any)!.Invoke(button, new object[] { EventArgs.Empty });

    private static void Cases(string controllerPath)
    {
        Assembly controller = Assembly.LoadFrom(Path.GetFullPath(controllerPath));
        Check(controller.GetType("VsCopilotChatVoice.InputController.InsertionRecoverySurfaces+RecoveryForm", false) != null,
            "The actual controller no longer hosts the private RecoveryForm in place.");
        foreach (string binary in new[] { "VsCopilotChatVoice.Reader.exe", "VsCopilotChatVoice.VisualStudio.dll" })
            Check(Assembly.ReflectionOnlyLoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, binary))
                .GetType("VsCopilotChatVoice.InputController.InsertionRecoverySurfaces", false) == null, "The recovery form entered " + binary);

        Form form = CreateForm(controller, out object surfaces);
        try
        {
            int copied = 0, dismissed = 0, retried = 0;
            Present(controller, form, "Synthetic recovery notice.", false, () => copied++, () => dismissed++);
            Check(!form.Visible && !form.IsHandleCreated, "An unavailable presentation must not show or create the recovery window.");

            Button copy = Find(form, "VsCopilotChatVoiceRecoveryCopy"), dismiss = Find(form, "VsCopilotChatVoiceRecoveryDismiss"),
                retry = Find(form, "VsCopilotChatVoiceRecoveryRetry");
            Label status = (Label)form.Controls.Find("VsCopilotChatVoiceRecoveryStatus", true).Single();
            Check(copy.Text == "Copy transcript" && dismiss.Text == "Dismiss transcript" && status.Text == "Synthetic recovery notice.", "Visible text changed.");

            Check(form.AccessibleName == "Copilot Voice insertion recovery" && form.AccessibleRole == AccessibleRole.Dialog &&
                !string.IsNullOrWhiteSpace(form.AccessibleDescription) && form.Name == "VsCopilotChatVoiceRecoveryForm", "Form accessible metadata is missing.");
            Check(copy.AccessibleName == copy.Text && dismiss.AccessibleName == dismiss.Text, "A button accessible name does not match its visible text.");
            Check(!string.IsNullOrWhiteSpace(copy.AccessibleDescription) && !string.IsNullOrWhiteSpace(dismiss.AccessibleDescription) &&
                copy.AccessibleDescription != dismiss.AccessibleDescription, "Button descriptions are missing or identical.");
            Check(status.AccessibleRole == AccessibleRole.StaticText && string.IsNullOrEmpty(status.AccessibleName) && !status.TabStop,
                "The status label must keep its own text as its accessible name and stay out of the tab order.");

            Check(form.TopMost && form.ShowInTaskbar, "The recovery window must stay above the foreground application and keep its taskbar entry.");
            Check(copy.TabStop && dismiss.TabStop && status.TabIndex < copy.TabIndex && copy.TabIndex < dismiss.TabIndex, "Tab order is not status, Copy, Dismiss.");
            Check(ReferenceEquals(form.CancelButton, dismiss) && form.AcceptButton == null, "CancelButton is not wired to Dismiss, or an Accept button was added.");
            Check(retry.Text == "Try inserting again" && retry.AccessibleName == retry.Text && !string.IsNullOrWhiteSpace(retry.AccessibleDescription) &&
                retry.TabStop && retry.TabIndex < copy.TabIndex && !retry.Enabled, "Retry label, accessibility, tab order or unavailable state is wrong.");

            var names = new List<string>();
            foreach (Control control in new Control[] { form, retry, copy, dismiss, status })
            { names.Add(control.Name); Check(control.Name.StartsWith("VsCopilotChatVoice"), "Unstable automation id " + control.Name); }
            Check(names.Distinct().Count() == names.Count, "Automation ids are not unique.");

            Check(copy.Enabled && dismiss.Enabled, "Offered actions must be enabled.");
            RaiseClick(copy);
            Check(copied == 1 && dismissed == 0, "Copy raised the wrong callback.");
            RaiseClick(dismiss);
            Check(copied == 1 && dismissed == 1, "Dismiss (the CancelButton target) raised the wrong callback.");

            Present(controller, form, "Synthetic withdrawn notice.", false, null, null);
            Check(!copy.Enabled && !dismiss.Enabled && status.Text == "Synthetic withdrawn notice.", "Withdrawn actions must be disabled.");
            RaiseClick(copy); RaiseClick(dismiss);
            Check(copied == 1 && dismissed == 1, "A withdrawn action still reached a callback.");
            RaiseClick(retry);
            Check(retried == 0, "An unavailable retry still reached a callback.");
            Present(controller, form, "Synthetic retry notice.", false, () => copied++, () => dismissed++, () =>
            {
                retried++;
                Check(!retry.Enabled && !copy.Enabled && !dismiss.Enabled && status.Text == "Trying to insert again...", "Actions were not disabled while retry ran.");
                Present(controller, form, "Synthetic retry failed.", false, () => copied++, () => dismissed++);
            });
            RaiseClick(retry);
            Check(retried == 1 && !retry.Enabled && copy.Enabled && dismiss.Enabled && status.Text == "Synthetic retry failed." && !form.Visible,
                "Retry did not call the presenter once and refresh the offered actions.");

            Check(new[] { form.AccessibleName, form.AccessibleDescription, copy.AccessibleDescription, dismiss.AccessibleDescription }
                .All(text => !text.Contains("Synthetic")), "Accessible metadata must be static text, not the presented notice.");

            // The kept transcript is shown in a read-only box BEFORE the Copy/Dismiss offer, and only there.
            var box = (TextBox)form.Controls.Find("VsCopilotChatVoiceRecoveryTranscript", true).Single();
            var boxLabel = (Label)form.Controls.Find("VsCopilotChatVoiceRecoveryTranscriptLabel", true).Single();
            Check(box.ReadOnly && box.Multiline && box.TabStop && box.Text.Length == 0 && !box.Visible, "The transcript box must start empty, read-only and hidden.");
            MethodInfo setTranscript = form.GetType().GetMethod("SetTranscript", Any)!;
            const string Kept = "SYNTHETIC-KEPT-TRANSCRIPT reply only ready";
            setTranscript.Invoke(form, new object?[] { Kept });
            Check(box.Text == Kept && box.ReadOnly, "The kept transcript was not shown verbatim in the read-only box.");
            Check(box.TabIndex > status.TabIndex && box.TabIndex < retry.TabIndex && retry.TabIndex < copy.TabIndex && copy.TabIndex < dismiss.TabIndex && box.TabStop && !boxLabel.TabStop,
                "The transcript must come before Copy and Dismiss in the tab order, with a non-tab label.");
            Check(boxLabel.TabIndex < box.TabIndex && boxLabel.Text == "Transcript", "The transcript label must precede its box.");
            // The text appears nowhere else: not the title, status, names, descriptions or other controls.
            Check(!form.Text.Contains("SYNTHETIC-KEPT") && !status.Text.Contains("SYNTHETIC-KEPT") && !form.AccessibleName.Contains("SYNTHETIC-KEPT") &&
                !form.AccessibleDescription.Contains("SYNTHETIC-KEPT") && !box.AccessibleName.Contains("SYNTHETIC-KEPT") && !box.AccessibleDescription.Contains("SYNTHETIC-KEPT") &&
                !boxLabel.Text.Contains("SYNTHETIC-KEPT") && !copy.Text.Contains("SYNTHETIC-KEPT") && !dismiss.Text.Contains("SYNTHETIC-KEPT") &&
                box.AccessibleName == "Kept transcript" && !string.IsNullOrWhiteSpace(box.AccessibleDescription),
                "The transcript leaked into a title, status line, accessible name or description.");
            setTranscript.Invoke(form, new object?[] { new string('x', 25000) });
            Check(box.Text.Length < 20200 && box.Text.EndsWith("copies all of it.]", StringComparison.Ordinal), "A very long transcript was not shown shortened with a note.");
            setTranscript.Invoke(form, new object?[] { null });
            Check(box.Text.Length == 0 && !box.Visible && !boxLabel.Visible, "The transcript box kept text after nothing was retained.");
        }
        finally { ((IDisposable)surfaces).Dispose(); }
        Check(form.IsDisposed, "Clearing the surfaces did not dispose the recovery form.");
    }

    internal static int Run(string controllerPath)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { Cases(controllerPath); }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(60))) { Console.Error.WriteLine("FAIL: recovery form accessibility probe did not finish in time"); return 1; }
        if (failure != null) { Console.Error.WriteLine("FAIL: " + failure); return 1; }
        Console.WriteLine("PASS: recovery form accessibility, " + assertions +
            " assertions; actual controller form, never shown (physical Escape, reachability and Narrator are live-unverified; no clipboard, insertion or Send).");
        return 0;
    }
}
