using System.Text.Json;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Scoring;

/// <summary>Checks the rules every standard follows, with standards a club or a cup could define (ADR 0015).</summary>
public sealed class AgeClassStandardTests
{
    /// <summary>The walking classes of a cup: up to 64 and from 65, for everyone.</summary>
    private static readonly AgeClassStandard Walking = new(
        "Walking", AgeReference.CalendarYear, [new("A", null, 0, 64, CustomLabel: "bis 64"), new("B", null, 65, null, CustomLabel: "ab 65")]);

    /// <summary>Two masters classes with the age on the day of the event.</summary>
    private static readonly AgeClassStandard ByDay = new(
        "By day", AgeReference.EventDate, [new("M35", Gender.Male, 35, 39), new("M40", Gender.Male, 40, 44)]);

    private static readonly DateOnly RaceDay = new(2027, 5, 1);

    [Theory]
    [InlineData(Gender.Female, 1963, "A")]
    [InlineData(Gender.NonBinary, 1962, "B")]
    [InlineData(Gender.Male, 1962, "B")]
    public void Assign_ClassForEveryone_IgnoresGender(Gender gender, int birthYear, string code) =>
        Walking.Assign(gender, birthYear, RaceDay).AgeClass!.Code.Should().Be(code);

    [Theory]
    [InlineData(4, 30, "M40")]
    [InlineData(5, 1, "M40")]
    [InlineData(5, 2, "M35")]
    public void Assign_ByEventDate_ChangesOnBirthday(int month, int day, string code) =>
        ByDay.Assign(Gender.Male, 1987, RaceDay, new DateOnly(1987, month, day)).AgeClass!.Code.Should().Be(code);

    // Born on 29 February 1988 and racing in 2033, a year without that day: turns 45, which has no class here.
    [Theory]
    [InlineData(2, 28, AgeClassOutcome.Assigned)]
    [InlineData(3, 1, AgeClassOutcome.NoMatchingClass)]
    public void Assign_BornOn29February_HasBirthdayOnFirstOfMarch(int month, int day, AgeClassOutcome expected) =>
        ByDay.Assign(Gender.Male, 1988, new DateOnly(2033, month, day), new DateOnly(1988, 2, 29))
            .Outcome.Should().Be(expected);

    [Fact]
    public void Assign_ByEventDateWithYearOnly_AsksForDateOnlyWhenItMatters()
    {
        // Turns 40 in 2027: 39 or 40 on the day.
        ByDay.Assign(Gender.Male, 1987, RaceDay).Should().Be(new AgeClassResult(AgeClassOutcome.BirthDateNeeded));
        // Turns 39 in 2027: 38 or 39, the same class.
        ByDay.Assign(Gender.Male, 1988, RaceDay).AgeClass!.Code.Should().Be("M35");
        // On the last day of the year everybody has had the birthday.
        ByDay.Assign(Gender.Male, 1987, new DateOnly(2027, 12, 31)).AgeClass!.Code.Should().Be("M40");
        // Turns 45 in 2027: 44 has a class, 45 has none.
        ByDay.Assign(Gender.Male, 1982, RaceDay).Outcome.Should().Be(AgeClassOutcome.BirthDateNeeded);
    }

    [Fact]
    public void Assign_BirthDateInOtherYear_IsRefused()
    {
        Func<AgeClassResult> assign = () => ByDay.Assign(Gender.Male, 1987, RaceDay, new DateOnly(1978, 5, 1));

        assign.Should().Throw<ArgumentException>().WithMessage("*does not match*");
    }

    public static TheoryData<AgeClass[], string> Contradictions() => new()
    {
        { [], "*at least one*" },
        { [new(" ", null, 0, 1)], "*no code*" },
        { [new("A", null, 5, 4)], "*A*valid range*" },
        { [new("A", null, -1, 4)], "*A*valid range*" },
        { [new("A", null, 0, 4), new("a", null, 5, 9)], "*used twice*" },
        { [new("A", Gender.Male, 0, 5), new("B", Gender.Male, 5, 9)], "*A and B overlap*" },
        { [new("A", Gender.Male, 60, null), new("B", null, 70, 79)], "*A and B overlap*" },
    };

    [Theory]
    [MemberData(nameof(Contradictions))]
    public void Create_ContradictoryClasses_IsRefusedWithReason(AgeClass[] classes, string message)
    {
        Func<AgeClassStandard> create = () => new AgeClassStandard("Test", AgeReference.CalendarYear, classes);

        create.Should().Throw<ArgumentException>().WithMessage(message);
    }

    [Fact]
    public void Create_SameAgesForDifferentGenders_IsAllowed() =>
        new AgeClassStandard("Test", AgeReference.CalendarYear,
            [new("W", Gender.Female, 0, null), new("M", Gender.Male, 0, null)]).Classes.Should().HaveCount(2);

    // An event keeps a copy of the standard as data; it must come back complete.
    [Theory]
    [InlineData(AgeReference.CalendarYear)]
    [InlineData(AgeReference.EventDate)]
    public void Json_RoundTrip_KeepsEverything(AgeReference reference)
    {
        AgeClassStandard original = new("Kopie", reference, DlvAgeClasses.Standard.Classes);

        AgeClassStandard copy = JsonSerializer.Deserialize<AgeClassStandard>(JsonSerializer.Serialize(original))!;

        copy.Should().BeEquivalentTo(original, o => o.WithStrictOrdering());
    }

    [Fact]
    public void Json_RoundTrip_KeepsLabelsOfTheClub()
    {
        AgeClassStandard copy = JsonSerializer.Deserialize<AgeClassStandard>(JsonSerializer.Serialize(Walking))!;

        copy.Classes.Select(c => c.CustomLabel).Should().Equal("bis 64", "ab 65");
    }
}
