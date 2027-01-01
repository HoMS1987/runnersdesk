using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Scoring;

/// <summary>Checks the places by order of arrival (ADR 0037, A-57, A-111, IWR TR18.2 and TR21.1).</summary>
public sealed class PlacesTests
{
    /// <summary>1 hour, 2 minutes and 3 seconds.</summary>
    private const long Base = 3_723_000;

    // Ids ascend from A to E, so a wrong order cannot hide behind random ids.
    private static readonly Guid A = Id(1), B = Id(2), C = Id(3), D = Id(4), E = Id(5);

    private static readonly Guid Together = Id(100), OtherTogether = Id(101);

    private static Guid Id(int number) => new(number, 0, 0, new byte[8]);

    private static RunnerResult Finished(Guid runner, long millis, int? order = null, Guid? shared = null) =>
        new(runner, RunnerStatus.Regular, Base + millis, order, shared);

    private static RunnerPlace Place(Guid runner, int? place, bool undecided = false) => new(runner, place, undecided);

    // All three are 1:02:04 in the list after rounding up, and still have different places (A-111).
    [Fact]
    public void Assign_SameRoundedTime_FollowsExactTime() =>
        Places.Assign([Finished(A, 900), Finished(B, 1), Finished(C, 2)])
            .Should().Equal(Place(B, 1), Place(C, 2), Place(A, 3));

    // Hand in hand over the line, but the taps are 30 ms apart. The next runner is third (high jump example after IWR TR26.9).
    [Fact]
    public void Assign_PlaceSharedByClub_NextPlaceStaysEmpty() =>
        Places.Assign([
                Finished(D, 900), Finished(C, 500), Finished(B, 100, shared: Together), Finished(A, 130, shared: Together)])
            .Should().Equal(Place(B, 1), Place(A, 1), Place(C, 3), Place(D, 4));

    [Fact]
    public void Assign_TwoSharedPlaces_AreKeptApart() =>
        Places.Assign([
                Finished(A, 100, shared: Together), Finished(B, 110, shared: Together), Finished(E, 120),
                Finished(C, 200, shared: OtherTogether), Finished(D, 210, shared: OtherTogether)])
            .Should().Equal(Place(A, 1), Place(B, 1), Place(E, 3), Place(C, 4), Place(D, 4));

    // The decision of the club counts even if somebody was recorded in between.
    [Fact]
    public void Assign_RunnerBetweenThoseSharing_ComesAfterThem() =>
        Places.Assign([Finished(A, 100, shared: Together), Finished(B, 200), Finished(C, 300, shared: Together)])
            .Should().Equal(Place(A, 1), Place(C, 1), Place(B, 3));

    [Fact]
    public void Assign_SameExactTime_GivesTheBestPossiblePlaceAndAsksForDecision()
    {
        RunnerResult[] results = [Finished(C, 500), Finished(D, 700), Finished(B, 500), Finished(A, 100)];
        RunnerPlace[] expected = [Place(A, 1), Place(B, 2, undecided: true), Place(C, 2, undecided: true), Place(D, 4)];

        Places.Assign(results).Should().Equal(expected);
        Places.Assign([.. results.Reverse()]).Should().Equal(expected);
    }

    [Fact]
    public void Assign_SameExactTimeWithOrderOfClub_IsDecided() =>
        Places.Assign([Finished(A, 500, order: 3), Finished(B, 500, order: 1), Finished(C, 500, order: 2)])
            .Should().Equal(Place(B, 1), Place(C, 2), Place(A, 3));

    // The order only separates equal times; it must not move somebody past a faster runner.
    [Fact]
    public void Assign_OrderOfClubAtDifferentTimes_ChangesNothing() =>
        Places.Assign([Finished(A, 500, order: 1), Finished(B, 499, order: 2)])
            .Should().Equal(Place(B, 1), Place(A, 2));

    [Theory]
    [InlineData(1, null)]
    [InlineData(1, 1)]
    public void Assign_IncompleteOrderOfClub_StillAsksForDecision(int? first, int? second) =>
        Places.Assign([Finished(A, 500, order: first), Finished(B, 500, order: second)])
            .Should().OnlyContain(p => p.NeedsDecision);

    [Fact]
    public void Assign_SameExactTimeAndSharedPlace_IsDecided() =>
        Places.Assign([Finished(A, 500, shared: Together), Finished(B, 500, shared: Together), Finished(C, 501)])
            .Should().Equal(Place(A, 1), Place(B, 1), Place(C, 3));

    [Theory]
    [InlineData(RunnerStatus.DidNotStart)]
    [InlineData(RunnerStatus.DidNotFinish)]
    [InlineData(RunnerStatus.Disqualified)]
    public void Assign_WithoutValidResult_GetsNoPlaceAndTakesNone(RunnerStatus status) =>
        // A was recorded first, at the same time as B: neither the place nor the question may come from that.
        Places.Assign([new(A, status, Base + 100), Finished(B, 100), Finished(C, 200)])
            .Should().Equal(Place(B, 1), Place(C, 2), Place(A, null));

    [Fact]
    public void Assign_DisqualifiedWithSharedPlace_LeavesTheOtherAlone() =>
        Places.Assign([
                new(A, RunnerStatus.Disqualified, Base + 100, SharedPlace: Together),
                Finished(B, 110, shared: Together), Finished(C, 200)])
            .Should().Equal(Place(B, 1), Place(C, 2), Place(A, null));

    [Fact]
    public void Assign_StillOnTheCourse_GetsNoPlaceYet() =>
        Places.Assign([new(C, RunnerStatus.Regular, null), new(A, RunnerStatus.Regular, null), Finished(B, 100)])
            .Should().Equal(Place(B, 1), Place(A, null), Place(C, null));

    [Fact]
    public void Assign_NoResults_IsEmpty() => Places.Assign([]).Should().BeEmpty();

    [Fact]
    public void Assign_SameRunnerTwice_IsRefused()
    {
        Func<IReadOnlyList<RunnerPlace>> assign = () => Places.Assign([Finished(A, 100), Finished(A, 200)]);

        assign.Should().Throw<ArgumentException>().WithMessage("*more than once*");
    }

    // Known consequence of ADR 0037: phone 1 saw A before B, but A's longer time from phone 2 puts A behind B.
    [Fact]
    public void Assign_LongerTimeOfSecondDevice_CanChangeOrderOfArrival()
    {
        MergedRecording a = FinishRecordings.Merge([new(Id(11), Id(21), 1, Base + 200), new(Id(12), Id(22), 1, Base + 900)]);
        MergedRecording b = FinishRecordings.Merge([new(Id(13), Id(21), 2, Base + 500)]);

        Places.Assign([
                new(A, RunnerStatus.Regular, a.Counting.TimeMs), new(B, RunnerStatus.Regular, b.Counting.TimeMs)])
            .Should().Equal(Place(B, 1), Place(A, 2));
        a.NeedsReview.Should().BeFalse("nothing in the rules marks this case yet");
    }
}
