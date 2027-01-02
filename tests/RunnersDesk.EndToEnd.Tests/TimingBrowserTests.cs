using System.Collections.Specialized;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace RunnersDesk.EndToEnd.Tests;

/// <summary>
/// The six cases of Spec 2, tested as described in Spec 6.7, in a real Chromium against the real server: a phone
/// records times offline and hands them to the server without loss and without duplicates. Each test gets its own
/// data directory, its own server and fresh browser storage, so the tests do not influence each other.
/// </summary>
public sealed partial class TimingBrowserTests(BrowserFixture browser) : IClassFixture<BrowserFixture>, IAsyncLifetime
{
    private readonly List<IAsyncDisposable> _cleanup = [];
    private readonly List<string> _directories = [];

    /// <inheritdoc />
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>Closes contexts and servers (in reverse order of creation) and removes the data directories.</summary>
    public async ValueTask DisposeAsync()
    {
        List<Exception> errors = new();
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            // One failing dispose must not leave the remaining servers and contexts running.
            try
            {
                await _cleanup[i].DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception e)
            {
                errors.Add(e);
            }
        }

        foreach (string directory in _directories)
        {
            TryDelete(directory);
        }

        if (errors.Count > 0)
        {
            throw new AggregateException("Cleanup of the test failed.", errors);
        }
    }

    /// <summary>Starts a server on a fresh data directory.</summary>
    /// <param name="settings">Further settings, as an operator gives them.</param>
    private async Task<(RunningServer Server, string Directory)> StartServerAsync(IReadOnlyDictionary<string, string>? settings = null)
    {
        string directory = Directory.CreateTempSubdirectory("runnersdesk-e2e-").FullName;
        _directories.Add(directory);
        RunningServer server = await RunningServer.StartAsync(directory, settings: settings);
        _cleanup.Add(server);
        return (server, directory);
    }

    /// <summary>A fresh browser context, that is a phone with empty storage and no service worker.</summary>
    private async Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions? options = null)
    {
        options ??= new();
        // The page follows the language of the browser (ADR 0038); the tests look for the German texts.
        options.Locale ??= "de-DE";
        IBrowserContext context = await browser.Browser.NewContextAsync(options);
        _cleanup.Add(new AsyncAction(() => context.CloseAsync()));
        return context;
    }

    /// <summary>Opens the phone app like the QR code does and waits until it has joined and can start without network (Spec 6.6).</summary>
    private static async Task<IPage> OpenPhoneAsync(IBrowserContext context, RunningServer server)
    {
        IPage page = await context.NewPageAsync();
        await page.GotoAsync(await TimingApi.GetJoinAddressAsync(server));
        await Expect(page.GetByText("Offline-Start bereit")).ToBeVisibleAsync();
        await Expect(page.Locator(".connection")).ToContainTextAsync("Verbunden");
        return page;
    }

    /// <summary>Sets up a club and opens a page on the laptop as somebody who is signed in.</summary>
    /// <param name="server">The running server, still without a club.</param>
    /// <param name="path">The page to open.</param>
    /// <param name="options">Options for the browser.</param>
    /// <param name="prepare">Runs before the page is opened.</param>
    private async Task<IPage> OpenLaptopAsync(
        RunningServer server, string path = "", BrowserNewContextOptions? options = null, Func<IPage, Task>? prepare = null)
    {
        (await TimingApi.SetUpClubAsync(server)).Dispose();
        IBrowserContext context = await NewContextAsync(options);
        // Shares its cookies with the pages.
        IAPIResponse answer = await context.APIRequest.PostAsync(new Uri(server.BaseAddress, "api/session").ToString(), new() { DataObject = new { password = TimingApi.Password } });
        answer.Status.Should().Be(204);
        IPage page = await context.NewPageAsync();
        await (prepare?.Invoke(page) ?? Task.CompletedTask);
        await page.GotoAsync(new Uri(server.BaseAddress, path).ToString());
        return page;
    }

    /// <summary>Opens the menu in the header and chooses an entry.</summary>
    private static async Task ChooseInMenuAsync(IPage page, AriaRole role, string name)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Menü" }).ClickAsync();
        await page.Locator("#menu").GetByRole(role, new() { Name = name }).ClickAsync();
    }

    /// <summary>Opens the menu of the timing page and chooses an entry.</summary>
    private static async Task ChooseOnPhoneAsync(IPage page, string name)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Menü", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = name }).ClickAsync();
    }

    /// <summary>The big "Zeit" button; the exact name keeps it apart from any other text containing the word.</summary>
    private static ILocator TapButton(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = "Zeit", Exact = true });

    // A confirmed time is never sent again on its own. After an older state was restored it is only on the phone, so the
    // phone has to notice; twice the same backup must work as well. The second phone keeps its access meanwhile.
    [Fact]
    public async Task RestoredBackup_PhoneSendsWhatIsMissingAgain()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenPhoneAsync(await NewContextAsync(), server);
        IPage other = await OpenPhoneAsync(await NewContextAsync(), server);
        await TapButton(page).ClickAsync();
        await TapButton(other).ClickAsync();
        await TimingApi.WaitForTapsAsync(server, 2);
        using HttpClient laptop = await TimingApi.SetUpClubAsync(server);
        string backup = await TimingApi.BackUpAsync(laptop);
        await TapButton(page).ClickAsync();
        await TapButton(page).ClickAsync();
        await TimingApi.WaitForTapsAsync(server, 4);
        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(3);

        for (int i = 0; i < 2; i++)
        {
            await TimingApi.RestoreAsync(laptop, backup);
            await TimingApi.SignInAsync(laptop);

            // Nobody touches the phone: its next clock measurement brings the news.
            List<TapRow> taps = (await TimingApi.WaitForTapsAsync(server, 4)).Taps;
            taps.Select(t => (t.DeviceId, t.Seq)).Should().OnlyHaveUniqueItems();
            await Expect(Entries(page, "übertragen")).ToHaveCountAsync(3);
        }

        await TapButton(other).ClickAsync();
        await TimingApi.WaitForTapsAsync(server, 5);
    }

    // The way a volunteer goes, with the dialog and the field for files of a real browser: the state comes back, the time
    // taken since is sent again by the phone, and the changed limits are in the file and still there after a reload.
    [Fact]
    public async Task BackupPage_BacksUpRestoresAndKeepsChangedLimits()
    {
        (RunningServer server, string directory) = await StartServerAsync();
        IPage phone = await OpenPhoneAsync(await NewContextAsync(), server);
        IPage laptop = await OpenLaptopAsync(server);
        await laptop.GetByRole(AriaRole.Link, new() { Name = "Zur Sicherung" }).ClickAsync();
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Jetzt sichern" }).ClickAsync();
        await Expect(Message(laptop, "Gesichert und geprüft.")).ToBeVisibleAsync();
        IDownload download = await laptop.RunAndWaitForDownloadAsync(() =>
            laptop.GetByRole(AriaRole.Link, new() { NameRegex = new("^Sicherung von heute.* herunterladen$") }).First.ClickAsync());
        string file = Path.Combine(directory, download.SuggestedFilename);
        await download.SaveAsAsync(file);
        await TapButton(phone).ClickAsync();
        await TimingApi.WaitForTapsAsync(server, 1);

        await laptop.GetByLabel("Aus Datei …").SetInputFilesAsync(file);
        ILocator dialog = laptop.GetByRole(AriaRole.Dialog, new() { NameRegex = new("wiederherstellen") });
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        await laptop.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        (await TimingApi.GetAsync(server)).Taps.Should().ContainSingle("nothing is restored without a yes");

        await laptop.GetByLabel("Aus Datei …").SetInputFilesAsync(file);
        Task<IResponse> restored = laptop.WaitForResponseAsync(r => r.Url.EndsWith("/api/backups/restore", StringComparison.Ordinal));
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Wiederherstellen" }).ClickAsync();
        (await restored).Status.Should().Be(204);
        // The users of the backup count from now on, so everybody signs in again.
        await Expect(Message(laptop, "ist wiederhergestellt.")).ToBeVisibleAsync();
        await Expect(laptop.Locator(".locked")).ToBeVisibleAsync();
        await TimingApi.WaitForTapsAsync(server, 1);

        await UnlockAsync(laptop);
        await ChooseInMenuAsync(laptop, AriaRole.Link, "Einstellungen");
        await laptop.GetByRole(AriaRole.Link, new() { Name = "Aufbewahrung" }).ClickAsync();
        await laptop.GetByLabel("Aufheben für").FillAsync("45");
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();
        await Expect(Message(laptop, "Gespeichert.")).ToBeVisibleAsync();
        await laptop.ReloadAsync();
        await Expect(laptop.GetByLabel("Aufheben für")).ToHaveValueAsync("45");
        (await File.ReadAllTextAsync(Path.Combine(directory, "runnersdesk.toml"), TestContext.Current.CancellationToken))
            .Should().Contain("keep_days = 45");
    }

    // The way from a laptop to a server as a club goes it (ADR 0053): the file on the first page of the empty server, then a longer password,
    // because 8 characters are only enough on a laptop. Measured on the way, because nobody gets to these pages in another way.
    // With SQLite on both sides; the copy into PostgreSQL has its own tests (MoveTests).
    [Fact]
    public async Task Move_FromALaptopToAServer_AsksForALongerPasswordAndHasNoBarriers()
    {
        const string shortPassword = "warmer tee", setupPassword = "Zwölf grüne Äpfel";
        (RunningServer old, string directory) = await StartServerAsync();
        using HttpClient laptop = await TimingApi.SetUpClubAsync(old, shortPassword);
        string file = Path.Combine(directory, "moving.db.gz");
        string backup = await TimingApi.BackUpAsync(laptop);
        await File.WriteAllBytesAsync(
            file, await laptop.GetByteArrayAsync(new Uri($"api/backups/{backup}", UriKind.Relative), TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);
        (RunningServer server, string _) = await StartServerAsync(new Dictionary<string, string>
        {
            ["server:mode"] = "server",
            ["server:setup_password"] = setupPassword,
            ["FORWARDEDHEADERS_ENABLED"] = "true",
        });
        // Says what a reverse proxy with a certificate would say.
        IBrowserContext context = await NewContextAsync(new() { ExtraHTTPHeaders = new Dictionary<string, string> { ["X-Forwarded-Proto"] = "https" } });
        IPage page = await context.NewPageAsync();
        await page.GotoAsync(server.BaseAddress.ToString());
        await Expect(page.GetByText("Ihr habt RunnersDesk schon auf einem Laptop?")).ToBeVisibleAsync();
        List<string> barriers = await FindBarriersAsync(page, "first page of a server");

        await page.GetByLabel("Einrichtungspasswort").FillAsync(setupPassword);
        await page.GetByLabel("Aus Sicherung …").SetInputFilesAsync(file);
        await Expect(page.GetByText("ist wiederhergestellt.")).ToBeVisibleAsync();
        await page.GetByLabel("Passwort").FillAsync(shortPassword);
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Wähle ein längeres Passwort" })).ToBeVisibleAsync();
        await Expect(page.GetByText("ist wiederhergestellt.")).ToBeHiddenAsync();
        await Expect(page.GetByLabel("Neues Passwort")).ToBeFocusedAsync();
        barriers.AddRange(await FindBarriersAsync(page, "longer password"));
        await page.GetByLabel("Neues Passwort").FillAsync(TimingApi.Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern und anmelden" }).ClickAsync();
        await Expect(page.Locator("header strong")).ToHaveTextAsync("SV Musterdorf");

        // The page with the file for the way back exists only with PostgreSQL.
        await page.RouteAsync("**/api/backups", route => route.FulfillAsync(new() { ContentType = "application/json", Body = """{"supported":false,"backups":[],"drives":[]}""" }));
        await page.GotoAsync(new Uri(server.BaseAddress, "settings/backup").ToString());
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Alle Daten herunterladen" })).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "all data of a server"));

        barriers.Should().BeEmpty();
    }

    /// <summary>The message that something has worked.</summary>
    private static ILocator Message(IPage page, string text) => page.GetByRole(AriaRole.Status).GetByText(text);

    /// <summary>Ends the lock with the password.</summary>
    private static async Task UnlockAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Entsperren" }).ClickAsync();
        await Expect(page.GetByLabel("Passwort")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync(TimingApi.Password);
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".locked")).ToBeHiddenAsync();
    }

    // The first start as a volunteer goes through it (design "Anmeldung"), on the narrowest screen. Then the promise of A-113:
    // locked, the names are gone, but the phone goes on and its times still show up.
    [Fact]
    public async Task FirstStart_ThenLocked_TimesGoOn()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage laptop = await (await NewContextAsync(new() { ViewportSize = new() { Width = 320, Height = 640 }, ColorScheme = ColorScheme.Dark })).NewPageAsync();
        await laptop.GotoAsync(new Uri(server.BaseAddress, "timing").ToString());
        await Expect(laptop.GetByLabel("Name des Vereins")).ToBeFocusedAsync();
        await ShouldFitAsync(".entry");
        await laptop.Keyboard.TypeAsync("SV Musterdorf");
        await laptop.GetByLabel("Benutzername").FillAsync("Alex");
        await laptop.GetByLabel("Passwort", new() { Exact = true }).FillAsync("Passwort1");
        await Expect(laptop.GetByText("Schwach.")).ToBeVisibleAsync();
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Weiter" }).ClickAsync();
        await Expect(laptop.GetByRole(AriaRole.Alert)).ToContainTextAsync("wird sehr oft benutzt");
        await laptop.GetByLabel("Passwort", new() { Exact = true }).FillAsync(TimingApi.Password);
        await Expect(laptop.GetByText("Sehr gut.")).ToBeVisibleAsync();
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Weiter" }).ClickAsync();

        ILocator key = laptop.Locator("main .key").First;
        await Expect(key).ToBeVisibleAsync();
        await ShouldFitAsync(".entry");
        ILocator sheet = laptop.Locator(".sheet");
        await Expect(sheet).ToBeHiddenAsync();
        await laptop.EmulateMediaAsync(new() { Media = Media.Print });
        await Expect(sheet).ToBeVisibleAsync();
        await Expect(sheet).ToContainTextAsync("SV Musterdorf");
        await Expect(laptop.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
        // Black on white, also for people who use the dark design.
        await Expect(sheet.Locator(".key")).ToHaveCSSAsync("color", "rgb(0, 0, 0)");
        await Expect(sheet.Locator(".key")).ToHaveCSSAsync("background-color", "rgb(255, 255, 255)");
        await laptop.EmulateMediaAsync(new() { Media = Media.Screen });
        await laptop.GetByLabel("Zur Kontrolle").FillAsync(string.Concat((await key.InnerTextAsync()).Where(char.IsAsciiLetterOrDigit))[^5..]);
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Fertig" }).ClickAsync();
        // The page that was asked for in the first place.
        await Expect(laptop.GetByRole(AriaRole.Heading, new() { Name = "Zeitnahme", Exact = true })).ToBeVisibleAsync();

        IPage phone = await OpenPhoneAsync(await NewContextAsync(), server);
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Sperren" }).ClickAsync();
        await Expect(laptop.Locator(".locked")).ToContainTextAsync("Zeiten laufen weiter");
        await TapButton(phone).ClickAsync();
        await Expect(laptop.Locator("tbody tr")).ToHaveCountAsync(1);
        await Expect(laptop.GetByRole(AriaRole.Button, new() { Name = "Trennen" })).ToHaveCountAsync(0);
        await ShouldFitAsync(".locked");
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Menü" }).ClickAsync();
        await Expect(laptop.Locator("#menu")).ToBeInViewportAsync(new() { Ratio = 1 });
        await laptop.Keyboard.PressAsync("Escape");

        await UnlockAsync(laptop);
        await Expect(laptop.GetByRole(AriaRole.Button, new() { Name = "Trennen" })).ToBeVisibleAsync();
        await ChooseInMenuAsync(laptop, AriaRole.Link, "Einstellungen");
        await Expect(laptop.Locator("#menu")).ToBeHiddenAsync();
        await Expect(laptop.GetByRole(AriaRole.Heading, new() { Name = "Sicherungen" })).ToBeVisibleAsync();

        // The page scrolls inside this element, so the document alone would not show that something sticks out.
        async Task ShouldFitAsync(string element) =>
            (await laptop.Locator(element).EvaluateAsync<int>("e => e.scrollWidth")).Should().BeLessThanOrEqualTo(320);
    }

    // Inviting as the club does it: the link from the dialog opens on another device, and removing takes effect at once.
    [Fact]
    public async Task InvitedPerson_ChoosesAPassword_UntilRemoved()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage laptop = await OpenLaptopAsync(server, "settings/users", new() { ViewportSize = new() { Width = 320, Height = 640 } });
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Person einladen" }).ClickAsync();
        await laptop.GetByLabel("Benutzername").FillAsync("Kim");
        await laptop.GetByLabel("Auswertung").CheckAsync();
        await ShouldFitAsync("dialog[open]");
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Link erstellen" }).ClickAsync();
        await ShouldFitAsync("dialog[open]");
        string? here = await laptop.GetByRole(AriaRole.Link, new() { Name = "Hier festlegen" }).GetAttributeAsync("href");
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Fertig" }).ClickAsync();

        IPage tablet = await (await NewContextAsync()).NewPageAsync();
        await tablet.GotoAsync(new Uri(server.BaseAddress, here).ToString());
        await Expect(tablet.GetByRole(AriaRole.Heading, new() { Name = "Hallo Kim" })).ToBeVisibleAsync();
        await Expect(tablet.GetByLabel("Passwort", new() { Exact = true })).ToBeFocusedAsync();
        await tablet.Keyboard.TypeAsync("kim rennt gern im regen");
        await tablet.Keyboard.PressAsync("Enter");
        await Expect(tablet.GetByRole(AriaRole.Heading, new() { Name = "Übersicht" })).ToBeVisibleAsync();
        new Uri(tablet.Url).Fragment.Should().BeEmpty();

        // The list of the laptop has followed by itself.
        await Expect(laptop.Locator(".rows")).ToContainTextAsync("Zuletzt angemeldet", new() { UseInnerText = true });
        await Expect(laptop.Locator(".rows")).Not.ToContainTextAsync("Eingeladen");
        await ShouldFitAsync("body");
        // The longest help of all; its end must be reachable on a small screen.
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Hilfe zu dieser Seite" }).ClickAsync();
        await laptop.Locator("#help").GetByRole(AriaRole.Button, new() { Name = "Schließen" }).ClickAsync(new() { Timeout = 5000 });
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Kim bearbeiten" }).ClickAsync();
        await laptop.Locator("dialog[open]").GetByRole(AriaRole.Button, new() { Name = "Entfernen" }).ClickAsync();
        await laptop.Locator("dialog[open]").GetByRole(AriaRole.Button, new() { Name = "Entfernen" }).ClickAsync();

        await Expect(tablet.Locator(".locked")).ToBeVisibleAsync();

        async Task ShouldFitAsync(string element) =>
            (await laptop.Locator(element).EvaluateAsync<int>("e => e.scrollWidth")).Should().BeLessThanOrEqualTo(320);
    }

    // Only a real browser runs the animation: once and briefly on opening and on a click, and not at all for people who have
    // turned movement off.
    [Fact]
    public async Task Admin_MarkRunsInOnce_ButNotWithReducedMotion()
    {
        (RunningServer server, string _) = await StartServerAsync();
        // The laptop is known to the server, so the second page is locked, which makes no difference here.
        IPage moving = await OpenLaptopAsync(server, options: new() { ReducedMotion = ReducedMotion.NoPreference }, prepare: CountEndsAsync);
        IPage still = await (await NewContextAsync(new() { ReducedMotion = ReducedMotion.Reduce })).NewPageAsync();
        await CountEndsAsync(still);
        await still.GotoAsync(server.BaseAddress.ToString());
        foreach (IPage page in new[] { moving, still })
        {
            await Expect(page.Locator(".logo svg")).ToBeVisibleAsync();
        }

        // The two lanes and the leg.
        await moving.WaitForFunctionAsync("() => window.ended === 3");

        await moving.Locator(".logo").ClickAsync();
        await still.Locator(".logo").ClickAsync();
        await moving.WaitForFunctionAsync("() => window.ended === 6");
        (await still.EvaluateAsync<int>("() => window.ended")).Should().Be(0);

        // One that runs in a loop never tells an end.
        static Task CountEndsAsync(IPage page) => page.AddInitScriptAsync("window.ended = 0; addEventListener('animationend', () => window.ended++)");
    }

    /// <summary>The list entries of the phone with the given status word.</summary>
    private static ILocator Entries(IPage page, string status) => page.Locator("li").Filter(new() { HasText = status });

    /// <summary>Collects the tap events the page uploads, to read their time base: the overview API does not show it.</summary>
    private static List<(string Id, string TimeBase)> CaptureUploadedTaps(IPage page)
    {
        List<(string, string)> taps = new();
        page.Request += (_, request) =>
        {
            if (request.Method != "POST" || !request.Url.EndsWith("/api/timing/events", StringComparison.Ordinal))
            {
                return;
            }

            using JsonDocument json = JsonDocument.Parse(request.PostData!);
            foreach (JsonElement e in json.RootElement.GetProperty("events").EnumerateArray())
            {
                if (e.GetProperty("type").GetString() == "Tap")
                {
                    lock (taps)
                    {
                        taps.Add((e.GetProperty("id").GetString()!, e.GetProperty("timeBase").GetString()!));
                    }
                }
            }
        };
        return taps;
    }

    // Case 1 and 2: no network at the finish line. The tap is saved first, and the upload follows once the net is back.
    [Fact]
    public async Task Tap_WhileOffline_IsSavedAndArrivesLater()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IBrowserContext context = await NewContextAsync();
        IPage page = await OpenPhoneAsync(context, server);

        await context.SetOfflineAsync(true);
        for (int i = 0; i < 3; i++)
        {
            await TapButton(page).ClickAsync();
        }

        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(3);
        (await TimingApi.GetAsync(server)).Taps.Should().BeEmpty("nothing can have arrived while offline");
        // The page only finds out with its next request. Back online before that, there would be no lost connection to find in the log below.
        await Expect(page.Locator("p.connection")).ToHaveTextAsync("Keine Verbindung · 3 offen");

        await context.SetOfflineAsync(false);

        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(3);
        await TimingApi.WaitForTapsAsync(server, 3);
        // The log on the phone tells the same story afterwards (design 6.13).
        await ChooseOnPhoneAsync(page, "Protokoll zur Fehlersuche");
        // Only what follows the joining counts: before it, the server refuses the first requests.
        await Expect(page.Locator(".log textarea")).ToHaveValueAsync(new Regex(
            @"access\.state ok[\s\S]*connection\.lost[\s\S]*(connection\.ok[\s\S]*upload\.done #\d+|upload\.done #\d+[\s\S]*connection\.ok)"));
        // Read once more after the UI has settled: a late duplicate would show up as a fourth tap.
        Overview overview = await TimingApi.GetAsync(server);
        overview.Taps.Should().HaveCount(3);
        overview.Taps.Select(t => t.Seq).Should().OnlyHaveUniqueItems();
    }

    // Design 6.13: page and server agree on the format, and the lines reach the server without anyone asking for them.
    [Fact]
    public async Task DeviceLog_ReachesServer()
    {
        (RunningServer server, string directory) = await StartServerAsync();
        IPage page = await (await NewContextAsync()).NewPageAsync();
        // The page sends its log every 30 s; its own clock lets the test shorten that wait.
        await page.Clock.InstallAsync();
        await page.GotoAsync(await TimingApi.GetJoinAddressAsync(server));
        await TapButton(page).ClickAsync();
        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(1);

        // In steps. After one leap the clock measurements of the page would run into their time limit before the server can
        // answer, and a page that thinks the server is away sends no log for another 30 s.
        Task<IResponse> sent = page.WaitForResponseAsync(r => r.Url.EndsWith("/api/timing/log", StringComparison.Ordinal));
        while (!sent.IsCompleted)
        {
            await page.Clock.RunForAsync(1_000);
            await Task.WhenAny(sent, Task.Delay(50, TestContext.Current.CancellationToken));
        }

        IResponse answer = await sent;

        answer.Status.Should().Be(204);
        string file = Directory.GetFiles(directory, "runnersdesk-*.log", SearchOption.AllDirectories).Should().ContainSingle().Subject;
        // The server still has the file open for writing.
        await using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using StreamReader reader = new(stream);
        string log = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
        log.Should().MatchRegex(@"Device \W?[0-9a-f-]{36}\W? #\d+ \S+ \S+ \S+ app\.started").And.MatchRegex(@"upload\.done #\d+");
    }

    // Case 2: the server stores the event but the answer is lost; the phone resends and must not create a second tap.
    [Fact]
    public async Task LostResponse_DoesNotDuplicate()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IBrowserContext context = await NewContextAsync();
        IPage page = await OpenPhoneAsync(context, server);

        // Wait for the first clock measurement: its upload (a ClockSample batch) uses the same endpoint, and must not
        // use up the one cut-off that is meant for the tap.
        await Expect(page.GetByText(MeasuredClock())).ToBeVisibleAsync();

        int cutOffs = 0;
        bool fetchedOk = false;
        await page.RouteAsync("**/api/timing/events", async route =>
        {
            IRequest request = route.Request;
            bool isTapUpload = request.Method == "POST" && request.PostData?.Contains("\"type\":\"Tap\"", StringComparison.Ordinal) == true;
            // Interlocked: route handlers can run concurrently, and only the first tap upload may be cut off.
            if (!isTapUpload || Interlocked.CompareExchange(ref cutOffs, 1, 0) != 0)
            {
                await route.ContinueAsync();
                return;
            }

            // The upload reaches the server and is stored, but the phone never sees the answer.
            IAPIResponse response = await route.FetchAsync();
            fetchedOk = response.Ok;
            await route.AbortAsync();
        });

        await TapButton(page).ClickAsync();

        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(1);
        cutOffs.Should().Be(1, "the first tap upload must have been cut off");
        fetchedOk.Should().BeTrue("the server must really have stored the cut-off upload");
        // Exactly once, also after the phone has resent: a late duplicate would show up here.
        (await TimingApi.GetAsync(server)).Taps.Should().ContainSingle();
    }

    // Case 3: the page reloads without network (service worker serves it) and keeps showing and taking times.
    [Fact]
    public async Task Reload_WhileOffline_ShowsTimesAndTakesMore()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IBrowserContext context = await NewContextAsync();
        IPage page = await OpenPhoneAsync(context, server);
        List<(string Id, string TimeBase)> uploaded = CaptureUploadedTaps(page);
        // The device needs one measurement of the first time base, so the new one can fall back to the wall clock.
        await Expect(page.GetByText(MeasuredClock())).ToBeVisibleAsync();

        await context.SetOfflineAsync(true);
        await TapButton(page).ClickAsync();
        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(1);

        await page.ReloadAsync();

        // The old entry comes back from IndexedDB, and the page still works.
        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(1);
        double before = TimingApi.NowMs();
        await TapButton(page).ClickAsync();
        double after = TimingApi.NowMs();
        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(2);

        // Spec 6.7: while the clock endpoint stays unreachable, the tap of the new time base has no sample of its own.
        await page.RouteAsync("**/api/clock", route => route.AbortAsync());
        await context.SetOfflineAsync(false);

        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(2);
        Overview overview = await TimingApi.WaitForTapsAsync(server, 2);
        // The newest tap of the device is the one of the new time base: approximate, but near the wall time.
        TapRow newTap = overview.Taps.MaxBy(t => t.Seq)!;
        newTap.Precision.Should().Be("Approximate");
        newTap.ServerTime.Should().BeInRange(before - 1000, after + 1000);

        // Once the clock endpoint answers again, the next measurement makes the same tap exact.
        await page.UnrouteAsync("**/api/clock");
        await TimingApi.WaitForPrecisionAsync(server, newTap.Seq, "Exact");
        // Every page load starts a new time base (Spec 6.5), so the two taps belong to different ones.
        lock (uploaded)
        {
            uploaded.DistinctBy(t => t.Id).Select(t => t.TimeBase).Distinct().Should().HaveCount(2);
        }
    }

    // Case 4: the server program is restarted while the phone keeps recording; nothing is lost, and the open admin
    // page shows the new times without being reloaded.
    [Fact]
    public async Task ServerRestart_LosesNothing()
    {
        (RunningServer server, string directory) = await StartServerAsync();
        IPage phone = await OpenPhoneAsync(await NewContextAsync(), server);
        IPage admin = await OpenLaptopAsync(server, "timing");
        await Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Eingegangene Zeiten" })).ToBeVisibleAsync();
        await Expect(admin.GetByText("Noch keine Zeiten")).ToBeVisibleAsync();

        int port = server.Port;
        await server.StopAsync();
        await TapButton(phone).ClickAsync();
        await TapButton(phone).ClickAsync();
        await Expect(Entries(phone, "gespeichert")).ToHaveCountAsync(2);

        // Same data directory and same port: the origin of the phone page stays valid.
        RunningServer restarted = await RunningServer.StartAsync(directory, port);
        _cleanup.Add(restarted);

        await Expect(Entries(phone, "übertragen")).ToHaveCountAsync(2);
        await TimingApi.WaitForTapsAsync(restarted, 2);
        await Expect(admin.Locator("tbody tr")).ToHaveCountAsync(2);
        // The keys to the names were only in memory.
        await Expect(admin.Locator(".locked")).ToBeVisibleAsync();
    }

    // Safari loads a page anew that is pulled down, whatever the page says about it (WebKit bug 275947). Only when a part of the page
    // scrolls and not the page itself, it does not; the hand test Z-07 proves that, because no other browser does the same.
    [Theory]
    [InlineData(0, 1400)]
    [InlineData(30, 740)]
    public async Task PhonePage_ScrollsInsideAndNeverAsAWhole(int times, int height)
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenPhoneAsync(await NewContextAsync(new() { ViewportSize = new() { Width = 360, Height = height } }), server);
        for (int i = 0; i < times; i++)
        {
            await TapButton(page).ClickAsync();
        }

        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(times);
        await page.Mouse.MoveAsync(180, 500);
        await page.Mouse.WheelAsync(0, 4000);

        // Also with an empty list there has to be something to scroll, or the pull goes on to the page.
        await page.WaitForFunctionAsync("() => document.getElementById('app').scrollTop > 0");
        (await page.EvaluateAsync<double>("() => { window.scrollTo(0, 4000); return window.scrollY }")).Should().Be(0);
        // And the last line can be reached.
        await page.WaitForFunctionAsync("() => { const app = document.getElementById('app'); return app.scrollTop + app.clientHeight >= app.scrollHeight - 1 }");
        (await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('app')).overscrollBehaviorY")).Should().Be("contain");
    }

    // Hand test of 2026-12-29: of 20 taps whose finger slipped a little, an iPhone and an Android phone lost nearly all.
    [Fact]
    public async Task Tap_WithASlippingFinger_IsStoredOnce()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IBrowserContext context = await NewContextAsync(new()
        {
            ViewportSize = new() { Width = 360, Height = 740 }, HasTouch = true, IsMobile = true,
        });
        IPage page = await OpenPhoneAsync(context, server);
        LocatorBoundingBoxResult button = (await TapButton(page).BoundingBoxAsync())!;
        double x = button.X + (button.Width / 2);
        double y = button.Y + (button.Height / 3);
        ICDPSession touch = await context.NewCDPSessionAsync(page);

        const int taps = 5;
        for (int i = 0; i < taps; i++)
        {
            await SendTouchAsync(touch, "touchStart", (x, y));
            await SendTouchAsync(touch, "touchMove", (x, y + 15));
            await SendTouchAsync(touch, "touchMove", (x, y + 30));
            await SendTouchAsync(touch, "touchEnd");
        }

        // A finger that stays where it is ends in a click as well, which must not count a second time.
        await SendTouchAsync(touch, "touchStart", (x, y));
        await SendTouchAsync(touch, "touchEnd");

        // From the button on, nothing scrolls: a finger that wanders far would otherwise move the button away.
        await SendTouchAsync(touch, "touchStart", (x, y));
        await SendTouchAsync(touch, "touchMove", (x, y - 50));
        await SendTouchAsync(touch, "touchMove", (x, y - 100));
        await SendTouchAsync(touch, "touchEnd");
        (await page.EvaluateAsync<double>("() => document.getElementById('app').scrollTop")).Should().Be(0);

        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(taps + 2);
        (await TimingApi.WaitForTapsAsync(server, taps + 2)).Taps.Should().HaveCount(taps + 2);
    }

    /// <summary>Moves a finger the way the screen of a phone reports it; Playwright itself only has whole taps.</summary>
    private static async Task SendTouchAsync(ICDPSession session, string type, params (double X, double Y)[] fingers) =>
        await session.SendAsync("Input.dispatchTouchEvent", new()
        {
            ["type"] = type,
            ["touchPoints"] = fingers.Select(f => new { x = f.X, y = f.Y }).ToArray(),
        });

    // Case 5: two phones record side by side; their times stay separate and complete.
    [Fact]
    public async Task TwoPhones_AreStoredSeparately()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage first = await OpenPhoneAsync(await NewContextAsync(), server);
        IPage second = await OpenPhoneAsync(await NewContextAsync(), server);

        foreach (IPage phone in new[] { first, second })
        {
            for (int i = 0; i < 3; i++)
            {
                await TapButton(phone).ClickAsync();
            }
        }

        await Expect(Entries(first, "übertragen")).ToHaveCountAsync(3);
        await Expect(Entries(second, "übertragen")).ToHaveCountAsync(3);
        Overview overview = await TimingApi.WaitForTapsAsync(server, 6);
        List<IGrouping<Guid, TapRow>> perDevice = overview.Taps.GroupBy(t => t.DeviceId).ToList();
        perDevice.Should().HaveCount(2);
        perDevice.Should().OnlyContain(g => g.Count() == 3);
    }

    // The frame of the admin interface: an address inside it works directly and after a reload, which only the real server
    // proves, and the chosen design stays. At the finish line there is no internet, so nothing may come from elsewhere.
    [Fact]
    public async Task Admin_KeepsPageAndDesign_WithoutInternet()
    {
        (RunningServer server, string _) = await StartServerAsync();
        List<string> elsewhere = new();
        IPage laptop = await OpenLaptopAsync(server, "timing", new() { ColorScheme = ColorScheme.Light }, page =>
        {
            page.Request += (_, request) =>
            {
                if (new Uri(request.Url).Authority != server.BaseAddress.Authority)
                {
                    elsewhere.Add(request.Url);
                }
            };
            return Task.CompletedTask;
        });
        await Expect(laptop.GetByRole(AriaRole.Heading, new() { Name = "Zeitnahme", Exact = true })).ToBeVisibleAsync();
        await Expect(laptop.Locator("body")).ToHaveCSSAsync("background-color", "rgb(255, 255, 255)");

        await ChooseInMenuAsync(laptop, AriaRole.Button, "Dunkles Design");
        await Expect(laptop.Locator("body")).ToHaveCSSAsync("background-color", "rgb(16, 18, 24)");
        await laptop.ReloadAsync();

        await Expect(laptop.GetByRole(AriaRole.Heading, new() { Name = "Zeitnahme", Exact = true })).ToBeVisibleAsync();
        await Expect(laptop.Locator("body")).ToHaveCSSAsync("background-color", "rgb(16, 18, 24)");
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Menü" }).ClickAsync();
        await Expect(laptop.GetByRole(AriaRole.Button, new() { Name = "Helles Design" })).ToBeVisibleAsync();

        ILocator help = laptop.Locator("#help");
        await Expect(help).ToBeHiddenAsync();
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Hilfe zu dieser Seite" }).ClickAsync();
        await Expect(help).ToBeVisibleAsync();
        await laptop.Keyboard.PressAsync("Escape");
        await Expect(help).ToBeHiddenAsync();
        (await laptop.EvaluateAsync<bool>("document.fonts.ready.then(() => document.fonts.check('16px \"Archivo Variable\"'))"))
            .Should().BeTrue("the font comes with the program");
        elsewhere.Should().BeEmpty();
    }

    /// <summary>The dialog "Über RunnersDesk", which only exists for people while it is open.</summary>
    private static ILocator AboutDialog(IPage page) => page.GetByRole(AriaRole.Dialog, new() { Name = "Über RunnersDesk" });

    /// <summary>
    /// Reads the licence and the libraries in the open dialog like a person does and ends on the list of libraries.
    /// </summary>
    /// <param name="dialog">The open dialog.</param>
    /// <param name="library">A library to open.</param>
    /// <param name="text">Part of the licence text that belongs to it.</param>
    private static async Task ReadLicencesAsync(ILocator dialog, string library, string text)
    {
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Lizenztext" }).ClickAsync();
        await Expect(dialog).ToContainTextAsync("GNU AFFERO GENERAL PUBLIC LICENSE");
        await Expect(dialog).ToContainTextAsync("END OF TERMS AND CONDITIONS");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Zurück" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Verwendete Bibliotheken" }).ClickAsync();
        ILocator entry = dialog.Locator("details").Filter(new() { Has = dialog.Page.GetByText(library, new() { Exact = true }) });
        await entry.Locator("summary").ClickAsync();
        await Expect(entry).ToContainTextAsync(text);
    }

    // Whoever has scrolled down to the last times would otherwise not see why no more arrive. On a phone the whole page scrolls,
    // on a laptop only the part below the header.
    [Theory]
    [InlineData(1000)]
    [InlineData(375)]
    public async Task Admin_ServerAway_SaysSoAlsoWhereSomebodyHasScrolledTo(int width)
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server, "timing", new() { ViewportSize = new() { Width = width, Height = 320 } });
        ILocator heading = page.GetByRole(AriaRole.Heading, new() { Level = 1 });
        await Expect(page.Locator("main svg path").First).ToBeVisibleAsync();
        await page.Locator("main > :last-child").EvaluateAsync("e => e.scrollIntoView({ block: 'end' })");
        await Expect(heading).Not.ToBeInViewportAsync();

        await server.StopAsync();

        ILocator alert = page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "Keine Verbindung zum Server" });
        await Expect(alert).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(heading).Not.ToBeInViewportAsync();
    }

    // On a phone the state takes rows of its own. Lock, menu and help stay where they are on a laptop, and the menu opens below them.
    [Theory]
    [InlineData(1000)]
    [InlineData(375)]
    [InlineData(320)]
    public async Task Admin_HeaderButtons_AreAtTheTopRight(int width)
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server, options: new() { ViewportSize = new() { Width = width, Height = 640 } });
        await Expect(page.Locator("header .state")).ToHaveCountAsync(3);
        ILocator menu = page.GetByRole(AriaRole.Button, new() { Name = "Menü" });
        await CheckAsync("Hilfe", "Menü", "Sperren");

        await menu.ClickAsync();
        LocatorBoundingBoxResult button = (await menu.BoundingBoxAsync())!;
        (await page.Locator("#menu").BoundingBoxAsync())!.Y.Should().BeGreaterThanOrEqualTo(button.Y + button.Height);
        await page.Keyboard.PressAsync("Escape");

        // Without the button for locking there is more room, which the state must not take.
        await page.GetByRole(AriaRole.Button, new() { Name = "Sperren", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Entsperren" })).ToBeVisibleAsync();
        await CheckAsync("Hilfe", "Menü");

        async Task CheckAsync(params string[] names)
        {
            LocatorBoundingBoxResult logo = (await page.Locator("header .logo").BoundingBoxAsync())!;
            LocatorBoundingBoxResult club = (await page.Locator("header strong").BoundingBoxAsync())!;
            club.Height.Should().BeLessThan(60, "the club has room for its name in at most two lines");
            double right = width;
            foreach (string name in names)
            {
                LocatorBoundingBoxResult box = (await page.Locator("header").GetByRole(AriaRole.Button, new() { Name = name }).BoundingBoxAsync())!;
                (right - box.X - box.Width).Should().BeInRange(0, 16, $"{name} follows the edge or the button beside it");
                (box.Y + (box.Height / 2)).Should().BeApproximately(logo.Y + (logo.Height / 2), 2, $"{name} is in the row of the logo");
                right = box.X;
            }
        }
    }

    // The page scrolls to the message at its top. It must not end up behind the warning that stays there.
    [Theory]
    [InlineData(1000)]
    [InlineData(375)]
    public async Task BackupPage_RestoreFailsWhileServerIsAway_ShowsBothMessages(int width)
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server, "settings/backup", new() { ViewportSize = new() { Width = width, Height = 320 } });
        await page.GetByRole(AriaRole.Button, new() { Name = "Jetzt sichern" }).ClickAsync();
        ILocator restore = page.Locator("table").GetByRole(AriaRole.Button).First;
        await restore.EvaluateAsync("e => e.scrollIntoView({ block: 'end' })");
        await server.StopAsync();
        ILocator away = page.GetByRole(AriaRole.Alert).Filter(new() { HasText = "Keine Verbindung zum Server" });
        await Expect(away).ToBeInViewportAsync();

        await restore.ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Wiederherstellen" }).ClickAsync();

        foreach (ILocator message in new[] { page.GetByRole(AriaRole.Alert).Last, away })
        {
            await Expect(message).ToBeInViewportAsync(new() { Ratio = 1 });
            (await message.EvaluateAsync<bool>("e => { const r = e.getBoundingClientRect(); return [2, r.height - 2].every(y => e.contains(document.elementFromPoint(r.x + r.width / 2, r.y + y))) }"))
                .Should().BeTrue("nothing covers it");
        }

        (await page.GetByRole(AriaRole.Alert).CountAsync()).Should().Be(2);
    }

    // The AGPL wants every user to find licence and source code. Only the built page shows whether both files are delivered and
    // whether the list holds what is shipped: the packages of page and server, but not the tools they are built with.
    [Fact]
    public async Task Admin_About_ShowsLicenceAndLibraries()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage laptop = await OpenLaptopAsync(server, options: new() { ViewportSize = new() { Width = 320, Height = 640 } });
        ILocator menu = laptop.GetByRole(AriaRole.Button, new() { Name = "Menü" });
        ILocator opener = laptop.GetByRole(AriaRole.Button, new() { Name = "Über RunnersDesk" });
        ILocator dialog = AboutDialog(laptop);
        await Expect(menu).ToBeVisibleAsync();
        await Expect(dialog).ToBeHiddenAsync();

        await menu.FocusAsync();
        await laptop.Keyboard.PressAsync("Enter");
        await opener.FocusAsync();
        await laptop.Keyboard.PressAsync("Enter");
        await Expect(laptop.Locator("#menu")).ToBeHiddenAsync();
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Schließen" })).ToBeFocusedAsync();
        await Expect(dialog.GetByRole(AriaRole.Link, new() { Name = "Quellcode ansehen" }))
            .ToHaveAttributeAsync("href", new Regex("^https://.+[^/]$"));

        await ReadLicencesAsync(dialog, "Serilog", "Apache License");
        IReadOnlyList<string> libraries = await dialog.Locator("summary strong").AllTextContentsAsync();
        libraries.Should().Contain(["vue-router", "@zxcvbn-ts/core", "SecLists", "@fontsource-variable/archivo", "Npgsql", "SQLitePCLRaw.lib.e_sqlite3"])
            .And.NotContain(["vite", "Microsoft.EntityFrameworkCore.Design", "xunit.v3"]);
        (await laptop.EvaluateAsync<int>("document.documentElement.scrollWidth")).Should().BeLessThanOrEqualTo(320);

        await laptop.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        // The entry of the menu is gone with it, so the button that opens the menu is next.
        await Expect(menu).ToBeFocusedAsync();
    }

    // At the finish line there may be no connection: the texts are on the phone, the version of the server is
    // simply missing, and a time that waits goes out while the dialog is still open.
    [Fact]
    public async Task Phone_About_WorksOffline_AndDoesNotStopSending()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IBrowserContext context = await NewContextAsync(new() { ViewportSize = new() { Width = 360, Height = 740 } });
        IPage page = await OpenPhoneAsync(context, server);
        ILocator dialog = AboutDialog(page);
        await Expect(dialog).ToBeHiddenAsync();
        await context.SetOfflineAsync(true);
        await TapButton(page).ClickAsync();
        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(1);

        await ChooseOnPhoneAsync(page, "Über RunnersDesk");
        await Expect(dialog).ToContainTextAsync("Version ");
        await ReadLicencesAsync(dialog, "idb", "ISC License");
        IReadOnlyList<string> libraries = await dialog.Locator("summary strong").AllTextContentsAsync();
        // The page that was open had the texts already. After a reload they can only come from the service worker, provided that
        // the browser's ordinary cache is empty; that one would hide a missing file here, but keeps nothing reliably.
        await (await context.NewCDPSessionAsync(page)).SendAsync("Network.clearBrowserCache");
        await page.ReloadAsync();
        await ChooseOnPhoneAsync(page, "Über RunnersDesk");
        await ReadLicencesAsync(dialog, "idb", "ISC License");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Zurück" }).ClickAsync();
        await Expect(dialog).Not.ToContainTextAsync("Server: ");
        await context.SetOfflineAsync(false);
        await TimingApi.WaitForTapsAsync(server, 1);
        await Expect(dialog).ToBeVisibleAsync();

        // One tap next to it is enough, and that tap must not count as a time.
        await page.Mouse.ClickAsync(180, 5);
        await Expect(dialog).ToBeHiddenAsync();
        await ChooseOnPhoneAsync(page, "Über RunnersDesk");
        await Expect(dialog).ToContainTextAsync(new Regex(@"Server: \d+\.\d+\.\d+"));
        (await TimingApi.GetAsync(server)).Taps.Should().ContainSingle();

        // The service worker is built separately, so its libraries are named by hand in vite.config.ts. Each part of
        // Workbox leaves its name in the built file.
        using HttpClient client = new() { BaseAddress = new Uri(server.BaseAddress, "t/") };
        string worker = await client.GetStringAsync("sw.js", TestContext.Current.CancellationToken);
        string workbox = await client.GetStringAsync(WorkboxFile().Match(worker).Value + ".js", TestContext.Current.CancellationToken);
        List<string> parts = WorkboxPart().Matches(workbox).Select(m => "workbox-" + m.Groups[1].Value).Distinct().ToList();
        parts.Should().NotBeEmpty();
        libraries.Should().Contain(parts);
    }

    /// <summary>Name of the file with Workbox, as the service worker loads it.</summary>
    [GeneratedRegex("workbox-[0-9a-f]+")]
    private static partial Regex WorkboxFile();

    /// <summary>The mark of a part of Workbox in the built file.</summary>
    [GeneratedRegex(@"workbox:([a-z-]+):\d")]
    private static partial Regex WorkboxPart();

    // Design "Handy per QR-Code verbinden": the laptop shows the code, the phone joins, and disconnecting it neither
    // loses a time nor touches the second phone.
    [Fact]
    public async Task Disconnect_StopsOnePhone_AndLosesNothing()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage laptop = await OpenLaptopAsync(server, "timing");
        await Expect(laptop.GetByText("Handy oder Tablet verbinden")).ToBeVisibleAsync();
        await Expect(laptop.GetByText("Noch kein Gerät verbunden")).ToBeVisibleAsync();
        string address = await TimingApi.GetJoinAddressAsync(server);

        IPage first = await OpenPhoneAsync(await NewContextAsync(), server);
        first.Url.Should().Be(address.Split('#')[0], "the code must not stay in the address bar");
        await Expect(laptop.Locator(".devices li")).ToHaveCountAsync(1);
        IPage second = await OpenPhoneAsync(await NewContextAsync(), server);
        await Expect(laptop.Locator(".devices li")).ToHaveCountAsync(2);
        // Both sides show the same name, also after the laptop changed it.
        await Expect(first.Locator(".device")).ToHaveTextAsync("Gerät 1");
        await Expect(second.Locator(".device")).ToHaveTextAsync("Gerät 2");
        ILocator firstEntry = laptop.Locator(".devices li").Filter(new() { HasText = "Gerät 1" });
        await firstEntry.GetByRole(AriaRole.Button, new() { Name = "Umbenennen" }).ClickAsync();
        ILocator nameField = laptop.GetByRole(AriaRole.Textbox, new() { Name = "Name des Geräts" });
        LocatorBoundingBoxResult? save = await laptop.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).BoundingBoxAsync();
        save!.Y.Should().BeLessThan((await nameField.BoundingBoxAsync())!.Y + 20, "the buttons stand beside the field and not below it");
        await nameField.FillAsync("Ziel links");
        await laptop.Keyboard.PressAsync("Enter");
        await Expect(first.Locator(".device")).ToHaveTextAsync("Ziel links");
        await TapButton(first).ClickAsync();
        await TimingApi.WaitForTapsAsync(server, 1);
        await Expect(laptop.Locator("tbody tr")).ToContainTextAsync(["Ziel links"]);

        laptop.Dialog += (_, dialog) => _ = dialog.AcceptAsync();
        await laptop.Locator(".devices li").Filter(new() { HasText = "Ziel links" })
            .GetByRole(AriaRole.Button, new() { Name = "Trennen" }).ClickAsync();

        await Expect(laptop.Locator(".devices li")).ToHaveCountAsync(1);
        await TapButton(first).ClickAsync();
        await Expect(first.Locator(".connection")).ToHaveTextAsync("Kein Zugang, bitte den QR-Code am Laptop scannen · 1 offen");
        await Expect(Entries(first, "gespeichert")).ToHaveCountAsync(1);
        await TapButton(second).ClickAsync();
        await Expect(Entries(second, "übertragen")).ToHaveCountAsync(1);
        await TimingApi.WaitForTapsAsync(server, 2);

        // Scanning again in the same browser; the times are still there and go out.
        await first.GotoAsync(address);
        await Expect(Entries(first, "übertragen")).ToHaveCountAsync(2);
        await TimingApi.WaitForTapsAsync(server, 3);
        await Expect(laptop.Locator(".devices li")).ToHaveCountAsync(2);
    }

    // ADR 0018: the laptop has another version than the page. The hint must not move the button under a finger, and no time gets lost.
    [Fact]
    public async Task OtherProtocolVersion_ExplainsBelowTheButton_AndLosesNothing()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenPhoneAsync(await NewContextAsync(new() { ViewportSize = new() { Width = 360, Height = 740 } }), server);
        // The lines about the screen and the offline start above the button settle first; they have nothing to do with this.
        await Expect(page.GetByText(MeasuredClock())).ToBeVisibleAsync();
        await Expect(page.GetByText("Offline-Start bereit")).ToBeVisibleAsync();
        await TapButton(page).ClickAsync();
        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(1);
        await Expect(page.GetByText("Tippen, damit der Bildschirm an bleibt")).ToHaveCountAsync(0);
        LocatorBoundingBoxResult before = (await TapButton(page).BoundingBoxAsync())!;
        // What a server with the next version would get from this page.
        await page.RouteAsync("**/api/timing/events", route => route.FulfillAsync(new()
        {
            Status = 409,
            ContentType = "application/json",
            Body = """{"protocol":2}""",
        }));

        await TapButton(page).ClickAsync();

        await Expect(page.Locator(".outdated")).ToBeVisibleAsync();
        (await TapButton(page).BoundingBoxAsync())!.Y.Should().Be(before.Y);
        await TapButton(page).ClickAsync();
        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(2);

        await page.UnrouteAsync("**/api/timing/events");

        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(3, new() { Timeout = 20_000 });
        await Expect(page.Locator(".outdated")).ToHaveCountAsync(0);
        await TimingApi.WaitForTapsAsync(server, 3);
    }

    // The page knows only later that the server has the app. A finger on its way to "Im Browser starten" must not hit another button.
    [Fact]
    public async Task StartChoice_WhenTheServerAnswersLate_KeepsTheFirstButtonInPlace()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IBrowserContext context = await NewContextAsync(new()
        {
            UserAgent = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Mobile Safari/537.36",
            ViewportSize = new() { Width = 400, Height = 800 },
        });
        TaskCompletionSource answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await context.RouteAsync("**/api/android-app", async route =>
        {
            await answer.Task;
            await route.ContinueAsync();
        });
        IPage phone = await OpenPhoneAsync(context, server);
        ILocator choice = phone.GetByRole(AriaRole.Dialog);
        ILocator first = choice.GetByRole(AriaRole.Button, new() { Name = "Im Browser starten" });
        LocatorBoundingBoxResult before = (await first.BoundingBoxAsync())!;
        await Expect(choice.GetByRole(AriaRole.Button, new() { Name = "App installieren" })).ToHaveCountAsync(0);

        answer.SetResult();

        await Expect(choice.GetByRole(AriaRole.Button, new() { Name = "App installieren" })).ToBeVisibleAsync();
        (await first.BoundingBoxAsync())!.Y.Should().Be(before.Y);
    }

    // ADR 0040: the browser hands over to the Android app. The app is the same page, but served from http://localhost, so
    // this proves that a real browser lets it reach the server with its key. Only Android itself is missing here: the test
    // puts the order where the app keeps it instead of opening the link. Before that the helper gets the app from the server
    // (ADR 0018).
    [Fact]
    public async Task AndroidApp_JoinsWithTheLinkOfTheBrowser_AsTheSameDevice()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage laptop = await OpenLaptopAsync(server, "timing");
        IPage phone = await OpenPhoneAsync(await NewContextAsync(new()
        {
            UserAgent = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Mobile Safari/537.36",
            ViewportSize = new() { Width = 400, Height = 800 },
        }), server);
        ILocator choice = phone.GetByRole(AriaRole.Dialog);
        await choice.GetByRole(AriaRole.Button, new() { Name = "App installieren" }).ClickAsync();
        IDownload download = await phone.RunAndWaitForDownloadAsync(
            () => choice.GetByRole(AriaRole.Link, new() { Name = "App laden" }).ClickAsync());
        download.SuggestedFilename.Should().StartWith("RunnersDesk-").And.EndWith(".apk");
        (await File.ReadAllTextAsync(await download.PathAsync(), TestContext.Current.CancellationToken)).Should().Be(RunningServer.AndroidApp);
        ILocator button = choice.GetByRole(AriaRole.Link, new() { Name = "In der App öffnen" });
        await Expect(button).ToBeInViewportAsync();
        string link = (await button.GetAttributeAsync("href"))!;
        NameValueCollection values = System.Web.HttpUtility.ParseQueryString(link[link.IndexOf('?', StringComparison.Ordinal)..link.IndexOf('#', StringComparison.Ordinal)]);
        string order = System.Text.Json.JsonSerializer.Serialize(
            new { server = values["server"], code = values["code"], sameDeviceAs = values["device"] });

        IBrowserContext context = await NewContextAsync();
        // Chromium does not know where an answer made up by the test comes from and asks before it may reach this computer.
        await context.GrantPermissionsAsync(["local-network-access"]);
        await context.RouteAsync("http://localhost/**", async route =>
        {
            IAPIResponse file = await route.FetchAsync(new() { Url = new Uri(server.BaseAddress, new Uri(route.Request.Url).AbsolutePath).ToString() });
            await route.FulfillAsync(new() { Response = file });
        });
        await context.AddInitScriptAsync(
            $"window.Capacitor = {{ isNativePlatform: () => true }}; localStorage.setItem('runnersdesk.server', '{values["server"]}'); "
            + $"localStorage.setItem('runnersdesk.join', '{order}')");
        IPage app = await context.NewPageAsync();
        await app.GotoAsync("http://localhost/t/");

        await Expect(app.GetByText("Speicher in der App")).ToBeVisibleAsync();
        await Expect(app.Locator(".device")).ToHaveTextAsync("Gerät 1");
        await TapButton(app).ClickAsync();
        await Expect(Entries(app, "übertragen")).ToHaveCountAsync(1);
        await Expect(app.GetByText(MeasuredClock())).ToBeVisibleAsync();
        await choice.GetByRole(AriaRole.Button, new() { Name = "Im Browser starten" }).ClickAsync();
        // Right after the choice a tap does not count, because it can be the second of a double tap.
        await phone.WaitForTimeoutAsync(600);
        await TapButton(phone).ClickAsync();
        await Expect(Entries(phone, "übertragen")).ToHaveCountAsync(1);
        await TimingApi.WaitForTapsAsync(server, 2);
        await Expect(laptop.Locator(".devices li")).ToHaveCountAsync(1);
        await Expect(laptop.Locator(".devices li")).ToContainTextAsync("Gerät 1 Android, 2 Zeiten");
    }

    // Case 6: a phone whose clock is 7 s off still gets the right server time, because the measured offset is used.
    [Fact]
    public async Task WrongPhoneClock_IsCorrected()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IBrowserContext context = await NewContextAsync();
        // The phone reads Date.now() for the wall clock and performance.timeOrigin + performance.now() for the
        // monotonic clock (clock.ts), so both are shifted to make the whole phone genuinely 7 s fast.
        await context.AddInitScriptAsync("""
            (() => {
              const skew = 7000
              const now = Date.now.bind(Date)
              Date.now = () => now() + skew
              const origin = performance.timeOrigin
              Object.defineProperty(performance, 'timeOrigin', { get: () => origin + skew })
            })()
            """);
        IPage page = await OpenPhoneAsync(context, server);
        // Wait for the first clock measurement; before it the tap would only be "Unsynced".
        await Expect(page.GetByText(MeasuredClock())).ToBeVisibleAsync();
        // Guards against a vacuous pass: the phone must really report its clock as about 7 s ahead of the server.
        await Expect(page.GetByText(new Regex(@"^Uhr: -(6,9|7,0)\d s"))).ToBeVisibleAsync();

        double before = TimingApi.NowMs();
        await TapButton(page).ClickAsync();
        double after = TimingApi.NowMs();

        TapRow tap = (await TimingApi.WaitForTapsAsync(server, 1)).Taps.Single();
        tap.Precision.Should().Be("Exact");
        tap.ServerTime.Should().BeInRange(before - 250, after + 250);
    }

    // Spike of 22.12.2026: in a secure context (HTTPS or localhost) the page can keep the screen on by itself.
    [Fact]
    public async Task SecureContext_KeepsScreenOn_AlsoAfterReturningToThePage()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IBrowserContext context = await NewContextAsync();
        // Counts the locks the real browser grants, so the test does not only trust the text on the page.
        await context.AddInitScriptAsync("""
            (() => {
              window.grantedLocks = []
              const request = navigator.wakeLock.request.bind(navigator.wakeLock)
              navigator.wakeLock.request = async (type) => {
                const lock = await request(type)
                window.grantedLocks.push(lock)
                return lock
              }
            })()
            """);
        await context.GrantPermissionsAsync(["screen-wake-lock"]);
        IPage page = await OpenPhoneAsync(context, server);

        await Expect(page.GetByText("Bildschirm bleibt an", new() { Exact = true })).ToBeVisibleAsync();
        (await page.EvaluateAsync<bool>("window.grantedLocks.at(-1).released")).Should().BeFalse();

        // A headless page is never really hidden, so the release by the browser is triggered by hand.
        await page.EvaluateAsync("window.grantedLocks.at(-1).release()");
        await Expect(page.GetByText("Tippen, damit der Bildschirm an bleibt")).ToBeVisibleAsync();
        await page.EvaluateAsync("document.dispatchEvent(new Event('visibilitychange'))");

        await Expect(page.GetByText("Bildschirm bleibt an", new() { Exact = true })).ToBeVisibleAsync();
        (await page.EvaluateAsync<int>("window.grantedLocks.length")).Should().Be(2);
    }

    // Checked piece by piece, because Page.getInstallabilityErrors of the headless browser stays empty even when every
    // icon is missing. The icons are decoded by the browser, so a wrong path or a wrong size shows up here.
    [Fact]
    public async Task PhonePage_IsInstallable()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IBrowserContext context = await NewContextAsync();
        IPage page = await OpenPhoneAsync(context, server);

        JsonElement app = await page.EvaluateAsync<JsonElement>("""
            async () => {
              const url = document.querySelector('link[rel="manifest"]').href
              const manifest = await (await fetch(url)).json()
              const icons = []
              for (const icon of manifest.icons) {
                const image = new Image()
                image.src = new URL(icon.src, url).href
                const loaded = await image.decode().then(() => true, () => false)
                icons.push({ declared: icon.sizes, actual: loaded ? `${image.naturalWidth}x${image.naturalHeight}` : 'missing' })
              }
              return { display: manifest.display, startUrl: new URL(manifest.start_url, url).href, icons }
            }
            """);

        app.GetProperty("display").GetString().Should().Be("standalone");
        app.GetProperty("startUrl").GetString().Should().Be(page.Url);
        List<(string? Declared, string? Actual)> icons = app.GetProperty("icons").EnumerateArray()
            .Select(i => (Declared: i.GetProperty("declared").GetString(), Actual: i.GetProperty("actual").GetString()))
            .ToList();
        // Chromium asks for at least these two sizes before it offers the installation.
        icons.Select(i => i.Declared).Should().Contain(["192x192", "512x512"]);
        icons.Should().OnlyContain(i => i.Actual == i.Declared);
    }

    /// <summary>The clock line once a measurement exists ("Uhr: +7,00 s ..."), as opposed to "Uhr nicht abgeglichen".</summary>
    [GeneratedRegex(@"^Uhr: [+-]")]
    private static partial Regex MeasuredClock();

    /// <summary>Removes a temporary test folder; a leftover in the temp folder is harmless.</summary>
    /// <param name="directory">Folder to delete with its content.</param>
    private static void TryDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The server may still close its log file; a leftover in the temp folder is harmless.
        }
    }

    /// <summary>Lets an async cleanup step take part in the list of things to dispose.</summary>
    /// <param name="action">The cleanup step, run when the test class is disposed.</param>
    private sealed class AsyncAction(Func<Task> action) : IAsyncDisposable
    {
        /// <summary>Runs the wrapped cleanup step.</summary>
        public async ValueTask DisposeAsync() => await action().ConfigureAwait(false);
    }
}
