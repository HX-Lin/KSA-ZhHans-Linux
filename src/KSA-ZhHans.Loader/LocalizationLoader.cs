using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Reflection;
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
    public static void Run()
    {
        var loader = new LocalizationLoader();
        loader.Start();
    }
}

public sealed class LocalizationLoader
{
    private const string ChineseFontName = "NotoSansSC-Regular";
    private const string FallbackFontName = "JetBrainsMono-Regular";
    private const int PollIntervalMs = 50;
    private const int BootWaitTimeoutMs = 120_000;
    private const int FontRebuildWaitTimeoutMs = 15_000;

    private readonly Dictionary<LStringId, string> _translations = new();
    private LocalizedStrings.GetLocalizedStringDelegate? _previousProvider;
    private LocalizedStrings.GetLocalizedStringDelegate? _provider;
    private bool _processExitHooked;

    public void Start()
    {
        string modDir = GetModDirectory();
        string modId = Path.GetFileName(modDir);
        if (string.IsNullOrWhiteSpace(modId))
        {
            modId = "KSA-ZhHans";
        }

        if (!WaitAndCheckModEnabled(modId))
        {
            Console.WriteLine($"[KSA-ZhHans] Mod '{modId}' is disabled in manifest.toml; skipping.");
            return;
        }

        EnableLocalization(modDir);

        if (!WaitForKsaBootAndFontFiles())
        {
            Console.Error.WriteLine("[KSA-ZhHans] Timed out waiting for KSA boot / font manager initialization.");
            return;
        }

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

    private static bool WaitAndCheckModEnabled(string modId)
    {
        int elapsed = 0;
        while (elapsed < BootWaitTimeoutMs)
        {
            IReadOnlyList<KsaModEntry>? mods = KsaModLibrary.Manifest?.Mods;
            if (mods is not null && mods.Count > 0)
            {
                foreach (KsaModEntry entry in mods)
                {
                    if (string.Equals(entry.Id, modId, StringComparison.OrdinalIgnoreCase))
                    {
                        return entry.Enabled;
                    }
                }

                // If KSA has finished loading and manifest has entries without this mod, keep enabled
                // when explicitly launched via DOTNET_STARTUP_HOOKS.
                if (KsaProgram.IsLoaded)
                {
                    return true;
                }
            }

            if (KsaProgram.IsLoaded)
            {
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

            Console.WriteLine($"[KSA-ZhHans] Loaded {_translations.Count} Simplified Chinese strings.");
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"[KSA-ZhHans] Failed to enable localization: {exception}");
        }
    }

    private static bool WaitForKsaBootAndFontFiles()
    {
        FieldInfo? fontFilesField = typeof(KsaFontManager).GetField("_fontFiles", BindingFlags.NonPublic | BindingFlags.Static);
        int elapsed = 0;
        while (elapsed < BootWaitTimeoutMs)
        {
            if (KsaProgram.IsLoaded && fontFilesField?.GetValue(null) is string[])
            {
                return true;
            }

            Thread.Sleep(PollIntervalMs);
            elapsed += PollIntervalMs;
        }

        return false;
    }

    private void PrepareChineseFont(string modDir)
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

            if (!fontFiles.Any(path => string.Equals(
                Path.GetFileNameWithoutExtension(path),
                ChineseFontName,
                StringComparison.OrdinalIgnoreCase)))
            {
                fontFilesField.SetValue(null, fontFiles.Append(fontPath).ToArray());
            }

            if (!IsFontListedInCombo(ChineseFontName))
            {
                KsaFontManager.RegisterFont(fontPath);
            }

            KsaGameSettings.Current.Interface.FontName = ChineseFontName;
            KsaProgram.ScheduleFontRebuild();
            Console.WriteLine("[KSA-ZhHans] Registered font path and scheduled a safe font rebuild.");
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

            string? value = item.ToString();
            if (string.Equals(value, fontName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private void VerifyFontRebuild()
    {
        try
        {
            FieldInfo? rebuildField = typeof(KsaProgram).GetField("_rebuildFontNeeded", BindingFlags.NonPublic | BindingFlags.Static);
            int elapsed = 0;
            while (elapsed < FontRebuildWaitTimeoutMs)
            {
                bool rebuildPending = rebuildField?.GetValue(null) is bool flag && flag;
                if (!rebuildPending)
                {
                    break;
                }

                Thread.Sleep(PollIntervalMs);
                elapsed += PollIntervalMs;
            }

            // Allow one extra frame window for ImGui atlas upload after flag clears.
            Thread.Sleep(150);

            if (!IsFontLoaded(ChineseFontName))
            {
                UseFallbackFont("KSA returned an empty pointer for the Chinese font.");
                return;
            }

            Console.WriteLine($"[KSA-ZhHans] Activated font '{ChineseFontName}'.");
        }
        catch (Exception exception)
        {
            UseFallbackFont($"Chinese font verification failed: {exception}");
        }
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

    private static void UseFallbackFont(string reason)
    {
        try
        {
            KsaGameSettings.Current.Interface.FontName = FallbackFontName;
            KsaProgram.ScheduleFontRebuild();
        }
        catch (Exception fallbackException)
        {
            Console.Error.WriteLine($"[KSA-ZhHans] Failed to restore the fallback font: {fallbackException}");
        }

        Console.Error.WriteLine($"[KSA-ZhHans] {reason} Falling back to '{FallbackFontName}'.");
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
