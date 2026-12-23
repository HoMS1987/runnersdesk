using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Scoring;

/// <summary>Checks the delivered DLV standard against DLO § 3 (25.07.2026), both edges of every kind of class.</summary>
public sealed class DlvAgeClassesTests
{
    private static readonly DateOnly RaceDay = new(2027, 5, 1);

    [Theory]
    [InlineData(6, "MU8")]
    [InlineData(7, "MU8")]
    [InlineData(8, "MU10")]
    [InlineData(9, "MU10")]
    [InlineData(10, "MU12")]
    [InlineData(11, "MU12")]
    [InlineData(12, "MU14")]
    [InlineData(13, "MU14")]
    [InlineData(14, "MU16")]
    [InlineData(15, "MU16")]
    [InlineData(16, "MU18")]
    [InlineData(17, "MU18")]
    [InlineData(18, "MU20")]
    [InlineData(19, "MU20")]
    [InlineData(20, "MHK")]
    [InlineData(29, "MHK")]
    [InlineData(30, "M30")]
    [InlineData(34, "M30")]
    [InlineData(35, "M35")]
    [InlineData(64, "M60")]
    [InlineData(65, "M65")]
    [InlineData(99, "M95")]
    [InlineData(100, "M100")]
    [InlineData(104, "M100")]
    public void Assign_AgeInYearOfEvent_GivesDloClass(int age, string code) =>
        DlvAgeClasses.Standard.Assign(Gender.Male, RaceDay.Year - age, RaceDay)
            .AgeClass!.Code.Should().Be(code);

    [Theory]
    [InlineData(Gender.Female, "W45")]
    [InlineData(Gender.Male, "M45")]
    [InlineData(Gender.NonBinary, "NB45")]
    public void Assign_EachGender_GetsItsOwnClass(Gender gender, string code) =>
        DlvAgeClasses.Standard.Assign(gender, 1980, RaceDay).AgeClass!.Code.Should().Be(code);

    // § 3: the class changes at the start of the calendar year, not on the birthday.
    [Theory]
    [InlineData(2027, 1, 1)]
    [InlineData(2027, 12, 31)]
    public void Assign_BirthdayLaterInYear_CountsWholeYear(int year, int month, int day) =>
        DlvAgeClasses.Standard.Assign(Gender.Female, 1987, new DateOnly(year, month, day), new DateOnly(1987, 7, 15))
            .AgeClass!.Code.Should().Be("W40");

    // The DLO has no class for children under 6, and a mistyped year must not land in one.
    [Theory]
    [InlineData(2022)]
    [InlineData(2072)]
    public void Assign_TooYoungOrInFuture_HasNoClass(int birthYear) =>
        DlvAgeClasses.Standard.Assign(Gender.Male, birthYear, RaceDay)
            .Should().Be(new AgeClassResult(AgeClassOutcome.NoMatchingClass));

    [Theory]
    [InlineData(7, 2_000, false)]
    [InlineData(7, 2_001, true)]
    [InlineData(9, 3_001, true)]
    [InlineData(11, 5_000, false)]
    [InlineData(11, 5_001, true)]
    [InlineData(40, 100_000, false)]
    public void IsTooFar_FollowsRecommendationForChildren(int age, int meters, bool expected) =>
        DlvAgeClasses.Standard.Assign(Gender.Female, RaceDay.Year - age, RaceDay)
            .AgeClass!.IsTooFar(meters).Should().Be(expected);

    // The interface is German and English (A-95): a text here would show up untranslated.
    [Fact]
    public void Classes_CarryNoTextInOneLanguage() =>
        DlvAgeClasses.Standard.Classes.Should().OnlyContain(c => c.CustomLabel == null);
}
