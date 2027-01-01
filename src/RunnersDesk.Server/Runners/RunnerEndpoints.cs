using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using RunnersDesk.Server.Design;
using RunnersDesk.Server.Documents;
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

/// <summary>How long the data of runners is kept, for the settings and for the pages that name the time.</summary>
/// <param name="Years">After how many years without a race the club is asked to tidy up.</param>
/// <param name="FewestYears">Smallest value the server takes.</param>
/// <param name="MostYears">Largest value the server takes.</param>
public sealed record KeepingView(int Years, int FewestYears, int MostYears);

/// <summary>Body for changing how long the data is kept.</summary>
/// <param name="Years">See <see cref="KeepingView"/>.</param>
public sealed record KeepingRequest(int? Years);

/// <summary>Body for tidying up. Both lists come from the page, so that nobody is deleted who was not on it.</summary>
/// <param name="Delete">Whose data to delete.</param>
/// <param name="Keep">Whom the club keeps for another year.</param>
public sealed record TidyRequest(IReadOnlyList<Guid>? Delete, IReadOnlyList<Guid>? Keep);

/// <summary>Answer to tidying up.</summary>
/// <param name="Deleted">How many people were deleted.</param>
public sealed record TidyAnswer(int Deleted);

/// <summary>The file of runners for the pages "Läufer" and the one about a single person.</summary>
internal static class RunnerEndpoints
{
    private const string Prefix = "/api/runners";

    /// <summary>Room for the ids of about 50,000 people, each with 39 characters.</summary>
    private const int MaxTidyBytes = 2 * 1024 * 1024;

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

        app.MapGet(Prefix + "/{id:guid}/data.pdf", async (
            Guid id,
            string language,
            RunnerFile file,
            ClubDesigns designs,
            PdfDocuments documents,
            CancellationToken ct) =>
        {
            CultureInfo? culture = ResultEndpoints.CultureOf(language);
            if (culture is null) return Results.BadRequest();
            RunnerData? data = await file.GetDataAsync(id, ct).ConfigureAwait(false);
            if (data is null) return Results.NotFound();
            ClubDesign club = await designs.ForDocumentsAsync(ct).ConfigureAwait(false);
            return Results.File(documents.RunnerData(data, club, culture), "application/pdf");
        }).AllowSignedIn(Right.ExportRunners);

        app.MapGet(Prefix + "/list.xlsx", async (bool agreedOnly, string language, RunnerFile file, CancellationToken ct) =>
        {
            CultureInfo? culture = ResultEndpoints.CultureOf(language);
            if (culture is null) return Results.BadRequest();
            IReadOnlyList<RunnerRow> people = await file.ExportAsync(agreedOnly, culture, ct).ConfigureAwait(false);
            if (people.Count == 0) return ExcelEndpoints.Nobody();
            ExcelSheet sheet = RunnerSheet.Create(DocumentTexts.Get("SheetRunners", culture), people, culture);
            return await ExcelEndpoints.FileAsync([sheet], culture, ct).ConfigureAwait(false);
        }).AllowSignedIn(Right.ExportRunners);

        app.MapPost(Prefix + "/tidy", async (TidyRequest request, RunnerTidying tidying, CancellationToken ct) =>
        {
            if (request is not { Delete: { } delete, Keep: { } keep }) return Results.BadRequest();
            return Results.Ok(new TidyAnswer(await tidying.TidyAsync(delete, keep, ct).ConfigureAwait(false)));
        }).WithMetadata(new RequestSizeLimitAttribute(MaxTidyBytes)).AllowSignedIn(Right.DeleteRunners);

        app.MapGet(Prefix + "/keeping", async (RunnerTidying tidying, CancellationToken ct) =>
            new KeepingView(await tidying.GetYearsAsync(ct).ConfigureAwait(false), RunnerTidying.FewestYears, RunnerTidying.MostYears))
            .AllowSignedIn(Right.DeleteRunners);

        app.MapPut(Prefix + "/keeping", async (KeepingRequest request, RunnerTidying tidying, CancellationToken ct) =>
        {
            if (request.Years is not (>= RunnerTidying.FewestYears and <= RunnerTidying.MostYears)) return Results.BadRequest();
            await tidying.SetYearsAsync(request.Years.Value, ct).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.DeleteRunners);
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
