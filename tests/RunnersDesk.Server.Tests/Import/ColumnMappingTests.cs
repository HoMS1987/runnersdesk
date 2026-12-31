using AwesomeAssertions;
using RunnersDesk.Server.Import;

namespace RunnersDesk.Server.Tests.Import;

/// <summary>Suggesting what the columns of a file mean (A-30).</summary>
public sealed class ColumnMappingTests
{
    [Fact]
    public void Suggest_GermanHeadings_FindsAllColumns()
    {
        Suggest("Lauf Musterstadt 2026\n\nStNr.;Name;Vorname;Geb.-Datum;m/w;Verein / Laufgruppe;Strecke;Zeit;Bemerkung\n1;A;B").Should().Be(
            "2: LastName=1 FirstName=2 Gender=4 Birth=3 Club=5 Race=6 Number=0 Time=7");
    }

    [Fact]
    public void Suggest_EnglishAndPolishHeadings_FindsAllColumns()
    {
        Suggest("Bib;First Name;Last name;Year of birth;Gender;Club;Race").Should().Be("1: LastName=2 FirstName=1 Gender=4 Birth=3 Club=5 Race=6 Number=0");
        Suggest("Imię;Nazwisko;Płeć;Rok urodzenia;Drużyna;Dystans").Should().Be("1: LastName=1 FirstName=0 Gender=2 Birth=3 Club=4 Race=5");
    }

    [Fact]
    public void Suggest_OneColumnForTheName_KnowsTheOrder()
    {
        Suggest("Name;Jahrgang").Should().Be("1: FullName=0 Birth=1");
        Suggest("Name, Vorname;Jahrgang").Should().Be("1: FullNameLastFirst=0 Birth=1");
    }

    /// <summary>The date says more than the year, and "Nr." is often only a running number.</summary>
    [Fact]
    public void Suggest_SeveralFittingColumns_TakesTheBest()
    {
        Suggest("Nr;Name;Jahrgang;Geburtsdatum;Startnummer").Should().Be("1: FullName=1 Birth=3 Number=4");
    }

    // "Verein/Ort" is the column of the club in Tria; only a column of its own is the town.
    [Theory]
    [InlineData("Name;Ort;Verein/Ort", "1: FullName=0 Club=2 Town=1")]
    [InlineData("Name;Wohnort", "1: FullName=0 Town=1")]
    [InlineData("Full name;City;Club", "1: FullName=0 Club=2 Town=1")]
    [InlineData("Imię i nazwisko;Miejscowość", "1: FullName=0 Town=1")]
    [InlineData("Name;Verein/Ort", "1: FullName=0 Club=1")]
    public void Suggest_Town_IsNotTheClub(string text, string expected) => Suggest(text).Should().Be(expected);

    [Theory]
    [InlineData("Lauf\nA;B")]
    [InlineData("17;10:48:42\n18;10:48:43")]
    public void Suggest_NoHeadings_SuggestsNothing(string text) => Suggest(text).Should().Be("0: ");

    [Fact]
    public void Suggest_TableStartingFarBelow_IsNotSearchedForEver()
    {
        Suggest(string.Concat(Enumerable.Repeat("x\n", 20)) + "Name;Verein").Should().Be("0: ");
    }

    // The column with remarks is a club for this person, and the one with the town is nothing.
    [Fact]
    public void DataRows_OtherHeadingsBelow_FollowWhatWasChosenAndRecogniseTheRest()
    {
        TableSheet sheet = TextTableTests.Read("Name;Ort;Info;Nr\nKim;Musterdorf;SV;1\nNr;Info;Ort;Verein;Jg;Name\n2;TV;Dorf;x;1990;Anna");
        ColumnMapping chosen = new(1, new Dictionary<ImportField, int> { [ImportField.FullName] = 0, [ImportField.Club] = 2, [ImportField.Number] = 3 });

        ColumnMapping below = chosen.DataRows(sheet)[1].Mapping;

        below.Columns.Should().BeEquivalentTo(new Dictionary<ImportField, int>
        {
            [ImportField.FullName] = 5, [ImportField.Club] = 1, [ImportField.Number] = 0, [ImportField.Birth] = 4,
        });
    }

    // "Team" says the race here. Without "Verein" it would be recognised as the club further down.
    [Fact]
    public void DataRows_ChosenColumnRecognisedAsSomethingElseBelow_KeepsTheChosenMeaning()
    {
        TableSheet sheet = TextTableTests.Read("Name;Verein;Team\nKim;SV;Staffel\nName;Team\nAnna;Staffel");
        ColumnMapping chosen = new(1, new Dictionary<ImportField, int> { [ImportField.FullName] = 0, [ImportField.Club] = 1, [ImportField.Race] = 2 });

        ColumnMapping below = chosen.DataRows(sheet)[1].Mapping;

        below.Columns.Should().BeEquivalentTo(new Dictionary<ImportField, int> { [ImportField.FullName] = 0, [ImportField.Race] = 1 });
    }

    private static string Suggest(string text)
    {
        ColumnMapping mapping = ColumnMapping.Suggest(TextTableTests.Read(text));
        ImportField[] order = [ImportField.FullName, ImportField.FullNameLastFirst, ImportField.LastName, ImportField.FirstName, ImportField.Gender,
            ImportField.Birth, ImportField.Club, ImportField.Town, ImportField.Race, ImportField.Number, ImportField.Time];
        return $"{mapping.FirstRow}: {string.Join(' ', order.Where(mapping.Columns.ContainsKey).Select(field => $"{field}={mapping.Columns[field]}"))}";
    }
}
