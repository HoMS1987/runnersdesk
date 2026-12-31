using System.Globalization;
using System.Text.RegularExpressions;

namespace RunnersDesk.Server.Import;

/// <summary>What the times of a file mean. The file does not say so, the club has to.</summary>
public enum ImportedTimeKind
{
    /// <summary>Running times from the start on.</summary>
    RaceTime,

    /// <summary>Times of day at the finish.</summary>
    TimeOfDay,
}

/// <summary>A time as a file names it (A-54). The same number may come several times, for example with laps.</summary>
/// <param name="Line">Line in the file.</param>
/// <param name="Number">Start number.</param>
/// <param name="TimeMs">Running time or time since midnight in milliseconds, not rounded.</param>
/// <param name="Problems">What to look at; the value concerned is null.</param>
public sealed partial record ImportedTime(int Line, int? Number, long? TimeMs, IReadOnlyList<RowProblem> Problems)
{
    /// <summary>Whether number and time are there.</summary>
    public bool IsUsable => Number is not null && TimeMs is not null;

    /// <summary>Reads the times of a table.</summary>
    /// <param name="sheet">The table.</param>
    /// <param name="mapping">What its columns mean.</param>
    /// <param name="kind">What the times mean.</param>
    /// <exception cref="ArgumentException">A column for number or time is missing.</exception>
    public static IReadOnlyList<ImportedTime> Read(TableSheet sheet, ColumnMapping mapping, ImportedTimeKind kind)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(mapping);
        if (mapping[ImportField.Number] is null || mapping[ImportField.Time] is null) throw new ArgumentException("A column for number or time is missing.", nameof(mapping));
        // Each row becomes one time, also a bad one: then the value is null, and the problem says why.
        return [.. mapping.DataRows(sheet).Select(entry =>
        {
            (TableRow row, ColumnMapping columns) = entry;
            List<RowProblem> problems = [];
            int? number = Value(ImportField.Number, ImportedRunner.ReadNumber);
            long? time = Value(ImportField.Time, text => ReadTime(text, kind));
            return new ImportedTime(row.Line, number, time, problems);

            // Reads one value of the row and notes a problem if it is missing or cannot be understood.
            T? Value<T>(ImportField field, Func<string, T?> read) where T : struct
            {
                string? text = row.Text(columns[field]);
                T? value = text is null ? null : read(text);
                if (value is null) problems.Add(new RowProblem(field, text is null ? RowProblemKind.Missing : RowProblemKind.Invalid, text));
                return value;
            }
        })];
    }

    /// <summary>
    /// Reads "48:42", "1:02:04" or "48:42,3". Two parts are minutes and seconds. A time of day needs all three parts: without seconds it says
    /// nothing about a finish. A running time of 0 is none.
    /// </summary>
    internal static long? ReadTime(string text, ImportedTimeKind kind)
    {
        bool timeOfDay = kind == ImportedTimeKind.TimeOfDay;
        Match match = Pattern().Match(text);
        // Some programs write the date in front of the time of day.
        if (!match.Success || (match.Groups["date"].Success && !timeOfDay)) return null;
        // Without hours "Part" must not look at that group: it is empty and no number.
        bool hasHours = match.Groups["hours"].Success;
        long hours = hasHours ? Part("hours") : 0, minutes = Part("minutes"), seconds = Part("seconds");
        if (seconds > 59) return null;
        // "75:30" without hours is a usual way to write an hour and a quarter, but "1:75:30" is a mistake.
        if (hasHours && minutes > 59) return null;
        if (timeOfDay && (!hasHours || hours > 23)) return null;
        // What follows the comma, as milliseconds: "3" becomes "300", "35" becomes "350", and more than three digits are cut off.
        string fraction = match.Groups["fraction"].Value.PadRight(3, '0')[..3];
        long wholeSeconds = (((hours * 60) + minutes) * 60) + seconds;
        long time = (wholeSeconds * 1000) + long.Parse(fraction, CultureInfo.InvariantCulture);
        // As a running time, "0:00:00" would be the first place. It stands for somebody without a time.
        return time == 0 && !timeOfDay ? null : time;

        long Part(string name) => long.Parse(match.Groups[name].Value, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// In this order: a date (may be missing), hours with a colon (may be missing), minutes, a colon, two digits for the seconds, and
    /// after a comma or point up to seven more digits (may be missing).
    /// </summary>
    [GeneratedRegex(@"^(?<date>[0-9]{1,4}[-/.][0-9]{1,2}[-/.][0-9]{1,4}[ T])?(?:(?<hours>[0-9]{1,3}):)?(?<minutes>[0-9]{1,3}):(?<seconds>[0-9]{2})(?:[.,](?<fraction>[0-9]{1,7}))?$")]
    private static partial Regex Pattern();
}
