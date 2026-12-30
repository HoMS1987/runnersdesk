using System.Globalization;
using System.Text.RegularExpressions;

namespace RunnersDesk.Server.Import;

/// <summary>Understands a year or a date of birth.</summary>
internal static partial class BirthText
{
    /// <summary>Nobody at the start is older.</summary>
    private const int EarliestYear = 1900;

    /// <summary>Reads "1961", "61", "03.10.1961", "1961-10-03" and similar.</summary>
    /// <param name="text">The text.</param>
    /// <param name="today">Today.</param>
    /// <returns>The year and, if the text has it, the date; null if the text is neither or lies in the future.</returns>
    internal static (int Year, DateOnly? Date)? Read(string text, DateOnly today)
    {
        // Only a year: "1961" or "61".
        if (YearOnly().Match(text) is { Success: true } only)
        {
            int alone = FullYear(only.Value, today);
            return alone >= EarliestYear && alone <= today.Year ? (alone, null) : null;
        }

        int year, month, day;
        if (YearFirst().Match(text) is { Success: true } iso)
        {
            // "1961-10-03"; that is also how dates arrive from Excel and LibreOffice.
            (year, month, day) = (Number(iso, 1), Number(iso, 2), Number(iso, 3));
        }
        else if (DayFirst().Match(text) is { Success: true } usual)
        {
            // "03.10.1961" or "3/10/61". Group 1 is the day, 2 the separator, 3 the month, 4 the year.
            (day, month, year) = (Number(usual, 1), Number(usual, 3), FullYear(usual.Groups[4].Value, today));
            // American dates begin with the month. That can only be seen if the day is above 12; the year is right in any case.
            if (usual.Groups[2].Value == "/" && month > 12) (day, month) = (month, day);
        }
        else
        {
            return null;
        }

        // 31 April and the like. The year has to be checked first, because DaysInMonth accepts no year 0.
        if (year < EarliestYear || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return null;
        DateOnly date = new(year, month, day);
        return date <= today ? (year, date) : null;
    }

    /// <summary>The digits of a group as a number.</summary>
    private static int Number(Match match, int group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    /// <summary>Two digits mean the latest year that is not in the future: 61 is 1961, and 15 is a child and not somebody of 111 years.</summary>
    private static int FullYear(string digits, DateOnly today)
    {
        int year = int.Parse(digits, CultureInfo.InvariantCulture);
        if (digits.Length == 4) return year;
        // 2026 becomes 2000. "15" is 2015, but "61" would be 2061 and therefore belongs to the century before.
        int century = today.Year / 100 * 100;
        return century + year <= today.Year ? century + year : century - 100 + year;
    }

    /// <summary>Four or two digits and nothing else.</summary>
    [GeneratedRegex(@"^([0-9]{4}|[0-9]{2})$")]
    private static partial Regex YearOnly();

    /// <summary>Year, month, day. A time of day may follow: Excel adds it to dates from other programs.</summary>
    [GeneratedRegex(@"^([0-9]{4})[-/.]([0-9]{1,2})[-/.]([0-9]{1,2})(?:[ T].*)?$")]
    private static partial Regex YearFirst();

    /// <summary>Day, month, year with two or four digits. "\2" asks for the same separator in both places, so "3.10/61" is no date.</summary>
    [GeneratedRegex(@"^([0-9]{1,2})([-/.]) ?([0-9]{1,2})\2 ?([0-9]{4}|[0-9]{2})(?: .*)?$")]
    private static partial Regex DayFirst();
}
