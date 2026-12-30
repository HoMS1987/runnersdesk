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
public sealed record ImportedRunner(
    int Line, string? FirstName, string? LastName, Gender? Gender, int? BirthYear, DateOnly? BirthDate, string? Club, string? Race, int? Number,
    IReadOnlyList<RowProblem> Problems)
{
    /// <summary>Words with which a last name begins, for example "von der Heide".</summary>
    private static readonly string[] Particles = ["von", "vom", "van", "zu", "zum", "zur", "de", "del", "della", "der", "den", "di", "da", "dos", "du", "la", "le", "ten", "ter", "af", "av"];

    private static readonly string[] FemaleWords = ["w", "f", "k", "weiblich", "frau", "damen", "female", "woman", "women", "kobieta"];
    private static readonly string[] MaleWords = ["m", "mannlich", "maennlich", "mann", "herr", "herren", "male", "man", "men", "mezczyzna"];
    private static readonly string[] NonBinaryWords = ["d", "x", "nb", "divers", "nichtbinar", "nichtbinaer", "nonbinary", "diverse"];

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
        bool hasName = mapping[ImportField.FullName] is not null || mapping[ImportField.FullNameLastFirst] is not null
            || (mapping[ImportField.FirstName] is not null && mapping[ImportField.LastName] is not null);
        if (!hasName) throw new ArgumentException("No column has the name.", nameof(mapping));

        Dictionary<string, int> people = [];
        Dictionary<int, int> numbers = [];
        List<ImportedRunner> runners = [];
        foreach ((TableRow row, ColumnMapping columns) in mapping.DataRows(sheet))
        {
            List<RowProblem> problems = [];
            (string? first, string? last) = Name(row, columns, problems);
            Gender? gender = Value(ImportField.Gender, ReadGender);
            (int Year, DateOnly? Date)? birth = Value(ImportField.Birth, text => BirthText.Read(text, today));
            int? number = Value(ImportField.Number, ReadNumber, mayBeMissing: true);

            if (first is not null && last is not null)
            {
                string person = $"{ColumnMapping.Simplify(first)}|{ColumnMapping.Simplify(last)}|{birth?.Year}";
                if (!people.TryAdd(person, row.Line)) problems.Add(new RowProblem(ImportField.LastName, RowProblemKind.Duplicate, $"{first} {last}", people[person]));
            }
            if (number is int start && !numbers.TryAdd(start, row.Line))
            {
                problems.Add(new RowProblem(ImportField.Number, RowProblemKind.Duplicate, start.ToString(CultureInfo.InvariantCulture), numbers[start]));
            }
            runners.Add(new ImportedRunner(
                row.Line, first, last, gender, birth?.Year, birth?.Date, row.Text(columns[ImportField.Club]), row.Text(columns[ImportField.Race]), number, problems));

            T? Value<T>(ImportField field, Func<string, T?> read, bool mayBeMissing = false) where T : struct
            {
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
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number > 0 ? number : null;

    private static Gender? ReadGender(string text)
    {
        string word = ColumnMapping.Simplify(text);
        if (FemaleWords.Contains(word)) return Scoring.Gender.Female;
        if (MaleWords.Contains(word)) return Scoring.Gender.Male;
        return NonBinaryWords.Contains(word) ? Scoring.Gender.NonBinary : null;
    }

    private static (string? First, string? Last) Name(TableRow row, ColumnMapping mapping, List<RowProblem> problems)
    {
        string? first = row.Text(mapping[ImportField.FirstName]), last = row.Text(mapping[ImportField.LastName]);
        if (mapping[ImportField.FirstName] is not null && mapping[ImportField.LastName] is not null)
        {
            if (first is null) problems.Add(new RowProblem(ImportField.FirstName, RowProblemKind.Missing));
            if (last is null) problems.Add(new RowProblem(ImportField.LastName, RowProblemKind.Missing));
            return (first, last);
        }

        bool lastFirst = mapping[ImportField.FullNameLastFirst] is not null;
        ImportField field = lastFirst ? ImportField.FullNameLastFirst : ImportField.FullName;
        if (row.Text(mapping[field]) is not { } whole)
        {
            problems.Add(new RowProblem(field, RowProblemKind.Missing));
            return (null, null);
        }

        string[] parts = whole.Split(',', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2) return (parts[1], parts[0]);
        string[] words = whole.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 2)
        {
            problems.Add(new RowProblem(field, RowProblemKind.Invalid, whole));
            return (null, null);
        }

        int split = lastFirst ? EndOfLastName(words) : StartOfLastName(words);
        if (words.Length > 2) problems.Add(new RowProblem(field, RowProblemKind.NameSplitGuessed, whole));
        string before = string.Join(' ', words[..split]), after = string.Join(' ', words[split..]);
        return lastFirst ? (after, before) : (before, after);
    }

    /// <summary>In "Anna Maria von der Heide" the last name begins with the first small word, otherwise it is the last word.</summary>
    private static int StartOfLastName(string[] words)
    {
        int particle = Array.FindIndex(words, 1, words.Length - 2, IsParticle);
        return particle > 0 ? particle : words.Length - 1;
    }

    /// <summary>In "von der Heide Anna Maria" the last name ends after the first word that is not such a small word.</summary>
    private static int EndOfLastName(string[] words) => Math.Min(words.TakeWhile(IsParticle).Count() + 1, words.Length - 1);

    private static bool IsParticle(string word) => Particles.Contains(word.ToLowerInvariant());
}
