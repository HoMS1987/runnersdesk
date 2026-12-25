using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Scoring;

/// <summary>Checks which of several recordings of one runner counts (ADR 0037, A-55, IWR TR19.11).</summary>
public sealed class FinishRecordingsTests
{
    /// <summary>1 hour, 2 minutes and 3 seconds.</summary>
    private const long Base = 3_723_000;

    /// <summary>A recording whose sequence number says nothing about the time, unless a test sets it.</summary>
    private static FinishRecording On(int device, long millis, long seq = 1) =>
        new(Guid.NewGuid(), new Guid(device, 0, 0, new byte[8]), seq, Base + millis);

    [Fact]
    public void Merge_SingleRecording_Counts()
    {
        FinishRecording only = On(1, 345);

        FinishRecordings.Merge([only]).Should().Be(new MergedRecording(only, NeedsReview: false));
    }

    [Fact]
    public void Merge_SameDevice_TakesFirstTapNotTheLonger()
    {
        FinishRecording first = On(1, 100, seq: 7);
        FinishRecording second = On(1, 600, seq: 8);
        FinishRecording third = On(1, 900, seq: 9);

        FinishRecordings.Merge([third, first, second]).Should().Be(new MergedRecording(first, NeedsReview: false));
    }

    // Two taps can be converted with different clock samples, so the later tap can get the earlier time.
    [Fact]
    public void Merge_SameDevice_TrustsSequenceMoreThanTime()
    {
        FinishRecording first = On(1, 20, seq: 7);
        FinishRecording second = On(1, 10, seq: 8);

        FinishRecordings.Merge([second, first]).Counting.Should().Be(first);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Merge_TwoDevices_TakesTheLongerWithItsExactTime(bool longerFirst)
    {
        // The device ids run against the times here and below, so sorting by device cannot look right by accident.
        FinishRecording shorter = On(2, 499);
        FinishRecording longer = On(1, 501);

        MergedRecording merged = FinishRecordings.Merge(longerFirst ? [longer, shorter] : [shorter, longer]);

        merged.Should().Be(new MergedRecording(longer, NeedsReview: false));
        merged.Counting.TimeMs.Should().Be(3_723_501);
    }

    // The second tap of a device is not a clock of its own: without this, three "clocks" would give the middle one.
    [Fact]
    public void Merge_TwoDevicesOneTappedTwice_ComparesOnlyFirstTaps()
    {
        FinishRecording first = On(1, 100, seq: 1);
        FinishRecording again = On(1, 400, seq: 2);
        FinishRecording other = On(2, 700, seq: 1);

        FinishRecordings.Merge([first, again, other]).Counting.Should().Be(other);
        // The first tap of the second device is the shorter one here, and its second tap must not win.
        FinishRecording late = On(2, 900, seq: 5);
        FinishRecordings.Merge([late, On(2, 50, seq: 4), first]).Counting.Should().Be(first);
    }

    [Theory]
    [InlineData(0, 1, 2)]
    [InlineData(1, 0, 2)]
    [InlineData(2, 1, 0)]
    [InlineData(1, 2, 0)]
    public void Merge_ThreeDevices_TakesTheMiddleOne(int a, int b, int c)
    {
        FinishRecording[] recordings = [On(2, 100), On(3, 450), On(1, 900)];

        FinishRecordings.Merge([recordings[a], recordings[b], recordings[c]]).Counting.Should().Be(recordings[1]);
    }

    /// <summary>All rounding rules a club can choose.</summary>
    public static TheoryData<RoundingMode, TimePrecision> AllRules() =>
        new MatrixTheoryData<RoundingMode, TimePrecision>(Enum.GetValues<RoundingMode>(), Enum.GetValues<TimePrecision>());

    // The code picks by exact time only. This holds it against the wording of TR19.11, which compares rounded times.
    [Theory]
    [MemberData(nameof(AllRules))]
    public void Merge_AnyRounding_GivesTheOfficialTimeOfTheRule(RoundingMode mode, TimePrecision precision)
    {
        RoundingRule rule = new(mode, precision);
        long[] millis = [0, 1, 99, 100, 101, 499, 500, 501, 999, 1000, 1001, 1500, 2001];

        foreach (long a in millis)
        {
            foreach (long b in millis)
            {
                Official(On(1, a), On(2, b)).Should().Be(Math.Max(rule.Round(Base + a), rule.Round(Base + b)));
                foreach (long c in millis)
                {
                    long[] rounded = [rule.Round(Base + a), rule.Round(Base + b), rule.Round(Base + c)];
                    IGrouping<long, long>? shared = rounded.GroupBy(t => t).FirstOrDefault(g => g.Count() >= 2);
                    long expected = shared?.Key ?? rounded.Order().ElementAt(1);

                    Official(On(1, a), On(2, b), On(3, c)).Should().Be(expected, "of {0}, {1} and {2}", a, b, c);
                }
            }
        }

        long Official(params FinishRecording[] recordings) =>
            rule.Round(FinishRecordings.Merge(recordings).Counting.TimeMs);
    }

    [Fact]
    public void Merge_FourDevices_TakesTheLongerOfTheMiddleTwo()
    {
        FinishRecording expected = On(1, 300);

        FinishRecordings.Merge([On(2, 400), expected, On(4, 100), On(3, 200)]).Counting.Should().Be(expected);
    }

    [Theory]
    [InlineData(1000, false)]
    [InlineData(1001, true)]
    public void Merge_MoreThanOneSecondApart_NeedsReview(long apart, bool expected)
    {
        FinishRecordings.Merge([On(1, 0), On(2, apart)]).NeedsReview.Should().Be(expected);
        // The order of the input and the number of devices must not matter, nor a middle one close to both.
        FinishRecordings.Merge([On(1, apart), On(2, 500), On(3, 0)]).NeedsReview.Should().Be(expected);
        // A-55 names no exception for the same phone, so the second tap counts for the check as well.
        FinishRecordings.Merge([On(1, 0, seq: 1), On(1, apart, seq: 2)]).NeedsReview.Should().Be(expected);
    }

    [Fact]
    public void Merge_SameTimeOnTwoDevices_DoesNotDependOnInputOrder()
    {
        FinishRecording a = On(1, 250);
        FinishRecording b = On(2, 250);

        FinishRecordings.Merge([a, b]).Should().Be(FinishRecordings.Merge([b, a]));
    }

    [Fact]
    public void Merge_NoRecording_IsRefused()
    {
        Func<MergedRecording> merge = () => FinishRecordings.Merge([]);

        merge.Should().Throw<ArgumentException>().WithMessage("*at least one*");
    }
}
