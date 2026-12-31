using RunnersDesk.Server.Import;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Events;

/// <summary>What the club says about a runner.</summary>
/// <param name="Status">Did not start, gave up, disqualified, or nothing special.</param>
/// <param name="Reason">Why, in the words of the club; may be missing.</param>
public sealed record StatusRequest(RunnerStatus Status, string? Reason)
{
    /// <summary>Only the type: a reason can contain a name.</summary>
    public override string ToString() => nameof(StatusRequest);
}

/// <summary>A running time as somebody types it.</summary>
/// <param name="Time">For example "48:42" or "1:02:04,3"; empty to take away the typed one.</param>
/// <param name="KnownMs">The typed time that is put right, in milliseconds; null if there was none.</param>
public sealed record TimeRequest(string? Time, long? KnownMs);

/// <summary>The order of runners with the same time.</summary>
/// <param name="Positions">All of them.</param>
public sealed record SameTimeRequest(IReadOnlyList<SameTimePosition>? Positions);

/// <summary>What only the club can decide after a race, for the page "Offene Fälle".</summary>
internal static class OpenCaseEndpoints
{
    private const string Prefix = "/api/events/{id:guid}/cases";

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapOpenCases(this WebApplication app)
    {
        app.MapGet(Prefix, async (Guid id, OpenCases cases, CancellationToken ct) =>
        {
            CasesView? found = await cases.ListAsync(id, ct).ConfigureAwait(false);
            return found is null ? Results.NotFound() : Results.Ok(found);
        }).AllowSignedIn(Right.ManageTimes);

        app.MapPut(Prefix + "/{entryId:guid}/status", async (Guid id, Guid entryId, StatusRequest request, OpenCases cases, CancellationToken ct) =>
        {
            if (!Enum.IsDefined(request.Status) || request.Reason?.Trim().Length > RaceEntry.ReasonMaxLength) return Results.BadRequest();
            return RegistrationEndpoints.Answer(await cases.SetStatusAsync(id, entryId, request.Status, request.Reason, ct).ConfigureAwait(false));
        }).AllowSignedIn(Right.ManageTimes);

        app.MapPut(Prefix + "/{entryId:guid}/time", async (Guid id, Guid entryId, TimeRequest request, OpenCases cases, CancellationToken ct) =>
        {
            // Read in the same way as in a file. Only the server knows how, so an unreadable one has its own answer.
            string typed = request.Time?.Trim() ?? "";
            long? timeMs = ImportedTime.ReadTime(typed, ImportedTimeKind.RaceTime);
            bool takesAway = typed.Length == 0 && request.KnownMs is not null;
            if (timeMs is null && !takesAway) return Results.UnprocessableEntity(new { Reason = "Time" });
            return RegistrationEndpoints.Answer(await cases.TypeTimeAsync(id, entryId, timeMs, request.KnownMs, ct).ConfigureAwait(false));
        }).AllowSignedIn(Right.ManageTimes);

        app.MapPut(Prefix + "/same-time", async (Guid id, SameTimeRequest request, OpenCases cases, CancellationToken ct) =>
        {
            if (request.Positions is not { Count: > 1 } positions || !MakeSense(positions)) return Results.BadRequest();
            return RegistrationEndpoints.Answer(await cases.SetPositionsAsync(id, positions, ct).ConfigureAwait(false));
        }).AllowSignedIn(Right.ManageTimes);
    }

    /// <summary>Whether everybody is named once and either all have a position or none has.</summary>
    private static bool MakeSense(IReadOnlyList<SameTimePosition> positions)
    {
        bool eachOnce = positions.DistinctBy(p => p.Id).Count() == positions.Count;
        bool allOpen = positions.All(p => p.Position is null);
        bool allPlaced = positions.All(p => p.Position is > 0);
        return eachOnce && (allOpen || allPlaced);
    }
}
