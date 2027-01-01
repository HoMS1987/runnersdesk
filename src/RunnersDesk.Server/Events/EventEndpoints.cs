using RunnersDesk.Server.Data;
using RunnersDesk.Server.Design;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Events;

/// <summary>Body of POST /api/events.</summary>
/// <param name="Name">Name of the event.</param>
/// <param name="Day">Its day.</param>
/// <param name="Location">Where it takes place; may be left out.</param>
/// <param name="TemplateId">An earlier event whose races and age classes it gets; null for none.</param>
public sealed record NewEventRequest(string? Name, DateOnly? Day, string? Location, Guid? TemplateId);

/// <summary>Answer of POST /api/events.</summary>
/// <param name="Id">Id of the new event.</param>
public sealed record NewEventAnswer(Guid Id);

/// <summary>Body of PATCH /api/events/{id}. What is left out stays as it is.</summary>
/// <param name="Name">New name.</param>
/// <param name="Day">New day.</param>
/// <param name="Location">New place; empty for none.</param>
/// <param name="AgeClasses">Name of the new age classes, one of <see cref="EventView.AgeClassChoices"/>.</param>
public sealed record EventRequest(string? Name, DateOnly? Day, string? Location, string? AgeClasses);

/// <summary>Body of POST /api/events/{id}/close.</summary>
/// <param name="OpenCases">How many open cases the page has shown.</param>
public sealed record ClosingRequest(int OpenCases);

/// <summary>Body for adding and changing a race.</summary>
/// <param name="Name">Its name.</param>
/// <param name="DistanceMeters">Its length; null if it is not known.</param>
/// <param name="PlannedStart">Planned start in local time; null if there is none.</param>
/// <param name="WithoutScoring">Whether nobody gets a place.</param>
/// <param name="Known">The race as the page has shown it before the change; null for a new one.</param>
public sealed record RaceRequest(string? Name, int? DistanceMeters, TimeOnly? PlannedStart, bool WithoutScoring, RaceDetails? Known);

/// <summary>Events and their races for the pages "Veranstaltungen" and "Vorbereiten".</summary>
internal static class EventEndpoints
{
    /// <summary>Longest race that is taken: 1,000 km. More is a typing error.</summary>
    public const int LongestDistance = 1_000_000;

    /// <summary>First and last year that is taken; others are typing errors, such as 0207 for 2027.</summary>
    private const int FirstYear = 1900, LastYear = 2100;

    private const string Prefix = "/api/events";

