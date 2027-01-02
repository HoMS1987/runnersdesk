using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using RunnersDesk.Server.Import;
using static Microsoft.Playwright.Assertions;

namespace RunnersDesk.EndToEnd.Tests;

/// <content>Creates and prepares an event as the club does it, with the fields and dialogs of a real browser.</content>
public sealed partial class TimingBrowserTests
{
    // Only a real field for a date reports the years 0002, 0020 and 0202 while somebody types 2028.
    [Fact]
    public async Task NewEvent_IsPreparedWithTheKeyboardAndStaysAfterAReload()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        await page.GetByRole(AriaRole.Link, new() { Name = "Veranstaltungen", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Neue Veranstaltung" }).ClickAsync();
        await Expect(page.GetByLabel("Name")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Herbstlauf 2027");
        await page.GetByLabel("Tag").FillAsync("2027-10-09");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Vorbereiten" })).ToBeVisibleAsync();
        await Expect(page.Locator("header a.event")).ToHaveTextAsync("Herbstlauf 2027");
        List<string> sent = [];
        page.Request += (_, request) =>
        {
            if (request.Method == "PATCH") sent.Add(request.PostData ?? "");
        };

        await page.GetByLabel("Tag").FocusAsync();
        // The year is the last part in every language.
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.TypeAsync("2028");
        await Expect(page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Status)).ToContainTextAsync("„Tag“ ist gespeichert.");
        sent.Should().Equal("""{"day":"2028-10-09"}""");

        await page.GetByRole(AriaRole.Button, new() { Name = "Wettbewerb hinzufügen" }).ClickAsync();
        await Expect(page.Locator("#race-name")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("10 km");
        await page.GetByLabel("Strecke (freiwillig)").FillAsync("10.000");
        await page.GetByLabel("Geplanter Start").FillAsync("10:00");
        await page.Keyboard.PressAsync("Enter");
        ILocator race = page.GetByRole(AriaRole.Row).Filter(new() { HasText = "10 km" });
        await Expect(race).ToContainTextAsync("10.000 m");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ändern: 10 km" }).ClickAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Ändern: 10 km" })).ToBeFocusedAsync();

        await page.ReloadAsync();
        await Expect(page.GetByLabel("Tag")).ToHaveValueAsync("2028-10-09");
        await Expect(race).ToContainTextAsync("10:00");
        await page.Locator("header a.event").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Herbstlauf 2027" })).ToContainTextAsync("Mo., 09.10.2028");

