using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Threading;

// .NET DOTNET_STARTUP_HOOKS / STARTUP_HOOKS requires StartupHook in the global namespace.
internal static class StartupHook
{
    private static int _started;
    private static string? _modDirectory;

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

        _modDirectory = Path.GetDirectoryName(typeof(StartupHook).Assembly.Location);
        AssemblyLoadContext.Default.Resolving += ResolveSideBySideDependency;

        int mainThreadId = Environment.CurrentManagedThreadId;
        try
        {
            InitializeCore(mainThreadId);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"[KSA-ZhHans] Unhandled startup hook error: {exception}");
        }
    }

    private static Assembly? ResolveSideBySideDependency(AssemblyLoadContext context, AssemblyName assemblyName)
    {
        if (string.IsNullOrWhiteSpace(_modDirectory) || string.IsNullOrWhiteSpace(assemblyName.Name))
        {
            return null;
        }

        string candidate = Path.Combine(_modDirectory, assemblyName.Name + ".dll");
        return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InitializeCore(int mainThreadId)
    {
        KSAZhHans.Loader.KsaZhHansEntry.InitializeOnStartup(mainThreadId);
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
}
