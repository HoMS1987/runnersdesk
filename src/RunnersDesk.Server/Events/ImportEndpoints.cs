using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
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

/// <summary>What somebody has chosen for a file with registrations.</summary>
/// <param name="Letters"><inheritdoc cref="TableChoices" path="/param[@name='Letters']"/></param>
/// <param name="Sheet"><inheritdoc cref="TableChoices" path="/param[@name='Sheet']"/></param>
/// <param name="FirstRow"><inheritdoc cref="TableChoices" path="/param[@name='FirstRow']"/></param>
/// <param name="Columns"><inheritdoc cref="TableChoices" path="/param[@name='Columns']"/></param>
/// <param name="Races">Races for names the event does not know.</param>
public sealed record ImportChoices(
    LegacyLetters Letters = LegacyLetters.Western,
    int Sheet = 0,
    int FirstRow = 0,
    IReadOnlyList<ImportField?>? Columns = null,
    IReadOnlyList<RaceChoice>? Races = null)
    : TableChoices(Letters, Sheet, FirstRow, Columns);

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
    int Added,
    int Numbers,
    int Present,
    int Skipped,
    int Notable,
    IReadOnlyList<CheckedRow> Rows,
    IReadOnlyList<UnknownRace> UnknownRaces,
    Guid? ImportId);

/// <summary>
/// Files with registrations for the page "Meldungen einlesen" (A-30). The browser sends the file with every step and the server keeps nothing of it,
/// so there is nothing to clean up and no list of names lies around.
/// </summary>
internal static class ImportEndpoints
{
    /// <summary>Most rows to look at that are sent. So many mean that something is wrong with the whole file.</summary>
    public const int MostRows = 1_000;

    private const string Prefix = "/api/events/{id:guid}/imports";

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapImports(this WebApplication app)
    {
        RequestSizeLimitAttribute largest = new(UploadedTable.MaxBytes);

        app.MapPost(Prefix + "/columns", async (HttpRequest request, IOptions<JsonOptions> json, TimeProvider time, CancellationToken ct) =>
        {
            (UploadedTable<ImportChoices>? upload, IResult? refusal) = await UploadedTable.ReadAsync<ImportChoices>(request, json.Value.SerializerOptions, ct).ConfigureAwait(false);
            if (upload is null) return refusal!;
            ColumnMapping? mapping = UploadedTable.Map(upload.Sheet, upload.Choices);
            return mapping is null ? Results.BadRequest() : Results.Ok(Describe(upload, mapping, Today(time)));
        }).WithMetadata(largest).AllowSignedIn(Right.ManageRegistrations);

        app.MapPost(Prefix + "/check", (
            Guid id, HttpRequest request, IOptions<JsonOptions> json, EntryImport import, TimeProvider time, CancellationToken ct) =>
            RunAsync(request, json.Value.SerializerOptions, time, (rows, races, _) => import.CheckAsync(id, rows, races, ct), ct))
            .WithMetadata(largest).AllowSignedIn(Right.ManageRegistrations);

        app.MapPost(Prefix, (
            Guid id, HttpRequest request, IOptions<JsonOptions> json, EntryImport import, TimeProvider time, CancellationToken ct) =>
            RunAsync(request, json.Value.SerializerOptions, time, (rows, races, fileName) =>
            {
                ImportedFile file = new(fileName, time.GetUtcNow().ToUnixTimeMilliseconds());
                return import.ImportFileAsync(id, rows, races, file, ct);
            }, ct))
            .WithMetadata(largest).AllowSignedIn(Right.ManageRegistrations);

        // 204 if there is nothing to undo.
        app.MapGet(Prefix + "/last", async (Guid id, RegistrationImports imports, CancellationToken ct) =>
        {
            RegistrationImportView? last = await imports.LastAsync(id, ct).ConfigureAwait(false);
            return last is null ? Results.NoContent() : Results.Ok(last);
        }).AllowSignedIn(Right.ManageRegistrations);

        app.MapDelete(Prefix + "/{importId:guid}", async (Guid id, Guid importId, RegistrationImports imports, CancellationToken ct) =>
            RegistrationEndpoints.Answer(await imports.UndoAsync(id, importId, ct).ConfigureAwait(false)))
            .AllowSignedIn(Right.ManageRegistrations);
    }

    /// <summary>Checks or stores the rows of a file.</summary>
    /// <param name="rows">The rows.</param>
    /// <param name="races">Races somebody has chosen for names the event does not know.</param>
    /// <param name="fileName">Name of the file.</param>
    private delegate Task<ImportResult> RowsHandler(
        IReadOnlyList<ImportedRunner> rows, IReadOnlyDictionary<string, Guid> races, string fileName);

