using System;
using System.Reflection;
using System.Threading;

// .NET DOTNET_STARTUP_HOOKS / STARTUP_HOOKS requires StartupHook in the global namespace.
internal static class StartupHook
{
    private static int _started;

    public static void Initialize()
    {
        if (!IsKsaProcess())
        {
            return;
        }

        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        // Capture the real main thread ID synchronously before spawning the background worker.
        int mainThreadId = Environment.CurrentManagedThreadId;

        // Start asynchronously so KSA.Program.Main runs immediately on the main thread
        // and never blocks or resolves KSA/Brutal assemblies prematurely inside non-KSA child processes.
        var worker = new Thread(() => RunLoader(mainThreadId))
        {
            IsBackground = true,
            Name = "KSA-ZhHans.Loader",
        };
        worker.Start();
    }

    private static bool IsKsaProcess()
    {
        string? entryName = Assembly.GetEntryAssembly()?.GetName().Name;
        if (string.Equals(entryName, "KSA", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string friendlyName = AppDomain.CurrentDomain.FriendlyName;
        return string.Equals(friendlyName, "KSA", StringComparison.OrdinalIgnoreCase);
    }

    private static void RunLoader(int expectedMainThreadId)
    {
        try
        {
            KSAZhHans.Loader.KsaZhHansEntry.Run(expectedMainThreadId);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"[KSA-ZhHans] Unhandled loader error: {exception}");
        }
    }
}
