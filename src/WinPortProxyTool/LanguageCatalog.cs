using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WinPortProxyTool;

internal static class LanguageCatalog
{
    private const string Prefix = "WinPortProxyTool.Localization.";
    private const string Suffix = ".json";
    private const string DefaultCode = "zh-CN";
    private static readonly Regex FormatTokens = new(@"\{\{|\}\}|\{([0-9]+)\}|[{}]");

    public static IReadOnlyList<Language> Languages { get; } = Load();
    public static Language Default { get; } = Languages.Single(language => language.Code == DefaultCode);
    private static Language English { get; } = Languages.Single(language => language.Code == "en");

    internal sealed record Language(string Code, string Name, IReadOnlyDictionary<string, string> Strings)
    {
        public string Get(string key) => Strings.TryGetValue(key, out var text) ? text : English.Strings[key];

        public string Format(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture, Get(key), args);

        public string Count(string key, int count)
        {
            var singularKey = key + ".One";
            var text = count == 1 && Strings.TryGetValue(singularKey, out var singular) ? singular
                : Strings.TryGetValue(key, out var general) ? general
                : count == 1 && English.Strings.TryGetValue(singularKey, out singular) ? singular
                : English.Strings[key];
            return string.Format(CultureInfo.InvariantCulture, text, count);
        }
    }

    private static Language[] Load()
    {
        var assembly = typeof(LanguageCatalog).Assembly;
        var languages = new List<Language>();
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            if (!resource.StartsWith(Prefix, StringComparison.Ordinal) || !resource.EndsWith(Suffix, StringComparison.Ordinal))
                continue;

            var code = resource[Prefix.Length..^Suffix.Length];
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var document = JsonDocument.Parse(stream);
            var name = ReadText(document.RootElement.GetProperty("name"), code, "name");
            var strings = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in document.RootElement.GetProperty("strings").EnumerateObject())
            {
                if (!strings.TryAdd(entry.Name, ReadText(entry.Value, code, entry.Name)))
                    throw new InvalidDataException($"{code}: duplicate localization key '{entry.Name}'.");
            }
            languages.Add(new Language(code, name, strings));
        }

        var reference = languages.Single(language => language.Code == "en").Strings;
        var placeholders = reference.ToDictionary(entry => entry.Key, entry => PlaceholderIndexes(entry.Value, "en", entry.Key));
        foreach (var language in languages.Where(language => language.Code != "en"))
        {
            foreach (var (key, text) in language.Strings)
            {
                if (!placeholders.TryGetValue(key, out var expected))
                    throw new InvalidDataException($"{language.Code}: unknown localization key '{key}'.");
                if (!expected.SetEquals(PlaceholderIndexes(text, language.Code, key)))
                    throw new InvalidDataException($"{language.Code}: placeholders for '{key}' must match en.json.");
            }
        }

        return languages.OrderBy(language => language.Code != DefaultCode)
            .ThenBy(language => language.Code, StringComparer.Ordinal).ToArray();
    }

    private static string ReadText(JsonElement value, string code, string key) =>
        value.ValueKind == JsonValueKind.String && value.GetString() is { } text && !string.IsNullOrWhiteSpace(text)
            ? text
            : throw new InvalidDataException($"{code}: '{key}' must be a non-empty string.");

    private static HashSet<int> PlaceholderIndexes(string text, string code, string key)
    {
        var indexes = new HashSet<int>();
        foreach (Match token in FormatTokens.Matches(text))
        {
            if (token.Length == 1)
                throw new InvalidDataException($"{code}: invalid format braces in '{key}'.");
            if (token.Groups[1].Success)
            {
                if (!int.TryParse(token.Groups[1].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index > 999_999)
                    throw new InvalidDataException($"{code}: invalid placeholder index in '{key}'.");
                indexes.Add(index);
            }
        }
        return indexes;
    }
}
