using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Design;

/// <summary>Body of PUT /api/club.</summary>
/// <param name="Name">Name of the club.</param>
/// <param name="Color">Main colour such as <c>#1E6B3A</c>; null for the one of RunnersDesk.</param>
public sealed record ClubRequest(string? Name, string? Color);

/// <summary>Columns left out of result lists, as answer and as body.</summary>
/// <param name="Hidden">Their names, each alone.</param>
public sealed record HiddenColumns(IReadOnlyList<OptionalColumns>? Hidden);

/// <summary>Name, colour and logo of the club, and the columns of its result lists (A-62, A-67).</summary>
internal static class DesignEndpoints
{
    private const string Prefix = "/api/club";

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapDesign(this WebApplication app)
    {
        app.MapGet(Prefix, (ClubDesigns designs, CancellationToken ct) => designs.GetAsync(ct)).AllowSignedIn(Right.ManageClub);

        app.MapPut(Prefix, async (
            ClubRequest request,
            ClubDesigns designs,
            Visitor visitor,
            Sessions sessions,
            IHubContext<TimingHub> hub,
            ILogger<Sessions> logger,
            CancellationToken ct) =>
        {
            string name = request.Name?.Trim() ?? "";
            DocumentColor color = default;
            if (name.Length is 0 or > Club.NameMaxLength) return Results.BadRequest();
            if (request.Color is not null && !DocumentColor.TryParse(request.Color, out color)) return Results.BadRequest();

            await designs.SaveAsync(name, request.Color is null ? null : color, ct).ConfigureAwait(false);
            sessions.RenameClub(visitor.Session!.ClubId, name);
            await SignInEndpoints.NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageClub);

        // Everybody who is signed in sees it in the header. The address the page uses contains the id, which changes with the picture.
        app.MapGet(Prefix + "/logo", async (HttpContext http, ClubDesigns designs, CancellationToken ct) =>
        {
            byte[]? image = await designs.ReadLogoAsync(ct).ConfigureAwait(false);
            if (image is null) return Results.NotFound();
            http.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
            return Results.File(image, "image/png");
        }).AllowSignedIn();

        app.MapPut(Prefix + "/logo", async (
            HttpRequest request,
            ClubDesigns designs,
            PdfDocuments documents,
            IHubContext<TimingHub> hub,
            ILogger<Sessions> logger,
            CancellationToken ct) =>
        {
            using MemoryStream file = new();
            await request.Body.CopyToAsync(file, ct).ConfigureAwait(false);
            byte[] image = file.ToArray();
            if (!LogoFile.IsUsable(image, documents)) return Results.UnprocessableEntity(new { Reason = "Unreadable" });

            await designs.SetLogoAsync(image, ct).ConfigureAwait(false);
            await SignInEndpoints.NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }).WithMetadata(new RequestSizeLimitAttribute(LogoFile.MaxBytes)).AllowSignedIn(Right.ManageClub);

        app.MapDelete(Prefix + "/logo", async (ClubDesigns designs, IHubContext<TimingHub> hub, ILogger<Sessions> logger, CancellationToken ct) =>
        {
            await designs.SetLogoAsync(null, ct).ConfigureAwait(false);
            await SignInEndpoints.NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageClub);

        // Whoever may create a result list also decides what it shows.
        app.MapGet(Prefix + "/list-columns", async (ClubDesigns designs, CancellationToken ct) =>
            new HiddenColumns((await designs.GetHiddenColumnsAsync(ct).ConfigureAwait(false)).ToList())).AllowSignedIn(Right.SeeRegistrations);

        app.MapPut(Prefix + "/list-columns", async (HiddenColumns request, ClubDesigns designs, CancellationToken ct) =>
        {
            if (request.Hidden is not { } hidden || hidden.Any(c => (c & ~OptionalColumns.All) != 0)) return Results.BadRequest();
            await designs.SaveHiddenColumnsAsync(hidden.Aggregate(OptionalColumns.None, (all, one) => all | one), ct).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.SeeRegistrations);
    }

    /// <summary>The columns one by one, as the interface names them.</summary>
    /// <param name="columns">The columns together.</param>
    private static List<OptionalColumns> ToList(this OptionalColumns columns) =>
        [.. Enum.GetValues<OptionalColumns>().Where(c => c is not (OptionalColumns.None or OptionalColumns.All) && columns.HasFlag(c))];
}
