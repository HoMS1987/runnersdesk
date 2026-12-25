namespace RunnersDesk.Server.Scoring;

/// <summary>One recording of a runner at the finish.</summary>
/// <param name="Id">Id of the recorded event, to find it again in the check list.</param>
/// <param name="DeviceId">The device that recorded it. Each device is a clock of its own in the sense of the rules.</param>
/// <param name="Seq">Sequence number on that device; the lower one was tapped first.</param>
/// <param name="TimeMs">Exact running time since the start in whole milliseconds, not rounded.</param>
public readonly record struct FinishRecording(Guid Id, Guid DeviceId, long Seq, long TimeMs);

/// <summary>The one recording that counts.</summary>
/// <param name="Counting">The recording with its exact time, which the places need. Round it for the results with
/// <see cref="RoundingRule.Round"/>.</param>
/// <param name="NeedsReview">Whether the recordings lie more than a second apart, so somebody should look at them
/// (A-55). The time counts until then.</param>
public readonly record struct MergedRecording(FinishRecording Counting, bool NeedsReview);

/// <summary>Finds the time of a runner who was recorded more than once at the finish (ADR 0037, A-55).</summary>
public static class FinishRecordings
{
    /// <summary>The largest difference that is accepted without a check (A-55).</summary>
    private const long MaxDifferenceMs = 1000;

    /// <summary>Picks the recording that counts.</summary>
    /// <remarks>
    /// <para>On one device the first tap counts; a later one is a repeated tap. Between devices the rules for several
    /// watches apply (IWR TR19.11): of two the longer time; of three the one that two share, else the middle one.</para>
    /// <para>The rules cover three watches at most. With more, the middle one counts too, and of an even number the
    /// longer of the two in the middle, as with two.</para>
    /// </remarks>
    /// <param name="recordings">Recordings of one runner that belong to the same finish, in any order. Deciding which
    /// ones belong together, and not to two laps, is up to the caller.</param>
    /// <exception cref="ArgumentException">There is no recording.</exception>
    public static MergedRecording Merge(IReadOnlyList<FinishRecording> recordings)
    {
        ArgumentNullException.ThrowIfNull(recordings);
        if (recordings.Count == 0)
        {
            throw new ArgumentException("Merging needs at least one recording.", nameof(recordings));
        }

        // By sequence and not by time: two taps can be converted with different clock samples, and then the
        // later one can get the earlier time.
        List<FinishRecording> byTime = recordings
            .GroupBy(r => r.DeviceId)
            .Select(device => device.MinBy(r => r.Seq))
            .OrderBy(r => r.TimeMs)
            // Decides nothing about the time, only makes the result independent of the order of the input.
            .ThenBy(r => r.DeviceId)
            .ToList();

        // TR19.11 compares rounded times, yet no rounding rule is needed here: rounding never swaps two times. So the
        // longer one stays the longer one, and if two of three are equal after rounding, the middle one is among them.
        FinishRecording counting = byTime[byTime.Count / 2];

        // Exact times and all taps, also repeated ones on one device: when in doubt, ask rather than hide the case.
        long difference = recordings.Max(r => r.TimeMs) - recordings.Min(r => r.TimeMs);
        return new MergedRecording(counting, difference > MaxDifferenceMs);
    }
}
