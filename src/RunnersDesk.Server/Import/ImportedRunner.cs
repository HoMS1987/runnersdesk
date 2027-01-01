using System.Globalization;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Import;

/// <summary>A runner as a file names them. Nothing is stored; that decides whoever uses it.</summary>
/// <param name="Line">Line in the file.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Gender">Gender.</param>
/// <param name="BirthYear">Year of birth.</param>
/// <param name="BirthDate">Date of birth, only if the file has it.</param>
/// <param name="Club">Club or running group.</param>
/// <param name="Race">The race as the file calls it.</param>
/// <param name="Number">Start number.</param>
/// <param name="Problems">What to look at. The value concerned is null, except for duplicates and guessed names.</param>
/// <param name="Town">Town the runner lives in.</param>
/// <param name="AgreedOn">
/// The day on which the club noted that the person agrees to being remembered (A-34), so the day of reading; null if the file says no or nothing.
/// </param>
public sealed record ImportedRunner(
    int Line, string? FirstName, string? LastName, Gender? Gender, int? BirthYear, DateOnly? BirthDate, string? Club, string? Race, int? Number,
    IReadOnlyList<RowProblem> Problems, string? Town = null, DateOnly? AgreedOn = null)
{
    /// <summary>Largest start number that is taken. More is a mistake, for example a phone number.</summary>
    internal const int LargestNumber = 999_999;

    /// <summary>Longest first name, last name and town that is taken, in characters. For a club it is <see cref="Runners.Team.NameMaxLength"/>.</summary>
    internal const int LongestText = 200;

    /// <summary>Words with which a last name begins, for example "von der Heide".</summary>
    private static readonly string[] Particles = ["von", "vom", "van", "zu", "zum", "zur", "de", "del", "della", "der", "den", "di", "da", "dos", "du", "la", "le", "ten", "ter", "af", "av"];

    // The words for a gender in German, English and Polish, as ColumnMapping.Simplify returns them: lower case, without accents.
    private static readonly string[] FemaleWords = ["w", "f", "k", "weiblich", "frau", "damen", "female", "woman", "women", "kobieta"];
    private static readonly string[] MaleWords = ["m", "mannlich", "maennlich", "mann", "herr", "herren", "male", "man", "men", "mezczyzna"];
    private static readonly string[] NonBinaryWords = ["d", "x", "nb", "divers", "nichtbinar", "nichtbinaer", "nonbinary", "diverse"];

    // The words for a consent, in the same form.
    private static readonly string[] YesWords = ["ja", "j", "yes", "y", "tak", "t", "true", "wahr", "x", "1", "zugestimmt", "einverstanden", "agreed"];
    private static readonly string[] NoWords = ["nein", "n", "no", "nie", "false", "falsch", "0", "nichtzugestimmt", "nichteinverstanden", "notagreed"];

    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(ImportedRunner);

    /// <summary>Whether there is enough to recognise a person. Everything else can be added later.</summary>
    public bool IsUsable => FirstName is not null && LastName is not null;

    /// <summary>Reads the runners of a table (A-08, A-30).</summary>
    /// <param name="sheet">The table.</param>
    /// <param name="mapping">What its columns mean.</param>
    /// <param name="today">Today, to understand years with two digits and to notice dates in the future.</param>
    /// <exception cref="ArgumentException">No column has the name.</exception>
    public static IReadOnlyList<ImportedRunner> Read(TableSheet sheet, ColumnMapping mapping, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(mapping);
        // A name is there either in one column or in two. With only one of the two nobody can be recognised.
        bool hasName = mapping[ImportField.FullName] is not null || mapping[ImportField.FullNameLastFirst] is not null
            || (mapping[ImportField.FirstName] is not null && mapping[ImportField.LastName] is not null);
        if (!hasName) throw new ArgumentException("No column has the name.", nameof(mapping));

        // Who and which start numbers came already, each with the line of the first one, so that a duplicate can name it.
        Dictionary<string, int> people = [];
        Dictionary<int, int> numbers = [];
        List<ImportedRunner> runners = [];
        foreach ((TableRow row, ColumnMapping columns) in mapping.DataRows(sheet))
        {
            List<RowProblem> problems = [];
            (string? first, string? last) = Name(row, columns, problems);
            if (first?.Length > LongestText || last?.Length > LongestText)
            {
                // Nobody is called that; the column has something else in it.
                problems.Add(new RowProblem(ImportField.LastName, RowProblemKind.Invalid, $"{first} {last}"));
                (first, last) = (null, null);
            }

            // Each value is read on its own, so that one bad value does not cost the others.
            Gender? gender = Value(ImportField.Gender, ReadGender);
            (int Year, DateOnly? Date)? birth = Value(ImportField.Birth, text => BirthText.Read(text, today));
            // Clubs often give out the start numbers later, so an empty one is no problem.
            int? number = Value(ImportField.Number, ReadNumber, mayBeMissing: true);
            // Whoever did not tick the box often has an empty cell. A word nobody knows is reported and never taken for a yes.
            bool agreed = Value(ImportField.Agreed, ReadConsent, mayBeMissing: true) ?? false;

            if (first is not null && last is not null)
            {
                // Same person: same name and year, whatever the case, accents and hyphens. The year keeps father and son apart.
                string person = $"{ColumnMapping.Simplify(first)}|{ColumnMapping.Simplify(last)}|{birth?.Year}";
                // TryAdd fails if the person is already there; then people[person] is the line of the first one.
                if (!people.TryAdd(person, row.Line))
                {
                    problems.Add(new RowProblem(ImportField.LastName, RowProblemKind.Duplicate, $"{first} {last}", people[person]));
                }
            }
            // The same for the start number.
            if (number is int start && !numbers.TryAdd(start, row.Line))
            {
                problems.Add(new RowProblem(ImportField.Number, RowProblemKind.Duplicate, start.ToString(CultureInfo.InvariantCulture), numbers[start]));
            }
            // Club and race are taken over as they are. EntryImport looks at them, because it knows the clubs and races that are there.
            string? club = row.Text(columns[ImportField.Club]);
            string? race = row.Text(columns[ImportField.Race]);
            string? town = row.Text(columns[ImportField.Town]);
            if (town?.Length > LongestText)
            {
                problems.Add(new RowProblem(ImportField.Town, RowProblemKind.Invalid, town));
                town = null;
            }

            DateOnly? agreedOn = agreed ? today : null;
            runners.Add(new ImportedRunner(
                row.Line, first, last, gender, birth?.Year, birth?.Date, club, race, number, problems, town, agreedOn));

            // Reads one value of the row with the given function and notes a problem if it is missing or cannot be understood.
            T? Value<T>(ImportField field, Func<string, T?> read, bool mayBeMissing = false) where T : struct
            {
                // The table has no such column at all. Reporting that for every single row would help nobody.
                if (columns[field] is not int column) return null;
                if (row.Text(column) is not { } text)
                {
                    if (!mayBeMissing) problems.Add(new RowProblem(field, RowProblemKind.Missing));
                    return null;
                }
                T? value = read(text);
                if (value is null) problems.Add(new RowProblem(field, RowProblemKind.Invalid, text));
                return value;
            }
        }
        return runners;
    }

    /// <summary>Reads a start number; null if the text is none.</summary>
    internal static int? ReadNumber(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number is > 0 and <= LargestNumber ? number : null;

    /// <summary>Reads a gender; null if the word is unknown.</summary>
    private static Gender? ReadGender(string text)
    {
        string word = ColumnMapping.Simplify(text);
        if (FemaleWords.Contains(word)) return Scoring.Gender.Female;
        if (MaleWords.Contains(word)) return Scoring.Gender.Male;
        return NonBinaryWords.Contains(word) ? Scoring.Gender.NonBinary : null;
    }

    /// <summary>Reads whether somebody agreed; null if the word is unknown.</summary>
    private static bool? ReadConsent(string text)
    {
        string word = ColumnMapping.Simplify(text);
        if (YesWords.Contains(word)) return true;
        return NoWords.Contains(word) ? false : null;
    }

    /// <summary>Reads first and last name from two columns or from one. In one column, it is partly a guess where the last name begins.</summary>
    /// <param name="row">The row.</param>
    /// <param name="mapping">What its columns mean.</param>
    /// <param name="problems">Gets what is missing or guessed.</param>
    private static (string? First, string? Last) Name(TableRow row, ColumnMapping mapping, List<RowProblem> problems)
    {
        // The simple case: a column for each.
        string? first = row.Text(mapping[ImportField.FirstName]), last = row.Text(mapping[ImportField.LastName]);
        if (mapping[ImportField.FirstName] is not null && mapping[ImportField.LastName] is not null)
        {
            if (first is null) problems.Add(new RowProblem(ImportField.FirstName, RowProblemKind.Missing));
            if (last is null) problems.Add(new RowProblem(ImportField.LastName, RowProblemKind.Missing));
            return (first, last);
        }

        // One column for both. Its heading says which of the two comes first.
        bool lastFirst = mapping[ImportField.FullNameLastFirst] is not null;
        ImportField field = lastFirst ? ImportField.FullNameLastFirst : ImportField.FullName;
        if (row.Text(mapping[field]) is not { } whole)
        {
            problems.Add(new RowProblem(field, RowProblemKind.Missing));
            return (null, null);
        }

        // "Muster, Anna": with a comma the last name always comes first, whatever the heading says.
        string[] parts = whole.Split(',', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2) return (parts[1], parts[0]);
        // Without a comma only the spaces are left. A single word is no whole name.
        string[] words = whole.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 2)
        {
            problems.Add(new RowProblem(field, RowProblemKind.Invalid, whole));
            return (null, null);
        }

        // "split" is the index of the word with which the second part begins. With two words that is certain, with more it is a guess.
        int split = lastFirst ? EndOfLastName(words) : StartOfLastName(words);
        if (words.Length > 2) problems.Add(new RowProblem(field, RowProblemKind.NameSplitGuessed, whole));
        string before = string.Join(' ', words[..split]);
        string after = string.Join(' ', words[split..]);
        return lastFirst ? (after, before) : (before, after);
    }

    /// <summary>In "Anna Maria von der Heide" the last name begins with the first small word, otherwise it is the last word.</summary>
    private static int StartOfLastName(string[] words)
    {
        // Neither the first nor the last word counts: "Van Muster" is a first name, and a last name needs more than "von".
        int particle = Array.FindIndex(words, 1, words.Length - 2, IsParticle);
        return particle > 0 ? particle : words.Length - 1;
    }

    /// <summary>In "von der Heide Anna Maria" the last name ends after the first word that is not such a small word.</summary>
    private static int EndOfLastName(string[] words)
    {
        int particles = words.TakeWhile(IsParticle).Count();
        // The small words and one more. At least the last word stays for the first name.
        return Math.Min(particles + 1, words.Length - 1);
    }

    /// <summary>Whether the word is a small one that belongs to the last name.</summary>
    private static bool IsParticle(string word) => Particles.Contains(word.ToLowerInvariant());
}