        await page.GetByRole(AriaRole.Link, new() { Name = "Herbstlauf 2027" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Als Nächstes: Meldungen aufnehmen" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Vorbereiten" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Veranstaltung löschen" }).ClickAsync();
        // Enter by habit must not delete anything.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        (await FindBarriersAsync(page, "delete")).Should().BeEmpty();
        await page.GetByRole(AriaRole.Button, new() { Name = "Löschen", Exact = true }).ClickAsync();
        await Expect(page.Locator(".notice > .message")).ToContainTextAsync("„Herbstlauf 2027“ ist gelöscht.");
        await Expect(page.GetByText("Es gibt noch keine Veranstaltung.")).ToBeVisibleAsync();
    }

    // From the list to the prepared event with the keyboard alone.
    [Fact]
    public async Task NewEvent_TakesOverTheRacesOfAnEarlierOne()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        await AddEventAsync(page, server);
        await page.GotoAsync(new Uri(server.BaseAddress, "events").ToString());
        // Before the list is there, the dialog has no templates to offer.
        await Expect(page.Locator("tbody tr")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Neue Veranstaltung" }).ClickAsync();
        // Nobody misses it: it has the focus.
        ILocator template = page.GetByLabel("Vorlage (freiwillig)");
        await Expect(template).ToBeFocusedAsync();
        await template.SelectOptionAsync("Herbstlauf der Lauffreundinnen und Lauffreunde 2027");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToContainTextAsync("Halbmarathon (Start 10:00 Uhr) und Bambinilauf rund um den Sportplatz");
        await Expect(page.GetByLabel("Name")).ToHaveValueAsync("Herbstlauf der Lauffreundinnen und Lauffreunde 2028");
        await Expect(page.GetByLabel("Tag")).ToHaveValueAsync("2028-10-07");
        (await FindBarriersAsync(page, "template")).Should().BeEmpty();

        await page.GetByLabel("Name").PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Vorbereiten" })).ToBeVisibleAsync();
        await Expect(page.Locator(".notice > .message")).ToContainTextAsync("Schau bitte kurz, ob Strecken und Startzeiten noch stimmen.");
        await Expect(page.Locator("tbody tr")).ToHaveCountAsync(2);
        await Expect(page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Halbmarathon" })).ToContainTextAsync("21.097 m");
        // Nobody is registered yet, so it can still be deleted.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Veranstaltung löschen" })).ToBeVisibleAsync();
    }

    // The way of somebody with a pile of paper: only the keyboard, one registration after the other.
    [Fact]
    public async Task Registrations_AreTypedWithTheKeyboardChangedAndRemoved()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string open = await AddEventAsync(page, server);
        await page.GotoAsync(new Uri(server.BaseAddress, open + "/registrations/new").ToString());
        await Expect(page.GetByLabel("Wettbewerb")).ToBeFocusedAsync();
        await page.GetByLabel("Wettbewerb").SelectOptionAsync("Halbmarathon");
        foreach (string[] person in new[] { new[] { "Kim", "Probe", "1990" }, ["Özlem", "Test", "03.10.1987"] })
        {
            await page.GetByLabel("Vorname").FocusAsync();
            foreach (string text in person)
            {
                await page.Keyboard.TypeAsync(text);
                await page.Keyboard.PressAsync("Tab");
            }

            await page.GetByLabel("Startnummer").FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync($"{person[0]} {person[1]} ist für Halbmarathon gemeldet.");
            await Expect(page.GetByLabel("Vorname")).ToBeFocusedAsync();
            await Expect(page.GetByLabel("Vorname")).ToHaveValueAsync("");
        }

        await page.GetByRole(AriaRole.Link, new() { Name = "Zur Meldeliste" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("3 Meldungen: Halbmarathon 3");
        ILocator names = page.Locator("tbody tr td:nth-child(2)");
        await Expect(names).ToHaveTextAsync(["Muster-Beispielhausen, Anna Katharina", "Probe, Kim", "Test, Özlem"]);

        await page.GetByRole(AriaRole.Button, new() { Name = "Startliste (PDF)" }).ClickAsync();
        await page.GetByLabel("Wofür ist die Liste?").SelectOptionAsync("Für die Ausgabe");
        await SavePdfAsync(page, "Herbstlauf der Lauffreundinnen und Lauffreunde 2027, Startliste für die Ausgabe.pdf");
        await page.GetByRole(AriaRole.Button, new() { Name = "Meldeliste (Excel)" }).ClickAsync();
        TableSheet registrations = await SaveExcelAsync(page, "Herbstlauf der Lauffreundinnen und Lauffreunde 2027, Meldeliste.xlsx");
        registrations.Rows.Select(row => row.Cells[1]).Should().Equal("Nachname", "Muster-Beispielhausen", "Probe", "Test");

        await page.GetByLabel("Suchen").FillAsync("ozlem");
        await Expect(names).ToHaveTextAsync(["Test, Özlem"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ändern: Test, Özlem" }).ClickAsync();
        await Expect(page.GetByLabel("Jahrgang oder Geburtsdatum")).ToHaveValueAsync("03.10.1987");
        await page.GetByLabel("Geschlecht").SelectOptionAsync("weiblich");
        await page.GetByLabel("Startnummer", new() { Exact = true }).FillAsync("12");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Test, Özlem" })).ToContainTextAsync("W40");

        await page.GetByRole(AriaRole.Button, new() { Name = "Ändern: Test, Özlem" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Meldung entfernen" }).ClickAsync();
        // Enter by habit must not remove anything.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Entfernen", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("Die Meldung ist entfernt: Özlem Test.");
        await page.ReloadAsync();
        await Expect(names).ToHaveTextAsync(["Muster-Beispielhausen, Anna Katharina", "Probe, Kim"]);
    }

    // Only a real browser scrolls. In a long list nobody knows any more what a column means once its heading has gone.
    [Fact]
    public async Task Registrations_OfManyPeople_KeepTheHeadingsInViewAndNoButtonBelowThem()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string list = await AddEventAsync(page, server) + "/registrations";
        for (int i = 10; i < 50; i++)
        {
            await AddPersonAsync(page, server, list, "Kim", $"Probe{i}");
        }

        await page.GotoAsync(new Uri(server.BaseAddress, list).ToString());
        ILocator buttons = page.Locator("tbody button");
        await Expect(buttons).ToHaveCountAsync(41);
        await buttons.Last.FocusAsync();

        // What somebody sees in the middle of the heading: the heading itself, not a row above it.
        bool isVisible = await page.GetByRole(AriaRole.Columnheader, new() { Name = "Jahrgang" }).EvaluateAsync<bool>(
            "th => { const box = th.getBoundingClientRect(); return document.elementFromPoint(box.x + 5, box.y + box.height / 2) === th }");
        isVisible.Should().BeTrue();
        // Without a gap above it, in which rows would still be seen.
        double gap = await page.EvaluateAsync<double>(
            "() => document.querySelector('th').getBoundingClientRect().top - document.querySelector('main').getBoundingClientRect().top");
        gap.Should().BeApproximately(0, 1);

        // Backwards with the keyboard the list scrolls up below the heading. The button with the focus must not end up under it.
        for (int i = 0; i < 30; i++)
        {
            await page.Keyboard.PressAsync("Shift+Tab");
            double distance = await page.EvaluateAsync<double>(
                "() => document.activeElement.getBoundingClientRect().top - document.querySelector('th').getBoundingClientRect().bottom");
            distance.Should().BeGreaterThanOrEqualTo(0);
        }
    }

    // Only a real browser hands over a file. Locking takes the page away, and half the work must not be lost with it.
    [Fact]
    public async Task RegistrationFile_IsCheckedTakenOverAndUndone()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string list = await AddEventAsync(page, server) + "/registrations";
        await page.GotoAsync(new Uri(server.BaseAddress, list).ToString());
        await page.GetByRole(AriaRole.Link, new() { Name = "Datei einlesen" }).ClickAsync();
        await page.Locator("input[type=file]").SetInputFilesAsync(PeopleFile());
        await Expect(page.GetByLabel("Bedeutung der Spalte Jg.")).ToHaveValueAsync("Birth");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeFocusedAsync();
        // The club of the file is not wanted here.
        await page.GetByLabel("Bedeutung der Spalte Verein").SelectOptionAsync("Nicht übernehmen");
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter: prüfen" }).ClickAsync();
        await page.GetByLabel("„Halber“ in der Datei bedeutet").SelectOptionAsync("Halbmarathon");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "2 Meldungen übernehmen" })).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Sperren", Exact = true }).ClickAsync();
        await Expect(page.GetByText("Probe")).ToHaveCountAsync(0);
        // Leads back to the page from before.
        await UnlockAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "2 Meldungen übernehmen" }).ClickAsync();

        ILocator names = page.Locator("tbody tr td:nth-child(2)");
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("meldungen.csv eingelesen heute");
        await Expect(names).ToHaveTextAsync(["Muster-Beispielhausen, Anna Katharina", "Probe, Kim", "Test, Özlem"]);
        await Expect(page.GetByText("SV Musterdorf")).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Button, new() { Name = "Einlesen rückgängig machen" }).ClickAsync();
        // Enter by habit must not undo anything.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Rückgängig machen", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("ist rückgängig gemacht");
        await page.ReloadAsync();
        await Expect(names).ToHaveTextAsync(["Muster-Beispielhausen, Anna Katharina"]);
    }

    // The numbers on the page are those in the list afterwards, and nothing is chosen beforehand.
    [Fact]
    public async Task StartNumbers_AreGivenOutInTheOrderOfTheNames()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string list = await AddEventAsync(page, server) + "/registrations";
        await AddPersonAsync(page, server, list, "Kim", "Probe");
        await AddPersonAsync(page, server, list, "Özlem", "Öhm");
        await page.GotoAsync(new Uri(server.BaseAddress, list).ToString());
        await page.GetByLabel("Nur ohne Startnummer (2)").CheckAsync();
        ILocator names = page.Locator("tbody tr td:nth-child(2)");
        await Expect(names).ToHaveTextAsync(["Öhm, Özlem", "Probe, Kim"]);

        await page.GetByRole(AriaRole.Link, new() { Name = "Startnummern vergeben" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Radio, new() { Checked = true })).ToHaveCountAsync(0);
        await page.GetByLabel("Nein, RunnersDesk soll sie vergeben").CheckAsync();
        await page.GetByLabel("Erste Nummer für Halbmarathon").FillAsync("20");
        await page.GetByRole(AriaRole.Button, new() { Name = "2 Nummern vergeben" }).ClickAsync();
        // The overview says that this step is done and leads back to the list.
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Als Nächstes: Lauftag" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Zur Meldeliste" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Öhm, Özlem" })).ToContainTextAsync("20");
        await Expect(page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Probe, Kim" })).ToContainTextAsync("21");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Startnummern vergeben" })).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Button, new() { Name = "Vergabe zurücknehmen" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Zurücknehmen" }).ClickAsync();
        await Expect(page.GetByLabel("Nur ohne Startnummer (2)")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Startnummern vergeben" })).ToBeVisibleAsync();
    }

    // From the overview somebody gets to exactly those it has counted. The people here have neither a year of birth nor a gender.
    [Fact]
    public async Task EventOverview_LeadsToTheNextStepAndToWhatIsMissing()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string open = await AddEventAsync(page, server);
        await AddPersonAsync(page, server, open + "/registrations", "Kim", "Probe");
        await page.GotoAsync(new Uri(server.BaseAddress, "events").ToString());
        await page.Locator("tbody a").First.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Als Nächstes: Startnummern vergeben" })).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Ansehen: 1 Meldung ohne Altersklasse" }).ClickAsync();

        await Expect(page.GetByLabel("Nur ohne Altersklasse (1)")).ToBeCheckedAsync();
        await Expect(page.Locator("tbody tr td:nth-child(2)")).ToHaveTextAsync(["Probe, Kim"]);
        await page.GetByLabel("Nur ohne Altersklasse (1)").UncheckAsync();
        await Expect(page.Locator("tbody tr")).ToHaveCountAsync(2);
    }

    // One has a time from the file. The other one gets the same time by hand, and a third one did not start.
    [Fact]
    public async Task OpenCases_AreDecidedOneByOneAndStayDecided()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string open = await AddEventAsync(page, server);
        await AddPersonAsync(page, server, open + "/registrations", "Kim", "Probe");
        await AddPersonAsync(page, server, open + "/registrations", "Robin", "Test");
        await page.GotoAsync(new Uri(server.BaseAddress, open + "/times/file").ToString());
        await page.Locator("input[type=file]").SetInputFilesAsync(TimesFile());
        await page.GetByLabel("Uhrzeiten, z. B. 10:48:42").CheckAsync();
        await page.GetByLabel("Tatsächlicher Start Halbmarathon").FillAsync("10:02:00");
        await page.GetByLabel("Tatsächlicher Start Halbmarathon").BlurAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "1 Zeit übernehmen" }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Offene Fälle klären" }).ClickAsync();
        ILocator left = page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Status);
        await Expect(left).ToHaveTextAsync("Noch 2 Fälle offen.");
        await page.GetByLabel("Entscheidung für Robin Test").SelectOptionAsync("Nicht gestartet");
        await Expect(left).ToHaveTextAsync("Noch 1 Fall offen.");
        await page.GetByRole(AriaRole.Button, new() { Name = "Zeit eintragen für Kim Probe" }).ClickAsync();
        await page.GetByLabel("Laufzeit").FillAsync("1:44:05");
        await page.Keyboard.PressAsync("Enter");
        ILocator first = page.GetByLabel("Halbmarathon, 1:44:05: Wer war zuerst im Ziel?");
        await first.SelectOptionAsync("Gemeinsamer Platz");
        await Expect(left).ToHaveTextAsync("Es ist nichts offen.");

        await page.ReloadAsync();
        await Expect(first).ToHaveValueAsync("shared");
        await Expect(page.GetByLabel("Entscheidung für Robin Test")).ToHaveValueAsync("DidNotStart");
        await page.GetByRole(AriaRole.Link, new() { Name = "Weiter zur Übersicht" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Als Nächstes: Auswertung" })).ToBeVisibleAsync();
    }

    // Only a real browser saves a file. Anna is first until she is disqualified.
    [Fact]
    public async Task Results_BecomePdfsAndChangeWithADisqualification()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string open = await AddEventAsync(page, server);
        await AddPersonAsync(page, server, open + "/registrations", "Kim", "Probe");
        await page.GotoAsync(new Uri(server.BaseAddress, open + "/times/open").ToString());
        await AddTimeAsync(page, "Anna Katharina Muster-Beispielhausen", "1:44:05");
        await AddTimeAsync(page, "Kim Probe", "1:50:00");
        await page.GetByRole(AriaRole.Link, new() { Name = "Weiter zur Übersicht" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Zu den Ergebnissen" }).ClickAsync();
        ILocator names = page.Locator("tbody tr td:nth-child(3) strong");
        await Expect(names).ToHaveTextAsync(["Anna Katharina Muster-Beispielhausen", "Kim Probe"]);

        await page.GetByRole(AriaRole.Button, new() { Name = "Ergebnisliste (PDF)" }).ClickAsync();
        await page.GetByLabel("Namen", new() { Exact = true }).SelectOptionAsync("Gekürzt: Anna M.");
        await SavePdfAsync(page, "Herbstlauf der Lauffreundinnen und Lauffreunde 2027, Ergebnisliste Halbmarathon.pdf");
        await page.GetByRole(AriaRole.Button, new() { Name = "Urkunden (PDF)" }).ClickAsync();
        await SavePdfAsync(page, "Herbstlauf der Lauffreundinnen und Lauffreunde 2027, Urkunden Halbmarathon.pdf");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ergebnisliste (Excel)" }).ClickAsync();
        TableSheet results = await SaveExcelAsync(page, "Herbstlauf der Lauffreundinnen und Lauffreunde 2027, Ergebnisliste.xlsx");
        results.Rows.Select(row => row.Cells[^1]).Should().Equal("Zeit", "1:44:05", "1:50:00");

        await page.GetByRole(AriaRole.Button, new() { Name = "Jemanden disqualifizieren" }).ClickAsync();
        await page.GetByLabel("Wer", new() { Exact = true }).SelectOptionAsync("48: Anna Katharina Muster-Beispielhausen");
        await page.GetByRole(AriaRole.Button, new() { Name = "Disqualifizieren", Exact = true }).ClickAsync();
        await Expect(names).ToHaveTextAsync(["Kim Probe", "Anna Katharina Muster-Beispielhausen"]);
        await Expect(page.Locator("tbody tr").Nth(1)).ToContainTextAsync("Disqualifiziert");

        await page.GetByRole(AriaRole.Button, new() { Name = "Bambinilauf rund um den Sportplatz" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("Für diesen Wettbewerb ist niemand gemeldet.");
    }

    // Only a real browser can draw the picture, find its colours and refuse what is none.
    [Fact]
    public async Task ClubDesign_AppearsInTheHeaderAndTheListKeepsItsColumns()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        await page.GotoAsync(new Uri(server.BaseAddress, "settings/club").ToString());
        ILocator color = page.GetByLabel("Farbwert"), header = page.Locator("header img"), file = page.Locator("input[type=file]");
        await Expect(color).ToHaveValueAsync("#14206B");

        await file.SetInputFilesAsync(LogoFile());
        await page.GetByRole(AriaRole.Button, new() { Name = "Grün" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Status)).ToContainTextAsync("Gespeichert.");
        await page.GetByLabel("Name", new() { Exact = true }).FillAsync("TSV Musterdorf");
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator("header strong")).ToHaveTextAsync("TSV Musterdorf");
        await page.ReloadAsync();
        await Expect(color).ToHaveValueAsync("#1E6B3A");
        // The drawing is 40 by 20; it is stored large enough for paper. A picture that cannot be shown would be 0 wide.
        await Expect(header).ToBeVisibleAsync();
        (await header.EvaluateAsync<int>("image => image.decode().then(() => image.naturalWidth)")).Should().Be(800);

        await file.SetInputFilesAsync(new FilePayload { Name = "logo.png", MimeType = "image/png", Buffer = "no picture"u8.ToArray() });
        await Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("lässt sich nicht als Bild öffnen");
        await Expect(header).ToBeVisibleAsync();

        string open = await AddEventAsync(page, server);
        await page.GotoAsync(new Uri(server.BaseAddress, open + "/times/open").ToString());
        await AddTimeAsync(page, "Anna Katharina Muster-Beispielhausen", "1:44:05");
        await page.GotoAsync(new Uri(server.BaseAddress, open + "/results").ToString());
        ILocator list = page.GetByRole(AriaRole.Button, new() { Name = "Ergebnisliste (PDF)" }), year = page.GetByLabel("Jahrgang");
        await list.ClickAsync();
        await year.UncheckAsync();
        Task<IResponse> remembered = page.WaitForResponseAsync(response => response.Request.Method == "PUT");
        await SavePdfAsync(page, "Herbstlauf der Lauffreundinnen und Lauffreunde 2027, Ergebnisliste Halbmarathon.pdf");
        await remembered;
        await page.ReloadAsync();
        await list.ClickAsync();
        await Expect(year).Not.ToBeCheckedAsync();
        await Expect(page.GetByLabel("Altersklasse", new() { Exact = true })).ToBeCheckedAsync();
    }

    // From the first copy to the printed list: the name somebody gives a class is what stands there.
    [Fact]
    public async Task OwnAgeClasses_ChangeTheListsOfAnEvent()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string open = await AddEventAsync(page, server);
        await page.GotoAsync(new Uri(server.BaseAddress, "settings/age-classes").ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Eigene Altersklassen" }).ClickAsync();
        await page.GetByLabel("Name", new() { Exact = true }).FillAsync("Unsere Klassen");
        await page.GetByLabel("Womit anfangen?").SelectOptionAsync("Eine Klasse für jedes Alter");
        await page.GetByRole(AriaRole.Button, new() { Name = "Anlegen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Altersklassen „Unsere Klassen“" })).ToBeVisibleAsync();

        await page.GotoAsync(new Uri(server.BaseAddress, open + "/prepare").ToString());
        await page.Locator("#event-classes").SelectOptionAsync("Unsere Klassen");
        await Expect(page.GetByText("„Altersklassen“ ist gespeichert.")).ToBeVisibleAsync();
        ILocator lines = page.Locator("tbody tr").Filter(new() { HasText = "Muster-Beispielhausen" });
        await page.GotoAsync(new Uri(server.BaseAddress, open + "/registrations").ToString());
        await Expect(lines.First).ToContainTextAsync("Frauen");

        await page.GotoAsync(new Uri(server.BaseAddress, "settings/age-classes").ToString());
        await page.GetByRole(AriaRole.Link, new() { Name = "Bearbeiten: Unsere Klassen" }).ClickAsync();
        await page.GetByLabel("Frauen, Klasse ab 0").FillAsync("Alle Frauen");
        await page.Keyboard.PressAsync("Enter");
        ILocator question = page.GetByRole(AriaRole.Dialog);
        await Expect(question).ToContainTextAsync("Herbstlauf der Lauffreundinnen und Lauffreunde 2027");
        await question.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();
        await Expect(page.GetByText("„Unsere Klassen“ ist gespeichert.")).ToBeVisibleAsync();
        await page.GotoAsync(new Uri(server.BaseAddress, open + "/registrations").ToString());
        await Expect(lines.First).ToContainTextAsync("Alle Frauen");
    }

    // With a PDF as background, because the browser needs a large library of its own to show it, and with the letters of the printed certificate.
    [Fact]
    public async Task CertificateDesign_IsDraggedToItsPlaceAndPrinted()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        await page.GotoAsync(new Uri(server.BaseAddress, "settings/certificates").ToString());
        await AddCertificateDesignAsync(page, server);
        ILocator sheet = page.GetByRole(AriaRole.Group, new() { Name = "Urkunde", Exact = true });
        ILocator name = sheet.GetByRole(AriaRole.Button, new() { Name = "Anna Muster" }), top = page.GetByLabel("Von oben (mm)");
        string? picture = await sheet.Locator("image").First.GetAttributeAsync("href");
        // A picture that cannot be shown would throw.
        int width = await page.EvaluateAsync<int>(
            "async address => { const image = new Image(); image.src = address; await image.decode(); return image.naturalWidth }", picture);
        width.Should().Be(1200);
        int fonts = await page.EvaluateAsync<int>("() => [...document.fonts].filter(one => one.family.includes('Certificate') && one.status === 'loaded').length");
        fonts.Should().Be(4);

        await name.ClickAsync();
        await Expect(page.GetByLabel("Text", new() { Exact = true })).ToHaveValueAsync("[Name]");
        double before = double.Parse(await top.InputValueAsync(), CultureInfo.InvariantCulture);
        LocatorBoundingBoxResult box = (await name.BoundingBoxAsync())!;
        Task<IResponse> stored = page.WaitForResponseAsync(response => response.Request.Method == "PUT");
        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + (box.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + (box.Height / 2) - 14, new() { Steps = 4 });
        await page.Mouse.UpAsync();
        await stored;
        string after = await top.InputValueAsync();
        double.Parse(after, CultureInfo.InvariantCulture).Should().BeLessThan(before - 5);
        double left = double.Parse(await page.GetByLabel("Von links (mm)").InputValueAsync(), CultureInfo.InvariantCulture);
        // Every move ends on a whole millimetre.
        string next = Math.Round(left + 1).ToString(CultureInfo.InvariantCulture);
        // Exactly this step, because one of the drag can still be on its way, and the reload would be faster than the last request.
        string place = $"\"left\":{next},\"top\":{after}";
        Task<IResponse> moved = page.WaitForResponseAsync(response => response.Request.PostData?.Contains(place, StringComparison.Ordinal) == true);
        await name.FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await moved;
        await page.ReloadAsync();
        await name.ClickAsync();
        await Expect(top).ToHaveValueAsync(after);
        await Expect(page.GetByLabel("Von links (mm)")).ToHaveValueAsync(next);

        string open = await AddEventAsync(page, server);
        await page.GotoAsync(new Uri(server.BaseAddress, open + "/times/open").ToString());
        await AddTimeAsync(page, "Anna Katharina Muster-Beispielhausen", "1:44:05");
        await page.GotoAsync(new Uri(server.BaseAddress, open + "/results").ToString());
        ILocator certificates = page.GetByRole(AriaRole.Button, new() { Name = "Urkunden (PDF)" }), design = page.GetByLabel("Vorlage");
        await certificates.ClickAsync();
        await design.SelectOptionAsync("Herbstlauf");
        Task<IResponse> remembered = page.WaitForResponseAsync(response => response.Request.Method == "PUT");
        await SavePdfAsync(page, "Herbstlauf der Lauffreundinnen und Lauffreunde 2027, Urkunden Halbmarathon.pdf");
        (await remembered).Ok.Should().BeTrue();
        await page.ReloadAsync();
        await certificates.ClickAsync();
        await Expect(design.Locator("option:checked")).ToHaveTextAsync("Herbstlauf");
    }

    /// <summary>Creates a design with a PDF as background on its page, and waits until the page shows it. The PDF is a sample of another design.</summary>
    private static async Task AddCertificateDesignAsync(IPage page, RunningServer server)
    {
        IAPIResponse other = await page.APIRequest.PostAsync(
            new Uri(server.BaseAddress, "api/certificate-designs").ToString(),
            new() { DataObject = new { name = "Querformat", start = "TakingPart", pageWidth = 297, pageHeight = 210, language = "de" } });
        string id = (await other.JsonAsync())!.Value.GetProperty("id").GetString()!;
        IAPIResponse sample = await page.APIRequest.GetAsync(
            new Uri(server.BaseAddress, $"api/certificate-designs/{id}/sample.pdf?language=de&long=false").ToString());

        await page.GetByRole(AriaRole.Button, new() { Name = "Neue Vorlage" }).ClickAsync();
        await page.GetByLabel("Name der Vorlage").FillAsync("Herbstlauf");
        await page.GetByRole(AriaRole.Dialog).Locator("input[type=file]").SetInputFilesAsync(
            new FilePayload { Name = "urkunde.pdf", MimeType = "application/pdf", Buffer = await sample.BodyAsync() });
        await page.GetByRole(AriaRole.Button, new() { Name = "Anlegen" }).ClickAsync();
        await Expect(page.Locator("svg.editable image").First).ToBeVisibleAsync();
    }

    /// <summary>A drawing in green and yellow, as the logo of a club.</summary>
    private static FilePayload LogoFile() => new()
    {
        Name = "logo.svg",
        MimeType = "image/svg+xml",
        Buffer = """
            <svg xmlns="http://www.w3.org/2000/svg" width="40" height="20">
              <rect width="40" height="20" rx="4" fill="#1E6B3A"/>
              <circle cx="20" cy="10" r="6" fill="#F2C230"/>
            </svg>
            """u8.ToArray(),
    };

    // Kim has no time, so closing warns. Afterwards even the server refuses changes until somebody reopens the event.
    [Fact]
    public async Task Closing_FixesTheResultsUntilTheEventIsReopened()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string open = await AddEventAsync(page, server);
        await AddPersonAsync(page, server, open + "/registrations", "Kim", "Probe");
        await page.GotoAsync(new Uri(server.BaseAddress, open + "/times/open").ToString());
        await AddTimeAsync(page, "Anna Katharina Muster-Beispielhausen", "1:44:05");
        await page.GetByRole(AriaRole.Link, new() { Name = "Abschluss" }).ClickAsync();
        ILocator main = page.GetByRole(AriaRole.Main);
        await Expect(main).ToContainTextAsync("Halbmarathon: 1 Person ohne Zeit");

        await page.GetByRole(AriaRole.Button, new() { Name = "Veranstaltung abschließen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToContainTextAsync("1 Fall ist noch offen.");
        await page.GetByRole(AriaRole.Button, new() { Name = "Trotzdem abschließen" }).ClickAsync();
        await Expect(main).ToContainTextAsync("Abgeschlossen: heute,");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Abschluss" })).ToBeFocusedAsync();

        await page.GotoAsync(new Uri(server.BaseAddress, open + "/registrations").ToString());
        await Expect(main).ToContainTextAsync("Diese Veranstaltung ist abgeschlossen");

        await page.GetByRole(AriaRole.Link, new() { Name = "Abschluss" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Wieder öffnen" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Wieder öffnen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Veranstaltung abschließen" })).ToBeVisibleAsync();
    }

    /// <summary>
    /// A person is added to the file of all runners with the keyboard, and what somebody types is there after a reload. Deleting asks first, with the
    /// focus on the harmless button, and the list no longer has the person.
    /// </summary>
    [Fact]
    public async Task Runners_AreAddedChangedAndDeleted()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        await page.GetByRole(AriaRole.Link, new() { Name = "Läufer" }).ClickAsync();
        ILocator main = page.GetByRole(AriaRole.Main);
        await Expect(main).ToContainTextAsync("Noch niemand.");

        await page.GetByRole(AriaRole.Button, new() { Name = "Läufer anlegen" }).ClickAsync();
        await Expect(page.GetByLabel("Vorname")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Kim");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("Probe");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("1990");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Kim Probe" })).ToBeVisibleAsync();

        await page.GetByLabel("Wohnort").FillAsync("Musterdorf");
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByText("„Wohnort“ ist gespeichert.")).ToBeVisibleAsync();
        await page.GetByLabel("Daten für künftige Läufe merken").CheckAsync();
        await Expect(main).ToContainTextAsync("Zugestimmt am");
        await page.ReloadAsync();
        await Expect(page.GetByLabel("Wohnort")).ToHaveValueAsync("Musterdorf");
        await Expect(page.GetByLabel("Jahrgang oder Geburtsdatum")).ToHaveValueAsync("1990");
        await Expect(page.GetByLabel("Daten für künftige Läufe merken")).ToBeCheckedAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Zu allen Läufern" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Row)).ToHaveCountAsync(2);
        await page.GetByRole(AriaRole.Link, new() { Name = "Probe, Kim" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Daten löschen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Endgültig löschen" }).ClickAsync();
        await Expect(page.GetByText("Die Daten von Kim Probe sind gelöscht.")).ToBeVisibleAsync();
        await Expect(main).ToContainTextAsync("Noch niemand.");
    }

    /// <summary>Somebody of the runner file who agreed to it is suggested while typing, and the registration belongs to the same person.</summary>
    [Fact]
    public async Task Runners_WhoAgreed_AreSuggestedForARegistration()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string open = await AddEventAsync(page, server);
        await page.GetByRole(AriaRole.Link, new() { Name = "Läufer" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Läufer anlegen" }).ClickAsync();
        await page.GetByLabel("Vorname").FillAsync("Kim");
        await page.GetByLabel("Nachname").FillAsync("Probe");
        await page.GetByLabel("Jahrgang oder Geburtsdatum").FillAsync("1990");
        await page.Keyboard.PressAsync("Enter");
        await page.GetByLabel("Daten für künftige Läufe merken").CheckAsync();
        await Expect(page.GetByText("Zugestimmt am")).ToBeVisibleAsync();

        await page.GotoAsync(new Uri(server.BaseAddress, open + "/registrations/new").ToString());
        await page.GetByLabel("Wettbewerb").SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await page.GetByLabel("Vorname").FillAsync("Ki");
        await page.GetByLabel("Nachname").FillAsync("Pro");
        await page.GetByRole(AriaRole.Button, new() { Name = "Übernehmen: Kim Probe, 1990" }).ClickAsync();
        await Expect(page.GetByLabel("Jahrgang oder Geburtsdatum")).ToHaveValueAsync("1990");
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern und fertig" }).ClickAsync();
        await Expect(page.GetByText("Kim Probe ist für")).ToBeVisibleAsync();

        // The navigation of an event has no link to the file of all runners.
        await page.GotoAsync(new Uri(server.BaseAddress, "runners").ToString());
        await page.GetByRole(AriaRole.Link, new() { Name = "Probe, Kim" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Row)).ToHaveCountAsync(2);
    }

    /// <summary>Somebody gets their data as a PDF, then the club tidies up: one person is deleted, the other is kept for another year.</summary>
    [Fact]
    public async Task Runners_AwayForYears_GetTheirDataAndAreTidiedUp()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string past = await AddPastEventAsync(page, server);
        await page.GetByRole(AriaRole.Link, new() { Name = "Läufer" }).ClickAsync();
        await Expect(page.GetByText("2 Läufer waren seit 3 Jahren nicht mehr dabei.")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Probe, Kim" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Daten ausgeben" }).ClickAsync();
        ILocator create = page.GetByRole(AriaRole.Button, new() { Name = "PDF erstellen" });
        IDownload download = await page.RunAndWaitForDownloadAsync(() => create.ClickAsync());
        download.SuggestedFilename.Should().Be("Daten von Kim Probe.pdf");
        string file = (await download.PathAsync())!;
        (await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken)).Should().StartWith("%PDF"u8.ToArray());

        await page.GetByRole(AriaRole.Link, new() { Name = "Zu allen Läufern" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Aufräumen" }).ClickAsync();
        await page.GetByLabel("Daten von Kim Probe löschen?").UncheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Daten von 1 Person löschen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Endgültig löschen" }).ClickAsync();
        await Expect(page.GetByText("Die Daten von 1 Person sind gelöscht.")).ToBeVisibleAsync();
        await Expect(page.GetByText("Zurzeit gibt es nichts aufzuräumen")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Zu allen Läufern" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Probe, Kim" })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Row)).ToHaveCountAsync(2);
        await page.GotoAsync(new Uri(server.BaseAddress, past + "/registrations").ToString());
        await Expect(page.GetByRole(AriaRole.Cell, new() { Name = "31", Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>Adds an event many years ago with two people who were never there again, and returns its address.</summary>
    private static async Task<string> AddPastEventAsync(IPage page, RunningServer server)
    {
        IAPIRequestContext api = page.Context.APIRequest;
        string At(string path) => new Uri(server.BaseAddress, path).ToString();
        IAPIResponse created = await api.PostAsync(At("api/events"), new() { DataObject = new { name = "Osterlauf 2020", day = "2020-04-12" } });
        string path = $"events/{(await created.JsonAsync())!.Value.GetProperty("id").GetString()}";
        await api.PostAsync(At($"api/{path}/races"), new() { DataObject = new { name = "5 km" } });
        System.Text.Json.JsonElement? stored = await (await api.GetAsync(At($"api/{path}"))).JsonAsync();
        string raceId = stored!.Value.GetProperty("races")[0].GetProperty("id").GetString()!;
        foreach ((string firstName, string lastName, int number) in new[] { ("Kim", "Probe", 30), ("Ole", "Beispiel", 31) })
        {
            IAPIResponse added = await api.PostAsync(
                At($"api/{path}/registrations"), new() { DataObject = new { raceId, firstName, lastName, birth = "1961", number } });
            added.Ok.Should().BeTrue();
        }

        return path;
    }

    [Fact]
    public async Task Clubs_AreJoinedRenamedAndKeptApart()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        await AddRunnersWithClubsAsync(page, server);
        await page.GotoAsync(new Uri(server.BaseAddress, "runners").ToString());
        await page.GetByRole(AriaRole.Link, new() { Name = "Vereine", Exact = true }).ClickAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Verschiedene Vereine: TSV Beispielstadt, TV Beispielstadt" }).ClickAsync();
        await Expect(page.Locator(".suggestion")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Zusammenführen: SV Musterdorf" }).ClickAsync();
        // Enter by habit must not join anything.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Radio, new() { Name = "Musterdorf SV" }).CheckAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Zusammenführen" }).ClickAsync();
        await Expect(page.Locator(".suggestion")).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Vereine" })).ToBeFocusedAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Umbenennen: Musterdorf SV" }).ClickAsync();
        await page.GetByLabel("Name", new() { Exact = true }).FillAsync("SV Musterdorf von 1920");
        await page.Keyboard.PressAsync("Enter");
        ILocator row = page.GetByRole(AriaRole.Row).Filter(new() { HasText = "SV Musterdorf von 1920" });
        await Expect(row).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Expect(row.GetByRole(AriaRole.Cell, new() { Name = "3", Exact = true })).ToBeVisibleAsync();
        await Expect(row).ToContainTextAsync("Musterdorf SV");
        await Expect(page.Locator("tbody tr")).ToHaveCountAsync(3);
        await Expect(page.Locator(".suggestion")).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Link, new() { Name = "Zu allen Läufern" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Cell, new() { Name = "SV Musterdorf von 1920" })).ToHaveCountAsync(3);
    }

    /// <summary>Adds people whose clubs are written in different ways: three spellings of one club, and two clubs that only look alike.</summary>
    /// <param name="page">A page on which somebody is signed in.</param>
    /// <param name="server">The server.</param>
    private static async Task AddRunnersWithClubsAsync(IPage page, RunningServer server)
    {
        string address = new Uri(server.BaseAddress, "api/runners").ToString();
        foreach (string club in new[] { "SV Musterdorf", "SV Musterdorf 1920 e. V.", "Musterdorf SV", "TSV Beispielstadt", "TV Beispielstadt" })
        {
            IAPIResponse added = await page.Context.APIRequest.PostAsync(address, new() { DataObject = new { firstName = "Kim", lastName = "Muster", club } });
            added.Ok.Should().BeTrue();
        }
    }

    /// <summary>Types a time for somebody on the page with the open cases.</summary>
    /// <param name="page">The page.</param>
    /// <param name="name">First and last name.</param>
    /// <param name="time">The running time.</param>
    private static async Task AddTimeAsync(IPage page, string name, string time)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = $"Zeit eintragen für {name}" }).ClickAsync();
        await page.GetByLabel("Laufzeit").FillAsync(time);
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }

    /// <summary>Creates the PDF of the open dialog and checks the saved file.</summary>
    /// <param name="page">The page.</param>
    /// <param name="fileName">The expected name.</param>
    private static async Task SavePdfAsync(IPage page, string fileName)
    {
        ILocator create = page.GetByRole(AriaRole.Button, new() { Name = "PDF erstellen" });
        IDownload download = await page.RunAndWaitForDownloadAsync(() => create.ClickAsync());
        download.SuggestedFilename.Should().Be(fileName);
        byte[] content = await File.ReadAllBytesAsync(await download.PathAsync());
        Encoding.ASCII.GetString(content, 0, 5).Should().Be("%PDF-");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }

    /// <summary>Creates the Excel file of the open dialog. Its headings have to be those of the preview.</summary>
    /// <param name="page">The page.</param>
    /// <param name="fileName">The expected name.</param>
    /// <returns>The first sheet.</returns>
    private static async Task<TableSheet> SaveExcelAsync(IPage page, string fileName)
    {
        IReadOnlyList<string> preview = await page.Locator("dialog[open] th").AllTextContentsAsync();
        ILocator create = page.GetByRole(AriaRole.Button, new() { Name = "Excel-Datei erstellen" });
        IDownload download = await page.RunAndWaitForDownloadAsync(() => create.ClickAsync());
        download.SuggestedFilename.Should().Be(fileName);
        TableSheet sheet = TableFile.Read(await File.ReadAllBytesAsync(await download.PathAsync())).Sheets[0];
        sheet.Rows[0].Cells.Should().Equal(preview.Select(heading => heading.Trim()));
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        return sheet;
    }

    // The whole way of practising: create, read the practice file with times, begin again, and switch it off for good.
    [Fact]
    public async Task Practice_IsTriedOutBegunAgainAndSwitchedOff()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        ILocator note = page.GetByRole(AriaRole.Group, new() { Name = "Übung" }), next = page.Locator(".next h2"), main = page.GetByRole(AriaRole.Main);
        await page.GotoAsync(new Uri(server.BaseAddress, "events").ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Übungslauf anlegen" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Anlegen", Exact = true }).ClickAsync();
        await Expect(next).ToContainTextAsync("Lauftag");
        await Expect(note).ToContainTextAsync("Alle Läufer sind erfunden.");

        IDownload file = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Übungsdatei herunterladen" }).ClickAsync());
        file.SuggestedFilename.Should().Be("Übungsdatei.csv");
        await main.GetByRole(AriaRole.Link, new() { Name = "Zeiten einlesen" }).ClickAsync();
        await page.Locator("input[type=file]").SetInputFilesAsync(new FilePayload
        {
            Name = file.SuggestedFilename,
            MimeType = "text/csv",
            Buffer = await File.ReadAllBytesAsync(await file.PathAsync(), TestContext.Current.CancellationToken),
        });
        // The program knows the columns of its own file; only what the times mean is asked as always.
        await page.GetByLabel("Laufzeiten, z. B. 48:42").CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "38 Zeiten übernehmen" }).ClickAsync();
        await Expect(next).ToContainTextAsync("Offene Fälle");

        await note.GetByRole(AriaRole.Button, new() { Name = "Von vorn beginnen" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Von vorn beginnen" }).ClickAsync();
        await Expect(next).ToContainTextAsync("Lauftag");
        await page.GetByRole(AriaRole.Button, new() { Name = "Erfundene Zeiten eintragen" }).ClickAsync();
        await Expect(next).ToContainTextAsync("Offene Fälle");

        await page.GotoAsync(new Uri(server.BaseAddress, "settings/practice").ToString());
        await page.GetByLabel("Übungslauf anbieten").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Ausschalten und löschen" }).ClickAsync();
        await Expect(page.GetByLabel("Übungslauf anbieten")).Not.ToBeCheckedAsync();
        await page.GotoAsync(new Uri(server.BaseAddress, "events").ToString());
        await Expect(main).ToContainTextAsync("Es gibt noch keine Veranstaltung.");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Übungslauf anlegen" })).ToHaveCountAsync(0);
    }

    // Anna has the number 48. A wrong start is put right by reading the same file again.
    [Fact]
    public async Task TimeFile_WithTimesOfDay_IsCheckedTakenOverAndReplaced()
    {
        (RunningServer server, string _) = await StartServerAsync();
        IPage page = await OpenLaptopAsync(server);
        string open = await AddEventAsync(page, server);
        await page.GotoAsync(new Uri(server.BaseAddress, open).ToString());
        await page.GetByRole(AriaRole.Link, new() { Name = "Zeiten einlesen" }).ClickAsync();
        await page.Locator("input[type=file]").SetInputFilesAsync(TimesFile());
        await page.GetByLabel("Uhrzeiten, z. B. 10:48:42").CheckAsync();
        await page.GetByLabel("Tatsächlicher Start Halbmarathon").FillAsync("10:02:00");
        await page.GetByLabel("Tatsächlicher Start Halbmarathon").BlurAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("1:44:05 (Nr. 48, Anna Katharina Muster-Beispielhausen)");
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("Die Startnummer 99 ist nicht vergeben.");
        await page.GetByRole(AriaRole.Button, new() { Name = "1 Zeit übernehmen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Als Nächstes: Auswertung" })).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Nicht übernommene Zeiten ansehen (1)" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToContainTextAsync("Die Startnummer 99 ist nicht vergeben.");
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Schließen" }).ClickAsync();

        // Everybody has a time now, so only the way on the left still leads there.
        await page.GetByRole(AriaRole.Link, new() { Name = "Zeiten", Exact = true }).ClickAsync();
        await page.Locator("input[type=file]").SetInputFilesAsync(TimesFile());
        await page.GetByLabel("Uhrzeiten, z. B. 10:48:42").CheckAsync();
        await page.GetByLabel("Tatsächlicher Start Halbmarathon").FillAsync("10:03:00");
        await page.GetByLabel("Tatsächlicher Start Halbmarathon").BlurAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("hat schon die Zeit 1:44:05, und die bleibt.");
        await page.GetByLabel("1 Zeit weicht von der gespeicherten ab.").CheckAsync();
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync("1:43:05 (Nr. 48");
        await page.GetByRole(AriaRole.Button, new() { Name = "1 Zeit übernehmen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Als Nächstes: Auswertung" })).ToBeVisibleAsync();

        // The first step back leads to the time before, the second one to none.
        foreach (string next in new[] { "Als Nächstes: Auswertung", "Als Nächstes: Lauftag" })
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Einlesen rückgängig machen" }).ClickAsync();
            ILocator confirm = page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Rückgängig machen", Exact = true });
            // Both files have the same name, so only the answer tells when the page shows the one before.
            await page.RunAndWaitForResponseAsync(() => confirm.ClickAsync(), r => r.Url.EndsWith("/times/last", StringComparison.Ordinal));
            await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = next })).ToBeVisibleAsync();
        }

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Einlesen rückgängig machen" })).ToHaveCountAsync(0);
    }

    /// <summary>A file as TriaZeit writes it: times of day without headings. Nobody has the number 99.</summary>
    private static FilePayload TimesFile() => new()
    {
        Name = "zeiten.trz",
        MimeType = "text/plain",
        Buffer = System.Text.Encoding.UTF8.GetBytes("48\t11:46:05\n99\t11:50:00\n"),
    };

    /// <summary>Registers somebody without a start number for the first race.</summary>
    /// <param name="page">A page on which somebody is signed in.</param>
    /// <param name="server">The server.</param>
    /// <param name="list">Address of the list of registrations below the server.</param>
    /// <param name="firstName">First name.</param>
    /// <param name="lastName">Last name.</param>
    private static async Task AddPersonAsync(IPage page, RunningServer server, string list, string firstName, string lastName)
    {
        string api = new Uri(server.BaseAddress, "api/" + list).ToString();
        // Somebody is registered already, which tells the id of the race.
        IAPIResponse registrations = await page.Context.APIRequest.GetAsync(api);
        string raceId = (await registrations.JsonAsync())!.Value[0].GetProperty("raceId").GetString()!;
        IAPIResponse added = await page.Context.APIRequest.PostAsync(api, new() { DataObject = new { raceId, firstName, lastName } });
        added.Ok.Should().BeTrue();
    }

    /// <summary>A file with two people, one of them without a year of birth, in a race the event has under another name.</summary>
    private static FilePayload PeopleFile() => new()
    {
        Name = "meldungen.csv",
        MimeType = "text/csv",
        Buffer = Encoding.UTF8.GetBytes("Vorname;Name;Jg.;Geschlecht;Verein;Lauf;Nr.\nKim;Probe;1990;m;SV Musterdorf;Halber;1001\nÖzlem;Test;;w;SV Musterdorf;Halber;1002\n"),
    };

    /// <summary>Creates an event with two races and a registration, whose long names must not make a page wider.</summary>
    /// <param name="page">A page on which somebody is signed in.</param>
    /// <param name="server">The server.</param>
    /// <returns>Address of the event below the server.</returns>
    private static async Task<string> AddEventAsync(IPage page, RunningServer server)
    {
        async Task<IAPIResponse> PostAsync(string path, object body)
        {
            IAPIResponse answer = await page.Context.APIRequest.PostAsync(new Uri(server.BaseAddress, path).ToString(), new() { DataObject = body });
            answer.Ok.Should().BeTrue();
            return answer;
        }

        System.Text.Json.JsonElement? created = await (await PostAsync("api/events", new { name = "Herbstlauf der Lauffreundinnen und Lauffreunde 2027", day = "2027-10-09", location = "Musterdorf" })).JsonAsync();
        string path = $"events/{created!.Value.GetProperty("id").GetString()}";
        await PostAsync($"api/{path}/races", new { name = "Halbmarathon", distanceMeters = 21_097, plannedStart = "10:00:00", withoutScoring = false });
        await PostAsync($"api/{path}/races", new { name = "Bambinilauf rund um den Sportplatz", withoutScoring = true });
        System.Text.Json.JsonElement? stored = await (await page.Context.APIRequest.GetAsync(new Uri(server.BaseAddress, $"api/{path}").ToString())).JsonAsync();
        string race = stored!.Value.GetProperty("races")[0].GetProperty("id").GetString()!;
        await PostAsync($"api/{path}/registrations", new { raceId = race, firstName = "Anna Katharina", lastName = "Muster-Beispielhausen", birth = "1987", gender = "Female", club = "Lauffreundinnen und Lauffreunde Beispielstadt", number = 48 });
        return path;
    }
}
