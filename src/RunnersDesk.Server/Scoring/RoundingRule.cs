namespace RunnersDesk.Server.Scoring;

/// <summary>What happens to the part of a time that is finer than the results show (A-110).</summary>
public enum RoundingMode
{
    /// <summary>Always to the next longer time, as the rules demand (IWR TR19.10). The default.</summary>
    Up,

    /// <summary>To the nearest time, a half goes up ("commercial" rounding).</summary>
    HalfUp,

    /// <summary>The finer part is cut off.</summary>
    Down,
}

/// <summary>The smallest step of the times in the results.</summary>
public enum TimePrecision
{
    /// <summary>Whole seconds, for races that leave the stadium (IWR TR19.10.2). The default.</summary>
    Second,

    /// <summary>Tenths of a second, for races on the track (IWR TR19.10.1).</summary>
    Tenth,
}

/// <summary>
/// How the times of a race are rounded (ADR 0037). Plain data, so an event can keep the rule it was scored with.
/// </summary>
/// <remarks>
/// Only for the finished running time, and only once. Rounding start and finish separately, or a time that is already
/// rounded to tenths once more to seconds, can give another result. Places come from the exact times, see
/// <see cref="Places"/>.
/// </remarks>
/// <param name="Mode">Which way to round.</param>
/// <param name="Precision">The step to round to.</param>
public readonly record struct RoundingRule(RoundingMode Mode, TimePrecision Precision)
{
    /// <summary>The rule for road and trail races: up to the whole second (IWR TR19.10.2). Also the default value.</summary>
    public static RoundingRule Road { get; } = new(RoundingMode.Up, TimePrecision.Second);

    /// <summary>The rule for the track: up to the tenth of a second (IWR TR19.10.1).</summary>
    public static RoundingRule Track { get; } = new(RoundingMode.Up, TimePrecision.Tenth);

    /// <summary>Rounds a finished running time.</summary>
    /// <param name="timeMs">Time since the start in whole milliseconds.</param>
    /// <returns>The time for the results, still in milliseconds, so the display decides how to write it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The time is negative: the finish lies before the start.</exception>
    /// <exception cref="InvalidOperationException">The rule holds a value that does not exist, for example from a
    /// damaged setting.</exception>
    public long Round(long timeMs)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(timeMs);
        int step = Precision switch
        {
            TimePrecision.Second => 1000,
            TimePrecision.Tenth => 100,
            _ => throw new InvalidOperationException($"Unknown precision {Precision}."),
        };

        // Whole numbers only: with floating point, 24:31.000 could end up as 24:32.
        long rest = timeMs % step;
        bool goesUp = Mode switch
        {
            RoundingMode.Up => rest > 0,
            RoundingMode.HalfUp => rest * 2 >= step,
            RoundingMode.Down => false,
            _ => throw new InvalidOperationException($"Unknown rounding mode {Mode}."),
        };
        return timeMs - rest + (goesUp ? step : 0);
    }
}
