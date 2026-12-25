using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Scoring;

/// <summary>Checks the distance of races over a fixed time (ADR 0037, A-45, IWR TR18.3).</summary>
public sealed class HourRunTests
{
    [Theory]
    // 37 laps of 400 m and 150.7 m, the example of docs/handzeitnahme.md.
    [InlineData(37, 400_000, 150_700, 14_950)]
    [InlineData(37, 400_000, 150_999, 14_950)]
    [InlineData(37, 400_000, 151_000, 14_951)]
    [InlineData(0, 400_000, 999, 0)]
    // 3 laps of 333.4 m and 0.8 m are 1001.0 m: rounding the parts one by one would lose 2 m.
    [InlineData(3, 333_400, 800, 1_001)]
    // An ultra over many laps, more millimetres than an int holds.
    [InlineData(500, 5_000_000, 1_999, 2_500_001)]
    public void WholeMeters_RoundsTheTotalDown(int laps, int lapMillimeters, int rest, long expected) =>
        HourRun.WholeMeters(laps, lapMillimeters, rest).Should().Be(expected);

    [Theory]
    [InlineData(-1, 400_000, 0)]
    [InlineData(1, -400_000, 0)]
    [InlineData(1, 400_000, -1)]
    public void WholeMeters_NegativeInput_IsRefused(int laps, int lapMillimeters, int rest)
    {
        Func<long> calculate = () => HourRun.WholeMeters(laps, lapMillimeters, rest);

        calculate.Should().Throw<ArgumentOutOfRangeException>();
    }
}
