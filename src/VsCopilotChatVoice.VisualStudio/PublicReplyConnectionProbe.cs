using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.ServiceHub.Framework;
using VsCopilotChatVoice.Bridge;

namespace VsCopilotChatVoice.VisualStudio;

// Diagnostic only: reads identity/event shape, never response content or the delivery inbox.
internal static class PublicReplyConnectionProbe
{
    internal const string GateVariable = "VSCOPILOTCHATVOICE_PUBLIC_REPLY_PROBE";
    internal static bool IsEnabled() => NativeReaderPreview.IsEnabled() &&
        Environment.GetEnvironmentVariable(GateVariable) == "1";

    internal static async Task RunAsync(IServiceBroker broker, ChatMetadataBridge metadata,
        Action<string> report, Action<Exception> reportError, CancellationToken cancellation)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        budget.CancelAfter(TimeSpan.FromMinutes(3));
        CancellationToken token = budget.Token;
        try
        {
            report("Public reply probe: waiting for one trusted native target; no content or delivery.");
            BridgeTarget target;
            while (true)
            {
                BridgeTarget[] targets = await metadata.CaptureAsync(token, reportError).ConfigureAwait(false);
                if (targets.Length == 1 && targets[0].Trusted == true && targets[0].Status == "Observed")
                { target = targets[0]; break; }
                await Task.Delay(1000, token).ConfigureAwait(false);
            }
            Assembly assembly = AppDomain.CurrentDomain.GetAssemblies().Single(a =>
                a.GetName().Name == "Microsoft.VisualStudio.Copilot");
            Type Contract(string name)
            {
                Type type = assembly.GetType("Microsoft.VisualStudio.Copilot." + name, true)!;
                if (!type.IsVisible) throw new NotSupportedException("The requested contract is not public.");
                return type;
            }
            Type serviceType = Contract("ICopilotService"), sessionType = Contract("ICopilotSession");
            object descriptor = Read(Contract("CopilotDescriptors"), "CopilotService", null);
            MethodInfo proxyMethod = typeof(IServiceBroker).GetMethods().Single(m =>
                m.Name == "GetProxyAsync" && m.IsGenericMethodDefinition && m.GetParameters().Length == 3)
                .MakeGenericMethod(serviceType);
            report("Public reply probe: acquiring public ICopilotService proxy.");
            object? proxy = await CallAsync(proxyMethod, broker,
                new object[] { descriptor, default(ServiceActivationOptions), token }).ConfigureAwait(false);
            if (proxy == null) { report("Public reply probe: ServiceUnavailable; no feed."); return; }
            using var ownedProxy = (IDisposable)proxy;
            report("Public reply probe: calling GetActiveChatSessionAsync.");
            object? session = await CallAsync(serviceType.GetMethod("GetActiveChatSessionAsync")!, proxy,
                new object[] { token }).ConfigureAwait(false);
            if (session == null) { report("Public reply probe: ActiveSessionUnavailable despite native target; no feed."); return; }
            using var ownedSession = (IDisposable)session;
            report("Public reply probe: comparing public/native session identity.");
            object info = await CallAsync(sessionType.GetMethod("GetSessionInfoAsync")!, session,
                new object[] { token }).ConfigureAwait(false) ?? throw new InvalidOperationException("Session info unavailable.");
            object id = Read(Contract("CopilotSessionInfo"), "Id", info);
            bool sameSession = (Guid)Read(Contract("CopilotSessionId"), "Guid", id) == target.SessionId;
            bool sameClient = string.Equals(Read(Contract("CopilotSessionInfo"), "ClientId", info).ToString(),
                target.ClientId, StringComparison.Ordinal);
            report("Public reply probe: nativeSessionMatch=" + sameSession + "; nativeClientMatch=" + sameClient + ".");
            if (!sameSession || !sameClient) { report("Public reply probe: WrongOrigin; no subscription or feed."); return; }
            MethodInfo subscribe = sessionType.GetMethod("SubscribeInteractionsAsync")!;
            Type argsType = subscribe.GetParameters()[0].ParameterType.GetGenericArguments()[0];
            if (!argsType.IsVisible) throw new NotSupportedException("Interaction arguments are not public.");
            var observer = new ProbeObserver(argsType, Contract("CopilotResponse"), report, reportError);
            if (!subscribe.GetParameters()[0].ParameterType.IsInstanceOfType(observer))
                throw new NotSupportedException("The public observer contract is incompatible.");
            object registration = await CallAsync(subscribe, session, new object[] { observer, token })
                .ConfigureAwait(false) ?? throw new InvalidOperationException("Subscription was not acknowledged.");
            using var ownedRegistration = (IDisposable)registration;
            report("Public reply probe: SubscriptionAcknowledged; observing event shape for fifteen seconds; replay is not new-reply proof.");
            await Task.Delay(TimeSpan.FromSeconds(15), token).ConfigureAwait(false);
            report("Public reply probe: Finished; proxies/subscription retiring; automatic feed remains disabled.");
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested)
        { report(cancellation.IsCancellationRequested ? "Public reply probe: Cancelled." : "Public reply probe: TimedOut; no feed."); }
    }

    private static object Read(Type contract, string name, object? instance) =>
        contract.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)?.GetValue(instance)
        ?? throw new InvalidOperationException("Public property unavailable: " + name);

    private static async Task<object?> CallAsync(MethodInfo method, object instance, object[] arguments)
    {
        Type resultType = method.ReturnType;
        object operation;
        try { operation = method.Invoke(instance, arguments) ?? throw new InvalidOperationException("Missing async operation."); }
        catch (TargetInvocationException error) when (error.InnerException != null)
        { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
        if (!typeof(Task).IsAssignableFrom(resultType))
        {
            MethodInfo asTask = resultType.GetMethod("AsTask", Type.EmptyTypes)
                ?? throw new NotSupportedException("Public async return type is unsupported.");
            operation = asTask.Invoke(operation, null)!;
            resultType = asTask.ReturnType;
        }
        await ((Task)operation).ConfigureAwait(false);
        return resultType.GetProperty("Result")!.GetValue(operation);
    }

    private sealed class ProbeObserver : IObserver<object>
    {
        private readonly Type argsType, responseType;
        private readonly Action<string> report;
        private readonly Action<Exception> reportError;
        internal ProbeObserver(Type argsType, Type responseType, Action<string> report, Action<Exception> reportError)
        { this.argsType = argsType; this.responseType = responseType; this.report = report; this.reportError = reportError; }
        public void OnNext(object value)
        {
            try
            {
                int interactions = 0, responses = 0;
                foreach (object interaction in (IEnumerable)Read(argsType, "Collection", value))
                { interactions++; if (responseType.IsInstanceOfType(interaction)) responses++; }
                report("Public reply probe: event action=" + Read(argsType, "Action", value) +
                    "; interactions=" + interactions + "; finalResponseObjects=" + responses + "; no content read.");
            }
            catch (Exception error) { reportError(error); }
        }
        public void OnError(Exception error) => reportError(error);
        public void OnCompleted() => report("Public reply probe: event stream completed.");
    }
}