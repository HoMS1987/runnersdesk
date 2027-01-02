using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace RunnersDesk.EndToEnd.Tests;

/// <content>
/// Measures every page against WCAG 2.2 level AA (A-119) with axe-core: contrast, names for screen readers, size of what is pressed.
/// A program finds only a part of all barriers; what people have to try is in <c>docs/handtests/bedienung.md</c>.
/// </content>
public sealed partial class TimingBrowserTests
{
    /// <summary>The wide size is the laptop of the design; the narrow one is the same window magnified four times (WCAG 1.4.10).</summary>
    private static readonly PageViewportSizeResult[] MeasuredSizes = [new() { Width = 1280, Height = 620 }, new() { Width = 320, Height = 640 }];

    // Proves that the measuring works at all; without it, a script that does not run would look like pages without faults.
    [Fact]
    public async Task Barriers_OnAPageWithFaults_AreFound()
    {
        IPage page = await (await NewContextAsync()).NewPageAsync();
        await page.SetContentAsync("<main><h1>Test</h1><p style='color: #bbb; background: #fff'>zu blass</p><button></button><div style='width: 2000px'>breit</div></main>");

        (await FindBarriersAsync(page, "faults")).Should().Contain(b => b.Contains("color-contrast")).And.Contain(b => b.Contains("button-name")).And.Contain(b => b.Contains("sideways"));
    }