    /// <summary>Reads the file and hands its rows to the check or to the import.</summary>
    private static async Task<IResult> RunAsync(
        HttpRequest request, JsonSerializerOptions json, TimeProvider time, RowsHandler run, CancellationToken cancellationToken)
    {
        (UploadedTable<ImportChoices>? upload, IResult? refusal) = await UploadedTable.ReadAsync<ImportChoices>(request, json, cancellationToken).ConfigureAwait(false);
        if (upload is null) return refusal!;
        ColumnMapping? mapping = UploadedTable.Map(upload.Sheet, upload.Choices);
        if (mapping is null || !HasName(mapping)) return Results.BadRequest();

        IReadOnlyList<ImportedRunner> rows = ImportedRunner.Read(upload.Sheet, mapping, Today(time));
        Dictionary<string, Guid> races = new(StringComparer.OrdinalIgnoreCase);
        foreach (RaceChoice choice in upload.Choices.Races ?? []) races[choice.Text?.Trim() ?? ""] = choice.RaceId;
        try
        {
            ImportResult result = await run(rows, races, upload.Name).ConfigureAwait(false);
            return Results.Ok(Summarise(rows, result));
        }
        catch (ArgumentException)
        {
            return RegistrationEndpoints.Answer(RegistrationProblem.Unknown);
        }
        catch (ObjectDisposedException)
        {
            // Somebody has locked the computer in another tab, which wipes the key of the session. Nothing was stored.
            return Results.Unauthorized();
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

    /// <summary>Whether first and last name share a column.</summary>
    private static bool HasSharedName(ColumnMapping mapping) =>
        mapping[ImportField.FullName] is not null || mapping[ImportField.FullNameLastFirst] is not null;

    /// <summary>Whether the columns have a first and a last name. Without them nobody can be taken over.</summary>
    private static bool HasName(ColumnMapping mapping) =>
        HasSharedName(mapping) || (mapping[ImportField.FirstName] is not null && mapping[ImportField.LastName] is not null);

    /// <summary>What the page shows about the file, so that somebody can see whether its columns were understood.</summary>
    private static FileView Describe(UploadedTable<ImportChoices> upload, ColumnMapping mapping, DateOnly today)
    {
        IReadOnlyList<NameView> names = [];
        if (HasSharedName(mapping))
        {
            names = [.. ImportedRunner.Read(upload.Sheet, mapping, today)
                .Where(r => r.IsUsable)
                .Take(UploadedTable.Samples)
                .Select(r => new NameView(UploadedTable.Shorten(r.FirstName!), UploadedTable.Shorten(r.LastName!)))];
        }

        // Times come from another file. A column for them has no meaning here.
        return UploadedTable.Describe(upload.File, upload.Sheet, upload.Choices, mapping, field => field != ImportField.Time, names);
    }

    /// <summary>Counts what the rows lead to and picks those somebody should look at.</summary>
    /// <param name="read">The rows as they were read from the file.</param>
    /// <param name="result">What became of them, in the same order.</param>
    private static CheckView Summarise(IReadOnlyList<ImportedRunner> read, ImportResult result)
    {
        List<CheckedRow> rows = [];
        foreach ((ImportedRunner row, ImportedEntry done) in read.Zip(result.Rows))
        {
            RowProblem[] problems = [.. Problems(row, done).Select(p => p.Text is null ? p : p with { Text = UploadedTable.Shorten(p.Text) })];
            rows.Add(new CheckedRow(row.Line, row.FirstName, row.LastName, done.Outcome, problems));
        }

        int Count(ImportOutcome outcome) => rows.Count(r => r.Outcome == outcome);
        // false comes before true, so the skipped ones are first. Apart from that the order of the file stays.
        List<CheckedRow> look = [.. rows.Where(r => r.Problems.Count > 0).OrderBy(r => r.Outcome != ImportOutcome.Skipped)];
        return new CheckView(
            Added: Count(ImportOutcome.Added),
            Numbers: Count(ImportOutcome.NumberAdded),
            Present: Count(ImportOutcome.Present),
            Skipped: Count(ImportOutcome.Skipped),
            Notable: look.Count(r => r.Outcome != ImportOutcome.Skipped),
            Rows: [.. look.Take(MostRows)],
            result.UnknownRaces,
            result.ImportId);
    }

    /// <summary>What there is to look at in a row.</summary>
    private static IEnumerable<RowProblem> Problems(ImportedRunner row, ImportedEntry done)
    {
        // Reading the file finds duplicates without knowing the event: somebody in two races is none. The import knows better.
        IEnumerable<RowProblem> all = row.Problems.Where(p => p.Kind != RowProblemKind.Duplicate).Concat(done.Problems);
        // Whoever is there already stays as they are, so only the start number can still be of interest.
        bool wasThere = done.Outcome is ImportOutcome.Present or ImportOutcome.NumberAdded;
        return wasThere ? all.Where(p => p.Field == ImportField.Number) : all;
    }

    private static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetLocalNow().DateTime);
}
