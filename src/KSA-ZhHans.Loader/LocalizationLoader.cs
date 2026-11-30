using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Brutal.Localization;
using Brutal.Localization.ResX;
using KsaFontManager = KSA.FontManager;
using KsaGameSettings = KSA.GameSettings;
using KsaModEntry = KSA.ModEntry;
using KsaModLibrary = KSA.ModLibrary;
using KsaProgram = KSA.Program;

namespace KSAZhHans.Loader;

internal static class KsaZhHansEntry
{
    public static void Run(int expectedMainThreadId)
    {
        var loader = new LocalizationLoader();
        loader.Start(expectedMainThreadId);
    }
}

public sealed class LocalizationLoader
{
    private const string ChineseFontName = "NotoSansSC-Regular";
    private const string FallbackFontName = "JetBrainsMono-Regular";
    private const int PollIntervalMs = 50;
    private const int LoadedWaitIntervalMs = 100;
    private const int BootWaitTimeoutMs = 120_000;
    private const int FontRebuildWaitTimeoutMs = 15_000;

    private static readonly object LogLock = new();
    private static string? _logFilePath;

    private readonly Dictionary<LStringId, string> _translations = new();
    private LocalizedStrings.GetLocalizedStringDelegate? _previousProvider;
    private LocalizedStrings.GetLocalizedStringDelegate? _provider;
    private bool _processExitHooked;

    public void Start(int expectedMainThreadId = 0)
    {
        string modDir = GetModDirectory();
        string modId = Path.GetFileName(modDir);
        if (string.IsNullOrWhiteSpace(modId))
        {
            modId = "KSA-ZhHans";
        }

        InitLogFile(modDir);
        Log($"Session started. ModDir='{modDir}', ModId='{modId}', ExpectedMainThreadId={expectedMainThreadId}");

        // CRITICAL: Do NOT touch KSA.Program on this background thread before KSA.Program..ctor
        // runs FontManager.Initialize() on the real main thread. Touching KSA.Program first would
        // execute KSA.Program..cctor on this thread and set MainThreadId to the wrong thread.
        if (!WaitForFontManagerInitialized())
        {
            Log("Timed out waiting for KSA font manager initialization.", isError: true);
            return;
        }

        if (expectedMainThreadId > 0)
        {
            VerifyMainThreadId(expectedMainThreadId);
        }

        bool enabled = WaitAndCheckModEnabled(modId);
        Log($"Manifest enabled check for '{modId}': {enabled}");
        if (!enabled)
        {
            Log($"Mod '{modId}' is disabled in manifest.toml; skipping.");
            return;
        }

        EnableLocalization(modDir);
        WaitForKsaLoaded();
        Log($"KSA.Program.IsLoaded became true (FrameNumber={GetFrameNumber()}).");

        WaitForLiveFrames(5);
        PrepareChineseFont(modDir);
        VerifyFontRebuild();
    }

    public void Unload()
    {
        if (_provider is not null && ReferenceEquals(LStrings.LocalizedStringProvider, _provider))
        {
            if (_previousProvider is null)
            {
                LStrings.RemoveLocalizedStringProvider();
            }
            else
            {
                LStrings.SetLocalizedStringProvider(_previousProvider);
            }
        }

        _translations.Clear();
        _provider = null;
        _previousProvider = null;
    }

