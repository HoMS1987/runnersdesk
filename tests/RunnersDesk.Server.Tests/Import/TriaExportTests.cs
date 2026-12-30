using System.Text;
using AwesomeAssertions;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Import;

/// <summary>
/// Files as Tria and TriaZeit write them (ADR 0020). Headings and layout follow their public source code, state of October 2018; the runners are invented.
/// </summary>
public sealed class TriaExportTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    /// <summary>The list for exchanging runners. "Nr." is the house number there, and "Mannschaft" comes in addition to the club.</summary>
    [Fact]
    public void Read_ParticipantsAsText_ReturnsAllValues()
    {
        ImportedRunner[] runners = Read(
            """
            erstellt mit Tria-12.4 am 03.10.2026 um 18:00 Uhr

            Lauf Musterstadt


            10 km  am  03.10.2026
            Gemeldete Teilnehmer

            Wettkampf;Name;Vorname;Geschl.;Jahrg.;Straße;Nr.;PLZ;Ort;Verein/Ort;Mannschaft;Startnr.;Abschn.1
            10 km;Müller;Anna;W;1961;Beispielweg;5;01234;Musterstadt;SV Beispiel;Die Flitzer;17;10:48:42
            """);

        runners.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new ImportedRunner(10, "Anna", "Müller", Gender.Female, 1961, null, "SV Beispiel", "10 km", 17, [], "Musterstadt"));
    }

    /// <summary>Result lists come one below the other, each with titles and headings, sometimes with other columns.</summary>
    [Fact]
    public void Read_SeveralListsInOneFile_ReturnsOnlyRunnersOfAll()
    {
        ImportedRunner[] runners = Read(
            """
            Lauf Musterstadt


            10 km  am  03.10.2026
            Ergebnisliste

            Rng;Snr;Name, Vorname;Verein/Ort;Jg;Ak;Endzeit
            1;17;Muster, Anna;SV Beispiel;1961;W65;00:48:42


            10 km  am  03.10.2026
            Ergebnisliste

            Rng;Snr;Name, Vorname;Verein/Ort;Jg;Ak;Endzeit
            1;18;Probe, Ben;;1970;M55;00:49:00


            5 km  am  03.10.2026
            Ergebnisliste

            Rng;Name, Vorname;Snr;Jg;Endzeit
            1;Test, Cleo;19;2001;00:20:00
            """);

        runners.Select(runner => $"{runner.Line} {runner.FirstName} {runner.LastName} {runner.Number} {runner.BirthYear} {runner.Club}").Should().Equal(
            "8 Anna Muster 17 1961 SV Beispiel", "15 Ben Probe 18 1970 ", "22 Cleo Test 19 2001 ");
        runners.SelectMany(runner => runner.Problems).Should().BeEmpty();
    }

    /// <summary>A column chosen by the club must also hold for the lists below with the same headings.</summary>
    [Fact]
    public void Read_ChangedMapping_HoldsForAllListsWithTheSameHeadings()
    {
        TableSheet sheet = TextTableTests.Read("Name, Vorname;Verein;Ort\nMuster, Anna;A;B\nName, Vorname;Verein;Ort\nProbe, Ben;C;D");
        ColumnMapping changed = new(1, new Dictionary<ImportField, int> { [ImportField.FullNameLastFirst] = 0, [ImportField.Club] = 2 });

        ImportedRunner.Read(sheet, changed, Today).Select(runner => runner.Club).Should().Equal("B", "D");
    }

    [Fact]
    public void Read_ResultsAsText_ReturnsTimesOfAllLists()
    {
        TableSheet sheet = TextTableTests.Read("Snr;Endzeit;Nettozeit\n17;00:48:42,3;00:48:40,0\n5 km\nSnr;Endzeit;Nettozeit\n18;01:02:04,0;01:02:00,0");

        ImportedTime.Read(sheet, ColumnMapping.Suggest(sheet), ImportedTimeKind.RaceTime).Select(time => (time.Number, time.TimeMs)).Should().Equal((17, 2_922_300), (18, 3_724_000));
    }

    /// <summary>A lonely name at the end of a list is a runner with missing values, not a title.</summary>
    [Fact]
    public void Read_RowWithOnlyAName_IsKept() => Read("Name;Verein\nAnna Muster\nBen Probe;X")[0].LastName.Should().Be("Muster");

    /// <summary>TriaZeit fills numbers with zeros and also saves numbers without a time.</summary>
    [Fact]
    public void Read_FileOfTriaZeit_UnderstandsItsForms()
    {
        ImportedTime[] times = [.. ImportedTime.Read(TextTableTests.Read("0017\t10:48:42,35\r\n0004\t\r\n"), ColumnMapping.TriaZeit, ImportedTimeKind.TimeOfDay)];

        times.Select(time => (time.Number, time.TimeMs)).Should().Equal((17, 38_922_350), (4, null));
    }

    private static ImportedRunner[] Read(string text)
    {
        // Tria writes the letters of Windows.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        TableSheet sheet = TableFile.Read(Encoding.GetEncoding(1252).GetBytes(text)).Sheets[0];
        return [.. ImportedRunner.Read(sheet, ColumnMapping.Suggest(sheet), Today)];
    }
}
