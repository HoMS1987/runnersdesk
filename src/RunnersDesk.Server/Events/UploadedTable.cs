using System.Text.Json;
using Microsoft.Extensions.Primitives;
using RunnersDesk.Server.Import;

namespace RunnersDesk.Server.Events;

/// <summary>What somebody has chosen for a file; sent with it each time, because the server keeps nothing of the file.</summary>
/// <param name="Letters">Letters of a text file that does not say so itself.</param>
/// <param name="Sheet">Index of the sheet.</param>
/// <param name="FirstRow">Index of the first row with data. Only counts together with <paramref name="Columns"/>.</param>
/// <param name="Columns">The meaning of each column from left to right, null for none; null altogether to get a suggestion.</param>
public abstract record TableChoices(
    LegacyLetters Letters = LegacyLetters.Western,
    int Sheet = 0,
    int FirstRow = 0,
    IReadOnlyList<ImportField?>? Columns = null);

/// <summary>A column of the file.</summary>
/// <param name="Index">Its index in the table.</param>
/// <param name="Heading">Its heading; null without one.</param>
/// <param name="Field">What it means; null if nothing.</param>
/// <param name="Samples">The first different values.</param>
public sealed record ColumnView(int Index, string? Heading, ImportField? Field, IReadOnlyList<string> Samples)
{
    /// <summary>Only the type, because the values are personal data.</summary>
    public override string ToString() => nameof(ColumnView);
}

/// <summary>A name as the file is read.</summary>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
public sealed record NameView(string FirstName, string LastName)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(NameView);
}

/// <summary>What is in a file, for the question whether its columns were understood.</summary>
/// <param name="Sheets">Names of the sheets; an empty one for a text file.</param>
/// <param name="Sheet">Index of the sheet shown here.</param>
/// <param name="Letters">Which letters were assumed; null if the file says so itself.</param>
/// <param name="Rows">How many rows have data.</param>
/// <param name="FirstRow">Index of the first of them.</param>
/// <param name="HeadingsKnown">Whether the headings were recognised, so that nobody has to say where the data begin.</param>
/// <param name="Columns">The columns that have something in them.</param>
/// <param name="Names">If first and last name share a column: the first names as they are taken apart.</param>
public sealed record FileView(
    IReadOnlyList<string> Sheets,
    int Sheet,
    LegacyLetters? Letters,
    int Rows,
    int FirstRow,
    bool HeadingsKnown,
    IReadOnlyList<ColumnView> Columns,
    IReadOnlyList<NameView> Names);

/// <summary>A file somebody has sent, with what is chosen for it.</summary>
/// <typeparam name="T">What can be chosen for this kind of file.</typeparam>
/// <param name="File">The file.</param>
/// <param name="Sheet">The chosen sheet.</param>
/// <param name="Name">Name of the file without a path.</param>
/// <param name="Choices">What is chosen.</param>
internal sealed record UploadedTable<T>(TableFile File, TableSheet Sheet, string Name, T Choices)
    where T : TableChoices;

/// <summary>What the pages for registrations and for times have in common: reading the file of a request and saying what its columns mean.</summary>
internal static class UploadedTable
{
    /// <summary>Largest request: the file and a little for what comes with it.</summary>
    public const int MaxBytes = TableFile.MaxBytes + 1_000_000;

    /// <summary>How many values of a column, and how many names, are shown as examples.</summary>
    public const int Samples = 3;

    /// <summary>Longest text of a file that is sent back. More would only fill the page.</summary>
    private const int LongestSample = 80;

    /// <summary>Takes the request apart.</summary>
    /// <typeparam name="T">What can be chosen for this kind of file.</typeparam>
    /// <param name="request">The request.</param>
    /// <param name="json">How the choices are read.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Either the file or the answer that says why it cannot be used.</returns>
    public static async Task<(UploadedTable<T>? Upload, IResult? Refusal)> ReadAsync<T>(
        HttpRequest request, JsonSerializerOptions json, CancellationToken cancellationToken) where T : TableChoices
    {
        if (!request.HasFormContentType) return (null, Results.BadRequest());
        try
        {
            // The body is in memory already (DatabaseGate), and the form only points into it. So the file never gets into a temporary folder.
            IFormCollection form = await request.ReadFormAsync(cancellationToken).ConfigureAwait(false);
            if (form.Files.Count != 1) return (null, Results.BadRequest());
            IFormFile sent = form.Files[0];
            string chosen = form.TryGetValue("choices", out StringValues text) ? text.ToString() : "{}";
            T? choices = JsonSerializer.Deserialize<T>(chosen, json);
            if (choices is null) return (null, Results.BadRequest());

            byte[] content = new byte[sent.Length];
            Stream stream = sent.OpenReadStream();
            await using (stream.ConfigureAwait(false)) await stream.ReadExactlyAsync(content, cancellationToken).ConfigureAwait(false);
            TableFile file = TableFile.Read(content, choices.Letters);
            if (choices.Sheet < 0 || choices.Sheet >= file.Sheets.Count) return (null, Results.BadRequest());

            // The name alone, should a path come with it. Not Path.GetFileName: on Linux it does not know the "\" of a computer with Windows.
            string name = sent.FileName[(sent.FileName.LastIndexOfAny(['/', '\\']) + 1)..];
            return (new UploadedTable<T>(file, file.Sheets[choices.Sheet], name, choices), null);
        }
        catch (UnusableTableException e)
        {
            return (null, Results.UnprocessableEntity(new { Reason = e.Problem }));
        }
        catch (Exception e) when (e is JsonException or InvalidDataException)
        {
            return (null, Results.BadRequest());
        }
    }

