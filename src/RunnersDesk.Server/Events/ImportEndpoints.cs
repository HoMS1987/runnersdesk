using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.SignIn;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace RunnersDesk.Server.Events;

/// <summary>The race somebody has chosen for what the file calls it.</summary>
/// <param name="Text">What the file calls it; empty for rows without a race.</param>
/// <param name="RaceId">The race.</param>
public sealed record RaceChoice(string? Text, Guid RaceId)
{
    /// <summary>Only the type: with the wrong column the text is a name.</summary>
    public override string ToString() => nameof(RaceChoice);
}

/// <summary>What somebody has chosen for a file; sent with it each time, because the server keeps nothing of the file.</summary>
/// <param name="Letters">Letters of a text file that does not say so itself.</param>
/// <param name="Sheet">Index of the sheet.</param>
/// <param name="FirstRow">Index of the first row with data. Only counts together with <paramref name="Columns"/>.</param>
/// <param name="Columns">The meaning of each column from left to right, null for none; null altogether to get a suggestion.</param>
/// <param name="Races">Races for names the event does not know.</param>
public sealed record ImportChoices(
    LegacyLetters Letters = LegacyLetters.Western, int Sheet = 0, int FirstRow = 0, IReadOnlyList<ImportField?>? Columns = null, IReadOnlyList<RaceChoice>? Races = null);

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
    IReadOnlyList<string> Sheets, int Sheet, LegacyLetters? Letters, int Rows, int FirstRow, bool HeadingsKnown, IReadOnlyList<ColumnView> Columns, IReadOnlyList<NameView> Names);

/// <summary>A row somebody should look at.</summary>
/// <param name="Line">Line in the file.</param>
/// <param name="FirstName">First name; null if there is none.</param>
/// <param name="LastName">Last name; null if there is none.</param>
/// <param name="Outcome">What the row leads to.</param>
/// <param name="Problems">What there is to look at.</param>
public sealed record CheckedRow(int Line, string? FirstName, string? LastName, ImportOutcome Outcome, IReadOnlyList<RowProblem> Problems)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(CheckedRow);
}

/// <summary>What taking over a file would do, or has done.</summary>
/// <param name="Added">New registrations.</param>
/// <param name="Numbers">Registrations that were there and get their start number.</param>
/// <param name="Present">Registrations that were there and stay as they are.</param>
/// <param name="Skipped">Rows that are not taken over.</param>
/// <param name="Notable">Rows that are taken over and have something to look at.</param>
/// <param name="Rows">The rows to look at, those that are not taken over first; at most <see cref="ImportEndpoints.MostRows"/>.</param>
/// <param name="UnknownRaces">Races of the file the event does not know; the most frequent first.</param>
/// <param name="ImportId">What to undo it by; null if nothing was stored.</param>
public sealed record CheckView(
    int Added, int Numbers, int Present, int Skipped, int Notable, IReadOnlyList<CheckedRow> Rows, IReadOnlyList<UnknownRace> UnknownRaces, Guid? ImportId);

/// <summary>
/// Files with registrations for the page "Meldungen einlesen" (A-30). The browser sends the file with every step and the server keeps nothing of it,
/// so there is nothing to clean up and no list of names lies around.
/// </summary>
internal static class ImportEndpoints
{
    /// <summary>Largest request: the file and a little for what comes with it.</summary>
    public const int MaxUploadBytes = TableFile.MaxBytes + 1_000_000;

    /// <summary>Most rows to look at that are sent. So many mean that something is wrong with the whole file.</summary>
    public const int MostRows = 1_000;

    private const string Prefix = "/api/events/{id:guid}/imports";

    /// <summary>Longest text of a file that is sent back. More would only fill the page.</summary>
    private const int LongestSample = 80;

    /// <summary>How many values of a column are shown.</summary>
    private const int Samples = 3;

