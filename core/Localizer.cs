using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Nightwatch.Core;

/// <summary>Holds the text of every language and returns it for the current one.</summary>
public sealed class Localizer
{
    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _tables = new();

    public IReadOnlyList<string> Languages => _tables.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();

    public string Language { get; private set; } = "en";

    public void Add(string language, string json)
    {
        _tables[language] = JsonSerializer.Deserialize<Dictionary<string, string>>(json)
            ?? throw new JsonException($"Language file '{language}' is empty.");
    }

    public void Use(string language) => Language = _tables.ContainsKey(language) ? language : "en";

    public void Next()
    {
        var all = Languages.ToList();
        Language = all[(all.IndexOf(Language) + 1) % all.Count];
    }

    public IEnumerable<string> Keys(string language) => _tables[language].Keys;

    /// <summary>Returns the key itself when a text is missing, so gaps are visible.</summary>
    public string Text(string key, params object[] args)
    {
        if (!_tables.TryGetValue(Language, out var table) || !table.TryGetValue(key, out var value))
            return key;
        return args.Length == 0 ? value : string.Format(CultureInfo.InvariantCulture, value, args);
    }
}
