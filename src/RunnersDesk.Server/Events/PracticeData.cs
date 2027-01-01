using System.Globalization;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>A start number with the time its runner needs in the practice event.</summary>
/// <param name="Number">The start number.</param>
/// <param name="TimeMs">The running time in milliseconds; always full seconds, so that a file can hold it exactly.</param>
internal sealed record PracticeTime(int Number, long TimeMs);

/// <summary>The invented people and times of the practice event. Always the same, so that a guide can tell what somebody will see.</summary>
internal static class PracticeData
{
    /// <summary>The races with their people.</summary>
    public static readonly IReadOnlyList<PracticeRace> Races =
    [
        new("10 km", 10_000, new TimeOnly(10, 0), FirstNumber: 1, LongRace),
        new("5 km", 5_000, new TimeOnly(10, 15), FirstNumber: 101, ShortRace),
    ];

    // First name; last name; gender; age in years; club. Each last name says that the person is invented.
    private const string LongRace = """
        Anna;Muster;F;34;SV Musterdorf
        Ben;Beispiel;M;41;TV Beispielstadt
        Cleo;Probe;F;27;
        Daria;Testerin;F;52;Lauffreunde Musterberg
        Emil;Mustermann;M;16;SV Musterdorf
        Frida;Beispielhaus;F;45;TV Beispielstadt
        Gustav;Probemann;M;63;Lauffreunde Musterberg
        Hanna;Vorlage;F;38;SV Musterdorf
        Igor;Entwurf;M;29;
        Jana;Musterfrau;F;31;TV Beispielstadt
        Kim;Platzhalter;X;24;
        Lars;Übungsmann;M;48;SV Musterdorf
        Mia;Beispielsee;F;19;Lauffreunde Musterberg
        Nils;Musterberg;M;36;TV Beispielstadt
        Olga;Probst-Muster;F;57;SV Musterdorf
        Paul;Testlauf;M;44;
        Quirin;Beispielfeld;M;39;Lauffreunde Musterberg
        Rosa;Musterwald;F;66;SV Musterdorf
        Sven;Probelauf;M;33;TV Beispielstadt
        Tina;Testberg;F;42;Lauffreunde Musterberg
        Uwe;Musterbach;M;71;SV Musterdorf
        Vera;Beispielweg;F;50;
        Willi;Testfeld;M;55;TV Beispielstadt
        Zoe;Probeweg;F;22;Lauffreunde Musterberg
        """;

    private const string ShortRace = """
        Ada;Musterkind;F;12;SV Musterdorf
        Bruno;Beispielkind;M;13;TV Beispielstadt
        Clara;Testkind;F;14;SV Musterdorf
        David;Mustergut;M;28;
        Ella;Probehaus;F;35;Lauffreunde Musterberg
        Finn;Testhaus;M;15;TV Beispielstadt
        Greta;Musterhof;F;61;SV Musterdorf
        Henri;Beispielhof;M;47;Lauffreunde Musterberg
        Ida;Probestein;F;17;SV Musterdorf
        Jonas;Teststein;M;32;
        Lena;Mustersee;F;40;TV Beispielstadt
        Max;Probesee;M;53;SV Musterdorf
        Nora;Testsee;F;26;Lauffreunde Musterberg
        Oskar;Musterstein;M;68;TV Beispielstadt
        Pia;Beispielberg;F;30;
        Robin;Probeberg;X;37;SV Musterdorf
        """;

    /// <summary>The people of a race as if somebody had read them from a file.</summary>
    /// <param name="race">One of <see cref="Races"/>.</param>
    /// <param name="year">The year of the event. The people are always the same age, so that the age classes stay as they are.</param>
    public static IReadOnlyList<ImportedRunner> Runners(PracticeRace race, int year)
    {
        List<ImportedRunner> runners = [];
        foreach (string line in race.People.Split('\n', StringSplitOptions.TrimEntries))
        {
            string[] values = line.Split(';');
            Gender gender = values[2] switch
            {
                "F" => Gender.Female,
                "M" => Gender.Male,
                _ => Gender.NonBinary,
            };
            int age = int.Parse(values[3], CultureInfo.InvariantCulture);
            string? club = values[4].Length > 0 ? values[4] : null;
            runners.Add(new ImportedRunner(
                Line: runners.Count + 1,
                FirstName: values[0],
                LastName: values[1],
                gender,
                BirthYear: year - age,
                BirthDate: null,
                club,
                Race: race.Name,
                Number: race.FirstNumber + runners.Count,
                Problems: [],
                Town: "Musterdorf"));
        }

        return runners;
    }

    /// <summary>Invents the times of a race. The same start numbers always get the same times.</summary>
    /// <param name="numbers">The start numbers of the race.</param>
    /// <param name="distanceMeters">Its length; null if nobody knows it.</param>
    /// <param name="withCases">Whether two people get no time and two others the same one, so that there is something to decide.</param>
    public static IReadOnlyList<PracticeTime> Times(IEnumerable<int> numbers, int? distanceMeters, bool withCases)
    {
        // Mixes the numbers, so that they do not finish one after the other. 10007 is prime, so the order looks like none.
        List<int> order = [.. numbers
            .OrderBy(number => number * 7919L % 10_007)
            .ThenBy(number => number)];
        // Somebody may have removed most of the people.
        bool hasCases = withCases && order.Count >= FewestForCases;
        if (hasCases) order.RemoveRange(order.Count - 2, 2);

        double kilometers = (distanceMeters ?? 5_000) / 1000.0;
        // The first one needs 3:55 min for a kilometre, and the others follow 6 to 12 s for each kilometre later.
        double seconds = 235 * kilometers;
        List<PracticeTime> times = [];
        for (int i = 0; i < order.Count; i++)
        {
            bool isSameTime = hasCases && i == SameAsBefore;
            if (i > 0 && !isSameTime) seconds += Math.Max(1, (6 + i * 5 % 7) * kilometers);
            times.Add(new PracticeTime(order[i], (long)seconds * 1000));
        }

        return times;
    }

    /// <summary>With fewer people in the race there is nothing to decide.</summary>
    private const int FewestForCases = 10;

    /// <summary>Who finishes together with the one before, counted from 0. Not among the first three, because that would be the harder case.</summary>
    private const int SameAsBefore = 5;
}

/// <summary>A race of the practice event.</summary>
/// <param name="Name">Its name. Only a distance, so it needs no translation.</param>
/// <param name="DistanceMeters">Its length.</param>
/// <param name="Start">The planned start.</param>
/// <param name="FirstNumber">The first start number.</param>
/// <param name="People">One line for each person.</param>
internal sealed record PracticeRace(string Name, int DistanceMeters, TimeOnly Start, int FirstNumber, string People);
