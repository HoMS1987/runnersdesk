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
        var errors = new List<Exception>();
        for (var i = _cleanup.Count - 1; i >= 0; i--)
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

        foreach (var directory in _directories)
        {
            TryDelete(directory);
        }

        if (errors.Count > 0)
        {
            throw new AggregateException("Cleanup of the test failed.", errors);
        }
    }

    /// <summary>Starts a server on a fresh data directory.</summary>
    private async Task<(RunningServer Server, string Directory)> StartServerAsync()
    {
        var directory = Directory.CreateTempSubdirectory("runnersdesk-e2e-").FullName;
        _directories.Add(directory);
        var server = await RunningServer.StartAsync(directory);
        _cleanup.Add(server);
        return (server, directory);
    }

    /// <summary>A fresh browser context, that is a phone with empty storage and no service worker.</summary>
    private async Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions? options = null)
    {
        options ??= new();
        // The page follows the language of the browser (ADR 0038); the tests look for the German texts.
        options.Locale ??= "de-DE";
        var context = await browser.Browser.NewContextAsync(options);
        _cleanup.Add(new AsyncAction(() => context.CloseAsync()));
        return context;
    }

    /// <summary>Opens the phone app like the QR code does and waits until it has joined and can start without network (Spec 6.6).</summary>
    private static async Task<IPage> OpenPhoneAsync(IBrowserContext context, RunningServer server)
    {
        var page = await context.NewPageAsync();
        await page.GotoAsync(await TimingApi.GetJoinAddressAsync(server));
        await Expect(page.GetByText("Offline-Start bereit")).ToBeVisibleAsync();
        await Expect(page.Locator(".connection")).ToContainTextAsync("Verbunden");
        return page;
    }

    /// <summary>The big "Zeit" button; the exact name keeps it apart from any other text containing the word.</summary>
    private static ILocator TapButton(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = "Zeit", Exact = true });

    // A confirmed time is never sent again on its own. After an older state was restored it is only on the phone, so the
    // phone has to notice; twice the same backup must work as well. The second phone keeps its access meanwhile.
    [Fact]
    public async Task RestoredBackup_PhoneSendsWhatIsMissingAgain()
    {
        var (server, _) = await StartServerAsync();
        var page = await OpenPhoneAsync(await NewContextAsync(), server);
        var other = await OpenPhoneAsync(await NewContextAsync(), server);
        await TapButton(page).ClickAsync();
        await TapButton(other).ClickAsync();
        await TimingApi.WaitForTapsAsync(server, 2);
        var backup = await TimingApi.BackUpAsync(server);
        await TapButton(page).ClickAsync();
        await TapButton(page).ClickAsync();
        await TimingApi.WaitForTapsAsync(server, 4);
        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(3);

        for (var i = 0; i < 2; i++)
        {
            await TimingApi.RestoreAsync(server, backup);

            // Nobody touches the phone: its next clock measurement brings the news.
            var taps = (await TimingApi.WaitForTapsAsync(server, 4)).Taps;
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
        var (server, directory) = await StartServerAsync();
        var phone = await OpenPhoneAsync(await NewContextAsync(), server);
        var laptop = await (await NewContextAsync()).NewPageAsync();
        await laptop.GotoAsync(server.BaseAddress.ToString());
        await laptop.GetByRole(AriaRole.Link, new() { Name = "Zur Sicherung" }).ClickAsync();
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Jetzt sichern" }).ClickAsync();
        await Expect(laptop.GetByRole(AriaRole.Status)).ToContainTextAsync("Gesichert und geprüft.");
        var download = await laptop.RunAndWaitForDownloadAsync(() =>
            laptop.GetByRole(AriaRole.Link, new() { NameRegex = new("^Sicherung von heute.* herunterladen$") }).First.ClickAsync());
        var file = Path.Combine(directory, download.SuggestedFilename);
        await download.SaveAsAsync(file);
        await TapButton(phone).ClickAsync();
        await TimingApi.WaitForTapsAsync(server, 1);

        await laptop.GetByLabel("Aus Datei …").SetInputFilesAsync(file);
        var dialog = laptop.GetByRole(AriaRole.Dialog, new() { NameRegex = new("wiederherstellen") });
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        await laptop.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        (await TimingApi.GetAsync(server)).Taps.Should().ContainSingle("nothing is restored without a yes");

        await laptop.GetByLabel("Aus Datei …").SetInputFilesAsync(file);
        var restored = laptop.WaitForResponseAsync(r => r.Url.EndsWith("/api/backups/restore", StringComparison.Ordinal));
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Wiederherstellen" }).ClickAsync();
        (await restored).Status.Should().Be(204);
        await Expect(laptop.GetByRole(AriaRole.Status)).ToContainTextAsync("ist wiederhergestellt.");
        await TimingApi.WaitForTapsAsync(server, 1);

        await laptop.GetByRole(AriaRole.Link, new() { Name = "Aufbewahrung" }).ClickAsync();
        await laptop.GetByLabel("Aufheben für").FillAsync("45");
        await laptop.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();
        await Expect(laptop.GetByRole(AriaRole.Status)).ToContainTextAsync("Gespeichert.");
        await laptop.ReloadAsync();
        await Expect(laptop.GetByLabel("Aufheben für")).ToHaveValueAsync("45");
        (await File.ReadAllTextAsync(Path.Combine(directory, "runnersdesk.toml"), TestContext.Current.CancellationToken))
            .Should().Contain("keep_days = 45");
    }

    // Only a real browser runs the animation: once and briefly on opening and on a click, and not at all for people who have
    // turned movement off.
    [Fact]
    public async Task Admin_MarkRunsInOnce_ButNotWithReducedMotion()
    {
        var (server, _) = await StartServerAsync();
        var moving = await (await NewContextAsync(new() { ReducedMotion = ReducedMotion.NoPreference })).NewPageAsync();
        var still = await (await NewContextAsync(new() { ReducedMotion = ReducedMotion.Reduce })).NewPageAsync();
        foreach (var page in new[] { moving, still })
        {
            // One that runs in a loop never tells an end.
            await page.AddInitScriptAsync("window.ended = 0; addEventListener('animationend', () => window.ended++)");
            await page.GotoAsync(server.BaseAddress.ToString());
            await Expect(page.Locator(".logo svg")).ToBeVisibleAsync();
        }

        // The two lanes and the leg.
        await moving.WaitForFunctionAsync("() => window.ended === 3");

        await moving.Locator(".logo").ClickAsync();
        await still.Locator(".logo").ClickAsync();
        await moving.WaitForFunctionAsync("() => window.ended === 6");
        (await still.EvaluateAsync<int>("() => window.ended")).Should().Be(0);
    }

    /// <summary>The list entries of the phone with the given status word.</summary>
    private static ILocator Entries(IPage page, string status) => page.Locator("li").Filter(new() { HasText = status });

    /// <summary>Collects the tap events the page uploads, to read their time base: the overview API does not show it.</summary>
    private static List<(string Id, string TimeBase)> CaptureUploadedTaps(IPage page)
    {
        var taps = new List<(string, string)>();
        page.Request += (_, request) =>
        {
            if (request.Method != "POST" || !request.Url.EndsWith("/api/timing/events", StringComparison.Ordinal))
            {
                return;
            }

            using var json = JsonDocument.Parse(request.PostData!);
            foreach (var e in json.RootElement.GetProperty("events").EnumerateArray())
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
        var (server, _) = await StartServerAsync();
        var context = await NewContextAsync();
        var page = await OpenPhoneAsync(context, server);

        await context.SetOfflineAsync(true);
        for (var i = 0; i < 3; i++)
        {
            await TapButton(page).ClickAsync();
        }

        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(3);
        (await TimingApi.GetAsync(server)).Taps.Should().BeEmpty("nothing can have arrived while offline");

        await context.SetOfflineAsync(false);

        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(3);
        await TimingApi.WaitForTapsAsync(server, 3);
        // The log on the phone tells the same story afterwards (design 6.13).
        await page.Locator("button.open-log").ClickAsync();
        // Only what follows the joining counts: before it, the server refuses the first requests.
        await Expect(page.Locator(".log textarea")).ToHaveValueAsync(new Regex(
            @"access\.state ok[\s\S]*connection\.lost[\s\S]*(connection\.ok[\s\S]*upload\.done #\d+|upload\.done #\d+[\s\S]*connection\.ok)"));
        // Read once more after the UI has settled: a late duplicate would show up as a fourth tap.
        var overview = await TimingApi.GetAsync(server);
        overview.Taps.Should().HaveCount(3);
        overview.Taps.Select(t => t.Seq).Should().OnlyHaveUniqueItems();
    }

    // Design 6.13: page and server agree on the format, and the lines reach the server without anyone asking for them.
    [Fact]
    public async Task DeviceLog_ReachesServer()
    {
        var (server, directory) = await StartServerAsync();
        var page = await (await NewContextAsync()).NewPageAsync();
        // The page sends its log every 30 s; its own clock lets the test skip that wait.
        await page.Clock.InstallAsync();
        await page.GotoAsync(await TimingApi.GetJoinAddressAsync(server));
        await TapButton(page).ClickAsync();
        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(1);

        var answer = await page.RunAndWaitForResponseAsync(
            () => page.Clock.RunForAsync(31_000), r => r.Url.EndsWith("/api/timing/log", StringComparison.Ordinal));

        answer.Status.Should().Be(204);
        var file = Directory.GetFiles(directory, "runnersdesk-*.log", SearchOption.AllDirectories).Should().ContainSingle().Subject;
        // The server still has the file open for writing.
        await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        var log = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
        log.Should().MatchRegex(@"Device \W?[0-9a-f-]{36}\W? #\d+ \S+ \S+ \S+ app\.started").And.MatchRegex(@"upload\.done #\d+");
    }

    // Case 2: the server stores the event but the answer is lost; the phone resends and must not create a second tap.
    [Fact]
    public async Task LostResponse_DoesNotDuplicate()
    {
        var (server, _) = await StartServerAsync();
        var context = await NewContextAsync();
        var page = await OpenPhoneAsync(context, server);

        // Wait for the first clock measurement: its upload (a ClockSample batch) uses the same endpoint, and must not
        // use up the one cut-off that is meant for the tap.
        await Expect(page.GetByText(MeasuredClock())).ToBeVisibleAsync();

        var cutOffs = 0;
        var fetchedOk = false;
        await page.RouteAsync("**/api/timing/events", async route =>
        {
            var request = route.Request;
            var isTapUpload = request.Method == "POST" && request.PostData?.Contains("\"type\":\"Tap\"", StringComparison.Ordinal) == true;
            // Interlocked: route handlers can run concurrently, and only the first tap upload may be cut off.
            if (!isTapUpload || Interlocked.CompareExchange(ref cutOffs, 1, 0) != 0)
            {
                await route.ContinueAsync();
                return;
            }

            // The upload reaches the server and is stored, but the phone never sees the answer.
            var response = await route.FetchAsync();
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
        var (server, _) = await StartServerAsync();
        var context = await NewContextAsync();
        var page = await OpenPhoneAsync(context, server);
        var uploaded = CaptureUploadedTaps(page);
        // The device needs one measurement of the first time base, so the new one can fall back to the wall clock.
        await Expect(page.GetByText(MeasuredClock())).ToBeVisibleAsync();

        await context.SetOfflineAsync(true);
        await TapButton(page).ClickAsync();
        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(1);

        await page.ReloadAsync();

        // The old entry comes back from IndexedDB, and the page still works.
        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(1);
        var before = TimingApi.NowMs();
        await TapButton(page).ClickAsync();
        var after = TimingApi.NowMs();
        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(2);

        // Spec 6.7: while the clock endpoint stays unreachable, the tap of the new time base has no sample of its own.
        await page.RouteAsync("**/api/clock", route => route.AbortAsync());
        await context.SetOfflineAsync(false);

        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(2);
        var overview = await TimingApi.WaitForTapsAsync(server, 2);
        // The newest tap of the device is the one of the new time base: approximate, but near the wall time.
        var newTap = overview.Taps.MaxBy(t => t.Seq)!;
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
        var (server, directory) = await StartServerAsync();
        var phone = await OpenPhoneAsync(await NewContextAsync(), server);
        var admin = await (await NewContextAsync()).NewPageAsync();
        await admin.GotoAsync(new Uri(server.BaseAddress, "timing").ToString());
        await Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Eingegangene Zeiten" })).ToBeVisibleAsync();
        await Expect(admin.GetByText("Noch keine Zeiten")).ToBeVisibleAsync();

        var port = server.Port;
        await server.StopAsync();
        await TapButton(phone).ClickAsync();
        await TapButton(phone).ClickAsync();
        await Expect(Entries(phone, "gespeichert")).ToHaveCountAsync(2);

        // Same data directory and same port: the origin of the phone page stays valid.
        var restarted = await RunningServer.StartAsync(directory, port);
        _cleanup.Add(restarted);

        await Expect(Entries(phone, "übertragen")).ToHaveCountAsync(2);
        await TimingApi.WaitForTapsAsync(restarted, 2);
        await Expect(admin.Locator("tbody tr")).ToHaveCountAsync(2);
    }

    // Case 5: two phones record side by side; their times stay separate and complete.
    [Fact]
    public async Task TwoPhones_AreStoredSeparately()
    {
        var (server, _) = await StartServerAsync();
        var first = await OpenPhoneAsync(await NewContextAsync(), server);
        var second = await OpenPhoneAsync(await NewContextAsync(), server);

        foreach (var phone in new[] { first, second })
        {
            for (var i = 0; i < 3; i++)
            {
                await TapButton(phone).ClickAsync();
            }
        }

        await Expect(Entries(first, "übertragen")).ToHaveCountAsync(3);
        await Expect(Entries(second, "übertragen")).ToHaveCountAsync(3);
        var overview = await TimingApi.WaitForTapsAsync(server, 6);
        var perDevice = overview.Taps.GroupBy(t => t.DeviceId).ToList();
        perDevice.Should().HaveCount(2);
        perDevice.Should().OnlyContain(g => g.Count() == 3);
    }

    // The frame of the admin interface: an address inside it works directly and after a reload, which only the real server
    // proves, and the chosen design stays. At the finish line there is no internet, so nothing may come from elsewhere.
    [Fact]
    public async Task Admin_KeepsPageAndDesign_WithoutInternet()
    {
        var (server, _) = await StartServerAsync();
        var laptop = await (await NewContextAsync(new() { ColorScheme = ColorScheme.Light })).NewPageAsync();
        var elsewhere = new List<string>();
        laptop.Request += (_, request) =>
        {
            if (new Uri(request.Url).Authority != server.BaseAddress.Authority)
            {
                elsewhere.Add(request.Url);
            }
        };
        await laptop.GotoAsync(new Uri(server.BaseAddress, "timing").ToString());
        await Expect(laptop.GetByRole(AriaRole.Heading, new() { Name = "Zeitnahme", Exact = true })).ToBeVisibleAsync();
        await Expect(laptop.Locator("body")).ToHaveCSSAsync("background-color", "rgb(255, 255, 255)");

        await laptop.GetByRole(AriaRole.Button, new() { Name = "Zur dunklen Ansicht wechseln" }).ClickAsync();
        await Expect(laptop.Locator("body")).ToHaveCSSAsync("background-color", "rgb(16, 18, 24)");
        await laptop.ReloadAsync();

        await Expect(laptop.GetByRole(AriaRole.Heading, new() { Name = "Zeitnahme", Exact = true })).ToBeVisibleAsync();
        await Expect(laptop.Locator("body")).ToHaveCSSAsync("background-color", "rgb(16, 18, 24)");
        await Expect(laptop.GetByRole(AriaRole.Button, new() { Name = "Zur hellen Ansicht wechseln" })).ToBeVisibleAsync();

        var help = laptop.Locator("#help");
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
        var entry = dialog.Locator("details").Filter(new() { Has = dialog.Page.GetByText(library, new() { Exact = true }) });
        await entry.Locator("summary").ClickAsync();
        await Expect(entry).ToContainTextAsync(text);
    }

    // The AGPL wants every user to find licence and source code. Only the built page shows whether both files are delivered and
    // whether the list holds what is shipped: the packages of page and server, but not the tools they are built with.
    [Fact]
    public async Task Admin_About_ShowsLicenceAndLibraries()
    {
        var (server, _) = await StartServerAsync();
        var laptop = await (await NewContextAsync(new() { ViewportSize = new() { Width = 320, Height = 640 } })).NewPageAsync();
        await laptop.GotoAsync(server.BaseAddress.ToString());
        var opener = laptop.GetByRole(AriaRole.Button, new() { Name = "Über RunnersDesk" });
        var dialog = AboutDialog(laptop);
        await Expect(opener).ToBeVisibleAsync();
        await Expect(dialog).ToBeHiddenAsync();

        await opener.FocusAsync();
        await laptop.Keyboard.PressAsync("Enter");
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Schließen" })).ToBeFocusedAsync();
        await Expect(dialog.GetByRole(AriaRole.Link, new() { Name = "Quellcode ansehen" }))
            .ToHaveAttributeAsync("href", new Regex("^https://.+[^/]$"));

        await ReadLicencesAsync(dialog, "Serilog", "Apache License");
        var libraries = await dialog.Locator("summary strong").AllTextContentsAsync();
        libraries.Should().Contain(["vue-router", "@fontsource-variable/archivo", "Npgsql", "SQLitePCLRaw.lib.e_sqlite3"])
            .And.NotContain(["vite", "Microsoft.EntityFrameworkCore.Design", "xunit.v3"]);
        (await laptop.EvaluateAsync<int>("document.documentElement.scrollWidth")).Should().BeLessThanOrEqualTo(320);

        await laptop.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(opener).ToBeFocusedAsync();
    }

    // At the finish line there may be no connection: the texts are on the phone, the version of the server is
    // simply missing, and a time that waits goes out while the dialog is still open.
    [Fact]
    public async Task Phone_About_WorksOffline_AndDoesNotStopSending()
    {
        var (server, _) = await StartServerAsync();
        var context = await NewContextAsync(new() { ViewportSize = new() { Width = 360, Height = 740 } });
        var page = await OpenPhoneAsync(context, server);
        var opener = page.GetByRole(AriaRole.Button, new() { Name = "Über RunnersDesk" });
        var dialog = AboutDialog(page);
        await Expect(dialog).ToBeHiddenAsync();
        await context.SetOfflineAsync(true);
        await TapButton(page).ClickAsync();
        await Expect(Entries(page, "gespeichert")).ToHaveCountAsync(1);

        await opener.ClickAsync();
        await Expect(dialog).ToContainTextAsync("Version ");
        await ReadLicencesAsync(dialog, "idb", "ISC License");
        var libraries = await dialog.Locator("summary strong").AllTextContentsAsync();
        // The page that was open had the texts already. After a reload they can only come from the service worker, provided that
        // the browser's ordinary cache is empty; that one would hide a missing file here, but keeps nothing reliably.
        await (await context.NewCDPSessionAsync(page)).SendAsync("Network.clearBrowserCache");
        await page.ReloadAsync();
        await opener.ClickAsync();
        await ReadLicencesAsync(dialog, "idb", "ISC License");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Zurück" }).ClickAsync();
        await Expect(dialog).Not.ToContainTextAsync("Server: ");
        await context.SetOfflineAsync(false);
        await TimingApi.WaitForTapsAsync(server, 1);
        await Expect(dialog).ToBeVisibleAsync();

        // One tap next to it is enough, and that tap must not count as a time.
        await page.Mouse.ClickAsync(180, 5);
        await Expect(dialog).ToBeHiddenAsync();
        await opener.ClickAsync();
        await Expect(dialog).ToContainTextAsync(new Regex(@"Server: \d+\.\d+\.\d+"));
        (await TimingApi.GetAsync(server)).Taps.Should().ContainSingle();

        // The service worker is built separately, so its libraries are named by hand in vite.config.ts. Each part of
        // Workbox leaves its name in the built file.
        using var client = new HttpClient { BaseAddress = new Uri(server.BaseAddress, "t/") };
        var worker = await client.GetStringAsync("sw.js", TestContext.Current.CancellationToken);
        var workbox = await client.GetStringAsync(WorkboxFile().Match(worker).Value + ".js", TestContext.Current.CancellationToken);
        var parts = WorkboxPart().Matches(workbox).Select(m => "workbox-" + m.Groups[1].Value).Distinct().ToList();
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
        var (server, _) = await StartServerAsync();
        var laptop = await (await NewContextAsync()).NewPageAsync();
        await laptop.GotoAsync(new Uri(server.BaseAddress, "timing").ToString());
        await Expect(laptop.GetByText("Handy oder Tablet verbinden")).ToBeVisibleAsync();
        await Expect(laptop.GetByText("Noch kein Gerät verbunden")).ToBeVisibleAsync();
        var address = await TimingApi.GetJoinAddressAsync(server);

        var first = await OpenPhoneAsync(await NewContextAsync(), server);
        first.Url.Should().Be(address.Split('#')[0], "the code must not stay in the address bar");
        await Expect(laptop.Locator(".devices li")).ToHaveCountAsync(1);
        var second = await OpenPhoneAsync(await NewContextAsync(), server);
        await Expect(laptop.Locator(".devices li")).ToHaveCountAsync(2);
        // Both sides show the same name, also after the laptop changed it.
        await Expect(first.Locator(".device")).ToHaveTextAsync("Gerät 1");
        await Expect(second.Locator(".device")).ToHaveTextAsync("Gerät 2");
        var firstEntry = laptop.Locator(".devices li").Filter(new() { HasText = "Gerät 1" });
        await firstEntry.GetByRole(AriaRole.Button, new() { Name = "Umbenennen" }).ClickAsync();
        await laptop.GetByRole(AriaRole.Textbox, new() { Name = "Name des Geräts" }).FillAsync("Ziel links");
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

    // ADR 0040: the browser hands over to the Android app. The app is the same page, but served from http://localhost, so
    // this proves that a real browser lets it reach the server with its key. Only Android itself is missing here: the test
    // puts the order where the app keeps it instead of opening the link.
    [Fact]
    public async Task AndroidApp_JoinsWithTheLinkOfTheBrowser_AsTheSameDevice()
    {
        var (server, _) = await StartServerAsync();
        var laptop = await (await NewContextAsync()).NewPageAsync();
        await laptop.GotoAsync(new Uri(server.BaseAddress, "timing").ToString());
        var phone = await OpenPhoneAsync(await NewContextAsync(new()
        {
            UserAgent = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Mobile Safari/537.36",
            ViewportSize = new() { Width = 400, Height = 800 },
        }), server);
        var button = phone.GetByRole(AriaRole.Link, new() { Name = "In der App öffnen" });
        await Expect(button).ToBeInViewportAsync();
        var link = (await button.GetAttributeAsync("href"))!;
        var values = System.Web.HttpUtility.ParseQueryString(link[link.IndexOf('?', StringComparison.Ordinal)..link.IndexOf('#', StringComparison.Ordinal)]);
        var order = System.Text.Json.JsonSerializer.Serialize(
            new { server = values["server"], code = values["code"], sameDeviceAs = values["device"] });

        var context = await NewContextAsync();
        // Chromium does not know where an answer made up by the test comes from and asks before it may reach this computer.
        await context.GrantPermissionsAsync(["local-network-access"]);
        await context.RouteAsync("http://localhost/**", async route =>
        {
            var file = await route.FetchAsync(new() { Url = new Uri(server.BaseAddress, new Uri(route.Request.Url).AbsolutePath).ToString() });
            await route.FulfillAsync(new() { Response = file });
        });
        await context.AddInitScriptAsync(
            $"window.Capacitor = {{ isNativePlatform: () => true }}; localStorage.setItem('runnersdesk.server', '{values["server"]}'); "
            + $"localStorage.setItem('runnersdesk.join', '{order}')");
        var app = await context.NewPageAsync();
        await app.GotoAsync("http://localhost/t/");

        await Expect(app.GetByText("Speicher in der App")).ToBeVisibleAsync();
        await Expect(app.Locator(".device")).ToHaveTextAsync("Gerät 1");
        await TapButton(app).ClickAsync();
        await Expect(Entries(app, "übertragen")).ToHaveCountAsync(1);
        await Expect(app.GetByText(MeasuredClock())).ToBeVisibleAsync();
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
        var (server, _) = await StartServerAsync();
        var context = await NewContextAsync();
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
        var page = await OpenPhoneAsync(context, server);
        // Wait for the first clock measurement; before it the tap would only be "Unsynced".
        await Expect(page.GetByText(MeasuredClock())).ToBeVisibleAsync();
        // Guards against a vacuous pass: the phone must really report its clock as about 7 s ahead of the server.
        await Expect(page.GetByText(new Regex(@"^Uhr: -(6,9|7,0)\d s"))).ToBeVisibleAsync();

        var before = TimingApi.NowMs();
        await TapButton(page).ClickAsync();
        var after = TimingApi.NowMs();

        var tap = (await TimingApi.WaitForTapsAsync(server, 1)).Taps.Single();
        tap.Precision.Should().Be("Exact");
        tap.ServerTime.Should().BeInRange(before - 250, after + 250);
    }

    // Spike of 22.12.2026: in a secure context (HTTPS or localhost) the page can keep the screen on by itself.
    [Fact]
    public async Task SecureContext_KeepsScreenOn_AlsoAfterReturningToThePage()
    {
        var (server, _) = await StartServerAsync();
        var context = await NewContextAsync();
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
        var page = await OpenPhoneAsync(context, server);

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
        var (server, _) = await StartServerAsync();
        var context = await NewContextAsync();
        var page = await OpenPhoneAsync(context, server);

        var app = await page.EvaluateAsync<JsonElement>("""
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
        var icons = app.GetProperty("icons").EnumerateArray()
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