    /// <summary>The columns as somebody has chosen them, or a suggestion; null if the choice makes no sense.</summary>
    /// <param name="sheet">The sheet.</param>
    /// <param name="choices">What is chosen.</param>
    public static ColumnMapping? Map(TableSheet sheet, TableChoices choices)
    {
        if (choices.Columns is not { } chosen)
        {
            ColumnMapping suggested = ColumnMapping.Suggest(sheet);
            if (suggested.Columns.Count > 0) return suggested;
            // Unknown headings or none. A row with a digit is hardly a heading; people can say it if that is wrong.
            bool startsWithData = sheet.Rows[0].Cells.Any(cell => cell.Any(char.IsAsciiDigit));
            return suggested with { FirstRow = startsWithData ? 0 : 1 };
        }

        Dictionary<ImportField, int> columns = [];
        for (int i = 0; i < chosen.Count; i++)
        {
            if (chosen[i] is not { } field) continue;
            // Each meaning belongs to one column only.
            if (!Enum.IsDefined(field) || !columns.TryAdd(field, i)) return null;
        }

        int firstRow = choices.FirstRow;
        return firstRow >= 0 && firstRow <= sheet.Rows.Count ? new ColumnMapping(firstRow, columns) : null;
    }

    /// <summary>What a page shows about the file, so that somebody can see whether its columns were understood.</summary>
    /// <param name="file">The file.</param>
    /// <param name="sheet">The chosen sheet.</param>
    /// <param name="choices">What is chosen.</param>
    /// <param name="mapping">What the columns mean.</param>
    /// <param name="isOffered">Whether the page offers a meaning.</param>
    /// <param name="names">First names as they are taken apart.</param>
    public static FileView Describe(
        TableFile file, TableSheet sheet, TableChoices choices, ColumnMapping mapping, Func<ImportField, bool> isOffered, IReadOnlyList<NameView> names)
    {
        List<TableRow> rows = [.. mapping.DataRows(sheet).Select(r => r.Row)];
        return new FileView(
            [.. file.Sheets.Select(s => s.Name)],
            choices.Sheet,
            file.Letters,
            rows.Count,
            mapping.FirstRow,
            HeadingsKnown: ColumnMapping.Suggest(sheet).Columns.Count > 0,
            DescribeColumns(sheet, rows, mapping, isOffered),
            names);
    }

    /// <summary>The columns that have a heading or a value.</summary>
    /// <param name="sheet">The sheet.</param>
    /// <param name="rows">Its rows with data.</param>
    /// <param name="mapping">What the columns mean.</param>
    /// <param name="isOffered">Whether the page offers a meaning. A column with another one has none for it.</param>
    private static List<ColumnView> DescribeColumns(
        TableSheet sheet, List<TableRow> rows, ColumnMapping mapping, Func<ImportField, bool> isOffered)
    {
        // The row above the data has the headings, if there is one.
        TableRow? headings = mapping.FirstRow > 0 ? sheet.Rows[mapping.FirstRow - 1] : null;
        Dictionary<int, ImportField> fields = mapping.Columns
            .Where(c => isOffered(c.Key))
            .ToDictionary(c => c.Value, c => c.Key);
        // Rows can have different lengths, because empty cells at the end are missing.
        int width = rows.Select(r => r.Cells.Count).Append(headings?.Cells.Count ?? 0).Max();

        List<ColumnView> columns = [];
        for (int i = 0; i < width; i++)
        {
            string? heading = headings?.Text(i);
            string[] samples = [.. rows.Select(r => r.Text(i)).OfType<string>().Distinct().Take(Samples).Select(Shorten)];
            if (heading is null && samples.Length == 0) continue;
            ImportField? field = fields.TryGetValue(i, out ImportField known) ? known : null;
            columns.Add(new ColumnView(i, heading is null ? null : Shorten(heading), field, samples));
        }

        return columns;
    }

    /// <summary>Cuts a text off after <see cref="LongestSample"/> characters.</summary>
    /// <param name="text">The text.</param>
    public static string Shorten(string text) => text.Length <= LongestSample ? text : text[..LongestSample] + "…";
}
