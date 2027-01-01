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

    /// <summary>Town the runner lives in.</summary>
    Town,

    /// <summary>The race within the event, for example 10 km.</summary>
    Race,

    /// <summary>Start number.</summary>
    Number,

    /// <summary>A running time or a time of day.</summary>
    Time,

    /// <summary>Whether the person agreed to being remembered for later races (A-34).</summary>
    Agreed,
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
        (ImportField.Town, ["wohnort", "ort", "stadt", "town", "city", "miejscowosc", "miasto"]),
        (ImportField.Race, ["wettbewerb", "wettkampf", "bewerb", "strecke", "distanz", "disziplin", "lauf", "race", "distance", "dystans", "bieg"]),
        (ImportField.Number, ["startnummer", "startnr", "stnr", "snr", "bib", "bibnumber", "bibno", "startnumber", "numerstartowy", "nrstartowy", "nr", "nummer", "number", "no"]),
        (ImportField.Time, ["zeit", "laufzeit", "endzeit", "zielzeit", "bruttozeit", "uhrzeit", "nettozeit", "time", "finishtime", "racetime", "guntime", "chiptime", "czas"]),
        // Only words that say what the consent is about. Portals also ask for other ones, for example to their terms, and under "Zustimmung" nobody can
        // tell which one it is. Whoever knows it can still choose the column.
        (ImportField.Agreed, ["datenmerken", "datenfurkunftigelaufemerken", "rememberdata", "rememberdataforfutureraces"]),
    ];

    /// <summary>For files of TriaZeit (<c>.trz</c>): start number, tab, time of day, without headings (ADR 0020).</summary>
    public static ColumnMapping TriaZeit { get; } = new(0, new Dictionary<ImportField, int> { [ImportField.Number] = 0, [ImportField.Time] = 1 });

    /// <summary>Suggests a mapping from the headings of a table. The club can change it.</summary>
    /// <returns>The suggestion; without any column if the table has no known headings.</returns>
    public static ColumnMapping Suggest(TableSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        // Look at each of the first rows as if it were the headings, and take the one with the most known words.
        (int Index, Dictionary<ImportField, int> Columns)[] rows = [.. sheet.Rows.Take(HeadingRows).Select((row, index) => (index, Recognise(row)))];
        (int index, Dictionary<ImportField, int> columns) = rows.MaxBy(row => row.Columns.Count);
        // One known word alone may be part of a title, for example "Lauf".
        return columns is { Count: > 1 }
            ? new ColumnMapping(index + 1, columns)
            : new ColumnMapping(0, new Dictionary<ImportField, int>());
    }

    /// <summary>The column with a meaning, or null.</summary>
    internal int? this[ImportField field] => Columns.TryGetValue(field, out int column) ? column : null;

    /// <summary>
    /// The rows with data, each with the mapping that holds for it. Some programs, such as Tria, write several lists into one file, each with titles and
    /// headings. Those are left out, and headings with other columns bring their own mapping, in which what somebody has chosen still holds.
    /// </summary>
    internal IReadOnlyList<(TableRow Row, ColumnMapping Mapping)> DataRows(TableSheet sheet)
    {
        // The row directly above the data has the headings. Without headings, as with TriaZeit, every row is data.
        TableRow? headings = FirstRow > 0 && FirstRow <= sheet.Rows.Count ? sheet.Rows[FirstRow - 1] : null;
        ColumnMapping current = this;
        List<(TableRow Row, ColumnMapping Mapping)> rows = [];
        foreach (TableRow row in sheet.Rows.Skip(FirstRow))
        {
            // Is this row data, the same headings once more, or headings with other columns? Two known words are enough for headings.
            bool same = headings is not null && row.Cells.SequenceEqual(headings.Cells);
            Dictionary<ImportField, int> columns = same || headings is null ? [] : Recognise(row);
            if (!same && columns.Count < 2)
            {
                rows.Add((row, current));
                continue;
            }

            // The titles directly above the headings are only known now.
            while (rows.Count > 0 && rows[^1].Row.Cells.Count == 1) rows.RemoveAt(rows.Count - 1);
            // From here on the columns of this list hold. The headings themselves are not added.
            current = same ? this : new ColumnMapping(0, KeepChoice(headings!, row, columns));
        }
        return rows;
    }

    /// <summary>
    /// What somebody has chosen for the first list holds for the other lists of the file as well. If "Nettozeit" counts there, it must not silently
    /// become "Zeit" further down.
    /// </summary>
    /// <param name="headings">The headings of the first list, to which this mapping belongs.</param>
    /// <param name="others">The headings of another list.</param>
    /// <param name="recognised">What was recognised in them.</param>
    /// <returns>The columns of the other list. A chosen one it does not have is missing, so that its values are reported and not guessed.</returns>
    private Dictionary<ImportField, int> KeepChoice(TableRow headings, TableRow others, Dictionary<ImportField, int> recognised)
    {
        Dictionary<ImportField, int> suggested = Recognise(headings);
        List<string> texts = [.. others.Cells.Select(Simplify)];
        Dictionary<ImportField, int> columns = new(recognised);
        foreach (ImportField field in Enum.GetValues<ImportField>())
        {
            int? chosen = this[field];
            int? before = suggested.TryGetValue(field, out int column) ? column : null;
            // Nobody has changed anything here, so what was recognised is as good as in the first list.
            if (chosen == before) continue;

            columns.Remove(field);
            // Somebody does not want this field at all.
            if (chosen is not { } index || index >= headings.Cells.Count) continue;
            string text = Simplify(headings.Cells[index]);
            int found = text.Length > 0 ? texts.IndexOf(text) : -1;
            if (found < 0) continue;

            // A column has only one meaning, and the chosen one wins over the recognised one.
            foreach (ImportField other in columns.Where(c => c.Value == found).Select(c => c.Key).ToList()) columns.Remove(other);
            columns[field] = found;
        }

        return columns;
    }

    /// <summary>Which meanings the texts of a row have if it is taken for headings. For a row with data that is hardly ever any.</summary>
    /// <returns>For each recognised meaning the index of its column.</returns>
    private static Dictionary<ImportField, int> Recognise(TableRow row)
    {
        string[] headings = [.. row.Cells.Select(Simplify)];
        Dictionary<ImportField, int> columns = [];
        foreach ((ImportField field, string[] words) in Known)
        {
            // The words are sorted, the best first. So "Startnummer" wins over "Nr.", even if "Nr." stands further left.
            // The result is the column of the first word that occurs, or -1.
            int best = words.Select(word => Array.IndexOf(headings, word)).FirstOrDefault(index => index >= 0, -1);
            if (best >= 0) columns[field] = best;
        }

        // "Name" is the last name if there is a column for the first name, otherwise the whole name.
        int name = Array.FindIndex(headings, heading => heading == "name");
        if (name >= 0)
        {
            ImportField meaning = columns.ContainsKey(ImportField.FirstName) ? ImportField.LastName : ImportField.FullName;
            // TryAdd leaves a column alone that was recognised more precisely, for example "Nachname".
            columns.TryAdd(meaning, name);
        }
        return columns;
    }

    /// <summary>Only the letters and digits of a text, in lower case and without accents, so that "Geb.-Datum" and "GEBDATUM" are the same.</summary>
    internal static string Simplify(string text)
    {
        StringBuilder simple = new();
        // FormD splits "ü" into "u" and its two dots, so that the dots can be left out as a character of their own.
        foreach (char c in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            // These letters have no such parts and need a replacement.
            if (c == 'ß') simple.Append("ss");
            else if (c == 'ł') simple.Append('l');
            else if (c == 'ø') simple.Append('o');
            // Everything else, such as points, spaces and the split-off accents, is left out.
            else if (char.IsLetterOrDigit(c)) simple.Append(c);
        }
        return simple.ToString();
    }
}