    /// <summary>What came with a request.</summary>
    private sealed record Upload(TableFile File, TableSheet Sheet, string Name, ImportChoices Choices);

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapImports(this WebApplication app)
    {
        app.MapPost(Prefix + "/columns", async (HttpRequest request, IOptions<JsonOptions> json, TimeProvider time, CancellationToken ct) =>
        {
            (Upload? upload, IResult? refusal) = await ReadAsync(request, json.Value.SerializerOptions, ct).ConfigureAwait(false);
            if (upload is null) return refusal!;
            return Map(upload) is { } mapping ? Results.Ok(Describe(upload, mapping, Today(time))) : Results.BadRequest();
        }).WithMetadata(new RequestSizeLimitAttribute(MaxUploadBytes)).AllowSignedIn(Right.ManageRegistrations);

        app.MapPost(Prefix + "/check", (Guid id, HttpRequest request, IOptions<JsonOptions> json, EntryImport import, TimeProvider time, CancellationToken ct) =>
            RunAsync(request, json.Value.SerializerOptions, time, (rows, races, _) => import.CheckAsync(id, rows, races, ct), ct))
            .WithMetadata(new RequestSizeLimitAttribute(MaxUploadBytes)).AllowSignedIn(Right.ManageRegistrations);

        app.MapPost(Prefix, (Guid id, HttpRequest request, IOptions<JsonOptions> json, EntryImport import, TimeProvider time, CancellationToken ct) =>
            RunAsync(request, json.Value.SerializerOptions, time, (rows, races, name) =>
                import.ImportFileAsync(id, rows, races, new ImportedFile(name, time.GetUtcNow().ToUnixTimeMilliseconds()), ct), ct))
            .WithMetadata(new RequestSizeLimitAttribute(MaxUploadBytes)).AllowSignedIn(Right.ManageRegistrations);

        app.MapGet(Prefix + "/last", async (Guid id, RegistrationImports imports, CancellationToken ct) =>
            await imports.LastAsync(id, ct).ConfigureAwait(false) is { } last ? Results.Ok(last) : Results.NoContent()).AllowSignedIn(Right.ManageRegistrations);

        app.MapDelete(Prefix + "/{importId:guid}", async (Guid id, Guid importId, RegistrationImports imports, CancellationToken ct) =>
            RegistrationEndpoints.Answer(await imports.UndoAsync(id, importId, ct).ConfigureAwait(false))).AllowSignedIn(Right.ManageRegistrations);
    }

    /// <summary>Reads the file and hands its rows to the check or to the import.</summary>
    private static async Task<IResult> RunAsync(
        HttpRequest request, JsonSerializerOptions json, TimeProvider time,
        Func<IReadOnlyList<ImportedRunner>, IReadOnlyDictionary<string, Guid>, string, Task<ImportResult>> run, CancellationToken cancellationToken)
    {
        (Upload? upload, IResult? refusal) = await ReadAsync(request, json, cancellationToken).ConfigureAwait(false);
        if (upload is null) return refusal!;
        if (Map(upload) is not { } mapping || !HasName(mapping)) return Results.BadRequest();
        IReadOnlyList<ImportedRunner> rows = ImportedRunner.Read(upload.Sheet, mapping, Today(time));
        Dictionary<string, Guid> races = new(StringComparer.OrdinalIgnoreCase);
        foreach (RaceChoice choice in upload.Choices.Races ?? []) races[choice.Text?.Trim() ?? ""] = choice.RaceId;
        try
        {
            return Results.Ok(Summarise(rows, await run(rows, races, upload.Name).ConfigureAwait(false)));
        }
        catch (ArgumentException)
        {
            return RegistrationEndpoints.Answer(RegistrationProblem.Unknown);
        }
        catch (InvalidOperationException)
        {
            return RegistrationEndpoints.Answer(RegistrationProblem.Closed);
        }
        catch (DbUpdateException)
        {
            // Somebody changed or deleted a person a moment ago. Nothing was stored, and the next try works.
            return RegistrationEndpoints.Answer(RegistrationProblem.ChangedMeanwhile);
        }
    }

