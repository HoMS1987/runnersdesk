using System.Globalization;
using AwesomeAssertions;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Import;

/// <summary>Reading runners from a table (A-06, A-07, A-08, A-30). All names are invented.</summary>
public sealed class ImportedRunnerTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    [Fact]
    public void Read_CompleteRow_ReturnsAllValues()
    {
        ImportedRunner runner = Read("Nr;Vorname;Nachname;Geschlecht;Geburtsdatum;Verein;Strecke\n17;Anna;Muster;w;03.10.1961;SV Beispiel;10 km\n18;Ben;Probe;m;1970;-;5 km")[0];

        runner.Should().BeEquivalentTo(new ImportedRunner(2, "Anna", "Muster", Gender.Female, 1961, new DateOnly(1961, 10, 3), "SV Beispiel", "10 km", 17, []));
        runner.IsUsable.Should().BeTrue();
    }

    // Only a clear yes counts. What nobody can read is reported, because the consent would otherwise get lost unnoticed.
    [Theory]
    [InlineData("Ja", true, false)]
    [InlineData("x", true, false)]
    [InlineData("TRUE", true, false)]
    [InlineData("nein", false, false)]
    [InlineData("0", false, false)]
    [InlineData("", false, false)]
    [InlineData("vielleicht", false, true)]
    public void Read_Consent_NeedsAClearYes(string text, bool agreed, bool reported)
    {
        ImportedRunner runner = Read($"Name;Daten merken\nAnna Muster;{text}")[0];

        runner.AgreedOn.Should().Be(agreed ? Today : null);
        runner.Problems.Should().BeEquivalentTo(
            reported ? [new RowProblem(ImportField.Agreed, RowProblemKind.Invalid, text)] : Array.Empty<RowProblem>());
    }

    // It can also be the consent to the terms of a portal, so somebody has to choose the column.
    [Fact]
    public void Read_ColumnThatOnlySaysConsent_IsNotTakenByItself() => Read("Name;Verein;Zustimmung\nAnna Muster;X;ja")[0].AgreedOn.Should().BeNull();

    [Fact]
    public void Read_RowsAboveTheHeadings_AreNoRunners() => Read("Lauf;Musterstadt\nName;Verein\nAnna Muster;X").Should().ContainSingle().Which.Line.Should().Be(3);

    [Fact]
    public void Read_DashAsValue_IsNoClub() => Read("Name;Verein\nBen Probe;-")[0].Club.Should().BeNull();

    [Fact]
    public void Read_ExcelFile_ReturnsRunners()
    {
        TableSheet sheet = TableFile.Read(ExcelFile.Create(["Vorname", "Nachname", "Geburtsdatum", "Startnummer"], ["Anna", "Muster", new ExcelFile.Formatted(22_557, "dd.mm.yyyy"), 17])).Sheets[0];

        ImportedRunner runner = ImportedRunner.Read(sheet, ColumnMapping.Suggest(sheet), Today).Should().ContainSingle().Subject;

        runner.BirthDate.Should().Be(new DateOnly(1961, 10, 3));
        runner.Number.Should().Be(17);
    }

    [Theory]
    [InlineData("Name", "Anna Muster", "Anna|Muster", false)]
    [InlineData("Name", "Muster, Anna Maria", "Anna Maria|Muster", false)]
    [InlineData("Name", "Anna Maria Muster", "Anna Maria|Muster", true)]
    [InlineData("Name", "Anna von der Heide", "Anna|von der Heide", true)]
    [InlineData("Name, Vorname", "Muster Anna", "Anna|Muster", false)]
    [InlineData("Name, Vorname", "Muster Anna Maria", "Anna Maria|Muster", true)]
    [InlineData("Name, Vorname", "von der Heide Anna", "Anna|von der Heide", true)]
    [InlineData("Name, Vorname", "Muster, Anna", "Anna|Muster", false)]
    public void Read_NameInOneColumn_SplitsItAndSaysWhenGuessed(string heading, string name, string expected, bool guessed)
    {
        ImportedRunner runner = Read($"{heading};Verein\n{name};X")[0];

        $"{runner.FirstName}|{runner.LastName}".Should().Be(expected);
        runner.Problems.Select(problem => problem.Kind).Should().Equal(guessed ? [RowProblemKind.NameSplitGuessed] : []);
    }

    [Fact]
    public void Read_OnlyOneName_IsNotUsable()
    {
        ImportedRunner runner = Read("Name;Verein\nAnna;X")[0];

        runner.IsUsable.Should().BeFalse();
        runner.Problems.Should().Equal(new RowProblem(ImportField.FullName, RowProblemKind.Invalid, "Anna"));
    }

    [Theory]
    [InlineData("W", Gender.Female)]
    [InlineData("Frau", Gender.Female)]
    [InlineData("K", Gender.Female)]
    [InlineData("männlich", Gender.Male)]
    [InlineData("M", Gender.Male)]
    [InlineData("divers", Gender.NonBinary)]
    [InlineData("non-binary", Gender.NonBinary)]
    public void Read_Gender_UnderstandsUsualWords(string text, Gender expected) => Read($"Name;Geschlecht\nAnna Muster;{text}")[0].Gender.Should().Be(expected);

    [Theory]
    [InlineData("1961", 1961, null)]
    [InlineData("61", 1961, null)]
    [InlineData("26", 2026, null)]
    [InlineData("27", 1927, null)]
    [InlineData("3.10.61", 1961, "1961-10-03")]
    [InlineData("1961-10-03 00:00:00", 1961, "1961-10-03")]
    [InlineData("3/10/1961", 1961, "1961-10-03")]
    [InlineData("10/23/1961", 1961, "1961-10-23")]
    [InlineData("31.12.1961", 1961, "1961-12-31")]
    public void Read_Birth_UnderstandsYearsAndDates(string text, int year, string? date)
    {
        ImportedRunner runner = Read($"Name;Jahrgang\nAnna Muster;{text}")[0];

        runner.BirthYear.Should().Be(year);
        runner.BirthDate.Should().Be(date is null ? null : DateOnly.Parse(date, CultureInfo.InvariantCulture));
        runner.Problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("1899")]
    [InlineData("2027")]
    [InlineData("31.12.2026")]
    [InlineData("31.02.1961")]
    [InlineData("10.23.1961")]
    [InlineData("M45")]
    public void Read_ImpossibleBirth_IsNamedAndTheRunnerStays(string text)
    {
        ImportedRunner runner = Read($"Name;Jahrgang\nAnna Muster;{text}")[0];

        runner.BirthYear.Should().BeNull();
        runner.IsUsable.Should().BeTrue();
        runner.Problems.Should().Equal(new RowProblem(ImportField.Birth, RowProblemKind.Invalid, text));
    }

    /// <summary>Numbers are often given out later, so a missing one is normal.</summary>
    [Fact]
    public void Read_MissingValues_AreNamedExceptTheNumber()
    {
        Read("Nr;Vorname;Nachname;Geschlecht;Jahrgang;Verein\n;;Muster;;;")[0].Problems.Should().Equal(
            new RowProblem(ImportField.FirstName, RowProblemKind.Missing), new RowProblem(ImportField.Gender, RowProblemKind.Missing), new RowProblem(ImportField.Birth, RowProblemKind.Missing));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("12a")]
    [InlineData("99999999999")]
    public void Read_ImpossibleNumber_IsNamed(string text)
    {
        Read($"Nr;Name\n{text};Anna Muster")[0].Problems.Should().Equal(new RowProblem(ImportField.Number, RowProblemKind.Invalid, text));
    }

    [Fact]
    public void Read_SamePersonOrNumber_PointsToTheFirstRow()
    {
        IReadOnlyList<ImportedRunner> runners = Read("Nr;Name;Jahrgang\n1;Anna Müller;1961\n2;Anna Müller;1990\n3;ANNA MÜLLER;61\n1;Ben Probe;1970");

        runners.Select(runner => runner.Problems.Count).Should().Equal(0, 0, 1, 1);
        runners[2].Problems.Should().Equal(new RowProblem(ImportField.LastName, RowProblemKind.Duplicate, "ANNA MÜLLER", 2));
        runners[3].Problems.Should().Equal(new RowProblem(ImportField.Number, RowProblemKind.Duplicate, "1", 2));
    }

    [Fact]
    public void Read_NoColumnForTheName_IsRefused()
    {
        ((Action)(() => Read("Nachname;Verein\nMuster;X"))).Should().Throw<ArgumentException>();
    }

    private static IReadOnlyList<ImportedRunner> Read(string text)
    {
        TableSheet sheet = TextTableTests.Read(text);
        return ImportedRunner.Read(sheet, ColumnMapping.Suggest(sheet), Today);
    }
}
