using System.Globalization;
using System.Text;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Events;

/// <summary>Body of POST /api/practice.</summary>
/// <param name="Name">Name of the event in the language of the page.</param>
/// <param name="Again">Whether an existing practice event is replaced.</param>
public sealed record NewPracticeRequest(string? Name, bool Again);

/// <summary>Body of PUT /api/practice.</summary>
/// <param name="IsOffered">Whether the interface offers the practice event.</param>
public sealed record PracticeSettingRequest(bool? IsOffered);

/// <summary>Body of POST /api/practice/times.</summary>
/// <param name="FileName">What the page calls the file with the invented times.</param>
public sealed record PracticeTimesRequest(string? FileName);

/// <summary>Everything about the practice event that a real event does not have.</summary>
internal static class PracticeEndpoints
{
    private const string Prefix = "/api/practice";

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapPractice(this WebApplication app)
    {
        app.MapGet(Prefix, (Practice practice, CancellationToken ct) => practice.GetAsync(ct)).AllowSignedIn(Right.SeeEvents);

        app.MapPost(Prefix, async (NewPracticeRequest request, Practice practice, CancellationToken ct) =>
        {
            string name = request.Name?.Trim() ?? "";
            if (name.Length is 0 or > RaceEvent.TextMaxLength) return Results.BadRequest();
            (Guid? id, PracticeProblem? problem) = await practice.CreateAsync(name, request.Again, ct).ConfigureAwait(false);
            return id is { } added ? Results.Ok(new NewEventAnswer(added)) : Answer(problem);
        }).AllowSignedIn(Right.ManageEvents);

        app.MapPut(Prefix, async (PracticeSettingRequest request, Practice practice, CancellationToken ct) =>
        {
            if (request.IsOffered is not { } isOffered) return Results.BadRequest();
            await practice.SetOfferedAsync(isOffered, ct).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageEvents);

        app.MapDelete(Prefix, async (Practice practice, CancellationToken ct) =>
        {
            await practice.DeleteAsync(ct).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageEvents);

        app.MapPost(Prefix + "/times", async (PracticeTimesRequest request, Practice practice, CancellationToken ct) =>
            request.FileName?.Trim() is { Length: > 0 } fileName
                ? Answer(await practice.FillTimesAsync(fileName, ct).ConfigureAwait(false))
                : Results.BadRequest()).AllowSignedIn(Right.ManageTimes);

        app.MapGet(Prefix + "/times.csv", async (string? language, Practice practice, CancellationToken ct) =>
        {
            if (ResultEndpoints.CultureOf(language) is not { } culture) return Results.BadRequest();
            IReadOnlyList<PracticeTime>? times = await practice.TimesAsync(ct).ConfigureAwait(false);
            return times is null ? Results.NotFound() : Results.File(Table(times, culture), "text/csv");
        }).AllowSignedIn(Right.ManageTimes);
    }

    private static IResult Answer(PracticeProblem? problem) => problem switch
    {
        null => Results.NoContent(),
        PracticeProblem.Unknown => Results.NotFound(),
        _ => Results.Conflict(new { Reason = problem }),
    };

    /// <summary>The times as a file like the one of a timing program.</summary>
    private static byte[] Table(IReadOnlyList<PracticeTime> times, CultureInfo culture)
    {
        StringBuilder table = new();
        table.Append(DocumentTexts.Get("PracticeNumber", culture)).Append(';').AppendLine(DocumentTexts.Get("ColumnTime", culture));
        // In the order of the finish, as such a program writes them.
        foreach (PracticeTime row in times)
        {
            TimeSpan needed = TimeSpan.FromMilliseconds(row.TimeMs);
            table.AppendLine(CultureInfo.InvariantCulture, $"{row.Number};{needed:h\\:mm\\:ss}");
        }

        // With the mark at the beginning, Excel shows umlauts correctly.
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(table.ToString())];
    }
}
