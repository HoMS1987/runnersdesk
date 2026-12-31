using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.SignIn;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace RunnersDesk.Server.Events;

/// <summary>When a race really started.</summary>
/// <param name="RaceId">The race.</param>
/// <param name="Time">Time of day on the clock of the club.</param>
public sealed record RaceStart(Guid RaceId, TimeOnly Time);

/// <summary>The right time for a start number that has several in the file.</summary>
/// <param name="Number">Start number.</param>
/// <param name="Line">Line with the right time.</param>
public sealed record TimePick(int Number, int Line);

/// <summary>What somebody has chosen for a file with times.</summary>
/// <param name="Letters"><inheritdoc cref="TableChoices" path="/param[@name='Letters']"/></param>
/// <param name="Sheet"><inheritdoc cref="TableChoices" path="/param[@name='Sheet']"/></param>
/// <param name="FirstRow"><inheritdoc cref="TableChoices" path="/param[@name='FirstRow']"/></param>
/// <param name="Columns"><inheritdoc cref="TableChoices" path="/param[@name='Columns']"/></param>
/// <param name="Kind">What the times mean; null as long as nobody has said it. The rows are only read once it is known.</param>
/// <param name="Starts">For times of day: the starts that are known.</param>
/// <param name="ClockAheadSeconds">How far the clock of the file was ahead of the one that took the starts; negative if it was behind.</param>
/// <param name="Picks">The right times for start numbers with several.</param>
/// <param name="Replace">Whether the times of the file take the place of stored ones.</param>
public sealed record TimeChoices(
    LegacyLetters Letters = LegacyLetters.Western,
    int Sheet = 0,
    int FirstRow = 0,
    IReadOnlyList<ImportField?>? Columns = null,
    ImportedTimeKind? Kind = null,
    IReadOnlyList<RaceStart>? Starts = null,
    int ClockAheadSeconds = 0,
    IReadOnlyList<TimePick>? Picks = null,
    bool Replace = false)
    : TableChoices(Letters, Sheet, FirstRow, Columns);

/// <summary>A row with a time somebody should look at.</summary>
/// <param name="Line">Line in the file.</param>
/// <param name="Number">Start number; null if it cannot be read.</param>
/// <param name="FirstName">First name of the runner; null if unknown or deleted.</param>
/// <param name="LastName">Last name.</param>
/// <param name="TimeMs">Running time; null if it is not known.</param>
/// <param name="StoredMs">The time that is stored; null if there is none.</param>
/// <param name="Problems">What there is to look at.</param>
public sealed record CheckedTime(
    int Line, int? Number, string? FirstName, string? LastName, long? TimeMs, long? StoredMs, IReadOnlyList<RowProblem> Problems)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(CheckedTime);
}

/// <summary>One of several times for the same start number.</summary>
/// <param name="Line">Line in the file.</param>
/// <param name="TimeMs">Running time.</param>
public sealed record TimeInLine(int Line, long TimeMs);

/// <summary>A start number with different times.</summary>
/// <param name="Number">Start number.</param>
/// <param name="FirstName">First name of the runner; null if deleted.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Picked">Line somebody has picked; null as long as it is open.</param>
/// <param name="StoredMs">The time that is stored and stays if nobody picks one; null if there is none.</param>
/// <param name="Times">The different times.</param>
public sealed record SeveralTimes(
    int Number, string? FirstName, string? LastName, int? Picked, long? StoredMs, IReadOnlyList<TimeInLine> Times)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(SeveralTimes);
}

/// <summary>The time of somebody, to see whether it can be right.</summary>
/// <param name="Number">Start number.</param>
/// <param name="FirstName">First name of the runner; null if deleted.</param>
/// <param name="LastName">Last name.</param>
/// <param name="TimeMs">Running time.</param>
public sealed record TimeOfRunner(int Number, string? FirstName, string? LastName, long TimeMs)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(TimeOfRunner);
}

