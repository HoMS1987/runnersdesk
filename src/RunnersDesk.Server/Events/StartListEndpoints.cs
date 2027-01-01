using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Events;

/// <summary>What a start list looks like; everything stands in the address.</summary>
/// <param name="RaceId">The race; null for all of the event.</param>
/// <param name="Use">What the list is for. The desk always gets full names, whatever the next two say.</param>
/// <param name="ShortNames">Whether only the first letter of the last name is shown.</param>
/// <param name="HideMinors">Whether children and teenagers appear without their name (A-69).</param>
/// <param name="Order">How it is sorted.</param>
/// <param name="Language">Language of the document, "de" or "en".</param>
public sealed record StartListRequest(Guid? RaceId, StartListUse Use, bool ShortNames, bool HideMinors, StartListOrder Order, string Language);

/// <summary>Creates start lists (A-16).</summary>
internal static class StartListEndpoints
{
    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">The application.</param>
    public static void MapStartLists(this WebApplication app) =>
        app.MapGet("/api/events/{id:guid}/start-list.pdf", async (
            Guid id,
            [AsParameters] StartListRequest request,
            ResultStore store,
            RunnersDeskDbContext db,
            CurrentClub current,
            PdfDocuments documents,
            TimeProvider time,
            CancellationToken ct) =>
        {
            CultureInfo? culture = ResultEndpoints.CultureOf(request.Language);
            if (culture is null || !Enum.IsDefined(request.Use) || !Enum.IsDefined(request.Order)) return Results.BadRequest();
            RaceEvent? raceEvent = await db.RaceEvents.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct).ConfigureAwait(false);
            List<Guid> raceIds = await db.Races
                .Where(r => r.EventId == id)
                .Where(r => request.RaceId == null || r.Id == request.RaceId)
                .OrderBy(r => r.Position)
                .Select(r => r.Id)
                .ToListAsync(ct)
                .ConfigureAwait(false);
            if (raceEvent is null || (request.RaceId is not null && raceIds.Count == 0)) return Results.NotFound();

            // The desk has to find everybody, whatever was asked for.
            bool shortNames = request.ShortNames && request.Use == StartListUse.Notice;
            StartListChoice choice = new(request.Use, request.Order, request.HideMinors, shortNames);
            List<StartListRace> races = [];
            foreach (Guid raceId in raceIds)
            {
                RaceResults? results = await store.OfRaceAsync(raceId, ct).ConfigureAwait(false);
                // Somebody may have deleted the race since, and an empty page helps nobody.
                if (results?.Outcomes.Count > 0) races.Add(results.ToStartList(choice, culture));
            }

            if (races.Count == 0) return Results.Conflict(new { Reason = "Nobody" });
            StartList list = new(
                raceEvent.Name, raceEvent.Location, raceEvent.Day, request.Use, request.Order, shortNames, races, time.GetLocalNow().DateTime);
            Club club = await db.Clubs.AsNoTracking().SingleAsync(c => c.Id == current.ClubId, ct).ConfigureAwait(false);
            byte[] pdf = documents.StartList(list, new ClubDesign(club.Name, ResultEndpoints.MainColor), culture);
            return Results.File(raceEvent.IsPractice ? documents.MarkAsPractice(pdf, culture) : pdf, "application/pdf");
        }).AllowSignedIn(Right.SeeRegistrations);
}
