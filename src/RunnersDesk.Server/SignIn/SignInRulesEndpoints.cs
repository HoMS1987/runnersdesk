using Microsoft.AspNetCore.SignalR;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.SignIn;

/// <summary>Answer of GET /api/sign-in-rules: what the club has chosen, and the limits for it.</summary>
/// <param name="MinimumLength">Fewest characters of a new password.</param>
/// <param name="SmallestMinimumLength">The limit of this installation; no club can go below it.</param>
/// <param name="LargestMinimumLength">Largest value the server takes.</param>
/// <param name="RequiredCharacters">Kinds of characters a new password needs.</param>
/// <param name="MaximumAgeDays">Days after which people are asked for a new password; null for never.</param>
/// <param name="ShortestMaximumAgeDays">Smallest value the server takes.</param>
/// <param name="LongestMaximumAgeDays">Largest value the server takes.</param>
/// <param name="LockedMayConnect">Whether a locked computer shows the code for connecting devices.</param>
public sealed record SignInRulesView(
    int MinimumLength, int SmallestMinimumLength, int LargestMinimumLength, IReadOnlyList<CharacterKinds> RequiredCharacters,
    int? MaximumAgeDays, int ShortestMaximumAgeDays, int LongestMaximumAgeDays, bool LockedMayConnect);

/// <summary>Body of PUT /api/sign-in-rules. Everything but the age has to be there, so that nothing is switched off by accident.</summary>
/// <param name="MinimumLength">Fewest characters of a new password.</param>
/// <param name="RequiredCharacters">Kinds of characters a new password needs.</param>
/// <param name="MaximumAgeDays">Days after which people are asked for a new password; null for never.</param>
/// <param name="LockedMayConnect">Whether a locked computer shows the code for connecting devices.</param>
public sealed record SignInRulesRequest(
    int? MinimumLength, IReadOnlyList<CharacterKinds>? RequiredCharacters, int? MaximumAgeDays, bool? LockedMayConnect);

/// <summary>The rules a club sets for its passwords and for locked computers (design "Anmeldung", step 2; A-112, A-113).</summary>
internal static class SignInRulesEndpoints
{
    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapSignInRules(this WebApplication app)
    {
        app.MapGet("/api/sign-in-rules", async (Accounts accounts, ServerMode mode, CancellationToken ct) =>
        {
            // Somebody is signed in, so there is a club.
            Club club = (await accounts.ReadRulesAsync(ct).ConfigureAwait(false))!;
            PasswordRequirements requirements = PasswordRequirements.For(mode, club);
            return new SignInRulesView(
                requirements.MinimumLength, mode.MinimumPasswordLength, PasswordRequirements.MinimumLengthLimit, requirements.Characters.ToList(),
                club.PasswordMaximumAgeDays, PasswordRequirements.ShortestMaximumAgeDays, PasswordRequirements.LongestMaximumAgeDays,
                club.LockedMayConnect);
        }).AllowSignedIn(Right.ManageUsers);

        app.MapPut("/api/sign-in-rules", async (
            SignInRulesRequest request, Visitor visitor, Accounts accounts, Sessions sessions, ServerMode mode, IHubContext<TimingHub> hub,
            ILogger<Sessions> logger, CancellationToken ct) =>
        {
            if (request is not { MinimumLength: { } length, RequiredCharacters: { } characters, LockedMayConnect: { } mayConnect }
                || length < mode.MinimumPasswordLength || length > PasswordRequirements.MinimumLengthLimit
                || request.MaximumAgeDays is < PasswordRequirements.ShortestMaximumAgeDays or > PasswordRequirements.LongestMaximumAgeDays
                || characters.Any(c => (c & ~CharacterKinds.All) != 0))
            {
                return Results.BadRequest();
            }

            if (!await accounts.SaveRulesAsync(
                sessions, visitor.Session!, length, characters.Aggregate(CharacterKinds.None, (all, one) => all | one), request.MaximumAgeDays,
                mayConnect, ct).ConfigureAwait(false))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            SignInLog.RulesChanged(logger);
            // Locked pages show or hide the code at once.
            await SignInEndpoints.NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageUsers);
    }

    /// <summary>The kinds one by one, as the interface names them.</summary>
    /// <param name="kinds">The kinds together.</param>
    public static IReadOnlyList<CharacterKinds> ToList(this CharacterKinds kinds) =>
        [.. new[] { CharacterKinds.Capital, CharacterKinds.Small, CharacterKinds.Digit, CharacterKinds.Special }.Where(k => kinds.HasFlag(k))];
}