    [Fact]
    public async Task RunnerPages_HaveNoBarriers()
    {
        (RunningServer server, string _) = await StartServerAsync();
        List<string> barriers = [];
        IPage page = await OpenLaptopAsync(server);
        await AddPastEventAsync(page, server);
        foreach ((string path, string sign) in new[] { ("runners", ".tidy"), ("runners/tidy", "tbody tr"), ("settings/runners", "select") })
        {
            await page.GotoAsync(new Uri(server.BaseAddress, path).ToString());
            await Expect(page.Locator(sign).First).ToBeVisibleAsync();
            barriers.AddRange(await FindBarriersAsync(page, path));
        }

        await page.GotoAsync(new Uri(server.BaseAddress, "runners").ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Läufer (Excel)" }).ClickAsync();
        await Expect(page.GetByLabel("Wer soll in die Datei?")).ToBeFocusedAsync();
        barriers.AddRange(await FindBarriersAsync(page, "runners for Excel"));

        await page.GotoAsync(new Uri(server.BaseAddress, "runners/tidy").ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Daten von 2 Läufern löschen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "tidying up"));
        await page.Keyboard.PressAsync("Escape");

        await page.GetByRole(AriaRole.Link, new() { Name = "Probe, Kim" }).ClickAsync();
        await Expect(page.Locator("tbody tr")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "person"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Daten ausgeben" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "giving out data"));

        // With a logo and a light colour, because then everything is there and hardest to read.
        await page.GotoAsync(new Uri(server.BaseAddress, "settings/club").ToString());
        await page.Locator("input[type=file]").SetInputFilesAsync(LogoFile());
        await page.GetByRole(AriaRole.Button, new() { Name = "Gelb" }).ClickAsync();
        await Expect(page.Locator("#club-color-hint")).ToContainTextAsync("zu hell");
        barriers.AddRange(await FindBarriersAsync(page, "design of the club"));

        await page.GotoAsync(new Uri(server.BaseAddress, "settings/certificates").ToString());
        await AddCertificateDesignAsync(page, server);
        barriers.AddRange(await FindBarriersAsync(page, "designing a certificate"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Anna Muster" }).ClickAsync();
        await page.GetByLabel("Text", new() { Exact = true }).FillAsync("[Unbekannt]");
        barriers.AddRange(await FindBarriersAsync(page, "a field of a certificate"));
        await page.GetByRole(AriaRole.Link, new() { Name = "Zurück zu allen Vorlagen" }).ClickAsync();
        await Expect(page.Locator(".small svg")).ToHaveCountAsync(2);
        barriers.AddRange(await FindBarriersAsync(page, "certificates"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Neue Vorlage" }).ClickAsync();
        barriers.AddRange(await FindBarriersAsync(page, "a new certificate"));
        await page.Keyboard.PressAsync("Escape");

        await page.GotoAsync(new Uri(server.BaseAddress, "settings/age-classes").ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Eigene Altersklassen" }).ClickAsync();
        await page.GetByLabel("Name", new() { Exact = true }).FillAsync("Unsere Klassen");
        barriers.AddRange(await FindBarriersAsync(page, "new age classes"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Anlegen" }).ClickAsync();
        // With a mistake, because then everything is there.
        await page.GetByLabel("Ab Alter: W30").FillAsync("35");
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("In diesem Alter beginnt schon eine andere Klasse.");
        barriers.AddRange(await FindBarriersAsync(page, "editing age classes"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Klasse hinzufügen" }).ClickAsync();
        await page.GetByLabel("Ab welchem Alter?").FillAsync("25");
        barriers.AddRange(await FindBarriersAsync(page, "adding an age class"));
        await page.Keyboard.PressAsync("Escape");
        await page.GetByRole(AriaRole.Link, new() { Name = "Zurück zu den Altersklassen" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Änderungen verwerfen" }).ClickAsync();
        await Expect(page.Locator("#own-classes")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "age classes"));

        await AddRunnersWithClubsAsync(page, server);
        await page.GotoAsync(new Uri(server.BaseAddress, "runners/clubs").ToString());
        await Expect(page.Locator(".suggestion")).ToHaveCountAsync(2);
        barriers.AddRange(await FindBarriersAsync(page, "clubs"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Zusammenführen" }).First.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "joining clubs"));
        await page.Keyboard.PressAsync("Escape");
        await page.GetByRole(AriaRole.Button, new() { Name = "Umbenennen" }).First.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "renaming a club"));

        barriers.Should().BeEmpty();
    }

    [Fact]
    public async Task PracticePages_HaveNoBarriers()
    {
        (RunningServer server, string _) = await StartServerAsync();
        List<string> barriers = [];
        IPage page = await OpenLaptopAsync(server);
        await page.GotoAsync(new Uri(server.BaseAddress, "events").ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Übungslauf anlegen" }).ClickAsync();
        barriers.AddRange(await FindBarriersAsync(page, "creating the practice event"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Anlegen", Exact = true }).ClickAsync();
        await Expect(page.Locator(".next h2")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "practice event"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Übung löschen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "deleting the practice event"));

        foreach ((string path, string sign) in new[] { ("events", "tbody .mark"), ("settings/practice", "#practice-offered") })
        {
            await page.GotoAsync(new Uri(server.BaseAddress, path).ToString());
            await Expect(page.Locator(sign)).ToBeVisibleAsync();
            barriers.AddRange(await FindBarriersAsync(page, path));
        }

        barriers.Should().BeEmpty();
    }

    [Fact]
    public async Task LaptopPages_HaveNoBarriers()
    {
        (RunningServer server, string _) = await StartServerAsync();
        List<string> barriers = [];
        IPage stranger = await (await NewContextAsync()).NewPageAsync();
        await stranger.GotoAsync(server.BaseAddress.ToString());
        await Expect(stranger.Locator("#club")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(stranger, "setup"));
        // With a device and a time, because their row and the table are the widest things on the page.
        IPage phone = await OpenPhoneAsync(await NewContextAsync(), server);
        await TapButton(phone).ClickAsync();
        await TimingApi.WaitForTapsAsync(server, 1);

        IPage page = await OpenLaptopAsync(server);
        string open = await AddEventAsync(page, server), prepare = open + "/prepare", registrations = open + "/registrations";
        foreach ((string path, string sign) in new[]
        {
            ("", "main h2"), ("events", "tbody tr"), (open, ".next h2"), (prepare, "tbody tr"), (registrations, "tbody tr"), (registrations + "/new", "form"), ("timing", "tbody tr"), ("settings/users", ".rows button"), ("settings/users/rules", "form"), ("settings/backup", "main h2"),
            ("settings/backup/retention", "form"), ("settings/backup/recovery-key", "main button"), ("forgot", "form"), ("invite", "h1"),
        })
        {
            await page.GotoAsync(new Uri(server.BaseAddress, path).ToString());
            await Expect(page.Locator(sign).First).ToBeVisibleAsync();
            barriers.AddRange(await FindBarriersAsync(page, path));
        }

        await page.GotoAsync(new Uri(server.BaseAddress, prepare).ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Ändern: Halbmarathon" }).ClickAsync();
        // With a mistake, because its colour and text are the hardest to read.
        await page.GetByLabel("Strecke (freiwillig)").FillAsync("weit");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".invalid")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "race"));

        await page.GotoAsync(new Uri(server.BaseAddress, registrations).ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Ändern: Muster-Beispielhausen, Anna Katharina" }).ClickAsync();
        await page.GetByLabel("Vorname").FillAsync("");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".invalid").First).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "registration"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Meldung entfernen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        barriers.AddRange(await FindBarriersAsync(page, "remove"));

        await page.GotoAsync(new Uri(server.BaseAddress, registrations).ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Startliste (PDF)" }).ClickAsync();
        await page.GetByLabel("Namen von Kindern und Jugendlichen ausblenden").CheckAsync();
        barriers.AddRange(await FindBarriersAsync(page, "start list"));

        await page.GotoAsync(new Uri(server.BaseAddress, registrations + "/new").ToString());
        await page.GetByLabel("Vorname").FillAsync("Anna");
        await page.GetByLabel("Nachname").FillAsync("Muster");
        await Expect(page.GetByText("Schon in dieser Veranstaltung")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "known"));

        await page.GotoAsync(new Uri(server.BaseAddress, registrations + "/file").ToString());
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Datei mit den Meldungen" })).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "file"));
        await page.Locator("input[type=file]").SetInputFilesAsync(PeopleFile());
        await page.GetByLabel("Bedeutung der Spalte Verein").SelectOptionAsync("Wohnort");
        await page.GetByLabel("Bedeutung der Spalte Lauf").SelectOptionAsync("Verein");
        await page.GetByLabel("Bedeutung der Spalte Verein").SelectOptionAsync("Verein");
        await Expect(page.Locator(".moved")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "columns"));
        await page.GetByLabel("Bedeutung der Spalte Lauf").SelectOptionAsync("Wettbewerb");
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter: prüfen" }).ClickAsync();
        await Expect(page.Locator(".races")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "rows"));
        await page.GetByLabel("„Halber“ in der Datei bedeutet").SelectOptionAsync("Halbmarathon");
        await page.GetByRole(AriaRole.Button, new() { Name = "2 Meldungen übernehmen" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Einlesen rückgängig machen" }).ClickAsync();
        barriers.AddRange(await FindBarriersAsync(page, "undo"));

        await AddPersonAsync(page, server, registrations, "Kim", "Probe");
        await AddPersonAsync(page, server, registrations, "Özlem", "Öhm");
        await page.GotoAsync(new Uri(server.BaseAddress, registrations + "/numbers").ToString());
        await page.GetByLabel("Ja, die Nummern stehen fest").CheckAsync();
        barriers.AddRange(await FindBarriersAsync(page, "fixed numbers"));
        await page.GetByLabel("Nein, RunnersDesk soll sie vergeben").CheckAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Beispiele" })).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "numbers"));
        await page.GetByLabel("Erste Nummer für Halbmarathon").FillAsync("0");
        await Expect(page.Locator(".invalid")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "wrong number"));
        await page.GetByLabel("Erste Nummer für Halbmarathon").FillAsync("20");
        await page.GetByRole(AriaRole.Button, new() { Name = "Nummern vergeben" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Zur Meldeliste" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Vergabe zurücknehmen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "taking numbers back"));

        await page.GotoAsync(new Uri(server.BaseAddress, open + "/times/file").ToString());
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Datei mit den Zeiten" })).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "file with times"));
        await page.Locator("input[type=file]").SetInputFilesAsync(new FilePayload
        {
            Name = "zeiten.csv",
            MimeType = "text/csv",
            // Somebody with two times, a number that is right and one nobody has.
            Buffer = System.Text.Encoding.UTF8.GetBytes("Nr.;Zeit\n48;11:46:05\n20;11:47:00\n20;11:48:00\n99;11:50:00\n"),
        });
        await page.GetByLabel("Uhrzeiten, z. B. 10:48:42").CheckAsync();
        await page.GetByLabel("Uhr im Ziel ging vor um (Sekunden)").FillAsync("viel");
        await page.GetByLabel("Tatsächlicher Start Halbmarathon").FillAsync("10:02:00");
        barriers.AddRange(await FindBarriersAsync(page, "wrong clock"));
        await page.GetByLabel("Uhr im Ziel ging vor um (Sekunden)").FillAsync("0");
        await page.GetByLabel("Uhr im Ziel ging vor um (Sekunden)").BlurAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Mehrere Zeiten für eine Startnummer" })).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "times"));
        await page.GetByRole(AriaRole.Button, new() { Name = "1 Zeit übernehmen" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Nicht übernommene Zeiten ansehen (2)" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "times left out"));

        await page.GotoAsync(new Uri(server.BaseAddress, open + "/times/open").ToString());
        await page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Zeit eintragen für") }).First.ClickAsync();
        await page.GetByLabel("Laufzeit").FillAsync("viel");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".invalid")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "wrong time"));
        // The same time as the one from the file, which finished at 11:46:05 after a start at 10:02:00.
        await page.GetByLabel("Laufzeit").FillAsync("1:44:05");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Gleiche Zeit" })).ToBeVisibleAsync();
        await page.GetByLabel("Entscheidung für").First.SelectOptionAsync("Disqualifiziert");
        await Expect(page.GetByLabel("Grund (freiwillig)")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "open cases"));

        await page.GotoAsync(new Uri(server.BaseAddress, open + "/results").ToString());
        await Expect(page.GetByRole(AriaRole.Table)).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "results"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Ergebnisliste (PDF)" }).ClickAsync();
        await page.GetByLabel("Namen von Kindern und Jugendlichen ausblenden").CheckAsync();
        barriers.AddRange(await FindBarriersAsync(page, "result list"));
        await page.Keyboard.PressAsync("Escape");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ergebnisliste (Excel)" }).ClickAsync();
        barriers.AddRange(await FindBarriersAsync(page, "results for Excel"));
        await page.Keyboard.PressAsync("Escape");
        await page.GetByRole(AriaRole.Button, new() { Name = "Urkunden (PDF)" }).ClickAsync();
        barriers.AddRange(await FindBarriersAsync(page, "certificates"));
        await page.Keyboard.PressAsync("Escape");
        await page.GetByRole(AriaRole.Button, new() { Name = "Jemanden disqualifizieren" }).ClickAsync();
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("dialog[open] .invalid")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "disqualify"));

        await page.GotoAsync(new Uri(server.BaseAddress, open + "/closing").ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Veranstaltung abschließen" }).ClickAsync();
        barriers.AddRange(await FindBarriersAsync(page, "close"));
        await page.GetByRole(AriaRole.Dialog).Locator("button.primary").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Doch noch ein Fehler?" })).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "closed"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Wieder öffnen" }).ClickAsync();
        barriers.AddRange(await FindBarriersAsync(page, "reopen"));

        await page.GotoAsync(server.BaseAddress.ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Menü" }).ClickAsync();
        barriers.AddRange(await FindBarriersAsync(page, "menu"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Hilfe zu dieser Seite" }).ClickAsync();
        barriers.AddRange(await FindBarriersAsync(page, "help"));

        // As one text, because the message for a list names only its first item.
        string.Join("\n", barriers).Should().BeEmpty();
    }

    [Fact]
    public async Task PhonePage_HasNoBarriers()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await (await NewContextAsync()).NewPageAsync();
        await page.GotoAsync(new Uri(server.BaseAddress, "t/").ToString());
        await Expect(page.Locator("#join-code")).ToBeVisibleAsync();
        List<string> barriers = await FindBarriersAsync(page, "without access");
        page = await OpenPhoneAsync(await NewContextAsync(), server);
        await TapButton(page).ClickAsync();
        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(1);
        barriers.AddRange(await FindBarriersAsync(page, "with a time"));
        await page.Locator("button.open-menu").ClickAsync();
        barriers.AddRange(await FindBarriersAsync(page, "menu"));
        await page.Locator("button.open-log").ClickAsync();
        await Expect(page.Locator(".log textarea")).ToBeVisibleAsync();
        barriers.AddRange(await FindBarriersAsync(page, "log"));

        // As one text, because the message for a list names only its first item.
        string.Join("\n", barriers).Should().BeEmpty();
    }

    // Everything on the way of a time works with the keyboard, which is also how switches and voice control press things.
    [Fact]
    public async Task PhonePage_WithTheKeyboard_TakesTimesAndGivesTheFocusBack()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenPhoneAsync(await NewContextAsync(), server);

        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator("button.open-menu")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(TapButton(page)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Space");
        await Expect(Entries(page, "übertragen")).ToHaveCountAsync(2);

        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator(".log textarea")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("button.open-menu")).ToBeFocusedAsync();
    }

    /// <summary>Measures the page as it is now, wide and narrow, in the light and the dark design.</summary>
    /// <param name="page">The page. Its size and design are different afterwards.</param>
    /// <param name="name">What the page is called in the result.</param>
    /// <returns>One line for each fault; empty if there is none.</returns>
    private static async Task<List<string>> FindBarriersAsync(IPage page, string name)
    {
        List<string> barriers = [];
        string axe = await File.ReadAllTextAsync(
            Path.Combine(RunningServer.FindRepositoryRoot(), "src", "RunnersDesk.Admin", "node_modules", "axe-core", "axe.min.js"), TestContext.Current.CancellationToken);
        await page.EvaluateAsync(axe);
        foreach (PageViewportSizeResult size in MeasuredSizes)
        {
            await page.SetViewportSizeAsync(size.Width, size.Height);
            foreach (ColorScheme design in new[] { ColorScheme.Light, ColorScheme.Dark })
            {
                // A colour in the middle of an animation says nothing.
                await page.EmulateMediaAsync(new() { ColorScheme = design, ReducedMotion = ReducedMotion.Reduce });
                string where = $"{name}, {size.Width} px, {design}";
                // One line for each element: the rule, the element and what is wrong with it.
                string[] faults = await page.EvaluateAsync<string[]>(
                    """
                    async () => {
                      const result = await axe.run(document, { runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice'] })
                      return result.violations.flatMap((rule) => rule.nodes.map((node) => `${rule.id} at ${node.target.join(' ')}: ${node.failureSummary}`))
                    }
                    """);
                barriers.AddRange(faults.Select(fault => $"{where}: {fault}"));
                int tooWide = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - innerWidth");
                if (tooWide > 0)
                {
                    barriers.Add($"{where}: scrolls sideways by {tooWide} px");
                }
            }
        }

        return barriers;
    }
}
