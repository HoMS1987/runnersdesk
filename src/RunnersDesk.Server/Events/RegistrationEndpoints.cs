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

/// <summary>Registrations for the pages "Meldeliste" and "Meldung eintippen".</summary>
internal static class RegistrationEndpoints
{
    /// <summary>Largest start number that is taken. More is a typing error, for example a phone number.</summary>
    public const int LargestNumber = 999_999;

    /// <summary>Longest name and town that is taken.</summary>
    private const int LongestText = 200;

    private const string Prefix = "/api/events/{id:guid}/registrations";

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

        // withTime=true says that whoever asks was told about the time.
        app.MapDelete(Prefix + "/{entryId:guid}", async (Guid id, Guid entryId, bool? withTime, Registrations registrations, CancellationToken ct) =>
            Answer(await registrations.RemoveAsync(id, entryId, withTime ?? false, ct).ConfigureAwait(false))).AllowSignedIn(Right.ManageRegistrations);
    }

    private static IResult Answer(RegistrationProblem? problem) => problem switch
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
        bool valid = first is { Length: <= LongestText } && last is { Length: <= LongestText } && (club?.Length ?? 0) <= Team.NameMaxLength && (town?.Length ?? 0) <= LongestText
            && request.Number is null or (> 0 and <= LargestNumber) && (birth is null || born is not null) && (request.Gender is not { } gender || Enum.IsDefined(gender));
        return valid ? new ImportedRunner(1, first, last, request.Gender, born?.Year, born?.Date, club, null, request.Number, [], town) : null;
    }

    private static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    /// <summary>The text without spaces around it; null if there is none.</summary>
    private static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
