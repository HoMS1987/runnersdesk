using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Timing;

namespace RunnersDesk.Server.Tests.SignIn;

/// <summary>
/// Proves the design "Anmeldung", step 2: inviting, changing and removing users, and every way to a new password. The two
/// derived classes run every test on SQLite and on PostgreSQL.
/// </summary>
public abstract class UsersTests : IAsyncLifetime
{
    private const string Phone = "192.0.2.20";
    private const string KimsPassword = "kim rennt gern im regen";
    private const string NewPassword = "ein ganz neues passwort";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero));
    private readonly List<HttpClient> _clients = [];
    private ServerFactory _factory = null!;
    private WebApplicationFactory<Program> _server = null!;
    private HttpClient _alex = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A server with an empty database of the kind under test.</summary>
    protected abstract Task<ServerFactory> CreateServerAsync();

    private sealed record Row(Guid Id, string Name, List<string> Tasks, long? LastSignInAt, bool HasPassword, long? InvitedUntil, bool IsSelf, bool RunsClub);

    private sealed record Rows(List<Row> Users, List<string> Tasks);

    private sealed record Link(Guid Id, string Secret);

    private sealed record Invited(string Club, string User);

    private sealed record Administrator(Guid Id, string Name);

    private sealed record Refusal(string Reason);

    private sealed record View(string State, string? User, List<string> Tasks, List<string> Rights, bool NeedsRecoveryKey, bool AsksForName);

    public async ValueTask InitializeAsync()
    {
        _factory = await CreateServerAsync();
        _server = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));
        _alex = await NewClient().SetUpClubAsync();
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        _clients.ForEach(c => c.Dispose());
        if (_server is not null)
        {
            await _server.DisposeAsync();
        }

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task Invite_ThePersonChoosesAPasswordAndIsSignedIn()
    {
        Link link = await InviteAsync("Kim", "Registration");
        HttpClient phone = NewClient(Phone);

        (await OpenAsync(phone, link.Secret)).Should().Be(new Invited("SV Musterdorf", "Kim"));
        (await AcceptAsync(phone, link.Secret, KimsPassword)).Should().Be(HttpStatusCode.NoContent);

        (await ViewAsync(phone)).Should().BeEquivalentTo(new View("SignedIn", "Kim", ["Registration"], ["ManageDevices", "SeeBackups", "SeeEvents", "SeeRegistrations", "ManageRegistrations", "ManageRunners"], false, false));
        (await SignInAsync(NewClient(Phone), "Kim", KimsPassword)).Should().Be(HttpStatusCode.NoContent);
        // Otherwise the names Kim saves could not be read by Alex.
        (await KeyOfAsync("Kim", KimsPassword)).Should().Be(await KeyOfAsync("Alex", SignInClient.Password));
    }

    [Fact]
    public async Task Invitation_WorksOnce()
    {
        Link link = await InviteAsync("Kim");
        await AcceptAsync(NewClient(Phone), link.Secret, KimsPassword);
        HttpClient other = NewClient(Phone);

        (await OpenAsync(other, link.Secret)).Should().BeNull();
        (await AcceptAsync(other, link.Secret, NewPassword)).Should().Be(HttpStatusCode.NotFound);

        (await SignInAsync(other, "Kim", KimsPassword)).Should().Be(HttpStatusCode.NoContent);
    }

    // The password takes a moment to calculate, so all of them have found the invitation before the first one has used it.
    [Fact]
    public async Task Invitation_ManyAtOnce_WorksOnce()
    {
        Link link = await InviteAsync("Kim");

        HttpStatusCode[] answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => AcceptAsync(NewClient(Phone), link.Secret, $"{KimsPassword} {i}")));

        answers.Should().ContainSingle(s => s == HttpStatusCode.NoContent);
        (await CountEnvelopesAsync("Kim")).Should().Be(1);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(1, false)]
    public async Task Invitation_EndsAfterSevenDays(int minutes, bool expected)
    {
        Link link = await InviteAsync("Kim");
        _clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromMinutes(minutes));
        HttpClient phone = NewClient(Phone);

        (await OpenAsync(phone, link.Secret) is not null).Should().Be(expected);
        (await AcceptAsync(phone, link.Secret, KimsPassword)).Should().Be(expected ? HttpStatusCode.NoContent : HttpStatusCode.NotFound);

        await _alex.EnsureSignedInAsync();
        (await FindAsync("Kim")).HasPassword.Should().Be(expected);
        (await FindAsync("Kim")).InvitedUntil.Should().BeNull();
    }

    [Fact]
    public async Task Invitation_ANewLinkEndsOnlyTheOldOneOfThatPerson()
    {
        Link kim = await InviteAsync("Kim");
        Link robin = await InviteAsync("Robin");
        Link again = await InviteAgainAsync(kim.Id);
        HttpClient phone = NewClient(Phone);

        (await OpenAsync(phone, kim.Secret)).Should().BeNull();
        (await OpenAsync(phone, again.Secret))!.User.Should().Be("Kim");
        (await OpenAsync(phone, robin.Secret))!.User.Should().Be("Robin");
        (await OpenAsync(phone, InvitationSecret.Create().ToString())).Should().BeNull();
        (await OpenAsync(phone, "x")).Should().BeNull();
    }

    // "Hier festlegen": the new person types a password at the computer of the one who invites.
    [Fact]
    public async Task Invitation_WhereSomebodyIsSignedIn_ChangesNothingForThatPerson()
    {
        Link link = await InviteAsync("Kim");

        (await AcceptAsync(_alex, link.Secret, KimsPassword)).Should().Be(HttpStatusCode.NoContent);

        (await ViewAsync(_alex)).User.Should().Be("Alex");
        (await SignInAsync(NewClient(Phone), "Kim", KimsPassword)).Should().Be(HttpStatusCode.NoContent);
    }

    [Theory]
    [InlineData(" aLEX ", "Results", HttpStatusCode.Conflict)]
    [InlineData(" ", "Results", HttpStatusCode.BadRequest)]
    [InlineData(null, "Results", HttpStatusCode.BadRequest)]
    [InlineData("Kim", null, HttpStatusCode.BadRequest)]
    [InlineData("Kim", "Future", HttpStatusCode.BadRequest)]
    public async Task Invite_WithoutAFreeNameOrATask_IsRefused(string? name, string? task, HttpStatusCode expected)
    {
        using HttpResponseMessage response = await _alex.PostAsJsonAsync("/api/users", new { name, tasks = task is null ? [] : new[] { task } }, Token);

        response.StatusCode.Should().Be(expected);
        (await ListAsync()).Users.Should().ContainSingle();
    }

    [Fact]
    public async Task List_ShowsWhoCanSignIn()
    {
        Link kim = await InviteAsync("Kim", "Registration", "Results");
        Link robin = await InviteAsync("Robin", "Administration");
        await AcceptAsync(NewClient(Phone), robin.Secret, KimsPassword);

        Rows list = await ListAsync();

        long now = _clock.GetUtcNow().ToUnixTimeMilliseconds();
        list.Tasks.Should().Equal("Registration", "Results", "Administration");
        Row[] expected =
        [
            new(list.Users[0].Id, "Alex", ["Administration"], now, true, null, true, true),
            new(kim.Id, "Kim", ["Registration", "Results"], null, false, now + (7 * 24 * 3_600_000L), false, false),
            new(robin.Id, "Robin", ["Administration"], now, true, null, false, true),
        ];
        list.Users.Should().BeEquivalentTo(expected, o => o.WithStrictOrdering());
    }

    // Somebody who has not accepted yet cannot sign in, so the shared sign-in at the laptop stays as it is.
    [Fact]
    public async Task SignIn_AsksForTheNameOnlyOnceTheInvitedPersonHasAPassword()
    {
        Link link = await InviteAsync("Kim");
        HttpClient visitor = NewClient();
        (await ViewAsync(visitor)).AsksForName.Should().BeFalse();
        (await SignInAsync(visitor, null, SignInClient.Password)).Should().Be(HttpStatusCode.NoContent);

        await AcceptAsync(NewClient(Phone), link.Secret, KimsPassword);

        (await ViewAsync(NewClient())).AsksForName.Should().BeTrue();
        (await SignInAsync(NewClient(), null, SignInClient.Password)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Remove_EndsTheAccessAtOnce()
    {
        HttpClient kim = await AddAsync("Kim", "Results");
        HttpClient robin = await AddAsync("Robin", "Results");
        Link link = await InviteAgainAsync((await FindAsync("Kim")).Id);

        (await RemoveAsync(_alex, "Kim")).Should().Be(HttpStatusCode.NoContent);

        (await ViewAsync(kim)).State.Should().Be("Locked", "the browser stays known");
        (await SignInAsync(kim, "Kim", KimsPassword)).Should().Be(HttpStatusCode.Unauthorized);
        (await OpenAsync(kim, link.Secret)).Should().BeNull();
        (await ViewAsync(robin)).State.Should().Be("SignedIn");
        (await ViewAsync(_alex)).State.Should().Be("SignedIn");
        (await ListAsync()).Users.Select(u => u.Name).Should().Equal("Alex", "Robin");
        (await CountEnvelopesAsync(null)).Should().Be(2);
    }

    // Whoever ran the club may have kept a link that was meant for somebody else, or made one just before leaving.
    [Theory]
    [InlineData("remove", false)]
    [InlineData("change", false)]
    [InlineData("rename", true)]
    public async Task Administrator_WhoLeaves_LeavesNoOpenLinkBehind(string what, bool stays)
    {
        HttpClient kim = await AddAsync("Kim", "Administration");
        using HttpResponseMessage made = await kim.PostAsJsonAsync("/api/users", new UserRequest("Mika", ["Administration"]), Token);
        Link link = (await made.Content.ReadFromJsonAsync<Link>(Token))!;

        (what switch
        {
            "remove" => await RemoveAsync(_alex, "Kim"),
            "change" => await ChangeAsync(_alex, "Kim", "Kim", "Results"),
            _ => await ChangeAsync(_alex, "Kim", "Kim M.", "Administration"),
        }).Should().Be(HttpStatusCode.NoContent);

        (await AcceptAsync(NewClient(Phone), link.Secret, NewPassword)).Should().Be(stays ? HttpStatusCode.NoContent : HttpStatusCode.NotFound);
        (await FindAsync("Mika")).HasPassword.Should().Be(stays);
        (await FindAsync("Alex")).HasPassword.Should().BeTrue();
    }

    [Theory]
    [InlineData("remove")]
    [InlineData("change")]
    public async Task Invitation_StaysIfSomebodyWithoutTheRightLeaves(string what)
    {
        await AddAsync("Kim", "Results");
        Link link = await InviteAsync("Mika");

        await (what == "remove" ? RemoveAsync(_alex, "Kim") : ChangeAsync(_alex, "Kim", "Kim", "Registration"));

        (await AcceptAsync(NewClient(Phone), link.Secret, NewPassword)).Should().Be(HttpStatusCode.NoContent);
    }

    // Whoever has never been in cannot have seen a link, for example because the wrong task was ticked at first.
    [Theory]
    [InlineData("remove")]
    [InlineData("change")]
    public async Task Invitation_StaysIfSomebodyWhoWasOnlyInvitedLosesTheRight(string what)
    {
        Link kim = await InviteAsync("Kim", "Administration");
        Link mika = await InviteAsync("Mika");
        string shown = await ShowRecoveryKeyAsync(_alex);

        await (what == "remove" ? RemoveAsync(_alex, "Kim") : ChangeAsync(_alex, "Kim", "Kim", "Registration"));

        (await AcceptAsync(NewClient(Phone), mika.Secret, NewPassword)).Should().Be(HttpStatusCode.NoContent);
        (await AcceptAsync(NewClient(Phone), kim.Secret, NewPassword)).Should().Be(what == "remove" ? HttpStatusCode.NotFound : HttpStatusCode.NoContent);
        (await ConfirmRecoveryKeyAsync(shown)).Should().Be(HttpStatusCode.NoContent);
    }

    // Two people have the same sheet in front of them. Calling it worthless would make one of them throw the valid key away.
    [Fact]
    public async Task RecoveryKey_ConfirmedTwiceAtOnce_CountsForBoth()
    {
        string key = await ShowRecoveryKeyAsync(_alex);
        Task<HttpStatusCode> first, second;
        await Accounts.ChangeLock.WaitAsync(Token);
        try
        {
            (first, second) = (ConfirmRecoveryKeyAsync(key), ConfirmRecoveryKeyAsync(key));
            // Both have compared the key by then.
            await Task.Delay(TimeSpan.FromMilliseconds(300), Token);
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }

        (await Task.WhenAll(first, second)).Should().Equal(HttpStatusCode.NoContent, HttpStatusCode.NoContent);
        (await PostRecoveryAsync(NewClient(Phone), key)).Status.Should().Be(HttpStatusCode.OK);
    }

    // Showing one waits for the change that removes the person. Otherwise it could come right after the old one was dropped.
    [Fact]
    public async Task RecoveryKey_ShownWhileThePersonIsRemoved_IsRefused()
    {
        HttpClient kim = await AddAsync("Kim", "Administration");
        Guid id = (await FindAsync("Kim")).Id;
        Task<HttpResponseMessage> showing;
        await Accounts.ChangeLock.WaitAsync(Token);
        try
        {
            showing = kim.PostAsync(new Uri("/api/recovery-key", UriKind.Relative), null, Token);
            await Task.Delay(TimeSpan.FromMilliseconds(300), Token);
            _server.Services.GetRequiredService<Sessions>().EndUser(id);
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }

        using HttpResponseMessage answer = await showing;
        answer.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // It opens nothing yet, but somebody else could print and confirm the same one later.
    [Theory]
    [InlineData("remove")]
    [InlineData("change")]
    public async Task RecoveryKey_ThatAPersonWhoLeavesHasSeen_IsNotUsed(string what)
    {
        HttpClient kim = await AddAsync("Kim", "Administration");
        string seen = await ShowRecoveryKeyAsync(kim);

        await (what == "remove" ? RemoveAsync(_alex, "Kim") : ChangeAsync(_alex, "Kim", "Kim", "Results"));

        (await ConfirmRecoveryKeyAsync(seen)).Should().Be(HttpStatusCode.Conflict, "the page of Alex shows it still");
        (await ShowRecoveryKeyAsync(_alex)).Should().NotBe(seen);
    }

    [Fact]
    public async Task RecoveryKey_InUse_StaysUntilAnotherOneIsConfirmed()
    {
        await AddAsync("Kim", "Administration");
        string old = await PrintRecoveryKeyAsync();
        await RemoveAsync(_alex, "Kim");
        (await PostRecoveryAsync(NewClient(Phone), old)).Status.Should().Be(HttpStatusCode.OK, "the club would have none otherwise");

        string next = await PrintRecoveryKeyAsync();

        (await PostRecoveryAsync(NewClient(Phone), old)).Reason.Should().Be("Outdated");
        (await PostRecoveryAsync(NewClient(Phone), next)).Status.Should().Be(HttpStatusCode.OK);
    }

    // Confirming waits for the change that removes the person, so the key is compared again afterwards.
    [Fact]
    public async Task RecoveryKey_ConfirmedWhileThePersonIsRemoved_IsNotUsed()
    {
        string seen = await ShowRecoveryKeyAsync(_alex);
        Task<HttpStatusCode> confirming;
        await Accounts.ChangeLock.WaitAsync(Token);
        try
        {
            confirming = ConfirmRecoveryKeyAsync(seen);
            // The request has compared the key by then, as the first check of all.
            await Task.Delay(TimeSpan.FromMilliseconds(300), Token);
            Sessions sessions = _server.Services.GetRequiredService<Sessions>();
            using IServiceScope scope = _server.Services.CreateScope();
            sessions.ForgetRecoveryKey((await scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>().Clubs.SingleAsync(Token)).Id);
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }

        (await confirming).Should().Be(HttpStatusCode.Conflict);
        (await PostRecoveryAsync(NewClient(Phone), seen)).Reason.Should().Be("Outdated");
    }

    // A private tablet of that person would otherwise still show the times and the code for connecting phones. A tablet of the
    // club, where others sign in as well, has to go on taking times.
    [Fact]
    public async Task Remove_ForgetsTheBrowsersOnlyThatPersonHasUsed()
    {
        await AddAsync("Kim", "Results");
        await AddAsync("Robin", "Results");
        HttpClient own = NewClient(Phone), shared = NewClient(Phone), robins = NewClient(Phone);
        foreach ((HttpClient client, string name) in new[] { (own, "Kim"), (own, "Kim"), (shared, "Robin"), (shared, "Kim"), (shared, "Kim"), (robins, "Robin") })
        {
            (await SignInAsync(client, name, KimsPassword)).Should().Be(HttpStatusCode.NoContent);
        }

        (await RemoveAsync(_alex, "Kim")).Should().Be(HttpStatusCode.NoContent);

        (await ViewAsync(own)).State.Should().Be("SignedOut");
        (await own.GetAsync(new Uri("/api/timing/join-code", UriKind.Relative), Token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ViewAsync(shared)).State.Should().Be("Locked");
        (await ViewAsync(robins)).State.Should().Be("SignedIn");

        // Nobody who belongs to the club has ever used it now.
        (await RemoveAsync(_alex, "Robin")).Should().Be(HttpStatusCode.NoContent);
        (await ViewAsync(shared)).State.Should().Be("SignedOut");
    }

    // Both delete the same row, and removing a person must not fail because of that.
    [Fact]
    public async Task SignOut_WaitsForChangesToUsers()
    {
        HttpClient phone = NewClient(Phone);
        await phone.SignInAsync();
        Task<HttpResponseMessage> signingOut;
        await Accounts.ChangeLock.WaitAsync(Token);
        try
        {
            signingOut = phone.DeleteAsync(new Uri("/api/known-browser", UriKind.Relative), Token);
            (await Task.WhenAny(signingOut, Task.Delay(500, Token))).Should().NotBeSameAs(signingOut);
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }

        (await signingOut).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ViewAsync(phone)).State.Should().Be("SignedOut");
    }

    // Whoever signs out on a borrowed tablet and closes the page at once has to be forgotten there as well.
    [Fact]
    public async Task SignOut_PageClosedWhileWaiting_StillForgetsTheBrowser()
    {
        HttpClient phone = NewClient(Phone);
        await phone.SignInAsync();
        using CancellationTokenSource page = CancellationTokenSource.CreateLinkedTokenSource(Token);
        Task<HttpResponseMessage> signingOut;
        await Accounts.ChangeLock.WaitAsync(Token);
        try
        {
            signingOut = phone.DeleteAsync(new Uri("/api/known-browser", UriKind.Relative), page.Token);
            await Task.Delay(500, Token);
            await page.CancelAsync();
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }

        // The test server finishes the request before it reports the end, whatever that is.
        await Task.WhenAny(signingOut).WaitAsync(TimeSpan.FromSeconds(10), Token);
        (await ViewAsync(phone)).State.Should().Be("SignedOut");
    }

    // The right was checked before the request had to wait for another change, and that change can take it away.
    [Theory]
    [InlineData("change")]
    [InlineData("remove")]
    public async Task Manage_NeedsTheRightAlsoAfterWaiting(string what)
    {
        await AddAsync("Kim", "Administration");
        Link robin = await InviteAsync("Robin");
        using IServiceScope scope = _server.Services.CreateScope();
        ClubUsers users = scope.ServiceProvider.GetRequiredService<ClubUsers>();
        Accounts accounts = scope.ServiceProvider.GetRequiredService<Accounts>();
        (Club club, User user, DataKey key, Guid envelopeId, DateTimeOffset _) = (await accounts.SignInAsync("Kim", KimsPassword, Token))!.Value;
        DefaultHttpContext http = new();
        await SignInEndpoints.StartAsync(http, accounts, scope.ServiceProvider.GetRequiredService<Sessions>(), club, user, key, envelopeId);
        Session session = FindSession(http)!;
        await (what == "change" ? ChangeAsync(_alex, "Kim", "Kim", "Results") : RemoveAsync(_alex, "Kim"));

        (await users.ChangeAsync(session, user.Id, "Kim", [ClubTasks.Administration], Token)).Should().Be(UserProblem.NotAllowed);
        (await users.RemoveAsync(session, robin.Id, Token)).Should().Be(UserProblem.NotAllowed);
        (await users.InviteAsync(session, "Mika", [ClubTasks.Results], Token)).Should().Be(((InvitationView?)null, (UserProblem?)UserProblem.NotAllowed));
        (await users.InviteAgainAsync(session, robin.Id, Token)).Should().Be(((InvitationView?)null, (UserProblem?)UserProblem.NotAllowed));
        Sessions sessions = scope.ServiceProvider.GetRequiredService<Sessions>();
        (await accounts.SaveRecoveryKeyAsync(sessions, session, RecoveryKey.Create(), Token)).Should().BeFalse();
    }

    // Checking the password takes a moment. What happens to the person in that moment has to count.
    [Theory]
    [InlineData("change", true)]
    [InlineData("password", false)]
    [InlineData("remove", false)]
    public async Task SignIn_CountsWhatHappensWhileThePasswordIsChecked(string what, bool starts)
    {
        await AddAsync("Kim", "Administration");
        using IServiceScope scope = _server.Services.CreateScope();
        Accounts accounts = scope.ServiceProvider.GetRequiredService<Accounts>();
        Sessions sessions = scope.ServiceProvider.GetRequiredService<Sessions>();
        (Club club, User user, DataKey key, Guid envelopeId, DateTimeOffset _) = (await accounts.SignInAsync("Kim", KimsPassword, Token))!.Value;

        switch (what)
        {
            case "change":
                await ChangeAsync(_alex, "Kim", "Kim M.", "Results");
                break;
            case "password":
                await AcceptAsync(NewClient(Phone), (await InviteAgainAsync(user.Id)).Secret, NewPassword);
                break;
            default:
                await RemoveAsync(_alex, "Kim");
                break;
        }

        DefaultHttpContext http = new();
        (await SignInEndpoints.StartAsync(http, accounts, sessions, club, user, key, envelopeId)).Should().Be(starts);

        string cookies = http.Response.Headers.SetCookie.ToString();
        if (starts)
        {
            Session? session = FindSession(http);
            session!.UserName.Should().Be("Kim M.");
            session.Rights.Should().NotContain(Right.ManageUsers);
        }
        else
        {
            cookies.Should().BeEmpty();
            key.Invoking(k => k.CopyBytes()).Should().Throw<ObjectDisposedException>("nobody uses the key any more");
        }
    }

    // Somebody who knows the old password must not win against the link that replaces it.
    [Fact]
    public async Task ChangePassword_ManyAtOnce_CountsOnce()
    {
        List<HttpClient> clients = Enumerable.Range(0, 5).Select(_ => NewClient()).ToList();
        foreach (HttpClient client in clients)
        {
            await client.SignInAsync();
        }

        (HttpStatusCode Status, string? Reason)[] answers = await Task.WhenAll(clients.Select((c, i) => PutPasswordAsync(c, SignInClient.Password, $"{NewPassword} {i}")));

        answers.Should().ContainSingle(a => a.Status == HttpStatusCode.NoContent);
        int winner = Array.FindIndex(answers, a => a.Status == HttpStatusCode.NoContent);
        (await SignInAsync(NewClient(), "Alex", $"{NewPassword} {winner}")).Should().Be(HttpStatusCode.NoContent);
    }

    // Without anybody who runs the club, nobody could ever invite somebody again.
    [Fact]
    public async Task LastAdministrator_Stays()
    {
        await AddAsync("Kim", "Results");
        Link robin = await InviteAsync("Robin", "Administration");

        (await RemoveAsync(_alex, "Alex")).Should().Be(HttpStatusCode.Conflict, "Robin cannot sign in yet");
        (await ChangeAsync(_alex, "Alex", "Alex", "Results")).Should().Be(HttpStatusCode.Conflict);
        (await RemoveAsync(_alex, "Kim")).Should().Be(HttpStatusCode.NoContent);
        await AcceptAsync(NewClient(Phone), robin.Secret, KimsPassword);
        (await ChangeAsync(_alex, "Alex", "Alex", "Results")).Should().Be(HttpStatusCode.NoContent);

        (await ViewAsync(_alex)).Rights.Should().NotContain("ManageUsers");
    }

    [Fact]
    public async Task LastAdministrator_Stays_AlsoIfTwoRemoveEachOther()
    {
        HttpClient kim = await AddAsync("Kim", "Administration");
        (Guid alexId, Guid kimId) = ((await FindAsync("Alex")).Id, (await FindAsync("Kim")).Id);

        await Task.WhenAll(
            _alex.DeleteAsync(new Uri($"/api/users/{kimId}", UriKind.Relative), Token),
            kim.DeleteAsync(new Uri($"/api/users/{alexId}", UriKind.Relative), Token));

        using IServiceScope scope = _server.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>().Users.IgnoreQueryFilters().CountAsync(Token)).Should().Be(1);
    }

    [Fact]
    public async Task Change_CountsForOpenPagesAtOnce()
    {
        HttpClient kim = await AddAsync("Kim", "Results");
        HttpClient robin = await AddAsync("Robin", "Results");

        (await ChangeAsync(_alex, "Kim", "Kim M.", "Administration", "Registration")).Should().Be(HttpStatusCode.NoContent);

        (await ViewAsync(kim)).Should().BeEquivalentTo(new View(
            "SignedIn", "Kim M.", ["Administration", "Registration"], ["ManageDevices", "SeeBackups", "ManageBackups", "ManageUsers", "SeeEvents", "ManageEvents", "SeeRegistrations", "ManageRegistrations", "ManageTimes", "ManageRunners", "DeleteRunners", "ExportRunners", "ManageTeams", "ManageClub", "ManageCertificates", "ManageAgeClasses"], true, false));
        (await ViewAsync(robin)).Should().BeEquivalentTo(new View("SignedIn", "Robin", ["Results"], ["ManageDevices", "SeeBackups", "SeeEvents", "SeeRegistrations", "ManageTimes"], false, false));
        (await SignInAsync(NewClient(), "kim m.", KimsPassword)).Should().Be(HttpStatusCode.NoContent);
        (await ChangeAsync(_alex, "Kim M.", "ROBIN", "Results")).Should().Be(HttpStatusCode.Conflict);
        (await ChangeAsync(_alex, "Kim M.", "Kim")).Should().Be(HttpStatusCode.BadRequest);
    }

    // This version cannot show such a task, so nobody has decided to take it away.
    [Fact]
    public async Task Change_KeepsATaskFromANewerVersion()
    {
        await _server.Services.AddUserAsync("Kim", KimsPassword, ["Future", "Results"]);

        (await ChangeAsync(_alex, "Kim", "Kim", "Registration")).Should().Be(HttpStatusCode.NoContent);

        (await FindAsync("Kim")).Tasks.Should().Equal("Registration", "Future");
    }

    [Fact]
    public async Task User_WhoIsGone_IsNotFound()
    {
        Guid id = Guid.CreateVersion7();

        (await _alex.DeleteAsync(new Uri($"/api/users/{id}", UriKind.Relative), Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _alex.PutAsJsonAsync($"/api/users/{id}", new UserRequest("Kim", ["Results"]), Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _alex.PostAsync(new Uri($"/api/users/{id}/invitation", UriKind.Relative), null, Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // The person may find the old password after all, so it works until the link is used.
    [Fact]
    public async Task ForgottenPassword_IsReplacedWithALink()
    {
        HttpClient kim = await AddAsync("Kim", "Results");
        Link link = await InviteAgainAsync((await FindAsync("Kim")).Id);
        (await SignInAsync(NewClient(), "Kim", KimsPassword)).Should().Be(HttpStatusCode.NoContent);
        HttpClient phone = NewClient(Phone);

        (await AcceptAsync(phone, link.Secret, NewPassword)).Should().Be(HttpStatusCode.NoContent);

        (await ViewAsync(phone)).User.Should().Be("Kim");
        (await ViewAsync(kim)).State.Should().Be("Locked");
        (await SignInAsync(NewClient(), "Kim", KimsPassword)).Should().Be(HttpStatusCode.Unauthorized);
        (await SignInAsync(NewClient(), "Kim", NewPassword)).Should().Be(HttpStatusCode.NoContent);
        (await ViewAsync(_alex)).State.Should().Be("SignedIn");
    }

    [Fact]
    public async Task ChangePassword_NeedsTheOldOne()
    {
        (await PutPasswordAsync(_alex, KimsPassword, NewPassword)).Should().Be((HttpStatusCode.UnprocessableEntity, "WrongPassword"));
        (await PutPasswordAsync(_alex, null, NewPassword)).Should().Be((HttpStatusCode.UnprocessableEntity, "WrongPassword"));
        (await PutPasswordAsync(NewClient(), SignInClient.Password, NewPassword)).Status.Should().Be(HttpStatusCode.Unauthorized);

        (await SignInAsync(NewClient(), "Alex", SignInClient.Password)).Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ChangePassword_EndsTheOtherSessionsOfThatPerson()
    {
        HttpClient kim = await AddAsync("Kim", "Results");
        HttpClient elsewhere = NewClient();
        await elsewhere.SignInAsync();
        string key = await KeyOfAsync("Alex", SignInClient.Password);

        (await PutPasswordAsync(_alex, SignInClient.Password, NewPassword)).Status.Should().Be(HttpStatusCode.NoContent);

        (await ViewAsync(_alex)).State.Should().Be("SignedIn");
        (await ViewAsync(elsewhere)).State.Should().Be("Locked");
        (await ViewAsync(kim)).State.Should().Be("SignedIn");
        (await SignInAsync(NewClient(), "Alex", SignInClient.Password)).Should().Be(HttpStatusCode.Unauthorized);
        (await KeyOfAsync("Alex", NewPassword)).Should().Be(key);
    }

    [Theory]
    [InlineData("kurz123", "TooShort")]
    [InlineData("Password1", "Common")]
    [InlineData("SV Musterdorf", "Common")]
    public async Task WeakPassword_IsRefusedOnEveryWay(string password, string reason)
    {
        Link link = await InviteAsync("Kim");
        string recoveryKey = await PrintRecoveryKeyAsync();
        HttpClient visitor = NewClient(Phone);
        (HttpStatusCode UnprocessableEntity, string reason) expected = (HttpStatusCode.UnprocessableEntity, reason);

        (await PutPasswordAsync(_alex, SignInClient.Password, password)).Should().Be(expected);
        (await PutAsync(visitor, "/api/invitation", new { link.Secret, password })).Should().Be(expected);
        (await PutAsync(visitor, "/api/recovery", new { key = recoveryKey, userId = (await FindAsync("Alex")).Id, password })).Should().Be(expected);

        (await OpenAsync(visitor, link.Secret)).Should().NotBeNull("the link is still good");
        (await PostRecoveryAsync(visitor, recoveryKey)).Status.Should().Be(HttpStatusCode.OK, "the key is still good");
    }

    [Fact]
    public async Task RecoveryKey_OpensTheClubAgain()
    {
        await AddAsync("Kim", "Results");
        await AddAsync("Robin", "Administration");
        string recoveryKey = await PrintRecoveryKeyAsync();
        string key = await KeyOfAsync("Alex", SignInClient.Password);
        HttpClient visitor = NewClient(Phone);

        (HttpStatusCode _, List<Administrator>? administrators, string? _) = await PostRecoveryAsync(visitor, recoveryKey.ToLowerInvariant().Replace('-', ' '));
        administrators!.Select(a => a.Name).Should().Equal("Alex", "Robin");
        (await PutAsync(visitor, "/api/recovery", new { key = recoveryKey, userId = administrators![0].Id, password = NewPassword })).Status
            .Should().Be(HttpStatusCode.NoContent);

        (await ViewAsync(visitor)).Should().BeEquivalentTo(new { State = "SignedIn", User = "Alex", NeedsRecoveryKey = true });
        (await ViewAsync(_alex)).State.Should().Be("Locked");
        (await SignInAsync(NewClient(), "Robin", KimsPassword)).Should().Be(HttpStatusCode.NoContent);
        (await KeyOfAsync("Alex", NewPassword)).Should().Be(key);
        // The sheet has been out of its envelope, so it is replaced.
        (await PostRecoveryAsync(visitor, recoveryKey)).Reason.Should().Be("Outdated");
    }

    [Fact]
    public async Task RecoveryKey_ThatDoesNotFit_IsRefused()
    {
        await AddAsync("Kim", "Results");
        string recoveryKey = await PrintRecoveryKeyAsync();
        HttpClient visitor = NewClient(Phone);
        string mistyped = (recoveryKey[0] == '7' ? '8' : '7') + recoveryKey[1..];

        (await PostRecoveryAsync(visitor, mistyped)).Reason.Should().Be("Mistyped");
        (await PostRecoveryAsync(visitor, null)).Reason.Should().Be("Mistyped");
        (await PostRecoveryAsync(visitor, RecoveryKey.Create().ToString())).Reason.Should().Be("Outdated");
        (await PutAsync(visitor, "/api/recovery", new { key = RecoveryKey.Create().ToString(), userId = (await FindAsync("Alex")).Id, password = NewPassword }))
            .Should().Be((HttpStatusCode.UnprocessableEntity, "Outdated"));
        (await PutAsync(visitor, "/api/recovery", new { key = recoveryKey, userId = (await FindAsync("Kim")).Id, password = NewPassword })).Status
            .Should().Be(HttpStatusCode.NotFound, "Kim does not run the club");

        (await SignInAsync(NewClient(), "Alex", SignInClient.Password)).Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Secrets_AppearNeitherInDatabaseNorInLog()
    {
        Link link = await InviteAsync("Kim");
        Link again = await InviteAgainAsync(link.Id);
        await AcceptAsync(NewClient(Phone), again.Secret, KimsPassword);
        await PutPasswordAsync(_alex, SignInClient.Password, NewPassword);

        using IServiceScope scope = _server.Services.CreateScope();
        string rows = System.Text.Json.JsonSerializer.Serialize(
            await scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>().KeyEnvelopes.IgnoreQueryFilters().ToListAsync(Token));
        string[] secrets = [link.Secret, again.Secret, KimsPassword, NewPassword];
        rows.Should().NotContainAny(secrets);
        _factory.ReadLog().Should().Contain($"User \"{link.Id}\" has a new password").And.NotContainAny(secrets).And.NotContain("Kim");
    }

    /// <summary>The session whose cookie an answer sets.</summary>
    private Session? FindSession(HttpContext http)
    {
        (string cookies, string name) = (http.Response.Headers.SetCookie.ToString(), SignInCookies.Session + "=");
        return _server.Services.GetRequiredService<Sessions>()
            .Find(cookies[(cookies.IndexOf(name, StringComparison.Ordinal) + name.Length)..].Split(';')[0]);
    }

    private HttpClient NewClient(string? address = null)
    {
        HttpClient client = _server.CreateClient();
        _clients.Add(client);
        return address is null ? client : client.From(address);
    }

    /// <summary>Invites a person, who accepts at once.</summary>
    private async Task<HttpClient> AddAsync(string name, params string[] tasks)
    {
        HttpClient client = NewClient();
        Link link = await InviteAsync(name, tasks);
        (await AcceptAsync(client, link.Secret, KimsPassword)).Should().Be(HttpStatusCode.NoContent);
        return client;
    }

    private async Task<Link> InviteAsync(string name, params string[] tasks)
    {
        using HttpResponseMessage response = await _alex.PostAsJsonAsync("/api/users", new { name, tasks = tasks is [] ? ["Results"] : tasks }, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<Link>(Token))!;
    }

    private async Task<Link> InviteAgainAsync(Guid id)
    {
        using HttpResponseMessage response = await _alex.PostAsync(new Uri($"/api/users/{id}/invitation", UriKind.Relative), null, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<Link>(Token))!;
    }

    private static async Task<Invited?> OpenAsync(HttpClient client, string secret)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/invitation", new { secret }, Token);
        return response.StatusCode == HttpStatusCode.NotFound ? null : await response.Content.ReadFromJsonAsync<Invited>(Token);
    }

    private static async Task<HttpStatusCode> AcceptAsync(HttpClient client, string secret, string password) =>
        (await PutAsync(client, "/api/invitation", new { secret, password })).Status;

    private static Task<(HttpStatusCode Status, string? Reason)> PutPasswordAsync(HttpClient client, string? current, string password) =>
        PutAsync(client, "/api/password", new { current, password });

    private static async Task<(HttpStatusCode Status, string? Reason)> PutAsync(HttpClient client, string path, object body)
    {
        using HttpResponseMessage response = await client.PutAsJsonAsync(path, body, Token);
        return (response.StatusCode, await ReadReasonAsync(response));
    }

    private static async Task<(HttpStatusCode Status, List<Administrator>? Administrators, string? Reason)> PostRecoveryAsync(HttpClient client, string? key)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/recovery", new { key }, Token);
        return (response.StatusCode, response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<List<Administrator>>(Token) : null, await ReadReasonAsync(response));
    }

    private static async Task<string?> ReadReasonAsync(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.UnprocessableEntity ? (await response.Content.ReadFromJsonAsync<Refusal>(Token))!.Reason : null;

    private static async Task<HttpStatusCode> SignInAsync(HttpClient client, string? user, string password)
    {
        using HttpResponseMessage response = await client.PostSignInAsync(user, password);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> RemoveAsync(HttpClient client, string name)
    {
        using HttpResponseMessage response = await client.DeleteAsync(new Uri($"/api/users/{(await FindAsync(name)).Id}", UriKind.Relative), Token);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> ChangeAsync(HttpClient client, string who, string name, params string[] tasks)
    {
        using HttpResponseMessage response = await client.PutAsJsonAsync($"/api/users/{(await FindAsync(who)).Id}", new { name, tasks }, Token);
        return response.StatusCode;
    }

    private async Task<string> PrintRecoveryKeyAsync()
    {
        string key = await ShowRecoveryKeyAsync(_alex);
        (await ConfirmRecoveryKeyAsync(key)).Should().Be(HttpStatusCode.NoContent);
        return key;
    }

    private static async Task<string> ShowRecoveryKeyAsync(HttpClient client)
    {
        using HttpResponseMessage shown = await client.PostAsync(new Uri("/api/recovery-key", UriKind.Relative), null, Token);
        return (await shown.Content.ReadFromJsonAsync<RecoveryKeyView>(Token))!.Key;
    }

    private async Task<HttpStatusCode> ConfirmRecoveryKeyAsync(string key)
    {
        using HttpResponseMessage confirmed = await _alex.PutAsJsonAsync("/api/recovery-key", new { key, lastCharacters = key.Replace("-", "", StringComparison.Ordinal)[^5..] }, Token);
        return confirmed.StatusCode;
    }

    private async Task<Rows> ListAsync() => (await _alex.GetFromJsonAsync<Rows>("/api/users", Token))!;

    private async Task<Row> FindAsync(string name) => (await ListAsync()).Users.Single(u => u.Name == name);

    private static async Task<View> ViewAsync(HttpClient client) => (await client.GetFromJsonAsync<View>("/api/session", Token))!;

    /// <summary>Counts the ways to open the data key, except the recovery key.</summary>
    private async Task<int> CountEnvelopesAsync(string? name)
    {
        Guid? holder = name is null ? (Guid?)null : (await FindAsync(name)).Id;
        using IServiceScope scope = _server.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>().KeyEnvelopes.IgnoreQueryFilters()
            .CountAsync(e => e.Kind != EnvelopeKind.Recovery && (holder == null || e.HolderId == holder), Token);
    }

    /// <summary>The data key a password opens, as text.</summary>
    private async Task<string> KeyOfAsync(string name, string password)
    {
        using IServiceScope scope = _server.Services.CreateScope();
        RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
        User user = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Name == name, Token);
        KeyEnvelope envelope = await db.KeyEnvelopes.IgnoreQueryFilters().SingleAsync(e => e.HolderId == user.Id && e.Kind == EnvelopeKind.Password, Token);
        using DataKey? key = await scope.ServiceProvider.GetRequiredService<KeyEnvelopes>().OpenAsync(envelope.Data, new(user.ClubId, user.Id), password, Token);
        return Convert.ToHexString(key!.CopyBytes());
    }
}

/// <summary>Runs the tests on SQLite, the database for a single computer.</summary>
public sealed class SqliteUsersTests : UsersTests
{
    /// <inheritdoc />
    protected override Task<ServerFactory> CreateServerAsync() => Task.FromResult(new ServerFactory());
}

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresUsersTests(PostgresServer postgres) : UsersTests
{
    /// <inheritdoc />
    protected override async Task<ServerFactory> CreateServerAsync() => new(settings: new Dictionary<string, string>
    {
        [DatabaseSetup.TypeKey] = DatabaseSetup.Postgres,
        [DatabaseSetup.ConnectionKey] = await postgres.CreatePreparedDatabaseAsync(),
    });
}
