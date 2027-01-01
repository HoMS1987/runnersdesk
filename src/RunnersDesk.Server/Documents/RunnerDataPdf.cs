using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using static RunnersDesk.Server.Documents.DocumentPage;

namespace RunnersDesk.Server.Documents;

/// <summary>A registration of a person with everything that is stored about it.</summary>
/// <param name="Event">Name of the event.</param>
/// <param name="Day">Its day.</param>
/// <param name="Race">Name of the race.</param>
/// <param name="Tenths">Whether the race is measured in tenths of a second.</param>
/// <param name="Outcome">The registration with its result.</param>
/// <param name="Reason">Why somebody was disqualified, for example; null without a reason.</param>
internal sealed record RunnerDataRace(string Event, DateOnly Day, string Race, bool Tenths, RaceOutcome Outcome, string? Reason)
{
    /// <summary>Only the type: a record would otherwise write personal data, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RunnerDataRace);
}

/// <summary>Everything the club has stored about a person (A-88).</summary>
/// <param name="Person">The person.</param>
/// <param name="Team">Club or running group; null without one.</param>
/// <param name="Races">The registrations, the latest first.</param>
/// <param name="CreatedAt">Local time for the footer.</param>
internal sealed record RunnerData(RunnerDetails Person, string? Team, IReadOnlyList<RunnerDataRace> Races, DateTime CreatedAt)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(RunnerData);
}

/// <summary>Writes everything the club has stored about a person on A4, to hand it to that person (A-88).</summary>
internal static class RunnerDataPdf
{
    /// <summary>Width of the left column in centimetres.</summary>
    private const double LabelWidth = 5.5;

    /// <summary>Creates the document.</summary>
    /// <param name="data">What is stored.</param>
    /// <param name="club">Who has stored it.</param>
    /// <param name="culture">The language of the document.</param>
    /// <param name="parallel">Experimental: does not wait until other PDFs are finished, see <see cref="PdfDocuments.ParallelKey"/>.</param>
    /// <returns>The PDF.</returns>
    public static byte[] Create(RunnerData data, ClubDesign club, CultureInfo culture, bool parallel = false)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(club);
        ArgumentNullException.ThrowIfNull(culture);
        string name = $"{data.Person.FirstName} {data.Person.LastName}";
        string title = DocumentTexts.Get("DataTitle", culture, name);

