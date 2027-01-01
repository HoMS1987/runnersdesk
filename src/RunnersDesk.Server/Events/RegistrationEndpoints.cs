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
/// <param name="Agreed">
/// For a new registration: whether the person agrees to being remembered for later races (A-34). Ignored for a change; that is done in the file of all
/// runners.
/// </param>
public sealed record RegistrationRequest(
    Guid RaceId,
    string? FirstName,
    string? LastName,
    string? Birth,
    Gender? Gender,
    string? Club,
    string? Town,
    int? Number,
    int Version,
    bool Agreed = false)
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
        {
            IReadOnlyList<RegistrationView>? found = await registrations.ListAsync(id, ct).ConfigureAwait(false);
            return found is null ? Results.NotFound() : Results.Ok(found);
        }).AllowSignedIn(Right.SeeRegistrations);

        app.MapPost(Prefix, async (Guid id, RegistrationRequest request, Registrations registrations, TimeProvider time, CancellationToken ct) =>
        {
            ImportedRunner? typed = Read(request, time);
            if (typed is null) return Refuse(request.Birth, time);
            return Answer(await registrations.AddAsync(id, request.RaceId, typed, ct).ConfigureAwait(false));
        }).AllowSignedIn(Right.ManageRegistrations);

        app.MapPut(Prefix + "/{entryId:guid}", async (
            Guid id, Guid entryId, RegistrationRequest request, Registrations registrations, TimeProvider time, CancellationToken ct) =>
        {
            ImportedRunner? typed = Read(request, time);
            if (typed is null) return Refuse(request.Birth, time);
            return Answer(await registrations.ChangeAsync(id, entryId, request.Version, request.RaceId, typed, ct).ConfigureAwait(false));
        }).AllowSignedIn(Right.ManageRegistrations);

        // withTime=true says that whoever removes the registration was warned that its time gets lost.
        app.MapDelete(Prefix + "/{entryId:guid}", async (
            Guid id, Guid entryId, bool? withTime, Registrations registrations, CancellationToken ct) =>
            Answer(await registrations.RemoveAsync(id, entryId, withTime ?? false, ct).ConfigureAwait(false)))
            .AllowSignedIn(Right.ManageRegistrations);

        app.MapPost("/api/events/{id:guid}/start-numbers", async (
            Guid id, IReadOnlyList<StartNumber> numbers, Registrations registrations, TimeProvider time, CancellationToken ct) =>
        {
            Dictionary<Guid, int>? chosen = Read(numbers);
            if (chosen is null) return Results.BadRequest();
            long now = time.GetUtcNow().ToUnixTimeMilliseconds();
            return Answer(await registrations.GiveNumbersAsync(id, chosen, now, ct).ConfigureAwait(false));
        }).WithMetadata(new RequestSizeLimitAttribute(MaxNumbersBytes)).AllowSignedIn(Right.ManageRegistrations);
    }

    /// <summary>The number for each registration.</summary>
    /// <returns>Null if there are none, one is too small or too large, or a number or a registration is there twice.</returns>
    private static Dictionary<Guid, int>? Read(IReadOnlyList<StartNumber> numbers)
    {
        if (numbers.Count == 0) return null;
        Dictionary<Guid, int> chosen = [];
        HashSet<int> seen = [];
        foreach (StartNumber? one in numbers)
        {
            // The sender can put null into the list, whatever the type says.
            if (one is not { Number: > 0 and <= ImportedRunner.LargestNumber }) return null;
            // Both add and say whether it was new.
            if (!seen.Add(one.Number) || !chosen.TryAdd(one.EntryId, one.Number)) return null;
        }

        return chosen;
    }

    /// <summary>The answer after storing, changing or removing: 204 if it worked, otherwise the reason.</summary>
    internal static IResult Answer(RegistrationProblem? problem) => problem switch
    {
        null => Results.NoContent(),
        RegistrationProblem.Unknown => Results.NotFound(),
        _ => Results.Conflict(new { Reason = problem }),
    };

    /// <summary>
    /// The answer to a request about a person that cannot be used. A year or date of birth nobody can read has its own answer, because only the
    /// server knows how it reads them. The page checks everything else itself before it sends anything.
    /// </summary>
    /// <param name="typedBirth">Year or date of birth as typed.</param>
    /// <param name="time">The clock.</param>
    internal static IResult Refuse(string? typedBirth, TimeProvider time)
    {
        bool birthUnreadable = Text(typedBirth) is { } birth && BirthText.Read(birth, Today(time)) is null;
        return birthUnreadable ? Results.UnprocessableEntity(new { Reason = "Birth" }) : Results.BadRequest();
    }

    /// <summary>The registration in the form of a row of a file; null if a value is missing or makes no sense.</summary>
    private static ImportedRunner? Read(RegistrationRequest request, TimeProvider time)
    {
        string? first = Text(request.FirstName);
        string? last = Text(request.LastName);
        string? club = Text(request.Club);
        string? town = Text(request.Town);
        if (first is null || first.Length > ImportedRunner.LongestText) return null;
        if (last is null || last.Length > ImportedRunner.LongestText) return null;
        if (club?.Length > Team.NameMaxLength) return null;
        if (town?.Length > ImportedRunner.LongestText) return null;
        if (request.Number is < 1 or > ImportedRunner.LargestNumber) return null;
        // JSON may also contain the number of a gender, and any number would be taken.
        if (request.Gender is { } gender && !Enum.IsDefined(gender)) return null;

        string? birth = Text(request.Birth);
        (int Year, DateOnly? Date)? born = birth is null ? null : BirthText.Read(birth, Today(time));
        if (birth is not null && born is null) return null;

        DateOnly? agreedOn = request.Agreed ? Today(time) : null;
        return new ImportedRunner(
            Line: 1, first, last, request.Gender, born?.Year, born?.Date, club, Race: null, request.Number, Problems: [], town, agreedOn);
    }

    /// <summary>The day on this computer.</summary>
    internal static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    /// <summary>The text without spaces around it; null if there is none.</summary>
    internal static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
