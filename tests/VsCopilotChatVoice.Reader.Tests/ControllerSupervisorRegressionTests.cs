using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

// The pure parts of the extension's controller supervisor, from the real extension DLL: where the controller is run from, its arguments, the
// gates set for it, and the switch that turns the extension's own start off. No process is started and no window is touched.
internal static class ControllerSupervisorRegressionTests
{
    private const BindingFlags Members = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static int assertions;

    private static void Check(bool value, string description)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(description);
    }

    internal static int Run(string assemblyPath)
    {
        string root = Path.Combine(Path.GetTempPath(), "vcv-supervisor-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Type type = Assembly.LoadFrom(Path.GetFullPath(assemblyPath)).GetType("VsCopilotChatVoice.VisualStudio.ControllerSupervisor", true);
            Check(!type.IsPublic, "The supervisor widened the public API.");
            Func<string, string, string> resolve = (package, over) => (string)type.GetMethod("ResolveDirectory", Members).Invoke(null, new object[] { package, over });
            string controller = (string)type.GetField("ControllerFile", Members).GetRawConstantValue();
            string pill = (string)type.GetField("PillHostFile", Members).GetRawConstantValue();
            string folder = (string)type.GetField("PackagedFolder", Members).GetRawConstantValue();

            string package = Path.Combine(root, "extension");
            string packaged = Path.Combine(package, folder);
            Directory.CreateDirectory(packaged);
            Check(resolve(package, null) == null, "A package without a Controller folder resolved a controller.");
            File.WriteAllText(Path.Combine(packaged, controller), "x");
            Check(resolve(package, null) == null, "A Controller folder with only one program resolved a controller.");
            File.WriteAllText(Path.Combine(packaged, pill), "x");
            Check(resolve(package, null) == packaged && resolve(package, "") == packaged && resolve(package, "  ") == packaged, "The packaged controller was not used.");

            string dev = Path.Combine(root, "dev build");
            Directory.CreateDirectory(dev);
            Check(resolve(package, dev) == packaged, "An incomplete override replaced the packaged controller.");
            File.WriteAllText(Path.Combine(dev, controller), "x"); File.WriteAllText(Path.Combine(dev, pill), "x");
            Check(resolve(package, dev) == dev, "A complete development override was not used.");
            Check(resolve(package, "relative\\dir") == packaged && resolve(package, dev + "\"") == packaged, "An unsafe override was used.");

            MethodInfo args = type.GetMethod("BuildArguments", Members);
            string pillPath = Path.Combine(packaged, pill);
            Check((string)args.Invoke(null, new object[] { 4242, pillPath }) == "--capture --owner-pid 4242 --use-settings --pill-host \"" + pillPath + "\"", "The controller arguments changed.");
            Reject(() => args.Invoke(null, new object[] { 0, pillPath }), "A zero owner was accepted.");
            Reject(() => args.Invoke(null, new object[] { 1, "bad\"path" }), "A quoted pill path was accepted.");
            Reject(() => args.Invoke(null, new object[] { 1, " " }), "A blank pill path was accepted.");

            string[] gates = (string[])type.GetField("GateVariables", Members).GetValue(null);
            Check(gates.OrderBy(g => g).SequenceEqual(new[] { "VSCOPILOTCHATVOICE_CAPTURE_HW", "VSCOPILOTCHATVOICE_INPUT_CAPTURE", "VSCOPILOTCHATVOICE_INPUT_INSERT", "VSCOPILOTCHATVOICE_METADATA_POC" }),
                "The gates set for the controller changed.");
            Check(gates.All(g => g.StartsWith("VSCOPILOTCHATVOICE_", StringComparison.Ordinal)) && !gates.Contains("VSCOPILOTCHATVOICE_MAIN_VS"), "A gate is outside the project's own prefix.");
            MethodInfo configure = type.GetMethod("ConfigureGates", Members);
            foreach (string value in new[] { null, "", "1", "0" })
            {
                var start = new ProcessStartInfo { UseShellExecute = false };
                configure.Invoke(null, new object[] { start, value });
                Check(start.EnvironmentVariables["VSCOPILOTCHATVOICE_INPUT_INSERT"] == (value == "0" ? "0" : "1"),
                    "Insertion suppression was ignored or default insertion disabled.");
                Check(gates.Where(g => g != "VSCOPILOTCHATVOICE_INPUT_INSERT").All(g => start.EnvironmentVariables[g] == "1"),
                    "Insertion suppression changed capture or metadata gates.");
            }

            MethodInfo enabled = type.GetMethod("IsEnabled", Members);
            Check((bool)enabled.Invoke(null, new object[] { null }) || Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_NO_CONTROLLER") == "1", "The supervisor is off by default.");
            Check(!(bool)enabled.Invoke(null, new object[] { "1" }) && (bool)enabled.Invoke(null, new object[] { "0" }) && (bool)enabled.Invoke(null, new object[] { "" }) &&
                (bool)enabled.Invoke(null, new object[] { "true" }), "The switch that stops the extension starting a controller is not exactly 1.");
            string log = (string)type.GetMethod("DefaultLogPath", Members).Invoke(null, null);
            Check(log.EndsWith(Path.Combine("VsCopilotChatVoice", "Logs", "controller.log"), StringComparison.Ordinal) && Path.IsPathRooted(log), "The controller log is not in the per-user log folder.");
            Console.WriteLine("PASS: controller supervisor, " + assertions + " assertions; no process was started.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
        finally { try { Directory.Delete(root, true); } catch (Exception) { } }
    }

    private static void Reject(Action action, string description)
    {
        try { action(); }
        catch (TargetInvocationException ex) when (ex.InnerException is ArgumentException) { assertions++; return; }
        throw new InvalidOperationException(description);
    }
}
