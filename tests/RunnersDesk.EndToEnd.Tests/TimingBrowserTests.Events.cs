using Microsoft.Playwright;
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
        await page.GetByRole(AriaRole.Link, new() { Name = "Veranstaltungen" }).ClickAsync();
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
        await page.GetByLabel("Strecke in Metern").FillAsync("10.000");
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
        await page.GetByRole(AriaRole.Button, new() { Name = "Veranstaltung löschen" }).ClickAsync();
        // Enter by habit must not delete anything.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" })).ToBeFocusedAsync();
        (await FindBarriersAsync(page, "delete")).Should().BeEmpty();
        await page.GetByRole(AriaRole.Button, new() { Name = "Löschen", Exact = true }).ClickAsync();
        await Expect(page.Locator(".notice[role=status]")).ToContainTextAsync("„Herbstlauf 2027“ ist gelöscht.");
        await Expect(page.GetByText("Es gibt noch keine Veranstaltung.")).ToBeVisibleAsync();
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

        await page.GetByLabel("Suchen").FillAsync("ozlem");
        await Expect(names).ToHaveTextAsync(["Test, Özlem"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ändern: Test, Özlem" }).ClickAsync();
        await Expect(page.GetByLabel("Jahrgang oder Geburtsdatum")).ToHaveValueAsync("03.10.1987");
        await page.GetByLabel("Geschlecht").SelectOptionAsync("weiblich");
        await page.GetByLabel("Startnummer").FillAsync("12");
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
