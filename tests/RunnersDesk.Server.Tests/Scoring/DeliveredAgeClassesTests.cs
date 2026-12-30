using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Scoring;

/// <summary>Checks the delivered standards besides the DLV one against their sources, both edges of every kind of class.</summary>
public sealed class DeliveredAgeClassesTests
{
    private static readonly DateOnly RaceDay = new(2027, 5, 1);

    // WO 2026, 1.1. U23 is a class of its own there, and U10 has no lower edge.
    [Theory]
    [InlineData(0, "U10 M")]
    [InlineData(9, "U10 M")]
    [InlineData(10, "U12 M")]
    [InlineData(11, "U12 M")]
    [InlineData(12, "U14 M")]
    [InlineData(13, "U14 M")]
    [InlineData(14, "U16 M")]
    [InlineData(15, "U16 M")]
    [InlineData(16, "U18 M")]
    [InlineData(17, "U18 M")]
    [InlineData(18, "U20 M")]
    [InlineData(19, "U20 M")]
    [InlineData(20, "U23 M")]
    [InlineData(22, "U23 M")]
    [InlineData(23, "M")]
    [InlineData(29, "M")]
    [InlineData(30, "M30")]
    [InlineData(34, "M30")]
    [InlineData(79, "M75")]
    [InlineData(80, "M80")]
    [InlineData(101, "M80")]
    public void Assign_Swiss_GivesClassOfTheRules(int age, string code) =>
        SwissAgeClasses.Standard.Assign(Gender.Male, RaceDay.Year - age, RaceDay).AgeClass!.Code.Should().Be(code);

    // WO 2026, 1.5 a.
    [Theory]
    [InlineData(9, 2_000, 2_001)]
    [InlineData(11, 3_000, 3_001)]
    [InlineData(13, 5_000, 5_001)]
    [InlineData(15, 10_000, 10_001)]
    [InlineData(17, 21_100, 25_000)]
    public void IsTooFar_Swiss_FollowsTheRules(int age, int allowed, int tooFar) =>
        CheckLimit(SwissAgeClasses.Standard, age, allowed, tooFar);

    // DLO § 7, pages 13 and 17. A half marathon and a marathon are often entered as rounded kilometres.
    [Theory]
    [InlineData(13, 7_500, 7_501)]
    [InlineData(15, 10_000, 10_001)]
    [InlineData(17, 25_000, 25_001)]
    [InlineData(19, 42_200, 50_000)]
    public void IsTooFar_Dlv_FollowsTheTableForYouth(int age, int allowed, int tooFar) =>
        CheckLimit(DlvAgeClasses.Standard, age, allowed, tooFar);

    // WMA rule 3.2.
    [Theory]
    [InlineData(35, "W35")]
    [InlineData(39, "W35")]
    [InlineData(40, "W40")]
    [InlineData(99, "W95")]
    [InlineData(100, "W100+")]
    [InlineData(107, "W100+")]
    public void Assign_Wma_GivesClassOfTheRules(int age, string code) =>
        WmaAgeClasses.Standard.Assign(Gender.Female, RaceDay.Year - age, RaceDay, new DateOnly(RaceDay.Year - age, 1, 1))
            .AgeClass!.Code.Should().Be(code);

    // WMA rule 3.1: the date of birth counts on the first day of the competition, not the year.
    [Theory]
    [InlineData(5, 1, "W40")]
    [InlineData(5, 2, "W35")]
    public void Assign_Wma_ChangesOnTheBirthday(int month, int day, string code) =>
        WmaAgeClasses.Standard.Assign(Gender.Female, 1987, RaceDay, new DateOnly(1987, month, day)).AgeClass!.Code.Should().Be(code);

    [Theory]
    [InlineData(16, "W16")]
    [InlineData(19, "W16")]
    [InlineData(20, "W20")]
    [InlineData(29, "W20")]
    [InlineData(30, "W30")]
    [InlineData(39, "W30")]
    [InlineData(69, "W60")]
    [InlineData(70, "W70")]
    [InlineData(95, "W70")]
    public void Assign_TenYears_GivesTenYearClass(int age, string code) =>
        // Born on the last day of the year, so that a rule by birthday would give another age.
        TenYearAgeClasses.Standard.Assign(Gender.Female, RaceDay.Year - age, RaceDay, new DateOnly(RaceDay.Year - age, 12, 31))
            .AgeClass!.Code.Should().Be(code);

    [Theory]
    [InlineData("WMA", 34)]
    [InlineData("TenYears", 15)]
    public void Assign_YoungerThanTheFirstClass_HasNoClass(string standard, int age) =>
        (standard == "WMA" ? WmaAgeClasses.Standard : TenYearAgeClasses.Standard)
            .Assign(Gender.Male, RaceDay.Year - age, RaceDay, new DateOnly(RaceDay.Year - age, 1, 1))
            .Outcome.Should().Be(AgeClassOutcome.NoMatchingClass);

    // Swiss rules count the calendar year, so the birthday later in the year already counts.
    [Fact]
    public void Assign_Swiss_CountsWholeYear() =>
        SwissAgeClasses.Standard.Assign(Gender.Female, 1997, RaceDay, new DateOnly(1997, 12, 31)).AgeClass!.Code.Should().Be("W30");

    // Clubs choose how non-binary runners are ranked (A-07); only the WMA rules know men and women alone.
    [Fact]
    public void Assign_NonBinary_HasClassExceptAtWma() =>
        DeliveredAgeClasses.All.Where(s => s.Assign(Gender.NonBinary, 1980, RaceDay, new DateOnly(1980, 1, 1)).Outcome != AgeClassOutcome.Assigned)
            .Should().Equal(WmaAgeClasses.Standard);

    [Fact]
    public void All_ListsEveryStandardOnce_DlvFirst() =>
        DeliveredAgeClasses.All.Should().Equal(
            DlvAgeClasses.Standard, SwissAgeClasses.Standard, WmaAgeClasses.Standard, TenYearAgeClasses.Standard);

    // The interface is German and English (A-95): a text here would show up untranslated.
    [Fact]
    public void All_CarryNoTextInOneLanguage() =>
        DeliveredAgeClasses.All.SelectMany(s => s.Classes).Should().OnlyContain(c => c.CustomLabel == null);

    private static void CheckLimit(AgeClassStandard standard, int age, int allowed, int tooFar)
    {
        foreach (Gender gender in Enum.GetValues<Gender>())
        {
            AgeClass found = standard.Assign(gender, RaceDay.Year - age, RaceDay).AgeClass!;
            found.IsTooFar(allowed).Should().BeFalse();
            found.IsTooFar(tooFar).Should().BeTrue();
        }
    }
}
