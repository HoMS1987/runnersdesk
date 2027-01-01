using System.Globalization;
using System.Text.RegularExpressions;

namespace RunnersDesk.Server.Documents;

/// <summary>The placeholders in the texts of a certificate, for example <c>{name}</c>. The same in every language, so a template works in all of them.</summary>
public static partial class CertificatePlaceholders
{
    /// <summary>All placeholders without their braces, and how each gets its value.</summary>
    private static readonly Dictionary<string, Func<CertificateValues, CultureInfo, string?>> Known = new(StringComparer.Ordinal)
    {
        ["event"] = (values, _) => values.Event,
        ["race"] = (values, _) => values.Race,
        ["date"] = (values, culture) => values.Day is DateOnly day ? DocumentTexts.Day(day, culture) : null,
        ["name"] = (values, _) => values.Name,
        ["number"] = (values, _) => values.Number?.ToString(CultureInfo.InvariantCulture),
        ["club"] = (values, _) => values.Club,
        ["place"] = (values, culture) => values.Place is int place ? DocumentTexts.Place(place, culture) : null,
        ["ageClass"] = (values, _) => values.AgeClass,
        ["gender"] = (values, culture) => values.Gender is { } gender ? DocumentTexts.Get($"Gender{gender}", culture) : null,
        ["ranking"] = (values, culture) => RankingOf(values, culture),
        ["time"] = (values, culture) => values.TimeMs is long time ? DocumentTexts.Time(time, values.Tenths, culture) : null,
    };

    /// <summary>The names of all placeholders, for a page to choose from.</summary>
    public static IReadOnlyCollection<string> Names => Known.Keys;

    /// <summary>The placeholders in a text that do not exist, for example after a typing mistake.</summary>
    public static IReadOnlyList<string> Unknown(string text) =>
        [.. Pattern().Matches(text).Select(match => match.Groups[1].Value).Where(name => !Known.ContainsKey(name))];

    /// <summary>Every placeholder with its value, for a page that shows a certificate while it is designed.</summary>
    /// <param name="values">The values.</param>
    /// <param name="culture">The language of the certificate.</param>
    internal static Dictionary<string, string?> ValuesOf(CertificateValues values, CultureInfo culture) =>
        Known.ToDictionary(one => one.Key, one => one.Value(values, culture));

    /// <summary>What the place is among. Without it, the winner of an age class could be taken for the winner of the race.</summary>
    private static string? RankingOf(CertificateValues values, CultureInfo culture) => values.PlaceAmong switch
    {
        CertificatePlace.Overall => DocumentTexts.Get("ListOverall", culture),
        CertificatePlace.Gender when values.Gender is { } gender => DocumentTexts.Get($"Gender{gender}", culture),
        CertificatePlace.AgeClass when values.AgeClass is { } ageClass => DocumentTexts.Get("CertificateAgeClass", culture, ageClass),
        _ => null,
    };

    /// <summary>Fills in the values.</summary>
    /// <param name="text">The text of a field.</param>
    /// <param name="values">The values.</param>
    /// <param name="culture">The language of the certificate.</param>
    /// <returns>The text, or null if a value is missing: "Place" without a number is worse than no line at all (A-124).</returns>
    internal static string? Fill(string text, CertificateValues values, CultureInfo culture)
    {
        bool complete = true;
        string filled = Pattern().Replace(text, match =>
        {
            string? value = Known[match.Groups[1].Value](values, culture);
            complete &= !string.IsNullOrWhiteSpace(value);
            return value?.Trim() ?? "";
        });
        return complete ? filled : null;
    }

    [GeneratedRegex(@"\{([^{}]*)\}")]
    private static partial Regex Pattern();
}