        return DocumentFonts.Create(() =>
        {
            Document document = NewDocument(title, club.Name);
            Section section = AddPage(document);
            // There is no header that would need the room.
            section.PageSetup.TopMargin = Unit.FromCentimeter(1.8);
            AddFooter(section, club.Name, data.CreatedAt, culture);

            AddHeading(section, title, 17, club.MainColor);
            section.AddParagraph(DocumentTexts.Get("DataLead", culture, club.Name));
            AddHeading(section, DocumentTexts.Get("DataPerson", culture), 12, club.MainColor);
            AddLines(section, PersonLines(data, culture), culture);
            foreach (RunnerDataRace race in data.Races)
            {
                AddHeading(section, $"{race.Event}, {DocumentTexts.Day(race.Day, culture)}", 12, club.MainColor);
                AddLines(section, RaceLines(race, culture), culture);
            }

            if (data.Races.Count == 0) section.AddParagraph(DocumentTexts.Get("DataNoRaces", culture)).Format.SpaceBefore = 10;
            return Render(document);
        }, parallel);
    }

    /// <summary>What is stored about the person. What is missing is named as well, so that nobody has to wonder about it.</summary>
    private static List<(string Key, string Value)> PersonLines(RunnerData data, CultureInfo culture)
    {
        RunnerDetails person = data.Person;
        string nothing = DocumentTexts.Get("DataNothing", culture);
        string birth = person.BirthDate is { } date ? DocumentTexts.Day(date, culture) : Number(person.BirthYear) ?? nothing;
        return
        [
            ("DataFirstName", person.FirstName),
            ("DataLastName", person.LastName),
            ("DataBirth", birth),
            ("DataGender", GenderOf(person.Gender, culture) ?? nothing),
            ("DataTeam", data.Team ?? nothing),
            ("DataTown", person.Town ?? nothing),
            ("DataAddress", person.Address ?? nothing),
            ("DataEmail", person.Email ?? nothing),
            ("DataPhone", person.Phone ?? nothing),
            ("DataNationality", person.Nationality ?? nothing),
            ("DataAgreed", person.AgreedOn is { } day
                ? DocumentTexts.Get("DataAgreedOn", culture, DocumentTexts.Day(day, culture))
                : DocumentTexts.Get("DataNotAgreed", culture)),
            ("DataHideName", DocumentTexts.Get(person.HideName ? "DataYes" : "DataNo", culture)),
        ];
    }

    /// <summary>What is stored about a registration. Here only what is there, because for a race to come nearly everything is missing.</summary>
    private static List<(string Key, string Value)> RaceLines(RunnerDataRace race, CultureInfo culture)
    {
        RaceOutcome outcome = race.Outcome;
        RaceEntry entry = outcome.Entry;
        List<(string Key, string? Value)> lines =
        [
            ("DataRace", race.Race),
            ("DataNumber", Number(entry.Number)),
            ("DataBirthYear", Number(entry.BirthYear)),
            ("DataGender", GenderOf(entry.Gender, culture)),
            ("DataTeam", outcome.Team),
            ("DataTown", outcome.Town),
            ("DataAgeClass", entry.AgeClass),
            ("DataTime", outcome.TimeMs is { } time ? DocumentTexts.Time(time, race.Tenths, culture) : null),
            // As on the lists: as long as the club has not decided about an equal time, nobody can say whose place it is.
            ("DataPlace", outcome.NeedsDecision ? null : PlaceOf(outcome.Place, culture)),
            ("DataGenderPlace", outcome.GenderNeedsDecision ? null : PlaceOf(outcome.GenderPlace, culture)),
            ("DataAgeClassPlace", outcome.AgeClassNeedsDecision ? null : PlaceOf(outcome.AgeClassPlace, culture)),
            ("DataStatus", entry.Status == RunnerStatus.Regular ? null : DocumentTexts.Get($"Status{entry.Status}", culture)),
            ("DataReason", race.Reason),
        ];
        return [.. lines
            .Where(line => line.Value is not null)
            .Select(line => (line.Key, line.Value!))];
    }

    private static void AddHeading(Section section, string text, double size, DocumentColor color)
    {
        Paragraph heading = section.AddParagraph(text);
        heading.Format.Font.Size = size;
        heading.Format.Font.Bold = true;
        heading.Format.Font.Color = Ink(color.AsText);
        heading.Format.SpaceBefore = 12;
        heading.Format.SpaceAfter = 4;
        // Never alone at the end of a page.
        heading.Format.KeepWithNext = true;
    }

    /// <summary>Adds a table with the name of each value on the left.</summary>
    private static void AddLines(Section section, List<(string Key, string Value)> lines, CultureInfo culture)
    {
        Table table = section.AddTable();
        table.TopPadding = table.BottomPadding = 1.6;
        table.LeftPadding = 0;
        table.AddColumn(Unit.FromCentimeter(LabelWidth));
        table.AddColumn(Unit.FromCentimeter(PageWidth - LabelWidth));
        foreach ((string key, string value) in lines)
        {
            Row row = table.AddRow();
            row.Cells[0].AddParagraph(DocumentTexts.Get(key, culture)).Format.Font.Color = Ink(DocumentColor.Grey);
            row.Cells[1].AddParagraph(Breakable(value));
        }
    }

    private static string? Number(int? number) => number?.ToString(CultureInfo.InvariantCulture);

    private static string? PlaceOf(int? place, CultureInfo culture) => place is { } known ? DocumentTexts.Place(known, culture) : null;

    private static string? GenderOf(Gender? gender, CultureInfo culture) => gender is { } known ? DocumentTexts.Get($"DataGender{known}", culture) : null;
}
