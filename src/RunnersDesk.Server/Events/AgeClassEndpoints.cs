using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Events;

/// <summary>Body for adding and changing age classes.</summary>
/// <param name="Name">Their name.</param>
/// <param name="Reference">Which age counts.</param>
/// <param name="Rows">The classes in any order. Each has either a name for everybody or at least one for a gender.</param>
public sealed record AgeClassRequest(string? Name, AgeReference Reference, IReadOnlyList<AgeClassRow>? Rows);

/// <summary>Answer of POST /api/age-classes.</summary>
/// <param name="Id">Id of the new age classes.</param>
public sealed record NewAgeClassesAnswer(Guid Id);

/// <summary>The age classes of the club for the page "Altersklassen" (A-23).</summary>
internal static class AgeClassEndpoints
{
    /// <summary>Longest name of a set of age classes.</summary>
    public const int NameMaxLength = 100;

    /// <summary>Longest name of one class. It has to fit into a narrow column of the lists.</summary>
    public const int ClassNameMaxLength = 20;

    /// <summary>Highest age a class can start at.</summary>
    public const int HighestAge = 120;

    private const string Prefix = "/api/age-classes";

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapAgeClasses(this WebApplication app)
    {
        app.MapGet(Prefix, (AgeClassStore classes, CancellationToken ct) => classes.ListAsync(ct)).AllowSignedIn(Right.ManageAgeClasses);

        app.MapPost(Prefix, async (AgeClassRequest request, AgeClassStore store, CancellationToken ct) =>
        {
            if (Read(request) is not { } read) return Results.BadRequest();
            (Guid id, AgeClassProblem? problem) = await store.AddAsync(read.Name, request.Reference, read.Classes, ct).ConfigureAwait(false);
            return problem is null ? Results.Ok(new NewAgeClassesAnswer(id)) : Results.Conflict(new { Reason = problem });
        }).AllowSignedIn(Right.ManageAgeClasses);

        app.MapPut(Prefix + "/{id:guid}", async (Guid id, AgeClassRequest request, AgeClassStore store, CancellationToken ct) =>
        {
            if (Read(request) is not { } read) return Results.BadRequest();
            return await store.ChangeAsync(id, read.Name, request.Reference, read.Classes, ct).ConfigureAwait(false) switch
            {
                null => Results.NoContent(),
                AgeClassProblem.Unknown => Results.NotFound(),
                AgeClassProblem problem => Results.Conflict(new { Reason = problem }),
            };
        }).AllowSignedIn(Right.ManageAgeClasses);

        app.MapDelete(Prefix + "/{id:guid}", async (Guid id, AgeClassStore store, CancellationToken ct) =>
        {
            // Gone as wanted, also if somebody else was faster.
            await store.DeleteAsync(id, ct).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageAgeClasses);
    }

    /// <summary>The name and the classes as they are stored; null if something makes no sense. The page checks the same and says what it is.</summary>
    private static (string Name, IReadOnlyList<AgeClass> Classes)? Read(AgeClassRequest request)
    {
        if (request.Name?.Trim() is not { Length: > 0 and <= NameMaxLength } name) return null;
        if (!Enum.IsDefined(request.Reference) || request.Rows is not { } rows) return null;

        List<AgeClassRow> tidied = [];
        foreach (AgeClassRow? row in rows)
        {
            if (row is not { MinAge: >= 0 and <= HighestAge }) return null;
            AgeClassRow tidy = new(row.MinAge, Tidy(row.Female), Tidy(row.Male), Tidy(row.NonBinary), Tidy(row.Everybody));
            bool isForAGender = (tidy.Female ?? tidy.Male ?? tidy.NonBinary) is not null;
            // Neither a class without a name nor one for everybody beside one for women.
            if (isForAGender == tidy.Everybody is not null) return null;
            tidied.Add(tidy);
        }

        // Together or apart, but the same for all ages; the page has one switch for it.
        if (tidied.Select(row => row.Everybody is null).Distinct().Count() > 1) return null;
        IReadOnlyList<AgeClass> classes = AgeClassRow.ToClasses(tidied);
        if (classes.Any(c => c.Code.Length > ClassNameMaxLength)) return null;
        // Also finds two that start at the same age, because the first of them would end before it starts.
        return AgeClassStandard.FindProblem(classes) is null ? (name, classes) : null;
    }

    private static string? Tidy(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
