#nullable enable
using System;
using System.Collections.Generic;

namespace VsCopilotChatVoice.Lifetime;

internal static class OwnedResourceCleanup
{
    internal static void DisposeAll(params IDisposable?[] resources)
    {
        if (resources == null) throw new ArgumentNullException(nameof(resources));
        RunAll(Array.ConvertAll(resources, resource => new Action(() => resource?.Dispose())));
    }

    internal static void RunAll(params Action[] operations)
    {
        if (operations == null) throw new ArgumentNullException(nameof(operations));
        var failures = new List<Exception>();
        foreach (Action operation in operations)
        {
            try { operation(); }
            catch (Exception error) { failures.Add(error); }
        }
        if (failures.Count != 0) throw new AggregateException("Owned resource cleanup failed.", failures);
    }
}