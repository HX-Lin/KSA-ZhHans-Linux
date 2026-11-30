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
using HarmonyLib;
using KsaFontManager = KSA.FontManager;
using KsaGameSettings = KSA.GameSettings;
using KsaProgram = KSA.Program;

namespace KSAZhHans.Loader;

internal static class KsaZhHansEntry
{
    private static LocalizationLoader? _loader;

    public static void InitializeOnStartup(int mainThreadId)
    {
        var loader = new LocalizationLoader();
        _loader = loader;
        loader.Start(mainThreadId);
    }

    internal static LocalizationLoader? Instance => _loader;
}

public sealed class LocalizationLoader
{
    private const string ChineseFontName = "NotoSansSC-Regular";
    private const string FallbackFontName = "JetBrainsMono-Regular";
    private const string HarmonyId = "ksa.zhhans.linux";

    private static readonly object LogLock = new();
    private static string? _logFilePath;

    private static LocalizationLoader? _activeInstance;
    private readonly Dictionary<LStringId, string> _translations = new();
    private LocalizedStrings.GetLocalizedStringDelegate? _previousProvider;
    private LocalizedStrings.GetLocalizedStringDelegate? _provider;

    private Harmony? _harmony;
    private string _modDir = string.Empty;
    private int _localizationHooked;
    private int _imguiHooked;
    private int _ksaHooked;
    private bool _initialFontApplied;
    private bool _fontActivatedLogged;
    private bool _fallbackTriggered;
    private bool _processExitHooked;

