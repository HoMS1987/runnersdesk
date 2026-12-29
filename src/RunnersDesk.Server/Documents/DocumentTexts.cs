using System.Globalization;
using System.Resources;

namespace RunnersDesk.Server.Documents;

/// <summary>The fixed texts of the PDFs in German and English (A-95). What a club types itself is never in here.</summary>
internal static class DocumentTexts
{
    /// <summary>The translations; English is also used for every language without its own file.</summary>
    private static readonly ResourceManager Texts = new("RunnersDesk.Server.Documents.Texts.DocumentTexts", typeof(DocumentTexts).Assembly);

    /// <summary>A text in the language of the document.</summary>
    /// <param name="key">Its key in <c>DocumentTexts.resx</c>.</param>
    /// <param name="culture">The language of the document. Not that of the thread: the server creates PDFs for clubs of any language.</param>
    /// <param name="values">What replaces <c>{0}</c>, <c>{1}</c> and so on.</param>
    internal static string Get(string key, CultureInfo culture, params object[] values)
    {
        string text = Texts.GetString(key, culture) ?? throw new InvalidOperationException($"There is no text '{key}'.");
        return values.Length == 0 ? text : string.Format(culture, text, values);
    }

    /// <summary>A day as people write it, for example 03.10.2026.</summary>
    internal static string Day(DateOnly day, CultureInfo culture) => day.ToString(Get("DayFormat", culture), culture);

    /// <summary>A place as people write it: "3." in German, "3" in English.</summary>
    internal static string Place(int place, CultureInfo culture) => Get("PlaceFormat", culture, place);

    /// <summary>A running time, for example 48:42, 1:02:04 or 9:58,3.</summary>
    /// <param name="timeMs">The time, already rounded by <see cref="Scoring.RoundingRule"/>. Anything finer than a tenth is not shown.</param>
    /// <param name="tenths">Whether the race is measured in tenths of a second.</param>
    /// <param name="culture">Decides between comma and point.</param>
    internal static string Time(long timeMs, bool tenths, CultureInfo culture)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(timeMs);
        long hours = timeMs / 3_600_000, minutes = timeMs / 60_000 % 60, seconds = timeMs / 1000 % 60;
        string text = hours > 0 ? $"{hours}:{minutes:00}:{seconds:00}" : $"{minutes}:{seconds:00}";
        return tenths ? $"{text}{culture.NumberFormat.NumberDecimalSeparator}{timeMs / 100 % 10}" : text;
    }
}
