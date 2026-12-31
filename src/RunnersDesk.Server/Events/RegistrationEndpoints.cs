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
    Guid RaceId,
    string? FirstName,
    string? LastName,
    string? Birth,
    Gender? Gender,
    string? Club,
    string? Town,
    int? Number,
    int Version)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RegistrationRequest);
}

/// <summary>Registrations for the pages "Meldeliste" and "Meldung eintippen".</summary>
internal static class RegistrationEndpoints
{
    /// <summary>Largest start number that is taken. More is a typing error, for example a phone number.</summary>
    public const int LargestNumber = 999_999;

    /// <summary>Longest first name, last name and town that is taken, in characters. For a club it is <see cref="Team.NameMaxLength"/>.</summary>
    private const int LongestText = 200;

    private const string Prefix = "/api/events/{id:guid}/registrations";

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
            if (typed is null) return Refuse(request, time);
            return Answer(await registrations.AddAsync(id, request.RaceId, typed, ct).ConfigureAwait(false));
        }).AllowSignedIn(Right.ManageRegistrations);

        app.MapPut(Prefix + "/{entryId:guid}", async (
            Guid id, Guid entryId, RegistrationRequest request, Registrations registrations, TimeProvider time, CancellationToken ct) =>
        {
            ImportedRunner? typed = Read(request, time);
            if (typed is null) return Refuse(request, time);
            return Answer(await registrations.ChangeAsync(id, entryId, request.Version, request.RaceId, typed, ct).ConfigureAwait(false));
        }).AllowSignedIn(Right.ManageRegistrations);

        // withTime=true says that whoever removes the registration was warned that its time gets lost.
        app.MapDelete(Prefix + "/{entryId:guid}", async (
            Guid id, Guid entryId, bool? withTime, Registrations registrations, CancellationToken ct) =>
            Answer(await registrations.RemoveAsync(id, entryId, withTime ?? false, ct).ConfigureAwait(false)))
            .AllowSignedIn(Right.ManageRegistrations);
    }

    /// <summary>The answer after storing, changing or removing: 204 if it worked, otherwise the reason.</summary>
    private static IResult Answer(RegistrationProblem? problem) => problem switch
    {
        null => Results.NoContent(),
        RegistrationProblem.Unknown => Results.NotFound(),
        _ => Results.Conflict(new { Reason = problem }),
    };

    /// <summary>
    /// The answer to a request that <see cref="Read"/> does not take. A year or date of birth nobody can read has its own answer, because only the
    /// server knows how it reads them. The page checks everything else itself before it sends anything.
    /// </summary>
    private static IResult Refuse(RegistrationRequest request, TimeProvider time)
    {
        bool birthUnreadable = Text(request.Birth) is { } birth && BirthText.Read(birth, Today(time)) is null;
        return birthUnreadable ? Results.UnprocessableEntity(new { Reason = "Birth" }) : Results.BadRequest();
    }

    /// <summary>The registration in the form of a row of a file; null if a value is missing or makes no sense.</summary>
    private static ImportedRunner? Read(RegistrationRequest request, TimeProvider time)
    {
        string? first = Text(request.FirstName);
        string? last = Text(request.LastName);
        string? club = Text(request.Club);
        string? town = Text(request.Town);
        if (first is null || first.Length > LongestText) return null;
        if (last is null || last.Length > LongestText) return null;
        if (club?.Length > Team.NameMaxLength) return null;
        if (town?.Length > LongestText) return null;
        if (request.Number is < 1 or > LargestNumber) return null;
        // JSON may also contain the number of a gender, and any number would be taken.
        if (request.Gender is { } gender && !Enum.IsDefined(gender)) return null;

        string? birth = Text(request.Birth);
        (int Year, DateOnly? Date)? born = birth is null ? null : BirthText.Read(birth, Today(time));
        if (birth is not null && born is null) return null;

        return new ImportedRunner(
            Line: 1, first, last, request.Gender, born?.Year, born?.Date, club, Race: null, request.Number, Problems: [], town);
    }

    private static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    /// <summary>The text without spaces around it; null if there is none.</summary>
    private static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