    /// <summary>Registers what reads and writes runners and events.</summary>
    /// <param name="builder">The application builder.</param>
    public static void AddEvents(this WebApplicationBuilder builder)
    {
        // The key is only open while somebody is signed in, and every endpoint that asks for one of these needs that.
        builder.Services.AddScoped(services => new ClubCipher(
            services.GetRequiredService<CurrentClub>(),
            services.GetRequiredService<Visitor>().Session?.DataKey ?? throw new InvalidOperationException("Nobody is signed in, so the data of the club cannot be opened.")));
        builder.Services.AddScoped<RunnerStore>();
        builder.Services.AddScoped<ClubDesigns>();
        builder.Services.AddScoped<CertificateDesigns>();
        builder.Services.AddScoped<EntryStore>();
        builder.Services.AddScoped<RaceEventStore>();
        builder.Services.AddScoped<TeamStore>();
        builder.Services.AddScoped<EntryImport>();
        builder.Services.AddScoped<Registrations>();
        builder.Services.AddScoped<RegistrationImports>();
        builder.Services.AddScoped<TimeFiles>();
        builder.Services.AddScoped<OpenCases>();
        builder.Services.AddScoped<ResultStore>();
        builder.Services.AddScoped<EventClosing>();
        builder.Services.AddScoped<TimeImport>();
        builder.Services.AddScoped<Practice>();
        builder.Services.AddScoped<RunnerFile>();
        builder.Services.AddScoped<RunnerTidying>();
        builder.Services.AddHostedService<ContactCleanup>();
    }

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapEvents(this WebApplication app)
    {
        app.MapGet(Prefix, (RaceEventStore events, CancellationToken ct) => events.ListAsync(ct)).AllowSignedIn(Right.SeeEvents);

        app.MapGet(Prefix + "/{id:guid}", async (Guid id, RaceEventStore events, CancellationToken ct) =>
            await events.GetAsync(id, ct).ConfigureAwait(false) is { } found ? Results.Ok(found) : Results.NotFound()).AllowSignedIn(Right.SeeEvents);

        app.MapPost(Prefix, async (NewEventRequest request, RaceEventStore events, CancellationToken ct) =>
        {
            if (Text(request.Name) is not { Length: > 0 } name
                || Text(request.Location ?? "") is not { } location
                || request.Day is not { Year: >= FirstYear and <= LastYear } day)
            {
                return Results.BadRequest();
            }

            Guid? added = await events.AddAsync(name, day, location, request.TemplateId, ct).ConfigureAwait(false);
            // Somebody has deleted the template meanwhile.
            return added is { } id ? Results.Ok(new NewEventAnswer(id)) : Results.NotFound();
        }).AllowSignedIn(Right.ManageEvents);

        app.MapPatch(Prefix + "/{id:guid}", async (Guid id, EventRequest request, RaceEventStore events, CancellationToken ct) =>
        {
            AgeClassStandard? classes = null;
            if ((request.Name is not null && Text(request.Name) is not { Length: > 0 })
                || (request.Location is not null && Text(request.Location) is null)
                || request.Day is { Year: < FirstYear or > LastYear })
            {
                return Results.BadRequest();
            }

            if (request.AgeClasses is { } wanted)
            {
                if (await events.GetAsync(id, ct).ConfigureAwait(false) is not { } current) return Results.NotFound();
                // The event keeps its own copy, also of a version that is not delivered any more.
                classes = wanted == current.AgeClasses ? null : DeliveredAgeClasses.All.FirstOrDefault(s => s.Name == wanted);
                if (classes is null && wanted != current.AgeClasses) return Results.BadRequest();
            }

            return Answer(await events.ChangeAsync(id, new(Text(request.Name), request.Day, Text(request.Location), classes), ct).ConfigureAwait(false));
        }).AllowSignedIn(Right.ManageEvents);

        app.MapDelete(Prefix + "/{id:guid}", async (Guid id, RaceEventStore events, CancellationToken ct) =>
            Answer(await events.DeleteAsync(id, ct).ConfigureAwait(false))).AllowSignedIn(Right.ManageEvents);

        // Whoever looks after the results knows when they are right.
        app.MapPost(Prefix + "/{id:guid}/close", async (Guid id, ClosingRequest request, EventClosing closing, CancellationToken ct) =>
            Answer(await closing.CloseAsync(id, request.OpenCases, ct).ConfigureAwait(false))).AllowSignedIn(Right.ManageTimes);

        // Printed lists may no longer be right after this, so only the administration does it.
        app.MapPost(Prefix + "/{id:guid}/reopen", async (Guid id, EventClosing closing, CancellationToken ct) =>
            Answer(await closing.ReopenAsync(id, ct).ConfigureAwait(false))).AllowSignedIn(Right.ManageEvents);

        app.MapPost(Prefix + "/{id:guid}/races", async (Guid id, RaceRequest request, RaceEventStore events, CancellationToken ct) =>
            Read(request) is { } race ? Answer(await events.AddRaceAsync(id, race, ct).ConfigureAwait(false)) : Results.BadRequest()).AllowSignedIn(Right.ManageEvents);

        app.MapPut(Prefix + "/{id:guid}/races/{raceId:guid}", async (Guid id, Guid raceId, RaceRequest request, RaceEventStore events, CancellationToken ct) =>
            Read(request) is { } race ? Answer(await events.ChangeRaceAsync(id, raceId, race, request.Known, ct).ConfigureAwait(false)) : Results.BadRequest()).AllowSignedIn(Right.ManageEvents);

        app.MapDelete(Prefix + "/{id:guid}/races/{raceId:guid}", async (Guid id, Guid raceId, RaceEventStore events, CancellationToken ct) =>
            Answer(await events.RemoveRaceAsync(id, raceId, ct).ConfigureAwait(false))).AllowSignedIn(Right.ManageEvents);
    }

    private static IResult Answer(EventProblem? problem) => problem switch
    {
        null => Results.NoContent(),
        EventProblem.Unknown => Results.NotFound(),
        _ => Results.Conflict(new { Reason = problem }),
    };

    /// <summary>The text without spaces around it; null if there is none or it is too long for the database.</summary>
    private static string? Text(string? text) => text?.Trim() is { Length: <= RaceEvent.TextMaxLength } trimmed ? trimmed : null;

    /// <summary>The race as it is stored; null if a value makes no sense.</summary>
    private static RaceDetails? Read(RaceRequest request) =>
        Text(request.Name) is { Length: > 0 } name && request.DistanceMeters is null or (> 0 and <= LongestDistance)
            ? new(name, request.DistanceMeters, request.PlannedStart, request.WithoutScoring) : null;
}
