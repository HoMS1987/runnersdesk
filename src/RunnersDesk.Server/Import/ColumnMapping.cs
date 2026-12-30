using System.Globalization;
using System.Text;

namespace RunnersDesk.Server.Import;

/// <summary>What a column of a file can mean.</summary>
public enum ImportField
{
    /// <summary>First name.</summary>
    FirstName,

    /// <summary>Last name.</summary>
    LastName,

    /// <summary>First and last name in one column, as "Anna Muster" or "Muster, Anna".</summary>
    FullName,

    /// <summary>Last and first name in one column, as "Muster Anna" or "Muster, Anna".</summary>
    FullNameLastFirst,

    /// <summary>Gender.</summary>
    Gender,

    /// <summary>Year or date of birth.</summary>
    Birth,

    /// <summary>Club or running group.</summary>
    Club,

    /// <summary>The race within the event, for example 10 km.</summary>
    Race,

    /// <summary>Start number.</summary>
    Number,

    /// <summary>A running time or a time of day.</summary>
    Time,
}

/// <summary>Which column of a table means what (A-30, A-54). Plain data, so that it can be remembered later.</summary>
/// <param name="FirstRow">Index of the first row with data; the rows before are headings.</param>
/// <param name="Columns">Index of the column for each meaning. What is not in the table is missing here.</param>
public sealed record ColumnMapping(int FirstRow, IReadOnlyDictionary<ImportField, int> Columns)
{
    /// <summary>In how many rows to look for the headings. Above them there is often the name of the event.</summary>
    private const int HeadingRows = 20;

    /// <summary>
    /// The words for each meaning in German, English and Polish, as <see cref="Simplify"/> returns them, the best first. They are only for
    /// recognising columns and never shown.
    /// </summary>
    private static readonly (ImportField Field, string[] Words)[] Known =
    [
        (ImportField.FirstName, ["vorname", "firstname", "givenname", "forename", "imie"]),
        (ImportField.LastName, ["nachname", "familienname", "zuname", "lastname", "surname", "familyname", "nazwisko"]),
        (ImportField.FullNameLastFirst, ["namevorname", "nachnamevorname", "lastnamefirstname", "nazwiskoimie", "nazwiskoiimie"]),
        (ImportField.FullName, ["vornamename", "vornamenachname", "fullname", "firstnamelastname", "imienazwisko", "imieinazwisko", "teilnehmer", "laufer", "runner", "participant", "zawodnik"]),
        (ImportField.Gender, ["geschlecht", "geschl", "sex", "gender", "mw", "wm", "mwd", "plec"]),
        (ImportField.Birth, ["geburtsdatum", "gebdatum", "geburtstag", "dateofbirth", "birthdate", "birthday", "dob", "dataurodzenia", "jahrgang", "jahrg", "jg", "geburtsjahr", "gebjahr", "geboren", "yearofbirth", "birthyear", "yob", "born", "rokurodzenia", "rocznik"]),
        (ImportField.Club, ["verein", "vereinsname", "vereinort", "vereinlaufgruppe", "laufgruppe", "team", "teamname", "mannschaft", "club", "klub", "druzyna"]),
        (ImportField.Race, ["wettbewerb", "wettkampf", "bewerb", "strecke", "distanz", "disziplin", "lauf", "race", "distance", "dystans", "bieg"]),
        (ImportField.Number, ["startnummer", "startnr", "stnr", "snr", "bib", "bibnumber", "bibno", "startnumber", "numerstartowy", "nrstartowy", "nr", "nummer", "number", "no"]),
        (ImportField.Time, ["zeit", "laufzeit", "endzeit", "zielzeit", "bruttozeit", "uhrzeit", "nettozeit", "time", "finishtime", "racetime", "guntime", "chiptime", "czas"]),
    ];

    /// <summary>For files of TriaZeit (<c>.trz</c>): start number, tab, time of day, without headings (ADR 0020).</summary>
    public static ColumnMapping TriaZeit { get; } = new(0, new Dictionary<ImportField, int> { [ImportField.Number] = 0, [ImportField.Time] = 1 });

    /// <summary>Suggests a mapping from the headings of a table. The club can change it.</summary>
    /// <returns>The suggestion; without any column if the table has no known headings.</returns>
    public static ColumnMapping Suggest(TableSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        (int Index, Dictionary<ImportField, int> Columns)[] rows = [.. sheet.Rows.Take(HeadingRows).Select((row, index) => (index, Recognise(row)))];
        (int index, Dictionary<ImportField, int> columns) = rows.MaxBy(row => row.Columns.Count);
        // One known word alone may be part of a title, for example "Lauf".
        return columns is { Count: > 1 } ? new ColumnMapping(index + 1, columns) : new ColumnMapping(0, new Dictionary<ImportField, int>());
    }

    /// <summary>The column with a meaning, or null.</summary>
    internal int? this[ImportField field] => Columns.TryGetValue(field, out int column) ? column : null;

    /// <summary>
    /// The rows with data, each with the mapping that holds for it. Some programs, such as Tria, write several lists into one file, each with titles and
    /// headings. Those are left out, and headings with other columns bring their own mapping.
    /// </summary>
    internal IReadOnlyList<(TableRow Row, ColumnMapping Mapping)> DataRows(TableSheet sheet)
    {
        TableRow? headings = FirstRow > 0 && FirstRow <= sheet.Rows.Count ? sheet.Rows[FirstRow - 1] : null;
        ColumnMapping current = this;
        List<(TableRow Row, ColumnMapping Mapping)> rows = [];
        foreach (TableRow row in sheet.Rows.Skip(FirstRow))
        {
            bool same = headings is not null && row.Cells.SequenceEqual(headings.Cells);
            Dictionary<ImportField, int> columns = same || headings is null ? [] : Recognise(row);
            if (!same && columns.Count < 2)
            {
                rows.Add((row, current));
                continue;
            }

            // The titles directly above the headings are only known now.
            while (rows.Count > 0 && rows[^1].Row.Cells.Count == 1) rows.RemoveAt(rows.Count - 1);
            current = same ? this : new ColumnMapping(0, columns);
        }
        return rows;
    }

    private static Dictionary<ImportField, int> Recognise(TableRow row)
    {
        string[] headings = [.. row.Cells.Select(Simplify)];
        Dictionary<ImportField, int> columns = [];
        foreach ((ImportField field, string[] words) in Known)
        {
            int best = words.Select(word => Array.IndexOf(headings, word)).FirstOrDefault(index => index >= 0, -1);
            if (best >= 0) columns[field] = best;
        }

        // "Name" is the last name if there is a column for the first name, otherwise the whole name.
        int name = Array.FindIndex(headings, heading => heading == "name");
        if (name >= 0) columns.TryAdd(columns.ContainsKey(ImportField.FirstName) ? ImportField.LastName : ImportField.FullName, name);
        return columns;
    }

    /// <summary>Only the letters and digits of a text, in lower case and without accents, so that "Geb.-Datum" and "GEBDATUM" are the same.</summary>
    internal static string Simplify(string text)
    {
        StringBuilder simple = new();
        foreach (char c in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (c == 'ß') simple.Append("ss");
            else if (c == 'ł') simple.Append('l');
            else if (c == 'ø') simple.Append('o');
            else if (char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) simple.Append(c);
        }
        return simple.ToString();
    }
}
