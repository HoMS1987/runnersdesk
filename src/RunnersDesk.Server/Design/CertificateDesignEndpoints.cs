using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Design;

/// <summary>Which fields a new design has.</summary>
public enum CertificateStart
{
    /// <summary>Those of the certificate of RunnersDesk, with place and time.</summary>
    Results,

    /// <summary>Those of a certificate for having taken part.</summary>
    TakingPart,

    /// <summary>None.</summary>
    Empty,
}

/// <summary>Body of POST /api/certificate-designs.</summary>
/// <param name="Name">Name of the design.</param>
/// <param name="Start">Which fields it has at first.</param>
/// <param name="PageWidth">Width of the page in millimetres.</param>
/// <param name="PageHeight">Height of the page in millimetres.</param>
/// <param name="Language">Language of the first texts, "de" or "en".</param>
public sealed record NewCertificateDesign(string? Name, CertificateStart Start, double PageWidth, double PageHeight, string? Language);

/// <summary>Body of POST /api/certificate-designs/{id}/copy.</summary>
/// <param name="Name">Name of the copy.</param>
public sealed record CertificateDesignCopy(string? Name);

/// <summary>Body of PUT /api/certificate-designs/{id}.</summary>
/// <param name="Name">Name of the design.</param>
/// <param name="Fields">All texts.</param>
/// <param name="Logo">Where the logo stands; null without it.</param>
public sealed record CertificateDesignChange(string? Name, IReadOnlyList<CertificateField>? Fields, LogoArea? Logo);

/// <summary>Body of PUT /api/certificate-designs/{id}/page.</summary>
/// <param name="Width">Width in millimetres.</param>
/// <param name="Height">Height in millimetres.</param>
public sealed record PageSize(double Width, double Height);

/// <summary>Body of PUT …/races/{raceId}/certificate-design.</summary>
/// <param name="Id">The design; null for the one of RunnersDesk.</param>
public sealed record ChosenDesign(Guid? Id);

/// <summary>Invented people for the designer, each as placeholder and value.</summary>
/// <param name="Ordinary">Somebody with an ordinary name.</param>
/// <param name="Longest">Somebody whose name and club are about as long as they get.</param>
public sealed record CertificateSamples(IReadOnlyDictionary<string, string?> Ordinary, IReadOnlyDictionary<string, string?> Longest);

/// <summary>Designs of certificates (A-64).</summary>
internal static class CertificateDesignEndpoints
{
    /// <summary>Largest background. Every backup contains it, and a page for an office printer is rarely larger than 2 MB.</summary>
    public const int MaxBackgroundBytes = 10 * 1024 * 1024;

    /// <summary>More than anybody places on one page.</summary>
    public const int MaxFields = 60;

    /// <summary>Longest text of a field.</summary>
    public const int MaxTextLength = 200;

    /// <summary>Shortest and longest side of a page in millimetres: from a small card to a poster.</summary>
    private const double ShortestSide = 50, LongestSide = 1000;

