using System.Globalization;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Events;

/// <summary>What an Excel file with results looks like; everything stands in the address.</summary>
/// <param name="RaceId">The race; null for all of the event, each on a sheet of its own.</param>
/// <param name="Names">How much of the names to show.</param>
/// <param name="HideMinors">Whether children and teenagers appear without their name (A-69).</param>
/// <param name="Town">Whether runners without a club are shown with their town.</param>
/// <param name="Language">Language of the headings, "de" or "en".</param>
/// <param name="Hide">Columns to leave out, several separated by commas; null for none.</param>
public sealed record ResultExcelRequest(
    Guid? RaceId, NameDisplay Names, bool HideMinors, bool Town, string Language, OptionalColumns? Hide = null);

/// <summary>Gives out registrations and results of an event as Excel files (A-08).</summary>
internal static class ExcelEndpoints
{
    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapEventExcel(this WebApplication app)
    {
        app.MapGet("/api/events/{id:guid}/registrations.xlsx", async (
            Guid id, Guid? raceId, string language, ResultStore store, CancellationToken ct) =>
        {
            CultureInfo? culture = ResultEndpoints.CultureOf(language);
            if (culture is null) return Results.BadRequest();
            IReadOnlyList<RaceResults>? races = await store.OfEventAsync(id, raceId, ct).ConfigureAwait(false);
            if (races is null) return Results.NotFound();

            List<RegistrationRow> rows = [.. races.SelectMany(race => race.ToRegistrations(culture))];
            if (rows.Count == 0) return Nobody();
            string name = SheetName(DocumentTexts.Get("SheetRegistrations", culture), races[0].IsPractice, culture);
            return await FileAsync([RegistrationSheet.Create(name, rows, culture)], culture, ct).ConfigureAwait(false);
        }).AllowSignedIn(Right.SeeRegistrations);

        app.MapGet("/api/events/{id:guid}/results.xlsx", async (
            Guid id, [AsParameters] ResultExcelRequest request, ResultStore store, TimeProvider time, CancellationToken ct) =>
        {
            CultureInfo? culture = ResultEndpoints.CultureOf(request.Language);
            OptionalColumns hidden = request.Hide ?? OptionalColumns.None;
            if (culture is null || !Enum.IsDefined(request.Names) || (hidden & ~OptionalColumns.All) != 0) return Results.BadRequest();
            IReadOnlyList<RaceResults>? races = await store.OfEventAsync(id, request.RaceId, ct).ConfigureAwait(false);
            if (races is null) return Results.NotFound();

            ResultListChoice choice = new(
                ResultListKind.Overall,
                ResultEndpoints.ColumnsWithout(hidden, request.Names),
                request.Names,
                request.Town,
                request.HideMinors);
            List<ExcelSheet> sheets = [];
            foreach (RaceResults race in races)
            {
                ResultList list = race.ToList(choice, time.GetLocalNow().DateTime);
                // Nobody has a time yet, or it is a race without scoring.
                if (list.Groups.All(group => group.Rows.Count == 0)) continue;
                sheets.Add(ResultSheet.Create(SheetName(list.Race, race.IsPractice, culture), list, culture));
            }

            return sheets.Count == 0 ? Nobody() : await FileAsync(sheets, culture, ct).ConfigureAwait(false);
        }).AllowSignedIn(Right.SeeRegistrations);
    }

    /// <summary>Writes the file and makes an answer of it.</summary>
    /// <param name="sheets">The sheets.</param>
    /// <param name="culture">Decides how dates look.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<IResult> FileAsync(IReadOnlyList<ExcelSheet> sheets, CultureInfo culture, CancellationToken cancellationToken)
    {
        byte[] file = await ExcelWriter.CreateAsync(sheets, DocumentTexts.Get("ExcelDayFormat", culture), cancellationToken).ConfigureAwait(false);
        return Results.File(file, ExcelWriter.ContentType);
    }

    /// <summary>The answer if the file would be empty.</summary>
    internal static IResult Nobody() => Results.Conflict(new { Reason = "Nobody" });

    /// <summary>The name of a sheet. With invented people it says so, as the PDFs do.</summary>
    private static string SheetName(string name, bool isPractice, CultureInfo culture) =>
        isPractice ? $"{DocumentTexts.Get("Practice", culture)}, {name}" : name;
}