    public void Start(int mainThreadId = 0)
    {
        _activeInstance = this;
        _modDir = GetModDirectory();
        string modId = Path.GetFileName(_modDir);
        if (string.IsNullOrWhiteSpace(modId))
        {
            modId = "KSA-ZhHans";
        }

        InitLogFile(_modDir);
        Log($"Session started (Harmony StartupHook). ModDir='{_modDir}', ModId='{modId}', ThreadId={mainThreadId}");

        string manifestPath = Path.GetFullPath(Path.Combine(_modDir, "..", "..", "manifest.toml"));
        bool enabled = IsModEnabledInManifestFile(manifestPath, modId);
        Log($"Manifest enabled check for '{modId}' ({manifestPath}): {enabled}");
        if (!enabled)
        {
            Log($"Mod '{modId}' is disabled in manifest.toml; skipping all hooks.");
            return;
        }

        try
        {
            string uiJsonPath = Path.Combine(_modDir, "Languages", "ui-zh-CN.json");
            UiTranslator.LoadFromFile(uiJsonPath);
            Log($"Loaded UI dictionary: exact={UiTranslator.ExactCount}, prefixes={UiTranslator.PrefixCount}, suffixes={UiTranslator.SuffixCount}, replaces={UiTranslator.ReplaceCount}");
        }
        catch (Exception ex)
        {
            Log($"Failed to load UI translation dictionary: {ex}", isError: true);
        }

        try
        {
            string languageFile = Path.Combine(_modDir, "Languages", "zh-CN.resx");
            LoadTranslations(languageFile);
            Log($"Loaded {_translations.Count} RESX translations from '{languageFile}'.");
        }
        catch (Exception ex)
        {
            Log($"Failed to load zh-CN.resx: {ex}", isError: true);
        }

        _harmony = new Harmony(HarmonyId);

        if (!_processExitHooked)
        {
            AppDomain.CurrentDomain.ProcessExit += (_, _) => Unload();
            _processExitHooked = true;
        }

        AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoaded;
        foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies())
        {
            TryHookAssembly(loaded);
        }
    }

    public void Unload()
    {
        AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoaded;

        if (_harmony is not null)
        {
            try
            {
                _harmony.UnpatchAll(HarmonyId);
            }
            catch
            {
                // Best-effort cleanup on shutdown.
            }
        }

        try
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
        }
        catch
        {
            // Ignore shutdown errors if Brutal.Localization was not loaded.
        }

        _translations.Clear();
        _provider = null;
        _previousProvider = null;
    }

    private void OnAssemblyLoaded(object? sender, AssemblyLoadEventArgs args)
    {
        TryHookAssembly(args.LoadedAssembly);
    }

    private void TryHookAssembly(Assembly assembly)
    {
        string? name = assembly.GetName().Name;
        if (string.IsNullOrEmpty(name))
        {
            return;
        }

        switch (name)
        {
            case "Brutal.Localization":
                if (Interlocked.Exchange(ref _localizationHooked, 1) == 0)
                {
                    EnsureLocalizedStringProvider();
                }
                break;

            case "Brutal.ImGui":
                if (Interlocked.Exchange(ref _imguiHooked, 1) == 0 && _harmony is not null)
                {
                    ApplyImGuiHooks(_harmony);
                }
                break;

            case "KSA":
                if (Interlocked.Exchange(ref _ksaHooked, 1) == 0 && _harmony is not null)
                {
                    ApplyKsaHooks(_harmony, assembly);
                }
                break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void EnsureLocalizedStringProvider()
    {
        try
        {
            if (_translations.Count == 0)
            {
                return;
            }

            _provider ??= TryGetLocalizedString;
            LocalizedStrings.GetLocalizedStringDelegate? current = LStrings.LocalizedStringProvider;
            if (!ReferenceEquals(current, _provider))
            {
                _previousProvider = current;
                LStrings.SetLocalizedStringProvider(_provider);
                Log($"Installed LStrings provider ({_translations.Count} strings).");
            }
        }
        catch (Exception ex)
        {
            Log($"Failed to install LStrings provider: {ex}", isError: true);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ApplyImGuiHooks(Harmony harmony)
    {
        try
        {
            (int patched, int skipped) = ImGuiPatches.Apply(harmony, msg => Log(msg));
            Log($"Applied ImGui Harmony transpilers: patched={patched}, skipped={skipped}.");
        }
        catch (Exception ex)
        {
            Log($"Failed to apply ImGui Harmony transpilers: {ex}", isError: true);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ApplyKsaHooks(Harmony harmony, Assembly ksaAssembly)
    {
        PatchMethod(
            harmony,
            ksaAssembly.GetType("KSA.Languages")?.GetMethod("OnApplicationStart", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static),
            postfix: nameof(LanguagesOnApplicationStartPostfix),
            label: "KSA.Languages.OnApplicationStart");

        PatchMethod(
            harmony,
            ksaAssembly.GetType("KSA.ModLibrary")?.GetMethod("PrepareAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static),
            postfix: nameof(ModLibraryPrepareAllPostfix),
            label: "KSA.ModLibrary.PrepareAll");

        PatchMethod(
            harmony,
            ksaAssembly.GetType("KSA.StringTokenParser")?.GetMethod("Parse", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, new[] { typeof(string) }),
            prefix: nameof(StringTokenParserParsePrefix),
            label: "KSA.StringTokenParser.Parse");

        PatchMethod(
            harmony,
            typeof(KsaFontManager).GetMethod("RegenerateFonts", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static),
            prefix: nameof(RegenerateFontsPrefix),
            postfix: nameof(RegenerateFontsPostfix),
            label: "KSA.FontManager.RegenerateFonts");
    }

    private static void PatchMethod(
        Harmony harmony,
        MethodInfo? target,
        string? prefix = null,
        string? postfix = null,
        string? label = null)
    {
        if (target is null)
        {
            Log($"Skipped Harmony patch: target method '{label}' was not found.", isError: true);
            return;
        }

        try
        {
            HarmonyMethod? pre = prefix is null ? null : new HarmonyMethod(typeof(LocalizationLoader).GetMethod(prefix, BindingFlags.NonPublic | BindingFlags.Static)!);
            HarmonyMethod? post = postfix is null ? null : new HarmonyMethod(typeof(LocalizationLoader).GetMethod(postfix, BindingFlags.NonPublic | BindingFlags.Static)!);
            harmony.Patch(target, prefix: pre, postfix: post);
            Log($"Patched {label ?? target.Name}.");
        }
        catch (Exception ex)
        {
            Log($"Failed to patch {label ?? target.Name}: {ex}", isError: true);
        }
    }

    private static void LanguagesOnApplicationStartPostfix()
    {
        _activeInstance?.EnsureLocalizedStringProvider();
    }

    private static void ModLibraryPrepareAllPostfix()
    {
        _activeInstance?.EnsureLocalizedStringProvider();
    }

    private static void StringTokenParserParsePrefix(ref string __0)
    {
        if (!string.IsNullOrEmpty(__0))
        {
            __0 = UiTranslator.TranslateManaged(__0);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RegenerateFontsPrefix()
    {
        LocalizationLoader? loader = _activeInstance;
        if (loader is null || loader._fallbackTriggered)
        {
            return;
        }

        try
        {
            string fontPath = Path.Combine(loader._modDir, $"{ChineseFontName}.ttf");
            if (!File.Exists(fontPath))
            {
                Log($"Chinese font file not found at '{fontPath}'.", isError: true);
                return;
            }

            FieldInfo? fontFilesField = typeof(KsaFontManager).GetField("_fontFiles", BindingFlags.NonPublic | BindingFlags.Static);
            if (fontFilesField?.GetValue(null) is string[] fontFiles)
            {
                bool alreadyFirst = fontFiles.Length > 0 && string.Equals(
                    Path.GetFileNameWithoutExtension(fontFiles[0]),
                    ChineseFontName,
                    StringComparison.OrdinalIgnoreCase);
                bool hasDuplicates = fontFiles.Count(path => string.Equals(
                    Path.GetFileNameWithoutExtension(path),
                    ChineseFontName,
                    StringComparison.OrdinalIgnoreCase)) > 1;

                if (!alreadyFirst || hasDuplicates)
                {
                    // KSA.FontManager.RegenerateFonts swaps _fontFiles[0] <-> _fontFiles[FindIndex(fontName)]
                    // before loading SmallFont from _fontFiles[idx]. Keep Chinese font at index 0 so the swap
                    // is a no-op and SmallFont / tooltips also load NotoSansSC-Regular.ttf.
                    string[] updated = new[] { fontPath }
                        .Concat(fontFiles.Where(path => !string.Equals(
                            Path.GetFileNameWithoutExtension(path),
                            ChineseFontName,
                            StringComparison.OrdinalIgnoreCase)))
                        .ToArray();
                    fontFilesField.SetValue(null, updated);
                    Log($"Pinned '{fontPath}' to index 0 of FontManager._fontFiles ({fontFiles.Length} -> {updated.Length}).");
                }
            }

            if (!IsFontListedInCombo(ChineseFontName))
            {
                KsaFontManager.RegisterFont(fontPath);
                Log($"Registered '{ChineseFontName}' into FontManager.FontFiles.");
            }

            if (!loader._initialFontApplied)
            {
                loader._initialFontApplied = true;
                var interfaceSettings = KsaGameSettings.Current?.Interface;
                if (interfaceSettings is not null)
                {
                    string currentFont = interfaceSettings.FontName ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(currentFont) ||
                        string.Equals(currentFont, FallbackFontName, StringComparison.OrdinalIgnoreCase))
                    {
                        interfaceSettings.FontName = ChineseFontName;
                        Log($"Set startup interface font in memory to '{ChineseFontName}' (was '{currentFont}').");
                    }
                    else
                    {
                        Log($"Keeping configured interface font '{currentFont}'.");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log($"Error in RegenerateFontsPrefix: {ex}", isError: true);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RegenerateFontsPostfix()
    {
        LocalizationLoader? loader = _activeInstance;
        if (loader is null)
        {
            return;
        }

        try
        {
            string? selectedFont = KsaGameSettings.Current?.Interface?.FontName;
            if (!string.Equals(selectedFont, ChineseFontName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (IsFontLoaded(ChineseFontName))
            {
                AliasAuxiliaryFonts();
                if (!loader._fontActivatedLogged)
                {
                    loader._fontActivatedLogged = true;
                    Log($"Activated font '{ChineseFontName}' and aliased auxiliary fonts (Fonts keys: [{string.Join(", ", GetLoadedFontKeys())}]).");
                }
                return;
            }

            if (!loader._fallbackTriggered)
            {
                loader._fallbackTriggered = true;
                Log($"'{ChineseFontName}' failed to load (null ImFontPtr). Falling back to '{FallbackFontName}'.", isError: true);
                if (KsaGameSettings.Current?.Interface is not null)
                {
                    KsaGameSettings.Current.Interface.FontName = FallbackFontName;
                    KsaProgram.ScheduleFontRebuild();
                }
            }
        }
        catch (Exception ex)
        {
            Log($"Error in RegenerateFontsPostfix: {ex}", isError: true);
        }
    }

    internal static bool IsModEnabledInManifestFile(string manifestPath, string modId)
    {
        if (!File.Exists(manifestPath))
        {
            return true;
        }

        string? currentId = null;
        bool? currentEnabled = null;
        bool inModBlock = false;

        foreach (string rawLine in File.ReadLines(manifestPath))
        {
            string line = rawLine.Trim();
            int commentIdx = line.IndexOf('#');
            if (commentIdx >= 0)
            {
                line = line[..commentIdx].Trim();
            }

            if (string.IsNullOrEmpty(line))
            {
                continue;
            }

            if (line.StartsWith('['))
            {
                if (inModBlock && string.Equals(currentId, modId, StringComparison.OrdinalIgnoreCase))
                {
                    return currentEnabled ?? true;
                }

                inModBlock = string.Equals(line, "[[mods]]", StringComparison.OrdinalIgnoreCase);
                currentId = null;
                currentEnabled = null;
                continue;
            }

            if (!inModBlock)
            {
                continue;
            }

            int eqIdx = line.IndexOf('=');
            if (eqIdx <= 0)
            {
                continue;
            }

            string key = line[..eqIdx].Trim();
            string val = line[(eqIdx + 1)..].Trim();

            if (string.Equals(key, "id", StringComparison.OrdinalIgnoreCase))
            {
                currentId = val.Trim('"', '\'');
            }
            else if (string.Equals(key, "enabled", StringComparison.OrdinalIgnoreCase) &&
                     bool.TryParse(val, out bool parsedEnabled))
            {
                currentEnabled = parsedEnabled;
            }
        }

        if (inModBlock && string.Equals(currentId, modId, StringComparison.OrdinalIgnoreCase))
        {
            return currentEnabled ?? true;
        }

        return true;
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
        FieldInfo? fontsField = typeof(KsaFontManager).GetField("Fonts", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (fontsField?.GetValue(null) is not IDictionary fonts)
        {
            return false;
        }

        object? font = fonts[fontName];
        if (font is null)
        {
            return false;
        }

        MethodInfo? isNullMethod = font.GetType().GetMethod("IsNull", BindingFlags.Public | BindingFlags.Instance);
        return isNullMethod is not null && !(bool)isNullMethod.Invoke(font, null)!;
    }

    private static void AliasAuxiliaryFonts()
    {
        FieldInfo? fontsField = typeof(KsaFontManager).GetField("Fonts", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (fontsField?.GetValue(null) is not IDictionary fonts)
        {
            return;
        }

        object? chineseFont = fonts[ChineseFontName];
        if (chineseFont is null)
        {
            return;
        }

        foreach (string alias in new[] { "MilSpec33558", "3270-Regular", "BrutalDefault" })
        {
            if (fonts.Contains(alias))
            {
                fonts[alias] = chineseFont;
            }
        }

        Type? consoleStyleType = typeof(KsaProgram).Assembly.GetType("KSA.ConsoleStyle");
        FieldInfo? fontCacheFrameField = consoleStyleType?.GetField("_fontCacheFrame", BindingFlags.NonPublic | BindingFlags.Static);
        fontCacheFrameField?.SetValue(null, -1);

        FieldInfo? consoleFontField = typeof(KsaFontManager).GetField("ConsoleFont", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        consoleFontField?.SetValue(null, chineseFont);

        FieldInfo? consoleWindowField = typeof(KsaProgram).GetField("ConsoleWindow", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        object? consoleWindow = consoleWindowField?.GetValue(null);
        if (consoleWindow is not null)
        {
            FieldInfo? windowFontPtrField = consoleWindow.GetType().GetField("FontPtr", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            windowFontPtrField?.SetValue(consoleWindow, chineseFont);
        }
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