/// <summary>The times of the file for one race. A wrong kind of time or a wrong start shows in the fastest and the slowest.</summary>
/// <param name="RaceId">The race.</param>
/// <param name="Times">How many runners get or have a time from the file.</param>
/// <param name="Fastest">The fastest.</param>
/// <param name="Slowest">The slowest.</param>
public sealed record TimesOfRace(Guid RaceId, int Times, TimeOfRunner Fastest, TimeOfRunner Slowest);

/// <summary>What taking over a file with times would do, or has done.</summary>
/// <param name="Added">Runners who get their first time.</param>
/// <param name="Replaced">Runners whose stored time is replaced.</param>
/// <param name="Present">Runners who have exactly this time already.</param>
/// <param name="Different">Runners who keep another time that is stored.</param>
/// <param name="Skipped">Rows with a problem that are not taken over.</param>
/// <param name="WithoutTime">Runners in races with scoring who still have neither a time nor a reason for it.</param>
/// <param name="Races">The times by race. Races without any are missing.</param>
/// <param name="Several">Start numbers with different times.</param>
/// <param name="Rows">Rows with another problem; at most <see cref="ImportEndpoints.MostRows"/>.</param>
/// <param name="MoreRows">How many of them are left out for that reason.</param>
/// <param name="FileId">Identifies the file for undoing it; null after a check, and if the file has changed nothing.</param>
public sealed record TimeCheckView(
    int Added,
    int Replaced,
    int Present,
    int Different,
    int Skipped,
    int WithoutTime,
    IReadOnlyList<TimesOfRace> Races,
    IReadOnlyList<SeveralTimes> Several,
    IReadOnlyList<CheckedTime> Rows,
    int MoreRows,
    Guid? FileId);

/// <summary>Files with times for the page "Zeiten einlesen" (A-54). As with registrations, the server keeps nothing of the file.</summary>
internal static class TimeEndpoints
{
    private const string Prefix = "/api/events/{id:guid}/times";

    /// <summary>More than a day between two clocks is a typing mistake.</summary>
    private const int MostSecondsAhead = 86_400;

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapTimes(this WebApplication app)
    {
        RequestSizeLimitAttribute largest = new(UploadedTable.MaxBytes);

        app.MapPost(Prefix + "/columns", async (HttpRequest request, IOptions<JsonOptions> json, CancellationToken ct) =>
        {
            (UploadedTable<TimeChoices>? upload, IResult? refusal) =
                await UploadedTable.ReadAsync<TimeChoices>(request, json.Value.SerializerOptions, ct).ConfigureAwait(false);
            if (upload is null) return refusal!;
            ColumnMapping? mapping = Map(upload);
            if (mapping is null) return Results.BadRequest();
            FileView view = UploadedTable.Describe(
                upload.File, upload.Sheet, upload.Choices, mapping, field => field is ImportField.Number or ImportField.Time, names: []);
            return Results.Ok(view);
        }).WithMetadata(largest).AllowSignedIn(Right.ManageTimes);

        app.MapPost(Prefix + "/check", (
            Guid id, HttpRequest request, IOptions<JsonOptions> json, TimeImport import, RunnerStore runners, CancellationToken ct) =>
            RunAsync(id, request, json.Value.SerializerOptions, runners, (times, rules, _) => import.CheckAsync(id, times, rules, ct), ct))
            .WithMetadata(largest).AllowSignedIn(Right.ManageTimes);

        app.MapPost(Prefix, (
            Guid id, HttpRequest request, IOptions<JsonOptions> json, TimeImport import, RunnerStore runners, TimeProvider time, CancellationToken ct) =>
            RunAsync(id, request, json.Value.SerializerOptions, runners, (times, rules, fileName) =>
            {
                ImportedFile file = new(fileName, time.GetUtcNow().ToUnixTimeMilliseconds());
                return import.AssignAsync(id, times, rules, file, ct);
            }, ct))
            .WithMetadata(largest).AllowSignedIn(Right.ManageTimes);

        // 204 if there is nothing to undo.
        app.MapGet(Prefix + "/last", async (Guid id, TimeFiles files, CancellationToken ct) =>
        {
            TimeFileUndoView? last = await files.LastAsync(id, ct).ConfigureAwait(false);
            return last is null ? Results.NoContent() : Results.Ok(last);
        }).AllowSignedIn(Right.ManageTimes);

        app.MapDelete(Prefix + "/{importId:guid}", async (Guid id, Guid importId, TimeFiles files, CancellationToken ct) =>
            RegistrationEndpoints.Answer(await files.UndoAsync(id, importId, ct).ConfigureAwait(false)))
            .AllowSignedIn(Right.ManageTimes);
    }