    private static void InitLogFile(string modDir)
    {
        try
        {
            string logPath = Path.GetFullPath(Path.Combine(modDir, "..", "..", "logs", "KSA-ZhHans.log"));
            string? logDir = Path.GetDirectoryName(logPath);
            if (!string.IsNullOrWhiteSpace(logDir))
            {
                Directory.CreateDirectory(logDir);
            }

            lock (LogLock)
            {
                _logFilePath = logPath;
                File.WriteAllText(
                    logPath,
                    $"=== KSA-ZhHans Loader Log ({DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}) ==={Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must never prevent mod loading.
        }
    }

    private static void Log(string message, bool isError = false)
    {
        string line = $"[KSA-ZhHans] {message}";
        if (isError)
        {
            Console.Error.WriteLine(line);
        }
        else
        {
            Console.WriteLine(line);
        }

        try
        {
            lock (LogLock)
            {
                if (!string.IsNullOrWhiteSpace(_logFilePath))
                {
                    string timestamp = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
                    string level = isError ? "ERR" : "INF";
                    File.AppendAllText(_logFilePath, $"{timestamp} [{level}] {message}{Environment.NewLine}");
                }
            }
        }
        catch
        {
            // Ignore file I/O errors during logging.
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool WaitForFontManagerInitialized()
    {
        FieldInfo? fontFilesField = typeof(KsaFontManager).GetField("_fontFiles", BindingFlags.NonPublic | BindingFlags.Static);
        int elapsed = 0;
        while (elapsed < BootWaitTimeoutMs)
        {
            if (fontFilesField?.GetValue(null) is string[])
            {
                return true;
            }

            Thread.Sleep(PollIntervalMs);
            elapsed += PollIntervalMs;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void VerifyMainThreadId(int expectedMainThreadId)
    {
        FieldInfo? mainThreadField = typeof(KsaProgram).GetField("MainThreadId", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (mainThreadField?.GetValue(null) is int actualMainThreadId)
        {
            if (actualMainThreadId != expectedMainThreadId)
            {
                Log($"Warning: KSA.Program.MainThreadId is {actualMainThreadId}, expected {expectedMainThreadId}.", isError: true);
            }
            else
            {
                Log($"Verified KSA.Program.MainThreadId={actualMainThreadId}.");
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool WaitAndCheckModEnabled(string modId)
    {
        FieldInfo? manifestPreparedField = typeof(KsaModLibrary).GetField("_manifestPrepared", BindingFlags.NonPublic | BindingFlags.Static);
        int elapsed = 0;
        while (elapsed < BootWaitTimeoutMs)
        {
            bool manifestPrepared = manifestPreparedField?.GetValue(null) is bool flag && flag;
            IReadOnlyList<KsaModEntry>? mods = KsaModLibrary.Manifest?.Mods;
            if ((manifestPrepared || IsKsaLoaded()) && mods is not null)
            {
                foreach (KsaModEntry entry in mods)
                {
                    if (string.Equals(entry.Id, modId, StringComparison.OrdinalIgnoreCase))
                    {
                        return entry.Enabled;
                    }
                }

                // If manifest is prepared and does not list this mod explicitly, keep enabled
                // when launched via STARTUP_HOOKS.
                return true;
            }

            Thread.Sleep(PollIntervalMs);
            elapsed += PollIntervalMs;
        }

        return true;
    }

    private void EnableLocalization(string modDir)
    {
        try
        {
            string languageFile = Path.Combine(modDir, "Languages", "zh-CN.resx");
            LoadTranslations(languageFile);

            _previousProvider = LStrings.LocalizedStringProvider;
            _provider = TryGetLocalizedString;
            LStrings.SetLocalizedStringProvider(_provider);

            if (!_processExitHooked)
            {
                AppDomain.CurrentDomain.ProcessExit += (_, _) => Unload();
                _processExitHooked = true;
            }

            Log($"Loaded {_translations.Count} Simplified Chinese strings and installed LStrings provider.");
        }
        catch (Exception exception)
        {
            Log($"Failed to enable localization: {exception}", isError: true);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool IsKsaLoaded() => KsaProgram.IsLoaded;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static long GetFrameNumber()
    {
        try
        {
            FieldInfo? frameField = typeof(KsaProgram).GetField("FrameNumber", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            object? value = frameField?.GetValue(null);
            return value is null ? -1 : Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }
        catch
        {
            return -1;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WaitForKsaLoaded()
    {
        // Background thread: wait indefinitely while the user is in the start system selection dialog.
        while (!IsKsaLoaded())
        {
            Thread.Sleep(LoadedWaitIntervalMs);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WaitForLiveFrames(long targetFrames)
    {
        int elapsed = 0;
        bool loggedStall = false;
        while (true)
        {
            long frame = GetFrameNumber();
            if (frame >= targetFrames)
            {
                Log($"Render loop active (FrameNumber={frame}).");
                return;
            }

            if (!loggedStall && elapsed >= 5_000)
            {
                Log($"Still waiting for live render frames (FrameNumber={frame} after {elapsed} ms)...");
                loggedStall = true;
            }

            Thread.Sleep(LoadedWaitIntervalMs);
            elapsed += LoadedWaitIntervalMs;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void PrepareChineseFont(string modDir)
    {
        try
        {
            string fontPath = Path.Combine(modDir, $"{ChineseFontName}.ttf");
            if (!File.Exists(fontPath))
            {
                throw new FileNotFoundException("The Simplified Chinese font was not found.", fontPath);
            }

            FieldInfo fontFilesField = typeof(KsaFontManager).GetField("_fontFiles", BindingFlags.NonPublic | BindingFlags.Static)
                ?? throw new MissingFieldException(typeof(KsaFontManager).FullName, "_fontFiles");
            string[] fontFiles = (string[]?)fontFilesField.GetValue(null)
                ?? throw new InvalidOperationException("KSA's font manager has not been initialized.");

            int beforeCount = fontFiles.Length;
            if (!fontFiles.Any(path => string.Equals(
                Path.GetFileNameWithoutExtension(path),
                ChineseFontName,
                StringComparison.OrdinalIgnoreCase)))
            {
                fontFiles = fontFiles.Append(fontPath).ToArray();
                fontFilesField.SetValue(null, fontFiles);
            }
            Log($"FontManager._fontFiles count: {beforeCount} -> {fontFiles.Length}.");

            bool listedInCombo = IsFontListedInCombo(ChineseFontName);
            Log($"FontManager.FontFiles contains '{ChineseFontName}': {listedInCombo}.");
            if (!listedInCombo)
            {
                KsaFontManager.RegisterFont(fontPath);
                Log($"Called FontManager.RegisterFont('{fontPath}').");
            }

            long beforeFrame = GetFrameNumber();
            KsaGameSettings.Current.Interface.FontName = ChineseFontName;
            KsaProgram.ScheduleFontRebuild();
            Log($"Set FontName='{ChineseFontName}' and scheduled font rebuild at FrameNumber={beforeFrame}.");
        }
        catch (Exception exception)
        {
            UseFallbackFont($"Failed to prepare the Chinese font: {exception}");
        }
    }

    private static bool IsFontListedInCombo(string fontName)
    {
        FieldInfo? uiFontFilesField = typeof(KsaFontManager).GetField("FontFiles", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (uiFontFilesField?.GetValue(null) is not IEnumerable list)
        {
            return false;
        }

        foreach (object? item in list)
        {
            if (item is null)
            {
                continue;
            }

            Type itemType = item.GetType();
            string? nameValue = itemType.GetMethod("GetName", BindingFlags.Public | BindingFlags.Instance)?.Invoke(item, null)?.ToString();
            string? keyValue = itemType.GetMethod("GetKey", BindingFlags.Public | BindingFlags.Instance)?.Invoke(item, null)?.ToString();
            string? fallbackValue = item.ToString();

            if (string.Equals(nameValue, fontName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(keyValue, fontName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(fallbackValue, fontName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void VerifyFontRebuild()
    {
        try
        {
            FieldInfo? rebuildField = typeof(KsaProgram).GetField("_rebuildFontNeeded", BindingFlags.NonPublic | BindingFlags.Static);
            int elapsed = 0;
            bool rebuildPending = true;
            while (elapsed < FontRebuildWaitTimeoutMs)
            {
                rebuildPending = rebuildField?.GetValue(null) is bool flag && flag;
                if (!rebuildPending)
                {
                    break;
                }

                Thread.Sleep(PollIntervalMs);
                elapsed += PollIntervalMs;
            }

            // Allow one extra frame window for ImGui atlas upload after flag clears.
            Thread.Sleep(150);

            rebuildPending = rebuildField?.GetValue(null) is bool pendingFlag && pendingFlag;
            Log($"Font rebuild status: rebuildPending={rebuildPending}, FrameNumber={GetFrameNumber()}, elapsed={elapsed} ms");
            Log($"FontManager.Fonts keys: [{string.Join(", ", GetLoadedFontKeys())}]");
            if (!IsFontLoaded(ChineseFontName))
            {
                UseFallbackFont("KSA returned an empty pointer for the Chinese font.");
                return;
            }

            Log($"Activated font '{ChineseFontName}'.");
        }
        catch (Exception exception)
        {
            UseFallbackFont($"Chinese font verification failed: {exception}");
        }
    }

    private static IEnumerable<string> GetLoadedFontKeys()
    {
        FieldInfo? fontsField = typeof(KsaFontManager).GetField("Fonts", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (fontsField?.GetValue(null) is not IDictionary fonts)
        {
            return Array.Empty<string>();
        }

        var keys = new List<string>();
        foreach (object? key in fonts.Keys)
        {
            if (key is not null)
            {
                keys.Add(key.ToString() ?? string.Empty);
            }
        }
        return keys;
    }

    private static bool IsFontLoaded(string fontName)
    {
        FieldInfo fontsField = typeof(KsaFontManager).GetField("Fonts", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingFieldException(typeof(KsaFontManager).FullName, "Fonts");
        var fonts = (IDictionary?)fontsField.GetValue(null)
            ?? throw new InvalidOperationException("KSA's font dictionary is unavailable.");

        object? font = fonts[fontName];
        if (font is null)
        {
            return false;
        }

        MethodInfo isNullMethod = font.GetType().GetMethod("IsNull", BindingFlags.Public | BindingFlags.Instance)
            ?? throw new MissingMethodException(font.GetType().FullName, "IsNull");
        return !(bool)isNullMethod.Invoke(font, null)!;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void UseFallbackFont(string reason)
    {
        try
        {
            KsaGameSettings.Current.Interface.FontName = FallbackFontName;
            KsaProgram.ScheduleFontRebuild();
        }
        catch (Exception fallbackException)
        {
            Log($"Failed to restore the fallback font: {fallbackException}", isError: true);
        }

        Log($"{reason} Falling back to '{FallbackFontName}'.", isError: true);
    }

    private static string GetModDirectory()
    {
        return Path.GetDirectoryName(typeof(LocalizationLoader).Assembly.Location)
            ?? throw new InvalidOperationException("Could not locate the localization mod directory.");
    }

    private void LoadTranslations(string languageFile)
    {
        if (!File.Exists(languageFile))
        {
            throw new FileNotFoundException("Simplified Chinese language file was not found.", languageFile);
        }

        _translations.Clear();
        using var reader = new ResXReader(languageFile);

        foreach (KeyValuePair<string, ResXData> entry in reader.Data)
        {
            if (entry.Key is "Font" or "Language")
            {
                continue;
            }

            _translations[LStringId.From(entry.Key)] = entry.Value.Value;
        }
    }

    private bool TryGetLocalizedString(LString source, [NotNullWhen(true)] out string? localizedTemplate)
    {
        if (_translations.TryGetValue(source.Id, out string? translated))
        {
            localizedTemplate = translated;
            return true;
        }

        if (_previousProvider is not null)
        {
            return _previousProvider(source, out localizedTemplate);
        }

        localizedTemplate = null;
        return false;
    }
}
