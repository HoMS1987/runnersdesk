using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Scoring;

/// <summary>Checks the rounding of finished running times (ADR 0037, A-110, IWR TR19.10).</summary>
public sealed class RoundingRuleTests
{
    /// <summary>24 minutes and 31 seconds, the example of docs/handzeitnahme.md.</summary>
    private const long Base = ((24 * 60) + 31) * 1000;

    // Both edges of a second, the edges of the half, and a value just past a tenth.
    [Theory]
    [InlineData(RoundingMode.Up, 0, 0)]
    [InlineData(RoundingMode.Up, 1, 1000)]
    [InlineData(RoundingMode.Up, 499, 1000)]
    [InlineData(RoundingMode.Up, 500, 1000)]
    [InlineData(RoundingMode.Up, 999, 1000)]
    [InlineData(RoundingMode.Up, 1000, 1000)]
    [InlineData(RoundingMode.HalfUp, 0, 0)]
    [InlineData(RoundingMode.HalfUp, 1, 0)]
    [InlineData(RoundingMode.HalfUp, 499, 0)]
    [InlineData(RoundingMode.HalfUp, 500, 1000)]
    [InlineData(RoundingMode.HalfUp, 999, 1000)]
    [InlineData(RoundingMode.Down, 0, 0)]
    [InlineData(RoundingMode.Down, 1, 0)]
    [InlineData(RoundingMode.Down, 500, 0)]
    [InlineData(RoundingMode.Down, 999, 0)]
    [InlineData(RoundingMode.Down, 1000, 1000)]
    public void Round_ToWholeSecond_FollowsMode(RoundingMode mode, long millis, long expected) =>
        new RoundingRule(mode, TimePrecision.Second).Round(Base + millis).Should().Be(Base + expected);

    [Theory]
    [InlineData(RoundingMode.Up, 0, 0)]
    [InlineData(RoundingMode.Up, 1, 100)]
    [InlineData(RoundingMode.Up, 100, 100)]
    [InlineData(RoundingMode.Up, 101, 200)]
    [InlineData(RoundingMode.Up, 980, 1000)]
    [InlineData(RoundingMode.HalfUp, 449, 400)]
    [InlineData(RoundingMode.HalfUp, 450, 500)]
    [InlineData(RoundingMode.Down, 499, 400)]
    [InlineData(RoundingMode.Down, 999, 900)]
    public void Round_ToTenth_FollowsMode(RoundingMode mode, long millis, long expected) =>
        new RoundingRule(mode, TimePrecision.Tenth).Round(Base + millis).Should().Be(Base + expected);

    // The examples printed in the rules: 2:09:44.3 becomes 2:09:45 (TR19.10.2), 10.11 becomes 10.2 (TR19.10.1).
    [Fact]
    public void Round_ExamplesOfTheRules_Match()
    {
        RoundingRule.Road.Round(7_784_300).Should().Be(7_785_000);
        RoundingRule.Track.Round(10_110).Should().Be(10_200);
    }

    // A tap after more than a day: far beyond what float could hold exactly.
    [Theory]
    [InlineData(100_000_000_000, 100_000_000_000)]
    [InlineData(100_000_000_001, 100_000_001_000)]
    public void Round_VeryLongTime_StaysExact(long millis, long expected) =>
        RoundingRule.Road.Round(millis).Should().Be(expected);

    // A forgotten setting must end at the rule of the association, not at some other rounding.
    [Fact]
    public void Default_IsTheRoadRule() => default(RoundingRule).Should().Be(RoundingRule.Road);

    [Fact]
    public void Round_NegativeTime_IsRefused()
    {
        Func<long> round = () => RoundingRule.Road.Round(-1);

        round.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData((RoundingMode)99, TimePrecision.Second)]
    [InlineData(RoundingMode.Up, (TimePrecision)99)]
    public void Round_UnknownSetting_IsRefused(RoundingMode mode, TimePrecision precision)
    {
        Func<long> round = () => new RoundingRule(mode, precision).Round(1);

        round.Should().Throw<InvalidOperationException>();
    }
}