    /// <summary>Checks or stores the times of a file.</summary>
    /// <param name="times">The times.</param>
    /// <param name="rules">How to understand them.</param>
    /// <param name="fileName">Name of the file.</param>
    private delegate Task<TimeImportResult> TimesHandler(IReadOnlyList<ImportedTime> times, TimeRules rules, string fileName);

    /// <summary>Reads the file and hands its times to the check or to the import.</summary>
    private static async Task<IResult> RunAsync(
        Guid eventId, HttpRequest request, JsonSerializerOptions json, RunnerStore runners, TimesHandler run, CancellationToken cancellationToken)
    {
        (UploadedTable<TimeChoices>? upload, IResult? refusal) =
            await UploadedTable.ReadAsync<TimeChoices>(request, json, cancellationToken).ConfigureAwait(false);
        if (upload is null) return refusal!;
        ColumnMapping? mapping = Map(upload);
        if (mapping is null || mapping[ImportField.Number] is null || mapping[ImportField.Time] is null) return Results.BadRequest();
        if (upload.Choices.Kind is not { } kind || !Enum.IsDefined(kind)) return Results.BadRequest();
        if (ReadRules(upload.Choices, kind) is not { } rules) return Results.BadRequest();

        IReadOnlyList<ImportedTime> times = ImportedTime.Read(upload.Sheet, mapping, kind);
        try
        {
            TimeImportResult result = await run(times, rules, upload.Name).ConfigureAwait(false);
            IReadOnlyDictionary<Guid, RunnerDetails> people = await runners.OfEventAsync(eventId, cancellationToken).ConfigureAwait(false);
            return Results.Ok(Summarise(result, people));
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
    }

    /// <summary>The columns as chosen or suggested; null if the choice makes no sense.</summary>
    private static ColumnMapping? Map(UploadedTable<TimeChoices> upload)
    {
        ColumnMapping? mapping = UploadedTable.Map(upload.Sheet, upload.Choices);
        if (upload.Choices.Columns is not null || mapping is not { Columns.Count: 0 }) return mapping;

        // No headings that say anything. Start number and time side by side, as TriaZeit writes them, speak for themselves.
        TableRow first = upload.Sheet.Rows[0];
        bool isNumber = first.Text(0) is { } number && ImportedRunner.ReadNumber(number) is not null;
        bool isTime = first.Text(1) is { } time
            && (ImportedTime.ReadTime(time, ImportedTimeKind.RaceTime) ?? ImportedTime.ReadTime(time, ImportedTimeKind.TimeOfDay)) is not null;
        return isNumber && isTime ? ColumnMapping.TriaZeit : mapping;
    }

    /// <summary>What somebody has chosen, in the form the import needs; null if it makes no sense.</summary>
    private static TimeRules? ReadRules(TimeChoices choices, ImportedTimeKind kind)
    {
        if (choices.ClockAheadSeconds is < -MostSecondsAhead or > MostSecondsAhead) return null;

        Dictionary<Guid, TimeSpan>? starts = null;
        if (kind == ImportedTimeKind.TimeOfDay)
        {
            // A clock that is ahead shows more than it should at the finish. Moving the start by the same makes up for it.
            TimeSpan ahead = TimeSpan.FromSeconds(choices.ClockAheadSeconds);
            starts = [];
            foreach (RaceStart start in choices.Starts ?? []) starts[start.RaceId] = start.Time.ToTimeSpan() + ahead;
        }

        Dictionary<int, int> picks = [];
        foreach (TimePick pick in choices.Picks ?? []) picks[pick.Number] = pick.Line;
        return new TimeRules(starts, choices.Replace, picks);
    }

    /// <summary>Counts what the rows lead to and picks what somebody should look at.</summary>
    /// <param name="result">What became of the rows.</param>
    /// <param name="people">The runners of the event.</param>
    private static TimeCheckView Summarise(TimeImportResult result, IReadOnlyDictionary<Guid, RunnerDetails> people)
    {
        IReadOnlyList<AssignedTime> rows = result.Rows;
        List<AssignedTime> taken = [.. rows.Where(r => r.Outcome != TimeOutcome.Skipped)];
        List<TimesOfRace> races = [.. taken
            .GroupBy(r => r.Entry!.RaceId)
            .Select(race => new TimesOfRace(
                race.Key,
                Runners(race),
                Describe(race.MinBy(r => r.TimeMs)!),
                Describe(race.MaxBy(r => r.TimeMs)!)))];

        // Start numbers with different times have a place of their own on the page, whether somebody has picked one or not.
        List<IGrouping<Guid, AssignedTime>> several = [.. rows
            .Where(r => r.Entry is not null && r.TimeMs is not null)
            .GroupBy(r => r.Entry!.Id)
            .Where(g => g.Select(r => r.TimeMs).Distinct().Count() > 1)];
        List<AssignedTime> look = [.. rows.Where(r => r.Problems.Count > 0 && !IsDuplicate(r))];
        return new TimeCheckView(
            Added: Count(TimeOutcome.Added),
            Replaced: Count(TimeOutcome.Replaced),
            Present: Runners(taken) - Count(TimeOutcome.Added) - Count(TimeOutcome.Replaced),
            Different: Runners(look.Where(IsDifferent)),
            Skipped: rows.Count(r => r.Problems.Count > 0),
            result.WithoutTime,
            races,
            [.. several.Select(DescribeSeveral)],
            [.. look.Take(ImportEndpoints.MostRows).Select(Look)],
            MoreRows: Math.Max(0, look.Count - ImportEndpoints.MostRows),
            result.FileId);

        int Count(TimeOutcome outcome) => rows.Count(r => r.Outcome == outcome);

        static int Runners(IEnumerable<AssignedTime> of) => of.Select(r => r.Entry!.Id).Distinct().Count();

        static bool IsDuplicate(AssignedTime row) => row.Problems is [{ Kind: RowProblemKind.Duplicate }];

        static bool IsDifferent(AssignedTime row) => row.Problems is [{ Kind: RowProblemKind.Different }];

        // Null for a deleted person: the entry stays without a name (ADR 0019).
        RunnerDetails? Person(AssignedTime row) => row.Entry?.RunnerId is { } id ? people.GetValueOrDefault(id) : null;

        TimeOfRunner Describe(AssignedTime row)
        {
            RunnerDetails? person = Person(row);
            return new TimeOfRunner(row.Row.Number!.Value, person?.FirstName, person?.LastName, row.TimeMs!.Value);
        }

        SeveralTimes DescribeSeveral(IGrouping<Guid, AssignedTime> group)
        {
            AssignedTime first = group.First();
            RunnerDetails? person = Person(first);
            // As long as nobody has picked one, every row has a problem.
            AssignedTime? picked = group.FirstOrDefault(r => !IsDuplicate(r) && (r.Outcome != TimeOutcome.Skipped || IsDifferent(r)));
            TimeInLine[] times = [.. group.DistinctBy(r => r.TimeMs).Select(r => new TimeInLine(r.Row.Line, r.TimeMs!.Value))];
            return new SeveralTimes(
                first.Row.Number!.Value, person?.FirstName, person?.LastName, picked?.Row.Line, first.StoredMs, times);
        }

        CheckedTime Look(AssignedTime row)
        {
            RunnerDetails? person = Person(row);
            RowProblem[] problems = [.. row.Problems.Select(p => p.Text is null ? p : p with { Text = UploadedTable.Shorten(p.Text) })];
            return new CheckedTime(row.Row.Line, row.Row.Number, person?.FirstName, person?.LastName, row.TimeMs, row.StoredMs, problems);
        }
    }
}