    /// <summary>Takes the request apart.</summary>
    /// <returns>Either the file or the answer that says why it cannot be used.</returns>
    private static async Task<(Upload? Upload, IResult? Refusal)> ReadAsync(HttpRequest request, JsonSerializerOptions json, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType) return (null, Results.BadRequest());
        try
        {
            // The body is in memory already (DatabaseGate), and the form only points into it. So the file never gets into a temporary folder.
            IFormCollection form = await request.ReadFormAsync(cancellationToken).ConfigureAwait(false);
            if (form.Files.Count != 1) return (null, Results.BadRequest());
            ImportChoices choices = form.TryGetValue("choices", out StringValues text)
                ? JsonSerializer.Deserialize<ImportChoices>(text.ToString(), json) ?? new ImportChoices() : new ImportChoices();
            byte[] content = new byte[form.Files[0].Length];
            Stream stream = form.Files[0].OpenReadStream();
            await using (stream.ConfigureAwait(false)) await stream.ReadExactlyAsync(content, cancellationToken).ConfigureAwait(false);

            TableFile file = TableFile.Read(content, choices.Letters);
            return choices.Sheet >= 0 && choices.Sheet < file.Sheets.Count
                ? (new Upload(file, file.Sheets[choices.Sheet], Path.GetFileName(form.Files[0].FileName), choices), null) : (null, Results.BadRequest());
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
    private static ColumnMapping? Map(Upload upload)
    {
        if (upload.Choices.Columns is not { } chosen)
        {
            ColumnMapping suggested = ColumnMapping.Suggest(upload.Sheet);
            if (suggested.Columns.Count > 0) return suggested;
            // Unknown headings or none. A row with a digit is hardly a heading; people can say it if that is wrong.
            bool startsWithData = upload.Sheet.Rows[0].Cells.Any(cell => cell.Any(char.IsAsciiDigit));
            return suggested with { FirstRow = startsWithData ? 0 : 1 };
        }

        Dictionary<ImportField, int> columns = [];
        for (int i = 0; i < chosen.Count; i++)
        {
            if (chosen[i] is { } field && (!Enum.IsDefined(field) || !columns.TryAdd(field, i))) return null;
        }

        return upload.Choices.FirstRow >= 0 && upload.Choices.FirstRow <= upload.Sheet.Rows.Count ? new ColumnMapping(upload.Choices.FirstRow, columns) : null;
    }

    private static bool HasName(ColumnMapping mapping) =>
        mapping[ImportField.FullName] is not null || mapping[ImportField.FullNameLastFirst] is not null
        || (mapping[ImportField.FirstName] is not null && mapping[ImportField.LastName] is not null);

    private static FileView Describe(Upload upload, ColumnMapping mapping, DateOnly today)
    {
        List<TableRow> rows = [.. mapping.DataRows(upload.Sheet).Select(r => r.Row)];
        TableRow? headings = mapping.FirstRow > 0 ? upload.Sheet.Rows[mapping.FirstRow - 1] : null;
        // Times come from another file. A column for them has no meaning here.
        Dictionary<int, ImportField> fields = mapping.Columns.Where(c => c.Key != ImportField.Time).ToDictionary(c => c.Value, c => c.Key);
        int width = Math.Max(headings?.Cells.Count ?? 0, rows.Count == 0 ? 0 : rows.Max(r => r.Cells.Count));
        List<ColumnView> columns = [];
        for (int i = 0; i < width; i++)
        {
            string? heading = headings?.Text(i);
            string[] samples = [.. rows.Select(r => r.Text(i)).OfType<string>().Distinct().Take(Samples).Select(Shorten)];
            if (heading is not null || samples.Length > 0) columns.Add(new ColumnView(i, heading is null ? null : Shorten(heading), fields.TryGetValue(i, out ImportField field) ? field : null, samples));
        }

        bool shared = mapping[ImportField.FullName] is not null || mapping[ImportField.FullNameLastFirst] is not null;
        NameView[] names = shared && HasName(mapping)
            ? [.. ImportedRunner.Read(upload.Sheet, mapping, today).Where(r => r.IsUsable).Take(Samples).Select(r => new NameView(Shorten(r.FirstName!), Shorten(r.LastName!)))] : [];
        return new FileView(
            [.. upload.File.Sheets.Select(s => s.Name)], upload.Choices.Sheet, upload.File.Letters, rows.Count, mapping.FirstRow, ColumnMapping.Suggest(upload.Sheet).Columns.Count > 0, columns, names);
    }

    private static CheckView Summarise(IReadOnlyList<ImportedRunner> read, ImportResult result)
    {
        List<CheckedRow> rows = [.. read.Zip(result.Rows, (row, done) => new CheckedRow(
            row.Line, row.FirstName, row.LastName, done.Outcome, [.. Problems(row, done).Select(p => p.Text is null ? p : p with { Text = Shorten(p.Text) })]))];
        int Count(ImportOutcome outcome) => rows.Count(r => r.Outcome == outcome);
        List<CheckedRow> look = [.. rows.Where(r => r.Problems.Count > 0).OrderBy(r => r.Outcome != ImportOutcome.Skipped)];
        return new CheckView(
            Count(ImportOutcome.Added), Count(ImportOutcome.NumberAdded), Count(ImportOutcome.Present), Count(ImportOutcome.Skipped), look.Count(r => r.Outcome != ImportOutcome.Skipped),
            [.. look.Take(MostRows)], result.UnknownRaces, result.ImportId);
    }

    /// <summary>What there is to look at in a row.</summary>
    private static IEnumerable<RowProblem> Problems(ImportedRunner row, ImportedEntry done)
    {
        // Reading the file finds duplicates without knowing the event: somebody in two races is none. The import knows better.
        IEnumerable<RowProblem> all = row.Problems.Where(p => p.Kind != RowProblemKind.Duplicate).Concat(done.Problems);
        // Whoever is there already stays as they are, so only the start number can still be of interest.
        return done.Outcome is ImportOutcome.Present or ImportOutcome.NumberAdded ? all.Where(p => p.Field == ImportField.Number) : all;
    }

    private static string Shorten(string text) => text.Length <= LongestSample ? text : text[..LongestSample] + "…";

    private static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetLocalNow().DateTime);
}
