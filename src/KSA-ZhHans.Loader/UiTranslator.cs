using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Brutal.ImGuiApi;

namespace KSAZhHans.Loader
{
    internal static class UiTranslator
    {
        private static readonly ConcurrentDictionary<string, string> _compositeCache = new(StringComparer.Ordinal);
        private static readonly ConcurrentDictionary<string, byte[]> _utf8Cache = new(StringComparer.Ordinal);
        private const int MaxCompositeCacheEntries = 4096;
        private const int MaxUtf8CacheEntries = 8192;

        private static Dictionary<string, string> _exact = new(StringComparer.Ordinal);
        private static Dictionary<string, string> _exactIgnoreCase = new(StringComparer.OrdinalIgnoreCase);
        private static (string From, string To)[] _prefixes = Array.Empty<(string, string)>();
        private static (string From, string To)[] _suffixes = Array.Empty<(string, string)>();
        private static (string From, string To)[] _replaces = Array.Empty<(string, string)>();
        private static volatile bool _loaded;

        public static int ExactCount => _exact.Count;
        public static int PrefixCount => _prefixes.Length;
        public static int SuffixCount => _suffixes.Length;
        public static int ReplaceCount => _replaces.Length;

        public static void LoadFromFile(string jsonPath)
        {
            if (!File.Exists(jsonPath))
            {
                return;
            }

            using var stream = File.OpenRead(jsonPath);
            using var doc = JsonDocument.Parse(stream);
            JsonElement root = doc.RootElement;

            var exact = new Dictionary<string, string>(StringComparer.Ordinal);
            var exactIgnoreCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var utf8Cache = new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal);
            if (root.TryGetProperty("exact", out JsonElement exactElem) && exactElem.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in exactElem.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        string? val = prop.Value.GetString();
                        if (!string.IsNullOrEmpty(val))
                        {
                            exact[prop.Name] = val;
                            if (prop.Name.Length >= 2)
                            {
                                exactIgnoreCase.TryAdd(prop.Name, val);
                            }
                            utf8Cache.TryAdd(val, Encoding.UTF8.GetBytes(val + "\0"));
                        }
                    }
                }
            }

            var prefixes = ReadPairArray(root, "prefixes");
            var suffixes = ReadPairArray(root, "suffixes");
            var replaces = ReadPairArray(root, "replaces");

            Array.Sort(prefixes, (a, b) => b.From.Length.CompareTo(a.From.Length));
            Array.Sort(suffixes, (a, b) => b.From.Length.CompareTo(a.From.Length));
            Array.Sort(replaces, (a, b) => b.From.Length.CompareTo(a.From.Length));

            _exact = exact;
            _exactIgnoreCase = exactIgnoreCase;
            _prefixes = prefixes;
            _suffixes = suffixes;
            _replaces = replaces;
            _compositeCache.Clear();
            _utf8Cache.Clear();
            foreach (var kv in utf8Cache)
            {
                _utf8Cache.TryAdd(kv.Key, kv.Value);
            }
            _loaded = true;
        }

        private static (string From, string To)[] ReadPairArray(JsonElement root, string propertyName)
        {
            if (!root.TryGetProperty(propertyName, out JsonElement elem) || elem.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<(string, string)>();
            }

            var list = new List<(string From, string To)>();
            foreach (JsonElement item in elem.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() >= 2)
                {
                    string? from = item[0].GetString();
                    string? to = item[1].GetString();
                    if (!string.IsNullOrEmpty(from) && to != null)
                    {
                        list.Add((from, to));
                    }
                }
            }

            return list.ToArray();
        }

        internal static ImString ToSafeImString(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return ImString.Empty;
            }

            if (!_utf8Cache.TryGetValue(s, out byte[]? buf))
            {
                buf = Encoding.UTF8.GetBytes(s + "\0");
                if (_utf8Cache.Count < MaxUtf8CacheEntries)
                {
                    _utf8Cache.TryAdd(s, buf);
                }
            }

            return new ImString(new ReadOnlySpan<byte>(buf, 0, buf.Length - 1));
        }

        public static void TranslateDisplay(ref ImString text)
        {
            if (!_loaded || text.IsNull() || text.IsEmpty)
            {
                return;
            }

            ReadOnlySpan<byte> span = text.AsSpan();
            if (!MayContainAsciiLetter(span))
            {
                return;
            }

            string raw = text.ToString();
            if (TryTranslateVisible(raw, out string translated))
            {
                text = ToSafeImString(translated);
            }
        }

        public static void TranslateWidget(ref ImString label)
        {
            if (!_loaded || label.IsNull() || label.IsEmpty)
            {
                return;
            }

            ReadOnlySpan<byte> span = label.AsSpan();
            if (!MayContainAsciiLetter(span))
            {
                return;
            }

            string raw = label.ToString();
            int tripleIdx = raw.IndexOf("###", StringComparison.Ordinal);
            if (tripleIdx >= 0)
            {
                if (tripleIdx == 0)
                {
                    return;
                }

                string visible = raw[..tripleIdx];
                if (TryTranslateVisible(visible, out string translated))
                {
                    label = ToSafeImString(translated + raw[tripleIdx..]);
                }
                return;
            }

            int doubleIdx = raw.IndexOf("##", StringComparison.Ordinal);
            if (doubleIdx >= 0)
            {
                if (doubleIdx == 0)
                {
                    return;
                }

                string visible = raw[..doubleIdx];
                if (TryTranslateVisible(visible, out string translated))
                {
                    label = ToSafeImString(translated + raw[doubleIdx..]);
                }
                return;
            }

            if (TryTranslateVisible(raw, out string fullTranslated))
            {
                // Preserve exact Dear ImGui widget/window ID when no explicit ##/### suffix existed.
                label = ToSafeImString(fullTranslated + "###" + raw);
            }
        }

        public static void TranslateCalcTextSize(ref ImString text, bool hideTextAfterDoubleHash)
        {
            if (hideTextAfterDoubleHash)
            {
                TranslateWidget(ref text);
            }
            else
            {
                TranslateDisplay(ref text);
            }
        }

        public static string TranslateManaged(string text)
        {
            if (!_loaded || string.IsNullOrEmpty(text))
            {
                return text;
            }

            return TryTranslateVisible(text, out string translated) ? translated : text;
        }

        public static bool TryTranslateVisible(string raw, out string translated)
        {
            if (_exact.TryGetValue(raw, out translated!))
            {
                return true;
            }

            if (_compositeCache.TryGetValue(raw, out translated!))
            {
                return true;
            }

            int lead = 0;
            while (lead < raw.Length && raw[lead] == ' ')
            {
                lead++;
            }

            int trail = 0;
            while (trail < raw.Length - lead && raw[raw.Length - 1 - trail] == ' ')
            {
                trail++;
            }

            if (lead + trail >= raw.Length)
            {
                translated = raw;
                return false;
            }

            string core = (lead > 0 || trail > 0) ? raw.Substring(lead, raw.Length - lead - trail) : raw;
            if (!TryTranslateUnpadded(core, out string coreTranslated))
            {
                translated = raw;
                return false;
            }

            string working = (lead > 0 || trail > 0)
                ? string.Concat(raw.AsSpan(0, lead), coreTranslated, raw.AsSpan(raw.Length - trail))
                : coreTranslated;

            if (_compositeCache.Count < MaxCompositeCacheEntries)
            {
                _compositeCache.TryAdd(raw, working);
            }

            translated = working;
            return true;
        }

        private static bool TryTranslateUnpadded(string text, out string translated)
        {
            if (_exact.TryGetValue(text, out translated!))
            {
                return true;
            }

            if (text.Length >= 2 && _exactIgnoreCase.TryGetValue(text, out translated!))
            {
                return true;
            }

            if (text.Length > 1 && text[^1] == ':')
            {
                string withoutColon = text[..^1];
                if (_exact.TryGetValue(withoutColon, out string? baseTranslated) ||
                    (withoutColon.Length >= 2 && _exactIgnoreCase.TryGetValue(withoutColon, out baseTranslated)))
                {
                    translated = baseTranslated + "：";
                    return true;
                }
            }

            int dblSpace = text.LastIndexOf("  ", StringComparison.Ordinal);
            if (dblSpace > 0 && IsFractionToken(text.AsSpan(dblSpace + 2)))
            {
                string left = text[..dblSpace];
                if (_exact.TryGetValue(left, out string? leftTranslated) ||
                    (left.Length >= 2 && _exactIgnoreCase.TryGetValue(left, out leftTranslated)))
                {
                    translated = leftTranslated + text[dblSpace..];
                    return true;
                }
            }

            if (text.StartsWith("Core", StringComparison.Ordinal) && TryTranslateCoreId(text, out translated))
            {
                return true;
            }

            int colonSpace = text.IndexOf(": ", StringComparison.Ordinal);
            if (colonSpace > 0 && IsAllDigits(text.AsSpan(0, colonSpace)))
            {
                int slash = text.IndexOf('/', colonSpace + 2);
                if (slash > colonSpace + 2 && slash < text.Length - 1)
                {
                    string left = text.Substring(colonSpace + 2, slash - (colonSpace + 2));
                    string right = text[(slash + 1)..];
                    bool leftChanged = TryTranslateCoreOrExact(left, out string leftTr);
                    bool rightChanged = TryTranslateCoreOrExact(right, out string rightTr);
                    if (leftChanged || rightChanged)
                    {
                        translated = $"{text[..colonSpace]}: {leftTr}/{rightTr}";
                        return true;
                    }
                }
            }

            for (int i = 0; i < _prefixes.Length; i++)
            {
                var (from, to) = _prefixes[i];
                if (text.StartsWith(from, StringComparison.Ordinal))
                {
                    string rawRest = text[from.Length..];
                    if (_exact.TryGetValue(rawRest, out string? exactRest) ||
                        (rawRest.Length >= 2 && _exactIgnoreCase.TryGetValue(rawRest, out exactRest)))
                    {
                        translated = to + exactRest;
                        return true;
                    }

                    string rest = ApplyReplaces(ApplySuffix(rawRest));
                    translated = to + rest;
                    return true;
                }
            }

            string suffixed = ApplySuffix(text);
            if (!ReferenceEquals(suffixed, text))
            {
                translated = ApplyReplaces(suffixed);
                return true;
            }

            string replaced = ApplyReplaces(text);
            if (!ReferenceEquals(replaced, text))
            {
                translated = replaced;
                return true;
            }

            translated = text;
            return false;
        }

        private static string ApplySuffix(string text)
        {
            for (int i = 0; i < _suffixes.Length; i++)
            {
                var (from, to) = _suffixes[i];
                if (text.Length > from.Length && text.EndsWith(from, StringComparison.Ordinal))
                {
                    string head = text[..^from.Length];
                    if (_exact.TryGetValue(head, out string? headTr))
                    {
                        return headTr + to;
                    }

                    return head + to;
                }
            }

            return text;
        }

        private static string ApplyReplaces(string text)
        {
            if (_replaces.Length == 0 || string.IsNullOrEmpty(text))
            {
                return text;
            }

            string current = text;
            for (int i = 0; i < _replaces.Length; i++)
            {
                var (from, to) = _replaces[i];
                if (current.Contains(from, StringComparison.Ordinal))
                {
                    current = current.Replace(from, to, StringComparison.Ordinal);
                }
            }

            return current;
        }

        private static bool TryTranslateCoreOrExact(string text, out string translated)
        {
            if (_exact.TryGetValue(text, out translated!))
            {
                return true;
            }

            if (text.Length >= 2 && _exactIgnoreCase.TryGetValue(text, out translated!))
            {
                return true;
            }

            if (text.StartsWith("Core", StringComparison.Ordinal) && TryTranslateCoreId(text, out translated))
            {
                return true;
            }

            translated = text;
            return false;
        }

        private static bool TryTranslateCoreId(string text, out string translated)
        {
            string coreBase = text;
            string extraSuffix = string.Empty;
            if (coreBase.EndsWith("_Model", StringComparison.Ordinal))
            {
                coreBase = coreBase[..^6];
                extraSuffix = " 模型";
            }
            else if (coreBase.EndsWith("_Anim", StringComparison.Ordinal))
            {
                coreBase = coreBase[..^5];
                extraSuffix = " 动画";
            }

            if (extraSuffix.Length > 0 && _exact.TryGetValue(coreBase, out string? baseTr))
            {
                translated = baseTr + extraSuffix;
                return true;
            }

            int digitStart = coreBase.Length;
            while (digitStart > 0 && coreBase[digitStart - 1] >= '0' && coreBase[digitStart - 1] <= '9')
            {
                digitStart--;
            }

            if (digitStart > 0 && digitStart < coreBase.Length)
            {
                string stem = coreBase[..digitStart];
                string num = coreBase[digitStart..];
                if (_exact.TryGetValue(stem, out string? stemTr))
                {
                    translated = $"{stemTr} #{num}{extraSuffix}";
                    return true;
                }
            }

            translated = text;
            return false;
        }

        private static bool IsAllDigits(ReadOnlySpan<char> span)
        {
            if (span.IsEmpty)
            {
                return false;
            }

            for (int i = 0; i < span.Length; i++)
            {
                char c = span[i];
                if (c < '0' || c > '9')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsFractionToken(ReadOnlySpan<char> span)
        {
            int slash = span.IndexOf('/');
            if (slash <= 0 || slash >= span.Length - 1)
            {
                return false;
            }

            for (int i = 0; i < span.Length; i++)
            {
                if (i == slash)
                {
                    continue;
                }

                char c = span[i];
                if (c < '0' || c > '9')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool MayContainAsciiLetter(ReadOnlySpan<byte> utf8)
        {
            for (int i = 0; i < utf8.Length; i++)
            {
                byte b = utf8[i];
                if ((uint)(b - 'A') <= ('Z' - 'A') || (uint)(b - 'a') <= ('z' - 'a'))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
