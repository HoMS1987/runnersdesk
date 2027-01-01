using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Runners;

/// <summary>Body for joining teams that are the same.</summary>
/// <param name="Into">The team that stays, with its name.</param>
/// <param name="From">The teams that become part of it.</param>
public sealed record MergeTeamsRequest(Guid? Into, IReadOnlyList<Guid>? From);

/// <summary>Body for saying that teams with similar names are not the same.</summary>
/// <param name="Teams">The teams.</param>
public sealed record DifferentTeamsRequest(IReadOnlyList<Guid>? Teams);

/// <summary>Body for another name.</summary>
/// <param name="Name">The new name.</param>
public sealed record TeamNameRequest(string? Name);

/// <summary>Answer if another team already has the name.</summary>
/// <param name="Name">What that team is called; it may be known under the typed name only as another spelling.</param>
public sealed record TeamNameTaken(string Name);

/// <summary>The clubs, running groups and teams that runners start for, for the page "Vereine" (A-09).</summary>
internal static class TeamEndpoints
{
    private const string Prefix = "/api/teams";

    /// <summary>Most teams that can be called different at once. Each pair of them is stored.</summary>
    private const int MostDifferent = 50;

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapTeams(this WebApplication app)
    {
        app.MapGet(Prefix, (TeamStore teams, CancellationToken ct) => teams.ListAsync(ct)).AllowSignedIn(Right.ManageTeams);

        app.MapPut(Prefix + "/{id:guid}", async (Guid id, TeamNameRequest request, TeamStore teams, CancellationToken ct) =>
        {
            string? name = request.Name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > Team.NameMaxLength) return Results.BadRequest();
            TeamRename result = await teams.RenameAsync(id, name, ct).ConfigureAwait(false);
            if (result.TakenBy is { } other) return Results.Conflict(new TeamNameTaken(other));
            return result.IsMissing ? Results.NotFound() : Results.NoContent();
        }).AllowSignedIn(Right.ManageTeams);

        app.MapPost(Prefix + "/merge", async (MergeTeamsRequest request, TeamStore teams, CancellationToken ct) =>
        {
            if (request is not { Into: { } into, From: { Count: > 0 } from } || from.Contains(into)) return Results.BadRequest();
            return await teams.MergeAsync(from, into, ct).ConfigureAwait(false) ? Results.NoContent() : Results.NotFound();
        }).AllowSignedIn(Right.ManageTeams);

        app.MapPost(Prefix + "/different", async (DifferentTeamsRequest request, TeamStore teams, CancellationToken ct) =>
        {
            List<Guid> different = [.. (request.Teams ?? []).Distinct()];
            if (different.Count is < 2 or > MostDifferent) return Results.BadRequest();
            return await teams.KeepApartAsync(different, ct).ConfigureAwait(false) ? Results.NoContent() : Results.NotFound();
        }).AllowSignedIn(Right.ManageTeams);
    }
}
