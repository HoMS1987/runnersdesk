using RunnersDesk.Server.Events;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Runners;

/// <summary>Body for adding and changing a person. Only the name is needed.</summary>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Birth">Year or date of birth as typed.</param>
/// <param name="Gender">Gender.</param>
/// <param name="Club">Club or running group.</param>
/// <param name="Town">Town.</param>
/// <param name="Email">E-mail address.</param>
/// <param name="Phone">Phone number.</param>
/// <param name="Agreed">Whether the person agrees to being remembered (A-34).</param>
/// <param name="HideName">Whether result lists leave out the name (A-69).</param>
/// <param name="Version">For a change: <see cref="RunnerView.Version"/> as it was when somebody began to change it.</param>
public sealed record RunnerRequest(
    string? FirstName,
    string? LastName,
    string? Birth,
    Gender? Gender,
    string? Club,
    string? Town,
    string? Email,
    string? Phone,
    bool Agreed,
    bool HideName,
    int Version)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RunnerRequest);
}

/// <summary>Answer to adding a person.</summary>
/// <param name="Id">Id of the person.</param>
public sealed record NewRunnerAnswer(Guid Id);

/// <summary>The file of runners for the pages "Läufer" and the one about a single person.</summary>
internal static class RunnerEndpoints
{
    private const string Prefix = "/api/runners";

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapRunners(this WebApplication app)
    {
        app.MapGet(Prefix, (RunnerFile file, CancellationToken ct) => file.ListAsync(ct)).AllowSignedIn(Right.ManageRunners);

        app.MapGet(Prefix + "/{id:guid}", async (Guid id, RunnerFile file, CancellationToken ct) =>
        {
            RunnerView? found = await file.GetAsync(id, ct).ConfigureAwait(false);
            return found is null ? Results.NotFound() : Results.Ok(found);
        }).AllowSignedIn(Right.ManageRunners);

        // Belongs to the page for typing registrations, so it needs the right for that.
        app.MapGet("/api/events/{id:guid}/known-runners", (Guid id, RunnerFile file, CancellationToken ct) => file.KnownForAsync(id, ct))
            .AllowSignedIn(Right.ManageRegistrations);

        app.MapPost(Prefix, async (RunnerRequest request, RunnerFile file, TimeProvider time, CancellationToken ct) =>
        {
            TypedRunner? typed = Read(request, time);
            if (typed is null) return RegistrationEndpoints.Refuse(request.Birth, time);
            return Results.Ok(new NewRunnerAnswer(await file.AddAsync(typed, ct).ConfigureAwait(false)));
        }).AllowSignedIn(Right.ManageRunners);

        app.MapPut(Prefix + "/{id:guid}", async (Guid id, RunnerRequest request, RunnerFile file, TimeProvider time, CancellationToken ct) =>
        {
            TypedRunner? typed = Read(request, time);
            if (typed is null) return RegistrationEndpoints.Refuse(request.Birth, time);
            RunnerUpdate update = await file.ChangeAsync(id, request.Version, typed, ct).ConfigureAwait(false);
            return update switch
            {
                RunnerUpdate.Done => Results.NoContent(),
                RunnerUpdate.Missing => Results.NotFound(),
                _ => Results.Conflict(new { Reason = update }),
            };
        }).AllowSignedIn(Right.ManageRunners);

        app.MapDelete(Prefix + "/{id:guid}", async (Guid id, RunnerFile file, CancellationToken ct) =>
            await file.DeleteAsync(id, ct).ConfigureAwait(false) ? Results.NoContent() : Results.NotFound())
            .AllowSignedIn(Right.DeleteRunners);
    }

    /// <summary>What somebody has typed; null if a name is missing or a value makes no sense.</summary>
    private static TypedRunner? Read(RunnerRequest request, TimeProvider time)
    {
        string? first = RegistrationEndpoints.Text(request.FirstName);
        string? last = RegistrationEndpoints.Text(request.LastName);
        string? club = RegistrationEndpoints.Text(request.Club);
        string? town = RegistrationEndpoints.Text(request.Town);
        string? email = RegistrationEndpoints.Text(request.Email);
        string? phone = RegistrationEndpoints.Text(request.Phone);
        if (first is null || last is null) return null;
        bool tooLong = new[] { first, last, town, email, phone }.Any(text => text?.Length > ImportedRunner.LongestText);
        if (tooLong || club?.Length > Team.NameMaxLength) return null;
        // JSON may also contain the number of a gender, and any number would be taken.
        if (request.Gender is { } gender && !Enum.IsDefined(gender)) return null;

        string? birth = RegistrationEndpoints.Text(request.Birth);
        (int Year, DateOnly? Date)? born = birth is null ? null : BirthText.Read(birth, RegistrationEndpoints.Today(time));
        if (birth is not null && born is null) return null;
        return new TypedRunner(first, last, request.Gender, born?.Year, born?.Date, club, town, email, phone, request.Agreed, request.HideName);
    }
}
