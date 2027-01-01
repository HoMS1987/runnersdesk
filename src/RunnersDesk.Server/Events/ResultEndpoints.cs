using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Events;

/// <summary>The result of one runner, for the page "Ergebnisse".</summary>
/// <param name="Id">The registration.</param>
/// <param name="Number">Start number; null without one.</param>
/// <param name="FirstName">First name; null after the person was deleted.</param>
/// <param name="LastName">Last name; null after the person was deleted.</param>
/// <param name="BirthYear">Year of birth; null if unknown.</param>
/// <param name="Club">Club or running group on race day.</param>
/// <param name="Town">Town on race day.</param>
/// <param name="AgeClass">Age class.</param>
/// <param name="Place">Place among all; null without one, and as long as the club has not decided about an equal time.</param>
/// <param name="GenderPlace">Place within the gender, in the same way.</param>
/// <param name="AgeClassPlace">Place within the age class, in the same way.</param>
/// <param name="TimeMs">Running time, rounded for the results.</param>
/// <param name="Status">What the club has said about the result.</param>
/// <param name="SameTime">Whether the place is missing because of an equal time.</param>
public sealed record ResultView(
    Guid Id,
    int? Number,
    string? FirstName,
    string? LastName,
    int? BirthYear,
    string? Club,
    string? Town,
    string? AgeClass,
    int? Place,
    int? GenderPlace,
    int? AgeClassPlace,
    long? TimeMs,
    RunnerStatus Status,
    bool SameTime)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(ResultView);
}

/// <summary>What a list looks like; everything stands in the address.</summary>
/// <param name="Kind">All in one list, by gender or by age class.</param>
/// <param name="Names">How much of the names to show.</param>
/// <param name="HideMinors">Whether children and teenagers appear without their name (A-69).</param>
/// <param name="Town">Whether runners without a club are shown with their town.</param>
/// <param name="Language">Language of the document, "de" or "en".</param>
public sealed record ResultListRequest(ResultListKind Kind, NameDisplay Names, bool HideMinors, bool Town, string Language);

/// <summary>Shows the results of a race and creates lists and certificates (A-60 to A-65).</summary>
internal static class ResultEndpoints
{
    private const string Prefix = "/api/events/{id:guid}/races/{raceId:guid}";

    /// <summary>The colour of the product, until a club can choose its own (A-67).</summary>
    internal static readonly DocumentColor MainColor = new(0x14, 0x20, 0x6B);

    /// <summary>Every column, in the order of the page.</summary>
    private static readonly ResultListColumn[] Columns = Enum.GetValues<ResultListColumn>();

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapResults(this WebApplication app)
    {
        app.MapGet(Prefix + "/results", async (Guid id, Guid raceId, ResultStore store, CancellationToken ct) =>
        {
            RaceResults? results = await FindAsync(store, id, raceId, ct).ConfigureAwait(false);
            return results is null ? Results.NotFound() : Results.Ok(results.Outcomes.Select(View).ToList());
        }).AllowSignedIn(Right.SeeRegistrations);

        app.MapGet(Prefix + "/results.pdf", async (
            Guid id,
            Guid raceId,
            [AsParameters] ResultListRequest request,
            ResultStore store,
            RunnersDeskDbContext db,
            CurrentClub current,
            PdfDocuments documents,
            TimeProvider time,
            CancellationToken ct) =>
        {
            CultureInfo? culture = CultureOf(request.Language);
            if (culture is null || !Enum.IsDefined(request.Kind) || !Enum.IsDefined(request.Names)) return Results.BadRequest();
            RaceResults? results = await FindAsync(store, id, raceId, ct).ConfigureAwait(false);
            if (results is null) return Results.NotFound();

            ResultListChoice choice = new(request.Kind, Columns, request.Names, request.Town, request.HideMinors);
            ResultList list = results.ToList(choice, time.GetLocalNow().DateTime);
            // Nobody has a time yet, or it is a race without scoring.
            if (list.Groups.All(g => g.Rows.Count == 0)) return Results.Conflict(new { Reason = "Nobody" });
            Club club = await db.Clubs.AsNoTracking().SingleAsync(c => c.Id == current.ClubId, ct).ConfigureAwait(false);
            byte[] pdf = documents.ResultList(list, new ClubDesign(club.Name, MainColor), culture);
            return Results.File(results.IsPractice ? documents.MarkAsPractice(pdf, culture) : pdf, "application/pdf");
        }).AllowSignedIn(Right.SeeRegistrations);

        // Without "place", it is a certificate for having taken part.
        app.MapGet(Prefix + "/certificates.pdf", async (
            Guid id,
            Guid raceId,
            CertificatePlace? place,
            CertificateRecipients recipients,
            bool signatures,
            string language,
            ResultStore store,
            PdfDocuments documents,
            CancellationToken ct) =>
        {
            CultureInfo? culture = CultureOf(language);
            if (culture is null || !Enum.IsDefined(recipients) || (place is { } named && !Enum.IsDefined(named))) return Results.BadRequest();
            RaceResults? results = await FindAsync(store, id, raceId, ct).ConfigureAwait(false);
            if (results is null) return Results.NotFound();

            CertificatePlace? shown = results.WithoutScoring ? null : place;
            IReadOnlyList<CertificateValues> people = results.ToCertificates(shown, recipients);
            if (people.Count == 0) return Results.Conflict(new { Reason = "Nobody" });
            CertificateTemplate template = CertificateTemplate.Suggest(shown, signatures, MainColor, culture);
            byte[] pdf = documents.Certificates(template, background: null, people, culture);
            return Results.File(results.IsPractice ? documents.MarkAsPractice(pdf, culture) : pdf, "application/pdf");
        }).AllowSignedIn(Right.SeeRegistrations);
    }

    /// <summary>The results of a race; null if the event has no such race.</summary>
    private static async Task<RaceResults?> FindAsync(ResultStore store, Guid eventId, Guid raceId, CancellationToken cancellationToken)
    {
        RaceResults? results = await store.OfRaceAsync(raceId, cancellationToken).ConfigureAwait(false);
        return results?.EventId == eventId ? results : null;
    }

    /// <summary>What the page shows of one result. The reason of a disqualification stays with those who decide about it.</summary>
    private static ResultView View(RaceOutcome outcome) => new(
        outcome.Entry.Id,
        outcome.Entry.Number,
        outcome.Runner?.FirstName,
        outcome.Runner?.LastName,
        outcome.Entry.BirthYear,
        outcome.Team,
        outcome.Town,
        outcome.Entry.AgeClass,
        outcome.NeedsDecision ? null : outcome.Place,
        outcome.GenderNeedsDecision ? null : outcome.GenderPlace,
        outcome.AgeClassNeedsDecision ? null : outcome.AgeClassPlace,
        outcome.TimeMs,
        outcome.Entry.Status,
        SameTime: outcome.NeedsDecision);

    /// <summary>How dates and times are written; null for a language there are no texts for.</summary>
    internal static CultureInfo? CultureOf(string? language) => language switch
    {
        "de" => CultureInfo.GetCultureInfo("de-DE"),
        "en" => CultureInfo.GetCultureInfo("en-GB"),
        _ => null,
    };
}
