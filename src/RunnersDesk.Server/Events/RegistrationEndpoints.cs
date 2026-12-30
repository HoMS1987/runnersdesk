using Microsoft.AspNetCore.Mvc;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Events;

/// <summary>Body for adding and changing a registration. Only race and name are needed.</summary>
/// <param name="RaceId">The race.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Birth">Year or date of birth as typed; may be left out.</param>
/// <param name="Gender">Gender; may be left out.</param>
/// <param name="Club">Club or running group; may be left out.</param>
/// <param name="Town">Town; may be left out.</param>
/// <param name="Number">Start number; may be left out.</param>
/// <param name="Version">For a change: <see cref="RegistrationView.Version"/> as it was when somebody began to change it.</param>
public sealed record RegistrationRequest(
    Guid RaceId, string? FirstName, string? LastName, string? Birth, Gender? Gender, string? Club, string? Town, int? Number, int Version)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RegistrationRequest);
}

/// <summary>A start number for a registration without one.</summary>
/// <param name="EntryId">The registration.</param>
/// <param name="Number">The number.</param>
public sealed record StartNumber(Guid EntryId, int Number);

/// <summary>Registrations for the pages "Meldeliste", "Meldung eintippen" and "Startnummern vergeben".</summary>
internal static class RegistrationEndpoints
{
    private const string Prefix = "/api/events/{id:guid}/registrations";

    /// <summary>Largest request with start numbers: enough for more than twenty thousand registrations.</summary>
    private const int MaxNumbersBytes = 2_000_000;

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapRegistrations(this WebApplication app)
    {
        app.MapGet(Prefix, async (Guid id, Registrations registrations, CancellationToken ct) =>
            await registrations.ListAsync(id, ct).ConfigureAwait(false) is { } found ? Results.Ok(found) : Results.NotFound()).AllowSignedIn(Right.SeeRegistrations);

        app.MapPost(Prefix, async (Guid id, RegistrationRequest request, Registrations registrations, TimeProvider time, CancellationToken ct) =>
            Read(request, time) is { } typed ? Answer(await registrations.AddAsync(id, request.RaceId, typed, ct).ConfigureAwait(false)) : Refuse(request, time))
            .AllowSignedIn(Right.ManageRegistrations);

        app.MapPut(Prefix + "/{entryId:guid}", async (Guid id, Guid entryId, RegistrationRequest request, Registrations registrations, TimeProvider time, CancellationToken ct) =>
            Read(request, time) is { } typed
                ? Answer(await registrations.ChangeAsync(id, entryId, request.Version, request.RaceId, typed, ct).ConfigureAwait(false))
                : Refuse(request, time)).AllowSignedIn(Right.ManageRegistrations);

        app.MapPost("/api/events/{id:guid}/start-numbers", async (Guid id, IReadOnlyList<StartNumber> numbers, Registrations registrations, TimeProvider time, CancellationToken ct) =>
        {
            Dictionary<Guid, int> chosen = [];
            HashSet<int> seen = [];
            bool valid = numbers.Count > 0 && numbers.All(n => n is { Number: > 0 and <= ImportedRunner.LargestNumber } && seen.Add(n.Number) && chosen.TryAdd(n.EntryId, n.Number));
            return valid ? Answer(await registrations.GiveNumbersAsync(id, chosen, time.GetUtcNow().ToUnixTimeMilliseconds(), ct).ConfigureAwait(false)) : Results.BadRequest();
        }).WithMetadata(new RequestSizeLimitAttribute(MaxNumbersBytes)).AllowSignedIn(Right.ManageRegistrations);

        // withTime=true says that whoever asks was told about the time.
        app.MapDelete(Prefix + "/{entryId:guid}", async (Guid id, Guid entryId, bool? withTime, Registrations registrations, CancellationToken ct) =>
            Answer(await registrations.RemoveAsync(id, entryId, withTime ?? false, ct).ConfigureAwait(false))).AllowSignedIn(Right.ManageRegistrations);
    }

    /// <summary>The answer for a change that worked or was refused.</summary>
    internal static IResult Answer(RegistrationProblem? problem) => problem switch
    {
        null => Results.NoContent(),
        RegistrationProblem.Unknown => Results.NotFound(),
        _ => Results.Conflict(new { Reason = problem }),
    };

    /// <summary>A year or date nobody can read has its own answer, because only the server knows how it reads them.</summary>
    private static IResult Refuse(RegistrationRequest request, TimeProvider time) =>
        Text(request.Birth) is { } birth && BirthText.Read(birth, Today(time)) is null ? Results.UnprocessableEntity(new { Reason = "Birth" }) : Results.BadRequest();

    /// <summary>The registration in the form of a row of a file; null if a value makes no sense.</summary>
    private static ImportedRunner? Read(RegistrationRequest request, TimeProvider time)
    {
        (string? first, string? last, string? club, string? town, string? birth) = (Text(request.FirstName), Text(request.LastName), Text(request.Club), Text(request.Town), Text(request.Birth));
        (int Year, DateOnly? Date)? born = birth is null ? null : BirthText.Read(birth, Today(time));
        bool valid = first is { Length: <= ImportedRunner.LongestText } && last is { Length: <= ImportedRunner.LongestText } && (club?.Length ?? 0) <= Team.NameMaxLength && (town?.Length ?? 0) <= ImportedRunner.LongestText
            && request.Number is null or (> 0 and <= ImportedRunner.LargestNumber) && (birth is null || born is not null) && (request.Gender is not { } gender || Enum.IsDefined(gender));
        return valid ? new ImportedRunner(1, first, last, request.Gender, born?.Year, born?.Date, club, null, request.Number, [], town) : null;
    }

    private static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    /// <summary>The text without spaces around it; null if there is none.</summary>
    private static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