    private const string Prefix = "/api/certificate-designs";

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapCertificateDesigns(this WebApplication app)
    {
        // Whoever prints certificates chooses one of them.
        app.MapGet(Prefix, (CertificateDesigns designs, CancellationToken ct) => designs.ListAsync(ct)).AllowSignedIn(Right.SeeRegistrations);

        app.MapPut("/api/events/{id:guid}/races/{raceId:guid}/certificate-design", async (
            Guid id, Guid raceId, ChosenDesign request, CertificateDesigns designs, CancellationToken ct) =>
            Found(await designs.RememberAsync(id, raceId, request.Id, ct).ConfigureAwait(false))).AllowSignedIn(Right.SeeRegistrations);

        app.MapPost(Prefix, async (NewCertificateDesign request, CertificateDesigns designs, ClubDesigns club, CancellationToken ct) =>
        {
            CultureInfo? culture = ResultEndpoints.CultureOf(request.Language);
            if (NameOf(request.Name) is not { } name || culture is null) return Results.BadRequest();
            if (!Enum.IsDefined(request.Start) || !IsPage(request.PageWidth, request.PageHeight)) return Results.BadRequest();

            DocumentColor color = (await club.ForDocumentsAsync(ct).ConfigureAwait(false)).MainColor;
            CertificateTemplate template = request.Start == CertificateStart.Empty
                ? new CertificateTemplate([])
                : CertificateTemplate.Suggest(request.Start == CertificateStart.Results, withSignatures: true, color, culture);
            Guid id = await designs.AddAsync(name, template.Resize(request.PageWidth, request.PageHeight), ct).ConfigureAwait(false);
            return Results.Ok(new { Id = id });
        }).AllowSignedIn(Right.ManageCertificates);

        app.MapPost(Prefix + "/{id:guid}/copy", async (Guid id, CertificateDesignCopy request, CertificateDesigns designs, CancellationToken ct) =>
        {
            if (NameOf(request.Name) is not { } name) return Results.BadRequest();
            Guid? copy = await designs.CopyAsync(id, name, ct).ConfigureAwait(false);
            return copy is null ? Results.NotFound() : Results.Ok(new { Id = copy });
        }).AllowSignedIn(Right.ManageCertificates);

        app.MapGet(Prefix + "/{id:guid}", async (Guid id, CertificateDesigns designs, CancellationToken ct) =>
            await designs.GetAsync(id, ct).ConfigureAwait(false) is { } design ? Results.Ok(design) : Results.NotFound())
            .AllowSignedIn(Right.ManageCertificates);

        app.MapPut(Prefix + "/{id:guid}", async (Guid id, CertificateDesignChange request, CertificateDesigns designs, CancellationToken ct) =>
        {
            if (NameOf(request.Name) is not { } name || request.Fields is not { } fields) return Results.BadRequest();
            if (fields.Count > MaxFields || !fields.All(IsUsable)) return Results.BadRequest();
            if (request.Logo is { } logo && !IsArea(logo.Left, logo.Top, logo.Width, logo.Height)) return Results.BadRequest();
            return Found(await designs.ChangeAsync(id, name, fields, request.Logo, ct).ConfigureAwait(false));
        }).AllowSignedIn(Right.ManageCertificates);

        app.MapDelete(Prefix + "/{id:guid}", async (Guid id, CertificateDesigns designs, CancellationToken ct) =>
        {
            // Gone as wanted, also if somebody else was faster.
            await designs.DeleteAsync(id, ct).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageCertificates);

        app.MapPut(Prefix + "/{id:guid}/page", async (Guid id, PageSize request, CertificateDesigns designs, CancellationToken ct) =>
            IsPage(request.Width, request.Height)
                ? Found(await designs.ResizeAsync(id, request.Width, request.Height, ct).ConfigureAwait(false))
                : Results.BadRequest()).AllowSignedIn(Right.ManageCertificates);

        MapBackground(app);
        MapPreview(app);
    }

    private static void MapBackground(WebApplication app)
    {
        // The address the page uses contains the id of the file, which changes with it.
        app.MapGet(Prefix + "/{id:guid}/background", async (Guid id, HttpContext http, CertificateDesigns designs, CancellationToken ct) =>
        {
            CertificateBackground? background = await designs.FindBackgroundAsync(id, ct).ConfigureAwait(false);
            if (background is null) return Results.NotFound();
            http.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
            return Results.File(background.File, background.IsPdf ? "application/pdf" : "image/jpeg");
        }).AllowSignedIn(Right.ManageCertificates);

        app.MapPut(Prefix + "/{id:guid}/background", async (
            Guid id, HttpRequest request, CertificateDesigns designs, PdfDocuments documents, CancellationToken ct) =>
        {
            using MemoryStream received = new();
            await request.Body.CopyToAsync(received, ct).ConfigureAwait(false);
            try
            {
                CertificatePaper paper = documents.PreparePaper(received.ToArray());
                if (!IsPage(paper.Width, paper.Height)) return Results.UnprocessableEntity(new { Reason = "Size" });
                return Found(await designs.SetBackgroundAsync(id, paper, ct).ConfigureAwait(false));
            }
            catch (UnusableBackgroundException e)
            {
                return Results.UnprocessableEntity(new { Reason = e.Problem });
            }
        }).WithMetadata(new RequestSizeLimitAttribute(MaxBackgroundBytes)).AllowSignedIn(Right.ManageCertificates);

        app.MapDelete(Prefix + "/{id:guid}/background", async (Guid id, CertificateDesigns designs, CancellationToken ct) =>
            Found(await designs.SetBackgroundAsync(id, null, ct).ConfigureAwait(false))).AllowSignedIn(Right.ManageCertificates);
    }

    /// <summary>What the page needs to show a certificate as it will be printed.</summary>
    private static void MapPreview(WebApplication app)
    {
        app.MapGet(Prefix + "/samples", (string language) =>
        {
            if (ResultEndpoints.CultureOf(language) is not { } culture) return Results.BadRequest();
            return Results.Ok(new CertificateSamples(
                CertificatePlaceholders.ValuesOf(Sample(isLong: false, culture), culture),
                CertificatePlaceholders.ValuesOf(Sample(isLong: true, culture), culture)));
        }).AllowSignedIn(Right.ManageCertificates);

        // The same letters as in the PDF. With others the page would break or shrink a name in another way than the printer.
        app.MapGet(Prefix + "/fonts/{font}", (CertificateFont font, bool bold, HttpContext http) =>
        {
            if (!Enum.IsDefined(font)) return Results.NotFound();
            // They only change with a new version of RunnersDesk.
            http.Response.Headers.CacheControl = "private, max-age=86400";
            return Results.File(DocumentFonts.Read(font, bold), "font/ttf");
        }).AllowSignedIn(Right.ManageCertificates);

        app.MapGet(Prefix + "/{id:guid}/sample.pdf", async (
            Guid id,
            string language,
            [FromQuery(Name = "long")] bool isLong,
            CertificateDesigns designs,
            ClubDesigns club,
            PdfDocuments documents,
            CancellationToken ct) =>
        {
            if (ResultEndpoints.CultureOf(language) is not { } culture) return Results.BadRequest();
            if (await designs.FindTemplateAsync(id, ct).ConfigureAwait(false) is not { } template) return Results.NotFound();
            CertificateBackground? background = await designs.FindBackgroundAsync(id, ct).ConfigureAwait(false);
            byte[]? logo = await club.ReadLogoAsync(ct).ConfigureAwait(false);
            return Results.File(documents.Certificates(template, background?.File, [Sample(isLong, culture)], culture, logo), "application/pdf");
        }).AllowSignedIn(Right.ManageCertificates);
    }

    private static IResult Found(bool found) => found ? Results.NoContent() : Results.NotFound();

    /// <summary>The name without spaces around it; null if there is none or it is too long.</summary>
    private static string? NameOf(string? name) =>
        name?.Trim() is { Length: > 0 and <= CertificateDesign.NameMaxLength } trimmed ? trimmed : null;

    private static bool IsPage(double width, double height) =>
        width is >= ShortestSide and <= LongestSide && height is >= ShortestSide and <= LongestSide;

    /// <summary>Whether a field can be drawn. Otherwise a mistake would be noticed on race day, when no certificate can be printed.</summary>
    private static bool IsUsable(CertificateField? field) =>
        field?.Text is { Length: <= MaxTextLength } text
        && CertificatePlaceholders.Unknown(text).Count == 0
        && IsArea(field.Left, field.Top, field.Width, 1)
        && field.Size is >= 4 and <= 300
        && Enum.IsDefined(field.Font)
        && Enum.IsDefined(field.Alignment)
        && DocumentColor.TryParse(field.Color, out _);

    /// <summary>Whether an area makes sense. It may reach over the edge, as a field does for a moment while somebody moves it.</summary>
    private static bool IsArea(double left, double top, double width, double height) =>
        left is >= -LongestSide and <= LongestSide
        && top is >= -LongestSide and <= LongestSide
        && width is >= 1 and <= LongestSide
        && height is >= 1 and <= LongestSide;

    /// <summary>Somebody invented with every value a certificate can name.</summary>
    /// <param name="isLong">With the longest texts that can be expected.</param>
    /// <param name="culture">Language of the texts.</param>
    private static CertificateValues Sample(bool isLong, CultureInfo culture) => new(
        DocumentTexts.Get(isLong ? "SampleLongEvent" : "SampleEvent", culture),
        "10 km",
        new DateOnly(2027, 10, 9),
        isLong ? "Maximiliane-Charlotte von Musterhausen-Beispiel" : "Anna Muster",
        isLong ? 1017 : 17,
        isLong ? DocumentTexts.Get("SampleLongClub", culture) : "SV Musterdorf",
        isLong ? 112 : 2,
        "W35",
        isLong ? 4_365_000 : 2_712_000,
        Gender: Gender.Female,
        PlaceAmong: CertificatePlace.AgeClass);
}
